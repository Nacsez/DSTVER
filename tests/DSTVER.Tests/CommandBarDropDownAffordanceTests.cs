using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;
using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class CommandBarDropDownAffordanceTests
{
    [Theory]
    [InlineData(8, "Compact", IconDisplayMode.None)]
    [InlineData(18, "Compact", IconDisplayMode.None)]
    [InlineData(8, "Comfortable", IconDisplayMode.None)]
    [InlineData(18, "Comfortable", IconDisplayMode.None)]
    [InlineData(8, "Compact", IconDisplayMode.Small)]
    [InlineData(18, "Compact", IconDisplayMode.Small)]
    [InlineData(8, "Comfortable", IconDisplayMode.Small)]
    [InlineData(18, "Comfortable", IconDisplayMode.Small)]
    [InlineData(8, "Compact", IconDisplayMode.Large)]
    [InlineData(18, "Compact", IconDisplayMode.Large)]
    [InlineData(8, "Comfortable", IconDisplayMode.Large)]
    [InlineData(18, "Comfortable", IconDisplayMode.Large)]
    public void DropDownCaption_UsesMeasuredDownCaretWithoutBuiltInArrowOverlap(
        int fontSize,
        string density,
        IconDisplayMode iconMode)
    {
        var child = new UiCommand
        {
            Id = "view-face-front",
            Text = "Front",
            ShowInCommandBar = false,
            Execute = () => { }
        };
        var parent = new UiCommand
        {
            Id = "view-faces",
            Text = "Faces",
            AccessibleName = "Choose viewport face",
            Presentation = CommandPresentation.Primary,
            DropDownCommandIds = [child.Id],
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            FontSize = fontSize,
            UiDensity = density
        });
        using Font font = theme.CreateFont();
        using var bar = new ModernCommandBar { Font = font };

        bar.Render(
            [child, parent],
            command => command.Text,
            _ => { },
            _ => false,
            theme,
            iconMode);

        AntdUI.Button button = GetButton(bar, parent.Id);
        Size measuredCaption = TextRenderer.MeasureText(
            button.Text,
            button.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        Assert.Equal($"Faces {ModernCommandBar.DropDownCaret}", button.Text);
        Assert.EndsWith(ModernCommandBar.DropDownCaret, button.Text, StringComparison.Ordinal);
        Assert.False(button.ShowArrow);
        Assert.False(button.AutoEllipsis);
        Assert.Equal("Choose viewport face", button.AccessibleName);
        Assert.True(button.ClientSize.Width >= measuredCaption.Width + 24);
        if (iconMode == IconDisplayMode.None)
        {
            Assert.Null(button.Icon);
        }
    }

    [Fact]
    public void PlainCommands_DoNotGainDropDownDecoration()
    {
        var command = new UiCommand
        {
            Id = "reset-view",
            Text = "Reset View",
            Execute = () => { }
        };

        Assert.Equal("Reset View", ModernCommandBar.GetRibbonButtonText(command));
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
