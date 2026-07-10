# DSTV semantic model and parser remediation

## Problem statement

The current parser extracts enough floating-point values to render common examples, but it does not preserve enough of the DSTV row grammar to establish manufacturing truth. `DstvPartParser.cs` uses whitespace tokens plus a numeric-prefix helper. Suffixes and field ownership are consequently discarded, and all coordinate and operation interpretation is pushed downstream into heuristics.

This must be fixed before the geometry rewrite. A more accurate mesh constructed from incomplete semantics is still the wrong part.

## Confirmed loss points

### BO rows

Relevant code: `Core/Parsing/DstvPartParser.cs:402-503`; domain model in `Core/Domain/DstvModel.cs`.

The current `DstvHoleOperation` stores position, diameter, depth, slot data, and inferred countersink data, but does not retain:

- raw row and source span;
- the coordinate-reference qualifier attached to the X/reference field;
- the exact fabrication code and its original field;
- whether a parsed suffix came from canonical grammar or a producer dialect;
- an association with coaxial companion rows;
- an explicit distinction among through hole, blind hole, counterbore/step, countersink, thread, and slot.

The supplied DSTV reference, especially PDF pages 10–11 and `documentation/references/dstv_nc_eng_extract.txt:664-823`, shows that BO records carry more grammar than the current token positions represent. The examples also demonstrate that a countersink/step is described with related BO rows. The current code looks for `s` in later tokens or infers a countersink from positive depth plus a trailing angle; this cannot correctly cover a standard no-angle stepped/counterbore record and may misinterpret producer-specific spacing.

Do not patch this by checking one more token index. Introduce a lexer that recognizes face code, signed/unsigned numeric fields, attached qualifiers, fabrication codes, optional slot dimensions, and optional angle while retaining the exact lexeme and location.

### AK/IK contour rows

Relevant code: `DstvPartParser.cs:283-400`.

The parser turns most numeric-looking contour rows into `DstvContourPoint`, preserves two bevel-number pairs, and stores remaining numeric extras. It does not preserve:

- coordinate-reference suffix;
- notch/tool marker (`t`/`w`) and its semantic ownership;
- the distinction between a contour point and the standard's notch-information line;
- signed preparation intent beyond the raw numeric angle;
- exact edge/arc identity before tessellation.

The supplied reference PDF page 14 describes a notch information line that is not a contour point and signed `Phi` preparation semantics. Treating every such record as a point can add a false segment; later taking `abs(angle)` makes the signed direction unrecoverable.

### Header validation

Relevant code: `Core/Parsing/TextParser.cs:239-307` and import flow in `UI/Forms/MainForm.Import.cs:200-225`.

Header conversion failures are largely reduced to zero/default values and debug output. The import flow marks a part valid when parsing does not throw. This permits invalid dimensions or incomplete operations to enter geometry and export as if they were usable.

The parser must distinguish:

- syntax validity;
- semantic validity;
- supported feature coverage;
- recoverable producer-dialect differences;
- preview-only approximation.

## Required source model

Create an immutable source layer before normalization. Suggested conceptual records:

```text
DSTVSourceDocument
  ContentHash
  Encoding / newline metadata
  Rows[]

DSTVSourceRow
  BlockKind
  RawText
  LineNumber
  Lexemes[] { RawText, Kind, NumericValue?, Suffix?, StartColumn, EndColumn }
  Diagnostics[]
```

Do not use `float` for the manufacturing source model. Parse invariant-culture decimals into `double` at minimum; retain the raw lexeme so the program can explain and, if required later, reproduce the input precision.

## Required semantic model

Use typed features rather than a broad hole record:

```text
ManufacturingPart
  ProfileDefinition
  FaceFrames
  OuterContours
  Features
  Diagnostics

Feature
  Id
  SourceRows
  FaceId
  LocalCoordinates
  WorldPlacement
  Kind

HoleFeature
  Through | Blind | Compound
  Stages[] { StartDepth, EndDepth, RadiusProfile, BottomCondition }

ContourFeature
  Outer | Inner
  ExactEdges[] { Line | Arc }
  EdgePreparations[]
```

For compound holes, group only after normalization. Candidate rows must share the same normalized face and center within a documented geometry tolerance. The grouping algorithm must then prove a compatible ordered depth/radius sequence. Nearly coaxial or contradictory rows must produce a blocking ambiguity diagnostic rather than an inferred cap.

Examples of stage models:

- Through hole: constant radius from entry through exit.
- Blind hole: constant radius from entry to exact depth, with a defined bottom condition.
- Counterbore/step: larger constant-radius entry stage, shoulder at depth, smaller core stage.
- Countersink: conical entry stage to shoulder radius at depth, smaller cylindrical core stage.
- Slot: line/arc closed section with its documented orientation and depth stages.

## Face-coordinate normalization

Introduce one explicit `FaceFrame` abstraction per supported profile face:

```text
FaceFrame
  FaceCode                 // v, o, u, h
  Origin
  UAxis / VAxis / Normal
  MaterialRegion
  LocalThicknessAt(point)
  CoordinateReferenceRule // prior point, axis, upper/lower edge, etc.
  SourceToLocal(...)
  LocalToWorld(...)
```

The exact qualifier mapping must be transcribed from the normative standard and covered by golden examples. Do not infer it from current sample output. Once established, BO, AK, IK, SC, markings, measurements, and exporters must all call this same normalization layer. No feature-specific axis-switch code should remain.

For profiles such as I, L, and U, a face can contain disconnected or bounded material regions. The frame therefore needs a material-domain query and local thickness, not merely an origin and three axes. This prevents a directional wall from being emitted through empty space and ensures a top-flange hole uses flange thickness rather than a global web fallback.

## Dialect handling

NC1 generators often differ in whitespace and suffix placement. Support this deliberately:

1. Parse the canonical fixed-field/lexical grammar first.
2. Recognize named compatibility dialects through separate adapters.
3. Record which adapter interpreted each noncanonical row.
4. Emit a visible warning with the raw row and interpretation.
5. Never silently redefine the canonical grammar to fit one fixture.

Add a parser option such as `Strict`, `CompatibleKnownDialects`, and `PreviewBestEffort`. Export eligibility should require `Strict` or a certified dialect profile, not best effort.

## Diagnostics contract

Every diagnostic needs:

- stable code, for example `DSTV-BO-AMBIGUOUS-COMPOUND`;
- severity: information, warning, blocking error;
- source row/columns;
- raw token and normalized interpretation;
- affected feature ID;
- consequence, such as “preview only; export blocked”;
- remediation or producer guidance.

The UI must be able to navigate from a diagnostic to the source row. The existing line-selection infrastructure can support this, but it currently has no useful end-to-end presentation.

## Parser regression suite

Before changing geometry, add tests that copy minimal authoritative examples into dedicated fixtures:

| Area | Required cases | Assertions |
|---|---|---|
| Coordinates | Every standard reference qualifier on every legal face | Raw suffix retained; normalized local/world coordinate exact |
| BO simple | Through and blind | Correct depth, entry plane, type, and source mapping |
| BO compound | Countersink + core, counterbore + core | One compound feature, ordered stages, exact shoulder/core dimensions |
| BO ambiguity | Slightly different centers, incompatible depths, duplicate rows | Not grouped; blocking diagnostic |
| Slots | Canonical attached/separated code and known dialect variants | Exact width/height/angle/type and dialect diagnostic |
| Contours | AK and IK with lines, arcs, signed radii | Closed exact edge sequence and orientation |
| Preparations | Positive/negative Phi, both preparation pairs, Y=0/mid/full | Sign and side retained verbatim in semantics |
| Notches | `t`/`w` information row | Not emitted as a contour point; typed notch metadata retained |
| Malformed | Missing fields, overflow, NaN/Infinity-like text, bad face | Blocking diagnostic; no silently zero dimension |
| Locale | Run under `en-US`, `de-DE`, and another comma-decimal culture | Identical normalized values because file grammar is invariant |

Round-trip in this context means raw semantic preservation, not rewriting the source file. Assert that every meaningful field can be traced back to its raw row and that no suffix disappears.

## Completion gate

Parser work is complete only when:

- no manufacturing-relevant lexeme is discarded;
- all coordinates pass through documented face-frame rules;
- compound holes are explicit, not inferred during mesh capping;
- unsupported/ambiguous rows block certified geometry and export;
- current fixture behavior is classified as canonical or named dialect;
- the downstream geometry builder consumes only the typed semantic model, never raw token positions.
