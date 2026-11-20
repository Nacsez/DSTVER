using System.Collections.Immutable;
using System.Globalization;
using DSTVER.Core.Domain;
using DSTVER.Core.Semantics;

namespace DSTVER.Core.Parsing
{
    internal sealed record DstvSemanticNormalizationResult(
        ManufacturingPart Part,
        ImmutableArray<DstvDialectAttribution> DialectAttributions);

    internal static class DstvSemanticNormalizer
    {
        public static DstvSemanticNormalizationResult Normalize(
            DstvSourceDocument document,
            DstvParserOptions options)
        {
            options.Validate();
            var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
            diagnostics.AddRange(document.Diagnostics);
            ValidateDocumentEnvelope(document, diagnostics);
            var dialects = ImmutableArray.CreateBuilder<DstvDialectAttribution>();
            var candidates = ImmutableArray.CreateBuilder<BoHoleCandidate>();
            var contours = ImmutableArray.CreateBuilder<ContourSourceFeature>();
            var notches = ImmutableArray.CreateBuilder<DstvNotchInformation>();
            var unresolved = ImmutableArray.CreateBuilder<UnresolvedSemanticOperation>();
            DstvFace activeContourFace = DstvFace.Front;

            foreach (DstvSourceRow row in document.Rows)
            {
                if (row.Kind == DstvSourceRowKind.BlockHeader && row.BlockCode is ("AK" or "IK"))
                {
                    activeContourFace = DstvFace.Front;
                    continue;
                }

                if (row.Kind != DstvSourceRowKind.BlockData)
                {
                    continue;
                }

                if (row.BlockCode == "BO")
                {
                    NormalizeBoRow(row, options, candidates, diagnostics, dialects, unresolved);
                }
                else if (row.BlockCode is "AK" or "IK")
                {
                    NormalizeContourRow(
                        row,
                        options,
                        ref activeContourFace,
                        contours,
                        notches,
                        diagnostics,
                        dialects,
                        unresolved);
                }
                else
                {
                    AddUnresolved(
                        row,
                        $"{row.BlockCode ?? "UNKNOWN"}-L{row.LineNumber}",
                        GetUnsupportedBlockCode(row.BlockCode),
                        $"Block '{row.BlockCode ?? "UNKNOWN"}' has no certified typed semantic normalizer.",
                        diagnostics,
                        unresolved);
                }
            }

            CompoundHoleGroupingResult grouping = CompoundHoleGrouper.Group(candidates, options);
            diagnostics.AddRange(grouping.Diagnostics);
            foreach (Diagnostic diagnostic in grouping.Diagnostics)
            {
                DstvSourceRow? sourceRow = FindRow(document, diagnostic.SourceSpan?.StartLine);
                if (sourceRow is not null)
                {
                    if (!unresolved.Any(operation =>
                            operation.SourceRow.LineNumber == sourceRow.LineNumber &&
                            operation.SemanticKind == "BO"))
                    {
                        unresolved.Add(new UnresolvedSemanticOperation(
                            diagnostic.FeatureId ?? $"L{sourceRow.LineNumber}",
                            "BO",
                            sourceRow,
                            diagnostic));
                    }
                }
            }

            SemanticCompleteness completeness = DetermineCompleteness(
                document,
                diagnostics,
                dialects);
            var part = new ManufacturingPart(
                document.ContentHash,
                ImmutableArray<FaceFrame>.Empty,
                grouping.Features,
                contours.ToImmutable(),
                notches.ToImmutable(),
                unresolved.ToImmutable(),
                diagnostics.ToImmutable(),
                completeness);
            return new DstvSemanticNormalizationResult(part, dialects.ToImmutable());
        }

        private static void NormalizeBoRow(
            DstvSourceRow row,
            DstvParserOptions options,
            ImmutableArray<BoHoleCandidate>.Builder candidates,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            ImmutableArray<DstvDialectAttribution>.Builder dialects,
            ImmutableArray<UnresolvedSemanticOperation>.Builder unresolved)
        {
            string featureId = $"BO-L{row.LineNumber}";
            if (row.Lexemes.Length < 4 ||
                !DstvFaceParser.TryParse(row.Lexemes[0].RawField, out DstvFace face))
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-BO-MALFORMED",
                    "A BO row requires a valid face followed by X, Y, and diameter fields.",
                    diagnostics,
                    unresolved);
                return;
            }

            if (!TryReadNumber(row, 1, options, diagnostics, dialects, featureId, "X", out double x) ||
                !TryReadNumber(row, 2, options, diagnostics, dialects, featureId, "Y", out double y) ||
                !TryReadNumber(row, 3, options, diagnostics, dialects, featureId, "diameter", out double diameter))
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-BO-MALFORMED-NUMERIC",
                    "The BO row has a malformed or non-finite required numeric field.",
                    diagnostics,
                    unresolved);
                return;
            }

            string? treatment=row.Lexemes[2].Suffix?.ToLowerInvariant();
            if (treatment=="m" && diameter==0)
            {
                AddUnresolved(row,featureId,"DSTV-BO-POINT-MARK","This zero-diameter point mark is retained in the source.",diagnostics,unresolved);
                return;
            }
            if (treatment is "l" or "g")
                AddUnresolved(row,featureId,"DSTV-BO-THREAD-VISUAL","The nominal bore is available for display. Thread form is source metadata.",diagnostics,unresolved);
            if (diameter <= 0)
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-BO-NONPOSITIVE-DIAMETER",
                    "The BO diameter must be positive.",
                    diagnostics,
                    unresolved);
                return;
            }

            string? coordinateQualifier = row.Lexemes[1].Suffix;
            if (coordinateQualifier is not null)
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-COORDINATE-QUALIFIER-NOT-YET-IMPLEMENTED",
                    $"Coordinate qualifier '{coordinateQualifier}' is preserved but has no certified normative mapping.",
                    diagnostics,
                    unresolved,
                    row.Lexemes[1]);
            }

            double depth = 0;
            string? fabricationCode = treatment=="s" ? "s" : null;
            int optionalStart = 5;
            if (row.Lexemes.Length > 4)
            {
                if (!TryReadNumber(row, 4, options, diagnostics, dialects, featureId, "depth", out depth))
                {
                    AddUnresolved(
                        row,
                        featureId,
                        "DSTV-BO-MALFORMED-DEPTH",
                        "The BO depth field is malformed or non-finite.",
                        diagnostics,
                        unresolved,
                        row.Lexemes[4]);
                    return;
                }

                fabricationCode = row.Lexemes[4].FabricationCode ?? fabricationCode;
                if (row.Lexemes[4].Suffix is not null && fabricationCode is null)
                {
                    AddUnresolved(
                        row,
                        featureId,
                        "DSTV-BO-SUFFIX-NOT-YET-IMPLEMENTED",
                        $"Depth suffix '{row.Lexemes[4].Suffix}' is preserved but not normatively resolved.",
                        diagnostics,
                        unresolved,
                        row.Lexemes[4]);
                }
            }

            if (fabricationCode is null &&
                row.Lexemes.Length > 5 &&
                row.Lexemes[5].Kind == DstvLexemeKind.FabricationCode)
            {
                fabricationCode = row.Lexemes[5].FabricationCode;
                optionalStart = 6;
                ApplySeparatedFabricationDialect(row, row.Lexemes[5], options, diagnostics, dialects, featureId);
            }

            double? slotLength = null;
            double? slotWidth = null;
            double? angle = null;
            if (fabricationCode is "l" or "s")
            {
                bool optionalFieldsValid =
                    TryReadOptionalNumber(row, optionalStart, options, diagnostics, dialects, featureId, out slotLength) &
                    TryReadOptionalNumber(row, optionalStart + 1, options, diagnostics, dialects, featureId, out slotWidth) &
                    TryReadOptionalNumber(row, optionalStart + 2, options, diagnostics, dialects, featureId, out angle);
                if (!optionalFieldsValid)
                {
                    AddUnresolved(
                        row,
                        featureId,
                        "DSTV-BO-MALFORMED-OPTIONAL-FIELD",
                        "A present BO slot/compound optional field is malformed or non-finite.",
                        diagnostics,
                        unresolved);
                    return;
                }

                if (row.Lexemes.Length > optionalStart + 3)
                {
                    AddUnresolved(
                        row,
                        featureId,
                        "DSTV-BO-EXTRA-FIELDS-NOT-YET-IMPLEMENTED",
                        "Additional BO fields are preserved but do not have a certified semantic mapping.",
                        diagnostics,
                        unresolved,
                        row.Lexemes[optionalStart + 3]);
                }
            }
            else if (row.Lexemes.Length > optionalStart)
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-BO-TRAILING-SEMANTICS-NOT-YET-IMPLEMENTED",
                    "Trailing BO fields without an explicit fabrication code are preserved but not inferred.",
                    diagnostics,
                    unresolved,
                    row.Lexemes[optionalStart]);
            }

            candidates.Add(new BoHoleCandidate(
                featureId,
                row,
                face,
                new LocalPoint2(x, y),
                diameter,
                depth,
                coordinateQualifier,
                fabricationCode,
                slotLength,
                slotWidth,
                angle));

            AddUnresolved(
                row,
                featureId,
                "DSTV-FACE-FRAME-NOT-YET-IMPLEMENTED",
                $"Face '{row.Lexemes[0].RawField}' is retained, but no profile-specific certified FaceFrame is available.",
                diagnostics,
                unresolved,
                row.Lexemes[0]);
        }

        private static void NormalizeContourRow(
            DstvSourceRow row,
            DstvParserOptions options,
            ref DstvFace activeFace,
            ImmutableArray<ContourSourceFeature>.Builder contours,
            ImmutableArray<DstvNotchInformation>.Builder notches,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            ImmutableArray<DstvDialectAttribution>.Builder dialects,
            ImmutableArray<UnresolvedSemanticOperation>.Builder unresolved)
        {
            string featureId = $"{row.BlockCode}-L{row.LineNumber}";
            DstvLexeme? notch = row.Lexemes.FirstOrDefault(lexeme => lexeme.Kind == DstvLexemeKind.NotchMarker || lexeme.Suffix?.ToLowerInvariant() is "w" or "t");
            if (notch is not null)
            {
                notches.Add(new DstvNotchInformation(row.BlockCode!, notch.Suffix ?? notch.RawField, row));
                AddUnresolved(row, featureId, "DSTV-RELIEF-BOUNDARY-REQUIRES-GEOMETRY",
                    "The notch instruction refers to the neighboring contour relief. Its display depends on the accepted boundary.",
                    diagnostics, unresolved, notch);
                return;
            }

            int offset = 0;
            DstvFace rowFace = activeFace;
            if (row.Lexemes.Length > 0 && DstvFaceParser.TryParse(row.Lexemes[0].RawField, out DstvFace parsedFace))
            {
                rowFace = parsedFace;
                activeFace = parsedFace;
                offset = 1;
            }

            if (!TryReadNumber(row, offset, options, diagnostics, dialects, featureId, "contour X", out double x) ||
                !TryReadNumber(row, offset + 1, options, diagnostics, dialects, featureId, "contour Y", out double y) ||
                !TryReadNumber(row, offset + 2, options, diagnostics, dialects, featureId, "contour radius", out double radius))
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-CONTOUR-MALFORMED",
                    "A contour row requires finite X, Y, and signed radius fields.",
                    diagnostics,
                    unresolved);
                return;
            }

            foreach (DstvLexeme lexeme in row.Lexemes
                         .Skip(offset)
                         .Take(3)
                         .Where(lexeme => lexeme.Suffix is not null))
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-CONTOUR-QUALIFIER-NOT-YET-IMPLEMENTED",
                    $"Contour qualifier '{lexeme.Suffix}' is preserved but has no certified normative mapping.",
                    diagnostics,
                    unresolved,
                    lexeme);
            }

            DstvLexeme[] preparationFields = row.Lexemes
                .Skip(offset + 3)
                .Take(4)
                .ToArray();
            EdgePreparationSource? primary = CreatePreparation(preparationFields, 0);
            EdgePreparationSource? secondary = CreatePreparation(preparationFields, 2);
            contours.Add(new ContourSourceFeature(
                featureId,
                row.BlockCode!,
                row.BlockCode == "AK" ? ContourBoundaryKind.Outer : ContourBoundaryKind.Inner,
                rowFace,
                new LocalPoint2(x, y),
                radius,
                Math.Abs(radius) <= options.DimensionToleranceMm
                    ? ContourEdgeIntent.LineToNext
                    : ContourEdgeIntent.ArcToNext,
                primary,
                secondary,
                row));

            AddUnresolved(
                row,
                featureId,
                "DSTV-CONTOUR-TOPOLOGY-NOT-YET-IMPLEMENTED",
                "The contour point and line/arc intent are retained, but exact ordered-loop topology has not yet been constructed.",
                diagnostics,
                unresolved);

            if (preparationFields.Any(field => field.NumericValue is null) ||
                preparationFields.Length is 1 or 3)
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-CONTOUR-PREPARATION-MALFORMED",
                    "Contour preparation values must be retained as complete signed Phi/Y pairs.",
                    diagnostics,
                    unresolved,
                    preparationFields.FirstOrDefault());
            }

            if (row.Lexemes.Length > offset + 7)
            {
                AddUnresolved(
                    row,
                    featureId,
                    "DSTV-CONTOUR-EXTRA-FIELDS-NOT-YET-IMPLEMENTED",
                    "Additional contour fields are preserved but lack a certified semantic mapping.",
                    diagnostics,
                    unresolved,
                    row.Lexemes[offset + 7]);
            }

            if (preparationFields.Any(field => field.NumericValue is double value &&
                                               Math.Abs(value) > options.DimensionToleranceMm))
            {
                string raw = string.Join(" ", preparationFields.Select(field => field.RawField));
                string normalized = string.Join(
                    ",",
                    preparationFields.Select(field => field.NumericValue?.ToString("R", CultureInfo.InvariantCulture) ?? "?"));
                var diagnostic = new Diagnostic(
                    "DSTV-CONTOUR-PREPARATION-NOT-YET-IMPLEMENTED",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.SemanticNormalization,
                    "Signed contour preparation fields are preserved but their normative side/depth topology is not yet implemented.",
                    "The contour remains preview-only and certified geometry/export are blocked.",
                    "Implement and certify the standard preparation diagrams before enabling this operation.",
                    new SourceSpan(
                        row.LineNumber,
                        preparationFields[0].SourceSpan.StartColumn,
                        row.LineNumber,
                        preparationFields[^1].SourceSpan.EndColumn),
                    featureId,
                    raw,
                    normalized);
                diagnostics.Add(diagnostic);
            }
        }

        private static EdgePreparationSource? CreatePreparation(
            IReadOnlyList<DstvLexeme> fields,
            int offset)
        {
            if (fields.Count <= offset + 1 ||
                fields[offset].NumericValue is not double phi ||
                fields[offset + 1].NumericValue is not double depth)
            {
                return null;
            }

            return new EdgePreparationSource(
                phi,
                depth,
                fields[offset].RawField,
                fields[offset + 1].RawField);
        }

        private static bool TryReadNumber(
            DstvSourceRow row,
            int index,
            DstvParserOptions options,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            ImmutableArray<DstvDialectAttribution>.Builder dialects,
            string featureId,
            string fieldName,
            out double value)
        {
            value = 0;
            if (index < 0 || index >= row.Lexemes.Length)
            {
                return false;
            }

            DstvLexeme lexeme = row.Lexemes[index];
            if (lexeme.NumericValue is double parsed && double.IsFinite(parsed))
            {
                value = parsed;
                return true;
            }

            if (options.Mode == ParserMode.PreviewBestEffort &&
                TryParseDecimalComma(lexeme.RawField, out double previewValue))
            {
                value = previewValue;
                var attribution = new DstvDialectAttribution(
                    DstvDialectNames.DecimalCommaPreview,
                    false,
                    $"Interpreted {fieldName} '{lexeme.RawField}' as invariant value {previewValue:R}.",
                    lexeme.SourceSpan);
                dialects.Add(attribution);
                diagnostics.Add(new Diagnostic(
                    "DSTV-DIALECT-DECIMAL-COMMA",
                    DiagnosticSeverity.Warning,
                    DiagnosticStage.SemanticNormalization,
                    attribution.Interpretation,
                    "The value is available for preview only; certified export remains blocked.",
                    "Re-export using the canonical period decimal separator.",
                    lexeme.SourceSpan,
                    featureId,
                    lexeme.RawField,
                    previewValue.ToString("R", CultureInfo.InvariantCulture)));
                return true;
            }

            return false;
        }

        private static bool TryReadOptionalNumber(
            DstvSourceRow row,
            int index,
            DstvParserOptions options,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            ImmutableArray<DstvDialectAttribution>.Builder dialects,
            string featureId,
            out double? value)
        {
            value = null;
            if (index >= row.Lexemes.Length)
            {
                return true;
            }

            if (TryReadNumber(row, index, options, diagnostics, dialects, featureId, $"optional field {index + 1}", out double parsed))
            {
                value = parsed;
                return true;
            }

            return false;
        }

        private static void ApplySeparatedFabricationDialect(
            DstvSourceRow row,
            DstvLexeme lexeme,
            DstvParserOptions options,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            ImmutableArray<DstvDialectAttribution>.Builder dialects,
            string featureId)
        {
            if (options.Mode == ParserMode.Strict)
            {
                diagnostics.Add(new Diagnostic(
                    "DSTV-DIALECT-SEPARATED-FABRICATION-CODE",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.SemanticNormalization,
                    "A separated BO fabrication code is noncanonical in strict parser mode.",
                    "The row remains preserved but certified geometry/export are blocked.",
                    "Attach the fabrication code to its canonical numeric field or use a reviewed compatibility mode.",
                    lexeme.SourceSpan,
                    featureId,
                    lexeme.RawField));
                return;
            }

            var attribution = new DstvDialectAttribution(
                DstvDialectNames.SeparatedFabricationCode,
                false,
                $"Associated separated fabrication code '{lexeme.RawField}' with the BO depth field.",
                lexeme.SourceSpan);
            dialects.Add(attribution);
            diagnostics.Add(new Diagnostic(
                "DSTV-DIALECT-SEPARATED-FABRICATION-CODE",
                DiagnosticSeverity.Warning,
                DiagnosticStage.SemanticNormalization,
                attribution.Interpretation,
                "The row is normalized for preview with explicit dialect attribution.",
                "Prefer the canonical attached fabrication-code representation.",
                lexeme.SourceSpan,
                featureId,
                row.RawText,
                $"depth-code={lexeme.RawField.ToLowerInvariant()}"));
        }

        private static bool TryParseDecimalComma(string rawField, out double value)
        {
            value = 0;
            if (rawField.Count(character => character == ',') != 1 || rawField.Contains('.'))
            {
                return false;
            }

            string normalized = rawField.Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   double.IsFinite(value);
        }

        private static void AddUnresolved(
            DstvSourceRow row,
            string featureId,
            string code,
            string message,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            ImmutableArray<UnresolvedSemanticOperation>.Builder unresolved,
            DstvLexeme? lexeme = null)
        {
            var diagnostic = new Diagnostic(
                code,
                DiagnosticSeverity.BlockingError,
                DiagnosticStage.SemanticNormalization,
                message,
                "The source operation is retained for inspection but certified geometry/export are blocked.",
                "Correct the row or implement and certify its normative semantic mapping.",
                lexeme?.SourceSpan ?? row.Span,
                featureId,
                lexeme?.RawField ?? row.RawText);
            diagnostics.Add(diagnostic);
            if (!unresolved.Any(operation =>
                    operation.SourceRow.LineNumber == row.LineNumber &&
                    operation.SemanticKind == (row.BlockCode ?? "UNKNOWN")))
            {
                unresolved.Add(new UnresolvedSemanticOperation(featureId, row.BlockCode ?? "UNKNOWN", row, diagnostic));
            }
        }

        private static SemanticCompleteness DetermineCompleteness(
            DstvSourceDocument document,
            IEnumerable<Diagnostic> diagnostics,
            IEnumerable<DstvDialectAttribution> dialects)
        {
            Diagnostic[] diagnosticArray = diagnostics.ToArray();
            if (document.Rows.Count(row => row.Kind == DstvSourceRowKind.Header) < 25 ||
                diagnosticArray.Any(diagnostic => diagnostic.Code is
                    "DSTV-SOURCE-DECODING-ERROR" or
                    "DSTV-HEADER-START-MARKER" or
                    "DSTV-HEADER-MALFORMED-NUMERIC" or
                    "DSTV-HEADER-NONPOSITIVE-REQUIRED-VALUE" or
                    "DSTV-BO-MALFORMED" or
                    "DSTV-BO-MALFORMED-NUMERIC" or
                    "DSTV-BO-MALFORMED-DEPTH" or
                    "DSTV-BO-MALFORMED-OPTIONAL-FIELD" or
                    "DSTV-BO-NONPOSITIVE-DIAMETER" or
                    "DSTV-BO-NEGATIVE-DEPTH" or
                    "DSTV-BO-INVALID-COMPOUND-ANGLE" or
                    "DSTV-CONTOUR-MALFORMED" or
                    "DSTV-CONTOUR-PREPARATION-MALFORMED"))
            {
                return SemanticCompleteness.Invalid;
            }

            DstvDialectAttribution[] dialectArray = dialects.ToArray();
            if (diagnosticArray.Any(diagnostic => diagnostic.IsBlocking) ||
                dialectArray.Any(dialect => !dialect.IsCertified))
            {
                return SemanticCompleteness.Incomplete;
            }

            return dialectArray.Length > 0 ||
                   diagnosticArray.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning)
                ? SemanticCompleteness.CompleteWithDialectWarnings
                : SemanticCompleteness.Complete;
        }

        private static DstvSourceRow? FindRow(DstvSourceDocument document, int? lineNumber)
        {
            return lineNumber.HasValue
                ? document.Rows.FirstOrDefault(row => row.LineNumber == lineNumber.Value)
                : null;
        }

        private static void ValidateDocumentEnvelope(
            DstvSourceDocument document,
            ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            DstvSourceRow[] headerRows = document.Rows
                .Where(row => row.Kind == DstvSourceRowKind.Header)
                .OrderBy(row => row.LineNumber)
                .ToArray();
            if (headerRows.Length == 0 ||
                !headerRows[0].RawText.Trim().Equals("ST", StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(new Diagnostic(
                    "DSTV-HEADER-START-MARKER",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Parsing,
                    "Header row 1 must contain the DSTV start marker 'ST'.",
                    "The document is invalid and certified geometry/export are blocked.",
                    "Correct or re-export the source with a canonical DSTV header.",
                    SourceSpan.AtLine(1),
                    rawValue: headerRows.FirstOrDefault()?.RawText));
            }

            int[] numericHeaderLines = [8, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22];
            foreach (int lineNumber in numericHeaderLines)
            {
                DstvSourceRow? row = headerRows.ElementAtOrDefault(lineNumber - 2);
                string raw = row?.RawText.Trim() ?? string.Empty;
                if (lineNumber == 11) raw = raw.Split(',')[0].Trim();
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ||
                    !double.IsFinite(value))
                {
                    diagnostics.Add(new Diagnostic(
                        "DSTV-HEADER-MALFORMED-NUMERIC",
                        DiagnosticSeverity.BlockingError,
                        DiagnosticStage.Parsing,
                        $"Header row {lineNumber} must contain a finite invariant-culture number.",
                        "Header semantics are invalid and certified geometry/export are blocked.",
                        "Correct the header value and use a period as the decimal separator.",
                        row?.Span ?? SourceSpan.AtLine(lineNumber),
                        rawValue: row?.RawText));
                    continue;
                }

                if (lineNumber is 8 or 11 && value <= 0)
                {
                    diagnostics.Add(new Diagnostic(
                        "DSTV-HEADER-NONPOSITIVE-REQUIRED-VALUE",
                        DiagnosticSeverity.BlockingError,
                        DiagnosticStage.SemanticNormalization,
                        $"Header row {lineNumber} must be positive.",
                        "Header semantics are invalid and certified geometry/export are blocked.",
                        "Correct the quantity/length value in the source header.",
                        row?.Span ?? SourceSpan.AtLine(lineNumber),
                        rawValue: row?.RawText,
                        normalizedValue: value.ToString("R", CultureInfo.InvariantCulture)));
                }
            }

            if (!document.Rows.Any(row => row.Kind == DstvSourceRowKind.EndMarker))
            {
                int lastLine = Math.Max(1, document.Rows.Length);
                diagnostics.Add(new Diagnostic(
                    "DSTV-END-MARKER-MISSING",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Parsing,
                    "The source does not contain a terminating EN row.",
                    "The document boundary is ambiguous and certified geometry/export are blocked.",
                    "Correct or re-export the source with a terminating EN marker.",
                    SourceSpan.AtLine(lastLine)));
            }
        }

        private static string GetUnsupportedBlockCode(string? blockCode)
        {
            return blockCode switch
            {
                "SC" => "DSTV-SC-NOT-YET-IMPLEMENTED",
                "SI" => "DSTV-MARKING-NOT-YET-IMPLEMENTED",
                "KO" or "PU" => "DSTV-CONTOUR-MARKING-NOT-YET-IMPLEMENTED",
                not null when blockCode.Length == 2 && blockCode[0] == 'E' =>
                    "DSTV-REFERENCE-PLANE-NOT-YET-IMPLEMENTED",
                not null when blockCode.Length == 2 && blockCode[0] is 'S' or 'K' or 'P' =>
                    "DSTV-PLANE-SCOPED-OPERATION-NOT-YET-IMPLEMENTED",
                _ => "DSTV-BLOCK-NOT-YET-IMPLEMENTED"
            };
        }
    }
}
