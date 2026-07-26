using System.Drawing;

namespace DSTVER.Infrastructure.Settings
{
    public static class ThemeManager
    {
        public static ThemePalette GetPalette(AppSettings settings)
        {
            ThemeMode mode = ParseThemeMode(settings.ThemeMode);
            Color accent = TryParseHexColor(settings.AccentColor, out Color parsedAccent)
                ? parsedAccent
                : ColorTranslator.FromHtml("#0F6CBD");

            if (mode == ThemeMode.Dark)
            {
                return new ThemePalette
                {
                    Mode = mode,
                    Surface = ColorTranslator.FromHtml("#17191D"),
                    SurfaceAlt = ColorTranslator.FromHtml("#1F2329"),
                    Chrome = ColorTranslator.FromHtml("#20252C"),
                    Card = ColorTranslator.FromHtml("#272D35"),
                    InputSurface = ColorTranslator.FromHtml("#2B313A"),
                    TextPrimary = ColorTranslator.FromHtml("#EEF1F4"),
                    TextMuted = ColorTranslator.FromHtml("#AEB6C1"),
                    Accent = accent,
                    Border = ColorTranslator.FromHtml("#454C58"),
                    SoftBorder = ColorTranslator.FromHtml("#343943"),
                    Separator = ColorTranslator.FromHtml("#2B3038"),
                    Danger = ColorTranslator.FromHtml("#E05D5D"),
                    Success = ColorTranslator.FromHtml("#6CBF84"),
                    ViewportBackground = ColorTranslator.FromHtml("#101215")
                };
            }

            return new ThemePalette
            {
                Mode = mode,
                Surface = ColorTranslator.FromHtml("#F3F5F8"),
                SurfaceAlt = ColorTranslator.FromHtml("#FFFFFF"),
                Chrome = ColorTranslator.FromHtml("#EDF1F5"),
                Card = ColorTranslator.FromHtml("#FAFBFD"),
                InputSurface = ColorTranslator.FromHtml("#FFFFFF"),
                TextPrimary = ColorTranslator.FromHtml("#17181A"),
                TextMuted = ColorTranslator.FromHtml("#66707B"),
                Accent = accent,
                Border = ColorTranslator.FromHtml("#D5DBE3"),
                SoftBorder = ColorTranslator.FromHtml("#E5EAF0"),
                Separator = ColorTranslator.FromHtml("#D9E0E8"),
                Danger = ColorTranslator.FromHtml("#B33A3A"),
                Success = ColorTranslator.FromHtml("#2D7D46"),
                ViewportBackground = ColorTranslator.FromHtml("#D9E0E8")
            };
        }

        public static Color ResolveColor(ThemeColorToken token, ThemePalette palette)
        {
            return token switch
            {
                ThemeColorToken.Surface => palette.Surface,
                ThemeColorToken.SurfaceAlt => palette.SurfaceAlt,
                ThemeColorToken.Chrome => palette.Chrome,
                ThemeColorToken.Card => palette.Card,
                ThemeColorToken.InputSurface => palette.InputSurface,
                ThemeColorToken.TextPrimary => palette.TextPrimary,
                ThemeColorToken.TextMuted => palette.TextMuted,
                ThemeColorToken.Accent => palette.Accent,
                ThemeColorToken.Border => palette.Border,
                ThemeColorToken.SoftBorder => palette.SoftBorder,
                ThemeColorToken.Separator => palette.Separator,
                ThemeColorToken.Danger => palette.Danger,
                ThemeColorToken.Success => palette.Success,
                _ => palette.Surface
            };
        }

        public static ThemeMode ParseThemeMode(string? raw)
        {
            if (Enum.TryParse(raw, true, out ThemeMode mode))
            {
                return mode;
            }

            return ThemeMode.Light;
        }

        public static bool TryParseHexColor(string? hex, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            try
            {
                color = ColorTranslator.FromHtml(hex.Trim());
                return true;
            }
            catch
            {
                return false;
            }
        }

        // Legacy compatibility helper.
        public static Color GetBackgroundColor(string colorName)
        {
            return colorName switch
            {
                "Black" => Color.Black,
                "White" => Color.White,
                "LightGray" => Color.LightGray,
                "DarkGray" => Color.DarkGray,
                "LightBlue" => Color.LightBlue,
                _ => Color.LightGray
            };
        }
    }
}
