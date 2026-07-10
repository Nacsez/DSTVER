# DSTVER Audit Evidence Index

Last updated: 2026-07-09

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
