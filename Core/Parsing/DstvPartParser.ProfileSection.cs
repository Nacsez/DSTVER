using System.Globalization;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Parsing;

public static partial class DstvPartParser
{
    // DSTV §19 uses signed rings of (Y, Z, radius) for the cross-section of an SO member.
    private static void ParseProfileSection(int start, List<(int lineNumber, string line)> rows,
        List<DstvContourBlock> sections, List<DstvParseWarning> warnings)
    {
        var rings = new List<DstvContourBlock>();
        DstvContourBlock? active = null;
        bool Number(string field, out double value) =>
            double.TryParse(field.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
        foreach (var (line, raw) in rows)
        {
            if (raw.TrimStart().StartsWith("**", StringComparison.Ordinal)) continue;
            var tokens = SplitTokens(raw);
            if (tokens.Length != 4 || tokens[0] is not ("+" or "-") ||
                !Number(tokens[1], out var y) || !Number(tokens[2], out var z) || !Number(tokens[3], out var radius) ||
                (active != null && active.Code != tokens[0]))
            {
                Invalid(line);
                return;
            }
            active ??= new DstvContourBlock { Code = tokens[0], StartLine = line };
            active.Points.Add(new DstvContourPoint { X = y, Y = z, Radius = radius, LineNumber = line });
            if (active.Points.Count < 4 || Math.Abs(y - active.Points[0].X) > 1e-5 ||
                Math.Abs(z - active.Points[0].Y) > 1e-5) continue;
            rings.Add(active);
            active = null;
        }
        if (active != null || rings.Count == 0) Invalid(active?.StartLine ?? start);
        else sections.AddRange(rings);

        void Invalid(int line) => warnings.Add(new DstvParseWarning
        {
            Code = "PR-INVALID",
            LineNumber = line,
            Message = "Custom section requires closed signed PR rings with finite Y, Z and radius fields."
        });
    }
}
