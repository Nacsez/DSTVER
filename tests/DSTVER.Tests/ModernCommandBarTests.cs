using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Branding;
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
            Assert.Null(button.IconHover);
            Assert.Null(button.ToggleIcon);
            Assert.Null(button.ToggleIconHover);
            Assert.Equal(Size.Empty, button.IconSize);
        }
        else
        {
            Assert.NotNull(button.Icon);
            Assert.Same(button.Icon, button.IconHover);
            Assert.Same(button.Icon, button.ToggleIcon);
            Assert.Same(button.Icon, button.ToggleIconHover);
            Assert.Equal(new Size(expectedSize, expectedSize), button.IconSize);
        }
    }

    [Theory]
    [InlineData(IconDisplayMode.Small, 9f)]
    [InlineData(IconDisplayMode.Small, 18f)]
    [InlineData(IconDisplayMode.Large, 9f)]
    [InlineData(IconDisplayMode.Large, 18f)]
    public void Render_CentersTopIconAndTextAsOneContentBlock(
        IconDisplayMode mode,
        float fontSize)
    {
        var command = new UiCommand
        {
            Id = "open-file",
            Text = "Open Files",
            Presentation = CommandPresentation.Primary,
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Dark" });
        using var font = new Font("Segoe UI", fontSize);
        using var bar = new ModernCommandBar { Font = font };

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme, mode);

        AntdUI.Button button = GetButton(bar, command.Id);
        int textHeight = TextRenderer.MeasureText(
            "Ag",
            button.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int measuredTextHeight = TextRenderer.MeasureText(
            command.Text,
            button.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int reservedIconHeight = (int)(textHeight * button.IconRatio);
        int expectedIconHeight = IconDisplaySettings.CalculatePixelSize(mode, textHeight);
        int gap = (int)(textHeight * button.IconGap);
        int contentHeight = measuredTextHeight + reservedIconHeight + gap;
        int availableHeight = button.ClientSize.Height - button.Padding.Vertical;
        int topInset = (availableHeight - contentHeight) / 2;
        int bottomInset = availableHeight - contentHeight - topInset;

        Assert.Equal(AntdUI.TAlignMini.Top, button.IconPosition);
        Assert.False(button.TextCenterHasIcon);
        Assert.InRange(Math.Abs(reservedIconHeight - expectedIconHeight), 0, 1);
        Assert.True(topInset > 0);
        Assert.InRange(Math.Abs(topInset - bottomInset), 0, 1);
    }

    [Theory]
    [InlineData("toggle-overlays")]
    [InlineData("reload-reprocess")]
    public void RefreshStates_KeepsRasterIconAcrossToggleAndEnabledChanges(string commandId)
    {
        bool enabled = false;
        bool toggled = false;
        var command = new UiCommand
        {
            Id = commandId,
            Text = commandId == "toggle-overlays" ? "Overlays" : "Reprocess",
            CanExecute = () => enabled,
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Dark" });
        using var bar = new ModernCommandBar();

        bar.Render(
            [command],
            item => item.Text,
            _ => { },
            _ => toggled,
            theme,
            IconDisplayMode.Large);
        AntdUI.Button button = GetButton(bar, command.Id);
        Image icon = Assert.IsAssignableFrom<Image>(button.Icon);
        Assert.False(button.Enabled);
        Assert.False(button.Toggle);
        AssertStableStateImages(button, icon);

        enabled = true;
        toggled = true;
        bar.RefreshStates();

        Assert.True(button.Enabled);
        Assert.True(button.Toggle);
        AssertStableStateImages(button, icon);

        toggled = false;
        bar.RefreshStates();

        Assert.False(button.Toggle);
        AssertStableStateImages(button, icon);
    }

    [Fact]
    public void RefreshStates_UpdatesLiveTooltipForRibbonAndOverflowCopies()
    {
        bool toggled = false;
        var command = new UiCommand
        {
            Id = "toggle-overlays",
            Text = "Overlays",
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Dark" });
        using var bar = new ModernCommandBar();

        bar.Render(
            [command],
            _ => $"Contour overlays: {(toggled ? "on" : "off")}",
            _ => { },
            _ => toggled,
            theme,
            IconDisplayMode.Large);

        MethodInfo addOverflowItem = typeof(ModernCommandBar).GetMethod(
            "AddOverflowItem",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        addOverflowItem.Invoke(bar, [command]);
        ContextMenuStrip overflow = GetPrivateField<ContextMenuStrip>(bar, "overflowMenu");
        ToolStripItem overflowItem = Assert.Single(overflow.Items.Cast<ToolStripItem>());
        Assert.Equal("Contour overlays: off", overflowItem.ToolTipText);

        toggled = true;
        bar.RefreshStates();

        Assert.True(((ToolStripMenuItem)overflowItem).Checked);
        Assert.Equal("Contour overlays: on", overflowItem.ToolTipText);
    }

    [Fact]
    public void Reprocess_UsesReviewedResetRefreshPngFallback()
    {
        ThemePalette palette = ThemeManager.GetContext(
            new AppSettings { ThemeMode = "Light" }).Palette;

        Image refreshIcon = Assert.IsAssignableFrom<Image>(
            BrandIconProvider.GetCommandIcon("reset-view", palette));
        Image reprocessIcon = Assert.IsAssignableFrom<Image>(
            BrandIconProvider.GetCommandIcon("reload-reprocess", palette));

        Assert.Same(refreshIcon, reprocessIcon);
    }

    [Fact]
    public void Render_LargeModeKeepsApprovedPngAndReprocessFallbackAtUniformHeight()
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
        AntdUI.Button reprocessButton = GetButton(bar, "reload-reprocess");
        int textHeight = TextRenderer.MeasureText(
            "Ag",
            iconButton.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int iconSlot = IconDisplaySettings.CalculatePixelSize(IconDisplayMode.Large, textHeight);
        Assert.NotNull(iconButton.Icon);
        Assert.NotNull(reprocessButton.Icon);
        Assert.Equal(iconButton.Height, reprocessButton.Height);
        Assert.True(iconButton.Height >= textHeight + iconSlot);
    }

    [Theory]
    [InlineData(8f, "Compact")]
    [InlineData(18f, "Compact")]
    [InlineData(8f, "Comfortable")]
    [InlineData(18f, "Comfortable")]
    public void RibbonFlow_CentersButtonsWithinSurplusHeightAcrossSupportedExtremes(
        float fontSize,
        string density)
    {
        var command = new UiCommand
        {
            Id = "open-file",
            Text = "Open Files",
            Presentation = CommandPresentation.Primary,
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Dark",
            FontSize = (int)fontSize,
            UiDensity = density
        });
        using Font font = theme.CreateFont();
        using var bar = new ModernCommandBar
        {
            Font = font,
            Size = new Size(900, 180)
        };

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme, IconDisplayMode.Large);
        bar.PerformLayout();

        AntdUI.Button button = GetButton(bar, command.Id);
        FlowLayoutPanel flow = GetPrivateField<FlowLayoutPanel>(bar, "commandFlow");
        int availableHeight = flow.ClientSize.Height - flow.Padding.Vertical;
        VerticalCenterInsets expected = UiLayoutMetrics.CalculateVerticalCenterInsets(
            availableHeight,
            button.Height);

        Assert.Equal(expected.Top, button.Margin.Top);
        Assert.Equal(expected.Bottom, button.Margin.Bottom);
        Assert.InRange(Math.Abs(button.Margin.Top - button.Margin.Bottom), 0, 1);
    }

    [Fact]
    public void ApplyTheme_CanShrinkButtonAfterLargeFontPass()
    {
        var command = new UiCommand
        {
            Id = "reload-reprocess",
            Text = "Reprocess",
            Presentation = CommandPresentation.Primary,
            Execute = () => { }
        };
        ThemeContext largeTheme = ThemeManager.GetContext(new AppSettings
        {
            FontSize = 18,
            UiDensity = "Comfortable"
        });
        ThemeContext smallTheme = ThemeManager.GetContext(new AppSettings
        {
            FontSize = 8,
            UiDensity = "Compact"
        });
        using Font largeFont = largeTheme.CreateFont();
        using Font smallFont = smallTheme.CreateFont();
        using var bar = new ModernCommandBar { Font = largeFont };

        bar.Render([command], item => item.Text, _ => { }, _ => false, largeTheme, IconDisplayMode.Large);
        AntdUI.Button button = GetButton(bar, command.Id);
        Size largeSize = button.Size;

        bar.Font = smallFont;
        bar.ApplyTheme(smallTheme);

        Assert.True(button.Height < largeSize.Height);
        Assert.True(button.Width <= largeSize.Width);
        Assert.Equal(button.Size, button.MinimumSize);
    }

    private static AntdUI.Button GetButton(ModernCommandBar bar, string commandId)
    {
        FieldInfo field = typeof(ModernCommandBar).GetField(
            "buttons",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var buttons = (Dictionary<string, AntdUI.Button>)field.GetValue(bar)!;
        return buttons[commandId];
    }

    private static T GetPrivateField<T>(object instance, string name) where T : class
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (T)field.GetValue(instance)!;
    }

    private static void AssertStableStateImages(AntdUI.Button button, Image expected)
    {
        Assert.Same(expected, button.Icon);
        Assert.Same(expected, button.IconHover);
        Assert.Same(expected, button.ToggleIcon);
        Assert.Same(expected, button.ToggleIconHover);
        Assert.Equal(0, button.IconHoverAnimation);
        Assert.Equal(0, button.IconToggleAnimation);
    }
}
