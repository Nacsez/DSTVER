# DSTVER
DSTV File Reader, Parser and Visualizer

## Project Layout

- `App/`: Application entrypoint and startup wiring.
- `UI/`: WinForms forms, controls, and UI command models.
- `Core/`: Domain, parsing, geometry, rendering, export, and diagnostics logic.
- `Infrastructure/`: Settings persistence, theming, and UI styling helpers.
- `testdata/`: Sample DSTV files and local diagnostics artifacts used for testing.

## Export formats

The application can export meshes to both STL and STEP (AP203) files. The
STEP writer produces a tessellated representation that stores each triangle as a
polyline loop. Downstream CAD tools will therefore treat the output as a
triangulated shell instead of a parametric solid. Colours, assemblies, and other
high-level B-Rep constructs are not included in the generated STEP file.
