# DSTVER Audit Implementation Decisions

Last updated: 2026-07-09

This file records the decisions used to turn the QA audit into implementation work. It is intentionally updated as evidence gates are completed.

## Release posture

- Target milestone: public beta with certified `B`, `I`, and `L` capability cells and certified STL.
- `U`, `M`, `T`, `RU`, `RO`, and unknown profiles remain preview-only until individually certified.
- Legacy or fallback geometry is never eligible for certified export.
- End-user approximate export is disabled. Developer-only reference export may be enabled explicitly and must identify itself as approximate.
- The current STEP curve-set writer is experimental and is not a production STEP representation.

## Geometry and semantic policy

- The official local DSTV standard is normative. Unresolved semantics block certification instead of being guessed.
- Manufacturing semantics and canonical geometry use `double`; conversion to `float` occurs only at presentation boundaries.
- Initial dimensional acceptance tolerance is 0.05 mm. Display chord tolerance is separate and cannot affect semantic identity.
- Every manufacturing operation is applied exactly once or produces one source-linked blocking diagnostic.
- Manufacturing edge identity comes from canonical topology and feature ownership, never display-triangle adjacency.

## Architecture and migration

- The current overhaul is the authoritative pre-audit baseline after generated and provenance-unclear artifacts are excluded from version control.
- Old and new geometry paths coexist behind explicit capability/fidelity state during migration.
- The bounded OCCT-versus-managed evidence gate is recorded in `documentation/architecture/ADR-0001-canonical-solid-engine.md`. Required OCCT evidence is incomplete, so the beta uses the managed prismatic topology path and production STEP remains deferred.
- No push, pull request, tag, or publication is part of this implementation without separate authorization.

## Camera defaults

- Fit margin: 1.15.
- Exponential zoom rate: 0.12 using the full wheel delta.
- No initial zoom smoothing.
- Reset performs orient-and-fit; orientation-cube snaps preserve target and distance.
- Right- and middle-drag compatibility share one world-space pan implementation.

## Evidence and provenance

- QA Markdown is versioned under this directory.
- Raw logs, screenshots, generated exports, normative mirrors, and project NC1 fixtures remain local until provenance and redistribution are approved.
- Golden tests may contain minimal, cited standard examples and synthetic fixtures that are safe to redistribute.
