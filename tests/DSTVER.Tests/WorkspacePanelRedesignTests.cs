using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;
using DSTVER.UI.Controls;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class WorkspacePanelRedesignTests
{
    [Fact]
    public void WorkspaceLayout_RoundTripsVisibilityAndExpandedWidths()
    {
        string serialized = WorkspaceLayoutSerializer.Serialize(new WorkspaceLayoutState
        {
            PaneWidthDpi = 144,
            LeftPaneWidth = 420,
            CenterPaneWidth = 1200,
            RightPaneWidth = 510,
            InspectorTabIndex = 1,
            LeftPaneCollapsed = true,
            RightPaneCollapsed = true,
            WorkspacePartGroupBy = "CodeProfile",
            WorkspacePartSortBy = "Length",
            WorkspacePartSortDescending = false
        });

        WorkspaceLayoutState restored = WorkspaceLayoutSerializer.DeserializeOrDefault(serialized);

        Assert.Equal(144, restored.PaneWidthDpi);
        Assert.Equal(420, restored.LeftPaneWidth);
        Assert.Equal(1200, restored.CenterPaneWidth);
        Assert.Equal(510, restored.RightPaneWidth);
        Assert.Equal(1, restored.InspectorTabIndex);
        Assert.True(restored.LeftPaneCollapsed);
        Assert.True(restored.RightPaneCollapsed);
        Assert.Equal("CodeProfile", restored.WorkspacePartGroupBy);
        Assert.Equal("Length", restored.WorkspacePartSortBy);
        Assert.False(restored.WorkspacePartSortDescending);
    }

    [Fact]
    public void WorkspaceLayout_LegacyAndInvalidValuesRestoreSafely()
    {
        WorkspaceLayoutState legacy = WorkspaceLayoutSerializer.DeserializeOrDefault(
            "{\"LeftPaneWidth\":260,\"CenterPaneWidth\":820,\"RightPaneCollapsed\":true}");
        WorkspaceLayoutState malformed = WorkspaceLayoutSerializer.DeserializeOrDefault("{not-json");

        Assert.Equal(0, legacy.RightPaneWidth);
        Assert.True(legacy.RightPaneCollapsed);
        Assert.Equal(string.Empty, legacy.WorkspacePartGroupBy);
        Assert.Equal("Filename", legacy.WorkspacePartSortBy);
        Assert.True(legacy.WorkspacePartSortDescending);
        Assert.Equal(0, malformed.PaneWidthDpi);
        Assert.False(malformed.LeftPaneCollapsed);
        Assert.False(malformed.RightPaneCollapsed);
        Assert.Equal(
            180,
            UiLayoutMetrics.ClampSplitterDistance(-500, 1440, 8, 180, 500));
        Assert.Equal(
            932,
            UiLayoutMetrics.ClampSplitterDistance(int.MaxValue, 1440, 8, 180, 500));
    }

    [Fact]
    public void MainWorkspace_RemovesRedundantSurfacesAndUsesFullHeightWorkspaceParts()
    {
        string designer = Read("UI/Forms/MainForm.Designer.cs");
        string settings = Read("UI/Forms/MainForm.Settings.cs");
        string import = Read("UI/Forms/MainForm.Import.cs");
        string state = Read("UI/Forms/MainForm.State.cs");
        string settingsForm = Read("UI/Forms/SettingsForm.cs");

        Assert.Contains("projectLabel.Text = \"Workspace Parts\"", designer, StringComparison.Ordinal);
        Assert.Contains("projectLabel.Text = \"WORKSPACE PARTS\"", settings, StringComparison.Ordinal);
        Assert.Contains("leftPaneLayout.RowCount = 2", designer, StringComparison.Ordinal);
        Assert.Contains("new RowStyle(SizeType.Percent, 100F)", designer, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.Dock = DockStyle.Fill", designer, StringComparison.Ordinal);
        Assert.Contains("inspectorTabControl.Pages.Add(headerTabPage)", designer, StringComparison.Ordinal);
        Assert.Contains("inspectorTabControl.Pages.Add(linesTabPage)", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("importQueueListBox", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("importQueueListBox", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("importQueueListBox", import, StringComparison.Ordinal);
        Assert.DoesNotContain("queueLabel", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("exportTabPage", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("exportButtonsFlow", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("exportSTLInlineButton", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("captureInlineButton", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("Import Queue", import, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue", state, StringComparison.Ordinal);
        Assert.Contains("partBatchProgress", state, StringComparison.Ordinal);
        Assert.Contains("importWorkspaceGeneration", state, StringComparison.Ordinal);
        Assert.Contains("exportTab = CreateScrollableTabPage(\"Export\")", settingsForm, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkspacePanelCommands_AreAccessiblePersistentUtilities()
    {
        string panels = Read("UI/Forms/MainForm.WorkspacePanels.cs");
        string settings = Read("UI/Forms/MainForm.Settings.cs");

        Assert.Contains("Id = ToggleLeftWorkspacePaneCommandId", panels, StringComparison.Ordinal);
        Assert.Contains("Id = ToggleRightInspectorPaneCommandId", panels, StringComparison.Ordinal);
        Assert.Contains("Text = \"L\"", panels, StringComparison.Ordinal);
        Assert.Contains("Text = \"R\"", panels, StringComparison.Ordinal);
        Assert.Contains("AccessibleName = \"Toggle left Workspace Parts panel\"", panels, StringComparison.Ordinal);
        Assert.Contains("AccessibleName = \"Toggle right inspector panel\"", panels, StringComparison.Ordinal);
        Assert.Equal(2, panels.Split("Group = \"WorkspaceUtility\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("!IsLeftWorkspacePaneCollapsed()", panels, StringComparison.Ordinal);
        Assert.Contains("!IsRightInspectorPaneCollapsed()", panels, StringComparison.Ordinal);
        Assert.Contains("splitWorkspace.Panel1Collapsed = true", panels, StringComparison.Ordinal);
        Assert.Contains("splitCenterRight.Panel2Collapsed = true", panels, StringComparison.Ordinal);
        Assert.DoesNotContain("SplitPanelState", panels, StringComparison.Ordinal);
        Assert.DoesNotContain(".Collapse()", panels, StringComparison.Ordinal);
        Assert.DoesNotContain("CollapsePanel", Read("UI/Forms/MainForm.Designer.cs"), StringComparison.Ordinal);
        Assert.Contains("LeftPaneCollapsed = IsLeftWorkspacePaneCollapsed()", settings, StringComparison.Ordinal);
        Assert.Contains("RightPaneCollapsed = IsRightInspectorPaneCollapsed()", settings, StringComparison.Ordinal);
        Assert.Contains("RightPaneWidth = GetPersistedRightPaneWidth()", settings, StringComparison.Ordinal);
        Assert.Contains("RememberWorkspacePanelWidths", settings, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(8, "Compact", IconDisplayMode.None)]
    [InlineData(8, "Compact", IconDisplayMode.Small)]
    [InlineData(8, "Compact", IconDisplayMode.Large)]
    [InlineData(18, "Comfortable", IconDisplayMode.None)]
    [InlineData(18, "Comfortable", IconDisplayMode.Small)]
    [InlineData(18, "Comfortable", IconDisplayMode.Large)]
    public void CommandBar_PresentsPanelTogglesBesideHelpWithStateAndAccessibility(
        int fontSize,
        string density,
        IconDisplayMode iconDisplayMode)
    {
        bool leftVisible = true;
        UiCommand[] commands =
        [
            new UiCommand
            {
                Id = "toggle-left-workspace-pane",
                Text = "L",
                AccessibleName = "Toggle left Workspace Parts panel",
                Description = "Show or hide the left Workspace Parts panel.",
                Group = "WorkspaceUtility",
                Execute = () => { }
            },
            new UiCommand
            {
                Id = "toggle-right-inspector-pane",
                Text = "R",
                AccessibleName = "Toggle right inspector panel",
                Description = "Show or hide the right inspector panel.",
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
            FontSize = fontSize,
            UiDensity = density,
            ThemeMode = "Dark"
        });
        using Font font = theme.CreateFont();
        using var bar = new ModernCommandBar { Font = font, Size = new Size(900, 120) };

        bar.Render(
            commands,
            command => command.Text,
            _ => { },
            id => id == "toggle-left-workspace-pane" && leftVisible,
            theme,
            iconDisplayMode);

        Dictionary<string, AntdUI.Button> buttons = GetButtons(bar);
        AntdUI.Button left = buttons["toggle-left-workspace-pane"];
        AntdUI.Button right = buttons["toggle-right-inspector-pane"];
        FlowLayoutPanel utility = GetField<FlowLayoutPanel>(bar, "utilityFlow");
        AntdUI.Button[] visibleUtilities = utility.Controls
            .OfType<AntdUI.Button>()
            .Where(button => button.Visible)
            .ToArray();

        Assert.Equal([left, right, buttons["help"]], visibleUtilities);
        Assert.Equal("Toggle left Workspace Parts panel", left.AccessibleName);
        Assert.Equal("Show or hide the left Workspace Parts panel.", left.AccessibleDescription);
        Assert.Equal("Toggle right inspector panel", right.AccessibleName);
        Assert.Equal("Show or hide the right inspector panel.", right.AccessibleDescription);
        Assert.True(left.Toggle);
        Assert.False(right.Toggle);
        Assert.Equal(left.Width, left.Height);
        Assert.True(left.Width > left.Font.Height);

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
        Assert.True(string.IsNullOrEmpty(left.Text));
        Assert.True(string.IsNullOrEmpty(right.Text));
        Image leftIcon = Assert.IsAssignableFrom<Image>(left.Icon);
        Image rightIcon = Assert.IsAssignableFrom<Image>(right.Icon);
        Assert.NotSame(leftIcon, rightIcon);
        Assert.Equal(new Size(expectedIconSize, expectedIconSize), left.IconSize);
        Assert.Equal(left.IconSize, right.IconSize);
        Assert.Same(leftIcon, left.IconHover);
        Assert.Same(leftIcon, left.ToggleIcon);
        Assert.Same(leftIcon, left.ToggleIconHover);
        Assert.Same(rightIcon, right.IconHover);
        Assert.Same(rightIcon, right.ToggleIcon);
        Assert.Same(rightIcon, right.ToggleIconHover);
        Assert.Equal(0F, left.IconGap);
        Assert.True(left.Height >= expectedIconSize);
        int availableHeight = left.ClientSize.Height - left.Padding.Vertical;
        int topInset = (availableHeight - left.IconSize.Height) / 2;
        int bottomInset = availableHeight - left.IconSize.Height - topInset;
        Assert.True(topInset > 0);
        Assert.InRange(Math.Abs(topInset - bottomInset), 0, 1);

        Image? initialIcon = left.Icon;
        leftVisible = false;
        bar.RefreshStates();

        Assert.False(left.Toggle);
        Assert.Same(initialIcon, left.Icon);
    }

    [Theory]
    [InlineData(FormWindowState.Normal)]
    [InlineData(FormWindowState.Maximized)]
    public void MainForm_RemeasuresWorkspaceAfterMinimize(FormWindowState restoredState) =>
        RunOnStaThread(() =>
        {
            using var form = new MainForm { ClientSize = new Size(1440, 900) };
            var layout = GetField<TableLayoutPanel>(form, "mainLayout");
            var workspace = GetField<AntdUI.Splitter>(form, "splitWorkspace");
            var footer = GetField<Control>(form, "statusBar");
            form.PerformLayout();
            form.WindowState = FormWindowState.Minimized;
            Invoke(form, "OnResize", EventArgs.Empty);
            form.WindowState = restoredState;
            int passes = 0;
            layout.Layout += (_, _) => passes++;
            Invoke(form, "OnResize", EventArgs.Empty);

            Assert.True(passes > 0);
            Assert.Equal(layout.ClientSize.Height, footer.Bottom + footer.Margin.Bottom);
            Assert.True(workspace.Height > layout.ClientSize.Height / 2);
        });

    [Fact]
    public void MainForm_PanelTogglesRestoreWidthsAndCaptureHiddenState() =>
        RunOnStaThread(() =>
        {
            using var form = new MainForm { ClientSize = new Size(1440, 900) };
            form.CreateControl();
            form.PerformLayout();

            AntdUI.Splitter workspace = GetField<AntdUI.Splitter>(form, "splitWorkspace");
            AntdUI.Splitter centerRight = GetField<AntdUI.Splitter>(form, "splitCenterRight");
            workspace.SplitterDistance = 320;
            centerRight.SplitterDistance = 770;
            form.PerformLayout();
            int expectedLeftWidth = workspace.SplitterDistance;
            int expectedRightWidth = centerRight.Panel2.Width;

            Invoke(form, "ToggleLeftWorkspacePane");
            Invoke(form, "ToggleRightInspectorPane");

            Assert.True(workspace.Panel1Collapsed);
            Assert.True(centerRight.Panel2Collapsed);
            WorkspaceLayoutState captured = Assert.IsType<WorkspaceLayoutState>(
                Invoke(form, "CaptureWorkspaceLayout"));
            Assert.True(captured.LeftPaneCollapsed);
            Assert.True(captured.RightPaneCollapsed);
            Assert.Equal(expectedLeftWidth, captured.LeftPaneWidth);
            Assert.Equal(expectedRightWidth, captured.RightPaneWidth);

            Invoke(form, "ToggleLeftWorkspacePane");
            Invoke(form, "ToggleRightInspectorPane");

            Assert.False(workspace.Panel1Collapsed);
            Assert.False(centerRight.Panel2Collapsed);
            Assert.Equal(expectedLeftWidth, workspace.SplitterDistance);
            Assert.InRange(Math.Abs(expectedRightWidth - centerRight.Panel2.Width), 0, 2);
            Assert.True(Assert.IsType<bool>(Invoke(
                form,
                "IsCommandChecked",
                MainForm.ToggleLeftWorkspacePaneCommandId)));
            Assert.True(Assert.IsType<bool>(Invoke(
                form,
                "IsCommandChecked",
                MainForm.ToggleRightInspectorPaneCommandId)));

            AppSettings appSettings = GetField<AppSettings>(form, "appSettings");
            appSettings.LastWorkspaceLayout = WorkspaceLayoutSerializer.Serialize(
                new WorkspaceLayoutState
                {
                    PaneWidthDpi = 96,
                    LeftPaneWidth = 300,
                    CenterPaneWidth = 700,
                    RightPaneWidth = 280,
                    LeftPaneCollapsed = true,
                    RightPaneCollapsed = false
                });

            Invoke(form, "ApplyWorkspaceLayout");

            Assert.True(workspace.Panel1Collapsed);
            Assert.False(centerRight.Panel2Collapsed);
            Assert.InRange(Math.Abs(280 - centerRight.Panel2.Width), 0, 2);

            Invoke(form, "ToggleLeftWorkspacePane");

            Assert.False(workspace.Panel1Collapsed);
            Assert.InRange(Math.Abs(300 - workspace.SplitterDistance), 0, 2);
            Assert.InRange(Math.Abs(280 - centerRight.Panel2.Width), 0, 2);

            workspace.SplitterDistance = 315;
            int beforeLeftHide = workspace.SplitterDistance;
            Invoke(
                form,
                "splitWorkspace_SplitterMoved",
                workspace,
                new SplitterEventArgs(0, 0, beforeLeftHide, 0));
            Invoke(form, "ToggleLeftWorkspacePane");

            Assert.True(workspace.Panel1Collapsed);
            Assert.False(Assert.IsType<bool>(Invoke(
                form,
                "IsCommandChecked",
                MainForm.ToggleLeftWorkspacePaneCommandId)));
            Dictionary<string, UiCommand> formCommands =
                GetField<Dictionary<string, UiCommand>>(form, "commands");
            Assert.StartsWith(
                "Show the left Workspace Parts panel",
                Assert.IsType<string>(Invoke(
                    form,
                    "GetCommandToolTipText",
                    formCommands[MainForm.ToggleLeftWorkspacePaneCommandId])),
                StringComparison.Ordinal);
            WorkspaceLayoutState leftHidden = Assert.IsType<WorkspaceLayoutState>(
                Invoke(form, "CaptureWorkspaceLayout"));
            Assert.True(leftHidden.LeftPaneCollapsed);
            Assert.Equal(beforeLeftHide, leftHidden.LeftPaneWidth);

            Invoke(form, "ToggleLeftWorkspacePane");

            Assert.False(workspace.Panel1Collapsed);
            Assert.Equal(beforeLeftHide, workspace.SplitterDistance);
            Assert.True(Assert.IsType<bool>(Invoke(
                form,
                "IsCommandChecked",
                MainForm.ToggleLeftWorkspacePaneCommandId)));
            Assert.StartsWith(
                "Hide the left Workspace Parts panel",
                Assert.IsType<string>(Invoke(
                    form,
                    "GetCommandToolTipText",
                    formCommands[MainForm.ToggleLeftWorkspacePaneCommandId])),
                StringComparison.Ordinal);

            centerRight.SplitterDistance = Math.Max(
                centerRight.Panel1MinSize,
                centerRight.Width - centerRight.SplitterWidth - 305);
            int beforeRightHide = centerRight.Panel2.Width;
            Invoke(
                form,
                "splitCenterRight_SplitterMoved",
                centerRight,
                new SplitterEventArgs(0, 0, centerRight.SplitterDistance, 0));
            Invoke(form, "ToggleRightInspectorPane");

            Assert.True(centerRight.Panel2Collapsed);
            Assert.False(Assert.IsType<bool>(Invoke(
                form,
                "IsCommandChecked",
                MainForm.ToggleRightInspectorPaneCommandId)));
            WorkspaceLayoutState rightHidden = Assert.IsType<WorkspaceLayoutState>(
                Invoke(form, "CaptureWorkspaceLayout"));
            Assert.True(rightHidden.RightPaneCollapsed);
            Assert.Equal(beforeRightHide, rightHidden.RightPaneWidth);

            Invoke(form, "ToggleRightInspectorPane");

            Assert.False(centerRight.Panel2Collapsed);
            Assert.InRange(
                Math.Abs(beforeRightHide - centerRight.Panel2.Width),
                0,
                2);
        });

    [Fact]
    public void MainForm_HiddenLayoutRestoresThroughPersistentCommandsInEitherOrder() =>
        RunOnStaThread(() =>
        {
            using var form = new MainForm { ClientSize = new Size(1440, 900) };
            form.CreateControl();
            form.PerformLayout();

            AntdUI.Splitter workspace = GetField<AntdUI.Splitter>(form, "splitWorkspace");
            AntdUI.Splitter centerRight = GetField<AntdUI.Splitter>(form, "splitCenterRight");
            AppSettings appSettings = GetField<AppSettings>(form, "appSettings");
            appSettings.LastWorkspaceLayout = WorkspaceLayoutSerializer.Serialize(
                new WorkspaceLayoutState
                {
                    PaneWidthDpi = 96,
                    LeftPaneWidth = 300,
                    CenterPaneWidth = 700,
                    RightPaneWidth = 280,
                    LeftPaneCollapsed = true,
                    RightPaneCollapsed = true
                });

            Invoke(form, "ApplyWorkspaceLayout");

            Assert.True(workspace.Panel1Collapsed);
            Assert.True(centerRight.Panel2Collapsed);

            Invoke(form, "ToggleRightInspectorPane");
            form.PerformLayout();

            Assert.True(workspace.Panel1Collapsed);
            Assert.False(centerRight.Panel2Collapsed);
            Assert.InRange(Math.Abs(280 - centerRight.Panel2.Width), 0, 2);

            Invoke(form, "ToggleLeftWorkspacePane");
            form.PerformLayout();

            Assert.False(workspace.Panel1Collapsed);
            Assert.False(centerRight.Panel2Collapsed);
            Assert.InRange(Math.Abs(300 - workspace.SplitterDistance), 0, 2);
            Assert.InRange(Math.Abs(280 - centerRight.Panel2.Width), 0, 2);

            Invoke(form, "ToggleRightInspectorPane");
            Invoke(form, "ToggleLeftWorkspacePane");
            Assert.True(workspace.Panel1Collapsed);
            Assert.True(centerRight.Panel2Collapsed);

            Invoke(form, "ToggleLeftWorkspacePane");
            Invoke(form, "ToggleRightInspectorPane");
            form.PerformLayout();

            Assert.False(workspace.Panel1Collapsed);
            Assert.False(centerRight.Panel2Collapsed);
            Assert.InRange(Math.Abs(300 - workspace.SplitterDistance), 0, 2);
            Assert.InRange(Math.Abs(280 - centerRight.Panel2.Width), 0, 2);
        });

    private static string Read(string relativePath) => File.ReadAllText(
        Path.Combine(
            TestPaths.RepoRoot,
            relativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static Dictionary<string, AntdUI.Button> GetButtons(ModernCommandBar bar) =>
        GetField<Dictionary<string, AntdUI.Button>>(bar, "buttons");

    private static T GetField<T>(object instance, string name) where T : class
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (T)field.GetValue(instance)!;
    }

    private static object? Invoke(object instance, string methodName, params object?[] arguments)
    {
        MethodInfo method = instance.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return method.Invoke(instance, arguments);
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER workspace panel test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(
            thread.Join(TimeSpan.FromSeconds(15)),
            "STA workspace panel test did not complete within 15 seconds.");
        if (failure is not null)
        {
            throw new AggregateException("STA workspace panel test failed.", failure);
        }
    }
}
