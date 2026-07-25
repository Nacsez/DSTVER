# TopPlate countersink consumer validation — 2026-07-25

This record covers the local-provenance
`TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1` fixture after its compound front-face
countersink and through core were integrated into the physical B-profile solid. The source
fixture remains excluded from redistribution; its SHA-256 is recorded for authorized local
reproduction.

Generated evidence is under the ignored local directory
`artifacts/validation/20260725-topplate-countersink-consumers-r1/`.
The STL and STEP are labeled as reasonable approximations for display and visualization.

## Reproducible export and internal topology gate

Command:

```powershell
$env:DSTVER_TOPPLATE_EXPORT_VALIDATION_DIR = Join-Path (Get-Location) `
  'artifacts\validation\20260725-topplate-countersink-consumers-r1'
C:\tmp\dotnet-sdk-8.0.422\dotnet.exe test `
  tests\DSTVER.Tests\DSTVER.Tests.csproj --no-restore -c Release `
  --filter `
  'FullyQualifiedName~PreviewExportFixtureIntegrationTests.ValidatedBetaExports_TopPlateCountersink_PassRealFixtureClosedManifoldGate'
```

The regression builds `ValidatedSolidPreview` geometry with 36 arc segments, exports STL and
faceted STEP from the same immutable mesh, runs the closed-manifold exchange gate for both
formats, and writes a manifest. The manifest records:

- source SHA-256:
  `4c988ff4511569fbb40de2012cc2564566a3f3d629f5c0611a6f483f4a6af966`;
- geometry SHA-256:
  `cd92fda2fe82a8a85197fa207dd06b0b361f608c34fd0b8fc2ade97296a7b387`;
- 362 input and welded vertices, 732 triangles, and one connected component;
- zero degenerate triangles, duplicate faces, boundary edges, non-manifold edges, or winding
  conflicts;
- signed volume: 2,917,238.051267904 mm³;
- weld tolerance: 1×10⁻¹² mm;
- STL: 142,668 bytes, SHA-256
  `69e324411970079b0eaca08a0d800a6b584475462252cf016fd2eea152ae6b87`;
- STEP: 248,248 bytes, SHA-256
  `00ee0bf2915c3f8f586ca49daf26ac5c7aadcce24285eb4a0c8f2cb7328c2f70`.

The source compound feature is on the Front face at X=660.4 mm, Y=127 mm:

- entry diameter: 114.3 mm;
- taper depth: 6.35 mm;
- included angle: 90°; and
- coaxial through-core diameter: 101.6 mm.

These values come from the paired BO rows and are recorded in the artifact manifest so a
consumer check can distinguish a real staged countersink from a cylindrical through hole or
an overlay-only ring.

## FreeCAD 1.0 faceted STEP import

Command:

```powershell
& 'C:\Program Files\FreeCAD 1.0\bin\python.exe' -c `
  "import sys,FreeCAD as App,Part;d=App.newDocument('TopPlateAudit');Part.insert(sys.argv[1],d.Name);d.recompute();[(print(o.Shape.ShapeType,len(o.Shape.Solids),len(o.Shape.Shells),len(o.Shape.Faces),len(o.Shape.Edges),o.Shape.Volume,o.Shape.isValid(),o.Shape.isClosed(),o.Shape.BoundBox.XLength,o.Shape.BoundBox.YLength,o.Shape.BoundBox.ZLength)) for o in d.Objects if hasattr(o,'Shape')]" `
  'artifacts\validation\20260725-topplate-countersink-consumers-r1\top-plate-countersink.faceted-beta.step'
```

Result:

```text
Solid 1 1 732 1098 2917238.0843 True True 762.0 448.21 12.7
```

Acceptance: passed. FreeCAD classified the STEP as one valid, closed faceted solid with one
shell, positive volume, and the expected 762 × 448.21 × 12.7 mm bounds.

An independent ring-radius probe of the imported STEP measured the countersink about its
declared center:

| Z plane | Measured radius | Expected surface |
|---:|---:|---|
| +6.35 mm | 57.15 mm | Ø114.3 entry |
| 0 mm | 50.8 mm | Ø101.6 taper shoulder/core |
| −6.35 mm | 50.8 mm | Ø101.6 through-core exit |

Acceptance: passed. The consumer-visible solid has the larger entry, tapers to the specified
core at 6.35 mm depth, and retains that core through the back face. It is not merely a flat
annular cover with an overlay cone. Shaded-mode appearance remains part of the manual GUI
checklist.

## FreeCAD 1.0 STL mesh import

The same FreeCAD mesh reader used for the other release fixtures reported:

```text
732 362 True 2917239.25 762.0 448.21 12.7
```

Acceptance: passed. The independent reader found a solid mesh, exactly matched the canonical
362-point/732-facet snapshot, and reported the expected overall dimensions. The small volume
difference is consistent with independent ASCII-STL parsing and float-based mesh arithmetic.

## CuraEngine 5.10 ingestion and contour generation

CuraEngine was run with its bundled bare `fdmprinter.def.json`, explicit zero defaults for
the otherwise unresolved roofing and flooring layer counts, and the generated STL:

```powershell
& 'C:\Program Files\UltiMaker Cura 5.10.0\CuraEngine.exe' slice -p `
  -j 'C:\Program Files\UltiMaker Cura 5.10.0\share\cura\resources\definitions\fdmprinter.def.json' `
  -s roofing_layer_count=0 -s flooring_layer_count=0 `
  -e0 -g -e0 `
  -l 'artifacts\validation\20260725-topplate-countersink-consumers-r1\top-plate-countersink.validated-beta.stl' `
  -o 'artifacts\validation\20260725-topplate-countersink-consumers-r1\cura-generic.gcode'
```

It reported:

```text
loading '...\top-plate-countersink.validated-beta.stl' took 0.004 seconds
Loaded from disk in 0.0094593 seconds
Slice of mesh took 0.001 seconds
Make polygons took 0.001 seconds
Progress: slice accomplished in 0.002s
Progress: layerparts accomplished in 0.001s
Progress: inset+skin accomplished in 0.152s
Progress: support accomplished in 0.003s
Starting export...
```

No disconnected-face, uneven-incidence, non-manifold, overlapping-face, or model-repair
diagnostic appeared. This passes independent STL ingestion, polygon construction, layer-part
construction, and skin/support preparation.

The standalone engine then exited `-1073741676` when the incomplete generic profile entered
G-code export and left a zero-byte destination. The bare CLI definition did not reproduce a
resolved printer, material, and quality stack, so this is a configuration-bound terminal
limitation rather than a printer-profile result. No successful printer-specific G-code job is
claimed.

## Remaining manual consumer check

Open the STEP in FreeCAD shaded mode and the STL in Cura with the selected
printer/material/quality profile. Confirm the larger countersink entry, tapered shoulder, and
smaller through core remain visible without a repair banner or unexpected annular cover.
Record the Cura profile, scale, layer preview, screenshots, and any transformation. These
files are reasonable approximations for display and visualization; the selected printer
profile determines the final slicing result.
