using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class LosslessLexerTests
{
    [Fact]
    public void Lex_PreservesBomRawRowsSuffixesSignsAndOneBasedColumns()
    {
        const string boRow = "  v  +12.500u   -4.25  20.0  0.00l  40 20 +90";
        SourceSnapshot snapshot = SyntheticDstvSource.Create(true, "BO", boRow, "EN");

        DstvSourceDocument document = DstvSourceLexer.Lex(snapshot);
        DstvSourceRow row = Assert.Single(document.Rows, candidate =>
            candidate.Kind == DstvSourceRowKind.BlockData && candidate.BlockCode == "BO");

        Assert.Same(snapshot, document.Snapshot);
        Assert.Equal(snapshot.Sha256, document.ContentHash);
        Assert.True(document.Encoding.HasByteOrderMark);
        Assert.Equal(SourceNewlineStyle.CrLf, document.Newlines.Style);
        Assert.Equal(boRow, row.RawText);

        DstvLexeme face = row.Lexemes[0];
        DstvLexeme x = row.Lexemes[1];
        DstvLexeme y = row.Lexemes[2];
        DstvLexeme depth = row.Lexemes[4];
        Assert.Equal(DstvLexemeKind.FaceCode, face.Kind);
        Assert.Equal("+12.500u", x.RawField);
        Assert.Equal("+12.500", x.RawNumericText);
        Assert.Equal(12.5, x.NumericValue);
        Assert.Equal("u", x.Suffix);
        Assert.Equal("u", x.CoordinateQualifier);
        Assert.Equal(DstvSuffixRole.CoordinateQualifier, x.SuffixRole);
        Assert.Equal(DstvNumericSign.Positive, x.Sign);
        Assert.Equal(DstvNumericSign.Negative, y.Sign);
        Assert.Equal("l", depth.FabricationCode);
        Assert.Equal(DstvSuffixRole.FabricationCode, depth.SuffixRole);

        int xStart = boRow.IndexOf("+12.500u", StringComparison.Ordinal);
        Assert.Equal(
            new SourceSpan(row.LineNumber, xStart + 1, row.LineNumber, xStart + x.RawField.Length + 1),
            x.SourceSpan);
        Assert.Equal(boRow.Substring(x.SourceSpan.StartColumn - 1, x.RawField.Length), x.RawField);
    }

    [Fact]
    public void BoreAxisReferenceAndCountersinkCodeArePositionDependent()
    {
        var doc = DstvSourceLexer.Lex(SyntheticDstvSource.Create(false, "BO", "v 76.20s 19.05s 12.70 3.00", "EN"));
        var fields = doc.Rows.Single(r => r.Kind == DstvSourceRowKind.BlockData).Lexemes;
        Assert.Equal("s", fields[1].CoordinateQualifier);
        Assert.Equal("s", fields[2].FabricationCode);
    }

    [Fact]
    public void Lex_ClassifiesMalformedNumericWithoutDiscardingRawField()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(false, "BO", "v NaN 20 Infinity 0", "EN");

        DstvSourceRow row = Assert.Single(
            DstvSourceLexer.Lex(snapshot).Rows,
            candidate => candidate.Kind == DstvSourceRowKind.BlockData);

        Assert.Equal(DstvLexemeKind.InvalidNumber, row.Lexemes[1].Kind);
        Assert.Equal("NaN", row.Lexemes[1].RawField);
        Assert.Null(row.Lexemes[1].NumericValue);
        Assert.Equal(DstvLexemeKind.InvalidNumber, row.Lexemes[3].Kind);
        Assert.Equal("Infinity", row.Lexemes[3].RawField);
    }

    [Fact]
    public void Lex_RetainsNotchMarkerAsTypedSourceRowMetadata()
    {
        SourceSnapshot snapshot = SyntheticDstvSource.Create(
            false,
            "AK",
            "v 0 0 0",
            "t 12.5 4.0",
            "100 0 0",
            "0 100 0",
            "EN");

        DstvSourceRow notch = Assert.Single(
            DstvSourceLexer.Lex(snapshot).Rows,
            row => row.Lexemes.Any(lexeme => lexeme.Kind == DstvLexemeKind.NotchMarker));

        Assert.Equal("AK", notch.BlockCode);
        Assert.Equal("t", notch.Lexemes[0].RawField);
        Assert.Equal(notch.RawText, snapshot.GetLineText(notch.LineNumber));
    }
}
