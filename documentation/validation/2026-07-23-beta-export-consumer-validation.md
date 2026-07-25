# Beta export consumer validation — refreshed 2026-07-25

This record covers the synthetic 20 × 30 × 40 mm closed-box snapshot emitted by the
`ValidatedPreviewExportTests.ValidatedConsumerArtifacts` regression.
Generated files live under the ignored local evidence directory
`artifacts/validation/20260725-export-consumers-r5/`.

These are fresh post-amendment containers. The STL uses the compact
`DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_<geometry-hash-prefix>` solid name and the STEP
metadata states `REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`. Those labels
describe the files' intended display/visualization role without changing the canonical
triangle geometry.

## Internal preflight and writer evidence

Command:

```powershell
$env:DSTVER_EXPORT_VALIDATION_DIR = Join-Path (Get-Location) 'artifacts\validation\20260725-export-consumers-r5'
C:\tmp\dotnet-sdk-8.0.422\dotnet.exe test tests\DSTVER.Tests\DSTVER.Tests.csproj `
  --no-restore --no-build -c Release `
  --filter FullyQualifiedName~ValidatedConsumerArtifacts
```

Recorded manifest:

- source SHA-256:
  `5d31f7b1cf0c28182b17eb25f9fb27d8ea1bfcae642477f1129007a29be7219c`;
- geometry SHA-256:
  `5e2c34bde7d2e3703f61a6ee644c2ccd55f0f285a99905bbb35343baf66b28ba`;
- 8 input/welded vertices, 12 triangles, 1 component;
- 0 boundary edges, non-manifold edges, or winding conflicts;
- signed volume: 24,000 mm³;
- STL SHA-256:
  `d353a132578c4e0a0ba39a66877aee52bc8a38aca54130ebb6045b4a49c5d079`;
- STEP SHA-256:
  `d4d1a27fe36c84b813a8d23758c46de862a44bd2c75475b4659d2038ce01c94f`.

The canonical writer preflight and both serializers used the same eight indexed coordinates;
no second writer-specific weld or seam repair was required.
The synthetic request contains no source operations, so its preview-applied/partial and
unapplied/unresolved counts are both zero.

The manifest records `topology.passesClosedManifoldGate: true`. In the current writer the
STL's compact solid name is
`DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_5e2c34bde7d2`; the STEP description carries
`REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`. Cura ingestion and contour
evidence for these exact r5 bytes is recorded below.

## FreeCAD 1.0 STEP import

Command:

```powershell
& 'C:\Program Files\FreeCAD 1.0\bin\python.exe' -c `
  "import sys, FreeCAD as App, Part; doc=App.newDocument('DSTVERAudit'); Part.insert(sys.argv[1], doc.Name); doc.recompute(); [(print(o.Shape.ShapeType,len(o.Shape.Solids),len(o.Shape.Shells),len(o.Shape.Faces),len(o.Shape.Edges),o.Shape.Volume,o.Shape.isValid(),o.Shape.isClosed())) for o in doc.Objects if hasattr(o,'Shape')]" `
  'artifacts\validation\20260725-export-consumers-r5\dstver-faceted-box.step'
```

Result:

```text
Solid 1 1 12 18 24000.0 True True
```

Acceptance: passed. FreeCAD classified the import as one valid, closed faceted solid suitable
for shaded display rather than a wire compound; it reported one solid, one closed shell,
twelve faces, and the expected positive volume. Actual GUI shaded-mode visibility remains a
manual release check.

## FreeCAD 1.0 STL mesh import

Command:

```powershell
& 'C:\Program Files\FreeCAD 1.0\bin\python.exe' -c `
  "import sys;sys.path.append(r'C:\Program Files\FreeCAD 1.0\lib');import FreeCAD as App,Mesh;m=Mesh.Mesh(sys.argv[1]);print(m.CountFacets,m.CountPoints,m.isSolid(),m.Volume,m.BoundBox.XLength,m.BoundBox.YLength,m.BoundBox.ZLength)" `
  'artifacts\validation\20260725-export-consumers-r5\dstver-validated-box.stl'
```

Result:

```text
12 8 True 24000.0 20.0 30.0 40.0
```

Acceptance: passed. The independent mesh reader reports a solid mesh with the expected facets,
unique points, volume, and dimensions.

## CuraEngine 5.10 geometry import and slicing

CuraEngine was run with its bundled `fdmprinter.def.json`, explicit zero defaults for the
otherwise unresolved roofing/flooring layer counts, and the generated STL:

```powershell
& 'C:\Program Files\UltiMaker Cura 5.10.0\CuraEngine.exe' slice -p `
  -j 'C:\Program Files\UltiMaker Cura 5.10.0\share\cura\resources\definitions\fdmprinter.def.json' `
  -s roofing_layer_count=0 -s flooring_layer_count=0 `
  -e0 -g -e0 `
  -l 'artifacts\validation\20260725-export-consumers-r5\dstver-validated-box.stl' `
  -o 'artifacts\validation\20260725-export-consumers-r5\cura-generic.gcode'
```

It reported:

```text
loading '...\dstver-validated-box.stl' took 0.000 seconds
Loaded from disk in 0.0061392 seconds
Slice of mesh took 0.000 seconds
Make polygons took 0.000 seconds
Progress: slice accomplished in 0.001s
Progress: layerparts accomplished in 0.000s
Progress: inset+skin accomplished in 0.003s
Progress: support accomplished in 0.004s
Starting export...
```

No disconnected-face, uneven-incidence, non-manifold, overlapping-face, or model-repair
diagnostic appeared. This is a pass for STL ingestion and layer-contour generation.

The standalone CLI terminated with exit `-1073741676` when the incomplete generic profile
entered G-code export and left a zero-byte G-code destination. Its generic definition also
logged the unrelated `reset_flow_duration`-has-no-default warning. No resolved Cura
printer/material/quality stack was supplied. This record therefore treats the completed mesh
ingestion and layer-contour stages as evidence, but does not claim a successful
printer-specific G-code job or infer a product defect from that configuration failure. Raw
timings from the fresh r5 run are transcribed above and its zero-byte terminal destination is
retained in the evidence directory. A release candidate should still be opened in the actual
Cura GUI with the user's configured printer, dropped to the build plate, sliced, and visually
checked before relying on a printer-specific job.

## Scope

This synthetic box validates the container and independent-consumer path. It does not certify
the upstream shape of a real DSTV profile or prove that every hole/contour operation is present.
The first representative feature-applied I-beam result is recorded separately in
[`2026-07-23-heb400-consumer-validation.md`](2026-07-23-heb400-consumer-validation.md).
Channel, tube, and plate fixtures still require equivalent consumer evidence as their validated
solid construction is integrated.
