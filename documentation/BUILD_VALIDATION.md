# Build and validation pipeline

Last updated: 2026-11-19

The canonical repository-local validation entry point is:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release
```

The runner checks PATH and the user-local host for the SDK pinned by `global.json`. An explicit
`DSTVER_DOTNET_PATH` takes priority. It restores locked dependencies, builds with
warnings as errors, runs bounded tests with hang evidence, starts the application briefly, and
verifies process cleanup. It retains logs and a machine-readable result even for many early
tool-resolution or native-process-start failures.

Current milestone and test-package status is in [`PROJECT_STATUS.md`](PROJECT_STATUS.md). Exact
counts, commits, hashes, machine details, and results belong in immutable dated records under
[`validation/`](validation/), not in this procedural guide.

## Common commands

```powershell
# Complete local Release gate
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release

# On a workstation with a supported driver, require a real core context and first swapped frame
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -VerifyOpenGl -AppStartSeconds 8

# Redistributable tests only (no local-provenance fixtures)
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -TestFilter "FixtureSource!=Local"

# Focus a suite while developing
dotnet test .\tests\DSTVER.Tests\DSTVER.Tests.csproj -c Release --filter "FullyQualifiedName~RelevantTests"

# Build without tests or application startup
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -SkipTests -SkipRun

# Offline fallback when the NuGet advisory service cannot be reached
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -SkipNuGetAudit

# Override bounded execution for a known slow authorized fixture set
.\tools\validation\Invoke-BuildSmoke.ps1 -StepTimeoutSeconds 600 -TestTimeoutSeconds 1200 -TotalTimeoutSeconds 1800

# Exercise missing-SDK and native-process-start failure evidence without building
.\tools\validation\Test-BuildSmokeFailureEvidence.ps1
```

PowerShell execution-policy restrictions can be handled with the explicit
`powershell.exe -NoProfile -ExecutionPolicy Bypass -File` form. This changes only the launched
process and does not modify machine policy.

## What a passing run proves

The bounded runner requires all enabled steps to succeed:

1. a usable pinned .NET host is resolved;
2. packages restore in locked mode;
3. the selected configuration builds with zero warnings and errors;
4. the requested test filter produces a real TRX with at least one passing test and no failures;
5. the application remains alive for the startup interval rather than exiting early; and
6. the smoke process and descendants are gone before success is reported.

With `-VerifyOpenGl` the startup step also writes `opengl.log`. It requires a core profile,
a depth buffer and a nonempty viewport presenting its first frame with a clean GL error state.
The log captures the actual driver version, renderer, runtime, GLSL version and context fallback.

A timeout is a failure, not a pass. A zero-test filter, missing/empty TRX, nonempty export alone,
or plausible screenshot alone is not evidence of the corresponding behavior contract.

## Evidence layout

Every run writes to a collision-resistant directory below `artifacts/validation/<run-id>/`:

- environment, SDK resolution, restore, build, test, and startup logs;
- an MSBuild binary log;
- TRX plus hang/blame artifacts when tests run; and
- `summary.json` with status, exit code, duration, timeout, and notes for every step.

The directory and initial summary are created before SDK resolution. Process-start exceptions
are recorded with the affected step and exit code 127. These machine-local artifacts are ignored
by Git. A milestone record under `documentation/validation/` should capture the exact commit,
commands, SDK, filter/counts, durations, fixture hashes/provenance, artifact checksums, manual
checks, and unresolved gates without committing raw customer data or logs.

## Dependency advisory policy

NuGet audits direct and transitive packages. Connected restore treats a reported vulnerability
or an unavailable advisory source as an error. For an independent advisory inventory run
`dotnet package list --project DSTVER.sln --vulnerable --include-transitive --format json`. Use `-SkipNuGetAudit` only when network
policy or an unavailable advisory feed blocks the query. The summary records
`nuGetAuditEnabled: false`; the remaining locked restore/build/test/startup evidence is still
useful for development, but that run does not satisfy the connected advisory requirement for a
publication release candidate.

## Fixture policy

Tests marked `FixtureSource=Local` use project/customer-like NC1 evidence retained only on
authorized machines pending provenance review. CI runs the redistributable slice:

```powershell
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -TestFilter "FixtureSource!=Local"
```

Milestone validation should also run the local slice where authorized and record hashes and
counts without publishing fixture contents. Never rewrite fixed-field NC1 whitespace to make a
fixture easier to store or review.

## Diagnostic logging

High-volume overlay/geometry traces default to off. Opt in explicitly:

```powershell
$env:DSTVER_OVERLAY_DEBUG = "1"
$env:DSTVER_OVERLAY_DEBUG_PROFILE = "I,L"
$env:DSTVER_OVERLAY_DEBUG_LOG_PATH = "C:\tmp\dstver-overlay-logs"
```

Without a custom path, opt-in traces are written below the operating-system temporary directory,
not the repository. Logs should identify source/options identity, processing generation, cache
decision, topology/operation result, and failure cause while avoiding proprietary source content
unless the maintainer explicitly needs it for a protected local investigation.

## Validation ladder

Use evidence proportional to risk:

1. Run focused unit/contract tests while developing.
2. Run the complete applicable test assembly and warning-as-error build before handoff.
3. Run the bounded Release pipeline for an integration checkpoint.
4. Exercise relevant scenarios in [`UI_VALIDATION_CHECKLIST.md`](UI_VALIDATION_CHECKLIST.md)
   for visible UI, OpenGL, accessibility, live-setting, gesture, and target-driver changes.
5. Use [`RELEASE_PACKAGING.md`](RELEASE_PACKAGING.md) for a self-contained test package.
6. Apply every gate in [`../RELEASE_POLICY.md`](../RELEASE_POLICY.md) to the exact artifact set
   before calling it a publication release candidate.

Geometry or exchange changes additionally require independent consumer and dimension evidence.
See the chronological records under `documentation/validation/` for examples; do not copy an
older result forward after changing source, geometry, serialization, metadata, or dependencies.
