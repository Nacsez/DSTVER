# Geometry, mesh, and rendering remediation

## Root-cause summary

The two reported line-artifact classes share one cause: manufacturing topology is approximated through triangle operations and later guessed from triangle adjacency.

For `B` plates, the base extrusion is comparatively structured, but directional/partial-depth operations still use a subdivision and culling path. For every other profile, `DstvGeometryBuilder.Build` branches to `BuildLegacyProfileMesh`, then applies approximate BO handling. AK, IK, and SC do not change the non-`B` solid. `ProfileRender` itself builds several profiles from overlapping boxes/quads rather than one unioned closed solid.

The correct fix is to retain profile surfaces and feature identities through geometry construction. It is not another layer of contour-proximity tolerances.

## Confirmed I-beam failure mechanism

Relevant code:

- `Core/Geometry/DstvGeometryBuilder.cs:114-169`, `3684-3812`, `4082-4351`, `4446-4864`
- `Core/Rendering/RenderMesh.cs:267-657`, `1504-1618`
- supplied overlay logs and `testdata/stl-exports/DSTVER_Screenshot_20260618_180439.png`

Top/bottom I-beam holes are not primarily shown to be a simple axis swap. The current mapping places entries at the expected top/bottom flange planes and uses the flange thickness in the inspected HEB log. The failure occurs after that mapping:

1. The legacy I profile is a triangle soup made from independently rendered top flange, bottom flange, and web components.
2. `ApplyDirectionalHoleCuts` repeatedly subdivides triangles.
3. A triangle is removed when at least four of seven sample points fall within the hole descriptor.
4. Kept triangles are reconstructed with independent vertices.
5. Analytic wall/rim geometry is appended separately and is not sewn to the sampled opening.
6. `RenderMesh` quantizes triangle endpoints, reconstructs adjacency, classifies one-face/sharp edges, and uses spatial suppression zones to guess which are real feature edges.

The supplied log records roughly 320k–357k triangles for the HEB case, hundreds of thousands of candidate edges, and short fragments near the holes that the renderer explicitly keeps. A corresponding screenshot shows those yellow fragments.

### Required regression

For the exact HEB fixture:

- assert the entry circle lies on the intended flange face;
- slice at entry, mid-flange, exit, web, and opposite flange;
- fit the opening and verify center/diameter/depth analytically;
- prove web and opposite flange are unchanged;
- require one owned rim loop per intended boundary;
- require zero unowned manufacturing-highlight segments intersecting an expanded feature neighborhood;
- enforce a build-time and triangle-count budget based on chord error, not global member subdivision.

## Confirmed angle failure mechanism

Relevant code:

- `ProfileRender.cs:194-275`
- `DstvGeometryBuilder.cs:3684-3812`, `3855-3983`
- `RenderMesh.cs:267-623`
- angle fixtures including `DSTV_Angle...nc1` and Frame_35 diagnostic records

The L profile is constructed from two overlapping rectangular legs plus connection faces. Four BO holes can produce roughly 197k triangles before overlays. The logged overlay builder finds hundreds of fragment segments around a nominal circle, while the semantic-looking ideal overlay has only the expected ring sampling. The renderer retains some 16–134 mm one-face lines because they intersect or escape suppression regions.

The fixture also contains several bottom-face IK rectangular contours. Because non-`B` geometry ignores IK, even a visually cleaned circular BO overlay would still omit manufacturing information.

### Required regression

- Test holes on both angle legs, at heel and toe, and near material boundaries.
- Include unequal leg/web thicknesses.
- Apply every bundled IK contour and verify the actual solid, not merely an overlay.
- Test full segment-to-zone distance/intersection. Current endpoint-only tests can miss a long line crossing a feature when both endpoints are outside the local window.
- Require all yellow feature segments to expose `FeatureId` and `TopologyEdgeId`; zero arbitrary triangle edges are permitted in the manufacturing layer.

## Profile geometry defects to remove

`ProfileRender` should not be the manufacturing solid source:

- I sections are separate flange/web prisms with internal or coplanar junction faces and no root radius.
- L sections are overlapping leg prisms and ignore distinct thickness semantics.
- U uses a single thickness derived from web thickness and ignores a distinct flange thickness.
- M rectangular tube uses one thickness for all walls.
- RU tube end annuli are duplicated.
- RO bar cap construction creates degenerate triangles.
- The plate fallback hardcodes 254 mm length and can be exported after a caught build exception.
- The project documentation identifies an unresolved RU/RO bar/tube semantic inversion.

Create each base member as one closed 2D section region, including internal voids and available radii, then extrude once. This yields a single coherent solid and makes profile face domains explicit. Do not union visually overlapping display meshes by welding coincident vertices; internal faces and intersection topology must be eliminated by construction or by a solid kernel.

## Required canonical geometry design

### One source of topology

Replace `Mesh`'s independently mutable `Indices` and `Triangles` concepts with an immutable/indexed topology contract. The canonical model should use double-precision coordinates and retain:

- vertex, edge, loop, face, shell, and solid identity as appropriate;
- orientation;
- source feature/provenance IDs on generated faces and edges;
- exact or analytic curve/surface type where available;
- a single geometry tolerance context;
- bounds and volume.

GPU conversion to `float` belongs at the presentation boundary. Export and measurement must not inherit display precision.

### Exact or topology-aware feature application

For each operation:

1. Resolve the feature to a valid `FaceFrame` and material domain.
2. Construct a typed cutter or surface modification from its stages.
3. Apply it to the canonical solid or construct the affected surface loops directly.
4. Validate the result.
5. record all created/modified topology under the feature ID.

For a self-contained route, many prismatic DSTV parts can be generated without a general-purpose arbitrary Boolean:

- build exact/tessellated 2D stock and feature loops per affected planar patch;
- tessellate planar regions with holes using the existing LibTess foundation;
- construct shared entry/exit/shoulder rings;
- connect corresponding rings using consistent indexed topology;
- construct the closed profile section once and reuse face frames.

This is feasible for controlled lines/arcs/cylinders/cones, but it still requires robust loop clipping, intersections, self-intersection checks, edge cases at material boundaries, and manifold validation. If these requirements grow into a private CAD kernel, run the external-kernel decision spike described below rather than accumulating new geometric heuristics.

### CAD-kernel decision gate

Run an early, time-boxed architecture spike comparing:

| Criterion | Self-contained topology path | Mature CAD kernel adapter |
|---|---|---|
| Simple prismatic features | Direct and dependency-light | Strong |
| Complex Boolean robustness | Must be built and maintained | Mature algorithms available |
| Analytic STEP B-rep | Large implementation burden | Native translator path |
| Windows packaging | Simple managed deployment | Native DLL/runtime work |
| Licensing | Existing project terms | Must verify license and notices |
| Determinism/debuggability | Full control | Adapter and kernel version must be pinned |

An Open Cascade Technology (OCCT) adapter is a credible candidate, not a predetermined requirement. Keep it behind an interface such as `ICanonicalSolidEngine`/`ICadExporter`; document native deployment and licensing before adoption. Whichever route is chosen must pass the same geometry and export contracts.

## Hole and contour construction

### Through and blind holes

Do not delete whole triangles by sample majority. Intersect/split the affected region at the exact feature boundary or subtract a canonical cutter. Entry, shoulder, bottom, and exit loops must share the wall topology. A blind bottom is an intentional face, not a cap inferred from nearby vertices.

### Compound countersink/counterbore

The parser must provide one ordered compound feature. Geometry should create its stages together:

```text
surface entry radius
  -> conical or cylindrical preparation
  -> exact shoulder at depth Y
  -> core cylinder to defined depth/exit
  -> bottom condition only when semantically required
```

The companion core diameter defines continuity. Remove `HasHoleContinuationAtPlane`-style support-point guesses from correctness decisions.

### AK and IK

Apply AK/IK to every certified profile and face. The current fixture inventory contains 28 IK blocks in five files; 22 of those blocks are on non-`B` profiles and are ignored by the current geometry branch. This is a direct coverage gap, not a cosmetic overlay issue.

If a contour cannot be applied because it is outside the face material domain, self-intersecting, or ambiguous, issue a blocking diagnostic tied to its source rows. Do not drop it and continue with nominal stock.

### SC/end cuts

`MeshMath.PlaneCut` explicitly leaves open boundaries, and the current selection of the half with more triangles is not a manufacturing definition of the retained side. Represent SC semantics explicitly, close the cut surface, and validate the resulting solid before enabling export.

## Partial-depth bevel/preparation model

Relevant code: `DstvGeometryBuilder.cs:5187-5507`.

The existing builder calculates an inset approximately as `Y * tan(abs(Phi))`, clamps it, creates only top and bottom rings, and connects them through the full stock thickness. This discards angle sign and has no transition plane at `Y`.

Use layered topology. A one-sided edge preparation on a 20 mm plate with `Y = 5 mm` needs, conceptually:

1. prepared surface boundary at depth 0;
2. transition/land boundary at exactly depth 5;
3. unprepared vertical land from depth 5 to the opposite surface;
4. optional opposite-side preparation with its own signed pair and depth.

For every prepared edge, preserve the authoritative signed `Phi`, `Y`, pair/side meaning, and source point/edge ownership. Compute actual intersections at adjacent edges. Reject or explicitly resolve transitions that self-intersect, reverse a loop, collapse a narrow feature, or produce incompatible adjacent edge preparations.

Required cases include:

- positive and negative Phi;
- first pair, second pair, and both;
- `Y = 0`, mid-depth, and full thickness;
- remaining land and double-sided preparations;
- adjacent edges with different preparations;
- concave vertices and arcs;
- AK and IK edges;
- preparations on non-`B` profiles.

Acceptance is based on analytic cross-sections at the surface, transition plane, land, and opposite surface. A projected silhouette is insufficient.

## Semantic rendering contract

Separate display layers by meaning:

- profile silhouette/topological boundary;
- machining feature boundary;
- preparation boundary;
- markings;
- selection/diagnostic emphasis;
- optional tessellation-debug edges.

Manufacturing line data should resemble:

```text
SemanticEdge
  TopologyEdgeId
  FeatureId
  SourceRows
  CurveGeometry
  Category
  VisibilityStyle
```

Tessellate the curves for the GPU only at the end. Hidden-line visibility can use the depth buffer, but ownership cannot be computed from screen-space or triangle-proximity heuristics. Retire the default path that combines inferred feature edges with idealized contour overlays. Keep triangle-edge visualization only as a separately labeled developer diagnostic.

## Tolerance policy

Replace scattered fixed thresholds with a `GeometryToleranceContext`:

- source/semantic comparison tolerance;
- coordinate normalization tolerance;
- topology snap/weld tolerance;
- curve approximation chordal and angular tolerances;
- validation/dimensional tolerance;
- display-only selection/highlight tolerance.

These are different concepts and should not share one magic number. Scale-aware values may use part diagonal, but cap them within manufacturing-approved absolute limits. Record all values in build/export reports. Feature identity and topology must not change merely because display tessellation quality changes.

## Geometry validation report

For every build, report:

- semantic operation count and applied/skipped/failed count;
- finite coordinates and valid indices;
- contour closure/orientation and self-intersection;
- degenerate/duplicate faces;
- free, non-manifold, and inconsistently oriented edges;
- connected shell/solid count;
- positive volume and bounds;
- unexpected internal/coincident faces;
- feature-specific dimensional checks;
- geometry time, tessellation time, triangle count, and peak memory if available.

The result must carry `ExactValidated`, `ApproximatePreview`, `Unsupported`, or `Failed`. A caught exception plus warning must never become `ExactValidated`.

## Migration strategy

1. Freeze current screenshots/logs as failure evidence and add semantic/topology regressions.
2. Add new source/semantic and validation contracts without changing rendering.
3. Implement canonical `B`, then `I`, then `L` behind a feature flag.
4. Compare old/new bounds, features, sections, timings, and images for every fixture.
5. Render semantic edges from the new path; disable triangle inference there.
6. Apply compounds and layered preparations.
7. Expand the certified profile matrix.
8. Remove the legacy export path first; keep preview fallback only until remaining profiles migrate.
9. Remove suppression heuristics only after all supported profiles use owned edges.

Avoid a single rewrite of the 6,000-line builder. Introduce narrow services with tests and commit by behavior: parsing, face frames, base profile, one feature family, validation, rendering consumer, then export consumer.

## Geometry definition of done

- Supported profiles are one valid solid, not overlapping visual prisms.
- Every BO/AK/IK/SC operation is applied exactly once or blocks with a source-linked diagnostic.
- HEB top/bottom holes and angle-leg holes meet section/dimension tests with no unrelated owned-edge failures.
- Countersinks/counterbores are explicit compound features with exact shoulders and core continuity.
- Partial-depth preparations contain correct transition and land topology and preserve sign.
- No production highlight depends on tessellation adjacency inference.
- Canonical geometry is double precision and validated; GPU mesh conversion is a consumer.
- Build complexity follows feature count and requested chord error, not global repeated subdivision.
