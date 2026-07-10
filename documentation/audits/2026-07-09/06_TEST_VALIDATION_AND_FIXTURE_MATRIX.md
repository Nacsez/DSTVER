# Test, validation, and fixture matrix

## Testing principle

The present tests are useful scaffolding but frequently prove only that a mesh is nonempty, has a changed/large triangle count, or contains endpoints near a feature. Those assertions do not establish that a hole is correctly placed, that a long unrelated segment does not cross the area, that a shell is closed, or that an operation was not omitted.

Make semantic and geometric invariants authoritative. Use screenshots as a secondary visual regression layer.

## Current evidence limitations

- The newest bundled successful run is `../build-logs/20260221-231503`, reporting 23 tests. Important builder and geometry-test files are dated later, so the log is stale.
- The audit environment did not have `dotnet`; current source was not compiled or executed.
- The worktree is extensively modified/untracked relative to HEAD, so saved binaries and manual exports lack release provenance.
- `GeometryTests.cs` uses private-method reflection and coarse point/count assertions in several places.
- The small-hole legacy test expects more than 15,000 triangles, effectively locking in a brute-force workaround rather than accuracy/performance.
- Export tests use one `B` fixture and assert only that files exist and are nonempty.
- No substantive camera, orientation-cube, UI command-state, topology, STEP schema, or independent round-trip tests were found.

## Test pyramid

### 1. Lossless parser and semantic tests

Pure, fast tests for raw lexemes, field ownership, source spans, face frames, compound grouping, diagnostics, and normalized coordinates. Copy minimal authoritative rows from the supplied standard into fixtures and record the page/section.

### 2. Analytic geometry unit tests

Test exact line/arc intersections, section construction, profile dimensions, radius/depth stage profiles, bevel transition rings, winding, and tolerance behavior. Keep these independent of OpenGL and file UI.

### 3. Canonical solid/topology tests

Build small synthetic parts and assert operation accounting, sections, volume, bounds, closure, manifoldness, orientation, degeneracy, connected components, and ownership.

### 4. Fixture conformance tests

Run real bundled NC1 files with machine-readable expected manifests: profile, source feature counts by type/face, expected supported/unsupported status, key dimensions, and known prior failure evidence.

### 5. Rendering contract tests

Assert semantic line ownership and complete segment behavior in model space. Add deterministic golden images at canonical orientations only after geometry assertions pass.

### 6. Export round-trip tests

Validate STL and STEP with independent parsers/kernels, then compare topology and dimensions to the canonical model.

### 7. UI/integration tests

Cover snapshot consistency, command eligibility, warnings, camera actions, cancellation, settings, and import/export failure behavior.

### 8. Release interoperability and performance tests

Run the chosen external CAD matrix and benchmark reference fixtures on named hardware/VM images.

## Required profile × face × feature matrix

Turn this into data, not hardcoded one-off tests. Each cell must be `Certified`, `PreviewOnly`, `UnsupportedByStandard`, or `NotYetImplemented` with a diagnostic code.

| Profile | Base-section requirements | Priority feature coverage |
|---|---|---|
| B | Exact width/thickness/length, arbitrary AK/IK loops | BO all legal faces, AK, IK, SC, slots, compounds, preparations |
| I | Distinct web/flange thickness, flange width, depth, root radius when available | Web and top/bottom flange BO, face AK/IK, end cuts, edge-near-web cases |
| L | Distinct legs/thicknesses and heel geometry | BO on each leg, IK on each face, heel/toe boundary cases, unequal legs |
| U | Distinct web/flange thickness and radii | BO/AK/IK per legal face, lip/flange boundary cases |
| M | Hollow-section wall definitions and internal void | Face BO/contours, wall depth, long-member precision |
| T | One coherent section, no overlapping prisms | Web/flange operations and face mapping |
| RU/RO | Resolve and document bar versus tube mapping first | Diameter/wall validation, end caps, BO legality |
| Unknown/lowercase/dialect | Explicit normalization or unsupported status | Never silently empty; certified export blocked until mapped |

For every legal face/profile combination, include through hole, blind hole, compound countersink, compound counterbore, slot, outer contour, inner contour, marking, SC/end cut, and preparation where the standard permits it.

## Named high-value fixtures

### I-beam regression set

- `testdata/dstv-samples/3__D1__I_HEB400__L2000.nc1`
- `testdata/dstv-samples/0008-SE0008__DNA__I_S12X31-8__L943p7.nc1`
- `testdata/dstv-samples/DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1`
- `testdata/stl-exports/DSTVER_Screenshot_20260618_180439.png`
- `build-logs/overlay-debug/overlay-debug-20260618-215754-pid41912.log`
- `build-logs/overlay-debug/overlay-debug-20260618-220030-pid43016.log`

Required truth data:

- face and source row for each BO/IK;
- exact normalized centers, entry/exit/depth, and profile material thickness;
- expected section loops at five strategic planes;
- zero extra owned manufacturing edges;
- performance/triangle budget.

### Angle regression set

- `testdata/dstv-samples/DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1`
- `testdata/dstv-samples/Frame_35__DNA__L_L50-50-7-8__L4301p89.nc1`
- related angle frames 22–25, 32–35
- `build-logs/overlay-debug/overlay-debug-20260618-220030-pid43016.log`

The first angle fixture contains BO plus multiple bottom-face IK contours. Assert physical openings for both feature families. Include a negative assertion for the logged long segments that cross a hole zone even when their endpoints are outside it.

### Countersink and bevel set

- `testdata/dstv-samples/TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1`
- `testdata/dstv-samples/1-EM1__D1__B_PL1-2X18__L457p2.nc1`
- minimal rows taken from reference PDF pages 10, 11, 13, and 14

Add purpose-built small fixtures for standard attached fabrication-code forms, no-angle step/counterbore, coaxial core, nearly coaxial negative grouping, positive/negative Phi, both preparation pairs, concave/arc edges, and partial depth with measurable remaining land.

### Scale/camera set

- Small: `testdata/dstv-samples/3__Dp535__B_PL5-16__L63p5.nc1`
- Large: `testdata/dstv-samples/7-B2__D7__M_HSS12X6X3-8__L9740p9.nc1`
- Add synthetic off-origin, zero-thickness-invalid, and extreme-aspect parts.

## Operation-accounting invariant

Every build should emit a table such as:

| Source feature ID | Source line(s) | Semantic kind | Geometry result ID(s) | Status | Diagnostic |
|---|---:|---|---|---|---|

Automated pass condition:

- each valid supported operation has exactly one successful accounting record;
- no operation silently disappears;
- no source operation is applied twice;
- an unsupported/ambiguous operation has exactly one blocking record;
- certified status requires zero blocking or unaccounted records.

This single invariant would expose the current ignored non-`B` IK/AK/SC problem.

## Topology and dimensional assertions

For a closed exported solid require:

- finite vertices and valid indices;
- no zero-area or duplicate triangles/faces;
- each undirected manifold edge has exactly two incident faces;
- adjacent faces use consistent orientation;
- intended shell/component/cavity count;
- positive signed volume within analytic/independent tolerance;
- no known self-intersection or coincident internal surfaces;
- exact bounds within manufacturing tolerance;
- section loops match expected count, placement, radius/line geometry, and winding.

For holes/preparations:

- fit circles/cones/cylinders/slots to section data;
- check center, diameter/radius, depth, shoulder, exit, and angle;
- check remaining land at the exact `Y` plane;
- prove unaffected material regions remain unchanged.

Establish product-owned tolerances. A possible starting target for semantic/canonical geometry is 0.05 mm absolute for typical fixtures, but the manufacturing owner must approve tolerances by operation, part scale, and source precision. Display chord error is not the same as manufacturing acceptance tolerance.

## Rendering-edge assertions

Every manufacturing-highlight segment must include a feature and topological owner. Tests should inspect the complete curve/segment:

- minimum distance from segment to expected boundary;
- intersection with forbidden feature zones;
- coverage and closure of expected loops;
- unexpected length outside the owned curve;
- duplicate/overlapping segments;
- behavior under different display tessellation settings.

Do not accept “no local endpoints” as a reason to skip the assertion. A long artifact often has both endpoints outside the window.

## Bevel/preparation test table

| Case | Required sections/assertions |
|---|---|
| One-sided, mid-depth | Surface edge, exact transition at Y, vertical remaining land |
| Opposite sign Phi | Preparation appears on documented side/direction, not `abs(Phi)` equivalent |
| Both pairs | Two preparations and correct central land/no overlap |
| Y=0 | No unintended full-thickness slope; semantics handled explicitly |
| Y=thickness | Full-depth result has correct angle and no inverted loop |
| Concave corner | No self-intersection/crossed offsets |
| Arc edge | Radius/continuity within chord/geometry tolerance |
| Adjacent unequal preps | Correct corner transition or blocking diagnostic |
| IK prep | Internal boundary and topology remain valid |

## Camera assertions

- Bounds fit for small/large fixtures at aspect ratios 0.5, 1, 1.78, and 2.5.
- All matrices finite at exact top/bottom views.
- Wheel delta 240 equals two delta-120 events; delta 60 gives a half step.
- Reverse zoom is reciprocal within floating-point tolerance.
- Same notch count yields the same distance ratio across scales.
- Dynamic near/far contains the transformed bounds throughout allowed navigation.
- Pan moves a consistent viewport fraction at multiple distances.
- All cube faces pick correctly at 100/150/200% DPI; drag-ending-over-cube does not click.

## Export assertions

### STL

Run under at least `en-US`, `de-DE`, and `fr-FR`; output must parse identically. Test invariant formatting, invalid/empty data rejection, topology, winding, volume, bounds, read-back feature dimensions, binary/ASCII parity, atomic failure behavior, and deterministic bytes for identical input/options.

### STEP

Strictly parse Part 21, validate declared schema/entities, require one rooted shape/solid and explicit units, import through an independent kernel, run shape validity, and compare analytic/dimensional properties. Add a manual release matrix for the CAD systems used by target shops. No test should pass merely because output contains text.

## Performance budgets

Define reference hardware and cold/warm methodology. Track:

- parse/normalize time;
- canonical solid build time;
- tessellation/edge extraction time;
- export time;
- peak managed/native memory;
- triangle/entity counts;
- cancellation latency.

As an initial target for discussion, a typical ~2 m HEB with ~11 features should build interactively in under about 2 seconds on reference hardware, versus the logged ~60+ seconds. Final budgets must be product-owned. Geometry complexity must be governed by features and chordal tolerance, not the ratio of part length to smallest hole.

## CI evidence bundle

For every release candidate, publish:

- clean commit and environment/SDK/package lock metadata;
- test results and coverage;
- parser/feature capability matrix;
- geometry validation reports;
- performance benchmark results;
- generated STL/STEP plus hashes;
- independent read-back reports;
- a small, approved set of golden images;
- installer/package smoke-test result.

## Test-work completion gate

- Every confirmed failure has a failing regression before implementation and a green invariant afterward.
- Tests prove dimensions, topology, ownership, and operation accounting, not only counts or pixels.
- The full profile/face/feature capability matrix is machine-readable and rendered into user documentation.
- Fresh clean Release evidence exists for the exact commit being considered.
- No production label is granted to a matrix cell without independent export validation.
