using System.Drawing;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class ThemeManagerTests
{
    [Fact]
    public void AppSettings_DefaultsToSystemThemeAndVsCodeAccent()
    {
        var settings = new AppSettings();

        Assert.Equal("System", settings.ThemeMode);
        Assert.Equal("#007ACC", settings.AccentColor);
        Assert.Equal(ViewportBackgroundSettings.Default, settings.ViewportBackground);
    }

    [Theory]
    [InlineData(false, ThemeMode.Light)]
    [InlineData(true, ThemeMode.Dark)]
    public void SystemPreferenceResolvesFromOperatingSystem(bool systemDark, ThemeMode expected)
    {
        if (SystemInformation.HighContrast) return;

        Assert.Equal(expected, ThemeManager.ResolveEffectiveMode(ThemeMode.System, () => systemDark));
    }

    [Theory]
    [InlineData(ThemeMode.Light, true)]
    [InlineData(ThemeMode.Dark, false)]
    public void ExplicitPreferenceIgnoresOperatingSystemTheme(ThemeMode preference, bool systemDark)
    {
        if (SystemInformation.HighContrast) return;

        Assert.Equal(preference, ThemeManager.ResolveEffectiveMode(preference, () => systemDark));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    public void InvalidThemeFallsBackToSystem(string? raw)
    {
        Assert.Equal(ThemeMode.System, ThemeManager.ParseThemeMode(raw));
    }

    [Fact]
    public void DarkPaletteUsesNeutralCadHierarchyAndAccessibleSemanticColors()
    {
        if (SystemInformation.HighContrast) return;
        var settings = new AppSettings { ThemeMode = "Dark", AccentColor = "#000001" };

        ThemePalette palette = ThemeManager.GetPalette(settings, ThemeMode.Dark);

        Assert.Equal(ColorTranslator.FromHtml("#3C3C3C"), palette.Border);
        Assert.True(ThemeManager.GetContrastRatio(palette.TextPrimary, palette.Surface) >= 4.5d);
        Assert.True(ThemeManager.GetContrastRatio(palette.TextMuted, palette.Surface) >= 4.5d);
        Assert.True(ThemeManager.GetContrastRatio(palette.Accent, palette.Surface) >= 3d);
        Assert.NotEqual(palette.Accent, palette.Hover);
        Assert.NotEqual(palette.Hover, palette.Pressed);
        Assert.NotEqual(palette.Surface, palette.Selection);
    }

    [Theory]
    [InlineData("#FFFFFF")]
    [InlineData("#000000")]
    [InlineData("#007ACC")]
    [InlineData("#F5C400")]
    public void ReadableAccentTextMeetsWcagAa(string background)
    {
        Color color = ColorTranslator.FromHtml(background);
        Color text = ThemeManager.GetReadableTextColor(color);

        Assert.True(ThemeManager.GetContrastRatio(text, color) >= 4.5d);
    }

    [Theory]
    [InlineData("#007ACC", true)]
    [InlineData("#abcdef", true)]
    [InlineData("007ACC", false)]
    [InlineData("#12345", false)]
    [InlineData("#GGGGGG", false)]
    public void AccentParserAcceptsOnlySixDigitHex(string raw, bool expected)
    {
        Assert.Equal(expected, ThemeManager.TryParseHexColor(raw, out _));
    }

    [Theory]
    [InlineData("Light Blue", 173, 216, 230)]
    [InlineData("DarkBlue", 30, 64, 96)]
    [InlineData("Black", 0, 0, 0)]
    public void ExplicitViewportBackgroundOverridesThemeDefault(
        string selection,
        int red,
        int green,
        int blue)
    {
        if (SystemInformation.HighContrast) return;
        var settings = new AppSettings
        {
            ThemeMode = "Dark",
            ViewportBackground = selection
        };

        ThemePalette palette = ThemeManager.GetPalette(settings, ThemeMode.Dark);

        Assert.Equal(Color.FromArgb(red, green, blue).ToArgb(), palette.ViewportBackground.ToArgb());
        Assert.Equal(ThemeMode.Dark, palette.Mode);
    }

    [Theory]
    [InlineData("LightBlue", "Light Blue")]
    [InlineData("Dark Grey", "Dark Gray")]
    [InlineData("default", "Theme")]
    public void ViewportBackgroundNamesNormalizeLegacySpellings(string raw, string expected)
    {
        Assert.True(ViewportBackgroundSettings.TryNormalize(raw, out string normalized));
        Assert.Equal(expected, normalized);
    }
}
