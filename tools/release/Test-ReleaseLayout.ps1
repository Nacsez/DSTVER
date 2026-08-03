[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$PublishDirectory,
    [string]$ExpectedVersion = "",
    [string]$ResultPath = ""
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
    "THIRD_PARTY_NOTICES.md",
    "Resources\Help\index.html",
    "Resources\Help\kb.css",
    "Resources\Help\getting-started.html",
    "Resources\BrandIcons\light\open-file.png",
    "Resources\BrandIcons\dark\open-file.png"
) | ForEach-Object { Confirm-File $_ }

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
$result = [ordered]@{
    timestampUtc       = [DateTime]::UtcNow.ToString("O")
    status             = if ($failures.Count -eq 0) { "passed" } else { "failed" }
    publishDirectory   = $publishRoot
    expectedVersion    = $ExpectedVersion
    executableVersion  = $appFile.VersionInfo.ProductVersion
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
