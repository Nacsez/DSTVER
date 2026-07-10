# DSTVER Foundation

## Product intent

DSTVER is a DSTV/NC1 parser and visualizer undergoing a gated canonical-geometry
migration. The target pipeline is:

1. Capture the exact `.nc1` bytes once as an immutable, SHA-256-addressed `SourceSnapshot`.
2. Losslessly lex and parse the header plus manufacturing blocks into explicit semantics and diagnostics.
3. Account for every source operation and build immutable canonical topology.
4. Validate topology, dimensions, semantic ownership, and source identity.
5. Derive display and certified STL from the same validated topology.

Legacy mesh generation remains available for visibly approximate preview during the
migration. It is not certified geometry and cannot enter the certified export path.
Production STEP is deferred by `documentation/architecture/ADR-0001-canonical-solid-engine.md`.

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
3. Non-`B` profiles use base meshes from `ProfileRender` and emit an explicit legacy-profile warning, but they are not feature-free: directional `BO` hole cuts are applied where the face and profile geometry can be resolved.
4. Non-`B` directional holes use adaptive mesh refinement, and the renderer derives profile feature edges while suppressing internal hole tessellation artifacts.
5. Hole/contour overlays and face-mapped markings are generated for both `B` and supported non-`B` profiles.
6. `SI` and plane-scoped `S0`-`S9` markings render as single-stroke overlay text.
7. `KO`/`PU` and plane-scoped `K0`-`K9` / `P0`-`P9` markings render as contour-style closed overlay geometry.
8. Additional plane definitions `E0`-`E9` are parsed and used by plane-scoped marking blocks.
9. Build warnings include all parse warnings plus geometry-stage warnings.

## Test-backed guarantees in repo

1. Parser smoke coverage on representative `I`, `L`, and `B` files:
`tests/DSTVER.Tests/ParserTests.cs`.
2. Geometry behavior checks for `B` and non-`B` fallback:
`tests/DSTVER.Tests/GeometryTests.cs`.
3. STL and STEP export non-empty output checks:
`tests/DSTVER.Tests/ExportTests.cs`.

## Current boundaries and priorities

1. Decide and enforce canonical `RU`/`RO` mapping across docs, renderer, and tests.
2. Expand non-`B` solid-feature support beyond the current directional `BO` path, particularly contour-driven `AK`/`IK` geometry and `SC` cuts.
3. Implement/validate additional matrix block families beyond marking planes against standard references.
4. Extend plane-scoped support past markings into `Bn` / `An` / `In` families where needed.
