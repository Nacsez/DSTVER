[CmdletBinding()]
param(
    [string]$Destination = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$version = "7.1.1"
$expectedSha256 = "8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0"
if ([string]::IsNullOrWhiteSpace($Destination)) {
    $Destination = Join-Path $PSScriptRoot "..\..\artifacts\toolchain\inno-setup"
}
$root = [IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Force -Path $root | Out-Null
$installer = Join-Path $root "innosetup-$version-x64.exe"
$tag = "is-" + $version.Replace(".", "_")
$url = "https://github.com/jrsoftware/issrc/releases/download/$tag/innosetup-$version-x64.exe"
if (-not (Test-Path -LiteralPath $installer -PathType Leaf) -or
    (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne $expectedSha256) {
    $ProgressPreference = "SilentlyContinue"
    $download = Join-Path $root ("download-" + [Guid]::NewGuid().ToString("N") + ".tmp")
    try {
        Invoke-WebRequest -Uri $url -UseBasicParsing -OutFile $download
        if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $expectedSha256) {
            throw "The Inno Setup $version download failed SHA-256 verification."
        }
        Move-Item -LiteralPath $download -Destination $installer -Force
    }
    finally {
        if (Test-Path -LiteralPath $download -PathType Leaf) {
            Remove-Item -LiteralPath $download
        }
    }
}
if ((Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne $expectedSha256) {
    throw "Inno Setup $version SHA-256 mismatch at '$installer'."
}
$directory = Join-Path $root "compiler-$version"
$log = Join-Path $root "compiler-install.log"
$process = Start-Process -FilePath $installer -ArgumentList @(
    "/PORTABLE=1", "/CURRENTUSER", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/NOICONS",
    "/DIR=`"$directory`"", "/LOG=`"$log`"") -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) {
    throw "Inno Setup tool provisioning failed with code $($process.ExitCode). See '$log'."
}
return (Resolve-Path -LiteralPath (Join-Path $directory "ISCC.exe")).Path
