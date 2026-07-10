# Build and Validation Pipeline

Last updated: 2026-07-09

The canonical repository-local validation entry point is:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1
```

The runner resolves the pinned user-local .NET SDK first, restores in locked mode, builds with warnings as errors, runs bounded tests with hang evidence, and performs a five-second application startup check. Overlay geometry logging is disabled unless a caller explicitly opts in.

## Common commands

```powershell
# Release validation
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release

# Redistributable tests only (no local-provenance fixtures)
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -TestFilter "FixtureSource!=Local"

# Build without tests or application startup
.\tools\validation\Invoke-BuildSmoke.ps1 -SkipTests -SkipRun

# Override bounded execution
.\tools\validation\Invoke-BuildSmoke.ps1 -StepTimeoutSeconds 600 -TestTimeoutSeconds 1200 -TotalTimeoutSeconds 1800
```

When PowerShell execution policy blocks direct script invocation, use the explicit `powershell.exe -ExecutionPolicy Bypass -File` form. This is process-scoped and does not change machine policy.

## Evidence

Each run writes under `artifacts/validation/<timestamp>/`:

- environment, restore, build, test, and startup logs;
- MSBuild binary log;
- TRX and hang/blame artifacts when tests run;
- `summary.json`, including status, exit code, duration, timeout, and notes for every step.

The runner terminates a timed-out process tree and records `timed-out`; a bounded timeout is never reported as a pass. `artifacts/` is intentionally excluded from source control.

## Fixture policy

Tests marked `FixtureSource=Local` use project/customer-like NC1 evidence retained locally pending provenance review. CI runs redistributable synthetic and standard-derived tests. Milestone validation runs both suites locally and records fixture SHA-256 hashes without publishing the fixture contents.

## Logging policy

`DSTVER_OVERLAY_DEBUG` defaults to off, including Debug builds. Opt in explicitly:

```powershell
$env:DSTVER_OVERLAY_DEBUG = "1"
$env:DSTVER_OVERLAY_DEBUG_PROFILE = "I,L"
$env:DSTVER_OVERLAY_DEBUG_LOG_PATH = "C:\tmp\dstver-overlay-logs"
```

Without a custom path, opt-in logs are written below the operating-system temporary directory, never the repository.
