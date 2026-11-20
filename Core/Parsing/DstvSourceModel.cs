using System.Collections.Immutable;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Parsing
{
    public enum DstvSourceRowKind
    {
        Header,
        BlockHeader,
        BlockData,
        EndMarker,
        Blank,
        Unexpected,
        Comment
    }

    public enum DstvLexemeKind
    {
        Number,
        NumberWithSuffix,
        FaceCode,
        BlockCode,
        FabricationCode,
        NotchMarker,
        Identifier,
        InvalidNumber,
        Text
    }

    public enum DstvNumericSign
    {
        None,
        Positive,
        Negative
    }

    public enum DstvSuffixRole
    {
        None,
        CoordinateQualifier,
        FabricationCode,
        Unresolved
    }

    /// <summary>
    /// A lossless whitespace-delimited source field. RawField and SourceSpan always identify
    /// the original text even when normalization is unsupported.
    /// </summary>
    public sealed record DstvLexeme(
        DstvLexemeKind Kind,
        string RawField,
        SourceSpan SourceSpan,
        double? NumericValue,
        string? RawNumericText,
        string? Suffix,
        DstvSuffixRole SuffixRole,
        string? CoordinateQualifier,
        string? FabricationCode,
        DstvNumericSign Sign);

    public sealed record DstvSourceRow(
        int LineNumber,
        string RawText,
        DstvSourceRowKind Kind,
        string? BlockCode,
        ImmutableArray<DstvLexeme> Lexemes,
        ImmutableArray<Diagnostic> Diagnostics)
    {
        public SourceSpan Span => new(LineNumber, 1, LineNumber, RawText.Length + 1);
    }

    public sealed record DstvSourceDocument(
        SourceSnapshot Snapshot,
        ImmutableArray<DstvSourceRow> Rows,
        ImmutableArray<Diagnostic> Diagnostics)
    {
        public string ContentHash => Snapshot.Sha256;
        public SourceEncodingMetadata Encoding => Snapshot.Encoding;
        public SourceNewlineMetadata Newlines => Snapshot.Newlines;
    }
}
