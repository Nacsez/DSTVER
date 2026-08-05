# DSTVER 0.1.0-beta.6 selective remote reconciliation and installer validation

Date: 2026-08-05

## Outcome

The divergent remote work was reconciled without allowing its older UI, processing, rendering,
icon, spacing, Parts List, or Help implementations to replace the validated beta.5 contracts.
Both histories remain visible. Accepted ideas were reimplemented against the current architecture,
and the resulting beta.6 source and offline installer passed the automated gates below.

## History and provenance

- Shared merge base: `5807f5b8cf6a7dcaa103501e594be62ebe1dd60d`
- Protected beta.5 baseline: `3b114909e1e887724d1989753ced9909d383fa47`
- Outside remote contribution: `7781a97ed56a843cd1e6cb82b143d4d1d8e9b5ba`
- Ancestry-only merge: `d454219d5d945fa8676c5d2362b0f6008a4fe140`
- Selective beta.6 implementation: `d4294a8292a9859a3c08d25506a50cbaf37adea5`

The local line had ten commits after the merge base; the remote line had one. That remote commit
changed 33 files with 1,825 insertions and 110 deletions, including 23 paths that also changed on
the local line. The ancestry merge therefore used Git's `ours` strategy. Its tree and the
protected beta.5 tree both resolve to
`4f7cad569da6e080988128d4a46e37a883e80d27`, proving that merely recording the remote parent
changed no application byte.

Commit `d4294a8` carries the trailer
`Adapted-from: 7781a97ed56a843cd1e6cb82b143d4d1d8e9b5ba`. Detailed rationale and protected invariants
are in [ADR-0006](../architecture/ADR-0006-selective-remote-history-reconciliation.md).

## Selective disposition

Accepted and adapted:

- optional planar Directional Arrows, while the existing clickable Classic cube remains the
  unchanged default;
- optional nearest-face text in the existing HUD rather than another overlay control;
- independent STL and STEP initial export folders;
- Project Explorer Up/Down navigation and session-only right-click Remove from workspace;
- drag-aware viewport right-click Reset View;
- the AntdUI 2.4.3 Best Fit manual-width-cache reset, with fail-open diagnostics;
- the isolated DSTV reader logical-font-to-DPI conversion.

Rejected or superseded:

- coupling the orientation widget to part render mode;
- the old combined X-ray/Overlay behavior and any overlay gating of geometry or text markings;
- the remote Simplified/Full icon contract and icon substitutions;
- wholesale replacement of current MainForm, Parts List, Settings, Help, command-bar, or designer
  code;
- stale processing fidelity labels and stale Help language.

Regression tests lock the reviewed None/Small/Large PNG system, four surface modes, independent
contour Overlay, invariant geometry/text markings, scroll-aware Parts List range selection,
selection-independent processing/cache reuse, searchable knowledge-base Help, and Classic widget
data digest.

## Validation evidence

The outside commit was first built and tested in an isolated disposable worktree before its ideas
were assessed. Its Release redistributable slice passed 398/398 tests. The worktree was then
unregistered and removed; the result is recorded here rather than retained as a second working
copy.

The final selective implementation used the pinned .NET SDK 8.0.422:

| Gate | Result |
| --- | --- |
| Release build | Passed, zero warnings and zero errors |
| Focused settings/render/Help/Parts/workspace gate | 163/163 passed |
| Complete local test assembly | 665/665 passed |
| Release redistributable slice | 586/586 passed |
| Retained local-fixture slice | 79/79 passed |
| Source application startup | Passed the five-second bounded smoke |
| Self-contained published startup | Passed the five-second bounded smoke |
| Publish layout/legal/icon/Help/hash gate | Passed, 534 files / 178,745,956 bytes |
| Inno install/start/uninstall smoke | Passed; registry and Start Menu cleanup confirmed |

Release validation summary:

`artifacts/release/DSTVER-0.1.0-beta.6-win-x64-20260805-022726-896/validation/20260805-022727-268-p23044-251a6fc0/summary.json`

Local-fixture validation summary:

`artifacts/validation/20260805-022956-909-p41324-abbccf9c/summary.json`

Installer smoke summary:

`artifacts/release/DSTVER-0.1.0-beta.6-win-x64-20260805-022726-896/installer-smoke/20260805-022833-619-p19884-7ca0570b/summary.json`

NuGet auditing was deliberately disabled for these isolated/offline runs. The latest connected
dependency-audit evidence remains the 2026-07-25 bounded Release run documented in
[Build Validation](../BUILD_VALIDATION.md); a new connected audit remains a publication gate.

## Package identity

The package was built from clean source commit `d4294a8` on
`reconcile/remote-main-20260805`. It is self-contained and requires no application/runtime
download after the installer is obtained.

| Artifact | Bytes | SHA-256 |
| --- | ---: | --- |
| `DSTVER-0.1.0-beta.6-win-x64-setup.exe` | 52,257,035 | `5ac61effcad43e31342561f7069d36097b0164b64a0551f21ae3715ec9aaa369` |
| `DSTVER-0.1.0-beta.6-win-x64-portable.zip` | 73,259,901 | `91e10d417ddbb43bcae269d27d39df17ed62c8391674a7b56b0feaf94e5b8b2d` |

The executable product version is
`0.1.0-beta.6+d4294a8292a9859a3c08d25506a50cbaf37adea5`.

## Remaining manual visual/gesture gate

Before calling this a production release, exercise the existing DPI/font/density matrix and in
particular verify the Classic and Directional Arrows widget appearances on the target OpenGL
drivers, right-click versus right-drag behavior over both the model and HUD, Project Explorer
keyboard/context actions, Best Fit after manual header resizing, and all eight surface/Overlay
combinations. These are visual/driver checks, not failures in the automated beta.6 gate.
