[CmdletBinding()]
param(
    [string]$EvidenceRoot = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$runnerPath = Join-Path $PSScriptRoot "Invoke-BuildSmoke.ps1"
$powerShellPath = Join-Path $PSHOME "powershell.exe"

if (-not (Test-Path -LiteralPath $runnerPath -PathType Leaf)) {
    throw "Validation runner not found at '$runnerPath'."
}
if (-not (Test-Path -LiteralPath $powerShellPath -PathType Leaf)) {
    throw "Windows PowerShell host not found at '$powerShellPath'."
}

if ([string]::IsNullOrWhiteSpace($EvidenceRoot)) {
    $selfTestRoot = Join-Path ([IO.Path]::GetTempPath()) "DSTVER-validation-runner-selftest"
    $selfTestId = "{0}-p{1}-{2}" -f @(
        (Get-Date -Format "yyyyMMdd-HHmmss-fff"),
        $PID,
        [Guid]::NewGuid().ToString("N").Substring(0, 8))
    $EvidenceRoot = Join-Path $selfTestRoot $selfTestId
}
elseif (-not [IO.Path]::IsPathRooted($EvidenceRoot)) {
    $EvidenceRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot $EvidenceRoot))
}
else {
    $EvidenceRoot = [IO.Path]::GetFullPath($EvidenceRoot)
}
New-Item -ItemType Directory -Force -Path $EvidenceRoot -ErrorAction Stop | Out-Null
$EvidenceRoot = (Resolve-Path -LiteralPath $EvidenceRoot).Path

function Invoke-FailureEvidenceCase {
    param(
        [string]$Name,
        [string]$SdkPath,
        [string]$ExpectedFailedStep,
        [bool]$ExpectResolvedSdkPath
    )

    $caseRoot = Join-Path $EvidenceRoot $Name
    New-Item -ItemType Directory -Path $caseRoot -ErrorAction Stop | Out-Null

    $hadSdkOverride = Test-Path Env:DSTVER_DOTNET_PATH
    $previousSdkOverride = $env:DSTVER_DOTNET_PATH
    $hadCliHome = Test-Path Env:DOTNET_CLI_HOME
    $previousCliHome = $env:DOTNET_CLI_HOME
    try {
        $env:DSTVER_DOTNET_PATH = $SdkPath
        $env:DOTNET_CLI_HOME = Join-Path $caseRoot "dotnet-home"
        $childOutput = @(
            & $powerShellPath `
                -NoProfile `
                -ExecutionPolicy Bypass `
                -File $runnerPath `
                -LogRoot $caseRoot `
                -SkipTests `
                -SkipRun 2>&1
        )
        $childExitCode = $LASTEXITCODE
    }
    finally {
        if ($hadSdkOverride) {
            $env:DSTVER_DOTNET_PATH = $previousSdkOverride
        }
        else {
            Remove-Item Env:DSTVER_DOTNET_PATH -ErrorAction SilentlyContinue
        }
        if ($hadCliHome) {
            $env:DOTNET_CLI_HOME = $previousCliHome
        }
        else {
            Remove-Item Env:DOTNET_CLI_HOME -ErrorAction SilentlyContinue
        }
    }

    if ($childExitCode -ne 1) {
        throw "Case '$Name' returned exit code $childExitCode instead of 1. Output: $($childOutput -join ' | ')"
    }

    $runDirectories = @(
        Get-ChildItem -LiteralPath $caseRoot -Directory |
            Where-Object { $_.Name -ne "dotnet-home" }
    )
    if ($runDirectories.Count -ne 1) {
        throw "Case '$Name' produced $($runDirectories.Count) run directories instead of one."
    }

    $summaryPath = Join-Path $runDirectories[0].FullName "summary.json"
    if (-not (Test-Path -LiteralPath $summaryPath -PathType Leaf)) {
        throw "Case '$Name' did not produce '$summaryPath'."
    }
    $summary = Get-Content -LiteralPath $summaryPath -Raw -Encoding UTF8 |
        ConvertFrom-Json
    if ($summary.status -ne "failed") {
        throw "Case '$Name' summary status was '$($summary.status)' instead of 'failed'."
    }
    if ([string]::IsNullOrWhiteSpace($summary.error)) {
        throw "Case '$Name' summary did not record an error."
    }

    $failedSteps = @(
        $summary.steps |
            Where-Object { $_.name -eq $ExpectedFailedStep -and $_.status -eq "failed" }
    )
    if ($failedSteps.Count -ne 1) {
        throw "Case '$Name' did not record one failed '$ExpectedFailedStep' step."
    }
    $failedStep = $failedSteps[0]
    if ($failedStep.exitCode -ne 127) {
        throw "Case '$Name' recorded exit code $($failedStep.exitCode) instead of 127."
    }
    if (-not (Test-Path -LiteralPath $failedStep.logFile -PathType Leaf)) {
        throw "Case '$Name' failed-step log does not exist at '$($failedStep.logFile)'."
    }
    $stepLog = Get-Content -LiteralPath $failedStep.logFile -Raw -Encoding UTF8
    if ($stepLog -notmatch "exceptionType=" -or $stepLog -notmatch "exceptionMessage=") {
        throw "Case '$Name' failed-step log does not contain structured exception evidence."
    }

    $hasResolvedPath = -not [string]::IsNullOrWhiteSpace($summary.dotnetPath)
    if ($hasResolvedPath -ne $ExpectResolvedSdkPath) {
        throw "Case '$Name' resolved-SDK state did not match the expected value."
    }

    return [ordered]@{
        name       = $Name
        status     = "passed"
        runnerExit = $childExitCode
        failedStep = $ExpectedFailedStep
        summary    = $summaryPath
        stepLog    = $failedStep.logFile
    }
}

$missingSdkPath = Join-Path $EvidenceRoot "missing-sdk\dotnet.exe"
$nonExecutableSdkPath = Join-Path $repoRoot "global.json"
$results = @(
    Invoke-FailureEvidenceCase `
        -Name "missing-sdk" `
        -SdkPath $missingSdkPath `
        -ExpectedFailedStep "sdk-resolution" `
        -ExpectResolvedSdkPath $false
    Invoke-FailureEvidenceCase `
        -Name "process-start-exception" `
        -SdkPath $nonExecutableSdkPath `
        -ExpectedFailedStep "dotnet-info" `
        -ExpectResolvedSdkPath $true
)

$selfTestSummary = [ordered]@{
    timestampUtc = [DateTime]::UtcNow.ToString("O")
    status       = "success"
    evidenceRoot = $EvidenceRoot
    cases        = $results
}
$selfTestSummaryPath = Join-Path $EvidenceRoot "self-test-summary.json"
$selfTestSummary |
    ConvertTo-Json -Depth 6 |
    Set-Content -LiteralPath $selfTestSummaryPath -Encoding UTF8

Write-Host "Validation-runner failure-evidence self-test: success"
Write-Host "Evidence: $EvidenceRoot"
Write-Host "Summary: $selfTestSummaryPath"
