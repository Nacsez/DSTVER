namespace DSTVER.Infrastructure.Settings;

/// <summary>
/// Canonical persisted values for the screenshot file type.
/// </summary>
public static class ScreenshotExportSettings
{
    public const string Png = "PNG";
    public const string Jpeg = "JPEG";
    public const string Bitmap = "BMP";
    public const string DefaultFormat = Png;

    private static readonly string[] Formats = [Png, Jpeg, Bitmap];

    public static IReadOnlyList<string> FormatChoices => Formats;

    public static bool TryNormalizeFormat(string? value, out string normalized)
    {
        string candidate = value?.Trim() ?? string.Empty;
        if (candidate.Equals("JPG", StringComparison.OrdinalIgnoreCase))
        {
            normalized = Jpeg;
            return true;
        }

        return TryNormalizeChoice(candidate, Formats, out normalized);
    }

    public static bool TryGetFormatForExtension(
        string? extension,
        out string format)
    {
        string candidate = extension?.Trim() ?? string.Empty;
        if (candidate.Length > 0 && candidate[0] != '.')
        {
            candidate = "." + candidate;
        }

        switch (candidate.ToLowerInvariant())
        {
            case ".png":
                format = Png;
                return true;
            case ".jpg":
            case ".jpeg":
                format = Jpeg;
                return true;
            case ".bmp":
                format = Bitmap;
                return true;
            default:
                format = string.Empty;
                return false;
        }
    }

    private static bool TryNormalizeChoice(
        string candidate,
        IReadOnlyList<string> choices,
        out string normalized)
    {
        foreach (string choice in choices)
        {
            if (candidate.Equals(choice, StringComparison.OrdinalIgnoreCase))
            {
                normalized = choice;
                return true;
            }
        }

        normalized = string.Empty;
        return false;
    }
}
