using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Core.Export;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;
using DSTVER.UI.Controls;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ResponsiveSurfaceLayoutTests
{
    [Fact]
    public void SettingsForm_DefaultClientAreaIsFiftyPercentLargerAndRemainsResponsive()
    {
        Assert.Equal(new Size(1290, 1020), SettingsForm.DefaultLogicalClientSize);

        using var form = new SettingsForm(
            new AppSettings(),
            Path.Combine(Path.GetTempPath(), $"dstver-settings-default-{Guid.NewGuid():N}.ini"));

        float dpiScale = Math.Max(1f, form.DeviceDpi / 96f);
        var maximumPreferredClientSize = new Size(
            (int)Math.Ceiling(SettingsForm.DefaultLogicalClientSize.Width * dpiScale),
            (int)Math.Ceiling(SettingsForm.DefaultLogicalClientSize.Height * dpiScale));
        int nonClientWidth = Math.Max(0, form.Width - form.ClientSize.Width);
        int nonClientHeight = Math.Max(0, form.Height - form.ClientSize.Height);
        var minimumResponsiveClientSize = new Size(
            Math.Max(1, form.MinimumSize.Width - nonClientWidth),
            Math.Max(1, form.MinimumSize.Height - nonClientHeight));

        // Windows may constrain a newly created top-level form to the runner's working area.
        // Keep the preferred logical default exact while accepting that correct platform clamp.
        Assert.InRange(
            form.ClientSize.Width,
            minimumResponsiveClientSize.Width,
            maximumPreferredClientSize.Width);
        Assert.InRange(
            form.ClientSize.Height,
            minimumResponsiveClientSize.Height,
            maximumPreferredClientSize.Height);
        Assert.Equal(AutoScaleMode.Dpi, form.AutoScaleMode);
        Assert.Equal(FormBorderStyle.Sizable, form.FormBorderStyle);
        Assert.True(form.MinimumSize.Width <= form.Width);
        Assert.True(form.MinimumSize.Height <= form.Height);
    }

    [Fact]
    public void SettingsForm_InteractionAndWorkspaceAreConsolidatedIntoOptions()
    {
        using var form = new SettingsForm(
            new AppSettings(),
            Path.Combine(Path.GetTempPath(), $"dstver-settings-options-{Guid.NewGuid():N}.ini"));

        AntdUI.Tabs tabs = GetField<AntdUI.Tabs>(form, "tabs");
        AntdUI.TabPage options = GetField<AntdUI.TabPage>(form, "optionsTab");
        FlowLayoutPanel optionsLayout = GetField<FlowLayoutPanel>(form, "optionsLayout");
        AntdUI.Checkbox legend =
            GetField<AntdUI.Checkbox>(form, "showViewportLegendCheckBox");
        ToolTip toolTip = GetField<ToolTip>(form, "settingsToolTip");

        Assert.Equal(4, tabs.Pages.Count);
        Assert.Equal("Appearance", tabs.Pages[0].Text);
        Assert.Equal("Paths", tabs.Pages[1].Text);
        Assert.Equal("Export", tabs.Pages[2].Text);
        Assert.Same(options, tabs.Pages[3]);
        Assert.Equal("Options", options.Text);
        Assert.True(options.AutoScroll);
        Assert.Same(optionsLayout, legend.Parent);
        Assert.True(legend.Checked);
        Assert.Contains("upper-left viewport legend", legend.AccessibleDescription, StringComparison.Ordinal);
        Assert.Equal(toolTip.GetToolTip(legend), legend.AccessibleDescription);

        string[] visibleText = EnumerateControls(form)
            .Select(control => control.Text)
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToArray();
        Assert.DoesNotContain("Interaction", visibleText);
        Assert.DoesNotContain("Workspace", visibleText);
        Assert.DoesNotContain("Use compact command-bar layout", visibleText);
        Assert.DoesNotContain("Reset workspace layout on save", visibleText);
        Assert.DoesNotContain("Show status hints in status bar", visibleText);
        Assert.Contains("Reverse scroll wheel for zoom", visibleText);
        Assert.Contains("Show line numbers in DSTV inspector", visibleText);
        Assert.Contains("Show legend in viewport", visibleText);
        Assert.Contains("Pre-render all imported parts", visibleText);
    }

    [Fact]
    public void SettingsForm_EditableNamingTextPersistsWithoutMutatingOwnerSnapshot()
    {
        string iniPath = Path.Combine(
            Path.GetTempPath(),
            $"dstver-settings-editable-masks-{Guid.NewGuid():N}.ini");
        var settings = new AppSettings
        {
            ScreenshotNamingMask = "Original_{FILENAME}_{DATE}",
            StlNamingMask = "Original_{PIECE}_{DATE}",
            StepNamingMask = "Original_{ORDER}_{TIME}",
            ShowStatusHints = false,
            UseCompactCommandBar = true,
            LastWorkspaceLayout = "left=320;right=420"
        };

        try
        {
            using var form = new SettingsForm(settings, iniPath);
            AntdUI.Select screenshot =
                GetField<AntdUI.Select>(form, "screenshotNamingMaskCombo");
            AntdUI.Select stl = GetField<AntdUI.Select>(form, "stlNamingMaskCombo");
            AntdUI.Select step = GetField<AntdUI.Select>(form, "stepNamingMaskCombo");
            AntdUI.Checkbox legend =
                GetField<AntdUI.Checkbox>(form, "showViewportLegendCheckBox");
            AntdUI.Button save = GetField<AntdUI.Button>(form, "saveButton");

            Assert.Equal(settings.ScreenshotNamingMask, screenshot.Text);
            Assert.Equal(settings.StlNamingMask, stl.Text);
            Assert.Equal(settings.StepNamingMask, step.Text);
            Assert.Equal(-1, screenshot.SelectedIndex);
            Assert.Equal(-1, stl.SelectedIndex);
            Assert.Equal(-1, step.SelectedIndex);

            screenshot.SelectedIndex = 0;
            stl.SelectedIndex = 0;
            step.SelectedIndex = 0;
            object? retainedScreenshotSelection = screenshot.SelectedValue;
            object? retainedStlSelection = stl.SelectedValue;
            object? retainedStepSelection = step.SelectedValue;
            const string screenshotMask = "Company_{FILENAME}_{DATE}_Screenshot";
            const string stlMask = "Company_{PIECE}_{DATE}_STL";
            const string stepMask = "Company_{ORDER}_{TIME}_STEP";
            screenshot.Text = $"  {screenshotMask}  ";
            stl.Text = stlMask;
            step.Text = stepMask;
            legend.Checked = false;

            Assert.NotEqual(screenshot.Text, retainedScreenshotSelection?.ToString());
            Assert.NotEqual(stl.Text, retainedStlSelection?.ToString());
            Assert.NotEqual(step.Text, retainedStepSelection?.ToString());
            Assert.Equal(screenshotMask, SettingsForm.EditableSelectText(screenshot));

            MethodInfo saveHandler = typeof(SettingsForm).GetMethod(
                "SaveButton_Click",
                BindingFlags.Instance | BindingFlags.NonPublic) ??
                throw new InvalidOperationException("Missing SettingsForm save handler.");
            saveHandler.Invoke(form, [save, EventArgs.Empty]);

            Assert.Equal("Original_{FILENAME}_{DATE}", settings.ScreenshotNamingMask);
            Assert.Equal("Original_{PIECE}_{DATE}", settings.StlNamingMask);
            Assert.Equal("Original_{ORDER}_{TIME}", settings.StepNamingMask);
            Assert.True(settings.ShowViewportLegend);
            Assert.False(settings.ShowStatusHints);
            Assert.True(settings.UseCompactCommandBar);
            Assert.Equal("left=320;right=420", settings.LastWorkspaceLayout);

            AppSettings loaded = SettingsManager.LoadSettings(iniPath);
            Assert.Equal(screenshotMask, loaded.ScreenshotNamingMask);
            Assert.Equal(stlMask, loaded.StlNamingMask);
            Assert.Equal(stepMask, loaded.StepNamingMask);
            Assert.False(loaded.ShowViewportLegend);

            step.Text = "   ";
            Assert.Empty(SettingsForm.EditableSelectText(step));
        }
        finally
        {
            if (File.Exists(iniPath))
            {
                File.Delete(iniPath);
            }
        }
    }

    [Theory]
    [InlineData(200, -120, 1000, 3, 20, 400, 260)]
    [InlineData(200, 120, 1000, 3, 20, 400, 140)]
    [InlineData(900, -240, 1000, 3, 20, 400, 1000)]
    [InlineData(500, -120, 1000, -1, 20, 400, 900)]
    [InlineData(500, -120, 1000, 0, 20, 400, 500)]
    public void SettingsMouseWheel_UsesPageScrollRules(
        int current,
        int delta,
        int maximum,
        int lines,
        int lineHeight,
        int viewportHeight,
        int expected)
    {
        Assert.Equal(
            expected,
            SettingsForm.CalculateSettingsScrollOffset(
                current,
                delta,
                maximum,
                lines,
                lineHeight,
            viewportHeight));
    }

    [Fact]
    public void SettingsMouseWheel_FilterScrollsThePageWithoutChangingSelectValues() =>
        RunOnStaThread(() =>
        {
            var form = new SettingsForm(
                new AppSettings { FontSize = 18 },
                Path.Combine(Path.GetTempPath(), $"dstver-settings-wheel-{Guid.NewGuid():N}.ini"));
            try
            {
                form.Size = form.MinimumSize;
                form.Show();
                form.Activate();

                AntdUI.Tabs tabs = GetField<AntdUI.Tabs>(form, "tabs");
                AntdUI.TabPage export = GetField<AntdUI.TabPage>(form, "exportTab");
                AntdUI.Select format = GetField<AntdUI.Select>(form, "screenshotFormatCombo");
                IMessageFilter router = GetField<IMessageFilter>(
                    form,
                    "settingsMouseWheelRouter");
                tabs.SelectedTab = export;
                export.AutoScrollMinSize = new Size(0, export.ClientSize.Height + 2_000);
                export.AutoScrollPosition = Point.Empty;
                format.SelectedIndex = 0;
                format.Focus();
                Application.DoEvents();
                int selectedIndex = format.SelectedIndex;

                Assert.All(
                    EnumerateControls(form).OfType<AntdUI.Select>(),
                    select => Assert.False(select.WheelModifyEnabled));
                Assert.True(GetValueField<bool>(form, "wheelRouterRegistered"));

                Message fieldWheel = CreateMouseWheelMessage(
                    format.Handle,
                    -120,
                    format.PointToScreen(new Point(2, 2)));
                Assert.True(router.PreFilterMessage(ref fieldWheel));
                int firstOffset = Math.Max(0, -export.AutoScrollPosition.Y);
                Assert.True(firstOffset > 0);
                Assert.Equal(selectedIndex, format.SelectedIndex);

                // A real AntdUI popup owns a separate HWND and may extend beyond
                // the form. An unrecognized HWND while Settings has focus must
                // still route to the selected page.
                var outsidePoint = new Point(form.Right + 50, form.Bottom + 50);
                Message popupWheel = CreateMouseWheelMessage(
                    IntPtr.Zero,
                    -120,
                    outsidePoint);
                Assert.True(form.ContainsFocus || ReferenceEquals(Form.ActiveForm, form));
                Assert.True(router.PreFilterMessage(ref popupWheel));
                Assert.True(Math.Max(0, -export.AutoScrollPosition.Y) > firstOffset);
                Assert.Equal(selectedIndex, format.SelectedIndex);

                using var unrelated = new Button();
                Assert.False(form.RouteSettingsMouseWheel(unrelated, -120));
            }
            finally
            {
                form.Dispose();
            }

            Assert.False(GetValueField<bool>(form, "wheelRouterRegistered"));
        });

    [Fact]
    public void SettingsMouseWheel_PrecisionDeltasAccumulateWithoutOverScrolling()
    {
        int remainder = 0;
        for (int index = 0; index < 9; index++)
        {
            Assert.Equal(0, SettingsForm.ConsumeCompleteWheelDelta(12, ref remainder));
        }

        Assert.Equal(108, remainder);
        Assert.Equal(120, SettingsForm.ConsumeCompleteWheelDelta(12, ref remainder));
        Assert.Equal(0, remainder);

        Assert.Equal(0, SettingsForm.ConsumeCompleteWheelDelta(60, ref remainder));
        Assert.Equal(0, SettingsForm.ConsumeCompleteWheelDelta(-60, ref remainder));
        Assert.Equal(0, remainder);
        Assert.Equal(-240, SettingsForm.ConsumeCompleteWheelDelta(-240, ref remainder));
    }

    [Theory]
    [InlineData(false, 96)]
    [InlineData(true, 96)]
    [InlineData(false, 144)]
    [InlineData(true, 192)]
    public void SettingsMetrics_ContainEighteenPointTextAndFooter(
        bool compact,
        int dpi)
    {
        const int eighteenPointTextHeight = 32;

        int controlHeight = SettingsForm.CalculateSettingsControlHeight(
            eighteenPointTextHeight,
            compact,
            dpi);
        var footerPadding = compact
            ? new Padding(10, 6, 10, 6)
            : new Padding(12, 9, 12, 10);
        int footerHeight = SettingsForm.CalculateSettingsFooterHeight(
            controlHeight,
            footerPadding);

        Assert.True(controlHeight > eighteenPointTextHeight);
        Assert.Equal(controlHeight + footerPadding.Vertical, footerHeight);
    }

    [Theory]
    [InlineData(760, 640, 1366, 728, 12, 760, 640)]
    [InlineData(1520, 1280, 1920, 1040, 16, 1520, 1008)]
    [InlineData(1520, 1280, 1280, 720, 16, 1248, 688)]
    public void ResizableSettingsMinimum_IsDpiScaledAndKeptInsideWorkingArea(
        int desiredWidth,
        int desiredHeight,
        int workingWidth,
        int workingHeight,
        int margin,
        int expectedWidth,
        int expectedHeight)
    {
        Rectangle workingArea = new(0, 0, workingWidth, workingHeight);

        Size result = SettingsForm.CalculateSettingsMinimumWindowSize(
            new Size(desiredWidth, desiredHeight),
            workingArea,
            margin);

        Assert.Equal(new Size(expectedWidth, expectedHeight), result);
    }

    [Fact]
    public void ResizableSettingsBounds_StayInsideSmallHighDpiWorkingAreas()
    {
        var cases = new[]
        {
            (
                Desired: new Rectangle(-200, 80, 1290, 1020),
                Working: new Rectangle(0, 0, 1366, 728),
                Margin: 12,
                Expected: new Rectangle(12, 12, 1290, 704)),
            (
                Desired: new Rectangle(300, -400, 1720, 1360),
                Working: new Rectangle(0, 0, 1920, 1040),
                Margin: 16,
                Expected: new Rectangle(184, 16, 1720, 1008)),
            (
                Desired: new Rectangle(-200, 80, 1720, 1360),
                Working: new Rectangle(100, 50, 1280, 720),
                Margin: 16,
                Expected: new Rectangle(116, 66, 1248, 688)),
            (
                Desired: new Rectangle(-20, -20, 400, 300),
                Working: new Rectangle(0, 0, 20, 10),
                Margin: 16,
                Expected: new Rectangle(4, 4, 12, 2))
        };

        foreach (var testCase in cases)
        {
            Rectangle result = SettingsForm.CalculateSettingsBoundsWithinWorkingArea(
                testCase.Desired,
                testCase.Working,
                testCase.Margin);

            Assert.Equal(testCase.Expected, result);
            Assert.True(testCase.Working.Contains(result));
        }
    }

    [Fact]
    public void SettingsForm_EighteenPointContentWrapsAndTabsRemainScrollable()
    {
        using var form = new SettingsForm(
            new AppSettings
            {
                FontSize = 18,
                UiDensity = "Comfortable",
                ThemeMode = "Dark"
            },
            Path.Combine(Path.GetTempPath(), $"dstver-settings-layout-{Guid.NewGuid():N}.ini"));
        form.PerformLayout();

        TableLayoutPanel root = GetField<TableLayoutPanel>(form, "rootLayout");
        Panel footer = GetField<Panel>(form, "footerPanel");
        AntdUI.Button save = GetField<AntdUI.Button>(form, "saveButton");
        AntdUI.Button cancel = GetField<AntdUI.Button>(form, "cancelButton");
        Label shortcuts = GetField<Label>(form, "shortcutsLabel");
        Label preRender = GetField<Label>(form, "preRenderDescriptionLabel");
        AntdUI.Checkbox preRenderCheckBox =
            GetField<AntdUI.Checkbox>(form, "processAllPartsOnImportCheckBox");
        ToolTip settingsToolTip = GetField<ToolTip>(form, "settingsToolTip");
        AntdUI.TabPage[] pages =
        [
            GetField<AntdUI.TabPage>(form, "appearanceTab"),
            GetField<AntdUI.TabPage>(form, "pathsTab"),
            GetField<AntdUI.TabPage>(form, "exportTab"),
            GetField<AntdUI.TabPage>(form, "optionsTab")
        ];

        Assert.True(root.RowStyles[1].Height >= save.Height + footer.Padding.Vertical);
        Assert.Equal(FormBorderStyle.Sizable, form.FormBorderStyle);
        Assert.Equal(SizeGripStyle.Auto, form.SizeGripStyle);
        Assert.False(form.MaximizeBox);
        Assert.True(form.MinimumSize.Width > save.Width + cancel.Width);
        Assert.True(form.MinimumSize.Height > root.RowStyles[1].Height);
        Assert.Equal(0, save.Margin.Vertical);
        Assert.Equal(0, cancel.Margin.Vertical);
        Assert.All(pages, page => Assert.True(page.AutoScroll));
        Assert.True(shortcuts.MaximumSize.Width > 0);
        Assert.True(preRender.MaximumSize.Width > 0);
        Assert.True(shortcuts.PreferredSize.Width <= shortcuts.MaximumSize.Width);
        Assert.True(preRender.PreferredSize.Width <= preRender.MaximumSize.Width);
        Assert.True(shortcuts.PreferredSize.Height >= shortcuts.Font.Height);
        Assert.True(preRender.PreferredSize.Height >= preRender.Font.Height);
        Assert.Contains("without changing your selection", preRender.Text);
        Assert.StartsWith("ⓘ", preRender.Text, StringComparison.Ordinal);
        Assert.Contains("Information", preRender.AccessibleName, StringComparison.Ordinal);
        Assert.Contains("footer", preRender.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            settingsToolTip.GetToolTip(preRenderCheckBox),
            preRenderCheckBox.AccessibleDescription);
        Assert.Contains("Memory use grows", preRenderCheckBox.AccessibleDescription);
    }

    [Fact]
    public void ResizableSettings_ConstrainedExportContentRemainsScrollable()
    {
        using var form = new SettingsForm(
            new AppSettings
            {
                FontSize = 18,
                UiDensity = "Comfortable",
                ThemeMode = "Dark"
            },
            Path.Combine(Path.GetTempPath(), $"dstver-settings-scroll-{Guid.NewGuid():N}.ini"));
        form.Size = form.MinimumSize;
        form.CreateControl();
        form.PerformLayout();

        AntdUI.TabPage exportPage = GetField<AntdUI.TabPage>(form, "exportTab");
        TableLayoutPanel exportLayout = GetField<TableLayoutPanel>(form, "exportLayout");
        exportPage.PerformLayout();
        exportLayout.PerformLayout();

        Assert.Equal(FormBorderStyle.Sizable, form.FormBorderStyle);
        Assert.True(exportPage.AutoScroll);
        Assert.True(exportLayout.Height > exportPage.ClientSize.Height);
        Assert.True(
            exportPage.AutoScrollMinSize.Height >=
            exportLayout.Height + exportPage.Padding.Vertical);
    }

    [Fact]
    public void SettingsForm_EighteenPointComfortableToEightPointCompact_ShrinksMeasuredContent()
    {
        using var form = new SettingsForm(
            new AppSettings
            {
                FontSize = 18,
                UiDensity = "Comfortable",
                ThemeMode = "Dark"
            },
            Path.Combine(Path.GetTempPath(), $"dstver-settings-transition-{Guid.NewGuid():N}.ini"));
        form.CreateControl();
        form.PerformLayout();

        AntdUI.Select fontSize = GetField<AntdUI.Select>(form, "fontSizeCombo");
        AntdUI.Select density = GetField<AntdUI.Select>(form, "densityCombo");
        AntdUI.Button preview = GetField<AntdUI.Button>(form, "previewButton");
        TableLayoutPanel export = GetField<TableLayoutPanel>(form, "exportLayout");
        int comfortablePreviewHeight = preview.Height;
        float comfortableHelpRowHeight = export.RowStyles[6].Height;

        fontSize.SelectedIndex = 0;
        density.SelectedIndex = 1;
        form.PerformLayout();

        Assert.True(preview.Height < comfortablePreviewHeight);
        Assert.True(export.RowStyles[6].Height < comfortableHelpRowHeight);
        Assert.Equal(8, (int)Math.Round(form.Font.SizeInPoints));
    }

    [Theory]
    [InlineData(8, "Compact")]
    [InlineData(18, "Compact")]
    [InlineData(8, "Comfortable")]
    [InlineData(18, "Comfortable")]
    public void ExpandedSettingsRowsRemainMeasuredAndScrollable(
        int fontSize,
        string density)
    {
        using var form = new SettingsForm(
            new AppSettings
            {
                FontSize = fontSize,
                UiDensity = density,
                ThemeMode = "Dark"
            },
            Path.Combine(Path.GetTempPath(), $"dstver-settings-expanded-{Guid.NewGuid():N}.ini"));
        form.PerformLayout();

        TableLayoutPanel appearance = GetField<TableLayoutPanel>(form, "appearanceLayout");
        TableLayoutPanel paths = GetField<TableLayoutPanel>(form, "pathsLayout");
        TableLayoutPanel export = GetField<TableLayoutPanel>(form, "exportLayout");
        FlowLayoutPanel options = GetField<FlowLayoutPanel>(form, "optionsLayout");
        AntdUI.Select orientation = GetField<AntdUI.Select>(form, "orientationWidgetCombo");
        AntdUI.Select orientationSize = GetField<AntdUI.Select>(form, "orientationWidgetSizeCombo");
        AntdUI.Checkbox face = GetField<AntdUI.Checkbox>(form, "showFaceCheckBox");
        AntdUI.Input stl = GetField<AntdUI.Input>(form, "stlPathTextBox");
        AntdUI.Input step = GetField<AntdUI.Input>(form, "stepPathTextBox");
        AntdUI.Select screenshotFormat = GetField<AntdUI.Select>(form, "screenshotFormatCombo");
        AntdUI.Select screenshotNaming = GetField<AntdUI.Select>(form, "screenshotNamingMaskCombo");
        AntdUI.Select stlNaming = GetField<AntdUI.Select>(form, "stlNamingMaskCombo");
        AntdUI.Select stepNaming = GetField<AntdUI.Select>(form, "stepNamingMaskCombo");
        AntdUI.Checkbox reverseScroll =
            GetField<AntdUI.Checkbox>(form, "reverseScrollCheckBox");
        AntdUI.Checkbox lineNumbers =
            GetField<AntdUI.Checkbox>(form, "showLineNumbersCheckBox");
        AntdUI.Checkbox viewportLegend =
            GetField<AntdUI.Checkbox>(form, "showViewportLegendCheckBox");
        AntdUI.Checkbox preRender =
            GetField<AntdUI.Checkbox>(form, "processAllPartsOnImportCheckBox");
        TableLayoutPanel maskHelpPanel = GetField<TableLayoutPanel>(form, "exportMaskHelpPanel");
        Label maskHelpTitle = GetField<Label>(form, "exportMaskHelpTitleLabel");
        Label maskDescription = GetField<Label>(form, "exportMaskDescriptionLabel");
        AntdUI.TabPage appearancePage = GetField<AntdUI.TabPage>(form, "appearanceTab");
        AntdUI.TabPage pathsPage = GetField<AntdUI.TabPage>(form, "pathsTab");
        AntdUI.TabPage exportPage = GetField<AntdUI.TabPage>(form, "exportTab");
        AntdUI.TabPage optionsPage = GetField<AntdUI.TabPage>(form, "optionsTab");

        Assert.Equal(11, appearance.RowCount);
        Assert.Equal(4, paths.RowCount);
        Assert.Equal(7, export.RowCount);
        Assert.True(appearancePage.AutoScroll);
        Assert.True(pathsPage.AutoScroll);
        Assert.True(exportPage.AutoScroll);
        Assert.True(optionsPage.AutoScroll);
        Assert.Same(appearance, orientation.Parent);
        Assert.Same(appearance, orientationSize.Parent);
        Assert.Same(appearance, face.Parent);
        Assert.Same(paths, stl.Parent);
        Assert.Same(paths, step.Parent);
        Assert.Same(export, screenshotFormat.Parent);
        Assert.Same(export, screenshotNaming.Parent);
        Assert.Same(export, stlNaming.Parent);
        Assert.Same(export, stepNaming.Parent);
        Assert.Same(options, reverseScroll.Parent);
        Assert.Same(options, lineNumbers.Parent);
        Assert.Same(options, viewportLegend.Parent);
        Assert.Same(options, preRender.Parent);
        Assert.True(appearance.RowStyles[6].Height > orientation.Font.Height);
        Assert.True(appearance.RowStyles[7].Height > orientationSize.Font.Height);
        Assert.True(appearance.RowStyles[8].Height > face.Font.Height);
        Assert.True(paths.RowStyles[2].Height > stl.Font.Height);
        Assert.True(paths.RowStyles[3].Height > step.Font.Height);
        Assert.True(export.RowStyles[1].Height > screenshotFormat.Font.Height);
        Assert.True(export.RowStyles[2].Height > screenshotNaming.Font.Height);
        Assert.True(export.RowStyles[4].Height > stlNaming.Font.Height);
        Assert.True(export.RowStyles[5].Height > stepNaming.Font.Height);
        Assert.True(options.PreferredSize.Height > viewportLegend.Font.Height);
        Assert.Same(export, maskHelpPanel.Parent);
        Assert.Same(maskHelpPanel, maskHelpTitle.Parent);
        Assert.Same(maskHelpPanel, maskDescription.Parent);
        Assert.True(maskDescription.MaximumSize.Width > 0);
        Assert.True(maskDescription.PreferredSize.Height >= maskDescription.Font.Height);
        Assert.Contains("{FILENAME}", maskDescription.Text, StringComparison.Ordinal);
        Assert.Contains("{ORDER}", maskDescription.Text, StringComparison.Ordinal);
        Assert.Contains("{PROFILE}", maskDescription.Text, StringComparison.Ordinal);
        Assert.Contains("{TEXT_4}", maskDescription.Text, StringComparison.Ordinal);
        Assert.Contains("NA", maskDescription.Text, StringComparison.Ordinal);
        Assert.True(screenshotFormat.List);
        Assert.All(
            new[] { screenshotNaming, stlNaming, stepNaming },
            select =>
            {
                Assert.False(select.List);
                Assert.True(select.AutoText);
            });
        Assert.All(
            new[]
            {
                screenshotFormat,
                screenshotNaming,
                stlNaming,
                stepNaming
            },
            select =>
            {
                Assert.False(select.ReadOnly);
                Assert.False(select.WheelModifyEnabled);
                Assert.True(select.ListAutoWidth);
                Assert.True(select.DropDownArrow);
                Assert.True(select.ClickSwitchDropdown);
                Assert.False(string.IsNullOrWhiteSpace(select.AccessibleName));
                Assert.False(string.IsNullOrWhiteSpace(select.AccessibleDescription));
            });
        Assert.Contains("PNG", screenshotFormat.AccessibleDescription, StringComparison.Ordinal);
        Assert.Contains("Classic", orientation.AccessibleDescription, StringComparison.Ordinal);
        Assert.Contains("original size", orientationSize.AccessibleDescription, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("nearest", face.AccessibleDescription, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(18)]
    public void ViewportHud_MultilineNearestFaceKeepsEveryLineInsideMeasuredHeight(
        int fontSize)
    {
        using var label = new Label
        {
            AutoSize = false,
            AutoEllipsis = false,
            Font = new Font("Segoe UI", fontSize),
            Text = "View: Custom | Mode: Translucent Blue | Ovl: On" +
                   Environment.NewLine +
                   "Nearest face: Bottom",
            UseMnemonic = false
        };

        const int availableWidth = 420;
        Size measured = MainForm.MeasureViewportHudLabel(label, availableWidth);
        Size preferred = label.GetPreferredSize(new Size(availableWidth, 0));

        Assert.Equal(availableWidth, measured.Width);
        Assert.True(measured.Height >= preferred.Height);
        Assert.True(measured.Height > label.Font.Height);
        Assert.True(
            MainForm.MeasureViewportHudUnwrappedWidth(label) >=
            label.GetPreferredSize(Size.Empty).Width);
    }

    [Theory]
    [InlineData(0, 12, 420)]
    [InlineData(1, 12, 1)]
    [InlineData(80, 12, 56)]
    [InlineData(120, 12, 96)]
    [InlineData(420, 12, 396)]
    public void ViewportHud_AvailableWidthNeverExtendsPastNarrowHost(
        int hostWidth,
        int leftInset,
        int expected)
    {
        Assert.Equal(
            expected,
            MainForm.CalculateViewportHudAvailableWidth(hostWidth, leftInset));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommandSearch_EighteenPointSearchAndShortcutColumnFit(bool compact)
    {
        var command = new UiCommand
        {
            Id = "long-shortcut",
            Text = "Long shortcut command",
            Group = "Navigation",
            Shortcut = Keys.Control | Keys.Shift | Keys.O,
            Execute = () => { }
        };
        using var form = new CommandPaletteForm(
            [command],
            new AppSettings
            {
                FontSize = 18,
                UiDensity = compact ? "Compact" : "Comfortable",
                ThemeMode = "Dark"
            });
        form.PerformLayout();

        TableLayoutPanel root = GetField<TableLayoutPanel>(form, "rootLayout");
        AntdUI.Input search = GetField<AntdUI.Input>(form, "searchBox");
        AntdUI.Column group = GetField<AntdUI.Column>(form, "groupColumn");
        AntdUI.Column commandColumn = GetField<AntdUI.Column>(form, "commandColumn");
        AntdUI.Column shortcut = GetField<AntdUI.Column>(form, "shortcutColumn");
        int groupWidth = ParseColumnWidth(group.Width);
        int commandWidth = ParseColumnWidth(commandColumn.Width);
        int shortcutWidth = ParseColumnWidth(shortcut.Width);
        int measuredShortcut = TextRenderer.MeasureText(
            "Ctrl+Shift+O",
            form.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        int measuredTextHeight = TextRenderer.MeasureText(
            "Ag",
            search.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        Assert.True(shortcutWidth > measuredShortcut);
        Assert.True(form.MinimumSize.Width >= groupWidth + commandWidth + shortcutWidth);
        Assert.True(root.RowStyles[0].Height - search.Margin.Vertical > measuredTextHeight);
        Assert.True(search.MinimumSize.Height > measuredTextHeight);
    }

    [Theory]
    [InlineData(false, 96)]
    [InlineData(true, 96)]
    [InlineData(false, 192)]
    public void DstvLineNumberWidth_ContainsMeasuredDigits(
        bool compact,
        int dpi)
    {
        const int measuredSixDigitWidth = 92;

        int width = DSTVFileReader.CalculateLineNumberColumnWidth(
            measuredSixDigitWidth,
            compact,
            dpi);

        Assert.True(width > measuredSixDigitWidth);
    }

    [Fact]
    public void DstvReader_RecalculatesNumberColumnFromDisplayedLineCount()
    {
        using var reader = new DSTVFileReader
        {
            Font = new Font("Segoe UI", 18f)
        };
        ThemePalette palette = ThemeManager.GetPalette(new AppSettings { ThemeMode = "Dark" });
        reader.ApplyTheme(palette, compact: false);
        reader.SetLines(Enumerable.Repeat("ST", 1_000));
        reader.PerformLayout();

        AntdUI.Table table = GetField<AntdUI.Table>(reader, "linesListView");
        int configuredWidth = ParseColumnWidth(table.Columns[0].Width);
        int measuredNumber = TextRenderer.MeasureText(
            "1000",
            reader.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;

        Assert.True(configuredWidth > measuredNumber);
    }

    private static T GetField<T>(object owner, string name) where T : class
    {
        FieldInfo field = owner.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing field '{name}'.");
        return Assert.IsAssignableFrom<T>(field.GetValue(owner));
    }

    private static IEnumerable<Control> EnumerateControls(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control descendant in EnumerateControls(child))
            {
                yield return descendant;
            }
        }
    }

    private static T GetValueField<T>(object owner, string fieldName) where T : struct
    {
        FieldInfo field = owner.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing field '{fieldName}'.");
        return Assert.IsType<T>(field.GetValue(owner));
    }

    private static Message CreateMouseWheelMessage(
        IntPtr targetHandle,
        int wheelDelta,
        Point screenPoint)
    {
        const int wmMouseWheel = 0x020A;
        long packedWheelDelta = (long)(ushort)(short)wheelDelta << 16;
        int packedPoint = (screenPoint.X & 0xFFFF) |
            ((screenPoint.Y & 0xFFFF) << 16);
        return Message.Create(
            targetHandle,
            wmMouseWheel,
            new IntPtr(packedWheelDelta),
            new IntPtr(packedPoint));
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
            Name = "DSTVER Settings wheel integration test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(
            thread.Join(TimeSpan.FromSeconds(20)),
            "Settings wheel integration test did not complete within 20 seconds.");
        if (failure is not null)
        {
            throw new AggregateException(
                "Settings wheel integration test failed.",
                failure);
        }
    }

    private static int ParseColumnWidth(string? width)
    {
        Assert.False(string.IsNullOrWhiteSpace(width));
        return int.Parse(width!, System.Globalization.CultureInfo.InvariantCulture);
    }
}
