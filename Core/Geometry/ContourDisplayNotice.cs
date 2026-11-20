using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Geometry;

// Only physical display omissions belong here. Certification and nominal preview
// disclosures remain available separately from the Workspace Parts status.
internal sealed record ContourDisplayNotice(string Code, string Message, SourceSpan? Span, bool Partial)
{
    internal static IEnumerable<ContourDisplayNotice> Read(DstvSourceDocument source, GeometryBuildResult geometry)
    {
        foreach (var warning in geometry.BuildWarnings.DistinctBy(w => (w.Code, w.LineNumber, w.Message)))
        {
            bool partial = warning.Code is "ROUND-PREPARATION-OMITTED" or "AK-PREPARATION-PREVIEW-APPROXIMATION"
                or "IK-PREPARATION-PREVIEW-APPROXIMATION" or "CONTOUR-ARC";
            if (!partial && warning.Code is not ("CONTOUR-UNRESOLVED" or "CONTOUR-WALL-UNRESOLVED" or "CONTOUR-INVALID"
                or "CONTOUR-OUTSIDE-MATERIAL" or "ROUND-CONTOUR-DISPLAY" or "BO-WALL-UNRESOLVED" or "SECTION-STOCK-UNAVAILABLE" or "PLANE-CUT" or "SC" or "CUT-REMOVED-BORE"))
                continue;

            int first = warning.LineNumber - 1, last = first;
            SourceSpan? span = null;
            if (first >= 0 && first < source.Rows.Length)
            {
                var row = source.Rows[first];
                if ((row.BlockCode is "AK" or "IK" && warning.Code != "CONTOUR-ARC") ||
                    (row.BlockCode == "PR" && warning.Code == "SECTION-STOCK-UNAVAILABLE") ||
                    (row.Kind == DstvSourceRowKind.BlockHeader && row.BlockCode is { Length: 2 } && char.IsDigit(row.BlockCode[1])))
                {
                    while (first > 0 && source.Rows[first].Kind != DstvSourceRowKind.BlockHeader) first--;
                    while (last + 1 < source.Rows.Length && source.Rows[last + 1].Kind is not
                        (DstvSourceRowKind.BlockHeader or DstvSourceRowKind.EndMarker)) last++;
                    while (last > first && (source.Rows[last].Kind == DstvSourceRowKind.Blank ||
                        source.Rows[last].RawText.TrimStart().StartsWith("**", StringComparison.Ordinal))) last--;
                }
                else if (warning.Code == "CONTOUR-ARC")
                {
                    // A radius is stored on the outgoing row. Selecting the following
                    // coordinate highlights the arriving segment rendered as a chord.
                    for (int i = first + 1; i < source.Rows.Length && source.Rows[i].Kind is not
                        (DstvSourceRowKind.BlockHeader or DstvSourceRowKind.EndMarker); i++)
                    {
                        if (source.Rows[i].Kind != DstvSourceRowKind.BlockData || source.Rows[i].RawText.TrimStart().StartsWith("**", StringComparison.Ordinal)) continue;
                        last = i;
                        break;
                    }
                }
                span = new SourceSpan(first + 1, 1, last + 1, source.Rows[last].RawText.Length + 1);
            }
            // A contour can be rejected later in the same build. An earlier bevel
            // warning must never claim that its nominal footprint survived.
            if (partial && span != null && !geometry.OperationAccounting.IsEmpty &&
                !geometry.OperationAccounting.Any(record => record.Status is OperationAccountingStatus.Applied or OperationAccountingStatus.PreviewApplied &&
                    record.SourceSpans.Any(row => row.StartLine <= span.EndLine && row.EndLine >= span.StartLine))) continue;
            yield return new(warning.Code, warning.Message, span, partial);
        }
    }
}
