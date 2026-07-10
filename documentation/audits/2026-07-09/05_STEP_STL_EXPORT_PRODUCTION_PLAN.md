# STEP and STL export production plan

## Ship decision

The current STEP output must not be labeled or shipped as production STEP. The STL output is at best an experimental export for simple, independently validated `B` parts. Both formats currently consume display-oriented geometry and can report success for empty, stale, fallback, incomplete, or invalid meshes.

Export hardening starts with canonical geometry and a shared preflight service. It cannot be completed inside the two writer functions alone.

## Current STEP findings

Relevant code: `Core/Export/MeshIO/Step.cs:14-84`.

- The `FILE_NAME` header record is missing its terminating semicolon. The defect is visible in the saved `test.step` and `thing.step` examples.
- The writer creates `CARTESIAN_POINT` and `POLYLINE` entities for each triangle and attaches them to a `GEOMETRIC_CURVE_SET`.
- It creates no product/product-definition chain, shape relationship, geometric representation context, units, faces, shell, B-rep, tessellated face set, or solid.
- It declares a schema but does not create the representation that the UI/help imply.
- It silently skips bad triangle indices and reads only one of the mesh's two index collections.

This is triangle-outline wire data, not a tessellated shell and not a CAD solid. Correcting the semicolon would make the header less invalid but would not make the geometry production-capable.

## Current STL findings

Relevant code: `Core/Export/MeshIO.cs:14-51`.

- ASCII numeric interpolation uses current culture. A comma-decimal Windows locale can emit invalid or ambiguously parsed STL coordinates.
- Invalid indices and incomplete trailing index data are silently skipped.
- Degenerate triangles get a zero normal rather than blocking validation.
- Empty meshes still create a syntactically nonempty container.
- There is no topology, winding, finite-coordinate, duplicate-facet, volume, or unit preflight.
- Writes target the final filename directly; a failure can leave a truncated file.
- STL has no normative unit field, but the UI/report does not make the millimetre assumption sufficiently explicit.
- ASCII output is large and synchronous with no progress/cancellation.

Two supplied plate STLs are encouraging but narrow manual evidence. Coordinate-welded incidence checks found closed two-edge manifold incidence and positive volume for `plate with holes.stl` and `smallplate.stl`. This does not certify the current writer or general geometry: the files are untracked manual outputs, are limited to `B`, and no CI round-trip/dimensional checks exist. Additional orientation analysis should be part of the formal validator.

## Upstream export blockers

Even a perfect STL/STEP serializer would write the wrong manufacturing part when upstream geometry is incomplete:

- non-`B` AK/IK/SC are not applied to the solid;
- non-`B` profiles are overlapping legacy display meshes;
- directional holes are sample-deleted triangles with independently appended walls;
- SC plane cuts are documented as open;
- build exceptions return a warning plus legacy fallback;
- the legacy `B` fallback uses a hardcoded 254 mm depth;
- RU/RO semantics are unresolved and some round primitives contain duplicate/degenerate triangles;
- canonical data and vertices use `float` precision;
- export can take a nonempty cached render mesh without proving it matches the current geometry/tessellation signature.

Certified export must therefore be a capability of `SolidBuildResult`, not a button that accepts any `Mesh`.

## Shared export contract

Suggested interfaces:

```text
ExportRequest
  Format / schema
  Destination
  Units
  TessellationTolerance
  MetadataPolicy
  CertifiedOrReferenceMode

ExportEligibility
  GeometryStatus
  SemanticCoverage
  ValidationReport
  BlockingReasons

ExportReport
  SourceHash / geometryHash
  AppVersion / exporterVersion
  Units / schema / tolerances
  Bounds / volume / entity or facet counts
  PreflightResult
  WriteResult
  IndependentReadbackResult
  OutputHash
```

All command-strip, shortcut, and inline Export-tab routes must execute the same command and same preflight. The command is enabled only when an exportable document is selected, and it must re-check at execution time.

Do not export the render cache. Request an immutable geometry snapshot keyed by source hash, semantic model version, geometry algorithm version, and build/export options. If the snapshot is absent or dirty, build/validate it before opening the final save-success flow.

## Certified versus reference-only mode

During migration, two explicit modes can avoid blocking visual experimentation:

- **Certified manufacturing export** — allowed only for complete semantics and `ExactValidated` geometry.
- **Reference-only preview export** — optional, deliberately chosen, filename/report marked `APPROXIMATE`, and unavailable to batch/automatic workflows unless explicitly opted in.

Never downgrade silently. A fallback warning cannot be acknowledged once and then disappear; status must be embedded in the export report and visible before writing.

## STL implementation requirements

### Preflight

Require:

- nonempty immutable triangle index buffer whose length is divisible by three;
- every index in range;
- finite double coordinates before controlled conversion/formatting;
- zero degenerate and duplicate facets within the approved tolerance;
- consistent outward winding and positive signed volume;
- exactly two incident facets per welded undirected edge for each intended closed shell;
- expected connected component/cavity count;
- no coincident internal sheets or known self-intersections;
- operation-accounting completeness;
- bounds and dimensional checks against canonical geometry.

### Serialization

- Use invariant culture and a deterministic round-trip numeric format.
- Offer binary STL for production-size files; retain ASCII as an inspection option.
- State “millimetres assumed” in the UI and sidecar/export report because STL cannot carry trustworthy units.
- Calculate normals from consistently oriented geometry; do not treat zero normals as recovery.
- Stream large output instead of accumulating it.
- Write to a temporary sibling file, flush, validate/read back, then atomically replace/rename the destination.
- Preserve the previous destination if write, validation, or cancellation fails.
- Perform work off the UI thread with progress and cancellation.

### STL read-back

Use at least two independent parsers in CI/release validation. Recompute bounds, volume, topology, and selected feature measurements. The difference from canonical geometry must be bounded by the requested chordal/angular tolerance.

## STEP representation decision

Choose and document one primary contract before implementation:

1. **Preferred production contract:** analytic AP242 B-rep solid, retaining planar/cylindrical/conical surfaces where possible.
2. **Compatibility contract:** a tested AP203/AP214 B-rep if required by a named downstream shop/CAD matrix.
3. **Reference mesh contract:** a standards-complete tessellated representation or proper closed faceted B-rep, clearly not presented as a parametric analytic solid.

Do not create a bespoke mix of points and polylines and call it a shell.

At minimum the chosen STEP output needs:

- valid ISO 10303-21 syntax and correctly terminated header records;
- a schema that matches every emitted entity;
- product/product-definition/name chain;
- shape-definition relationship and root representation;
- three-dimensional context and placements;
- explicit SI units, including millimetre length and angular/solid-angle units;
- a closed, consistently oriented shell/solid or a standards-valid tessellated representation;
- shared topology rather than disconnected triangle outlines;
- application/exporter version and source identifier/hash according to the metadata policy;
- successful independent parse, shape validity analysis, and round-trip dimensional checks.

### Build versus integrate

Do not expand `Step.cs` entity by entity without a formal representation design and conformance tests. The self-contained route must implement and own the entire Part 21/product/context/topology graph and validators. The more reliable production route is likely a CAD-kernel adapter that writes from the same canonical solid.

OCCT is a technically credible option because its official STEP translator, writer, shape checker, and shape-healing facilities cover the required representation path. Run a time-boxed spike that includes:

- license and redistribution review;
- C# binding maturity and maintenance;
- Windows native packaging and supported architectures;
- deterministic output/tessellation behavior;
- analytic feature preservation;
- write/read-back validity;
- error diagnostics and whether healing changes dimensions.

Do not allow shape healing to hide defects. If healing is used, record every change and rerun dimensional/operation validation.

## STEP acceptance matrix

| Gate | Pass condition |
|---|---|
| Part 21 syntax | Strict parser reports no lexical/header/section errors |
| Schema | Every entity is valid for declared schema; no dangling references |
| Root shape | One discoverable product shape, not loose/orphan geometry |
| Units | Independent reader reports millimetres and correct dimensions |
| Topology | Exactly the intended valid solid(s), no free wires/open shells |
| Analytic fidelity | Planes, cylinders, and cones remain analytic when contract promises B-rep |
| Operation coverage | Every source operation appears exactly once or export was blocked |
| Round trip | Bounds, volume, centers, diameters, depths, angles, and lands within tolerance |
| Interoperability | Opens without repair prompts in OCCT-based validation and the target commercial CAD matrix |
| Determinism | Geometry/entity graph deterministic; explicitly variable timestamp metadata isolated |

Include the NIST STEP File Analyzer and Viewer where applicable for Part 21/quality checks, plus an independent CAD-kernel import. Manual release testing should cover the actual CAD packages used by intended manufacturing shops, not just the application's own importer.

## Failure behavior

Test empty geometry, invalid indices, NaN/Infinity, duplicate facets, open edges, fallback status, unsupported operations, read-only paths, Unicode/long paths, overwrite cancellation, disk-full simulation, interrupted/cancelled export, and concurrent document changes.

Pass means:

- no false success message;
- prior destination is intact;
- temporary files are removed or clearly recoverable;
- structured diagnostics identify stage and cause;
- UI remains responsive;
- source/geometry state cannot change underneath the export snapshot.

## Production rollout

1. Relabel/disable the current STEP command immediately.
2. Introduce `GeometryStatus`, operation accounting, and shared preflight.
3. Route every UI entry point through one export command.
4. Harden STL with invariant formatting, validation, binary option, atomic writes, reports, and read-back tests.
5. Certify STL one profile/feature matrix cell at a time as canonical geometry lands.
6. Complete the STEP representation/kernel decision spike.
7. Implement STEP from the validated canonical solid.
8. Add independent syntax/schema/shape/round-trip/consumer validation.
9. Enable production labels only for matrix cells whose evidence is green.

## Authoritative external references

- [ISO 10303-21:2016 overview](https://www.iso.org/standard/63141.html)
- [OCCT STEP translator documentation](https://dev.opencascade.org/doc/overview/html/occt_user_guides__step.html)
- [OCCT `STEPControl_Writer`](https://dev.opencascade.org/doc/refman/html/class_s_t_e_p_control___writer.html)
- [OCCT `BRepCheck_Analyzer`](https://dev.opencascade.org/doc/refman/html/class_b_rep_check___analyzer.html)
- [OCCT `ShapeFix_Shape`](https://dev.opencascade.org/doc/refman/html/class_shape_fix___shape.html)
- [NIST STEP File Analyzer and Viewer](https://www.nist.gov/services-resources/software/step-file-analyzer-and-viewer)

These references guide validation and an adapter spike; they do not supersede the supplied DSTV standard for manufacturing semantics.
