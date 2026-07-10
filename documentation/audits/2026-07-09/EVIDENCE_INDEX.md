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
- A Release build succeeded with a WinForms BinaryFormatter/ImageList warning that remains a release blocker.
- The fast Release parser/settings slice passed 12/12.
- Full-suite attempts did not finish in the original timeout. Evidence showed a legacy HEB build taking approximately 66.7 seconds and producing approximately 357,140 triangles; this is a performance failure, not proof of a deadlock.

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
