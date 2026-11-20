# DSTV Profile Codes

## Reference profile families (industry docs)

Sources are listed in `documentation/SOURCES.md`.

| Code | Meaning (industry usage) | Seen in references |
| --- | --- | --- |
| `I` | I/H beam profile | FICEP, Tekla |
| `U` | U/channel profile | FICEP, Tekla |
| `L` | Angle profile | FICEP, Tekla |
| `M` | Rectangular hollow section / rectangular tube | FICEP, Tekla |
| `R` | Round profile (generic in older standard) | NEM 2006 standard, FICEP |
| `RU` | Round bar (common modern usage) | FICEP, Tekla `profile_type` |
| `RO` | Round tube (common modern usage) | FICEP, Tekla `profile_type` |
| `C` | Lipped channel | DSTV seventh edition, p. 6 |
| `SO` | User-defined section | DSTV seventh edition, pp. 6, 19 |
| `T` | Tee profile | FICEP, NEM 2006 standard |
| `B` | Plate / flat profile | FICEP, Tekla |

## Effective behavior in DSTVER today

The release UI selects `DstvGeometryBuilder`'s topology-validated solid-preview mode.
`ProfileRender` remains available only to retained compatibility/characterization paths:

| Header code in file | Geometry path used | Matrix feature behavior | Notes |
| --- | --- | --- | --- |
| `B` | Extruded plate or a partitioned plate for multiple or prepared face contours | AK and IK use the broad faces or narrow edges. Overlapping AK loops on one view form a union. BO and SC retain their plate-specific processing. | Signed prepared openings have distinct edge locations at the upper and lower surfaces. If the contour assembly leaves disjoint solids, source-linked warnings accompany the nominal plate. |
| `I` | Rolled section with separate web, top-flange and bottom-flange face coordinates | AK material boundaries, IK openings and verified through BO cut the addressed wall. Contours continue through root fillets. Signed Phi/Y pairs describe bevels through the wall thickness. | A blind, ambiguous or invalid BO can remain blocked while independent contours are displayed. If the section mesh fails validation, the builder attempts the older web/flange assembly and through-BO recovery, disclosing any omissions. |
| `L`, `U`, `M`, `T` | Closed nominal section partitioned at the source contour boundaries | The AK footprint retains material on its addressed wall. IK and through BO remove material across that wall. Per-face coordinates and header end cuts meet in a single solid. | Opposing hollow-section walls keep separate openings. The angle uses the outside heel as its bottom-face datum and includes a declared inside root fillet. |
| `C` | Lipped section with matching C height × width × return × thickness designation | The long web and two flanges accept wall contours. | The return needs an explicit dimension. |
| `SO` | Extrusion of the signed, closed PR cross-section in section Y/Z coordinates | Wall contours use the section and its internal voids to determine the material thickness. | Requires a usable exterior PR ring and a resolvable wall. |
| `RO`, `RU` | Cylindrical volume with a developed face-v contour chart | RO cuts traverse the tube wall. RU end contours close the bar. Congruent opposite IK boundaries can form a through-passage. | The chart spans the outside circumference. Closing the chart introduces no physical longitudinal seam. |
| `R` | Uses the developed cylindrical path when the stock designation identifies a tube or solid round | Examples include `CHS 20x2`, `PIPE`, `RO20x2`, `SOLID ROUND BAR 20` and `RU20`. Any stated metric dimensions must agree with the header. | Tubes require a valid wall thickness. Generic or contradictory stock descriptions and nominal pipe schedule designations have a source-linked warning and no display solid. |
| Any other code | No validated nominal generator | Feature processing has no usable base mesh | The result is marked unsupported. |

The old "legacy profile" label refers to retained compatibility modes and should not be used
to describe the release UI's validated-solid path.

The processed mesh and display overlays are separate buffers with one physical contract. A `BO`
entry/exit ring is emitted only for a through-void that survived in the processed solid, and
applied-operation accounting must agree. Unapplied source intent remains inspectable in the
source, disclosure, and diagnostics instead of being drawn as normal overlay geometry.

The current M and T nominal sections use sharp section corners. A declared section radius alone does not distinguish an inside from an outside rectangular-tube corner. This affects the stock outline at those corners. The AK and IK footprints still follow their source coordinates.

## Round profiles

The seventh-edition DSTV profile table on page 6 assigns RU to the solid round and RO to the tube.
Pages 13–14 define the face-v contour plate for both as the development of the outside cylindrical surface.
DSTVER maps longitudinal X along the bar and transverse Q around the outside circumference.
RO requires a positive wall thickness. A through-wall IK therefore has known entry and exit surfaces.
An isolated IK loop on a solid RU gives an entry boundary with no cut depth or opposite exit. DSTVER
keeps the affected material and reports that ambiguity. Matching opposite loops with mirrored
transverse coordinates define a visual through-passage. The current round preview uses the planar
footprint of edge-prepared contours and reports a source-linked preparation warning.

## Profile codes in local sample set

Inventory from `testdata/dstv-samples` (84 files):

| Profile code | File count |
| --- | --- |
| `B` | 47 |
| `I` | 11 |
| `L` | 9 |
| `M` | 14 |
| `U` | 3 |

The table records the original 84-file inventory. Synthetic regression fixtures exercise the round, tee, lipped-channel and custom-section cases. See the [contour validation record](validation/2026-11-20-profile-contours.md).
