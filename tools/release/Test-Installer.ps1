[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$InstallerPath,
    [ValidateRange(1, 60)]
    [int]$StartupSeconds = 5,
    [string]$EvidenceRoot = "C:\tmp\DSTVER-installer-smoke"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$resolvedInstaller = (Resolve-Path -LiteralPath $InstallerPath -ErrorAction Stop).Path
$runId = "{0}-p{1}-{2}" -f @(
    (Get-Date -Format "yyyyMMdd-HHmmss-fff"),
    $PID,
    [Guid]::NewGuid().ToString("N").Substring(0, 8))
$runRoot = Join-Path ([IO.Path]::GetFullPath($EvidenceRoot)) $runId
$installDirectory = Join-Path $runRoot "installed"
$installLog = Join-Path $runRoot "install.log"
$uninstallLog = Join-Path $runRoot "uninstall.log"
$summaryPath = Join-Path $runRoot "summary.json"
$installerRegistryKey = "HKCU:\Software\DSTVER"
$startMenuGroup = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\DSTVER"

New-Item -ItemType Directory -Force -Path $runRoot | Out-Null
$startedUtc = [DateTime]::UtcNow
$installed = $false
$applicationStarted = $false
$uninstalled = $false
$appProcess = $null
$cleanupFailure = $null

try {
    Write-Host "Installing package into disposable path: $installDirectory"
    $install = Start-Process -FilePath $resolvedInstaller -ArgumentList @(
        "/VERYSILENT",
        "/SUPPRESSMSGBOXES",
        "/NORESTART",
        "/SP-",
        "/CURRENTUSER",
        "/DIR=`"$installDirectory`"",
        "/LOG=`"$installLog`""
    ) -Wait -PassThru
    if ($install.ExitCode -ne 0) {
        throw "Installer exited with code $($install.ExitCode). See $installLog"
    }

    $appPath = Join-Path $installDirectory "DSTVER.exe"
    if (-not (Test-Path -LiteralPath $appPath -PathType Leaf)) {
        throw "Installed executable was not found at $appPath"
    }
    $installed = $true

    Write-Host "Starting the installed application for $StartupSeconds seconds."
    $appProcess = Start-Process -FilePath $appPath -WorkingDirectory $installDirectory -WindowStyle Hidden -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds($StartupSeconds)
    do {
        Start-Sleep -Milliseconds 250
        $appProcess.Refresh()
        if ($appProcess.HasExited) {
            throw "Installed DSTVER exited prematurely with code $($appProcess.ExitCode)."
        }
    } while ([DateTime]::UtcNow -lt $deadline)
    $applicationStarted = $true
}
finally {
    if ($null -ne $appProcess) {
        $appProcess.Refresh()
        if (-not $appProcess.HasExited) {
            Stop-Process -Id $appProcess.Id -Force -ErrorAction SilentlyContinue
            $appProcess.WaitForExit(5000) | Out-Null
        }
        $appProcess.Dispose()
    }

    if ($installed) {
        $uninstaller = Get-ChildItem -LiteralPath $installDirectory -Filter "unins*.exe" -File |
            Select-Object -First 1
        if ($null -eq $uninstaller) {
            throw "The installed package did not create an uninstaller."
        }

        Write-Host "Uninstalling the disposable package."
        $uninstall = Start-Process -FilePath $uninstaller.FullName -ArgumentList @(
            "/VERYSILENT",
            "/SUPPRESSMSGBOXES",
            "/NORESTART",
            "/LOG=`"$uninstallLog`""
        ) -Wait -PassThru
        if ($uninstall.ExitCode -ne 0) {
            throw "Uninstaller exited with code $($uninstall.ExitCode). See $uninstallLog"
        }

        Start-Sleep -Milliseconds 500
        if (Test-Path -LiteralPath (Join-Path $installDirectory "DSTVER.exe")) {
            $cleanupFailure = "Uninstall left the application executable behind."
        }
        elseif (Test-Path -LiteralPath $installerRegistryKey) {
            $cleanupFailure = "Uninstall left installer registry metadata behind at $installerRegistryKey"
        }
        elseif (Test-Path -LiteralPath $startMenuGroup) {
            $cleanupFailure = "Uninstall left the Start Menu group behind at $startMenuGroup"
        }
        else {
            $uninstalled = $true
        }
    }

    $summary = [ordered]@{
        timestampUtc       = $startedUtc.ToString("O")
        completedUtc       = [DateTime]::UtcNow.ToString("O")
        installer          = $resolvedInstaller
        installDirectory   = $installDirectory
        installLog         = $installLog
        uninstallLog       = $uninstallLog
        registryKeyRemoved = -not (Test-Path -LiteralPath $installerRegistryKey)
        startMenuRemoved    = -not (Test-Path -LiteralPath $startMenuGroup)
        installed          = $installed
        applicationStarted = $applicationStarted
        uninstalled        = $uninstalled
        status             = if ($installed -and $applicationStarted -and $uninstalled) { "passed" } else { "failed" }
    }
    $summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
    if ($null -ne $cleanupFailure) {
        throw $cleanupFailure
    }
}

Write-Host "Installer smoke test passed. Evidence: $runRoot" -ForegroundColor Green
Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json
