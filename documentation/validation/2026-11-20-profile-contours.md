# AK and IK visual geometry validation

The Windows viewer now applies outer contours and inner openings to the processed stock. A source coordinate can select its physical point or incoming edge. The block header selects the full displayed outline. Single and batch STL and faceted STEP exports consume the same processed solid.

## Acceptance evidence

| Case | Measured result |
| --- | --- |
| Reported 304.80 mm angle | Two outer contours and five square inner contours resolve across both legs. Five through bores remain in the upright. All 35 coordinate rows and seven block headers select physical geometry. Each square selection measures 12.70 × 12.70 mm. |
| Local NC1 inventory at the viewer default of 24 arc segments | 85 files consisting of 47 B, 12 I, 9 L, 14 M and 3 U. All produced a single closed, consistently wound solid. Operation accounting recorded all 1,105 AK and 152 IK coordinate rows as preview-applied, plus 246 BO rows. These are source-row counts. |
| Prepared plates and I sections | A collinear plate rim remains closed after cap triangulation. Complex plate outlines and prepared slot boundaries retain exportable topology. Beam tests probe the removed material at bore centers and require accounting for every contour. |
| Channel and tee | Independent material-volume checks cover an opening with a positive preparation angle, the transition at the specified depth and a collinear edge where the preparation stops. The two channel flanges can be selected independently. |
| Lipped and custom sections | Tests check the source section area, volume after cuts, asymmetric PR void placement, wall choice and absent section dimensions. |
| Round tube and solid bar | Tests exercise a sloping end, signed arcs, a tube opening across the chart seam, stock behind that opening, and a bar with an opposite pair of boundaries. FreeCAD 1.0.2 reopened the production STL and STEP exports for both round specimens. All four models were closed and all 24 expected material/void observations agreed. |

A topology failure at a finer curve setting can trigger a single reconstruction from the source at 24 segments. The warning records the requested and accepted resolution. The inspector follows the accepted mesh. Two plate and beam regressions exercise both 48 and 96 segments, including a prepared plate that retains its requested 96 segments.

A closed mesh alone establishes topology. The dimension, volume, source-selection and material probes above test the location and shape of the operations. The private sample files, screenshots and portable build stay in the workspace validation bundle. Only synthetic tests and fixture references are in the repository.

## Verification entry points

Run `tools/validation/Invoke-BuildSmoke.ps1 -Configuration Release -VerifyOpenGl` on a Windows desktop with the local sample set. The CI workflow builds Debug and Release with warnings as errors and runs the redistributable suite without private fixture files.

Focused tests include `PlanarProfileContourTests`, `PlateBeamContourTests`, `PreparedPlateContourRegressionTests`, `DevelopedRoundContourTests`, `CustomSectionContourTests`, `ProfileContourInspectionTests` and `ContourDisplayNoticeTests`.

## Remaining visual limits

- The developed RO/RU mesh represents the footprint of a prepared edge. The viewer identifies omitted round through-thickness preparations at the source.
- A single IK boundary on a solid bar defines its entry. Constructing a through-passage requires a corresponding exit or other supported cut definition. An unpaired loop remains source-linked.
- The C stock path requires a usable return dimension, and SO requires a complete PR section. Legacy R requires an explicit, consistent solid-bar or tube designation. Missing stock information prevents a solid for the part.
- A cut on an unresolved SO wall or a self-intersecting contour can be withheld while valid stock and independent cuts remain available. A collection of disconnected bodies cannot pass single-part exchange preflight.
- Curves are faceted. M and T stock retain nominal sharp corners. The model is intended for visual reference and rapid prototyping.

See the [profile support table](../DSTV_PROFILE_CODES.md) and [block behavior](../DSTV_MATRIX_BLOCK_CODES.md) for face and stock definitions.
