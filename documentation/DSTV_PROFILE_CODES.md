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

Runtime profile behavior is split across `DstvGeometryBuilder` and `ProfileRender`:

| Header code in file | Geometry path used | Matrix feature behavior | Notes |
| --- | --- | --- | --- |
| `B` (case-insensitive) | `DstvGeometryBuilder.BuildBProfileMesh` | `AK`, `IK`, `BO`, and `SC` affect the solid; marking blocks generate overlays | Full contour-driven feature path. |
| `I`, `L`, `U`, `M`, `T`, `RU`, `RO` | Base mesh from legacy `ProfileRender` | Directional `BO` holes are cut where resolvable; hole/contour and marking overlays are generated; `AK`/`IK`/`SC` do not rebuild the solid | Adaptive refinement supports small holes on long members. A legacy-profile warning is intentional. |
| Any other code | `ProfileRender` default case | Feature processing has no usable base mesh | Default returns zero vertices. |
| Lowercase non-`B` code (example `i`) | `ProfileRender` default case | Feature processing has no usable base mesh | The legacy renderer switch remains case-sensitive. |

The term "legacy profile" identifies the base-mesh implementation path; it does not mean that all matrix-derived features are ignored.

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
