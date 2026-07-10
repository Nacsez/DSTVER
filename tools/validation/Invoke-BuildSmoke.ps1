[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [string]$LogRoot = ".\artifacts\validation",
    [int]$StepTimeoutSeconds = 900,
    [int]$TestTimeoutSeconds = 1200,
    [int]$TotalTimeoutSeconds = 1800,
    [int]$AppStartSeconds = 5,
    [string]$TestFilter = "",
    [switch]$SkipTests,
    [switch]$SkipRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$solutionPath = "DSTVER.sln"
$testsProjectPath = "tests\DSTVER.Tests\DSTVER.Tests.csproj"
$appExePath = Join-Path $repoRoot ("bin\{0}\net8.0-windows\DSTVER.exe" -f $Configuration)
$startedUtc = [DateTime]::UtcNow
$deadlineUtc = $startedUtc.AddSeconds($TotalTimeoutSeconds)

if ([string]::IsNullOrWhiteSpace($env:DOTNET_CLI_HOME)) {
    $env:DOTNET_CLI_HOME = Join-Path $repoRoot "artifacts\dotnet-home"
}
if ([string]::IsNullOrWhiteSpace($env:NUGET_PACKAGES)) {
    $env:NUGET_PACKAGES = Join-Path $HOME ".nuget\packages"
}
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_NOLOGO = "1"
New-Item -ItemType Directory -Force -Path $env:DOTNET_CLI_HOME | Out-Null

function Resolve-DotNetPath {
    if (-not [string]::IsNullOrWhiteSpace($env:DSTVER_DOTNET_PATH)) {
        return (Resolve-Path $env:DSTVER_DOTNET_PATH).Path
    }

    $userDotNet = Join-Path $HOME ".dotnet\dotnet.exe"
    if (Test-Path -LiteralPath $userDotNet) {
        return $userDotNet
    }

    $command = Get-Command dotnet -ErrorAction Stop
    return $command.Source
}

$dotnetPath = Resolve-DotNetPath
$resolvedLogRoot = if ([IO.Path]::IsPathRooted($LogRoot)) {
    [IO.Path]::GetFullPath($LogRoot)
}
else {
    [IO.Path]::GetFullPath((Join-Path $repoRoot $LogRoot))
}

$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$runDir = Join-Path $resolvedLogRoot $timestamp
New-Item -ItemType Directory -Force -Path $runDir | Out-Null
$runDir = (Resolve-Path $runDir).Path

$summary = [ordered]@{
    timestampUtc       = $startedUtc.ToString("O")
    status             = "running"
    configuration      = $Configuration
    repositoryRoot     = $repoRoot
    runDirectory       = $runDir
    dotnetPath         = $dotnetPath
    totalTimeoutSeconds = $TotalTimeoutSeconds
    steps              = @()
}

function Add-StepResult {
    param(
        [string]$Name,
        [string]$Status,
        [string]$LogFile,
        [int]$ExitCode,
        [double]$DurationSeconds,
        [string]$Notes
    )

    $summary.steps += [ordered]@{
        name            = $Name
        status          = $Status
        logFile         = $LogFile
        exitCode        = $ExitCode
        durationSeconds = [Math]::Round($DurationSeconds, 2)
        notes           = $Notes
    }
}

function Stop-ProcessTree {
    param([System.Diagnostics.Process]$Process)

    if ($Process.HasExited) {
        return
    }

    & taskkill.exe /PID $Process.Id /T /F 2>&1 | Out-Null
    try {
        $Process.WaitForExit(5000) | Out-Null
    }
    catch {
        # The process may already have been reaped by taskkill.
    }
}

function Get-EffectiveTimeoutSeconds {
    param([int]$RequestedSeconds)

    $remaining = [int][Math]::Floor(($deadlineUtc - [DateTime]::UtcNow).TotalSeconds)
    if ($remaining -le 0) {
        throw "The total validation timeout of $TotalTimeoutSeconds seconds was reached."
    }

    return [Math]::Max(1, [Math]::Min($RequestedSeconds, $remaining))
}

function ConvertTo-NativeArgumentString {
    param([string[]]$Values)

    return (($Values | ForEach-Object {
        if ($_ -match '[\s"]') {
            '"' + $_.Replace('"', '\"') + '"'
        }
        else {
            $_
        }
    }) -join ' ')
}

function Invoke-ExternalStep {
    param(
        [string]$StepName,
        [string]$LogName,
        [string]$FilePath,
        [string[]]$Arguments,
        [int]$TimeoutSeconds
    )

    $effectiveTimeout = Get-EffectiveTimeoutSeconds $TimeoutSeconds
    $logFile = Join-Path $runDir $LogName
    $start = Get-Date

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $FilePath
    $startInfo.Arguments = ConvertTo-NativeArgumentString $Arguments
    $startInfo.WorkingDirectory = $repoRoot
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    if (-not $process.Start()) {
        throw "Step '$StepName' could not start '$FilePath'."
    }
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()

    $completed = $process.WaitForExit($effectiveTimeout * 1000)
    if (-not $completed) {
        Stop-ProcessTree $process
    }
    else {
        $process.WaitForExit()
    }

    $duration = ((Get-Date) - $start).TotalSeconds
    $stdout = $stdoutTask.GetAwaiter().GetResult()
    $stderr = $stderrTask.GetAwaiter().GetResult()
    @(
        "command=$FilePath $($Arguments -join ' ')"
        "timeoutSeconds=$effectiveTimeout"
        ""
        $stdout
        $stderr
    ) | Set-Content -LiteralPath $logFile -Encoding UTF8

    if (-not $completed) {
        Add-StepResult $StepName "timed-out" $logFile 124 $duration "Process tree terminated after the bounded timeout."
        throw "Step '$StepName' timed out after $effectiveTimeout seconds. See '$logFile'."
    }

    $exitCode = $process.ExitCode
    if ($exitCode -ne 0) {
        Add-StepResult $StepName "failed" $logFile $exitCode $duration "Command failed."
        throw "Step '$StepName' failed with exit code $exitCode. See '$logFile'."
    }

    Add-StepResult $StepName "passed" $logFile 0 $duration "Command completed successfully."
}

function Add-SkippedStep {
    param([string]$Name, [string]$Reason)
    Add-StepResult $Name "skipped" "" 0 0 $Reason
}

$exitCode = 0
$env:DSTVER_OVERLAY_DEBUG = "0"

try {
    Invoke-ExternalStep "dotnet-info" "dotnet-info.log" $dotnetPath @("--info") $StepTimeoutSeconds
    Invoke-ExternalStep "restore" "restore.log" $dotnetPath @("restore", $solutionPath, "--locked-mode", "--nologo", "-v", "minimal") $StepTimeoutSeconds

    $buildBinLog = Join-Path $runDir "build.binlog"
    Invoke-ExternalStep "build" "build.log" $dotnetPath @(
        "build", $solutionPath, "-c", $Configuration, "--no-restore", "--nologo", "-v", "minimal", "-warnaserror", "/bl:$buildBinLog"
    ) $StepTimeoutSeconds

    if ($SkipTests) {
        Add-SkippedStep "test" "Skipped by -SkipTests."
    }
    else {
        $testResultsDir = Join-Path $runDir "test-results"
        New-Item -ItemType Directory -Force -Path $testResultsDir | Out-Null
        $testArguments = @(
            "test", $testsProjectPath, "-c", $Configuration, "--no-build", "--no-restore", "--nologo",
            "--blame-hang", "--blame-hang-timeout", "2m", "--blame-hang-dump-type", "mini",
            "--logger", "console;verbosity=detailed",
            "--logger", "trx;LogFileName=tests.trx",
            "--results-directory", $testResultsDir
        )
        if (-not [string]::IsNullOrWhiteSpace($TestFilter)) {
            $testArguments += @("--filter", $TestFilter)
        }

        Invoke-ExternalStep "test" "test.log" $dotnetPath $testArguments $TestTimeoutSeconds
    }

    if ($SkipRun) {
        Add-SkippedStep "run-smoke" "Skipped by -SkipRun."
    }
    else {
        if (-not (Test-Path -LiteralPath $appExePath)) {
            throw "Built app executable not found at '$appExePath'."
        }

        $runLog = Join-Path $runDir "app-smoke.log"
        $start = Get-Date
        $process = Start-Process -FilePath $appExePath -WorkingDirectory $repoRoot -WindowStyle Hidden -PassThru
        $exited = $process.WaitForExit($AppStartSeconds * 1000)
        $duration = ((Get-Date) - $start).TotalSeconds
        if ($exited) {
            $message = "Process exited during smoke window. ExitCode=$($process.ExitCode)."
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            if ($process.ExitCode -ne 0) {
                Add-StepResult "run-smoke" "failed" $runLog $process.ExitCode $duration $message
                throw "App smoke run failed. See '$runLog'."
            }

            Add-StepResult "run-smoke" "passed" $runLog 0 $duration $message
        }
        else {
            Stop-ProcessTree $process
            $message = "Process remained alive for $AppStartSeconds seconds and was terminated intentionally."
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            Add-StepResult "run-smoke" "passed" $runLog 0 $duration $message
        }
    }

    $summary.status = "success"
}
catch {
    $summary.status = if ($summary.steps | Where-Object { $_.status -eq "timed-out" }) { "timed-out" } else { "failed" }
    $summary.error = $_.Exception.Message
    $exitCode = 1
}
finally {
    $summary.completedUtc = [DateTime]::UtcNow.ToString("O")
    $summary.durationSeconds = [Math]::Round(([DateTime]::UtcNow - $startedUtc).TotalSeconds, 2)
    $summaryPath = Join-Path $runDir "summary.json"
    $summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding UTF8
    Write-Host "Validation status: $($summary.status)"
    Write-Host "Logs: $runDir"
    Write-Host "Summary: $summaryPath"
}

exit $exitCode
