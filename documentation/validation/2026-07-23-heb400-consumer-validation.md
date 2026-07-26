# HEB400 validated-solid consumer evidence — refreshed 2026-07-25

This record covers the local-provenance `3__D1__I_HEB400__L2000.nc1` fixture after
its three planar AK contour footprints and eleven BO holes were applied to the physical
I-section preview. The fixture itself remains excluded from redistribution; its SHA-256 is
recorded so that an authorized developer can reproduce the result without
publishing source data.

Generated evidence is under the ignored local directory
`artifacts/validation/20260725-heb400-consumers-r9/`.

These are fresh post-amendment containers. The STL uses the compact
`DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_<geometry-hash-prefix>` solid name and the STEP
metadata states `REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`. Those labels
describe the files' intended display/visualization role without changing the canonical
triangle geometry.

## Reproducible export

Command:

```powershell
$env:DSTVER_HEB_EXPORT_VALIDATION_DIR = Join-Path (Get-Location) `
  'artifacts\validation\20260725-heb400-consumers-r9'
C:\tmp\dotnet-sdk-8.0.422\dotnet.exe test `
  tests\DSTVER.Tests\DSTVER.Tests.csproj --no-restore -c Release `
  --filter 'FullyQualifiedName~ValidatedSolidPreviewTests.Heb400_ValidatedBetaExports'
```

The regression passed and emitted one STL and one faceted STEP from the same
immutable validated snapshot. The manifest records:

- source SHA-256:
  `c5edc7aceb5fa6af81ad82dcdf3e311c540f94a9b0d1bc7f2495c260d28b815a`;
- geometry SHA-256:
  `f02ece828029456c99bf185956e0113bc110c3e59289ecdb915a2e1b125fc142`;
- 7,783 canonical vertices and 15,606 triangles;
- one connected component;
- zero boundary edges, non-manifold edges, or winding conflicts;
- signed volume: 32,738,822.43692126 mm³;
- STL SHA-256:
  `56723961eb1b91579aad7620dfa6861fdd9fc85cde4967991825922f6cb00e3f`;
- STEP SHA-256:
  `a58558745dc4f3898b83aca422d082bbe9d31cea034e5b50848e736a023e5f21`.

The source-operation disclosure records 35 rows as represented wholly or partially in the
beta mesh and one row as unapplied/unresolved. All eleven BO rows are in the represented set
and none is mislabeled as omitted. This is preview accounting rather than canonical
application evidence.

The manifest records `topology.passesClosedManifoldGate: true`. Its 35/1 disclosure reconciles
all 36 source rows: zero are canonically applied, 35 are preview-applied/partial, and one is
unapplied/unresolved. The r9 STL header/footer carry the compact
`DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_f02ece828029` marker, and the STEP description
carries `REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`. Cura and FreeCAD
consumer evidence for these exact r9 bytes is recorded below.

The builder also logged the bounded numerical cleanup used by the BSP union:
ten tiny planar loops totaling 1.012665 mm² were capped, one 0.000594 mm
sub-tolerance sliver was collapsed, and two coplanar triangulation diagonals
were flipped. The final topology gate ran after those operations and passed.

The regression independently probes every BO center through the final solid and measures each
circle/slot major and minor radius from ray intersections with a ±0.35 mm polygonal tolerance.
All eleven features passed. The manifest also records two explicit beta limitations: the
declared 27 mm I-section root radius is represented as a sharp root in this face-integrated
path, and retained AK Phi/Y edge-preparation pairs are not yet depth-lofted. Their planar AK
footprints are physical; those two three-dimensional refinements are not claimed as exact.

## FreeCAD 1.0 faceted STEP import

Command:

```powershell
& 'C:\Program Files\FreeCAD 1.0\bin\python.exe' -c `
  "import sys,FreeCAD as App,Part;d=App.newDocument('HEB400Audit');Part.insert(sys.argv[1],d.Name);d.recompute();[(print(o.Name,o.Shape.ShapeType,len(o.Shape.Solids),len(o.Shape.Shells),len(o.Shape.Faces),len(o.Shape.Edges),o.Shape.Volume,o.Shape.isValid(),o.Shape.isClosed())) for o in d.Objects if hasattr(o,'Shape')]" `
  'artifacts\validation\20260725-heb400-consumers-r9\HEB400.faceted-beta.step'
```

Result:

```text
HEB400_faceted_beta Solid 1 1 15606 23409 32738822.410069022 True True
```

Acceptance: passed. FreeCAD recognized one valid, closed faceted solid suitable for shaded
display rather than a wire-only compound. Actual GUI shaded-mode visibility remains a manual
release check.

## FreeCAD 1.0 STL mesh import

Command:

```powershell
$stlPath = (Resolve-Path `
  'artifacts\validation\20260725-heb400-consumers-r9\HEB400.validated-beta.stl').Path
& 'C:\Program Files\FreeCAD 1.0\bin\freecadcmd.exe' -c `
  "import Mesh;m=Mesh.Mesh(r'$stlPath');print(m.CountFacets,m.CountPoints,m.isSolid(),m.Volume,m.BoundBox.XLength,m.BoundBox.YLength,m.BoundBox.ZLength)"
```

Result:

```text
15606 7783 True 32738648.0 300.0 400.0 2000.0
```

Acceptance: passed. The independent mesh reader found a solid mesh and the
expected 300 × 400 × 2000 mm source dimensions. Its 7,783-point count exactly
matches the canonical snapshot, closing the prior preflight/writer discrepancy. Its volume
differs from the internal result by approximately 0.00053%, consistent with independent
ASCII-STL parsing and float-based mesh arithmetic. `freecadcmd.exe` also logged that it could
not open the per-user `system.cfg` and `user.cfg` output transcoders in this execution
environment; the mesh read completed with exit 0, and that environment message was not a
geometry diagnostic.

## CuraEngine 5.10 ingestion and contour generation

CuraEngine was run fresh against r9 with its bundled bare `fdmprinter.def.json`,
explicit zero defaults for the otherwise unresolved roofing and flooring layer
counts, and the generated STL:

```powershell
& 'C:\Program Files\UltiMaker Cura 5.10.0\CuraEngine.exe' slice -p `
  -j 'C:\Program Files\UltiMaker Cura 5.10.0\share\cura\resources\definitions\fdmprinter.def.json' `
  -s roofing_layer_count=0 -s flooring_layer_count=0 `
  -e0 -g -e0 `
  -l 'artifacts\validation\20260725-heb400-consumers-r9\HEB400.validated-beta.stl' `
  -o 'artifacts\validation\20260725-heb400-consumers-r9\cura-generic.gcode'
```

It reported:

```text
loading '...\HEB400.validated-beta.stl' took 0.068 seconds
Loaded from disk in 0.0738431 seconds
Slice of mesh took 0.140 seconds
Make polygons took 0.069 seconds
Progress: slice accomplished in 0.209s
Progress: layerparts accomplished in 0.217s
Progress: inset+skin accomplished in 0.610s
Progress: support accomplished in 0.029s
Starting export...
```

No disconnected-face, uneven-incidence, non-manifold, overlapping-face, or
model-repair diagnostic appeared. This passes independent STL ingestion,
layer-contour construction, and skin/support preparation.

The standalone engine then exited `-1073741676` when the incomplete generic profile entered
G-code export and left a zero-byte G-code destination. Its generic definition also logged the
unrelated `reset_flow_duration`-has-no-default warning. This is the same configuration-only
terminal limitation recorded by the synthetic-box consumer check: the CLI run deliberately
did not reproduce Cura GUI's resolved printer, material, and quality stack. It is not counted
as an end-to-end print-job pass. Fresh timings are transcribed above and the zero-byte terminal
destination is retained in the r9 evidence directory.

## Remaining manual gate

Open the STL in the actual Cura GUI profile at its original scale first. Record the
300 × 400 × 2000 mm dimensions, model-repair status, and presence of all eleven BO holes
and three planar AK footprints before transforming it. Then scale or section a copy as
appropriate for the target printer, record every transformation, drop it to the build
plate, and slice. The inspected sections must collectively retain all eleven holes and
three AK footprints. Also verify the documented sharp-root and unlofted-preparation
limitations are acceptable for the intended review/print. Record the Cura version,
printer/profile, screenshots, saved project, and any model-repair banner. The validated
STL/STEP are reasonable approximations for display and visualization; this generic-engine
record does not substitute for the selected printer profile's slice review.
