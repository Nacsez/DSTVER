namespace DSTVER.Infrastructure.Settings
{
    public static class ViewportBackgroundSettings
    {
        public const string Default = "Theme";

        public static IReadOnlyList<string> Choices { get; } =
        [
            Default,
            "Black",
            "White",
            "Light Gray",
            "Dark Gray",
            "Light Blue",
            "Dark Blue"
        ];

        public static bool TryNormalize(string? value, out string normalized)
        {
            string compact = (value ?? string.Empty)
                .Trim()
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToUpperInvariant();
            normalized = compact switch
            {
                "THEME" or "DEFAULT" or "SYSTEM" => Default,
                "BLACK" => "Black",
                "WHITE" => "White",
                "LIGHTGRAY" or "LIGHTGREY" => "Light Gray",
                "DARKGRAY" or "DARKGREY" => "Dark Gray",
                "LIGHTBLUE" or "BLUE" => "Light Blue",
                "DARKBLUE" => "Dark Blue",
                _ => Default
            };
            return compact is
                "THEME" or "DEFAULT" or "SYSTEM" or
                "BLACK" or "WHITE" or
                "LIGHTGRAY" or "LIGHTGREY" or
                "DARKGRAY" or "DARKGREY" or
                "LIGHTBLUE" or "BLUE" or "DARKBLUE";
        }

        public static string MigrateLegacy(string? legacyBackgroundColor)
        {
            if (!TryNormalize(legacyBackgroundColor, out string normalized))
            {
                return Default;
            }

            // LightGray was the old implicit default and should not override a modern theme.
            return string.Equals(normalized, "Light Gray", StringComparison.Ordinal)
                ? Default
                : normalized;
        }

        public static Color Resolve(string? value, Color themeDefault)
        {
            TryNormalize(value, out string normalized);
            return normalized switch
            {
                "Black" => Color.Black,
                "White" => Color.White,
                "Light Gray" => Color.LightGray,
                "Dark Gray" => Color.DarkGray,
                "Light Blue" => Color.LightBlue,
                "Dark Blue" => Color.FromArgb(30, 64, 96),
                _ => themeDefault
            };
        }
    }
}
