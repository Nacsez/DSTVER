# Release Policy

## Versioning and channels

DSTVER uses semantic versioning for published builds. Pre-release identifiers communicate
stability (`alpha`, `beta`, release candidate) but never override the capability matrix.
A beta may certify a narrow profile/face/feature/consumer subset while visibly blocking all
other cells.

## Package terminology

A **development/test package** is an installer or portable archive produced to exercise the
packaging pipeline or support hands-on beta testing. It may be built with a prerelease version
and may pass install/start/uninstall automation without satisfying every publication gate. Its
manifest and validation record must disclose skipped checks and remaining manual work.

A **publication release candidate** is an exact immutable source/artifact set proposed for a
project-controlled release. Every required item below applies to that candidate. A package does
not become a publication release candidate merely because `Build-Release.ps1` or the
`release-candidate.yml` workflow produced it.

## Required release evidence

Every publication release candidate must have:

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

Building a development/test package does not authorize publication. Pushes, tags, publication
release candidates, release pages, installer distribution, and external announcements require
the applicable maintainer authorization and review of the exact artifact set. Checksums and the
SBOM are generated from the final candidate, not copied from an earlier build.
