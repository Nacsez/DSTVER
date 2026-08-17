using Microsoft.Win32;
using System.Drawing;

namespace DSTVER.Infrastructure.Settings
{
    public static class ThemeManager
    {
        private const string DefaultAccent = "#007ACC";

        public static ThemeContext GetContext(AppSettings settings, Func<bool>? systemDarkMode = null)
        {
            ArgumentNullException.ThrowIfNull(settings);

            ThemeMode preference = ParseThemeMode(settings.ThemeMode);
            ThemeMode effectiveMode = ResolveEffectiveMode(preference, systemDarkMode);
            ThemePalette palette = GetPalette(settings, effectiveMode);
            return new ThemeContext(
                preference,
                effectiveMode,
                palette,
                UiStyler.IsCompact(settings),
                "Segoe UI",
                settings.FontSize);
        }

        public static ThemePalette GetPalette(AppSettings settings)
        {
            ThemeMode preference = ParseThemeMode(settings.ThemeMode);
            return GetPalette(settings, ResolveEffectiveMode(preference));
        }

        public static ThemePalette GetPalette(AppSettings settings, ThemeMode effectiveMode)
        {
            if (SystemInformation.HighContrast)
            {
                return GetHighContrastPalette(effectiveMode);
            }

            Color accentSeed = TryParseHexColor(settings.AccentColor, out Color parsedAccent)
                ? parsedAccent
                : ColorTranslator.FromHtml(DefaultAccent);
            Color accent = EnsureAccentContrast(
                accentSeed,
                effectiveMode == ThemeMode.Dark
                    ? ColorTranslator.FromHtml("#181818")
                    : Color.White,
                minimumContrast: 3d);

            if (effectiveMode == ThemeMode.Dark)
            {
                Color surface = ColorTranslator.FromHtml("#181818");
                Color surfaceAlt = ColorTranslator.FromHtml("#1F1F1F");
                Color chrome = ColorTranslator.FromHtml("#252526");
                Color card = ColorTranslator.FromHtml("#252526");
                Color input = ColorTranslator.FromHtml("#2D2D30");
                Color border = ColorTranslator.FromHtml("#3C3C3C");
                Color text = ColorTranslator.FromHtml("#F1F1F1");
                Color muted = ColorTranslator.FromHtml("#A6A6A6");
                Color success = ColorTranslator.FromHtml("#6CCB8E");
                Color warning = ColorTranslator.FromHtml("#E5B85C");
                Color danger = ColorTranslator.FromHtml("#F07178");
                Color viewportBackground = ViewportBackgroundSettings.Resolve(
                    settings.ViewportBackground,
                    ColorTranslator.FromHtml("#101215"));

                return new ThemePalette
                {
                    Mode = ThemeMode.Dark,
                    Surface = surface,
                    SurfaceAlt = surfaceAlt,
                    Chrome = chrome,
                    Card = card,
                    InputSurface = input,
                    TextPrimary = text,
                    TextMuted = muted,
                    Accent = accent,
                    Border = border,
                    SoftBorder = ColorTranslator.FromHtml("#333337"),
                    Separator = ColorTranslator.FromHtml("#2B2B2D"),
                    Danger = danger,
                    Success = success,
                    Warning = warning,
                    Hover = BlendColors(input, accent, 0.14d),
                    Pressed = BlendColors(input, accent, 0.24d),
                    Selection = BlendColors(surfaceAlt, accent, 0.34d),
                    Focus = accent,
                    DisabledText = ColorTranslator.FromHtml("#737373"),
                    SuccessBackground = BlendColors(surface, success, 0.18d),
                    WarningBackground = BlendColors(surface, warning, 0.18d),
                    DangerBackground = BlendColors(surface, danger, 0.18d),
                    ViewportBackground = viewportBackground
                };
            }

            Color lightSurface = ColorTranslator.FromHtml("#F3F3F3");
            Color lightSurfaceAlt = Color.White;
            Color lightChrome = ColorTranslator.FromHtml("#F3F3F3");
            Color lightInput = Color.White;
            Color lightBorder = ColorTranslator.FromHtml("#D0D0D0");
            Color lightText = ColorTranslator.FromHtml("#1F1F1F");
            Color lightMuted = ColorTranslator.FromHtml("#616161");
            Color lightSuccess = ColorTranslator.FromHtml("#217346");
            Color lightWarning = ColorTranslator.FromHtml("#8A6100");
            Color lightDanger = ColorTranslator.FromHtml("#C42B1C");
            Color lightViewportBackground = ViewportBackgroundSettings.Resolve(
                settings.ViewportBackground,
                ColorTranslator.FromHtml("#D9E0E8"));

            return new ThemePalette
            {
                Mode = ThemeMode.Light,
                Surface = lightSurface,
                SurfaceAlt = lightSurfaceAlt,
                Chrome = lightChrome,
                Card = lightSurfaceAlt,
                InputSurface = lightInput,
                TextPrimary = lightText,
                TextMuted = lightMuted,
                Accent = accent,
                Border = lightBorder,
                SoftBorder = ColorTranslator.FromHtml("#E1E1E1"),
                Separator = ColorTranslator.FromHtml("#DDDDDD"),
                Danger = lightDanger,
                Success = lightSuccess,
                Warning = lightWarning,
                Hover = BlendColors(lightInput, accent, 0.08d),
                Pressed = BlendColors(lightInput, accent, 0.16d),
                Selection = BlendColors(lightSurfaceAlt, accent, 0.16d),
                Focus = accent,
                DisabledText = ColorTranslator.FromHtml("#9A9A9A"),
                SuccessBackground = BlendColors(lightSurfaceAlt, lightSuccess, 0.1d),
                WarningBackground = BlendColors(lightSurfaceAlt, lightWarning, 0.1d),
                DangerBackground = BlendColors(lightSurfaceAlt, lightDanger, 0.1d),
                ViewportBackground = lightViewportBackground
            };
        }

        private static ThemePalette GetHighContrastPalette(ThemeMode effectiveMode)
        {
            Color surface = SystemColors.Window;
            Color chrome = SystemColors.Control;
            Color text = SystemColors.WindowText;
            Color muted = SystemColors.GrayText;
            Color accent = SystemColors.Highlight;
            return new ThemePalette
            {
                Mode = effectiveMode,
                Surface = surface,
                SurfaceAlt = surface,
                Chrome = chrome,
                Card = surface,
                InputSurface = surface,
                TextPrimary = text,
                TextMuted = muted,
                Accent = accent,
                Border = SystemColors.WindowFrame,
                SoftBorder = SystemColors.ControlDark,
                Separator = SystemColors.ControlDark,
                Danger = text,
                Success = text,
                Warning = text,
                Hover = SystemColors.HotTrack,
                Pressed = accent,
                Selection = accent,
                Focus = accent,
                DisabledText = muted,
                SuccessBackground = surface,
                WarningBackground = surface,
                DangerBackground = surface,
                ViewportBackground = surface,
                BaseSpacing = 8,
                RowHeight = 30,
                CompactRowHeight = 24
            };
        }

        public static ThemeMode ResolveEffectiveMode(
            ThemeMode preference,
            Func<bool>? systemDarkMode = null)
        {
            if (SystemInformation.HighContrast)
            {
                return IsDark(SystemColors.Window) ? ThemeMode.Dark : ThemeMode.Light;
            }

            if (preference != ThemeMode.System)
            {
                return preference;
            }

            return (systemDarkMode ?? IsSystemDarkMode)()
                ? ThemeMode.Dark
                : ThemeMode.Light;
        }

        public static bool IsSystemDarkMode()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                object? value = key?.GetValue("AppsUseLightTheme");
                return value is int intValue && intValue == 0;
            }
            catch
            {
                return false;
            }
        }

        public static void ConfigureAntdUi(ThemeContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            ThemePalette palette = context.Palette;
            Color primaryText = GetReadableTextColor(palette.Accent);
            Color primaryHover = CreateInteractiveBackground(
                palette.Accent,
                primaryText,
                0.10d);
            Color primaryActive = CreateInteractiveBackground(
                palette.Accent,
                primaryText,
                0.18d);

            AntdUI.Config.Animation = false;
            AntdUI.Config.Mode = context.EffectiveMode == ThemeMode.Dark
                ? AntdUI.TMode.Dark
                : AntdUI.TMode.Light;
            AntdUI.Config.Theme()
                .Light(palette.Surface, palette.TextPrimary)
                .Dark(palette.Surface, palette.TextPrimary)
                .Header(palette.Chrome, palette.Chrome);

            AntdUI.Style.Clear();
            SetAntdColor(AntdUI.Colour.Primary, palette.Accent);
            SetAntdColor(AntdUI.Colour.PrimaryColor, primaryText);
            // Primary buttons retain their accent identity on hover/press. Reusing the
            // quiet, surface-level Hover token here can put the accent's white caption
            // on a light surface (or its black caption on a dark one), effectively
            // making the label disappear for otherwise valid custom accents.
            SetAntdColor(AntdUI.Colour.PrimaryHover, primaryHover);
            SetAntdColor(AntdUI.Colour.PrimaryActive, primaryActive);
            SetAntdColor(AntdUI.Colour.PrimaryBg, palette.Selection);
            SetAntdColor(AntdUI.Colour.PrimaryBgHover, palette.Hover);
            SetAntdColor(AntdUI.Colour.PrimaryBorder, palette.Focus);
            SetAntdColor(AntdUI.Colour.PrimaryBorderHover, palette.Focus);
            // AntdUI's outlined Default button uses this separate token family and
            // does not fall back through Text/BgContainer while painting. Supplying
            // it explicitly keeps unwrapped popup buttons aligned with the same
            // light/dark contract as DSTVER-owned controls.
            SetAntdColor(AntdUI.Colour.DefaultColor, palette.TextPrimary);
            SetAntdColor(AntdUI.Colour.DefaultBg, palette.Card);
            SetAntdColor(AntdUI.Colour.DefaultBorder, palette.Border);
            SetAntdColor(AntdUI.Colour.TextBase, palette.TextPrimary);
            SetAntdColor(AntdUI.Colour.Text, palette.TextPrimary);
            SetAntdColor(AntdUI.Colour.TextSecondary, palette.TextMuted);
            SetAntdColor(AntdUI.Colour.TextTertiary, palette.DisabledText);
            SetAntdColor(
                AntdUI.Colour.TextQuaternary,
                UiStyler.EnsureTextContrast(
                    palette.DisabledText,
                    palette.Card,
                    UiStyler.MinimumDisabledButtonTextContrast));
            SetAntdColor(AntdUI.Colour.BgBase, palette.Surface);
            SetAntdColor(AntdUI.Colour.BgLayout, palette.Surface);
            SetAntdColor(AntdUI.Colour.BgContainer, palette.Card);
            SetAntdColor(AntdUI.Colour.BgElevated, palette.InputSurface);
            SetAntdColor(AntdUI.Colour.BorderColor, palette.Border);
            SetAntdColor(AntdUI.Colour.BorderColorDisable, palette.SoftBorder);
            SetAntdColor(AntdUI.Colour.Split, palette.Separator);
            SetAntdColor(AntdUI.Colour.HoverBg, palette.Hover);
            SetAntdColor(AntdUI.Colour.Success, palette.Success);
            SetAntdColor(AntdUI.Colour.SuccessColor, GetReadableTextColor(palette.Success));
            SetAntdColor(
                AntdUI.Colour.SuccessHover,
                CreateInteractiveBackground(
                    palette.Success,
                    GetReadableTextColor(palette.Success),
                    0.10d));
            SetAntdColor(
                AntdUI.Colour.SuccessActive,
                CreateInteractiveBackground(
                    palette.Success,
                    GetReadableTextColor(palette.Success),
                    0.18d));
            SetAntdColor(AntdUI.Colour.SuccessBg, palette.SuccessBackground);
            SetAntdColor(AntdUI.Colour.Warning, palette.Warning);
            SetAntdColor(AntdUI.Colour.WarningColor, GetReadableTextColor(palette.Warning));
            SetAntdColor(
                AntdUI.Colour.WarningHover,
                CreateInteractiveBackground(
                    palette.Warning,
                    GetReadableTextColor(palette.Warning),
                    0.10d));
            SetAntdColor(
                AntdUI.Colour.WarningActive,
                CreateInteractiveBackground(
                    palette.Warning,
                    GetReadableTextColor(palette.Warning),
                    0.18d));
            SetAntdColor(AntdUI.Colour.WarningBg, palette.WarningBackground);
            SetAntdColor(AntdUI.Colour.Error, palette.Danger);
            SetAntdColor(AntdUI.Colour.ErrorColor, GetReadableTextColor(palette.Danger));
            SetAntdColor(
                AntdUI.Colour.ErrorHover,
                CreateInteractiveBackground(
                    palette.Danger,
                    GetReadableTextColor(palette.Danger),
                    0.10d));
            SetAntdColor(
                AntdUI.Colour.ErrorActive,
                CreateInteractiveBackground(
                    palette.Danger,
                    GetReadableTextColor(palette.Danger),
                    0.18d));
            SetAntdColor(AntdUI.Colour.ErrorBg, palette.DangerBackground);
        }

        private static void SetAntdColor(AntdUI.Colour token, Color color) =>
            AntdUI.Style.Set(token, color);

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
                ThemeColorToken.Warning => palette.Warning,
                ThemeColorToken.Hover => palette.Hover,
                ThemeColorToken.Pressed => palette.Pressed,
                ThemeColorToken.Selection => palette.Selection,
                ThemeColorToken.Focus => palette.Focus,
                ThemeColorToken.DisabledText => palette.DisabledText,
                _ => palette.Surface
            };
        }

        public static ThemeMode ParseThemeMode(string? raw)
        {
            if (Enum.TryParse(raw, true, out ThemeMode mode))
            {
                return mode;
            }

            return ThemeMode.System;
        }

        public static bool TryParseHexColor(string? hex, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            string value = hex.Trim();
            if (value.Length != 7 || value[0] != '#' ||
                !int.TryParse(value.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out _))
            {
                return false;
            }

            color = ColorTranslator.FromHtml(value);
            return true;
        }

        public static Color EnsureAccentContrast(Color accent, Color background, double minimumContrast)
        {
            if (GetContrastRatio(accent, background) >= minimumContrast)
            {
                return accent;
            }

            bool lighten = GetRelativeLuminance(background) < 0.5d;
            Color candidate = accent;
            Color target = lighten ? Color.White : Color.Black;
            for (int step = 1; step <= 20; step++)
            {
                candidate = BlendColors(accent, target, step / 20d);
                if (GetContrastRatio(candidate, background) >= minimumContrast)
                {
                    return candidate;
                }
            }

            return target;
        }

        public static double GetContrastRatio(Color first, Color second)
        {
            double light = Math.Max(GetRelativeLuminance(first), GetRelativeLuminance(second));
            double dark = Math.Min(GetRelativeLuminance(first), GetRelativeLuminance(second));
            return (light + 0.05d) / (dark + 0.05d);
        }

        public static Color BlendColors(Color baseColor, Color mixColor, double mixAmount)
        {
            double amount = Math.Clamp(mixAmount, 0d, 1d);
            return Color.FromArgb(
                (int)Math.Round(baseColor.A + ((mixColor.A - baseColor.A) * amount)),
                (int)Math.Round(baseColor.R + ((mixColor.R - baseColor.R) * amount)),
                (int)Math.Round(baseColor.G + ((mixColor.G - baseColor.G) * amount)),
                (int)Math.Round(baseColor.B + ((mixColor.B - baseColor.B) * amount)));
        }

        public static Color GetReadableTextColor(Color background) =>
            GetContrastRatio(Color.White, background) >= 4.5d ? Color.White : Color.Black;

        /// <summary>
        /// Produces a hover/pressed background that moves farther away from the
        /// foreground luminance. The same caption color therefore remains readable
        /// throughout an interaction instead of crossing from an accent onto the
        /// opposite light/dark surface.
        /// </summary>
        public static Color CreateInteractiveBackground(
            Color background,
            Color foreground,
            double intensity)
        {
            Color contrastTarget = GetRelativeLuminance(foreground) >=
                GetRelativeLuminance(background)
                ? Color.Black
                : Color.White;
            return BlendColors(background, contrastTarget, intensity);
        }

        private static double GetRelativeLuminance(Color color)
        {
            static double Linearize(byte component)
            {
                double channel = component / 255d;
                return channel <= 0.03928d
                    ? channel / 12.92d
                    : Math.Pow((channel + 0.055d) / 1.055d, 2.4d);
            }

            return (0.2126d * Linearize(color.R)) +
                (0.7152d * Linearize(color.G)) +
                (0.0722d * Linearize(color.B));
        }

        private static bool IsDark(Color color) => GetRelativeLuminance(color) < 0.5d;

        // Legacy compatibility helper.
        public static Color GetBackgroundColor(string colorName) =>
            ViewportBackgroundSettings.Resolve(colorName, Color.LightGray);
    }
}
