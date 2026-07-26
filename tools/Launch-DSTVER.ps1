[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    [switch]$BuildOnly,

    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repositoryRoot 'DSTVER.csproj'
$packageLockPath = Join-Path $repositoryRoot 'packages.lock.json'
$assetsPath = Join-Path $repositoryRoot 'obj\project.assets.json'
$localDotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'

if (Test-Path -LiteralPath $localDotnet) {
    $dotnet = $localDotnet
}
else {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($null -eq $dotnetCommand) {
        throw 'The .NET SDK was not found. Install the pinned SDK from global.json or place dotnet.exe under %USERPROFILE%\.dotnet.'
    }

    $dotnet = $dotnetCommand.Source
}

if (-not (Test-Path -LiteralPath $projectPath)) {
    throw "DSTVER application project not found at '$projectPath'."
}

$env:DOTNET_CLI_HOME = Join-Path $repositoryRoot 'artifacts\dotnet-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'

Push-Location $repositoryRoot
try {
    $restoreInputs = @($projectPath, $packageLockPath) |
        Where-Object { Test-Path -LiteralPath $_ }
    $needsRestore = -not (Test-Path -LiteralPath $assetsPath)
    if (-not $needsRestore) {
        $assetsTimestamp = (Get-Item -LiteralPath $assetsPath).LastWriteTimeUtc
        $needsRestore = $restoreInputs |
            Where-Object { (Get-Item -LiteralPath $_).LastWriteTimeUtc -gt $assetsTimestamp } |
            Select-Object -First 1
    }

    if ($needsRestore) {
        Write-Host 'Dependency inputs changed; restoring locked packages once...' -ForegroundColor Cyan
        & $dotnet restore $projectPath --locked-mode --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "DSTVER locked restore exited with code $LASTEXITCODE."
        }
    }

    if ($BuildOnly) {
        Write-Host "Building DSTVER application only ($Configuration)..." -ForegroundColor Cyan
        & $dotnet build $projectPath --configuration $Configuration --no-restore --nologo
    }
    else {
        $runArguments = @(
            'run',
            '--project', $projectPath,
            '--configuration', $Configuration,
            '--no-restore'
        )
        if ($NoBuild) {
            $runArguments += '--no-build'
        }

        Write-Host "Launching DSTVER application only ($Configuration)..." -ForegroundColor Cyan
        Write-Host 'No smoke runner or test project is invoked.' -ForegroundColor DarkGray
        & $dotnet @runArguments
    }

    if ($LASTEXITCODE -ne 0) {
        throw "DSTVER application command exited with code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}
