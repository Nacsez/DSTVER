using System.Globalization;
using System.Text.RegularExpressions;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Geometry;

/// <summary>Resolve an older generic R only when the designation and dimensions identify one stock family.</summary>
internal static partial class RoundProfileDesignation
{
    [GeneratedRegex(@"^\s*(?<family>ROUND\s+TUBE|CIRCULAR\s+HOLLOW\s+SECTION|CHS|PIPE|TUBE|RO|SOLID\s+ROUND(?:\s+BAR)?|ROUND\s+BAR|SOLID|BAR|RU)\s*(?:(?:Ø|⌀|DIA\s*)?\s*(?<diameter>\d+(?:[.,]\d+)?)\s*(?:[x×*]\s*(?<wall>\d+(?:[.,]\d+)?))?\s*(?:MM)?)?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MetricDesignation();

    internal static string Resolve(Headerizer h)
    {
        string code = h.StCodeProfile?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code != "R") return code;
        var match = MetricDesignation().Match(h.StProfile ?? "");
        if (!match.Success || !float.IsFinite(h.NbLength) || h.NbLength <= 0 ||
            !float.IsFinite(h.NbProfileHeight) || h.NbProfileHeight <= 0 ||
            !float.IsFinite(h.NbFlangeWidth) || h.NbFlangeWidth < 0 ||
            (h.NbFlangeWidth > 0 && !Near(h.NbFlangeWidth, h.NbProfileHeight)) ||
            !Matches("diameter", h.NbProfileHeight))
            return "R";
        string kind = Regex.Replace(match.Groups["family"].Value.Trim().ToUpperInvariant(), @"\s+", " ");
        bool hollow = kind is "ROUND TUBE" or "CIRCULAR HOLLOW SECTION" or "CHS" or "PIPE" or "TUBE" or "RO";
        float first = h.NbFlangeThickness, second = h.NbWebThickness;
        if (!float.IsFinite(first) || !float.IsFinite(second) || first < 0 || second < 0)
            return "R";
        float wall = first > 0 ? first : second;
        if (hollow)
            return wall > 0 && wall < h.NbProfileHeight / 2 &&
                (first <= 0 || second <= 0 || Near(first, second)) && Matches("wall", wall) ? "RO" : "R";
        // A generic solid declaration must not also describe an empty bore. Some producers
        // repeat the diameter or radius in the unused thickness fields for round bars.
        bool SolidDimension(float dimension) => dimension == 0 ||
            Near(dimension, h.NbProfileHeight / 2) || Near(dimension, h.NbProfileHeight);
        return !match.Groups["wall"].Success && SolidDimension(first) && SolidDimension(second) ? "RU" : "R";

        bool Matches(string group, float value) => !match.Groups[group].Success ||
            (double.TryParse(match.Groups[group].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var named) && Near(named, value));
        static bool Near(double a, double b) => Math.Abs(a - b) <= .011;
    }
}
