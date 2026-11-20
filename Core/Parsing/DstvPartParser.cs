using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using DSTVER.Core.Domain;
using DSTVER.Core.Semantics;

namespace DSTVER.Core.Parsing
{
    public static partial class DstvPartParser
    {
        private static readonly Regex BlockHeaderRegex = new(
            @"^\s*([A-Z][A-Z0-9])\s*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex NumericPrefixRegex = new(
            @"^\s*([-+]?(?:(?:\d+(?:[.,]\d*)?)|(?:[.,]\d+))(?:[eE][-+]?\d+)?)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static DstvPartModel Parse(string filePath)
        {
            SourceSnapshot snapshot = SourceSnapshot.Load(filePath);
            return Parse(snapshot).Part;
        }

        public static DstvParseResult Parse(SourceSnapshot snapshot, DstvParserOptions? options = null)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            options ??= new DstvParserOptions();
            options.Validate();

            DstvSourceDocument sourceDocument = DstvSourceLexer.Lex(snapshot);
            DstvSemanticNormalizationResult normalization = DstvSemanticNormalizer.Normalize(sourceDocument, options);
            ManufacturingPart semanticPart = normalization.Part;
            string[] lines = sourceDocument.Rows.Select(row => row.RawText).ToArray();
            var fields = sourceDocument.Rows.Where(row => row.Kind == DstvSourceRowKind.Header).ToList();
            string[] headerLines = DstvInputFields.HeaderValues(snapshot);
            var structuredDiagnostics = semanticPart.Diagnostics.ToBuilder();
            var warnings = new List<DstvParseWarning>();
            var header = new Headerizer();
            if (headerLines.Length < 26)
            {
                var headerDiagnostic = new Diagnostic(
                    "DSTV-HEADER-INCOMPLETE",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Parsing,
                    $"DSTV header contains {fields.Count} data rows. ST and 24 header fields are required.",
                    "The part is invalid and certified geometry/export are blocked.",
                    "Correct or re-export the source with all 24 DSTV header fields after ST.",
                    SourceSpan.AtLine(Math.Max(1, headerLines.Length)));
                structuredDiagnostics.Add(headerDiagnostic);
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = Math.Max(1, headerLines.Length),
                    Code = "HEADER",
                    Message = headerDiagnostic.Message
                });
                semanticPart = semanticPart with
                {
                    Diagnostics = structuredDiagnostics.ToImmutable(),
                    Completeness = SemanticCompleteness.Invalid
                };
            }
            else
            {
                header.LoadHeader(headerLines);
            }

            var planeHoles = new List<(DstvReferencePlaneDefinition, DstvHoleOperation)>();
            var planeContours = new List<DstvContourBlock>();
            var profileSections = new List<DstvContourBlock>();
            var outerBorders = new List<DstvContourBlock>();
            var innerBorders = new List<DstvContourBlock>();
            var holes = new List<DstvHoleOperation>();
            var cuts = new List<DstvCutPlaneOperation>();
            var markings = new List<DstvMarkingOperation>();
            var contourMarkings = new List<DstvContourBlock>();
            var referencePlanes = new List<DstvReferencePlaneDefinition>();
            var activeReferencePlanes = new Dictionary<int, DstvReferencePlaneDefinition>();

            int i = fields.LastOrDefault()?.LineNumber ?? lines.Length;
            while (i < lines.Length)
            {
                string line = lines[i];
                string trimmed = line.Trim();

                if (DstvInputFields.IsComment(line) || string.IsNullOrWhiteSpace(trimmed))
                {
                    i++;
                    continue;
                }

                if (trimmed.Equals("EN", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                Match match = BlockHeaderRegex.Match(trimmed);
                if (!match.Success)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = i + 1,
                        Code = string.Empty,
                        Message = $"Unexpected row outside a block: '{trimmed}'"
                    });
                    i++;
                    continue;
                }

                string code = match.Groups[1].Value.ToUpperInvariant();
                int startLine = i + 1;
                i++;

                var blockRows = new List<(int lineNumber, string line)>();
                while (i < lines.Length)
                {
                    string bodyLine = lines[i];
                    string bodyTrimmed = bodyLine.Trim();
                    if (bodyTrimmed.Equals("EN", StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    if (BlockHeaderRegex.IsMatch(bodyTrimmed))
                    {
                        break;
                    }

                    if (!DstvInputFields.IsComment(bodyLine) && !string.IsNullOrWhiteSpace(bodyTrimmed))
                    {
                        blockRows.Add((i + 1, string.Join(" ", sourceDocument.Rows[i].Lexemes.Select(l => l.Suffix is null ? l.RawField : l.RawNumericText+l.Suffix))));
                    }

                    i++;
                }

                if (code == "PR" && string.Equals(header.StCodeProfile, "SO", StringComparison.OrdinalIgnoreCase))
                {
                    ParseProfileSection(startLine, blockRows, profileSections, warnings);
                    continue;
                }

                if (code[0] is 'A' or 'I' or 'B' && char.IsDigit(code[1]))
                {
                    if (!activeReferencePlanes.TryGetValue(code[1] - '0', out var plane))
                        warnings.Add(new DstvParseWarning { Code = "PLANE-CUT", LineNumber = startLine, Message = $"{code} references an undefined E{code[1]} plane." });
                    else if (code[0] == 'B')
                    {
                        foreach (var row in blockRows)
                            if (ParseHole(row.lineNumber, "v " + row.line, warnings) is { } hole)
                                planeHoles.Add((plane, hole));
                    }
                    else if (ParseContourBlock(code, startLine, blockRows, warnings, plane) is { } border)
                        planeContours.Add(border);
                    continue;
                }
                ParseBlock(
                    code,
                    startLine,
                    blockRows,
                    outerBorders,
                    innerBorders,
                    holes,
                    cuts,
                    markings,
                    contourMarkings,
                    referencePlanes,
                    activeReferencePlanes,
                    warnings);
            }

            foreach (DstvParseWarning warning in warnings)
            {
                structuredDiagnostics.Add(warning.ToDiagnostic());
            }

            ImmutableArray<Diagnostic> allDiagnostics = structuredDiagnostics
                .Distinct()
                .ToImmutableArray();
            ImmutableArray<OperationAccountingRecord> operationAccounting =
                CreateOperationAccounting(sourceDocument, semanticPart);
            var part = new DstvPartModel
            {
                FilePath = snapshot.CanonicalPath,
                ContentHash = ComputeStableContentHash(snapshot.Sha256),
                SourceSnapshot = snapshot,
                SemanticCompleteness = semanticPart.Completeness,
                Diagnostics = allDiagnostics,
                OperationAccounting = operationAccounting,
                Header = header,
                PlaneContours = planeContours,
                PlaneHoles = planeHoles,
                ProfileSections = profileSections,
                OuterBorders = outerBorders,
                InnerBorders = innerBorders,
                Holes = holes,
                Cuts = cuts,
                Markings = markings,
                ContourMarkings = contourMarkings,
                ReferencePlanes = referencePlanes,
                Warnings = warnings
            };

            return new DstvParseResult(
                part,
                sourceDocument,
                semanticPart,
                allDiagnostics,
                normalization.DialectAttributions,
                options);
        }

        private static void ParseBlock(
            string code,
            int startLine,
            List<(int lineNumber, string line)> rows,
            List<DstvContourBlock> outerBorders,
            List<DstvContourBlock> innerBorders,
            List<DstvHoleOperation> holes,
            List<DstvCutPlaneOperation> cuts,
            List<DstvMarkingOperation> markings,
            List<DstvContourBlock> contourMarkings,
            List<DstvReferencePlaneDefinition> referencePlanes,
            Dictionary<int, DstvReferencePlaneDefinition> activeReferencePlanes,
            List<DstvParseWarning> warnings)
        {
            switch (code)
            {
                case string planeCode when TryGetPlaneScopedCode(planeCode, 'E', out int planeNumber):
                {
                    activeReferencePlanes.Remove(planeNumber);
                    DstvReferencePlaneDefinition? plane = ParseReferencePlaneDefinition(planeNumber, startLine, rows, warnings);
                    if (plane is not null)
                    {
                        referencePlanes.Add(plane);
                        activeReferencePlanes[planeNumber] = plane;
                    }

                    break;
                }
                case "AK":
                {
                    DstvContourBlock? border = ParseContourBlock(code, startLine, rows, warnings, null);
                    if (border is not null)
                    {
                        outerBorders.Add(border);
                    }

                    break;
                }
                case "IK":
                {
                    DstvContourBlock? border = ParseContourBlock(code, startLine, rows, warnings, null);
                    if (border is not null)
                    {
                        innerBorders.Add(border);
                    }

                    break;
                }
                case "BO":
                {
                    foreach ((int lineNumber, string line) in rows)
                    {
                        DstvHoleOperation? hole = ParseHole(lineNumber, line, warnings);
                        if (hole is not null)
                        {
                            holes.Add(hole);
                        }
                    }

                    break;
                }
                case "SC":
                {
                    foreach ((int lineNumber, string line) in rows)
                    {
                        DstvCutPlaneOperation? cut = ParseCut(lineNumber, line, warnings);
                        if (cut is not null)
                        {
                            cuts.Add(cut);
                        }
                    }

                    break;
                }
                case "SI":
                {
                    foreach ((int lineNumber, string line) in rows)
                    {
                        DstvMarkingOperation? marking = ParseMarking(code, lineNumber, line, warnings, null);
                        if (marking is not null)
                        {
                            markings.Add(marking);
                        }
                    }

                    break;
                }
                case string planeSiCode when TryGetPlaneScopedCode(planeSiCode, 'S', out int siPlaneNumber):
                {
                    if (!activeReferencePlanes.TryGetValue(siPlaneNumber, out DstvReferencePlaneDefinition? plane))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = startLine,
                            Code = planeSiCode,
                            Message = "Reference plane is not defined for this plane-scoped marking block."
                        });
                        break;
                    }

                    foreach ((int lineNumber, string line) in rows)
                    {
                        DstvMarkingOperation? marking = ParseMarking(planeSiCode, lineNumber, line, warnings, plane);
                        if (marking is not null)
                        {
                            markings.Add(marking);
                        }
                    }

                    break;
                }
                case "KO":
                case "PU":
                {
                    DstvContourBlock? block = ParseContourBlock(code, startLine, rows, warnings, null);
                    if (block is not null)
                    {
                        contourMarkings.Add(block);
                    }

                    break;
                }
                case string planeKoCode when TryGetPlaneScopedCode(planeKoCode, 'K', out _):
                case string planePuCode when TryGetPlaneScopedCode(planePuCode, 'P', out _):
                {
                    int planeNumber = TryGetPlaneScopedCode(code, 'K', out int parsedKoPlane)
                        ? parsedKoPlane
                        : TryGetPlaneScopedCode(code, 'P', out int parsedPuPlane)
                            ? parsedPuPlane
                            : -1;
                    if (!activeReferencePlanes.TryGetValue(planeNumber, out DstvReferencePlaneDefinition? plane))
                    {
                        warnings.Add(new DstvParseWarning
                        {
                            LineNumber = startLine,
                            Code = code,
                            Message = "Reference plane is not defined for this plane-scoped contour marking block."
                        });
                        break;
                    }

                    DstvContourBlock? block = ParseContourBlock(code, startLine, rows, warnings, plane);
                    if (block is not null)
                    {
                        contourMarkings.Add(block);
                    }

                    break;
                }
                default:
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = startLine,
                        Code = code,
                        Message = "Unsupported block code; rows skipped."
                    });
                    break;
            }
        }

        private static DstvContourBlock? ParseContourBlock(
            string code,
            int startLine,
            List<(int lineNumber, string line)> rows,
            List<DstvParseWarning> warnings,
            DstvReferencePlaneDefinition? referencePlane)
        {
            if (rows.Count == 0)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = startLine,
                    Code = code,
                    Message = "Block is empty."
                });
                return null;
            }

            var points = new List<DstvContourPoint>();
            var reliefLines = new Dictionary<int, int>();
            var pendingRelief = new List<int>();
            DstvFace currentFace = referencePlane is null ? DstvFace.Front : DstvFace.Unknown;

            foreach ((int lineNumber, string line) in rows)
            {
                string[] tokens = SplitTokens(line);
                if (tokens.Length < 3)
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = lineNumber,
                        Code = code,
                        Message = "Contour row too short."
                    });
                    continue;
                }

                int tokenOffset = 0;
                DstvFace rowFace = currentFace;
                if (referencePlane is null && DstvFaceParser.TryParse(tokens[0], out DstvFace parsedFace))
                {
                    currentFace = parsedFace;
                    rowFace = parsedFace;
                    tokenOffset = 1;
                }
                else if (referencePlane is not null)
                {
                    rowFace = DstvFace.Unknown;
                }

                // The marked corner is tool information. The neighboring points
                // and signed radii already trace the actual relief (DSTV p.14).
                if (tokens.Any(t => t.Equals("w", StringComparison.OrdinalIgnoreCase) || t.Equals("t", StringComparison.OrdinalIgnoreCase)) ||
                    tokens.Length > tokenOffset + 1 && (tokens[tokenOffset + 1].EndsWith("w", StringComparison.OrdinalIgnoreCase) ||
                    tokens[tokenOffset + 1].EndsWith("t", StringComparison.OrdinalIgnoreCase)))
                {
                    pendingRelief.Add(lineNumber);
                    continue;
                }

                if (!TryGetDouble(tokens, tokenOffset, out double x) ||
                    !TryGetDouble(tokens, tokenOffset + 1, out double y) ||
                    !TryGetDouble(tokens, tokenOffset + 2, out double radius))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = lineNumber,
                        Code = code,
                        Message = "Contour row is missing numeric x/y/radius values."
                    });
                    continue;
                }

                double bevelPrimaryAngleDeg = 0;
                double bevelPrimaryDepth = 0;
                double bevelSecondaryAngleDeg = 0;
                double bevelSecondaryDepth = 0;

                TryGetDouble(tokens, tokenOffset + 3, out bevelPrimaryAngleDeg);
                TryGetDouble(tokens, tokenOffset + 4, out bevelPrimaryDepth);
                TryGetDouble(tokens, tokenOffset + 5, out bevelSecondaryAngleDeg);
                TryGetDouble(tokens, tokenOffset + 6, out bevelSecondaryDepth);

                var extras = new List<double>();
                for (int i = tokenOffset + 7; i < tokens.Length; i++)
                {
                    if (TryParseDouble(tokens[i], out double extraValue))
                    {
                        extras.Add(extraValue);
                    }
                }

                foreach (int marker in pendingRelief) reliefLines[marker] = lineNumber;
                pendingRelief.Clear();
                points.Add(new DstvContourPoint
                {
                    Face = rowFace,
                    X = x,
                    Y = y,
                    Radius = radius,
                    Bevel = bevelPrimaryAngleDeg,
                    BevelPrimaryAngleDeg = bevelPrimaryAngleDeg,
                    BevelPrimaryDepth = bevelPrimaryDepth,
                    BevelSecondaryAngleDeg = bevelSecondaryAngleDeg,
                    BevelSecondaryDepth = bevelSecondaryDepth,
                    LineNumber = lineNumber,
                    ExtraValues = extras
                });
            }

            int minimumPointCount = IsContourMarkingCode(code) ? 2 : 3;
            if (points.Count < minimumPointCount)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = startLine,
                    Code = code,
                    Message = minimumPointCount == 2
                        ? "Contour marking block has fewer than 2 valid points."
                        : "Contour block has fewer than 3 valid points."
                });
                return null;
            }

            return new DstvContourBlock
            {
                Code = code,
                StartLine = startLine,
                ReferencePlane = referencePlane,
                ReliefBoundaryLines = reliefLines,
                Points = points
            };
        }

        private static DstvHoleOperation? ParseHole(int lineNumber, string line, List<DstvParseWarning> warnings)
        {
            string[] tokens = SplitTokens(line);
            if (tokens.Length < 4)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = "BO",
                    Message = "Hole row too short."
                });
                return null;
            }

            if (!DstvFaceParser.TryParse(tokens[0], out DstvFace face))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = "BO",
                    Message = "Hole row has invalid face code."
                });
                return null;
            }

            if (!TryGetDouble(tokens, 1, out double x) ||
                !TryGetDouble(tokens, 2, out double y) ||
                !TryGetDouble(tokens, 3, out double diameter))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = "BO",
                    Message = "Hole row has invalid x/y/diameter values."
                });
                return null;
            }

            if (TokenContainsFabricationCode(tokens[2], 'm') && diameter == 0)
            {
                warnings.Add(new(){LineNumber=lineNumber,Code="BO-MARK",Message="The source specifies a punch mark at this point. It has no bore diameter."});
                return null;
            }
            double depth = 0;
            TryGetDouble(tokens, 4, out depth);

            double? slotLength = null;
            double? slotWidth = null;
            double? angle = null;
            bool isCountersink = false;
            double? countersinkAngleDeg = null;

            bool isSlot = TokenContainsFabricationCode(tokens.Length > 4 ? tokens[4] : string.Empty, 'l');
            int slotValueStartIndex = 5;

            if (!isSlot &&
                tokens.Length > 5 &&
                TryParseSingleLetterCode(tokens[5], out char separatedCode))
            {
                isSlot = char.ToLowerInvariant(separatedCode) == 'l';
                slotValueStartIndex = 6;
            }

            if (isSlot)
            {
                if (TryGetDouble(tokens, slotValueStartIndex, out double lengthValue)) slotLength = lengthValue;
                if (TryGetDouble(tokens, slotValueStartIndex + 1, out double widthValue)) slotWidth = widthValue;
                if (TryGetDouble(tokens, slotValueStartIndex + 2, out double angleValue)) angle = angleValue;
            }
            else
            {
                bool hasCountersinkCode = TokenContainsFabricationCode(tokens.Length > 4 ? tokens[4] : string.Empty, 's');
                int countersinkValueStartIndex = 5;
                if (!hasCountersinkCode &&
                    tokens.Length > 5 &&
                    TryParseSingleLetterCode(tokens[5], out char separatedCountersinkCode))
                {
                    hasCountersinkCode = char.ToLowerInvariant(separatedCountersinkCode) == 's';
                    countersinkValueStartIndex = hasCountersinkCode ? 6 : 5;
                }

                bool hasCountersinkAngle = TryGetDouble(tokens, countersinkValueStartIndex + 2, out double countersinkAngleValue) &&
                                           Math.Abs(countersinkAngleValue) > 1e-6;
                bool inferredCountersink = depth > 1e-6 && hasCountersinkAngle;

                isCountersink = depth > 1e-6 && (hasCountersinkCode || TokenContainsFabricationCode(tokens[2], 's') || inferredCountersink);
                if (isCountersink && hasCountersinkAngle)
                {
                    countersinkAngleDeg = countersinkAngleValue;
                }
            }

            return new DstvHoleOperation
            {
                LineNumber = lineNumber,
                Face = face,
                X = x,
                Y = y,
                Diameter = diameter,
                Depth = depth,
                SlotLength = slotLength,
                SlotWidth = slotWidth,
                Angle = angle,
                IsCountersink = isCountersink,
                CountersinkAngleDeg = countersinkAngleDeg
            };
        }

        private static DstvCutPlaneOperation? ParseCut(int lineNumber, string line, List<DstvParseWarning> warnings)
        {
            string[] tokens = SplitTokens(line);
            if (tokens.Length < 6)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = "SC",
                    Message = "Cut row too short. Expected six numeric values."
                });
                return null;
            }

            if (!TryGetDouble(tokens, 0, out double pointX) ||
                !TryGetDouble(tokens, 1, out double pointY) ||
                !TryGetDouble(tokens, 2, out double pointZ) ||
                !TryGetDouble(tokens, 3, out double normalX) ||
                !TryGetDouble(tokens, 4, out double normalY) ||
                !TryGetDouble(tokens, 5, out double normalZ))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = "SC",
                    Message = "Cut row contains invalid numeric values."
                });
                return null;
            }

            return new DstvCutPlaneOperation
            {
                LineNumber = lineNumber,
                PointX = pointX,
                PointY = pointY,
                PointZ = pointZ,
                NormalX = normalX,
                NormalY = normalY,
                NormalZ = normalZ
            };
        }

        private static DstvMarkingOperation? ParseMarking(
            string code,
            int lineNumber,
            string line,
            List<DstvParseWarning> warnings,
            DstvReferencePlaneDefinition? referencePlane)
        {
            string[] tokens = SplitTokens(line);
            int requiredTokens = referencePlane is null ? 5 : 4;
            if (tokens.Length < requiredTokens)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = code,
                    Message = "Marking row too short."
                });
                return null;
            }

            DstvFace face = DstvFace.Unknown;
            int tokenOffset = 0;
            if (referencePlane is null)
            {
                if (!DstvFaceParser.TryParse(tokens[0], out face))
                {
                    warnings.Add(new DstvParseWarning
                    {
                        LineNumber = lineNumber,
                        Code = code,
                        Message = "Marking row has invalid face code."
                    });
                    return null;
                }

                tokenOffset = 1;
            }

            if (!TryGetDouble(tokens, tokenOffset, out double x) ||
                !TryGetDouble(tokens, tokenOffset + 1, out double y) ||
                !TryGetDouble(tokens, tokenOffset + 2, out double angle) ||
                !TryGetDouble(tokens, tokenOffset + 3, out double letterHeight))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = lineNumber,
                    Code = code,
                    Message = "Marking row has invalid x/y/angle/height values."
                });
                return null;
            }

            int textOffset = tokenOffset + 4;
            string text = tokens.Length > textOffset
                ? string.Join(" ", tokens, textOffset, tokens.Length - textOffset)
                : code;

            return new DstvMarkingOperation
            {
                Code = code,
                LineNumber = lineNumber,
                Face = face,
                ReferencePlane = referencePlane,
                X = x,
                Y = y,
                AngleDeg = angle,
                LetterHeight = letterHeight,
                Text = text
            };
        }

        private static DstvReferencePlaneDefinition? ParseReferencePlaneDefinition(
            int planeNumber,
            int startLine,
            List<(int lineNumber, string line)> rows,
            List<DstvParseWarning> warnings)
        {
            if (rows.Count < 3)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = startLine,
                    Code = $"E{planeNumber}",
                    Message = "Reference plane block must contain three coordinate rows."
                });
                return null;
            }

            if (!TryParsePoint3(rows[0].line, out Vector3 origin) ||
                !TryParsePoint3(rows[1].line, out Vector3 axisXPoint) ||
                !TryParsePoint3(rows[2].line, out Vector3 axisYPoint))
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = startLine,
                    Code = $"E{planeNumber}",
                    Message = "Reference plane block has invalid origin or axis coordinates."
                });
                return null;
            }

            if (rows.Count > 3)
            {
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = rows[3].lineNumber,
                    Code = $"E{planeNumber}",
                    Message = "Reference plane block has extra rows; only the first three coordinate rows were used."
                });
            }

            return new DstvReferencePlaneDefinition
            {
                PlaneNumber = planeNumber,
                StartLine = startLine,
                Origin = origin,
                XAxisPoint = axisXPoint,
                YAxisPoint = axisYPoint
            };
        }

        private static bool TryParsePoint3(string line, out Vector3 point)
        {
            point = Vector3.Zero;
            string[] tokens = SplitTokens(line);
            if (tokens.Length < 3 ||
                !TryGetDouble(tokens, 0, out double x) ||
                !TryGetDouble(tokens, 1, out double y) ||
                !TryGetDouble(tokens, 2, out double z))
            {
                return false;
            }

            point = new Vector3((float)x, (float)y, (float)z);
            return true;
        }

        private static bool TryGetPlaneScopedCode(string code, char prefix, out int planeNumber)
        {
            planeNumber = 0;
            return code.Length == 2 &&
                   char.ToUpperInvariant(code[0]) == prefix &&
                   char.IsDigit(code[1]) &&
                   int.TryParse(code[1].ToString(), out planeNumber);
        }

        private static bool IsContourMarkingCode(string code)
        {
            return code.Equals("KO", StringComparison.OrdinalIgnoreCase) ||
                   code.Equals("PU", StringComparison.OrdinalIgnoreCase) ||
                   TryGetPlaneScopedCode(code, 'K', out _) ||
                   TryGetPlaneScopedCode(code, 'P', out _);
        }

        private static string[] SplitTokens(string line)
        {
            return line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool TryGetDouble(string[] tokens, int index, out double value)
        {
            if (index < 0 || index >= tokens.Length)
            {
                value = 0;
                return false;
            }

            return TryParseDouble(tokens[index], out value);
        }

        private static bool TryParseDouble(string token, out double value)
        {
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                double.IsFinite(value))
            {
                return true;
            }

            // Some DSTV files append annotations to numeric tokens (example: "62.18s").
            // Parse the numeric prefix when present so BO/SC/AK rows remain usable.
            Match prefix = NumericPrefixRegex.Match(token);
            if (!prefix.Success)
            {
                value = 0;
                return false;
            }

            string numeric = prefix.Groups[1].Value.Replace(',', '.');
            return double.TryParse(numeric, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   double.IsFinite(value);
        }

        private static bool TryParseSingleLetterCode(string token, out char code)
        {
            code = '\0';
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            string trimmed = token.Trim();
            if (trimmed.Length != 1 || !char.IsLetter(trimmed[0]))
            {
                return false;
            }

            code = trimmed[0];
            return true;
        }

        private static bool TokenContainsFabricationCode(string token, char expectedCode)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            Match prefix = NumericPrefixRegex.Match(token);
            if (!prefix.Success)
            {
                return false;
            }

            int suffixStart = prefix.Length;
            if (suffixStart >= token.Length)
            {
                return false;
            }

            string suffix = token[suffixStart..].Trim();
            if (suffix.Length == 0)
            {
                return false;
            }

            char expected = char.ToLowerInvariant(expectedCode);
            foreach (char ch in suffix)
            {
                if (char.IsLetter(ch) && char.ToLowerInvariant(ch) == expected)
                {
                    return true;
                }
            }

            return false;
        }

        private static int ComputeStableContentHash(string sha256)
        {
            uint prefix = uint.Parse(
                sha256.AsSpan(0, 8),
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture);
            return unchecked((int)prefix);
        }

        private static ImmutableArray<OperationAccountingRecord> CreateOperationAccounting(
            DstvSourceDocument document,
            ManufacturingPart semanticPart)
        {
            var records = ImmutableArray.CreateBuilder<OperationAccountingRecord>();
            foreach (DstvSourceRow row in document.Rows.Where(row => row.Kind == DstvSourceRowKind.BlockData))
            {
                string semanticKind = row.BlockCode ?? "UNKNOWN";
                string featureId = $"{semanticKind}-L{row.LineNumber}";
                UnresolvedSemanticOperation? unresolved = semanticPart.UnresolvedOperations.FirstOrDefault(
                    operation => operation.SourceRow.LineNumber == row.LineNumber);
                Diagnostic? blockingDiagnostic = semanticPart.Diagnostics
                    .Where(diagnostic => diagnostic.IsBlocking &&
                                         diagnostic.SourceSpan is not null &&
                                         diagnostic.SourceSpan.StartLine <= row.LineNumber &&
                                         diagnostic.SourceSpan.EndLine >= row.LineNumber)
                    .OrderBy(diagnostic => diagnostic.Code == "DSTV-FACE-FRAME-NOT-YET-IMPLEMENTED" ? 1 : 0)
                    .FirstOrDefault() ?? unresolved?.Diagnostic;
                if (blockingDiagnostic is not null)
                {
                    records.Add(OperationAccountingRecord.Blocked(
                        featureId,
                        [row.Span],
                        semanticKind,
                        blockingDiagnostic));
                }
                else
                {
                    records.Add(new OperationAccountingRecord(
                        featureId,
                        [row.Span],
                        semanticKind,
                        [],
                        OperationAccountingStatus.Unaccounted));
                }
            }

            return records.ToImmutable();
        }
    }
}
