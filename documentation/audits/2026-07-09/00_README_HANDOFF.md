# DSTVER engineering audit and Codex handoff

Audit date: 2026-07-09  
Audited input: `DSTVER Workbook.zip`  
Repository snapshot: `DSTVER/`, HEAD reported as `ab724bf`, with extensive uncommitted and untracked work

## Purpose

This package is a read-only engineering audit. It diagnoses the rendering, geometry, camera, export, and product-readiness problems in the supplied DSTV/NC1 viewer and gives a staged execution plan for a Codex agent working in the live development repository. No application source files were changed as part of this audit.

The central conclusion is that the visible I-beam and angle artifacts are not isolated shader defects. The current program attempts to recover manufacturing boundaries from an approximate, subdivided display triangle mesh. For all non-`B` profiles it also uses an incomplete legacy geometry path that does not apply AK/IK contours to the solid. More suppression rules around yellow lines will move the artifacts rather than make the result manufacturing-faithful.

## Read this first

1. Preserve the user's work. The supplied tree is very dirty relative to HEAD. Before implementation, record `git status`, create a safe working branch or snapshot, and do not reset, clean, or overwrite unrelated changes.
2. Reproduce on Windows with the current snapshot. The audit environment did not contain the .NET SDK. The newest bundled successful log is dated 2026-02-21 and predates important March/April geometry and test edits, so it is not proof that the current tree builds or passes.
3. Add regression tests before changing geometry. Use the exact HEB/I-beam, angle, countersink, and bevel fixtures named in this package.
4. Keep the old and new paths side by side behind an explicit feature flag during migration. Do not attempt one unreviewable rewrite of `DstvGeometryBuilder.cs`.
5. Fail closed. Until a part has a complete semantic parse and validated geometry, the UI may display a clearly marked approximation, but production STL/STEP export must be blocked.

## Document map

| File | Use |
|---|---|
| `01_EXECUTIVE_AUDIT.md` | Root causes, severity, scope, and the recommended end state |
| `02_DSTV_SEMANTIC_MODEL_AND_PARSER.md` | DSTV grammar loss, face frames, compound holes, and parser acceptance tests |
| `03_GEOMETRY_MESH_AND_RENDERING_REMEDIATION.md` | I/angle artifacts, bevel depth, target topology, semantic edges, and migration design |
| `04_CAMERA_ZOOM_AND_VIEW_CONTROLS.md` | Bounds-aware zoom, clipping, pan/orientation cube defects, and formulas |
| `05_STEP_STL_EXPORT_PRODUCTION_PLAN.md` | Current exporter defects, representation decision, validation, and interoperability gates |
| `06_TEST_VALIDATION_AND_FIXTURE_MATRIX.md` | Required test pyramid, profile/face/feature matrix, and exact definitions of done |
| `07_PRODUCTION_OPEN_SOURCE_READINESS.md` | Diagnostics, UX, performance, accessibility, CI, packaging, security, and project hygiene |
| `08_CODEX_EXECUTION_PLAN.md` | Ordered implementation work packages, stop gates, and suggested commits |
| `09_EVIDENCE_REGISTER.md` | Code, fixture, standard, log, screenshot, and external-reference evidence |
| `10_ACCEPTANCE_CHECKLIST.md` | Release-blocking checklist suitable for an issue or milestone |

## Non-negotiable product invariants

- Every parsed manufacturing operation is either represented once in canonical geometry or produces a source-linked blocking diagnostic.
- No manufacturing contour is inferred from arbitrary tessellation edges.
- All supported profiles use one documented face-coordinate system and one canonical geometry contract.
- Partial-depth holes and bevels contain topology at their actual transition depth; they are not slopes through the full stock thickness.
- Display, measurement, STL, and STEP derive from the same validated geometric truth.
- Exports are unit-explicit where the format permits it, deterministic across locales, and rejected when topology or semantic coverage is incomplete.
- The UI distinguishes `exact/validated`, `approximate`, `unsupported`, and `invalid`; a warning count alone is not sufficient for manufacturing use.

## Recommended architectural boundary

Use five explicit layers:

1. **Source document** — raw rows, tokens, source locations, and producer dialect.
2. **Manufacturing semantics** — normalized coordinates, profile surfaces, contours, and typed compound features.
3. **Canonical geometry** — a watertight, double-precision solid/topology representation with stable feature ownership.
4. **Presentation** — a tessellated display mesh and semantic edge sets derived from canonical geometry.
5. **Consumers** — measurement, inspection, STL, and STEP, each gated by validation.

The project previously favored a self-contained `BuildMesh.cs`/`MeshMath.cs` direction. Preserve that goal where it remains technically sound, but make the STEP/B-rep kernel choice an explicit, early architecture decision. A mature open-source CAD kernel can be isolated behind an adapter; adding it is not a prerequisite for correcting parser semantics, camera behavior, diagnostics, or STL validation.

## Immediate ship decision

The current application should be treated as a development viewer, not a production manufacturing validator or production STEP generator. In particular, block production export for:

- any non-`B` part that contains AK, IK, or SC operations;
- any part rendered through an exception fallback or legacy approximation;
- countersink/step rows not grouped into an unambiguous compound feature;
- partial-depth bevel preparations;
- meshes that have not passed closure, manifold, winding, degeneracy, and operation-accounting checks.

Proceed in the stages in `08_CODEX_EXECUTION_PLAN.md`; each stage has an objective stop gate so that a superficially improved screenshot cannot be mistaken for a correct manufacturing model.
