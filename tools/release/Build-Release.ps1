[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$')]
    [string]$Version = "0.1.0-beta.7",
    [ValidateSet("win-x64")]
    [string]$RuntimeIdentifier = "win-x64",
    [string]$OutputRoot = ".\artifacts\release",
    [string]$InnoCompilerPath = "",
    [switch]$AllowDirty,
    [switch]$SkipNuGetAudit,
    [switch]$SkipTests,
    [switch]$SkipInstallerSmoke
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss-fff"
$safeVersion = $Version.Replace("+", "-")
$artifactStem = "DSTVER-$safeVersion-$RuntimeIdentifier"
$resolvedOutputRoot = if ([IO.Path]::IsPathRooted($OutputRoot)) {
    [IO.Path]::GetFullPath($OutputRoot)
} else {
    [IO.Path]::GetFullPath((Join-Path $repoRoot $OutputRoot))
}
$releaseDirectory = Join-Path $resolvedOutputRoot "$artifactStem-$timestamp"
$publishDirectory = Join-Path $releaseDirectory "publish"
$validationDirectory = Join-Path $releaseDirectory "validation"
$releaseLog = Join-Path $releaseDirectory "build-release.log"

New-Item -ItemType Directory -Force -Path $publishDirectory, $validationDirectory | Out-Null
Start-Transcript -LiteralPath $releaseLog -Force | Out-Null

function Resolve-InnoCompiler([string]$RequestedPath) {
    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        return (Resolve-Path -LiteralPath $RequestedPath -ErrorAction Stop).Path
    }

    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) {
        return $command.Source
    }

    $candidates = @(
        (Join-Path $env:ProgramFiles "Inno Setup 7\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return $candidate
        }
    }

    throw "Inno Setup command-line compiler (ISCC.exe) was not found."
}

function Invoke-LoggedCommand {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string[]]$Arguments,
        [Parameter(Mandatory)][string]$LogPath
    )

    Write-Host "> $FilePath $($Arguments -join ' ')" -ForegroundColor DarkGray
    & $FilePath @Arguments 2>&1 | Tee-Object -FilePath $LogPath
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) {
        throw "Command exited with code $exitCode. See $LogPath"
    }
}

function Test-PublishedApplication([string]$ExecutablePath, [int]$Seconds) {
    Write-Host "Starting published DSTVER for $Seconds seconds."
    $process = Start-Process -FilePath $ExecutablePath -WorkingDirectory (Split-Path -Parent $ExecutablePath) -WindowStyle Hidden -PassThru
    try {
        $deadline = [DateTime]::UtcNow.AddSeconds($Seconds)
        do {
            Start-Sleep -Milliseconds 250
            $process.Refresh()
            if ($process.HasExited) {
                throw "Published DSTVER exited prematurely with code $($process.ExitCode)."
            }
        } while ([DateTime]::UtcNow -lt $deadline)
    }
    finally {
        $process.Refresh()
        if (-not $process.HasExited) {
            Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
            $process.WaitForExit(5000) | Out-Null
        }
        $process.Dispose()
    }
}

try {
    Push-Location $repoRoot
    try {
        $dirtyLines = @(git status --porcelain=v1 --untracked-files=all)
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to query Git worktree state."
        }
        $isDirty = $dirtyLines.Count -gt 0
        if ($isDirty -and -not $AllowDirty) {
            throw "Release candidates require a clean Git worktree. Use -AllowDirty only for a local integration package."
        }

        $commitSha = (git rev-parse --verify HEAD).Trim()
        $branch = (git rev-parse --abbrev-ref HEAD).Trim()
        $dotnet = (& (Join-Path $repoRoot "tools\Resolve-DotNetHost.ps1")).Path
        $iscc = Resolve-InnoCompiler $InnoCompilerPath
        $sdkVersion = (& $dotnet --version).Trim()
        if ($LASTEXITCODE -ne 0) {
            throw "The selected .NET host cannot resolve the pinned SDK."
        }

        $runtimeVersion = (& $dotnet msbuild .\DSTVER.csproj -nologo -getProperty:BundledNETCoreAppPackageVersion).Trim()
        if ($LASTEXITCODE -ne 0 -or $runtimeVersion -notmatch '^\d+\.\d+\.\d+$') {
            throw "Cannot determine the servicing runtime for SDK $sdkVersion."
        }

        $versionCore = $Version.Split([char[]]@('-', '+'), [StringSplitOptions]::RemoveEmptyEntries)[0].Split('.')
        $numericVersion = "$($versionCore[0]).$($versionCore[1]).$($versionCore[2]).0"

        Write-Host "DSTVER release build" -ForegroundColor Cyan
        Write-Host "  Version: $Version"
        Write-Host "  Commit: $commitSha"
        Write-Host "  Branch: $branch"
        Write-Host "  Dirty: $isDirty"
        Write-Host "  SDK: $sdkVersion ($dotnet)"
        Write-Host "  Bundled runtime: $runtimeVersion"
        Write-Host "  Inno: $iscc"
        Write-Host "  Output: $releaseDirectory"

        $validationArgs = @(
            "-NoProfile", "-ExecutionPolicy", "Bypass",
            "-File", (Join-Path $repoRoot "tools\validation\Invoke-BuildSmoke.ps1"),
            "-Configuration", "Release",
            "-LogRoot", $validationDirectory,
            "-TestFilter", "FixtureSource!=Local"
        )
        if ($SkipNuGetAudit) { $validationArgs += "-SkipNuGetAudit" }
        if ($SkipTests) { $validationArgs += "-SkipTests" }
        Invoke-LoggedCommand -FilePath "powershell.exe" -Arguments $validationArgs -LogPath (Join-Path $releaseDirectory "validation-runner.log")

        $publishArgs = @(
            "publish", ".\DSTVER.csproj",
            "--configuration", "Release",
            "--runtime", $RuntimeIdentifier,
            "--self-contained", "true",
            "--no-restore",
            "--nologo",
            "-p:PublishProfile=win-x64-self-contained",
            "-p:Version=$Version",
            "-p:FileVersion=$numericVersion",
            "-p:ContinuousIntegrationBuild=true",
            "--output", $publishDirectory
        )
        Invoke-LoggedCommand -FilePath $dotnet -Arguments $publishArgs -LogPath (Join-Path $releaseDirectory "publish.log")

        Copy-Item -LiteralPath (Join-Path $repoRoot "LICENSE") -Destination $publishDirectory
        Copy-Item -LiteralPath (Join-Path $repoRoot "NOTICE") -Destination $publishDirectory
        Copy-Item -LiteralPath (Join-Path $repoRoot "THIRD_PARTY_NOTICES.md") -Destination $publishDirectory
        Copy-Item -LiteralPath (Join-Path $repoRoot "installer\OPENGL_PREREQUISITE.txt") -Destination $publishDirectory
        & (Join-Path $repoRoot "tools\release\Copy-ThirdPartyLegalFiles.ps1") `
            -RepoRoot $repoRoot `
            -PublishDirectory $publishDirectory | Out-Host

        $payloadManifest = Join-Path $publishDirectory "DSTVER-PAYLOAD.sha256"
        Get-ChildItem -LiteralPath $publishDirectory -Recurse -File |
            Where-Object FullName -ne $payloadManifest |
            Sort-Object FullName |
            ForEach-Object {
                $relative = $_.FullName.Substring($publishDirectory.Length + 1).Replace("\", "/")
                $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                "$hash *$relative"
            } | Set-Content -LiteralPath $payloadManifest -Encoding ASCII

        & (Join-Path $repoRoot "tools\release\Test-ReleaseLayout.ps1") `
            -PublishDirectory $publishDirectory `
            -ExpectedVersion $Version `
            -ExpectedRuntimeVersion $runtimeVersion `
            -ResultPath (Join-Path $releaseDirectory "layout-validation.json")
        Test-PublishedApplication -ExecutablePath (Join-Path $publishDirectory "DSTVER.exe") -Seconds 5

        $portablePath = Join-Path $releaseDirectory "$artifactStem-portable.zip"
        Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $portablePath -CompressionLevel Optimal

        $installerBaseName = "$artifactStem-setup"
        $innoArgs = @(
            "/Qp",
            "/O$releaseDirectory",
            "/F$installerBaseName",
            "/DSourceDir=$publishDirectory",
            "/DOutputDir=$releaseDirectory",
            "/DAppVersion=$Version",
            "/DNumericVersion=$numericVersion",
            "/DCommitSha=$commitSha",
            (Join-Path $repoRoot "installer\DSTVER.iss")
        )
        Invoke-LoggedCommand -FilePath $iscc -Arguments $innoArgs -LogPath (Join-Path $releaseDirectory "inno-compile.log")

        $installerPath = Join-Path $releaseDirectory "$installerBaseName.exe"
        if (-not (Test-Path -LiteralPath $installerPath -PathType Leaf)) {
            throw "Inno Setup did not produce the expected installer: $installerPath"
        }
        if ((Get-Item -LiteralPath $installerPath).Length -lt 10MB) {
            throw "Installer is unexpectedly small and may not contain the self-contained runtime."
        }

        $installerSmoke = $null
        if (-not $SkipInstallerSmoke) {
            $installerSmoke = & (Join-Path $repoRoot "tools\release\Test-Installer.ps1") `
                -InstallerPath $installerPath `
                -EvidenceRoot (Join-Path $releaseDirectory "installer-smoke")
        }

        $installerHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash.ToLowerInvariant()
        $portableHash = (Get-FileHash -LiteralPath $portablePath -Algorithm SHA256).Hash.ToLowerInvariant()
        @(
            "$installerHash *$([IO.Path]::GetFileName($installerPath))",
            "$portableHash *$([IO.Path]::GetFileName($portablePath))"
        ) | Set-Content -LiteralPath (Join-Path $releaseDirectory "SHA256SUMS.txt") -Encoding ASCII

        $manifest = [ordered]@{
            schemaVersion       = 1
            createdUtc          = [DateTime]::UtcNow.ToString("O")
            application         = "DSTVER"
            version             = $Version
            numericVersion      = $numericVersion
            runtimeIdentifier   = $RuntimeIdentifier
            selfContained       = $true
            offlinePayload      = $true
            sourceCommit        = $commitSha
            sourceBranch        = $branch
            dirtyWorktree       = $isDirty
            dotnetSdk           = $sdkVersion
            bundledRuntime      = $runtimeVersion
            installerCompiler   = $iscc
            installer           = [ordered]@{
                fileName = [IO.Path]::GetFileName($installerPath)
                bytes    = (Get-Item -LiteralPath $installerPath).Length
                sha256   = $installerHash
            }
            portable            = [ordered]@{
                fileName = [IO.Path]::GetFileName($portablePath)
                bytes    = (Get-Item -LiteralPath $portablePath).Length
                sha256   = $portableHash
            }
            publishFileCount    = @(Get-ChildItem -LiteralPath $publishDirectory -Recurse -File).Count
            installerSmoke      = if ($null -eq $installerSmoke) { "skipped" } else { "passed" }
            installerSmokeLog   = if ($null -eq $installerSmoke) { $null } else { $installerSmoke.installLog }
        }
        $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $releaseDirectory "release-manifest.json") -Encoding UTF8

        Write-Host "Release package completed successfully." -ForegroundColor Green
        Write-Host "Installer: $installerPath" -ForegroundColor Green
        Write-Host "Checksums: $(Join-Path $releaseDirectory 'SHA256SUMS.txt')" -ForegroundColor Green
    }
    finally {
        Pop-Location
    }
}
finally {
    Stop-Transcript | Out-Null
}
