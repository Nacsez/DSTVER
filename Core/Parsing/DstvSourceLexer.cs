using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Parsing
{
    public static class DstvSourceLexer
    {
        private static readonly Regex BlockCodeRegex = new(
            @"^[A-Z][A-Z0-9]$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex NumericFieldRegex = new(
            @"^(?<number>[+-]?(?:(?:\d+(?:\.\d*)?)|(?:\.\d+))(?:[eE][+-]?\d+)?)(?<suffix>[A-Za-z]+)?$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex NumericLikeRegex = new(
            @"^[+-]?(?:\d|\.|,|nan|infinity)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        public static DstvSourceDocument Lex(SourceSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);

            var rows = ImmutableArray.CreateBuilder<DstvSourceRow>(snapshot.LineIndex.Length);
            var documentDiagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
            string? activeBlock = null;

            if (snapshot.Encoding.HadDecodingErrors)
            {
                documentDiagnostics.Add(new Diagnostic(
                    "DSTV-SOURCE-DECODING-ERROR",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Source,
                    "The source contained invalid byte sequences for its declared byte-order-mark encoding.",
                    "Semantic interpretation is invalid; certified geometry and export are blocked.",
                    "Correct or re-export the file using a valid supported text encoding.",
                    SourceSpan.AtLine(1)));
            }
            else if (snapshot.Encoding.Detection == SourceEncodingDetection.Latin1Fallback)
            {
                documentDiagnostics.Add(new Diagnostic(
                    "DSTV-SOURCE-LATIN1-FALLBACK",
                    DiagnosticSeverity.Warning,
                    DiagnosticStage.Source,
                    "The source is not valid UTF-8 and was decoded with the deterministic Latin-1 fallback.",
                    "Source text is preserved, but producer encoding should be verified.",
                    "Re-export as UTF-8 or a byte-order-mark Unicode encoding when possible.",
                    SourceSpan.AtLine(1)));
            }

            int legacyComment = DstvInputFields.LegacyCommentLine(snapshot);
            int headerEnd = DstvInputFields.HeaderEnd(snapshot);
            foreach (SourceLineInfo lineInfo in snapshot.LineIndex)
            {
                string rawText = snapshot.GetLineText(lineInfo.LineNumber);
                string trimmed = rawText.Trim();
                DstvSourceRowKind rowKind;
                string? rowBlock;

                if (lineInfo.LineNumber == legacyComment || DstvInputFields.IsComment(rawText))
                {
                    rowKind = DstvSourceRowKind.Comment;
                    rowBlock = activeBlock;
                }
                else if (lineInfo.LineNumber <= headerEnd)
                {
                    rowKind = DstvSourceRowKind.Header;
                    rowBlock = "HEADER";
                }
                else if (trimmed.Length == 0)
                {
                    rowKind = DstvSourceRowKind.Blank;
                    rowBlock = activeBlock;
                }
                else if (trimmed.Equals("EN", StringComparison.OrdinalIgnoreCase))
                {
                    rowKind = DstvSourceRowKind.EndMarker;
                    rowBlock = "EN";
                    activeBlock = null;
                }
                else if (BlockCodeRegex.IsMatch(trimmed))
                {
                    activeBlock = trimmed.ToUpperInvariant();
                    rowKind = DstvSourceRowKind.BlockHeader;
                    rowBlock = activeBlock;
                }
                else if (activeBlock is not null)
                {
                    rowKind = DstvSourceRowKind.BlockData;
                    rowBlock = activeBlock;
                }
                else
                {
                    rowKind = DstvSourceRowKind.Unexpected;
                    rowBlock = null;
                }

                ImmutableArray<DstvLexeme> lexemes = LexRow(rawText, lineInfo.LineNumber, rowKind, rowBlock);
                var rowDiagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
                if (rowKind == DstvSourceRowKind.Unexpected)
                {
                    var diagnostic = new Diagnostic(
                        "DSTV-SOURCE-ROW-OUTSIDE-BLOCK",
                        DiagnosticSeverity.BlockingError,
                        DiagnosticStage.Parsing,
                        "A non-empty source row occurs outside a recognized matrix block.",
                        "The row cannot be assigned semantic ownership; certified geometry and export are blocked.",
                        "Correct the matrix block header or remove the stray row.",
                        new SourceSpan(lineInfo.LineNumber, 1, lineInfo.LineNumber, rawText.Length + 1),
                        rawValue: rawText);
                    rowDiagnostics.Add(diagnostic);
                    documentDiagnostics.Add(diagnostic);
                }

                rows.Add(new DstvSourceRow(
                    lineInfo.LineNumber,
                    rawText,
                    rowKind,
                    rowBlock,
                    lexemes,
                    rowDiagnostics.ToImmutable()));
            }

            return new DstvSourceDocument(snapshot, rows.ToImmutable(), documentDiagnostics.ToImmutable());
        }

        private static ImmutableArray<DstvLexeme> LexRow(
            string rawText,
            int lineNumber,
            DstvSourceRowKind rowKind,
            string? blockCode)
        {
            var lexemes = ImmutableArray.CreateBuilder<DstvLexeme>();
            int index = 0;
            while (index < rawText.Length)
            {
                while (index < rawText.Length && char.IsWhiteSpace(rawText[index]))
                {
                    index++;
                }

                if (index >= rawText.Length)
                {
                    break;
                }

                int start = index;
                while (index < rawText.Length && !char.IsWhiteSpace(rawText[index]))
                {
                    index++;
                }

                string rawField = rawText[start..index];
                bool expand = rowKind == DstvSourceRowKind.BlockData &&
                    !(blockCode?.StartsWith("S") == true && blockCode != "SC" && lexemes.Count >= (blockCode == "SI" ? 5 : 4));
                foreach (var field in DstvInputFields.Fields(rawField, expand))
                {
                    int column = start + field.Offset + 1;
                    // Letters may be separated from either neighboring numeric field.
                    // Preserve the full physical span, including the intervening whitespace.
                    int offset = lexemes.Count>0 && lexemes[0].Kind == DstvLexemeKind.FaceCode ? 1 : 0;
                    int position = lexemes.Count-1-offset;
                    string letter = field.Value.ToLowerInvariant();
                    bool bore = blockCode == "BO" || blockCode is { Length:2 } && blockCode[0]=='B' && char.IsDigit(blockCode[1]);
                    bool coordinateRow = bore || blockCode is "AK" or "IK" or "KO" or "PU" or "SI" ||
                        blockCode is { Length:2 } && char.IsDigit(blockCode[1]) && "AIKPS".Contains(blockCode[0]);
                    if (expand && coordinateRow && lexemes.Count>0 && lexemes[^1].Kind==DstvLexemeKind.Number &&
                        (position==0 && letter is "o" or "s" or "u" || position==1 &&
                            (bore && letter is "g" or "l" or "m" or "s" || !bore && letter is "w" or "t")))
                    {
                        var number=lexemes[^1];
                        var span=new SourceSpan(lineNumber,number.SourceSpan.StartColumn,lineNumber,column+1);
                        lexemes[^1]=Classify(number.RawField+letter,span,rowKind,blockCode,lexemes.Count-1)
                            with {RawField=rawText[(span.StartColumn-1)..(span.EndColumn-1)]};
                        continue;
                    }
                    lexemes.Add(Classify(field.Value, new SourceSpan(lineNumber, column, lineNumber, column + field.Value.Length),
                        rowKind, blockCode, lexemes.Count));
                }
            }

            return lexemes.ToImmutable();
        }

        private static DstvLexeme Classify(
            string rawField,
            SourceSpan span,
            DstvSourceRowKind rowKind,
            string? blockCode,
            int fieldIndex)
        {
            Match numeric = NumericFieldRegex.Match(rawField);
            if (numeric.Success)
            {
                string rawNumeric = numeric.Groups["number"].Value;
                string? suffix = numeric.Groups["suffix"].Success
                    ? numeric.Groups["suffix"].Value
                    : null;
                bool parsed = double.TryParse(
                    rawNumeric,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double numericValue) && double.IsFinite(numericValue);
                if (!parsed)
                {
                    return InvalidNumber(rawField, span);
                }

                DstvNumericSign sign = rawNumeric.StartsWith("-", StringComparison.Ordinal)
                    ? DstvNumericSign.Negative
                    : rawNumeric.StartsWith("+", StringComparison.Ordinal)
                        ? DstvNumericSign.Positive
                        : DstvNumericSign.None;
                (DstvSuffixRole role, string? qualifier, string? fabricationCode) = ClassifySuffix(suffix, blockCode, fieldIndex);
                return new DstvLexeme(
                    suffix is null ? DstvLexemeKind.Number : DstvLexemeKind.NumberWithSuffix,
                    rawField,
                    span,
                    numericValue,
                    rawNumeric,
                    suffix,
                    role,
                    qualifier,
                    fabricationCode,
                    sign);
            }

            if (NumericLikeRegex.IsMatch(rawField))
            {
                return InvalidNumber(rawField, span);
            }

            string normalized = rawField.ToLowerInvariant();
            DstvLexemeKind kind;
            if (rowKind == DstvSourceRowKind.BlockHeader || rowKind == DstvSourceRowKind.EndMarker)
            {
                kind = DstvLexemeKind.BlockCode;
            }
            else if (fieldIndex == 0 && normalized is "v" or "o" or "u" or "h")
            {
                kind = DstvLexemeKind.FaceCode;
            }
            else if (blockCode == "BO" && normalized is ("l" or "s"))
            {
                kind = DstvLexemeKind.FabricationCode;
            }
            else if (blockCode is ("AK" or "IK") && normalized is ("t" or "w"))
            {
                kind = DstvLexemeKind.NotchMarker;
            }
            else
            {
                kind = rawField.All(char.IsLetterOrDigit)
                    ? DstvLexemeKind.Identifier
                    : DstvLexemeKind.Text;
            }

            return new DstvLexeme(
                kind,
                rawField,
                span,
                null,
                null,
                null,
                DstvSuffixRole.None,
                null,
                kind == DstvLexemeKind.FabricationCode ? normalized : null,
                DstvNumericSign.None);
        }

        private static (DstvSuffixRole, string?, string?) ClassifySuffix(string? suffix, string? blockCode, int fieldIndex)
        {
            if (suffix is null)
            {
                return (DstvSuffixRole.None, null, null);
            }

            string normalized = suffix.ToLowerInvariant();
            if (blockCode == "BO" && fieldIndex == 1 && normalized is "s" or "o" or "u")
            {
                return (DstvSuffixRole.CoordinateQualifier, suffix, null);
            }

            if (normalized is "l" or "s")
            {
                return (DstvSuffixRole.FabricationCode, null, normalized);
            }

            if (normalized.All(char.IsLetter))
            {
                return (DstvSuffixRole.CoordinateQualifier, suffix, null);
            }

            return (DstvSuffixRole.Unresolved, null, null);
        }

        private static DstvLexeme InvalidNumber(string rawField, SourceSpan span)
        {
            return new DstvLexeme(
                DstvLexemeKind.InvalidNumber,
                rawField,
                span,
                null,
                null,
                null,
                DstvSuffixRole.None,
                null,
                null,
                rawField.StartsWith("-", StringComparison.Ordinal)
                    ? DstvNumericSign.Negative
                    : rawField.StartsWith("+", StringComparison.Ordinal)
                        ? DstvNumericSign.Positive
                        : DstvNumericSign.None);
        }
    }
}
