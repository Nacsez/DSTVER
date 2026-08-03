using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;
using DSTVER.UI.Controls;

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

        bar.Render(
            [command],
            item => item.Text,
            _ => { },
            _ => false,
            theme,
            IconDisplayMode.Large);
        AntdUI.Button button = GetButton(bar, command.Id);
        Assert.False(button.Enabled);
        Assert.Equal(theme.Palette.DisabledText, button.ForeColor);

        available = true;
        bar.RefreshStates();

        Assert.True(button.Enabled);
        Assert.Equal(theme.Palette.TextPrimary, button.ForeColor);
    }

    [Theory]
    [InlineData(IconDisplayMode.None)]
    [InlineData(IconDisplayMode.Small)]
    [InlineData(IconDisplayMode.Large)]
    public void Render_UsesPreferredPngAtConfiguredTextRelativeSize(IconDisplayMode mode)
    {
        var command = new UiCommand
        {
            Id = "open-file",
            Text = "Open Files",
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Light" });
        using var bar = new ModernCommandBar();

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme, mode);

        AntdUI.Button button = GetButton(bar, command.Id);
        int textHeight = TextRenderer.MeasureText(
            "Ag",
            button.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int expectedSize = IconDisplaySettings.CalculatePixelSize(mode, textHeight);
        Assert.Null(button.IconSvg);
        if (mode == IconDisplayMode.None)
        {
            Assert.Null(button.Icon);
            Assert.Equal(Size.Empty, button.IconSize);
        }
        else
        {
            Assert.NotNull(button.Icon);
            Assert.Equal(new Size(expectedSize, expectedSize), button.IconSize);
        }
    }

    [Fact]
    public void Render_LargeModeKeepsApprovedPngAndTextOnlyCommandsAtUniformHeight()
    {
        UiCommand[] commands =
        [
            new UiCommand
            {
                Id = "open-file",
                Text = "Open Files",
                Group = "File",
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "reload-reprocess",
                Text = "Reload and Reprocess",
                Group = "File",
                Execute = () => { }
            }
        ];
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Light",
            FontSize = 18
        });
        using Font font = theme.CreateFont();
        using var bar = new ModernCommandBar { Font = font };

        bar.Render(commands, item => item.Text, _ => { }, _ => false, theme, IconDisplayMode.Large);

        AntdUI.Button iconButton = GetButton(bar, "open-file");
        AntdUI.Button textOnlyButton = GetButton(bar, "reload-reprocess");
        int textHeight = TextRenderer.MeasureText(
            "Ag",
            iconButton.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int iconSlot = IconDisplaySettings.CalculatePixelSize(IconDisplayMode.Large, textHeight);
        Assert.NotNull(iconButton.Icon);
        Assert.Null(textOnlyButton.Icon);
        Assert.Equal(iconButton.Height, textOnlyButton.Height);
        Assert.True(iconButton.Height >= textHeight + iconSlot);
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
