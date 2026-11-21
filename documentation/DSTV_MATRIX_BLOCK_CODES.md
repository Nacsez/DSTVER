# DSTV Matrix and Block Codes

This document tracks matrix/block behavior implemented in DSTVER code today.

## Block code status: parse vs geometry

| Code | Industry meaning (typical) | Parser status | Geometry effect in DSTVER |
| --- | --- | --- | --- |
| `ST` | File/header start | ST followed by 24 positional fields, with comments anywhere | Header values feed base dimensions/profile |
| `EN` | File end | Recognized case-insensitively as terminator | Stops block scanning |
| `AK` | Outer contour | Supported | Retains the material inside a supported face contour, including developed cylindrical contours; see the profile matrix |
| `IK` | Inner contour | Supported | Cuts openings through the addressed material wall or a resolved solid-bar passage |
| `BO` | Hole/drill operations | Supported | Bores and slots on supported material walls; supported depth and countersink semantics vary by profile |
| `SC` | Saw/cut-plane operations | Supported | Retains the material behind the outward normal and caps the cut in the final solid |
| `SI` | Marking/inscription | Supported | Becomes single-stroke text overlay on mapped face plane |
| `KO` | Punch contour mark | Supported | Becomes contour-style overlay geometry on the mapped face plane |
| `PU` | Powder contour mark | Supported | Becomes contour-style overlay geometry on the mapped face plane |
| `E0`-`E9` | Additional/reference plane definition | Supported | Binds subsequent numbered operations until the next definition of that number |
| `B0`?`B9` | Numbered-plane bore or slot | Local X/Y coordinates | Cuts the addressed wall along the plane normal |
| `A0`?`A9`, `I0`?`I9` | Numbered-plane external and internal contour | Closed local loops | Retains or removes material on the addressed wall, including resolvable edge preparations |
| `S0`-`S9` | Plane-scoped marking/inscription | Supported | Becomes single-stroke text overlay on the referenced plane |
| `K0`-`K9` | Plane-scoped contour mark | Supported | Becomes contour-style overlay geometry on the referenced plane |
| `P0`-`P9` | Plane-scoped punch/powder mark | Supported | Becomes contour-style overlay geometry on the referenced plane |
| `KA` | Bend line, angle and radius | Unsupported | Warning + rows skipped |
| `TO` | Longitudinal tolerance range | Unsupported | Warning + rows skipped |
| `UE` | Camber / preform data | Unsupported | Warning + rows skipped |
| `PR` | Cross-section of an `SO` member | Signed, closed exterior and interior rings | Builds the custom stock section used by AK and IK |
| Any other `^[A-Z][A-Z0-9]$` | Varies | Unsupported | Warning + rows skipped |

Implementation references:
`Core/Parsing/DstvPartParser.cs`, `Core/Geometry/DstvGeometryBuilder.cs`.

## Face/plane tokens

`DstvFaceParser` maps tokens case-insensitively:

| Token | Mapped face |
| --- | --- |
| `v` | Front |
| `o` | Top |
| `u` | Bottom |
| `h` | Behind |

Reference:
`Core/Domain/DstvModel.cs`.

Numbered operation blocks do not carry face tokens in their row data.
They use the currently active `E0`-`E9` plane definition instead.

## Row parsing rules in `DstvPartParser`

Numeric and letter transitions can also delimit fields. The source retains each physical line, including comments and text markings. These are parser contracts (not full standard grammar).

### `AK` and `IK` contour rows

Expected tokens:
`[face?] x y radius [phi1 y1 [phi2 y2]] [extra ...]`

Behavior:

1. Face token is optional per row.
2. If face is omitted, previous contour face is reused (default starts at `Front`).
3. `x`, `y`, `radius` are required numeric values.
4. Welding preparation values are parsed as up to two explicit pairs:
- `phi1` / `y1` (primary side preparation)
- `phi2` / `y2` (secondary side preparation)
5. Any missing welding-prep values default to `0`.
6. Extra numeric tokens after the two pairs are stored in `ExtraValues`; non-numeric extras are ignored.
7. A contour block needs at least 3 valid points or it is discarded with warning.
8. The signed radius describes the arc from this row to the next. Positive is counterclockwise in the outside view. The coordinate diagram in the DSTV seventh edition (pages 8 and 13) reverses that winding in the X/transverse coordinate plane on faces `o` and `h`. Geometry and source inspection apply the same transformation. The reader retains the original radius.
9. Selecting a coordinate row highlights its incoming segment on the displayed part. Selecting the first coordinate locates the start. An AK miter that passes through the rounded heel can therefore select both flat and curved portions of the same physical rim.

### `BO` hole rows

Expected tokens:
`face x y diameter [depth(+fabricationCode)] [slotLength slotWidth angle]`

Behavior:

1. Face token is required.
2. `x`, `y`, `diameter` are required numeric values.
3. `depth` defaults to `0` when absent.
4. Slot values are parsed only when the slot fabrication code `l` is present (attached to depth, e.g. `0.00l`, or as a separated code token).
5. The two spacings run between corner-radius centers. X/Y locates the first center and the footprint rotates about it. Before rotation the outside spans equal each spacing plus the tool diameter. One zero spacing gives a capsule. A diameter of 24 mm with spacings of 100 and 60 mm occupies 124 by 84 mm.
6. Countersink rows are recognized for non-slot holes when `depth > 0` and either:
- fabrication code `s` follows the Y coordinate, is attached to depth, or appears separately, or
- an explicit non-zero trailing angle is present in the `slotLength slotWidth angle` positions.
7. For recognized countersinks, `angle` is captured as `CountersinkAngleDeg` and used by the geometry stage to taper radius by depth.

### `SC` cut rows

Expected tokens:
`pointX pointY pointZ normalX normalY normalZ`

All six values must parse as numeric.

### `E0`-`E9` reference plane rows

Expected rows:
1. `originX originY originZ`
2. `xAxisPointX xAxisPointY xAxisPointZ`
3. `yAxisPointX yAxisPointY yAxisPointZ`

Behavior:

1. Plane number is taken from the block code (`E1` -> plane `1`).
2. Each row must provide three numeric coordinates.
3. The latest definition for a plane number becomes the active definition for subsequent `S`/`K`/`P` plane-scoped blocks using that same digit.

### `SI` and `S0`-`S9` marking rows

Expected tokens:
`face x y angleDeg letterHeight [text ...]`
or, for plane-scoped `S0`-`S9`:
`x y angleDeg letterHeight [text ...]`

Behavior:

1. Standard `SI` rows require a face token.
2. Plane-scoped `S0`-`S9` rows omit the face token and instead use the active `E0`-`E9` reference plane.
3. Numeric `x`, `y`, `angleDeg`, `letterHeight` are required.
4. Text is the remaining trailing tokens joined by spaces.
5. If no explicit text tokens are present, mark text defaults to the block code.

### `KO`, `PU`, `K0`-`K9`, `P0`-`P9` contour marking rows

Expected tokens:
`[face?] x y radius [phi1 y1 [phi2 y2]] [extra ...]`
or, for plane-scoped `K0`-`K9` / `P0`-`P9`:
`x y radius [phi1 y1 [phi2 y2]] [extra ...]`

Behavior:

1. `KO` and `PU` rows follow the contour-style point/radius format from the DSTV standard, not the SI text format.
2. Standard `KO`/`PU` rows may omit the face token after the first point of the same contour.
3. Plane-scoped `K0`-`K9` / `P0`-`P9` rows omit face tokens and use the active `E0`-`E9` reference plane.
4. Parsed welding-prep pairs and extra numeric values follow the same contracts as `AK`/`IK`.
5. A contour marking block needs at least 2 valid points or it is discarded with warning.

### `SI` source-of-truth semantics (DSTV standard)

The canonical source for SI interpretation is:
`documentation/references/dstv_nc_eng.pdf`

Practical interpretation used by DSTVER:
1. SI carries face/reference plane, absolute `X`, absolute `Y`, angle, text height, and text.
2. Text height is in millimeters and is used directly for rendered letter height.
3. `X`/`Y` are insertion coordinates on the mapped plane; text is not centered around `X`/`Y`.
4. Angle is applied in mathematical positive orientation on the mapped plane.

## Numeric token handling

Main parser path (`DstvPartParser`) parses numeric prefixes when annotation suffixes are present.
Example: `62.18s` and `0.00u` are accepted as numeric values `62.18` and `0.00`.

`TextParser.Arrayer` still exposes `NumericAnnotation` where annotation details are needed.

Rolling datum letters o, s and u retain their original meaning in the source. The nominal coordinate is unchanged. The postprocessor applies any compensation for measured rolling tolerances. A t or w on a contour corner refers to the relief described by the neighboring points and signed radii. Selecting the instruction highlights its associated displayed boundary.

Reference pages 5, 8?10, 13?17 and 23 of the [DSTV seventh edition](https://support.tekla.com/dist/sxf/document/dstv_nc_eng.pdf).

## Geometry-stage caveats for supported blocks

1. `AK` and `IK` use the reference face and its coordinate datum. Every applied footprint contributes physical faces to the processed mesh.
2. Plate AK and IK accept the broad front/behind faces and the narrow top/bottom edges. In a narrow view, the transverse coordinate spans the stated plate thickness. Overlapping AK loops in one view describe a material union. The preview discloses disconnected material where a single part cannot be produced.
3. Prepared edges use the source Phi/Y pairs. Intersecting web/flange contour regions on an I-section continue through the declared root fillets. Unresolvable preparations have a source-linked approximation warning.
4. Plate BO on a top or bottom edge uses the directional, depth-aware bore path.
5. `BO`: blind holes (`depth < thickness`) are rendered through directional, depth-aware faceted BO cutting.
6. `BO`: countersink rows on profile `B` are rendered as conical directional cuts when countersink angle data is present.
7. `SC`: zero normals are skipped; cuts that would delete the full mesh are skipped.
8. `SI`/`S0`-`S9`: represented as single-stroke text overlay polylines (not engraved geometry), scaled by SI text height and anchored from SI insertion coordinates on the active face plane or referenced plane.
9. `KO`/`PU`/`K0`-`K9`/`P0`-`P9`: represented as open or closed contour-style overlay polylines (not engraved geometry) on the active face plane or referenced plane.
10. The release viewer validates closed, consistently oriented topology before accepting contour geometry. Face coordinates, through-wall behavior and special-section requirements are documented in the [profile matrix](DSTV_PROFILE_CODES.md). Omitted cuts are source-linked. A displayed overlay or a highlighted row traces geometry committed to the processed solid.
11. Adaptive sampled directional cutting remains a compatibility/characterization mode and is
not the release UI default.

Reference:
`Core/Geometry/DstvGeometryBuilder.cs`.

## Local sample coverage snapshot

Measured from `testdata/dstv-samples` on 2026-02-19 (`84` files):

| Block code | Occurrences | Files containing code |
| --- | --- | --- |
| `AK` | 163 | 84 |
| `BO` | 190 | 57 |
| `IK` | 28 | 5 |
| `KO` | 40 | 16 |
| `SI` | 49 | 27 |
| `EN` | 83 | 83 |

Face token counts across row starts:

| Face token | Rows |
| --- | --- |
| `v` | 624 |
| `o` | 151 |
| `u` | 153 |
| `h` | 148 |

Note:
one local sample file has no explicit `EN` row and reaches EOF termination.
