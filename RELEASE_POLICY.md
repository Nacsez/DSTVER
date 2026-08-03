# Release Policy

## Versioning and channels

DSTVER uses semantic versioning for published builds. Pre-release identifiers communicate
stability (`alpha`, `beta`, release candidate) but never override the capability matrix.
A beta may certify a narrow profile/face/feature/consumer subset while visibly blocking all
other cells.

## Required release evidence

Every release candidate must have:

- clean source state tied to an immutable commit and tag proposal;
- locked restore, warning-as-error Debug/Release builds, focused suites, redistributable
  suite, authorized local-fixture suite, and bounded startup/smoke evidence;
- exact SDK/dependency/action versions, online advisory check, SBOM, third-party notices,
  project `LICENSE`/`NOTICE`, bundled runtime legal texts, legal-payload checksums, distribution
  checksums, and artifact provenance;
- capability matrix and diagnostic/export behavior generated from the same machine-readable
  policy used by the application;
- clean Windows x64 VM install/start/uninstall evidence plus DPI, keyboard, contrast, and
  cancellation checks;
- no unresolved P0 issue inside the claimed matrix;
- release notes that distinguish certified, preview-only, unsupported, and experimental work.

## Geometry/export promotion

A cell is promoted only with source hashes, operation coverage, topology validation,
dimensions/volume, owned edges, consumer round trip, performance, and regression evidence.
STL additionally requires the project validator, a separately pinned reader, and per-feature
dimension comparison. STEP requires its dedicated representation ADR and named CAD matrix.

## Publication control

Building locally does not authorize publication. Pushes, tags, packages, installers, release
pages, and external announcements require explicit maintainer authorization and review of the
exact artifact set. Checksums and the SBOM are generated from the final candidate, not copied
from an earlier build.
