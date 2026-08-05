# ADR-0002: Topology-Gated Beta Mesh Exchange

- Status: Accepted for public-beta display and visualization export; labeling amended 2026-07-25
- Date: 2026-07-23
- Owners: lead engineering and QA
- Supersedes: the user-facing role of Preview STL and Experimental Wire STEP
- Related: ADR-0001 (Canonical Solid Engine)

## Context

DSTVER needs STL output that slicers can consume without overlapping contours and STEP
output that CAD programs can display as a shaded body. The earlier compatibility routes
serialized any structurally usable display triangles: Preview STL could therefore preserve
non-manifold overlap, while Experimental Wire STEP deliberately contained only triangle
polylines. Neither path established a closed, consistently oriented manifold volume.

The public beta now has a coordinate-welded topology validator and coherent preview meshes.
That makes a stronger, narrowly defined exchange contract possible for the engineer,
operator, and technician workflows where DSTVER facilitates review and information sharing.

## Decision

Add two explicitly beta display/visualization formats that consume one immutable mesh snapshot:

1. **Validated STL (Beta)** writes deterministic invariant-culture ASCII STL with a compact
   `DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_<geometry-hash-prefix>` solid name.
2. **Faceted STEP (Beta)** writes an AP203 product-rooted faceted B-rep in millimetres. Each
   mesh triangle is a planar `FACE_SURFACE` with a `POLY_LOOP` and `FACE_OUTER_BOUND`; shared
   coordinate-welded points form one `CLOSED_SHELL`, referenced by one `FACETED_BREP` and
   `FACETED_BREP_SHAPE_REPRESENTATION`.

Both formats must fail closed unless the captured snapshot passes all of these checks after
coordinate welding:

- finite vertices, valid indices, complete non-degenerate triangles;
- no duplicate faces;
- exactly two incident triangles per edge with opposite traversal;
- no boundary or non-manifold edges;
- exactly one connected surface component; and
- positive signed volume above the scale-aware tolerance.

Validation and serialization use the same immutable capture. STEP point welding uses the
same distance-and-neighbor-cell policy and tolerance as preflight; a point pair accepted as
one topological vertex cannot be emitted as two unrelated STEP vertices merely because it
straddles a quantization-cell boundary. A failed check returns stable diagnostics and does
not replace an existing destination.

## Representation boundary

“Validated” describes the implemented closed-manifold, orientation, connectivity, and
positive-volume checks. The faceted exchange model does not add claims that:

- every DSTV/NC1 operation was understood or applied;
- dimensions or tessellation were independently certified for a capability cell;
- STL units are self-describing (the beta workflow assumes millimetres);
- STEP holes, rounds, or bevels are analytic or parametrically editable.

Both routes therefore carry `REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`,
reconcile canonically applied, preview-applied/partial, and unapplied/unresolved operation
categories, and exclude display overlays from the physical mesh.

## Consequences

- Open, duplicate-face/non-manifold, disconnected, or inconsistently wound preview meshes can
  no longer be exported by the beta solid routes.
- Cura and other mesh consumers receive a compact ASCII STL identifier that carries the
  display-model/approximation/millimetre role without the earlier long operation-and-hash
  metadata string.
- FreeCAD and similar CAD kernels can classify the STEP output as one closed faceted solid
  suitable for shaded display instead of a wire compound. Actual GUI shaded-mode visibility
  remains a manual release check.
- File size scales with triangle count because faceted STEP carries one planar face per
  triangle. This is deliberate for beta interoperability and is not a substitute for an
  analytic feature model.
- Legacy Preview STL and Experimental Wire STEP serializers and tests remain for compatibility
  evidence, but they do not satisfy this decision's topology gate.

## Verification gate

Every publication release candidate must retain automated rejection tests for an open mesh, deterministic
serialization tests for a closed mesh, STEP entity/reference integrity tests, and a regression
that places coincident points on opposite weld-grid boundaries. Release evidence must also
include independent reads:

- a mesh consumer reports one solid component, expected facets/bounds/volume, and no repair;
- a slicer imports and produces layer contours without disconnected/non-manifold/overlap
  diagnostics; and
- a CAD kernel imports STEP as one valid closed faceted solid with positive volume, followed
  by a manual GUI check of shaded-mode visibility.

The first recorded consumer run is
[`2026-07-23-beta-export-consumer-validation.md`](../validation/2026-07-23-beta-export-consumer-validation.md).
Real-fixture compound-feature evidence is recorded in
[`2026-07-25-topplate-countersink-consumer-validation.md`](../validation/2026-07-25-topplate-countersink-consumer-validation.md):
FreeCAD independently retained the Ø114.3 entry, 6.35 mm taper, and Ø101.6 through core in
one valid closed STEP solid, while CuraEngine completed STL contour/layer preparation without
a mesh-repair diagnostic.

## Reconsideration gate

Analytic or parametric STEP still requires a superseding representation decision with
canonical feature ownership, complete operation accounting, dimension/volume round trips,
schema validation, and the approved CAD interoperability matrix. Further dimensional claims
would require capability-cell certification and independent per-feature evidence.
