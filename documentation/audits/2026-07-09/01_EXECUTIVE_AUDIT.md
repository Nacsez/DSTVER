# Executive engineering audit

## Overall assessment

DSTVER already has a useful inspection shell: DSTV/NC1 ingestion, multiple profile views, OpenGL display, fixture coverage, overlays, and export entry points. Its primary risk is that the program currently treats a presentation mesh as the manufacturing model. That works for many simple plate cases but breaks exactly where manufacturing semantics become three-dimensional: holes across different faces, internal contours on structural profiles, stepped/countersunk holes, partial-depth preparations, and export of a closed solid.

The reported failures were corroborated by the supplied source, NC1 fixtures, debug logs, and screenshots:

- I-beam top/bottom holes are grossly mapped to the expected flange surfaces, but sample-based triangle deletion creates fragment boundaries. The renderer later highlights some of those fragments as if they were feature contours.
- Angle holes receive an idealized circular overlay plus unrelated one-face/sharp edges from the subdivided triangle mesh. Long lines can escape the current suppression zones.
- Non-`B` profile geometry does not apply AK/IK contours at all, even though the bundled angle, I, and U fixtures contain them.
- Countersink and stepped-hole rows are not parsed and grouped according to the complete DSTV record semantics.
- Bevel `Y` is converted to an inset, but the mesh contains only top and bottom rings, so a partial-depth preparation is connected through the entire thickness.
- The current STEP writer does not write a STEP solid, shell, or even a complete product/shape representation. It writes points and triangle polylines in a geometric curve set, and the header has a syntax defect.

## Prioritized findings

| Priority | Finding | Consequence | Required disposition |
|---|---|---|---|
| P0 | Non-`B` profiles use the incomplete legacy path | AK/IK/SC manufacturing operations can be absent from the exported/displayed solid | Block affected export; replace with canonical profile/face geometry |
| P0 | Directional BO cutting deletes sampled triangles | Jagged/non-exact holes, loose walls, huge meshes, spurious highlighted edges | Replace with exact feature construction/subtraction and shared topology |
| P0 | Manufacturing edges are reconstructed from triangle adjacency | I/angle artifacts remain heuristic and unprovable | Render semantic/topological edges with owner IDs |
| P0 | Parser discards DSTV suffix and source semantics | Coordinates, fabrication codes, notches, slots, and compounds can be misclassified | Introduce a lossless lexer and typed semantic normalization |
| P0 | Partial-depth bevels have no transition-depth topology | Geometry is physically wrong even when silhouette looks plausible | Use depth-layered rings/topology and preserve signed angle semantics |
| P0 | STEP is not a production shape representation | Downstream CAD may reject it or import only disconnected wires | Replace or disable; validate a standards-complete representation |
| P0 | Export accepts fallback, stale, empty, or incomplete geometry | A success message can accompany missing machining or invalid geometry | Centralize export eligibility and fail closed |
| P1 | Fixed/cubic zoom and fixed clip planes ignore part size | Jerky zoom, clipping, poor navigation across 63.5–9740.9 mm fixtures | Fit and scale camera from bounds; exponential wheel zoom |
| P1 | Legacy profile solids overlap and have internal faces | STL/STEP topology and cuts are unreliable | Create one unioned/watertight section extrusion per profile |
| P1 | No geometry validity or operation-accounting report | The UI cannot distinguish exact from approximate | Add a validation report consumed by render, diagnostics, and export |
| P1 | Current tests check points/counts, not topology/semantics | Regressions can pass while long artifact lines or omitted operations remain | Add analytic sections, feature ownership, manifold, and round-trip tests |
| P1 | Synchronous builds can take tens of seconds | UI freezes on realistic HEB/angle cases | Remove global refinement; add background work, cancellation, budgets |
| P2 | Orientation cube, pan, status, settings, and help contain defects | Auxiliary behavior undermines inspection confidence | Correct after geometry contracts are stabilized |
| P2 | Open-source/release plumbing is incomplete | Difficult to reproduce, support, secure, and deploy responsibly | Add CI/release/docs/security/package governance |

## Why the current patches have not converged

The current pipeline loses semantic ownership, then attempts to reconstruct it:

```mermaid
flowchart TD
    A["DSTV rows"] --> B["Partially parsed operations"]
    B --> C["Triangle display mesh"]
    C --> D["Subdivide and sample-delete triangles"]
    D --> E["Infer edges from adjacency"]
    E --> F["Suppress likely artifacts with thresholds"]
    F --> G["Yellow manufacturing-looking lines"]
```

Once an edge is merely an edge between tessellated triangles, the renderer cannot know whether it represents a hole rim, a profile crease, an internal overlap, a subdivision boundary, or an accidental free edge. The many spatial tolerances in `RenderMesh.cs` are therefore trying to recover information that should never have been discarded.

The replacement flow should retain identity:

```mermaid
flowchart TD
    A["Lossless DSTV source"] --> B["Typed features and face frames"]
    B --> C["Validated canonical solid"]
    C --> D["Display tessellation"]
    C --> E["Owned semantic edges"]
    C --> F["STL or STEP"]
    D --> G["Viewer"]
    E --> G
```

## Target data contracts

### Parse result

Return more than a `DstvPart` or exception:

- immutable raw source and content hash;
- normalized part and profile header;
- typed features with source line/column ranges;
- diagnostics with severity, standard/dialect interpretation, and recovery action;
- a semantic completeness state: `Complete`, `CompleteWithDialectWarnings`, `Incomplete`, or `Invalid`.

### Geometry result

Return:

- canonical double-precision geometry/topology;
- a display mesh derived from it;
- semantic/topological edges grouped by owning feature;
- operation-accounting map from source feature to applied result;
- validation report: finite values, closure, orientation, manifoldness, degeneracy, self-intersection checks, volume/bounds, and unsupported operations;
- fidelity state: `ExactValidated`, `ApproximatePreview`, `Unsupported`, or `Failed`.

### Export result

Return a structured result, never only a file write:

- exporter/version/schema and explicit units policy;
- source and geometry hashes;
- preflight validation result;
- output path/hash/size;
- post-write parse/round-trip validation result;
- warnings and blocking errors.

## Profile strategy

The existing `ProfileRender` primitives are acceptable only as a temporary preview fallback. They are separate boxes/quads with duplicated vertices and internal/overlapping faces. Replace each supported profile with a closed section definition that respects distinct web/flange/leg thicknesses and available root radii, then extrude that section once. Define `FaceFrame` mappings for the DSTV faces `v`, `o`, `u`, and `h`; the same mapping must be used by BO, AK, IK, measurements, overlays, and export.

Implement profiles in controlled increments rather than simultaneously:

1. `B` as the reference implementation.
2. `I` because it reproduces the top/bottom-hole issue.
3. `L` because it reproduces the unrelated-line issue and contains ignored IK fixtures.
4. `U`, `M`, and other profiles after their code semantics and thickness rules are confirmed.
5. Resolve the documented `RU`/`RO` round bar/tube inversion before claiming either supported.

## Quality bar

A screenshot that looks correct is evidence, not proof. Production acceptance requires all of the following:

- analytic feature dimensions and section cuts match the parsed operation;
- every requested operation is accounted for;
- closed export geometry is manifold, consistently oriented, non-degenerate, and positive-volume;
- every highlighted manufacturing line has an owning feature/topological edge;
- display tessellation tolerance changes triangle density without changing feature semantics or export dimensions;
- results are deterministic across locale and repeated runs;
- representative files round-trip through independent readers.

## Scope boundary and confidence

This audit did not modify or execute the application. The environment lacked `dotnet`; current compile/test status must be established in the development environment. Conclusions are based on direct source inspection, the included standard extract/PDF, fixture enumeration, saved artifacts, and diagnostic logs. The evidence strongly identifies the artifact mechanisms. Exact DSTV coordinate-reference and two-pair bevel side mapping must still be locked from the normative diagrams and golden records before implementation; this package intentionally does not guess those semantics.
