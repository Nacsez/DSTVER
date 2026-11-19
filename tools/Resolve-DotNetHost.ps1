[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# An explicit host also allows the smoke runner to exercise native startup failures.
if (-not [string]::IsNullOrWhiteSpace($env:DSTVER_DOTNET_PATH)) {
    $override = (Resolve-Path -LiteralPath $env:DSTVER_DOTNET_PATH).Path
    if (-not (Test-Path -LiteralPath $override -PathType Leaf)) {
        throw "DSTVER_DOTNET_PATH resolved to '$override', which is not a file."
    }
    return [pscustomobject]@{ Path = $override; Source = "DSTVER_DOTNET_PATH" }
}

$pin = Get-Content -LiteralPath (Join-Path $PSScriptRoot "..\global.json") -Raw | ConvertFrom-Json
$version = $pin.sdk.version
$candidates = @(
    foreach ($command in Get-Command dotnet.exe -All -CommandType Application -ErrorAction SilentlyContinue) {
        [pscustomobject]@{ Path = $command.Source; Source = "PATH" }
    }
    [pscustomobject]@{ Path = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"; Source = "user-local SDK host" }
)
foreach ($candidate in $candidates) {
    $sdk = Join-Path (Split-Path -Parent $candidate.Path) "sdk\$version\dotnet.dll"
    if ((Test-Path -LiteralPath $candidate.Path -PathType Leaf) -and (Test-Path -LiteralPath $sdk -PathType Leaf)) {
        return $candidate
    }
}
throw "The pinned .NET SDK $version was not found on PATH or under %USERPROFILE%\.dotnet. Install that SDK or set DSTVER_DOTNET_PATH to its dotnet.exe."
