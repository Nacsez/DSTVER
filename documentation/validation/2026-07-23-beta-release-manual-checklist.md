# Public-beta manual release checklist — refreshed 2026-07-25

Use this sheet after the automated Release gate passes. Record the application commit,
Windows display scale, DSTVER UI font/density, consumer version/profile, result, and screenshot
or saved-project path for every failure. Retain at least one representative success artifact
for each of the UI, FreeCAD, and Cura sections. A blank result is not a pass.

## Candidate evidence

- Connected Release summary:
  `artifacts\validation\20260725-112726-075-p12192-d67cfe79\summary.json`
- HEB400 source:
  `testdata\dstv-samples\3__D1__I_HEB400__L2000.nc1`
- HEB400 Validated STL (Beta):
  `artifacts\validation\20260725-heb400-consumers-r9\HEB400.validated-beta.stl`
- HEB400 Faceted STEP (Beta):
  `artifacts\validation\20260725-heb400-consumers-r9\HEB400.faceted-beta.step`
- Synthetic 20 × 30 × 40 mm STL:
  `artifacts\validation\20260725-export-consumers-r5\dstver-validated-box.stl`
- TopPlate countersink source:
  `testdata\dstv-samples\TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1`
- TopPlate countersink Validated STL (Beta):
  `artifacts\validation\20260725-topplate-countersink-consumers-r1\top-plate-countersink.validated-beta.stl`
- TopPlate countersink Faceted STEP (Beta):
  `artifacts\validation\20260725-topplate-countersink-consumers-r1\top-plate-countersink.faceted-beta.step`

These ignored artifacts are local evidence, not redistributed release payloads. Regenerate
them from the commands in the linked consumer-validation records if their hashes no longer
match those records. The TopPlate generation and independent-consumer measurements are in
[`2026-07-25-topplate-countersink-consumer-validation.md`](2026-07-25-topplate-countersink-consumer-validation.md).

## Viewer geometry and command behavior

1. Open the HEB400 source and wait for `PROCESSED · APPROXIMATE`.
2. Turn **Overlays** off. In shaded mode, rotate around all faces and confirm that all eleven
   BO holes and all three face-specific planar AK footprints are openings/boundaries in the
   physical body rather than overlay-only marks.
3. Turn **Overlays** on or press `Ctrl+H`. Confirm that the translucent diagnostic view and
   contour/feature/marking overlays change together and remain aligned with the physical
   openings while orbiting and zooming.
4. Turn **Overlays** off. Confirm the previous solid render mode returns.
5. Select a non-default solid render mode, turn **Overlays** on, close DSTVER while Overlays
   remains active, and restart it. Turn **Overlays** off and confirm the remembered solid mode
   returns across the application restart.
6. Change the camera orientation and zoom, then use **Reload & Reprocess**. Confirm the camera
   is preserved.
7. Use **Reset View**. Confirm it alone restores the home orientation and fitted zoom; confirm
   there is no second Home/Reset command and no separate public X-Ray command.
8. Confirm the diagnostics explicitly disclose the sharp I-section roots and non-depth-lofted
   AK preparation as beta approximations. Do not record those refinements as exact.
9. Open the TopPlate countersink source with **Overlays** off. Confirm the solid has a
   Ø114.3 mm front entry, tapers over 6.35 mm to the Ø101.6 mm through core, and shows no flat
   annular cover over the taper.

| Check | Result | Evidence/notes |
|---|---|---|
| Physical HEB400 BO/AK geometry with Overlays off |  |  |
| Combined Overlay state and `Ctrl+H` |  |  |
| Overlay/physical-feature alignment while orbiting |  |  |
| Overlay restores remembered solid mode after restart |  |  |
| Reload preserves camera |  |  |
| Reset View is the only home/reset action |  |  |
| Approximation diagnostics are visible |  |  |
| Physical TopPlate entry/taper/core geometry |  |  |

## UI clipping matrix

For every row below, inspect the minimum usable, default, and maximized window sizes in both
the main viewer and the applicable child window. Confirm:

- ribbon commands show their complete caption or move as a complete command into overflow;
- all four viewport HUD rows remain distinct and constrain a long filename;
- Header Info, DSTV, and Export tab captions remain complete;
- the DSTV search label/count and query field do not overlap;
- Settings rows/footer/preview do not clip;
- Parts List banners, filters, row text, and column headers do not clip.

| Display scale | UI font | Density | Minimum/default/maximized result | Evidence/notes |
|---:|---:|---|---|---|
| 100% | 8 pt | Comfortable |  |  |
| 100% | 8 pt | Compact |  |  |
| 100% | 13 pt | Comfortable |  |  |
| 100% | 13 pt | Compact |  |  |
| 100% | 18 pt | Comfortable |  |  |
| 100% | 18 pt | Compact |  |  |
| 150% | 8 pt | Comfortable |  |  |
| 150% | 8 pt | Compact |  |  |
| 150% | 13 pt | Comfortable |  |  |
| 150% | 13 pt | Compact |  |  |
| 150% | 18 pt | Comfortable |  |  |
| 150% | 18 pt | Compact |  |  |
| 200% | 8 pt | Comfortable |  |  |
| 200% | 8 pt | Compact |  |  |
| 200% | 13 pt | Comfortable |  |  |
| 200% | 13 pt | Compact |  |  |
| 200% | 18 pt | Comfortable |  |  |
| 200% | 18 pt | Compact |  |  |

## FreeCAD shaded STEP

1. Open the HEB400 and TopPlate STEP files in FreeCAD 1.0. If the release separately advertises
   an older minimum FreeCAD version, name and test that exact version as an additional row.
2. Select the imported object and choose a shaded display mode.
3. Hide wireframe/edge-only presentation and confirm the body remains visible as one shaded
   solid. On HEB400, inspect the physical BO/AK geometry. On TopPlate, inspect the larger
   countersink entry, tapered shoulder, and smaller through core.
4. Run **Part → Check geometry** if available and record any reported error.

| FreeCAD version | Artifact | Shaded solid remains visible | Geometry check | Evidence/notes |
|---|---|---|---|---|
|  | HEB400 STEP |  |  |  |
|  | TopPlate STEP |  |  |  |

## Cura slicing

1. Open the synthetic box STL in Cura using the actual Ender-3 Pro printer, material, and
   quality profile. Confirm millimetres, 20 × 30 × 40 mm dimensions, placement on the build
   plate, a completed slice, non-empty layer preview, and non-zero G-code output.
2. Open the HEB400 STL at original scale first. Record its 300 × 400 × 2000 mm dimensions,
   repair status, and the visible presence of all eleven BO holes and three planar AK footprints.
3. Duplicate the HEB400 model. Because the source member is 2000 mm long, scale or section the
   copy as appropriate for the build volume and record every transformation. Slice it and ensure
   the inspected sections collectively retain all eleven BO holes and three AK footprints.
4. Open the TopPlate STL at its original 762 × 448.21 × 12.7 mm size. Confirm there is no
   repair banner and inspect layers through the countersink center: the opening should taper
   from Ø114.3 mm to the Ø101.6 mm core over 6.35 mm and retain the core through the back face.
5. Record every model-repair banner, removed feature, unexpected internal wall, overlapping
   contour, missing opening, or empty layer. Save the Cura project and screenshots for a failure.
6. Treat the STL/STEP as reasonable approximations for display and visualization. Before
   producing a printer-specific job, use the selected printer/material/quality profile and
   review the generated layers for the intended scale and retained features.

| Cura version/profile | Artifact | Import/repair result | Slice/layer result | Evidence/notes |
|---|---|---|---|---|
|  | Synthetic box STL |  |  |  |
|  | HEB400 STL |  |  |  |
|  | TopPlate countersink STL |  |  |  |

## Sign-off

For the publication decision, record any blank or failed required result as open release
evidence, confirm the connected NuGet vulnerability audit result, and keep the release
description aligned with the explicit geometry/export scope in the validation records.

| Reviewer | Commit | Date/time | Decision | Open issue links |
|---|---|---|---|---|
|  |  |  |  |  |
