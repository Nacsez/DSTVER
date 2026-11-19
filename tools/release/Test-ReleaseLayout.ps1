[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$PublishDirectory,
    [string]$ExpectedVersion = "",
    [string]$ResultPath = "",
    [string]$ExpectedRuntimeVersion = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$publishRoot = (Resolve-Path -LiteralPath $PublishDirectory -ErrorAction Stop).Path
$failures = [System.Collections.Generic.List[string]]::new()

function Add-Failure([string]$Message) {
    $failures.Add($Message)
    Write-Host "[FAIL] $Message" -ForegroundColor Red
}

function Confirm-File([string]$RelativePath) {
    $path = Join-Path $publishRoot $RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        Add-Failure "Required publish file is missing: $RelativePath"
        return
    }

    $length = (Get-Item -LiteralPath $path).Length
    if ($length -le 0) {
        Add-Failure "Required publish file is empty: $RelativePath"
        return
    }

    Write-Host "[PASS] $RelativePath ($length bytes)" -ForegroundColor Green
}

Write-Host "Validating self-contained release layout: $publishRoot"

@(
    "DSTVER.exe",
    "DSTVER.dll",
    "DSTVER.deps.json",
    "DSTVER.runtimeconfig.json",
    "coreclr.dll",
    "hostfxr.dll",
    "System.Windows.Forms.dll",
    "glfw3.dll",
    "LICENSE",
    "NOTICE",
    "THIRD_PARTY_NOTICES.md",
    "THIRD_PARTY_LICENSES\Apache-2.0.txt",
    "THIRD_PARTY_LICENSES\LibTessDotNet-LICENSE.txt",
    "THIRD_PARTY_LICENSES\OpenTK\LICENSE.md",
    "THIRD_PARTY_LICENSES\OpenTK\THIRD_PARTIES.md",
    "THIRD_PARTY_LICENSES\GLFW-COPYING.md",
    "THIRD_PARTY_LICENSES\DotNet-Runtime-LICENSE.txt",
    "THIRD_PARTY_LICENSES\DotNet-Runtime-THIRD-PARTY-NOTICES.txt",
    "THIRD_PARTY_LICENSES\WindowsDesktop-Runtime-LICENSE.txt",
    "THIRD_PARTY_LICENSES\THIRD_PARTY_LICENSES.sha256",
    "Resources\Help\index.html",
    "Resources\Help\kb.css",
    "Resources\Help\kb-search.js",
    "Resources\Help\search.html",
    "Resources\Help\getting-started.html",
    "Resources\BrandIcons\ASSET_MANIFEST.sha256",
    "Resources\BrandIcons\light\open-file.png",
    "Resources\BrandIcons\dark\open-file.png"
) | ForEach-Object { Confirm-File $_ }

$runtimeVersions = [ordered]@{}
$runtimeConfigPath = Join-Path $publishRoot "DSTVER.runtimeconfig.json"
if (Test-Path -LiteralPath $runtimeConfigPath -PathType Leaf) {
    try {
        $config = Get-Content -LiteralPath $runtimeConfigPath -Raw | ConvertFrom-Json
        foreach ($framework in $config.runtimeOptions.includedFrameworks) {
            $runtimeVersions.Add($framework.name, $framework.version)
        }
        foreach ($name in @("Microsoft.NETCore.App", "Microsoft.WindowsDesktop.App")) {
            if (-not $runtimeVersions.Contains($name)) {
                Add-Failure "Self-contained payload omits the required $name runtime."
            }
            elseif ($ExpectedRuntimeVersion -and $runtimeVersions[$name] -ne $ExpectedRuntimeVersion) {
                Add-Failure "$name runtime '$($runtimeVersions[$name])' does not match the SDK servicing version '$ExpectedRuntimeVersion'."
            }
        }
    }
    catch {
        Add-Failure "Unable to verify bundled frameworks in DSTVER.runtimeconfig.json. $($_.Exception.Message)"
    }
}

$brandIconRoot = Join-Path $publishRoot "Resources\BrandIcons"
$brandIconManifestPath = Join-Path $brandIconRoot "ASSET_MANIFEST.sha256"
if (Test-Path -LiteralPath $brandIconManifestPath -PathType Leaf) {
    $manifestEntries = [System.Collections.Generic.HashSet[string]]::new(
        [StringComparer]::OrdinalIgnoreCase)
    foreach ($line in Get-Content -LiteralPath $brandIconManifestPath) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith("#")) {
            continue
        }

        if ($line -notmatch "^(?<hash>[0-9A-Fa-f]{64}) \*(?<path>.+\.png)$") {
            Add-Failure "Malformed brand-icon manifest line: $line"
            continue
        }

        $relative = $Matches.path.Replace("/", [IO.Path]::DirectorySeparatorChar)
        if (-not $manifestEntries.Add($relative)) {
            Add-Failure "Duplicate brand-icon manifest entry: $relative"
            continue
        }

        $iconPath = Join-Path $brandIconRoot $relative
        if (-not (Test-Path -LiteralPath $iconPath -PathType Leaf)) {
            Add-Failure "Brand-icon manifest entry is missing: $relative"
            continue
        }

        $actual = (Get-FileHash -LiteralPath $iconPath -Algorithm SHA256).Hash
        if (-not [string]::Equals($actual, $Matches.hash, [StringComparison]::OrdinalIgnoreCase)) {
            Add-Failure "Brand-icon manifest hash mismatch: $relative"
        }
    }

    $publishedIconPaths = @(Get-ChildItem -LiteralPath $brandIconRoot -Recurse -File -Filter "*.png" |
        ForEach-Object { $_.FullName.Substring($brandIconRoot.Length + 1) })
    foreach ($relative in $publishedIconPaths) {
        if (-not $manifestEntries.Contains($relative)) {
            Add-Failure "Published brand icon is absent from the reviewed manifest: $relative"
        }
    }
    if ($publishedIconPaths.Count -ne $manifestEntries.Count) {
        Add-Failure (
            "Brand-icon manifest/payload count mismatch: " +
            "$($manifestEntries.Count) manifest entries, $($publishedIconPaths.Count) published PNGs.")
    }

    if ($failures.Count -eq 0) {
        Write-Host "[PASS] Reviewed brand-icon manifest hashes and payload inventory" -ForegroundColor Green
    }
}

$legalRoot = Join-Path $publishRoot "THIRD_PARTY_LICENSES"
$legalManifestPath = Join-Path $legalRoot "THIRD_PARTY_LICENSES.sha256"
if (Test-Path -LiteralPath $legalManifestPath -PathType Leaf) {
    foreach ($line in Get-Content -LiteralPath $legalManifestPath) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        if ($line -notmatch "^(?<hash>[0-9A-Fa-f]{64}) \*(?<path>.+)$") {
            Add-Failure "Malformed third-party license manifest line: $line"
            continue
        }

        $relative = $Matches.path.Replace("/", [IO.Path]::DirectorySeparatorChar)
        $legalPath = Join-Path $legalRoot $relative
        if (-not (Test-Path -LiteralPath $legalPath -PathType Leaf)) {
            Add-Failure "Third-party legal manifest entry is missing: $relative"
            continue
        }

        $actual = (Get-FileHash -LiteralPath $legalPath -Algorithm SHA256).Hash
        if (-not [string]::Equals($actual, $Matches.hash, [StringComparison]::OrdinalIgnoreCase)) {
            Add-Failure "Third-party legal manifest hash mismatch: $relative"
        }
    }

    if ($failures.Count -eq 0) {
        Write-Host "[PASS] Third-party legal manifest hashes" -ForegroundColor Green
    }
}

$forbiddenExtensions = @(".cs", ".csproj", ".sln", ".nc1", ".trx", ".binlog")
$forbiddenFiles = Get-ChildItem -LiteralPath $publishRoot -Recurse -File |
    Where-Object { $forbiddenExtensions -contains $_.Extension.ToLowerInvariant() }
foreach ($file in $forbiddenFiles) {
    Add-Failure "Forbidden source, fixture, or evidence file is present: $($file.FullName.Substring($publishRoot.Length + 1))"
}

$manifestPath = Join-Path $publishRoot "DSTVER-PAYLOAD.sha256"
if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
    foreach ($line in Get-Content -LiteralPath $manifestPath) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        if ($line -notmatch "^(?<hash>[0-9A-Fa-f]{64}) \*(?<path>.+)$") {
            Add-Failure "Malformed payload manifest line: $line"
            continue
        }

        $relative = $Matches.path.Replace("/", [IO.Path]::DirectorySeparatorChar)
        $payloadPath = Join-Path $publishRoot $relative
        if (-not (Test-Path -LiteralPath $payloadPath -PathType Leaf)) {
            Add-Failure "Payload manifest entry is missing: $relative"
            continue
        }

        $actual = (Get-FileHash -LiteralPath $payloadPath -Algorithm SHA256).Hash
        if (-not [string]::Equals($actual, $Matches.hash, [StringComparison]::OrdinalIgnoreCase)) {
            Add-Failure "Payload manifest hash mismatch: $relative"
        }
    }

    if ($failures.Count -eq 0) {
        Write-Host "[PASS] Payload manifest hashes" -ForegroundColor Green
    }
}

$appFile = Get-Item -LiteralPath (Join-Path $publishRoot "DSTVER.exe") -ErrorAction SilentlyContinue
$executableVersion = if ($null -eq $appFile) { "" } else { [string]$appFile.VersionInfo.ProductVersion }
if (-not [string]::IsNullOrWhiteSpace($ExpectedVersion) -and $null -ne $appFile) {
    $sourceRevisionSeparator = if ($ExpectedVersion.IndexOf("+", [StringComparison]::Ordinal) -ge 0) { "." } else { "+" }
    $versionMatches =
        [string]::Equals($executableVersion, $ExpectedVersion, [StringComparison]::Ordinal) -or
        $executableVersion.StartsWith(
            "$ExpectedVersion$sourceRevisionSeparator",
            [StringComparison]::Ordinal)
    if (-not $versionMatches) {
        Add-Failure (
            "Executable product version '$executableVersion' does not match expected " +
            "release version '$ExpectedVersion'.")
    }
    else {
        Write-Host "[PASS] Executable product version: $executableVersion" -ForegroundColor Green
    }
}

$result = [ordered]@{
    timestampUtc       = [DateTime]::UtcNow.ToString("O")
    status             = if ($failures.Count -eq 0) { "passed" } else { "failed" }
    publishDirectory   = $publishRoot
    expectedVersion    = $ExpectedVersion
    executableVersion  = $executableVersion
    expectedRuntime    = $ExpectedRuntimeVersion
    bundledFrameworks  = $runtimeVersions
    fileCount          = @(Get-ChildItem -LiteralPath $publishRoot -Recurse -File).Count
    totalBytes         = (Get-ChildItem -LiteralPath $publishRoot -Recurse -File | Measure-Object Length -Sum).Sum
    failures           = $failures.ToArray()
}

if (-not [string]::IsNullOrWhiteSpace($ResultPath)) {
    $resultParent = Split-Path -Parent ([IO.Path]::GetFullPath($ResultPath))
    New-Item -ItemType Directory -Force -Path $resultParent | Out-Null
    $result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $ResultPath -Encoding UTF8
}

if ($failures.Count -ne 0) {
    throw "Release layout validation failed with $($failures.Count) error(s)."
}

$result
