# Release Policy

## Versioning and channels

DSTVER uses semantic versioning. Each public release defines which source features can be
visualized, what is omitted or partial, and which viewers have opened the exported files.
The product covers inspection, organization and visual exchange. Manufacturing outputs,
machine control and analytic feature reconstruction are outside its scope.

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
- documented visual coverage that agrees with tested processing, diagnostics and export preflight;
- clean Windows x64 VM install/start/uninstall evidence plus DPI, keyboard, contrast, and
  cancellation checks;
- no unresolved P0 issue inside the claimed matrix;
- release notes identifying supported visual features, display-only overlays and known omissions.

## Geometry/export promotion

For each claimed feature, retain a representative source, the expected visible shape and nominal
dimensions, operation disclosures, and a regression test or reviewed viewport capture. Check
orientation, scale, feature position and omissions against the source. Agree on representative
parts and applicable visual tolerances during feature review.

STL and faceted STEP must reproduce the processed mesh with the documented millimetre convention.
Check one consistently wound closed component, plausible dimensions and positive volume, plus
independent mesh and CAD read-back for the agreed consumer versions. Confirm shaded appearance
on target drivers and CAD viewers. Machine output, cutter paths and fabrication tolerance
certification have no release gate. See the [platform and exchange decision](documentation/architecture/ADR-0009-visual-exchange-and-platform.md).

## Publication control

Building a development/test package does not authorize publication. Pushes, tags, publication
release candidates, release pages, installer distribution, and external announcements require
the applicable maintainer authorization and review of the exact artifact set. Checksums and the
SBOM are generated from the final candidate, not copied from an earlier build.
