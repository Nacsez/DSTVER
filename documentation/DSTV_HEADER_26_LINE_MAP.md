# DSTV header field map

This table uses the common layout with one comment immediately after ST. Its slot numbers refer to the normalized values loaded by
`Core/Parsing/TextParser.cs` (`Headerizer.LoadHeader`).

## Parser contract

1. `DstvPartParser.Parse` reads ST and 24 positional fields. It skips ** comments at any position and keeps their original line numbers.
2. An incomplete header produces a source diagnostic. A legacy unmarked second-line comment is recognized from the quantity and profile positions.
3. Most header strings are trimmed before assignment.
4. Numeric fields are parsed using invariant culture first, then current culture.
5. If numeric parsing fails, the numeric field is set to `0.0f` (no exception).

## Line mapping

| Normalized slot (1-based) | Array index | Raw string field | Parsed numeric field |
| --- | --- | --- | --- |
| 1 | `0` | `StStartFile` | - |
| 2 | `1` | `StCommentLine` (not trimmed) | - |
| 3 | `2` | `StOrderIdentification` | - |
| 4 | `3` | `StDrawingIdentification` | - |
| 5 | `4` | `StPhaseIdentification` | - |
| 6 | `5` | `StPieceIdentification` | - |
| 7 | `6` | `StSteelQuality` | - |
| 8 | `7` | `StQuantityOfPieces` | `NbQuantityOfPieces` |
| 9 | `8` | `StProfile` | - |
| 10 | `9` | `StCodeProfile` | - |
| 11 | `10` | `StLength` | `NbLength`, optional `SawLength` |
| 12 | `11` | `StProfileHeight` | `NbProfileHeight` |
| 13 | `12` | `StFlangeWidth` | `NbFlangeWidth` |
| 14 | `13` | `StFlangeThickness` | `NbFlangeThickness` |
| 15 | `14` | `StWebThickness` | `NbWebThickness` |
| 16 | `15` | `StRadius` | `NbRadius` |
| 17 | `16` | `StWeightByMeter` | `NbWeightByMeter` |
| 18 | `17` | `StPaintingSurfaceByMeter` | `NbPaintingSurfaceByMeter` |
| 19 | `18` | `StWebStartCut` | `NbWebStartCut` |
| 20 | `19` | `StWebEndCut` | `NbWebEndCut` |
| 21 | `20` | `StFlangeStartCut` | `NbFlangeStartCut` |
| 22 | `21` | `StFlangeEndCut` | `NbFlangeEndCut` |
| 23 | `22` | `StTextInfoOnPiece1` (not trimmed) | - |
| 24 | `23` | `StTextInfoOnPiece2` (not trimmed) | - |
| 25 | `24` | `StTextInfoOnPiece3` (not trimmed) | - |
| 26 | `25` | `StTextInfoOnPiece4` (not trimmed) | - |

## Practical implications

1. Header line order is a hard requirement; field names are positional.
2. Files with locale-style decimals can parse correctly because current culture is used as fallback.
3. The semantic parser diagnoses malformed required numeric fields. The length slot can include a comma followed by the saw length. Nominal length sets the stock envelope.
