# DSTVER 0.1.0-beta.5 render/Parts interaction and installer validation

- Date: 2026-08-05
- Source branch: `integration/beta2-icons`
- Package source commit: `5fe1156eac12c2b167564665ccd62c747133bf53`
- Package source state: clean
- Runtime: Windows x64, self-contained .NET 8
- SDK: 8.0.422
- Installer compiler: Inno Setup 6

## Scope and history boundary

This ready pass corrects two local interaction regressions without fetching, pulling, merging,
cherry-picking, rebasing, or otherwise incorporating the newer remote work.

Local history confirmed that checkpoints `9c1e23d` and `0e0984f` kept the translucent/X-ray
surface, contour overlay, and marking passes independent. Commit `fb401a0` later combined the
states and added tests for that combined behavior. The beta.5 source commit follows the preserved
local checkpoint `1cc14f7` directly; no history was squashed or rewritten.

The implemented presentation contract is recorded in
[`ADR-0005`](../architecture/ADR-0005-orthogonal-render-modes-and-overlays.md):

- Render Mode cycles Translucent Blue, Light Grey, Colored Faces, and Metal Material.
- Overlays independently controls yellow visible and blue hidden stock/feature contours.
- KO/PU geometry markings and SI/Sn text markings remain visible in every mode with Overlays
  either on or off.
- Render/Overlay transitions do not rebuild geometry, change selection, move the camera, or
  invalidate retained processing results.
- Existing beta settings, including string and numeric legacy modes, migrate deterministically.

The Parts List fix is based on a live AntdUI 2.4.3 measurement. Row rectangles remained in
content coordinates before and after `ValueY=252`; the prior implementation incorrectly treated
them as already viewport-adjusted. Hit testing now adds the live vertical offset, re-evaluates a
stationary pointer on vertical scrolling, excludes the fixed header and scrollbars, and preserves
the committed range across AntdUI's native mouse-up handling. Parts List action buttons now carry
explicit accessible push-button roles and useful tooltips; owned UI timers stop and dispose with
the form.

## Automated validation

Focused final interaction gate:

- 141/141 render, settings, Help, ribbon/overflow, Parts List, responsive-surface, and release
  configuration tests passed.
- The Parts List slice separately passed 27/27 after the fixed-header, timer-lifecycle, STA live
  control, and temp-cleanup hardening.
- The live AntdUI test recorded stable content rectangles, validates scroll-aware row resolution,
  and runs on a bounded STA worker.

Final redistributable repository gate:

```text
artifacts/validation/20260805-010918-788-p29212-3d0bbb24/
```

- locked restore: passed;
- warnings-as-errors Release build: zero warnings, zero errors;
- `FixtureSource!=Local`: 528/528 passed;
- five-second source-application startup and verified termination: passed.

Final local-fixture gate:

```text
artifacts/validation/20260805-010938-490-p34020-52752468/
```

- locked restore: passed;
- warnings-as-errors Release build: zero warnings, zero errors;
- `FixtureSource=Local`: 79/79 passed;
- five-second source-application startup and verified termination: passed.

This local slice includes the contour, marking-orientation, fallback, topology, and lifecycle
fixtures that cannot be redistributed. In particular, `0008-SE0008...` remains a disclosed
nominal validated-solid fallback with 12 bounded BO contour rings. Beta.5 does not misrepresent
those rings as physical Boolean holes when Overlays is off.

## Offline release build

Command:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\release\Build-Release.ps1 `
  -Version 0.1.0-beta.5 `
  -SkipNuGetAudit
```

Release directory:

```text
artifacts/release/DSTVER-0.1.0-beta.5-win-x64-20260805-011301-487/
```

The clean-source release reran 528/528 redistributable tests and source startup under:

```text
validation/20260805-011301-869-p38392-d2c1cb19/
```

Payload validation passed for 534 files totaling 178,724,257 bytes. It verified the
self-contained runtime, native GLFW dependency, local knowledge-base Help and search assets,
reviewed command-icon manifest, project license/notice, third-party legal manifest, payload
hash manifest, and executable product version:

```text
0.1.0-beta.5+5fe1156eac12c2b167564665ccd62c747133bf53
```

The published executable remained alive for the bounded startup smoke. Inno Setup then compiled
the installer, installed it silently into a disposable path, started the installed executable
for five seconds, and uninstalled it. Evidence is under:

```text
installer-smoke/20260805-011414-116-p43976-98b7fa6a/
```

The installer-smoke summary records `installed`, `applicationStarted`, and `uninstalled` as true,
with the installer registry key and Start Menu entries removed. A post-run check also found no
DSTVER process, product key, or current-user uninstall entry.

## Distribution artifacts

| Artifact | Bytes | SHA-256 |
| --- | ---: | --- |
| `DSTVER-0.1.0-beta.5-win-x64-setup.exe` | 52,255,069 | `7be721b914963e54a36b1f07d55c3ca194af2b6c85a76e205b776882b480b432` |
| `DSTVER-0.1.0-beta.5-win-x64-portable.zip` | 73,250,405 | `cb12dc908ab738c59de20d2570b2061ece337ea0ae5ee221ca0c05d7681ed8d5` |

`release-manifest.json`, `SHA256SUMS.txt`, layout validation, build/publish logs, test TRX,
install log, and uninstall log remain beside the packages. The installer is intentionally
unsigned and contains the application, .NET runtime, Help, icons, and legal payload; it does not
download application components on the target computer.

## Audit limitation and remaining manual gates

Network access remained deliberately out of scope for this isolated pass, so NuGet advisory
auditing was skipped and recorded as `nuGetAuditEnabled: false`. The connected 2026-07-25 run
remains the latest dependency-audit evidence.

The repository does not have a golden-framebuffer harness. Before promotion, use the built
installer to complete the documented manual matrix:

1. Exercise all four surface modes with Overlays both off and on on a fully processed part with
   physical holes, geometry markings, and asymmetric text.
2. Confirm yellow/blue contours alone follow the Overlay toggle while markings remain visible;
   selection, camera, processing state, and cached geometry must not change.
3. Complete a real mouse-down -> wheel/touchpad scroll down and up -> mouse-up Parts List range
   gesture and confirm the endpoint stays beneath the pointer.
4. Separately verify the documented nominal fallback behavior of `0008-SE0008...`.
5. Install and uninstall on the target test computers and retain Windows/GPU details plus any
   installer or application logs.

No artifact was uploaded and no remote reference was contacted or changed during this pass.
