# DSTVER Audit Evidence Index

Last updated: 2026-07-10

## Preservation snapshot

- External archive: `C:\tmp\DSTVER-preaudit-20260709-203724`
- Original HEAD: `ab724bfde2740db469ea72b0945ede3051c8327c`
- Original branch: `main`
- Archive contents include full/index/worktree binary patches, status manifests, tracked and untracked file lists, SDK/package information, fixture SHA-256 hashes, and a ZIP of untracked files.
- `archive-sha256.csv` records SHA-256 hashes for every preservation artifact.

The external archive is deliberately not a repository dependency. It is restoration evidence for the local development session.

## Baseline validation known at intake

- Debug restore/build succeeded on 2026-07-09 before the checkpoint.
- A Release build succeeded with a WinForms BinaryFormatter/ImageList warning that was a release blocker at intake.
- The fast Release parser/settings slice passed 12/12.
- Full-suite attempts did not finish in the original timeout. Evidence showed a legacy HEB build taking approximately 66.7 seconds and producing approximately 357,140 triangles; this is a performance failure, not proof of a deadlock.

## Curated baseline and foundation evidence

- Local integration branch: `audit/2026-07-09-integration` (never pushed).
- Pre-audit checkpoint: `bbfaff4` (`chore: checkpoint pre-audit overhaul`).
- Hardened validation baseline: `8bda0a1` (`chore: harden repository and validation baseline`).
- Source contracts: `910ace7`, with pinned-SDK compatibility correction `5fd1af8`.
- Canonical topology foundation: `c9a8ce9`, with analyzer correction `d3fc5a9`.
- Pure camera core: `c3e349b`.
- Immutable source import and kernel ADR: `a5c3501`.
- Status/capability services: `7382501`.
- Export preflight and atomic-destination safety: `4668b16`.
- Central fail-closed UI export/status routing: `2884057`.
- Lossless semantic parser: `8f37b0f`.
- Single-snapshot UI parsing and all-fixture lifecycle characterization: `fe5fe3e`.
- Bounds-aware viewport camera integration: `e6c3555`.
- Hidden-window bounded smoke launch: `f7aa7b2`.
- Deterministic, internally validated STL candidate pipeline: `7294336`.
- Public-claim and license cleanup: `8d2ec57`.
- Managed canonical B engine and presentation routing: `0ec3a3d`, `0628955`.
- Atomic/versioned settings and cancellable execution/cache foundations: `bd55596`, `55ce768`, `a6d4f3a`.
- Governance and release policy: `5e94969`.
- Direct interactive application launcher: `31b03d2`.
- Responsive, explicit safe-preview/rendering correction: `5725682`.
- Restored X-Ray and bounded overlays: `4a78bad`.
- Explicit non-manufacturing preview-export pipeline: `44f1270`.
- Pinned SDK: .NET SDK `8.0.422`, selected from Microsoft's supported .NET 8 servicing metadata.
- `packages.lock.json` files are versioned and locked restore is part of the validation workflow.
- The stale WinForms serialized `ImageList` resource was removed instead of suppressing the BinaryFormatter warning.
- Release solution build after foundation integration: zero warnings and zero errors.
- Focused source-contract tests: 13/13 passed.
- Focused topology tests: 13/13 passed.
- Focused pure-camera tests: 54/54 passed.
- Redistributable Release suite (`FixtureSource!=Local`): 83/83 passed.
- Redistributable Release suite after source/status/export integration: 154/154 passed.
- Local parser compatibility tests: 10/10 passed.
- All 84 local NC1 fixtures were parsed from one immutable snapshot each and received an explicit non-certified lifecycle/accounting state; the characterization test passed in 80 ms on the reference machine.
- Camera/status/settings focused suite after UI integration: 101/101 passed.
- Certified-STL/topology/export-safety focused suite: 44/44 passed.
- Redistributable Release suite after camera/STL integration: 180/180 passed.
- Redistributable Release suite after the responsive-preview correction: 228/228 passed.
- Redistributable Release suite after X-Ray, overlay, and preview-status restoration: 234/234 passed.
- Interactive safe-preview diagnostic over all 84 local fixtures: maximum individual build 80.0 ms, average 5.7 ms, maximum 1,871 triangles; total process run about 4.15 seconds.
- HEB safe-preview comparison: historical sampled-cut path about 357,140 triangles and tens of seconds; normal viewer path 36 nominal-stock triangles plus 11 unapplied source-intent rings in under 1 ms warm.
- Front-face `5-C2...p69` KO transform regression now proves source Y=0..152.4 maps to world Y=-76.2..+76.2 instead of creating the hanging rectangle shown in failure evidence.
- Restored bounded-overlay diagnostic across all 84 local fixtures: 495.0 ms total geometry CPU, 82.1 ms maximum single build, and 1,871 maximum triangles. A focused multi-hole regression proves every independently mapped BO descriptor receives its own entry/exit contours.
- Live HEB WinForms/OpenGL X-Ray check: state `APPROXIMATE`, 36 triangles, 22 BO contour polylines, and 2,208 uploaded overlay-line vertices. Live B-profile check: state `APPROXIMATE`, 468 triangles, and 476 profile/AK/IK/SC boundary-line vertices even with no BO contour polylines.
- Release startup smoke at `artifacts/validation/20260709-213548/summary.json`: locked restore and warning-as-error build passed; the process remained alive for five seconds and was then terminated intentionally.
- Local-surface BO anchoring regressions: synthetic I web depth-three planes `+5/+2` and `-5/-2`; bundled HEB400 front-hole planes `+6.75/-6.75`; oversized near-junction I slot `+5/-5` (3/3 focused tests).
- Marking material-domain regressions: exact clipped Frame 26/28/37 endpoints, HSS `6-B1` full-overlay face containment, and member-length Frame 1 I-section KO face planes (5/5 focused; 12/12 broader marking tests).
- Representative real-fixture reference exports: HEB400, Frame 26, and HSS `6-B1` Preview STL plus HEB400 Experimental Wire STEP (4/4).
- Latest all-fixture safe-preview diagnostic: 84/84 built, zero exceptions, 53.8 ms maximum and 4.98 ms average. No marking escaped global material bounds beyond the intentional 0.2 mm render lift; no contour overlay escaped stock bounds.
- Latest full Release suite: 314/314 passed in 2.27 minutes; provenance-safe `FixtureSource!=Local` suite: 247/247; Debug and Release solution builds completed with zero warnings and zero errors.
- Live WinForms/OpenGL checks after this correction: HEB400, Frame 1, Frame 26, and HSS `6-B1` rendered in X-Ray. HEB400 reported `PROCESSED · APPROXIMATE`, 36 triangles, 22 contour overlays, 2,208 line vertices, and both reference-export buttons enabled.
- Consolidated local validation record: `artifacts/validation/20260710-render-export-fix/summary.json` (ignored local evidence; records the final checkpoint commit, fixture hashes, builds, test totals, corpus timing, bounds audit, exports, and framebuffer captures).

The camera startup and CPU-preview evidence do not replace live interaction checks. Cube visual/pick
alignment at 100/150/200% DPI, right/middle pan direction, first-import fit, and resize
clipping remain manual gate items. Likewise, the STL pipeline is not release-certified:
the separately pinned third-party reader and independent per-feature dimensional
extraction are explicitly pending in every report.
The safe-preview timing evidence is a responsiveness/safety result, not canonical feature
certification: unsupported BO/AK/IK/SC intent remains source-linked, visibly blocked, and
excluded from certified measurement/export. Preview STL and Experimental Wire STEP are
separate reference-only outputs that exclude overlays and unapplied operations.
- Bounded Release runner artifact: `artifacts/validation/20260709-205627/summary.json` (local generated evidence).

The formal online package-vulnerability query is still pending because the execution
environment could not reach the package advisory service. Cached dependencies were
upgraded and the offline restore/build emits no vulnerability warning, but that is not
recorded as a substitute for an online advisory check.

## Local-only evidence

The following paths are retained locally and ignored pending provenance review:

- `testdata/dstv-samples/`
- `testdata/stl-exports/`
- `documentation/references/`
- `build-logs/`
- `C:\tmp\dstver-visual-evidence\` (temporary framebuffer checks; not release evidence)

## Required milestone evidence

Each work package must add or link:

- exact source commit and environment;
- fixture or synthetic-input hashes;
- focused and integration test results;
- geometry validation and operation-accounting reports;
- dimensional/topological before-and-after results;
- timing and memory evidence;
- capability cells promoted, preview-only, or blocked;
- remaining risks and unresolved standard questions.
