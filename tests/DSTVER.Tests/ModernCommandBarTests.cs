using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;
using DSTVER.UI.Controls;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ModernCommandBarTests
{
    [Fact]
    public void RefreshStates_ReappliesForegroundWhenCommandBecomesEnabled()
    {
        bool available = false;
        var command = new UiCommand
        {
            Id = "remove-part",
            Text = "Remove Part",
            Group = "Inspect",
            Presentation = CommandPresentation.Contextual,
            CanExecute = () => available,
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Dark" });
        using var bar = new ModernCommandBar();

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme);
        AntdUI.Button button = GetButton(bar, command.Id);
        Assert.False(button.Enabled);
        Assert.Equal(theme.Palette.DisabledText, button.ForeColor);

        available = true;
        bar.RefreshStates();

        Assert.True(button.Enabled);
        Assert.Equal(theme.Palette.TextPrimary, button.ForeColor);
    }

    [Fact]
    public void RepeatedFontChangesRestoreTheOriginalButtonSize()
    {
        var command = new UiCommand
        {
            Id = "command-search",
            Text = "An intentionally long command caption",
            Group = "Inspect",
            Execute = () => { }
        };
        ThemeContext smallTheme = ThemeManager.GetContext(new AppSettings { FontSize = 8 });
        ThemeContext largeTheme = ThemeManager.GetContext(new AppSettings { FontSize = 18 });
        using Font smallFont = smallTheme.CreateFont();
        using Font largeFont = largeTheme.CreateFont();
        using var bar = new ModernCommandBar { Font = smallFont };

        bar.Render([command], item => item.Text, _ => { }, _ => false, smallTheme);
        AntdUI.Button button = GetButton(bar, command.Id);
        Size originalSize = button.Size;

        bar.Font = largeFont;
        bar.ApplyTheme(largeTheme);
        Assert.True(button.Width > originalSize.Width);

        bar.Font = smallFont;
        bar.ApplyTheme(smallTheme);
        Assert.Equal(originalSize, button.Size);

        bar.Font = largeFont;
        bar.ApplyTheme(largeTheme);
        bar.Font = smallFont;
        bar.ApplyTheme(smallTheme);
        Assert.Equal(originalSize, button.Size);
    }

    [Fact]
    public void RepeatedFontChangesShrinkTheOuterCommandStripAndLayoutRow()
    {
        using var strip = new Panel();
        var row = new RowStyle(SizeType.Absolute, 78f);

        MainForm.ApplyCommandStripHeight(strip, row, requestedHeight: 142);
        Assert.Equal(142, strip.Height);
        Assert.Equal(new Size(0, 142), strip.MinimumSize);
        Assert.Equal(142f, row.Height);

        MainForm.ApplyCommandStripHeight(strip, row, requestedHeight: 64);
        Assert.Equal(64, strip.Height);
        Assert.Equal(new Size(0, 64), strip.MinimumSize);
        Assert.Equal(SizeType.Absolute, row.SizeType);
        Assert.Equal(64f, row.Height);
    }

    [Fact]
    public void ButtonIconModeSwitchesBetweenFluentAndOriginalRasterArtwork()
    {
        var command = new UiCommand
        {
            Id = "open-file",
            Text = "Open Files",
            Group = "File",
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings());
        using var bar = new ModernCommandBar();

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme, "Simplified");
        AntdUI.Button simplified = GetButton(bar, command.Id);
        Assert.Null(simplified.Icon);
        Assert.False(string.IsNullOrWhiteSpace(simplified.IconSvg));

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme, "Full");
        AntdUI.Button full = GetButton(bar, command.Id);
        Assert.NotNull(full.Icon);
        Assert.Null(full.IconSvg);
    }

    private static AntdUI.Button GetButton(ModernCommandBar bar, string commandId)
    {
        FieldInfo field = typeof(ModernCommandBar).GetField(
            "buttons",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var buttons = (Dictionary<string, AntdUI.Button>)field.GetValue(bar)!;
        return buttons[commandId];
    }
}
