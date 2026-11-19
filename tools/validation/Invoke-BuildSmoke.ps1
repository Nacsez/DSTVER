[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [string]$LogRoot = ".\artifacts\validation",
    [int]$StepTimeoutSeconds = 900,
    [int]$TestTimeoutSeconds = 1200,
    [int]$TotalTimeoutSeconds = 1800,
    [ValidateRange(1, 86400)]
    [int]$AppStartSeconds = 5,
    [string]$TestFilter = "",
    [switch]$VerifyOpenGl,
    [switch]$SkipNuGetAudit,
    [switch]$SkipTests,
    [switch]$SkipRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$solutionPath = "DSTVER.sln"
$testsProjectPath = "tests\DSTVER.Tests\DSTVER.Tests.csproj"
$startedUtc = [DateTime]::UtcNow
$deadlineUtc = $startedUtc.AddSeconds($TotalTimeoutSeconds)

$resolvedLogRoot = if ([IO.Path]::IsPathRooted($LogRoot)) {
    [IO.Path]::GetFullPath($LogRoot)
}
else {
    [IO.Path]::GetFullPath((Join-Path $repoRoot $LogRoot))
}

$timestamp = Get-Date -Format "yyyyMMdd-HHmmss-fff"
$runId = "{0}-p{1}-{2}" -f @(
    $timestamp,
    $PID,
    [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $resolvedLogRoot | Out-Null
$runDir = Join-Path $resolvedLogRoot $runId
New-Item -ItemType Directory -Path $runDir -ErrorAction Stop | Out-Null
$runDir = (Resolve-Path $runDir).Path

$summary = [ordered]@{
    timestampUtc       = $startedUtc.ToString("O")
    status             = "running"
    configuration      = $Configuration
    repositoryRoot     = $repoRoot
    runDirectory       = $runDir
    dotnetPath         = $null
    dotnetPathSource   = $null
    nuGetAuditEnabled  = -not $SkipNuGetAudit
    verifyOpenGl       = [bool]$VerifyOpenGl
    testCount          = $null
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

function Update-LatestStepResult {
    param(
        [string]$Name,
        [string]$Status,
        [int]$ExitCode,
        [string]$Notes
    )

    for ($index = $summary.steps.Count - 1; $index -ge 0; $index--) {
        if ($summary.steps[$index].name -ne $Name) {
            continue
        }

        $summary.steps[$index].status = $Status
        $summary.steps[$index].exitCode = $ExitCode
        $summary.steps[$index].notes = $Notes
        return
    }

    throw "Cannot update step '$Name' because it has not been recorded."
}

function Initialize-SdkEnvironment {
    $stepName = "sdk-resolution"
    $logFile = Join-Path $runDir "sdk-resolution.log"
    $start = Get-Date

    try {
        if ([string]::IsNullOrWhiteSpace($env:DOTNET_CLI_HOME)) {
            $env:DOTNET_CLI_HOME = Join-Path $repoRoot "artifacts\dotnet-home"
        }
        if ([string]::IsNullOrWhiteSpace($env:NUGET_PACKAGES)) {
            $env:NUGET_PACKAGES = Join-Path $HOME ".nuget\packages"
        }
        $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
        $env:DOTNET_NOLOGO = "1"
        New-Item -ItemType Directory -Force -Path $env:DOTNET_CLI_HOME -ErrorAction Stop |
            Out-Null

        $resolution = & (Join-Path $repoRoot "tools\Resolve-DotNetHost.ps1")
        $summary.dotnetPath = $resolution.Path
        $summary.dotnetPathSource = $resolution.Source
        $duration = ((Get-Date) - $start).TotalSeconds
        $notes = ".NET SDK host resolved from $($resolution.Source)."
        @(
            "status=passed"
            "source=$($resolution.Source)"
            "resolvedPath=$($resolution.Path)"
            "dotnetCliHome=$($env:DOTNET_CLI_HOME)"
            "nugetPackages=$($env:NUGET_PACKAGES)"
        ) | Set-Content -LiteralPath $logFile -Encoding UTF8
        Add-StepResult $stepName "passed" $logFile 0 $duration $notes
        return $resolution.Path
    }
    catch {
        $duration = ((Get-Date) - $start).TotalSeconds
        $exception = $_.Exception
        $requestedOverride = if ([string]::IsNullOrWhiteSpace($env:DSTVER_DOTNET_PATH)) {
            "<not set>"
        }
        else {
            $env:DSTVER_DOTNET_PATH
        }
        $message =
            ".NET SDK host resolution failed. " +
            "$($exception.GetType().FullName): $($exception.Message)"
        @(
            "status=failed"
            "requestedOverride=$requestedOverride"
            "dotnetCliHome=$($env:DOTNET_CLI_HOME)"
            "nugetPackages=$($env:NUGET_PACKAGES)"
            "exceptionType=$($exception.GetType().FullName)"
            "exceptionMessage=$($exception.Message)"
        ) | Set-Content -LiteralPath $logFile -Encoding UTF8
        Add-StepResult $stepName "failed" $logFile 127 $duration $message
        throw "$message See '$logFile'."
    }
}

function Stop-ProcessTree {
    param([System.Diagnostics.Process]$Process)

    if ($Process.HasExited) {
        return $true
    }

    try {
        $Process.Kill($true)
    }
    catch {
        # Fall through to taskkill for runtimes or process states that reject Kill(true).
    }

    if (-not $Process.HasExited) {
        try {
            & taskkill.exe /PID $Process.Id /T /F 2>&1 | Out-Null
        }
        catch {
            # Verification below is authoritative; taskkill can race normal process exit.
        }
    }

    if (-not $Process.HasExited) {
        try {
            $Process.Kill()
        }
        catch {
            # Stop-Process is the final Windows PowerShell fallback below.
        }
    }

    if (-not $Process.HasExited) {
        try {
            Stop-Process -Id $Process.Id -Force -ErrorAction Stop
        }
        catch {
            # Verification below reports an explicit failure if every mechanism fails.
        }
    }

    try {
        if (-not $Process.HasExited) {
            $Process.WaitForExit(5000) | Out-Null
        }
        $Process.Refresh()
        return $Process.HasExited
    }
    catch {
        return $false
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

function Get-TrxTotalTestCount {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Expected TRX result was not written to '$Path'."
    }

    [xml]$document = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop
    $counters = $document.SelectSingleNode(
        "/*[local-name()='TestRun']/*[local-name()='ResultSummary']/*[local-name()='Counters']")
    if ($null -eq $counters) {
        throw "TRX result '$Path' does not contain a ResultSummary/Counters element."
    }

    $totalText = $counters.GetAttribute("total")
    $total = 0
    if (-not [int]::TryParse($totalText, [ref]$total)) {
        throw "TRX result '$Path' has an invalid total test count '$totalText'."
    }
    return $total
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

    $process = [System.Diagnostics.Process]::new()
    try {
        $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
        $startInfo.FileName = $FilePath
        $startInfo.Arguments = ConvertTo-NativeArgumentString $Arguments
        $startInfo.WorkingDirectory = $repoRoot
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        $startInfo.RedirectStandardOutput = $true
        $startInfo.RedirectStandardError = $true
        $process.StartInfo = $startInfo
        if (-not $process.Start()) {
            throw [InvalidOperationException]::new(
                "System.Diagnostics.Process.Start returned false.")
        }
    }
    catch {
        $duration = ((Get-Date) - $start).TotalSeconds
        $exception = $_.Exception
        $message =
            "Step '$StepName' could not start '$FilePath'. " +
            "$($exception.GetType().FullName): $($exception.Message)"
        @(
            "command=$FilePath $($Arguments -join ' ')"
            "timeoutSeconds=$effectiveTimeout"
            "status=failed"
            "exceptionType=$($exception.GetType().FullName)"
            "exceptionMessage=$($exception.Message)"
        ) | Set-Content -LiteralPath $logFile -Encoding UTF8
        Add-StepResult $StepName "failed" $logFile 127 $duration $message
        $process.Dispose()
        throw "$message See '$logFile'."
    }
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()

    $completed = $process.WaitForExit($effectiveTimeout * 1000)
    $terminationVerified = $true
    if (-not $completed) {
        $terminationVerified = Stop-ProcessTree $process
    }
    else {
        $process.WaitForExit()
    }

    $duration = ((Get-Date) - $start).TotalSeconds
    if ($completed -or $terminationVerified) {
        $stdout = $stdoutTask.GetAwaiter().GetResult()
        $stderr = $stderrTask.GetAwaiter().GetResult()
    }
    else {
        $stdout = "Standard output collection was abandoned because process termination could not be verified."
        $stderr = "Standard error collection was abandoned because process termination could not be verified."
    }
    @(
        "command=$FilePath $($Arguments -join ' ')"
        "timeoutSeconds=$effectiveTimeout"
        ""
        $stdout
        $stderr
    ) | Set-Content -LiteralPath $logFile -Encoding UTF8

    if (-not $completed) {
        $timeoutNotes = if ($terminationVerified) {
            "Timed-out process termination was verified after the bounded timeout."
        }
        else {
            "Process termination could not be verified after the bounded timeout; manual cleanup may be required."
        }
        Add-StepResult $StepName "timed-out" $logFile 124 $duration $timeoutNotes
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
$dotnetPath = $null
$env:DSTVER_OVERLAY_DEBUG = "0"

try {
    if ($VerifyOpenGl -and $SkipRun) {
        throw "-VerifyOpenGl requires the application startup step."
    }
    $dotnetPath = Initialize-SdkEnvironment
    $env:DOTNET_ROOT_X64 = Split-Path -Parent $dotnetPath
    Invoke-ExternalStep "dotnet-info" "dotnet-info.log" $dotnetPath @("--info") $StepTimeoutSeconds
    $restoreArguments = @("restore", $solutionPath, "--locked-mode", "--nologo", "-v", "minimal")
    if ($SkipNuGetAudit) {
        $restoreArguments += "-p:NuGetAudit=false"
    }
    Invoke-ExternalStep "restore" "restore.log" $dotnetPath $restoreArguments $StepTimeoutSeconds

    $buildBinLog = Join-Path $runDir "build.binlog"
    $buildArguments = @(
        "build", $solutionPath, "-c", $Configuration, "--no-restore", "--nologo", "-v", "minimal", "-warnaserror", "/bl:$buildBinLog"
    )
    if ($SkipNuGetAudit) {
        $buildArguments += "-p:NuGetAudit=false"
    }
    Invoke-ExternalStep "build" "build.log" $dotnetPath $buildArguments $StepTimeoutSeconds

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
        if ($SkipNuGetAudit) {
            $testArguments += "-p:NuGetAudit=false"
        }

        Invoke-ExternalStep "test" "test.log" $dotnetPath $testArguments $TestTimeoutSeconds

        $trxPath = Join-Path $testResultsDir "tests.trx"
        try {
            $totalTests = Get-TrxTotalTestCount $trxPath
            $summary.testCount = $totalTests
            if ($totalTests -le 0) {
                throw "TRX result '$trxPath' recorded zero tests."
            }
            Update-LatestStepResult `
                "test" `
                "passed" `
                0 `
                "Command completed successfully; TRX recorded $totalTests test(s)."
            "trxTotalTests=$totalTests" |
                Add-Content -LiteralPath (Join-Path $runDir "test.log") -Encoding UTF8
        }
        catch {
            $message = "Test evidence validation failed: $($_.Exception.Message)"
            $message |
                Add-Content -LiteralPath (Join-Path $runDir "test.log") -Encoding UTF8
            Update-LatestStepResult "test" "failed" 126 $message
            throw $message
        }
    }

    if ($SkipRun) {
        Add-SkippedStep "run-smoke" "Skipped by -SkipRun."
    }
    else {
        $runLog = Join-Path $runDir "app-smoke.log"
        $start = Get-Date
        [xml]$buildProps = Get-Content -Raw -LiteralPath (Join-Path $repoRoot "Directory.Build.props")
        $framework = $buildProps.SelectSingleNode("/Project/PropertyGroup/TargetFramework").InnerText
        $appExePath = Join-Path $repoRoot ("bin\{0}\{1}\DSTVER.exe" -f $Configuration, $framework)
        if (-not (Test-Path -LiteralPath $appExePath)) {
            $message = "Built app executable not found at '$appExePath'."
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            Add-StepResult "run-smoke" "failed" $runLog 127 0 $message
            throw $message
        }

        try {
            $effectiveSmokeSeconds = Get-EffectiveTimeoutSeconds $AppStartSeconds
        }
        catch {
            $message = "Application smoke could not start: $($_.Exception.Message)"
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            Add-StepResult "run-smoke" "timed-out" $runLog 124 0 $message
            throw $message
        }
        if ($effectiveSmokeSeconds -lt $AppStartSeconds) {
            $message =
                "Only $effectiveSmokeSeconds second(s) remained before the total validation " +
                "deadline; the required $AppStartSeconds-second application smoke was not started."
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            Add-StepResult "run-smoke" "timed-out" $runLog 124 0 $message
            throw $message
        }

        try {
            if ($VerifyOpenGl) {
                $graphicsLog = Join-Path $runDir "opengl.log"
                $env:DSTVER_OVERLAY_DEBUG = "1"
                $env:DSTVER_OVERLAY_DEBUG_LOG_PATH = $graphicsLog
            }
            $process = Start-Process `
                -FilePath $appExePath `
                -WorkingDirectory $repoRoot `
                -WindowStyle Hidden `
                -PassThru `
                -ErrorAction Stop
        }
        catch {
            $duration = ((Get-Date) - $start).TotalSeconds
            $message =
                "Application process could not start. " +
                "$($_.Exception.GetType().FullName): $($_.Exception.Message)"
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            Add-StepResult "run-smoke" "failed" $runLog 127 $duration $message
            throw "Application smoke process could not start. See '$runLog'."
        }

        $exited = $process.WaitForExit($effectiveSmokeSeconds * 1000)
        $duration = ((Get-Date) - $start).TotalSeconds
        if ($exited) {
            $message = "Process exited during smoke window. ExitCode=$($process.ExitCode)."
            $message | Set-Content -LiteralPath $runLog -Encoding UTF8
            $reportedExitCode = if ($process.ExitCode -eq 0) { 125 } else { $process.ExitCode }
            Add-StepResult "run-smoke" "failed" $runLog $reportedExitCode $duration $message
            throw "App exited before the $AppStartSeconds-second smoke window completed. See '$runLog'."
        }
        else {
            $terminationVerified = Stop-ProcessTree $process
            if ($terminationVerified) {
                $message =
                    "Process remained alive for $effectiveSmokeSeconds seconds and verified " +
                    "termination completed intentionally."
                if ($VerifyOpenGl) {
                    $capabilities = Select-String -LiteralPath $graphicsLog -SimpleMatch "[DSTV-OPENGL-CAPABILITIES]" -ErrorAction SilentlyContinue | Select-Object -First 1
                    $firstFrame = Select-String -LiteralPath $graphicsLog -SimpleMatch "[DSTV-OPENGL-FIRST-FRAME]" -ErrorAction SilentlyContinue | Select-Object -First 1
                    if (-not $capabilities -or $capabilities.Line -notmatch 'ProfileMask=1;' -or
                        $capabilities.Line -notmatch 'DepthBits=[1-9]\d*;' -or -not $firstFrame -or
                        $firstFrame.Line -notmatch 'Width=[1-9]\d*; Height=[1-9]\d*; GlError=NoError') {
                        $message = "The application did not present a verified OpenGL core frame. See '$graphicsLog'."
                        $message | Set-Content -LiteralPath $runLog -Encoding UTF8
                        Add-StepResult "run-smoke" "failed" $runLog 126 $duration $message
                        throw $message
                    }
                    $message += [Environment]::NewLine + $capabilities.Line + [Environment]::NewLine + $firstFrame.Line
                }
                $message | Set-Content -LiteralPath $runLog -Encoding UTF8
                Add-StepResult "run-smoke" "passed" $runLog 0 $duration $message
            }
            else {
                $message =
                    "Process remained alive for $effectiveSmokeSeconds seconds, but termination " +
                    "could not be verified; manual cleanup may be required."
                $message | Set-Content -LiteralPath $runLog -Encoding UTF8
                Add-StepResult "run-smoke" "failed" $runLog 128 $duration $message
                throw "Application smoke cleanup could not be verified. See '$runLog'."
            }
        }
    }

    $summary.status = "success"
}
catch {
    $exception = $_.Exception
    $hasRecordedFailure = @(
        $summary.steps |
            Where-Object { $_.status -eq "failed" -or $_.status -eq "timed-out" }
    ).Count -gt 0
    if (-not $hasRecordedFailure) {
        $runnerLog = Join-Path $runDir "runner-error.log"
        $message =
            "Unhandled validation-runner failure. " +
            "$($exception.GetType().FullName): $($exception.Message)"
        @(
            "status=failed"
            "exceptionType=$($exception.GetType().FullName)"
            "exceptionMessage=$($exception.Message)"
        ) | Set-Content -LiteralPath $runnerLog -Encoding UTF8
        Add-StepResult "runner" "failed" $runnerLog 1 0 $message
    }
    $summary.status = if ($summary.steps | Where-Object { $_.status -eq "timed-out" }) { "timed-out" } else { "failed" }
    $summary.error = $exception.Message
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
