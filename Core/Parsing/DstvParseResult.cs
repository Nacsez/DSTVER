using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Semantics;

namespace DSTVER.Core.Parsing
{
    /// <summary>
    /// Full snapshot parse result. Part is the compatibility model; SourceDocument and SemanticPart
    /// retain lossless and typed manufacturing truth for migrated consumers.
    /// </summary>
    public sealed record DstvParseResult(
        DstvPartModel Part,
        DstvSourceDocument SourceDocument,
        ManufacturingPart SemanticPart,
        ImmutableArray<Diagnostic> Diagnostics,
        ImmutableArray<DstvDialectAttribution> DialectAttributions,
        DstvParserOptions Options);
}
