# Viewport and export integration validation

Validation date: 2026-08-11

Remote source commit: `8c522a80f288f5052f0044a2fd92e86c7fc68314`

Retained geometry merge: `3792d29c3b4f52c31983ffa55fe6f63f43e20963`

Reviewed integration commit: `65d483b8f1d655852e8eff20b6dd6852ddfe2af8`

Candidate branch: `agent/review-remote-20260811`

No release package, installer, tag, pull request, or remote branch was created by this review.
Machine-local logs remain ignored by Git.

## Repository reconciliation

GitHub authentication was verified through the credential-backed `gh` session. `origin` was
fetched with pruning, local `main` was fast-forwarded to `origin/main`, and ancestry checks
confirmed that the prior non-plate through-hole work remained present through merge commit
`3792d29`.

The only new mainline commit after that merge was `8c522a8`, **add viewport and export workflow
improvements**. GitHub Actions CI run
[`31358822302`](https://github.com/Nacsez/DSTVER/actions/runs/31358822302) completed successfully
for that exact SHA on the `push` event.

## Reviewed remote additions

The useful remote additions were retained:

- opt-in six-axis Directional Arrows while the clickable Classic cube remains default;
- persisted orientation-widget sizes 1-5, with size 3 retaining the earlier footprint;
- an independent nearest-face HUD line;
- a drag-aware viewport context menu with session-only Remove, six face views, and Reset View;
- themed Clear All confirmation plus explicit final-tree repaint;
- a Settings Export tab with PNG/JPEG/BMP screenshot defaults and finite safe naming presets;
- naming tokens for source filename, date/time, and all supported NC1 header fields;
- Project Explorer Up/Down navigation, dialog/HUD measurement improvements, expanded Help, and
  regression coverage.

The previously reconciled AntdUI Best Fit cache reset was unchanged by `8c522a8` and remains in
place with fail-open diagnostics and tests.

## Review findings and corrections

The remote commit passed its existing tests, but source and interaction review found the
following regressions. They were corrected without changing the render-surface/Overlay contract,
processing/cache ownership, icon assets, Parts List drag model, marking layers, or physical
geometry.

1. **Export disclosure was editable at the final boundary.** The generated default carried the
   required beta suffix, but a user could remove it in the Save dialog. Final STL and STEP/STP
   destinations are now normalized after dialog acceptance, idempotently preserve the directory
   and STEP/STP extension choice, and re-check Windows reserved names after final truncation.
2. **Normalized export overwrite could bypass the native prompt.** If the user selected a new
   undisclosed name whose normalized disclosed target already existed, the original dialog had
   not prompted for that target. The route now asks for explicit themed replacement confirmation
   before constructing the export request or entering write state. Cancellation preserves the
   existing file.
3. **Settings had been changed to a fixed dialog.** The normal sizable frame and resize grip are
   restored. Every tab retains explicit scroll extents, the DPI-aware minimum is capped to the
   current monitor, and actual bounds are constrained on initial show and DPI transitions without
   interfering with ordinary resize or snap behavior.
4. **Two Settings measurements only grew.** The preview button and Export help row now recompute
   from current metrics, so an 18 pt Comfortable to 8 pt Compact transition shrinks cleanly on the
   same form instance.
5. **Right drags were inconsistent across viewport child controls.** Drags beginning over the HUD
   or overlay controls now enter the same camera-pan path as drags on the OpenGL surface. A
   stationary right press remains a context-menu gesture.
6. **The large Classic cube created an orbit dead zone.** A cube press remains a click candidate
   inside the DPI-aware threshold, then promotes to normal orbit using only the latest pointer
   delta so the camera does not jump.
7. **Help and changelog text normalized regressions.** Fixed-size Settings claims, a nonexistent
   screenshot-size setting, and exhaustive-looking preset examples were corrected. Help now
   explains resizable/scrollable Settings, representative presets, final suffix enforcement, and
   replacement confirmation.

No additional viewport, Overlay, Classic/Directional Arrows, or prior geometry regression was
found in the holistic diff review.

## Automated evidence

SDK: .NET `8.0.422`

### Unmodified remote-state gate

Before applying review corrections, the exact `8c522a8` working tree passed:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-013424-228-p18600-ea4c886f/`

Result: connected audit, locked restore, zero-warning Release build, 736/736 tests, five-second
startup, and verified cleanup passed in 202.49 seconds. `summary.json` SHA-256:
`534c73d63d6de20949708df7441ce68cafdb5d74a29c8bac6d101030842931f1`.

This result established a reproducible remote baseline; it did not negate the interaction issues
found through review.

### Focused integration gate

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" test `
  .\tests\DSTVER.Tests\DSTVER.Tests.csproj `
  -c Release --no-restore `
  --filter "FullyQualifiedName~ExportFileNamingTests|FullyQualifiedName~HelpExportContentTests|FullyQualifiedName~HelpKnowledgeBaseShellTests|FullyQualifiedName~ViewportContextInteractionTests|FullyQualifiedName~CameraIntegrationTests|FullyQualifiedName~OrientationWidgetCoreTests|FullyQualifiedName~OrientationWidgetIntegrationTests|FullyQualifiedName~CameraInteractionMathTests|FullyQualifiedName~ResponsiveSurfaceLayoutTests|FullyQualifiedName~ResponsiveSurfaceTests|FullyQualifiedName~SettingsPersistenceTests"
```

Result: 220 passed, 0 failed, 0 skipped.

### Final canonical Release gate

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-020505-959-p52696-0e14dfde/`

The machine-readable summary records:

- connected NuGet vulnerability audit enabled;
- locked restore passed;
- warnings-as-errors Release build passed with zero warnings and errors;
- 763/763 tests passed;
- the application remained alive for five seconds; and
- intentional termination and descendant cleanup were verified.

Total duration: 163.99 seconds.

`summary.json` SHA-256:
`56ced5f637998823f607b8870409ab415b92c14adffd2a667b4024070bf37526`.

The first complete repaired-state gate, before the final overwrite/DPI/shrink regressions were
added, is retained as intermediate positive evidence under
`artifacts/validation/20260811-015511-774-p44544-0a341225/`; it passed 759/759 tests. The final
763-test gate above is authoritative for the implementation commit.

## Manual checks still required

Automated tests do not claim framebuffer, native-dialog, monitor, or external-consumer behavior.
Before packaging this candidate:

1. exercise Classic and Directional Arrows at sizes 1-5, the nearest-face HUD, cube click/orbit
   promotion, stationary right-click, and right-drag over both the render surface and HUD;
2. resize and snap Settings while cycling 8 pt/18 pt, Compact/Comfortable, 100%/150%/200% DPI,
   System/Light/Dark themes, and available viewport backgrounds, including a monitor move;
3. save PNG, JPEG, and BMP screenshots and verify signatures, pixel dimensions, naming presets,
   header-token fallbacks, persistence, and replacement prompts;
4. export STL, STEP, and STP after manually editing the filename, verify the enforced suffix and
   redirected-target confirmation, and reopen outputs in independent consumers;
5. verify all four surface modes with Overlays off and on for marked plate and non-plate I/U/M
   fixtures on target OpenGL drivers; and
6. build a fresh self-contained beta installer, then repeat payload/legal/hash and disposable
   install/start/uninstall checks on an offline target.

No customer fixture content or raw validation log is committed by this record.
