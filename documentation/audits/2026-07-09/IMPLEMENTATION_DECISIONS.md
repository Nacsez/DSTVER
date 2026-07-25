# DSTVER Audit Implementation Decisions

Last updated: 2026-07-25

This file records the decisions used to turn the QA audit into implementation work. It is intentionally updated as evidence gates are completed.

## Release posture

- Target milestone: public beta with certified `B`, `I`, and `L` capability cells and certified STL.
- `U`, `M`, `T`, `RU`, `RO`, and unknown profiles remain preview-only until individually certified.
- Legacy or fallback geometry is never eligible for certified export.
- Usable processed geometry may be exported through the topology-gated beta routes when the
  file, UI, and report identify it as a `REASONABLE APPROXIMATION FOR DISPLAY AND
  VISUALIZATION` and preserve operation disclosure.
- Validated STL (Beta) and Faceted STEP (Beta) are generated from the same immutable,
  topology-gated closed mesh. STEP is emitted as a faceted closed shell/solid so shaded
  consumers retain a visible model.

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

## Interactive safe-preview policy

- Normal legacy preview never runs the historical global subdivision/sample-deletion path. That path remains available only to frozen characterization tests and explicit developer diagnostics.
- Preview profiles display bounded nominal stock with bounded entry/exit, slot, and countersink contours for recognized BO rows. The contours are not applied topology and retain blocking operation accounting.
- Directional BO intent is anchored only to a locally intersecting surface whose normal matches the requested face axis. Whole-stock extrema and unrelated end caps are not valid fallbacks; unresolved local faces skip the overlay with a diagnostic.
- Compatible open KO/PU construction geometry is clipped in the source face frame against the corresponding expanded AK material domain. Clipped fragments remain open and generate a visible dialect/clipping warning.
- Profile outlines may be inferred only from the untouched nominal preview stock. For `B`, the bounded source is captured after AK/IK/SC work and before directional-hole refinement. Edges from a modified dense triangle soup are not shown as manufacturing lines.
- Normal hidden preview lines use a distinct muted style; X-Ray intentionally uses a stronger amber through-model overlay. Render passes reset depth, blend, mask, polygon, and line state, and the translucent pass explicitly accepts the depth pre-pass result so output cannot depend on the previous frame.
- Bulk import does not pretend every row was processed. Nodes transition from `NOT PROCESSED` through `PROCESSING` to their own completed state.
- `Reload & Reprocess` rereads disk bytes into a new immutable snapshot. An I/O failure preserves the prior snapshot; unchanged bytes still force a deterministic rebuild.
- An incomplete semantic document with usable `ApproximatePreview` geometry is labeled `PROCESSED · APPROXIMATE`; its source-linked blockers remain visible and certified measurement/export remain disabled. `PROCESSED` means parsing/build evaluation completed, not that every operation was applied. `UNSUPPORTED` is reserved for documents without usable geometry, while structurally malformed semantics remain `INVALID`.

## Display/visualization export policy

- Validated STL (Beta) and Faceted STEP (Beta) serialize the same immutable exact-geometry
  triangle mesh in millimetres, only after the closed-manifold topology gate passes.
- STL is deterministic invariant-culture ASCII. STEP represents the triangles as a faceted
  closed shell/solid that remains visible in shaded consumer modes.
- Display line overlays, marking overlays, source-intent rings, and every unresolved or
  unapplied source operation are excluded from both formats and counted in the export report.
- `Unsupported`, `Failed`, empty, non-finite, invalid-index, incomplete-triangle, degenerate,
  open, non-manifold, or inconsistent-winding meshes cannot use the validated beta routes.
- Preview STL and Experimental Wire STEP remain compatibility routes; they are not the public
  beta defaults.
- The public contract is a reasonable approximation for display and visualization. Consumer
  interoperability evidence and operation disclosure are recorded with the export contract.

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
