# DSTVER Audit Evidence Index

Last updated: 2026-07-09

## Preservation snapshot

- External archive: `C:\tmp\DSTVER-preaudit-20260709-203724`
- Original HEAD: `e356774a0ebb13e016a667221de4724acf628b0e`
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
- Pre-audit checkpoint: `9c1e23d` (`chore: checkpoint pre-audit overhaul`).
- Hardened validation baseline: `b973fd4` (`chore: harden repository and validation baseline`).
- Source contracts: `6684732`, with pinned-SDK compatibility correction `f8fb61e`.
- Canonical topology foundation: `7930316`, with analyzer correction `ead8645`.
- Pure camera core: `191571c`.
- Immutable source import and kernel ADR: `2d19b72`.
- Status/capability services: `4ec84ab`.
- Export preflight and atomic-destination safety: `4076f2e`.
- Central fail-closed UI export/status routing: `f469fc8`.
- Lossless semantic parser: `ee386e9`.
- Single-snapshot UI parsing and all-fixture lifecycle characterization: `ccc6f66`.
- Bounds-aware viewport camera integration: `14357b2`.
- Hidden-window bounded smoke launch: `1247a28`.
- Deterministic, internally validated STL candidate pipeline: `18a82a8`.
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
- Release startup smoke at `artifacts/validation/20260709-213548/summary.json`: locked restore and warning-as-error build passed; the process remained alive for five seconds and was then terminated intentionally.

The camera startup evidence does not replace live interaction checks. Cube visual/pick
alignment at 100/150/200% DPI, right/middle pan direction, first-import fit, and resize
clipping remain manual gate items. Likewise, the STL pipeline is not release-certified:
the separately pinned third-party reader and independent per-feature dimensional
extraction are explicitly pending in every report.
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
