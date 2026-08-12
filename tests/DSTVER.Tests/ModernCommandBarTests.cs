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

    [Theory]
    [InlineData(8, "Compact", "Light")]
    [InlineData(18, "Comfortable", "Dark")]
    public void Render_DropDownKeepsDeclaredOrderAndDelegatesToChildCommands(
        int fontSize,
        string density,
        string themeMode)
    {
        var executed = new List<string>();
        string[] labels = ["Top", "Bottom", "Left", "Right", "Front", "Back"];
        UiCommand[] faceCommands = labels
            .Select(label => new UiCommand
            {
                Id = $"view-face-{label.ToLowerInvariant()}",
                Text = label,
                Description = $"Look directly at the {label.ToLowerInvariant()} face.",
                ShowInCommandBar = false,
                Execute = () => { }
            })
            .ToArray();
        UiCommand[] commands =
        [
            .. faceCommands,
            new UiCommand
            {
                Id = "view-faces",
                Text = "Faces",
                AccessibleName = "Choose viewport face",
                Description = "Choose a canonical viewport face.",
                Presentation = CommandPresentation.Primary,
                DropDownCommandIds = faceCommands.Select(command => command.Id).ToArray(),
                Execute = () => { }
            }
        ];
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = themeMode,
            FontSize = fontSize,
            UiDensity = density
        });
        using Font font = theme.CreateFont();
        using var bar = new ModernCommandBar { Font = font };

        bar.Render(
            commands,
            command => command.Text,
            executed.Add,
            _ => false,
            theme,
            IconDisplayMode.Large);

        AntdUI.Button button = GetButton(bar, "view-faces");
        Assert.False(button.ShowArrow);
        Assert.Equal($"Faces {ModernCommandBar.DropDownCaret}", button.Text);
        Assert.False(button.AutoEllipsis);
        Assert.NotNull(button.Icon);
        Assert.Equal("Choose viewport face", button.AccessibleName);
        Assert.Equal("Choose a canonical viewport face.", button.AccessibleDescription);

        Dictionary<string, ContextMenuStrip> menus =
            GetPrivateField<Dictionary<string, ContextMenuStrip>>(bar, "dropDownMenus");
        ContextMenuStrip menu = menus["view-faces"];
        Assert.Equal(font.Size, menu.Font.Size);
        Assert.Equal(
            labels,
            menu.Items.Cast<ToolStripItem>().Select(item => item.Text));
        Assert.Equal(
            labels.Select(label => $"Look directly at the {label.ToLowerInvariant()} face."),
            menu.Items.Cast<ToolStripItem>().Select(item => item.ToolTipText));

        menu.Items[5].PerformClick();

        Assert.Equal(["view-face-back"], executed);
    }

    [Theory]
    [InlineData(8f, "Compact", IconDisplayMode.None)]
    [InlineData(18f, "Comfortable", IconDisplayMode.None)]
    [InlineData(8f, "Compact", IconDisplayMode.Large)]
    [InlineData(18f, "Comfortable", IconDisplayMode.Large)]
    public void Render_WorkspaceUtilitiesStayCompactAccessibleAndImmediatelyBeforeHelp(
        float fontSize,
        string density,
        IconDisplayMode iconDisplayMode)
    {
        bool leftVisible = true;
        UiCommand[] commands =
        [
            new UiCommand
            {
                Id = "open-file",
                Text = "Open Files",
                Presentation = CommandPresentation.Primary,
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "toggle-left-workspace-pane",
                Text = "L",
                AccessibleName = "Toggle Workspace Parts pane",
                Description = "Show or hide the Workspace Parts pane.",
                Group = "WorkspaceUtility",
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "toggle-right-inspector-pane",
                Text = "R",
                AccessibleName = "Toggle Inspector pane",
                Description = "Show or hide the Inspector pane.",
                Group = "WorkspaceUtility",
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "help",
                Text = "Help",
                Group = "Help",
                Execute = () => { }
            }
        ];
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Dark",
            FontSize = (int)fontSize,
            UiDensity = density
        });
        using Font font = theme.CreateFont();
        using var bar = new ModernCommandBar { Font = font, Size = new Size(320, 140) };

        bar.Render(
            commands,
            command => command.Text,
            _ => { },
            commandId => commandId == "toggle-left-workspace-pane" && leftVisible,
            theme,
            iconDisplayMode);
        bar.PerformLayout();

        FlowLayoutPanel commandFlow = GetPrivateField<FlowLayoutPanel>(bar, "commandFlow");
        FlowLayoutPanel utilityFlow = GetPrivateField<FlowLayoutPanel>(bar, "utilityFlow");
        Assert.DoesNotContain(
            commandFlow.Controls.Cast<Control>(),
            control => Equals(control.Tag, "toggle-left-workspace-pane") ||
                       Equals(control.Tag, "toggle-right-inspector-pane"));
        Assert.Equal(
            ["toggle-left-workspace-pane", "toggle-right-inspector-pane", "help"],
            utilityFlow.Controls
                .OfType<AntdUI.Button>()
                .Select(button => button.Tag as string)
                .Where(id => id is not null));

        AntdUI.Button left = GetButton(bar, "toggle-left-workspace-pane");
        AntdUI.Button right = GetButton(bar, "toggle-right-inspector-pane");
        Assert.True(left.Visible);
        Assert.True(right.Visible);
        Assert.Equal(left.Width, left.Height);
        Assert.Equal(right.Width, right.Height);
        Assert.True(string.IsNullOrEmpty(left.Text));
        Assert.True(string.IsNullOrEmpty(right.Text));
        Image leftIcon = Assert.IsAssignableFrom<Image>(left.Icon);
        Image rightIcon = Assert.IsAssignableFrom<Image>(right.Icon);
        Assert.NotSame(leftIcon, rightIcon);
        int textHeight = TextRenderer.MeasureText(
            "Ag",
            left.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        IconDisplayMode effectiveIconMode = iconDisplayMode == IconDisplayMode.None
            ? IconDisplayMode.Small
            : iconDisplayMode;
        int expectedIconSize = IconDisplaySettings.CalculatePixelSize(
            effectiveIconMode,
            textHeight);
        Assert.Equal(new Size(expectedIconSize, expectedIconSize), left.IconSize);
        Assert.Equal(left.IconSize, right.IconSize);
        Assert.True(left.Toggle);
        Assert.False(right.Toggle);
        Assert.Equal("Toggle Workspace Parts pane", left.AccessibleName);
        Assert.Equal("Show or hide the Workspace Parts pane.", left.AccessibleDescription);

        leftVisible = false;
        bar.RefreshStates();
        Assert.False(left.Toggle);
        Assert.Same(leftIcon, left.Icon);
        Assert.Same(rightIcon, right.Icon);
    }

    [Fact]
    public void Render_ReplacesAndDisposesPriorControlsWhileKeepingReusableMoreButton()
    {
        var executed = new List<string>();
        UiCommand faceCommand = new()
        {
            Id = "view-face-front",
            Text = "Front",
            Description = "Look directly at the front face.",
            ShowInCommandBar = false,
            Execute = () => { }
        };
        UiCommand[] commands =
        [
            faceCommand,
            new UiCommand
            {
                Id = "open-file",
                Text = "Open Files",
                Description = "Open one or more parts.",
                Group = "File",
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "view-faces",
                Text = "Faces",
                Description = "Choose a canonical viewport face.",
                Group = "View",
                DropDownCommandIds = [faceCommand.Id],
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "toggle-left-pane",
                Text = "L",
                Description = "Show or hide the Workspace Parts pane.",
                Group = "WorkspaceUtility",
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "help",
                Text = "Help",
                Description = "Open help.",
                Group = "Help",
                Execute = () => { }
            }
        ];
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Dark" });
        using var bar = new ModernCommandBar();

        bar.Render(
            commands,
            command => command.Description ?? command.Text,
            executed.Add,
            _ => false,
            theme,
            IconDisplayMode.Large);

        FlowLayoutPanel commandFlow = GetPrivateField<FlowLayoutPanel>(bar, "commandFlow");
        FlowLayoutPanel utilityFlow = GetPrivateField<FlowLayoutPanel>(bar, "utilityFlow");
        AntdUI.Button moreButton = GetPrivateField<AntdUI.Button>(bar, "moreButton");
        ContextMenuStrip overflowMenu = GetPrivateField<ContextMenuStrip>(bar, "overflowMenu");
        ToolTip toolTip = GetPrivateField<ToolTip>(bar, "toolTip");
        Dictionary<string, AntdUI.Button> firstButtons =
            GetPrivateField<Dictionary<string, AntdUI.Button>>(bar, "buttons")
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        Panel firstSeparator = Assert.Single(commandFlow.Controls.OfType<Panel>());
        ContextMenuStrip firstMenu =
            GetPrivateField<Dictionary<string, ContextMenuStrip>>(bar, "dropDownMenus")["view-faces"];
        Assert.All(firstButtons.Values, button =>
            Assert.False(string.IsNullOrEmpty(toolTip.GetToolTip(button))));
        MethodInfo addOverflowItem = typeof(ModernCommandBar).GetMethod(
            "AddOverflowItem",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        addOverflowItem.Invoke(bar, [commands.Single(command => command.Id == "open-file")]);
        moreButton.Visible = true;
        Assert.Single(overflowMenu.Items);
        Assert.True(moreButton.Visible);

        bar.Render(
            commands,
            command => command.Description ?? command.Text,
            executed.Add,
            _ => false,
            theme,
            IconDisplayMode.Large);

        Dictionary<string, AntdUI.Button> replacementButtons =
            GetPrivateField<Dictionary<string, AntdUI.Button>>(bar, "buttons");
        ContextMenuStrip replacementMenu =
            GetPrivateField<Dictionary<string, ContextMenuStrip>>(bar, "dropDownMenus")["view-faces"];

        Assert.All(firstButtons.Values, button =>
        {
            Assert.True(button.IsDisposed);
            Assert.Equal(string.Empty, toolTip.GetToolTip(button));
        });
        Assert.True(firstSeparator.IsDisposed);
        Assert.True(firstMenu.IsDisposed);
        Assert.False(moreButton.IsDisposed);
        Assert.False(moreButton.Visible);
        Assert.Empty(overflowMenu.Items);
        Assert.Same(moreButton, utilityFlow.Controls[0]);
        Assert.All(firstButtons.Values, button =>
        {
            Assert.DoesNotContain(button, commandFlow.Controls.Cast<Control>());
            Assert.DoesNotContain(button, utilityFlow.Controls.Cast<Control>());
        });
        Assert.All(replacementButtons.Values, button => Assert.False(button.IsDisposed));
        Assert.False(replacementMenu.IsDisposed);
        Assert.NotSame(firstMenu, replacementMenu);

        replacementButtons["open-file"].PerformClick();
        replacementMenu.Items[0].PerformClick();

        Assert.Equal(["open-file", "view-face-front"], executed);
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
