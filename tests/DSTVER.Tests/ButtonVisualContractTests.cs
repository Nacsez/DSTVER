using System.Drawing;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class ButtonVisualContractTests
{
    [Theory]
    [InlineData(8f, 96, false)]
    [InlineData(8f, 144, true)]
    [InlineData(8f, 192, false)]
    [InlineData(18f, 96, true)]
    [InlineData(18f, 144, false)]
    [InlineData(18f, 192, true)]
    public void MeasuredButtonBoxContainsCaptionAcrossSupportedFontDpiAndDensity(
        float fontSize,
        int dpi,
        bool compact)
    {
        using var font = new Font("Segoe UI", fontSize);
        const string caption = "Reload and Reprocess";

        Size measured = TextRenderer.MeasureText(
            caption,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine |
            TextFormatFlags.NoPadding |
            TextFormatFlags.NoPrefix);
        Size result = UiStyler.CalculateButtonMinimumSize(
            caption,
            font,
            dpi,
            compact ? 24 : 32,
            compact ? 10 : 14,
            compact ? 80 : 88,
            compact ? 34 : 38);

        int horizontalPadding = (int)Math.Ceiling((compact ? 24 : 32) * dpi / 96d);
        int verticalPadding = (int)Math.Ceiling((compact ? 10 : 14) * dpi / 96d);
        Assert.True(result.Width >= measured.Width + horizontalPadding);
        Assert.True(result.Height >= measured.Height + verticalPadding);
    }

    [Theory]
    [InlineData("Light", "#000000", UiButtonEmphasis.Neutral, true)]
    [InlineData("Light", "#000000", UiButtonEmphasis.Primary, true)]
    [InlineData("Light", "#FFFFFF", UiButtonEmphasis.Primary, false)]
    [InlineData("Light", "#FF00FF", UiButtonEmphasis.Danger, true)]
    [InlineData("Dark", "#FFFFFF", UiButtonEmphasis.Neutral, true)]
    [InlineData("Dark", "#FFFFFF", UiButtonEmphasis.Primary, true)]
    [InlineData("Dark", "#000000", UiButtonEmphasis.Primary, false)]
    [InlineData("Dark", "#00FF00", UiButtonEmphasis.Danger, true)]
    public void AntdButtonStatesKeepCaptionsContrastingForThemeAccentAndEnabledState(
        string themeMode,
        string accent,
        UiButtonEmphasis emphasis,
        bool enabled)
    {
        ThemePalette palette = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = themeMode,
            AccentColor = accent
        }).Palette;
        using var button = new AntdUI.Button
        {
            Text = "Clear all",
            Enabled = enabled
        };

        UiStyler.ApplyAntdButtonTheme(button, palette, emphasis);

        double minimum = enabled
            ? UiStyler.MinimumButtonTextContrast
            : UiStyler.MinimumDisabledButtonTextContrast;
        AssertButtonStateContrast(button, emphasis, minimum);

        button.Enabled = !enabled;
        double toggledMinimum = button.Enabled
            ? UiStyler.MinimumButtonTextContrast
            : UiStyler.MinimumDisabledButtonTextContrast;
        AssertButtonStateContrast(button, emphasis, toggledMinimum);
    }

    [Theory]
    [InlineData("#101010", "#FFFFFF")]
    [InlineData("#F5F5F5", "#000000")]
    [InlineData("#007ACC", "#FFFFFF")]
    public void AccentInteractionStatesMoveAwayFromCaptionLuminance(
        string backgroundHtml,
        string foregroundHtml)
    {
        Color background = ColorTranslator.FromHtml(backgroundHtml);
        Color foreground = ColorTranslator.FromHtml(foregroundHtml);
        Color hover = ThemeManager.CreateInteractiveBackground(background, foreground, 0.10d);
        Color active = ThemeManager.CreateInteractiveBackground(background, foreground, 0.18d);
        double normalContrast = ThemeManager.GetContrastRatio(foreground, background);

        Assert.True(ThemeManager.GetContrastRatio(foreground, hover) >= normalContrast);
        Assert.True(ThemeManager.GetContrastRatio(foreground, active) >=
            ThemeManager.GetContrastRatio(foreground, hover));
    }

    [Fact]
    public void WorkspaceHeaderButtonsUseTheSharedInteractiveStateContract()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.WorkspacePartView.cs"));

        Assert.True(
            source.Split("UiStyler.ApplyAntdButtonTheme", StringSplitOptions.None).Length - 1 >= 2);
        Assert.DoesNotContain("button.ForeHover =", source, StringComparison.Ordinal);
        Assert.Contains("UiButtonEmphasis.Danger", source, StringComparison.Ordinal);
    }

    private static void AssertButtonStateContrast(
        AntdUI.Button button,
        UiButtonEmphasis emphasis,
        double minimum)
    {
        Color normalBackground = button.BackColor.GetValueOrDefault();
        Assert.True(ThemeManager.GetContrastRatio(
            button.ForeColor.GetValueOrDefault(),
            normalBackground) >= minimum);

        if (emphasis == UiButtonEmphasis.Neutral)
        {
            // AntdUI 2.4.3's outlined Default branch paints BackHover and
            // BackActive as the text/border colors over DefaultBack. ForeHover is
            // ignored in that branch, so test the colors the user actually sees.
            Assert.Equal(AntdUI.TTypeMini.Default, button.Type);
            Assert.True(button.BorderWidth > 0f);
            Color outlinedSurface = button.DefaultBack.GetValueOrDefault(normalBackground);
            Assert.True(ThemeManager.GetContrastRatio(
                button.BackHover.GetValueOrDefault(),
                outlinedSurface) >= minimum);
            Assert.True(ThemeManager.GetContrastRatio(
                button.BackActive.GetValueOrDefault(),
                outlinedSurface) >= minimum);
            return;
        }

        Assert.True(ThemeManager.GetContrastRatio(
            button.ForeHover.GetValueOrDefault(),
            button.BackHover.GetValueOrDefault()) >= minimum);
        Assert.True(ThemeManager.GetContrastRatio(
            button.ForeActive.GetValueOrDefault(),
            button.BackActive.GetValueOrDefault()) >= minimum);
    }
}
