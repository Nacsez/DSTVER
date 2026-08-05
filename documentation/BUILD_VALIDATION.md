# Build and Validation Pipeline

Last updated: 2026-08-05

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

# Offline-only fallback when the NuGet vulnerability feed is unreachable
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -SkipNuGetAudit

# Override bounded execution
.\tools\validation\Invoke-BuildSmoke.ps1 -StepTimeoutSeconds 600 -TestTimeoutSeconds 1200 -TotalTimeoutSeconds 1800

# Exercise missing-SDK and native-process-start failure evidence without building
.\tools\validation\Test-BuildSmokeFailureEvidence.ps1
```

NuGet vulnerability auditing is enabled by default. Use `-SkipNuGetAudit` only
when a network restriction prevents the audit feed from loading; the run summary
records `nuGetAuditEnabled: false`. That offline run still restores in locked
mode and builds with warnings as errors, but it does not replace a connected
dependency-vulnerability review before publication.

When PowerShell execution policy blocks direct script invocation, use the explicit `powershell.exe -ExecutionPolicy Bypass -File` form. This is process-scoped and does not change machine policy.

## Evidence

Each run writes under `artifacts/validation/<run-id>/`. The collision-resistant run ID includes
the start timestamp, process ID, and a short random suffix:

- environment, restore, build, test, and startup logs;
- `sdk-resolution.log`, including the selected SDK-host source and any resolution failure;
- MSBuild binary log;
- TRX and hang/blame artifacts when tests run;
- `summary.json`, including status, exit code, duration, timeout, and notes for every step.

The run directory and initial summary state are created before SDK resolution. A missing or
invalid SDK override therefore records a failed `sdk-resolution` step, its log, and a failed
`summary.json`. Native process-start exceptions likewise write the affected step log and exit
code 127 before the runner exits. The runner also rejects missing or zero-test TRX evidence,
treats any early application exit as a startup-smoke failure, terminates timed-out process trees,
and verifies cleanup of the smoke-test process before reporting success. A bounded timeout is
never reported as a pass. `artifacts/` is intentionally excluded from source control.

`Test-BuildSmokeFailureEvidence.ps1` safely exercises the missing-SDK and non-executable-host
paths in child PowerShell processes. It performs no restore, build, test, or application start,
and writes its retained self-test evidence under the operating-system temporary directory unless
`-EvidenceRoot` is supplied.

The latest connected Release run is
`artifacts/validation/20260725-112726-075-p12192-d67cfe79/`. Its `summary.json` records
success with the pinned .NET 8.0.422 host, connected NuGet audit enabled, locked restore,
zero-warning/zero-error Release build, 403 of 403 tests, a verified 5.06-second application
startup smoke, and a total bounded duration of 173.49 seconds.

The latest release-candidate run is
`artifacts/release/DSTVER-0.1.0-beta.6-win-x64-20260805-022726-896/`, built from clean commit
`2b9c445d6dde07aa474783fcc0a87fbd2a1d2ec2`. Its validation summary records a locked restore,
zero-warning/zero-error Release build, 586 of 586 redistributable tests, and a verified
five-second source startup. The separate retained local-fixture run passed 79 of 79 tests and its
startup smoke. Payload validation checked 534 self-contained files and their legal, icon, Help,
native-library, and SHA-256 manifests; the published application started; and the Inno package
passed a real install/start/uninstall smoke cycle with registry and Start Menu cleanup. This
isolated candidate records `nuGetAuditEnabled: false`; the 2026-07-25 evidence above remains the
latest connected dependency audit. Exact divergent-history provenance, selective dispositions,
hashes, and remaining visual/gesture checks are recorded in
[`validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md`](validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md).

The prior beta.5 release-candidate evidence remains under
`artifacts/release/DSTVER-0.1.0-beta.5-win-x64-20260805-011301-487/` and is documented in
[`validation/2026-08-05-beta5-render-parts-installer-validation.md`](validation/2026-08-05-beta5-render-parts-installer-validation.md).

The final beta.5 local-fixture run is
`artifacts/validation/20260805-010938-490-p34020-52752468/`. It passed all 79 local-fixture
tests after the complete 528-test redistributable slice and a 141-test focused interaction gate.
Each runner invocation repeated the locked restore, zero-warning/zero-error Release build, and
verified startup smoke. The prior selective history recovery and affected fixture hashes remain
documented in
[`validation/2026-08-05-local-regression-recovery.md`](validation/2026-08-05-local-regression-recovery.md).

The failure-evidence self-test also passed. Its retained local summary is
`%TEMP%\DSTVER-validation-runner-selftest\20260725-113100-657-p26852-12ef0e10\self-test-summary.json`;
both the missing-SDK and native process-start cases produced the expected failed-step summary
and log rather than disappearing without evidence.

Independent beta-export evidence:

- [public-beta renderer/export/UI hardening validation](validation/2026-07-23-release-hardening-validation.md);
- [synthetic box STL/STEP consumer validation](validation/2026-07-23-beta-export-consumer-validation.md);
- [feature-applied HEB400 STL/STEP consumer validation](validation/2026-07-23-heb400-consumer-validation.md);
- [real-fixture TopPlate countersink STL/STEP consumer validation](validation/2026-07-25-topplate-countersink-consumer-validation.md);
- [public-beta manual release checklist](validation/2026-07-23-beta-release-manual-checklist.md).

The current post-label-amendment consumer files are under
`artifacts/validation/20260725-export-consumers-r5/` and
`artifacts/validation/20260725-heb400-consumers-r9/`, with real compound-countersink evidence
under `artifacts/validation/20260725-topplate-countersink-consumers-r1/`. They describe
validated STL and faceted STEP as faceted models for display and visualization.
FreeCAD 1.0 independently recognized all three STEP files as one valid closed solid and all
three STL files as solid meshes with the expected dimensions. The TopPlate STEP also retained
the measured 57.15 mm entry radius, 50.8 mm shoulder/core radius, and 50.8 mm exit radius.
CuraEngine 5.10 completed ingestion and contour/layer preparation without a mesh-repair
diagnostic; the bare generic definition stopped at export and produced zero-byte G-code, so a
printer-specific G-code pass is not claimed.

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

## Manual UI release matrix

Use the focused [`UI validation checklist`](UI_VALIDATION_CHECKLIST.md) for the complete
System/Light/Dark/High Contrast state matrix and screenshot naming guidance.

Run the release candidate at 100%, 150%, and 200% display scaling with every supported UI font
from 8 through 18 point in both Comfortable and Compact density. Include a live
18-Comfortable -> 8-Compact -> 18-Comfortable transition. At minimum,
default, and maximized window sizes, verify:

- command captions are complete or the whole command is moved into ribbon overflow;
- Render Mode cycles Translucent Blue, Light Grey, Colored Faces, and Metal without changing
  Overlay; Overlays and `Ctrl+H` independently toggle only the yellow visible and blue hidden
  contour highlights without changing the current surface mode;
- all four viewport HUD rows are separate, with a long selected filename wrapped and readable;
- Header Info, DSTV, and Export tab captions remain complete, including when tabs use multiple rows;
- the DSTV search label/count never overlaps its full-width query field;
- Settings rows/footer/preview, Command Search shortcuts, DSTV line numbers, Parts List alerts,
  filters, rows, headers, and both status/progress-bar rows do not clip; constrained content is
  reachable by wrapping or scrolling;
- Reprocess retains the current camera angle, target, and zoom, while Reset View alone
  restores the home orientation and fitted zoom.
- on a cold HEB/I-section selection, a coherent nominal profile appears first, the status-bar
  geometry progress indicator continues animating, and orbit/resize/render-mode/file-selection
  input remains responsive until the detailed shape replaces it;
- with at least 12 imported parts pre-rendering, the tree selection remains under user control,
  footer completed/total progress stays visible, and selecting a queued part promptly shows its
  nominal preview;
- after selecting every processed part twice, each prior detailed shape returns from its
  retained loaded-part result without a `PROCESSED -> PROCESSING -> PROCESSED` transition or
  another CPU build; Reprocess still performs an intentional rebuild of only that part;
- all eight render-mode/Overlay combinations preserve the part, camera, processing state, and
  cached result. Colored Faces follows surface normals rather than position, and Metal has a
  distinct stable shaded/specular response at every camera angle;
- with Overlay enabled, semantic contours use distinct yellow visible and blue hidden styles;
  with Overlay either enabled or disabled, KO/PU geometry markings and SI/Sn text markings retain
  their separate theme-aware colors and remain legible at front, isometric, and grazing angles;
- the TopPlate/BasePlate compound countersink fixtures visibly open at the larger entry diameter,
  taper to the smaller through core, and do not show a flat annular cover over the cone.

For the beta exchange gate, regenerate final-candidate STL and faceted STEP after any geometry or
metadata change. These outputs are faceted models intended for display and visualization.
Open STEP in FreeCAD with shaded display and open STL in Cura. Confirm one closed component, no
repair/overlap warning, and recognizable overall NC1 appearance when Cura applies a uniform 20%
scale. Record the source SHA-256, output SHA-256, application/consumer versions, and screenshots
or logs. Use a resolved printer/material/quality profile before recording a printer-specific
G-code result.

Capture the display scale, font, density, window size, and a screenshot for any failure so the
layout can be reproduced without requiring a second manual transcription. Retain at least one
representative passing screenshot for each UI surface group as sign-off evidence.
