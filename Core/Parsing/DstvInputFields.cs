using System.Text.RegularExpressions;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Parsing;

internal static partial class DstvInputFields
{
    // DSTV 5: a letter can delimit two numeric fields. Only expand an entire
    // numeric word; text and malformed fields keep their original spelling.
    [GeneratedRegex(@"^[vouh]?(?:[+-]?(?:\d+(?:[.,]\d*)?|[.,]\d+)(?:[eE][+-]?\d+)?[a-z]?)+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CompactWord();
    [GeneratedRegex(@"^[vouh](?=[+\-.,\d])|[+-]?(?:\d+(?:[.,]\d*)?|[.,]\d+)(?:[eE][+-]?\d+)?[a-z]?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CompactField();

    internal static IEnumerable<(int Offset, string Value)> Fields(string word, bool expand)
    {
        if (expand && word.Any(char.IsLetter) && CompactWord().IsMatch(word))
        {
            foreach (Match match in CompactField().Matches(word)) yield return (match.Index, match.Value);
        }
        else yield return (0, word);
    }

    internal static bool IsComment(string line) => line.TrimStart().StartsWith("**", StringComparison.Ordinal);

    internal static int LegacyCommentLine(SourceSnapshot snapshot)
    {
        // Older producers put an unmarked comment after ST. The quantity and
        // profile positions distinguish this layout from a standard header.
        var rows = snapshot.LineIndex.Take(10).Select(r => snapshot.GetLineText(r.LineNumber)).ToArray();
        if (rows.Length < 10 || rows.Take(8).Any(IsComment)) return 0;
        static bool Profile(string raw) => raw.Trim().ToUpperInvariant() is "B" or "I" or "U" or "L" or "C" or "T" or "SO" or "RU" or "RO" or "M";
        if (Profile(rows[8])) return 0;
        return Profile(rows[9]) || int.TryParse(rows[7].Trim(), out _) && !int.TryParse(rows[6].Trim(), out _) ? 2 : 0;
    }

    internal static string[] HeaderValues(SourceSnapshot snapshot)
    {
        int legacy = LegacyCommentLine(snapshot);
        var values = new List<string>();
        var comments = new List<string>();
        for (int line = 1; line <= snapshot.LineIndex.Length && values.Count < 25; line++)
        {
            string raw = snapshot.GetLineText(line);
            if (line == legacy || IsComment(raw)) comments.Add(raw);
            else values.Add(raw);
        }
        if (values.Count > 0) values.Insert(1, string.Join(" ", comments));
        return values.ToArray();
    }

    internal static int HeaderEnd(SourceSnapshot snapshot)
    {
        int legacy = LegacyCommentLine(snapshot);
        int count = 0;
        for (int i = 1; i <= snapshot.LineIndex.Length; i++)
        {
            if (i == legacy || IsComment(snapshot.GetLineText(i))) continue;
            if (++count == 25) return i;
        }
        return snapshot.LineIndex.Length;
    }
}
