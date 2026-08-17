# DSTVER Foundation

## Product intent

DSTVER is a DSTV/NC1 parser and visualizer undergoing a gated canonical-geometry
migration. The target pipeline is:

1. Capture the exact `.nc1` bytes once as an immutable, SHA-256-addressed `SourceSnapshot`.
2. Losslessly lex and parse the header plus manufacturing blocks into explicit semantics and diagnostics.
3. Account for every source operation and build immutable canonical topology.
4. Validate topology, dimensions, semantic ownership, and source identity.
5. Derive display and authoritative exchange outputs from validated topology.

During the canonical migration, a separately gated beta exchange route writes the currently
processed display mesh as validated STL or faceted STEP. That route requires one coherent,
closed, consistently wound component and identifies the result as a faceted model for display
and visualization. It preserves operation disclosure and is intentionally distinct
from the stricter authoritative canonical export path described by
`documentation/architecture/ADR-0001-canonical-solid-engine.md`.

The core rule is:
`header values + profile code + matrix blocks + matrix row values = resulting geometry`.

## Current architecture in code

1. Parsing entrypoint:
`Core/Parsing/DstvPartParser.cs`.
2. Header mapping and legacy parsing helper:
`Core/Parsing/TextParser.cs` (`Headerizer`, `TextParser.Arrayer`).
3. Domain model:
`Core/Domain/DstvModel.cs`.
4. Immutable source, diagnostic, lifecycle, and accounting contracts:
`Core/Domain/SourceSnapshot.cs`, `SourceDiagnostics.cs`, `LifecycleStatus.cs`, and
`OperationAccounting.cs`.
5. Canonical topology and validation foundation:
`Core/Geometry/Topology/`.
6. Compatibility geometry builder:
`Core/Geometry/DstvGeometryBuilder.cs`.
7. Legacy profile renderer:
`Core/Rendering/ProfileRender.cs`.
8. Fail-closed export contracts/preflight and deterministic STL candidate pipeline:
`Core/Export/ExportContracts.cs`, `ExportEligibilityEvaluator.cs`, and
`CertifiedStlExportService.cs`. The candidate service is internally validated, but its
release-certification flag remains false pending the independent external-reader and
per-feature dimension gates.
9. Legacy export implementation (not a certified route):
`Core/Export/MeshIO.cs`.
10. Responsive, selection-independent presentation coordination and session reuse:
`UI/Forms/MainForm.GeometryProcessing.cs`, `Core/Execution/KeyedBackgroundWorkQueue.cs`,
and `Core/Execution/BoundedLruCache.cs`. A keyed entry retains the authoritative result for
each loaded source/options identity, while the enlarged bounded LRU provides secondary
cross-node reuse. Detailed topology remains a single-lane CPU worker operation; short nominal
preview preparation runs independently, and OpenGL upload remains on the UI/GL thread.

## Code-backed parsing contract

1. Header precondition:
`DstvPartParser.Parse` requires at least 26 lines, otherwise it throws `InvalidDataException`.
2. Header mapping:
line positions are fixed and loaded by `Headerizer.LoadHeader`.
See `documentation/DSTV_HEADER_26_LINE_MAP.md`.
3. Block scan start:
matrix parsing starts at line 27 (index `26`).
4. Block header recognition:
uppercase two-character codes matching `^[A-Z][A-Z0-9]$` are treated as block headers.
5. Terminator:
`EN` is recognized case-insensitively and stops parsing. If `EN` is missing, parsing runs to EOF.
6. Unknown/unsupported block code:
rows are skipped and a warning is emitted.
7. Row outside any recognized block:
a warning is emitted (`Unexpected row outside a block`).

## Numeric parsing behavior

1. Header numeric fields:
`Headerizer` parses with invariant culture first, then current culture.
2. Header numeric parse failure:
value becomes `0.0f` and parsing continues.
3. Matrix numeric fields in `DstvPartParser`:
parsed as `double` with invariant/current culture fallback.
4. Annotation-suffixed tokens:
values like `62.18s` are parsed by numeric prefix so the row remains usable.
5. `TextParser.Arrayer`:
supports `NumericAnnotation` tokens, but this path is not the geometry pipeline used by `DstvPartParser`.

## Geometry behavior contract

1. Profile `B` uses the full contour-driven solid-feature path.
2. For `B`, block-derived solid features currently applied are:
`AK` outer contour, `IK` inner contours, `BO` holes/slots/countersinks, and `SC` cut planes.
3. The release UI selects `ValidatedSolidPreview` for non-`B` profiles. It starts from a coherent
profile volume, applies supported through `BO` features with polygonal Boolean/planar-region
construction, applies supported face-specific `AK`/`IK` contours on I sections, and rejects a
result unless the final mesh is one closed, consistently wound two-manifold component.
4. For `I`, `U`, `M`, and supported `L` cases, if the primary combined feature build is rejected, the release path
attempts a printable nominal-wall recovery. It rebuilds coherent nominal stock, physically
applies every individually resolvable supported through `BO`, and accepts only a printable final
topology. Unsupported or unapplied operations retain source-linked blocked accounting; a
usable recovery emits `VALIDATED-SOLID-PREVIEW-PARTIAL`, not
`VALIDATED-SOLID-PREVIEW-BLOCKED`. The `L` path supports unambiguous Front holes through the
vertical leg and Bottom holes through the horizontal leg. `T`, `RU`, and `RO` do not yet use this
recovery helper and retain the fail-closed validated fallback.
5. A through-hole overlay never substitutes for a solid subtraction. Only successfully
committed physical operations are recorded as preview-applied or emitted as normal physical
contours. When no printable recovery is possible, the release path falls back to coherent
nominal stock, keeps the affected operation unapplied, omits its ring/path from the viewport,
and emits `VALIDATED-SOLID-PREVIEW-BLOCKED`. Source intent remains available in source data,
operation disclosure, diagnostics, and logs.
6. The historical `ProfileRender` plus adaptive sampled-cut path remains only as an explicitly
selected compatibility/characterization mode. It is not the release UI default.
7. Normal hole/contour overlays are derived from geometry present in the processed solid. The
stable pre-feature `ProfileBoundarySourceMesh` supports stock validation and dimensions; the
topology-faithful `FeatureEdgeSourceMesh` drives rendered physical feature boundaries. Face-mapped
markings remain a separate display-only layer for both `B` and supported non-`B` profiles.
8. `SI` and plane-scoped `S0`-`S9` markings render as a dedicated single-stroke text layer.
9. `KO`/`PU` and plane-scoped `K0`-`K9` / `P0`-`P9` markings render as a separate geometry-marking layer. Semantic contours, geometry markings, and text markings have distinct theme-aware colors and remain display-only.
10. Additional plane definitions `E0`-`E9` are parsed and used by plane-scoped marking blocks.
11. Build warnings include all parse warnings plus geometry-stage warnings.
12. A nominal coherent profile may be displayed while detailed geometry builds in the background.
It is never treated as processed geometry and cannot enter the beta export routes. Multi-part
work is independent of tree selection, and completed detailed geometry is retained for each
loaded SHA/options/pipeline identity. A 64-entry/768 MiB LRU is a secondary reuse layer and does
not revoke a loaded node's authoritative retained result.

## Test-backed contract map

The test assembly protects behavior rather than treating nonempty output as proof:

1. Immutable source, parsing, typed semantics, diagnostics, and operation accounting:
   `SourceContractTests`, parser/semantic suites, and capability-matrix tests.
2. Canonical/preview geometry, topology, feature application, contour ownership, and marking
   orientation: topology/canonical suites, profile/fixture regression tests, and
   `TextMarkingOrientationRegressionTests`.
3. Orthogonal surface/Overlay state and invariant markings:
   `ViewportPresentationContractTests`, `RenderingRegressionTests`, and UI surface contracts.
4. Selection-independent work, identity/generation safety, progress, and retention:
   keyed queue/cache/ledger tests, `ImportProcessingPlannerTests`, generation coordinator tests,
   and UI integration contracts.
5. Responsive UI, reviewed icons, Parts List gestures/Best Fit, settings, and orientation aids:
   layout/surface tests, asset/icon tests, Parts List logic/live integration tests, settings
   persistence tests, and orientation widget core/integration tests.
6. Offline Help correctness and pedagogy: `HelpKnowledgeBaseShellTests`,
   `HelpExportContentTests`, and documentation guidance tests.
7. Export eligibility, immutable capture, closed-manifold preflight, deterministic serializers,
   atomic output, read-back, and reporting: export safety/preflight/serializer suites plus dated
   independent consumer evidence.
8. Installer/release layout, legal payload, assets, Help, runtime, and workflow contracts:
   release configuration/layout tests and the repository-local smoke pipeline.

The full manual presentation/accessibility/gesture matrix remains in
`documentation/UI_VALIDATION_CHECKLIST.md`; OpenGL-driver and target-consumer behavior cannot be
fully proven by source inspection tests.

## Current boundaries and priorities

1. Decide and enforce canonical `RU`/`RO` mapping across docs, renderer, and tests.
2. Expand validated non-`B` solid-feature support beyond the current I-section
`AK`/`IK`/through-`BO` coverage, particularly `SC`, blind/countersunk, and other profile-family
contours.
3. Implement/validate additional matrix block families beyond marking planes against standard references.
4. Extend plane-scoped support past markings into `Bn` / `An` / `In` families where needed.
