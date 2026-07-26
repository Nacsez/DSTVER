# DSTV 26-Line Header Map

This document maps the first 26 lines of a DSTV/NC1 file to the fields loaded by:
`Core/Parsing/TextParser.cs` (`Headerizer.LoadHeader`).

## Parser contract

1. `DstvPartParser.Parse` always reads the first 26 lines as header data.
2. If the file has fewer than 26 lines, parsing throws `InvalidDataException`.
3. Most header strings are trimmed before assignment.
4. Numeric fields are parsed using invariant culture first, then current culture.
5. If numeric parsing fails, the numeric field is set to `0.0f` (no exception).

## Line mapping

| Line (1-based) | Array index | Raw string field | Parsed numeric field |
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
| 11 | `10` | `StLength` | `NbLength` |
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
3. Bad numeric tokens do not fail parsing, but they silently become `0`, which can affect geometry defaults.
