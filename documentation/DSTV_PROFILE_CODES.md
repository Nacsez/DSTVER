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
| `T` | Tee profile | FICEP, NEM 2006 standard |
| `B` | Plate / flat profile | FICEP, Tekla |

## Effective behavior in DSTVER today

The release UI selects `DstvGeometryBuilder`'s topology-validated solid-preview mode.
`ProfileRender` remains available only to retained compatibility/characterization paths:

| Header code in file | Geometry path used | Matrix feature behavior | Notes |
| --- | --- | --- | --- |
| `B` (case-insensitive) | `DstvGeometryBuilder.BuildBProfileMesh` | `AK`, `IK`, `BO`, and `SC` affect the solid; marking blocks generate overlays | Full contour-driven feature path. |
| `I` (case-insensitive) | Coherent I-section plus face-specific validated feature construction | Supported face `AK` boundaries and unambiguous through `BO`/`IK` openings are applied before a final closed-manifold topology gate; `SC`, blind, and countersunk cases remain explicit limitations | A rejected feature build falls back to coherent nominal stock plus source overlays. Root-radius and edge-preparation fidelity remain public-beta validation gates. |
| `L`, `U`, `M`, `T`, `RU`, `RO` (case-insensitive) | Coherent nominal volume from `UnifiedProfileMeshBuilder` | Resolvable through `BO` cutters are applied through the polygonal Boolean path; unsupported contours/cuts fail back to nominal stock plus overlays | Every accepted result must be one closed, consistently wound two-manifold component. |
| Any other code | No validated nominal generator | Feature processing has no usable base mesh | The result is marked unsupported. |

The old "legacy profile" label refers to retained compatibility modes and should not be used
to describe the release UI's validated-solid path.

## RU/RO mapping conflict

There is a documented inconsistency across references and current code:

1. Tekla `profile_type` and FICEP commonly map `RU = round bar`, `RO = round tube`.
2. Some Tekla DSTV description text revisions show reversed wording.
3. Current DSTVER mapping is:
`RU -> DrawRoundTube`, `RO -> DrawRoundBar`
(`Core/Rendering/ProfileRender.cs`).

Recommended documentation baseline for future code alignment:
`RU = round bar`, `RO = round tube`.

## Profile codes in local sample set

Inventory from `testdata/dstv-samples` (84 files):

| Profile code | File count |
| --- | --- |
| `B` | 47 |
| `I` | 11 |
| `L` | 9 |
| `M` | 14 |
| `U` | 3 |

No `RU`, `RO`, or `T` files are currently present in local samples, so these paths are not covered by sample-driven regression checks.
