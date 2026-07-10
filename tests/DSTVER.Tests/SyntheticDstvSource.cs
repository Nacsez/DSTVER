using System.Text;
using DSTVER.Core.Domain;

namespace DSTVER.Tests;

internal static class SyntheticDstvSource
{
    public static SourceSnapshot Create(bool utf8Bom, params string[] bodyLines)
    {
        string[] header =
        [
            "ST",
            "synthetic parser regression",
            "ORDER-1",
            "DRAWING-1",
            "PHASE-1",
            "PIECE-1",
            "S355",
            "1",
            "PL10X100",
            "B",
            "1000.0",
            "10.0",
            "100.0",
            "10.0",
            "10.0",
            "0.0",
            "0.0",
            "0.0",
            "0.0",
            "0.0",
            "0.0",
            "0.0",
            "",
            "",
            "",
            ""
        ];

        string text = string.Join("\r\n", header.Concat(bodyLines));
        byte[] content = Encoding.UTF8.GetBytes(text);
        byte[] bytes = utf8Bom ? [.. Encoding.UTF8.GetPreamble(), .. content] : content;
        return SourceSnapshot.FromBytes("synthetic-parser.nc1", bytes);
    }
}
