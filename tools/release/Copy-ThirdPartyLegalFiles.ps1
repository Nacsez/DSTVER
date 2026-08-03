[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$RepoRoot,
    [Parameter(Mandatory)]
    [string]$PublishDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$resolvedRepoRoot = (Resolve-Path -LiteralPath $RepoRoot -ErrorAction Stop).Path
$resolvedPublishDirectory = (Resolve-Path -LiteralPath $PublishDirectory -ErrorAction Stop).Path
$assetsPath = Join-Path $resolvedRepoRoot "obj\project.assets.json"
if (-not (Test-Path -LiteralPath $assetsPath -PathType Leaf)) {
    throw "Restored NuGet assets are missing: $assetsPath"
}

$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
$packageFolders = @($assets.packageFolders.PSObject.Properties.Name)
if ($packageFolders.Count -eq 0) {
    throw "No NuGet package folders were recorded in $assetsPath"
}

function Resolve-RestoredPackagePath([string]$PackageId) {
    $libraryName = @($assets.libraries.PSObject.Properties.Name |
        Where-Object { $_ -like "$PackageId/*" } |
        Sort-Object |
        Select-Object -First 1)
    $version = if ($libraryName.Count -gt 0) {
        $libraryName[0].Substring($PackageId.Length + 1)
    }
    else {
        $downloadDependency = @(
            foreach ($framework in $assets.project.frameworks.PSObject.Properties) {
                if ($null -ne $framework.Value.downloadDependencies) {
                    @($framework.Value.downloadDependencies) |
                        Where-Object { $_.name -ieq $PackageId }
                }
            }
        ) | Select-Object -First 1
        if ($null -eq $downloadDependency) {
            throw "Package '$PackageId' is not present in restored libraries or runtime downloads."
        }

        $range = [string]$downloadDependency.version
        if ($range -notmatch '^\[(?<version>[^,\]]+),\s*\k<version>\]$') {
            throw "Package '$PackageId' does not have an exact restored version: '$range'"
        }
        $Matches.version
    }

    foreach ($packageFolder in $packageFolders) {
        $candidate = Join-Path $packageFolder (Join-Path $PackageId.ToLowerInvariant() $version)
        if (Test-Path -LiteralPath $candidate -PathType Container) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
    }

    throw "Restored package directory was not found for '$PackageId/$version'. Searched: $($packageFolders -join ', ')"
}

function Copy-PackageLegalFile(
    [string]$PackageId,
    [string]$RelativeSource,
    [string]$DestinationName) {
    $packageRoot = Resolve-RestoredPackagePath $PackageId
    $source = Join-Path $packageRoot $RelativeSource
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Required legal file is missing from '$PackageId': $RelativeSource"
    }

    $destination = Join-Path $legalDirectory $DestinationName
    Copy-Item -LiteralPath $source -Destination $destination -Force
    Write-Host "[LEGAL] $PackageId/$RelativeSource -> THIRD_PARTY_LICENSES/$DestinationName"
}

$trackedLegalDirectory = Join-Path $resolvedRepoRoot "THIRD_PARTY_LICENSES"
if (-not (Test-Path -LiteralPath $trackedLegalDirectory -PathType Container)) {
    throw "Tracked third-party legal directory is missing: $trackedLegalDirectory"
}

$legalDirectory = Join-Path $resolvedPublishDirectory "THIRD_PARTY_LICENSES"
New-Item -ItemType Directory -Path $legalDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $trackedLegalDirectory "*") -Destination $legalDirectory -Recurse -Force
Copy-Item -LiteralPath (Join-Path $resolvedRepoRoot "LICENSE") `
    -Destination (Join-Path $legalDirectory "Apache-2.0.txt") -Force

Copy-PackageLegalFile `
    -PackageId "OpenTK.redist.glfw" `
    -RelativeSource "COPYING.md" `
    -DestinationName "GLFW-COPYING.md"
Copy-PackageLegalFile `
    -PackageId "Microsoft.NETCore.App.Runtime.win-x64" `
    -RelativeSource "LICENSE.TXT" `
    -DestinationName "DotNet-Runtime-LICENSE.txt"
Copy-PackageLegalFile `
    -PackageId "Microsoft.NETCore.App.Runtime.win-x64" `
    -RelativeSource "THIRD-PARTY-NOTICES.TXT" `
    -DestinationName "DotNet-Runtime-THIRD-PARTY-NOTICES.txt"
Copy-PackageLegalFile `
    -PackageId "Microsoft.WindowsDesktop.App.Runtime.win-x64" `
    -RelativeSource "LICENSE" `
    -DestinationName "WindowsDesktop-Runtime-LICENSE.txt"

$manifestPath = Join-Path $legalDirectory "THIRD_PARTY_LICENSES.sha256"
Get-ChildItem -LiteralPath $legalDirectory -Recurse -File |
    Where-Object FullName -ne $manifestPath |
    Sort-Object FullName |
    ForEach-Object {
        $relative = $_.FullName.Substring($legalDirectory.Length + 1).Replace("\", "/")
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash *$relative"
    } | Set-Content -LiteralPath $manifestPath -Encoding ASCII

$legalFiles = @(Get-ChildItem -LiteralPath $legalDirectory -Recurse -File)
if ($legalFiles.Count -lt 9) {
    throw "Third-party legal payload is unexpectedly incomplete ($($legalFiles.Count) files)."
}

Write-Host "[LEGAL] Prepared $($legalFiles.Count) legal files with SHA-256 manifest."
[pscustomobject]@{
    Directory = $legalDirectory
    FileCount = $legalFiles.Count
    Manifest = $manifestPath
}
