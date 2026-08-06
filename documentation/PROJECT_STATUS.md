# Current project status

Last updated: 2026-08-05

This page is the short current-state entry point. Dated records under `validation/` preserve the
evidence for individual runs, while `audits/2026-07-09/` is historical planning input.

## Current baseline

- `main` contains both formerly divergent development histories. Merge commit
  `9bb7bf1d6e7de44ef9ee4bf5c9bf0b16183339c0` records their reviewed reconciliation.
- The current application baseline is selective beta.6 implementation
  `d4294a8292a9859a3c08d25506a50cbaf37adea5`. It preserves the beta.5 UI/render/processing
  fixes and adapts only the reviewed features from the outside contribution.
- The active product and interaction requirements are in
  [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md); the current architecture is in
  [`FOUNDATION.md`](FOUNDATION.md) and the accepted [ADRs](architecture/README.md).
- Project code is Apache-2.0. Dependency notices and release-payload legal files remain governed
  by `THIRD_PARTY_NOTICES.md` and `ASSET_PROVENANCE.md`.

## Verified beta.6 package

The beta.6 development/test package passed a clean warning-as-error Release build, 665/665 local
tests (586 redistributable plus 79 authorized local-fixture tests), source and published startup
smokes, payload/legal/hash validation, and a disposable Inno install/start/uninstall smoke. The
exact source, commands, hashes, and evidence are recorded in
[`validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md`](validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md).

That package is suitable for the current testing program. It is not a publication release
candidate under [`../RELEASE_POLICY.md`](../RELEASE_POLICY.md): its isolated build skipped the
connected NuGet advisory query and the complete target-hardware UI/driver matrix remains a
manual gate. The most recent connected dependency-audit evidence is identified in
[`BUILD_VALIDATION.md`](BUILD_VALIDATION.md).

## Current user-facing capability

- Exact source capture, lossless parsing, source-linked diagnostics, operation accounting, and
  conservative capability gating are implemented.
- Coherent nominal geometry appears promptly; detailed work is selection-independent and
  retained per loaded identity. Processing states remain simple and deterministic.
- The four surface modes, independent contour Overlay, persistent marking layers, scroll-aware
  Parts List selection, reviewed PNG icon system, responsive layout, optional orientation aids,
  and offline searchable Help are protected by regression tests.
- Validated STL (Beta) and Faceted STEP (Beta) write faceted display/visualization models only
  after the documented closed-manifold preflight. They do not claim analytic or fabrication
  certification.
- The Windows x64 Inno package is self-contained for application and .NET dependencies.

## Current documentation and Help gate

The clone-local guidance and pedagogical Help pass at source commit `2aeec5c` passed the complete
681-test local assembly, warning-as-error Release build, and five-second startup smoke. Exact
scope, commands, accessibility/search assertions, retained evidence, advisory-network failure,
and remaining manual Help-renderer checks are recorded in
[`validation/2026-08-05-documentation-help-guidance-validation.md`](validation/2026-08-05-documentation-help-guidance-validation.md).

## Current non-plate geometry candidate

The local `agent/fix-profile-through-holes` candidate restores physical through-`BO` openings
on topology-recovery-enabled `I`, `U`, and `M` walls instead of leaving those openings only in
the inspection overlay. It preserves independent entry/exit contours, counts only committed
solid work as applied, and keeps blind or otherwise unsupported rows blocked. Geometry cache
identity is `validated-solid-preview-2026.08.05.1`.

The candidate passed a connected canonical Release gate with locked restore, zero-warning build,
685/685 tests, a five-second application startup, and verified cleanup. Exact failure analysis,
scope boundaries, fixture hashes, commands, and evidence are recorded in
[`validation/2026-08-05-non-plate-through-hole-recovery-validation.md`](validation/2026-08-05-non-plate-through-hole-recovery-validation.md).
It has not yet been packaged or promoted; the documented overlay-off I/U visual check remains a
manual gate.

## Open gates

- Expand canonical/profile/feature coverage and per-feature dimensional certification beyond
  the narrow cells recorded in the capability matrix.
- Complete the target-machine DPI/font/density/theme/accessibility matrix and OpenGL-driver
  checks for a publication candidate.
- Repeat connected dependency auditing and final artifact/legal checks against the exact source
  selected for publication.
- Continue independent STL/STEP consumer checks after any geometry, topology, serializer, or
  exchange-metadata change.

No dated evidence file should be called “live.” Update this page when the current baseline,
verified package, or open publication gates change.
