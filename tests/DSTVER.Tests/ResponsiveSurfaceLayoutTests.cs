using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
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

        Assert.Equal(SettingsForm.DefaultLogicalClientSize, form.ClientSize);
        Assert.Equal(AutoScaleMode.Dpi, form.AutoScaleMode);
        Assert.Equal(FormBorderStyle.Sizable, form.FormBorderStyle);
        Assert.True(form.MinimumSize.Width <= form.Width);
        Assert.True(form.MinimumSize.Height <= form.Height);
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
            GetField<AntdUI.TabPage>(form, "interactionTab"),
            GetField<AntdUI.TabPage>(form, "workspaceTab")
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
        AntdUI.Select orientation = GetField<AntdUI.Select>(form, "orientationWidgetCombo");
        AntdUI.Select orientationSize = GetField<AntdUI.Select>(form, "orientationWidgetSizeCombo");
        AntdUI.Checkbox face = GetField<AntdUI.Checkbox>(form, "showFaceCheckBox");
        AntdUI.Input stl = GetField<AntdUI.Input>(form, "stlPathTextBox");
        AntdUI.Input step = GetField<AntdUI.Input>(form, "stepPathTextBox");
        AntdUI.Select screenshotFormat = GetField<AntdUI.Select>(form, "screenshotFormatCombo");
        AntdUI.Select screenshotNaming = GetField<AntdUI.Select>(form, "screenshotNamingMaskCombo");
        AntdUI.Select stlNaming = GetField<AntdUI.Select>(form, "stlNamingMaskCombo");
        AntdUI.Select stepNaming = GetField<AntdUI.Select>(form, "stepNamingMaskCombo");
        TableLayoutPanel maskHelpPanel = GetField<TableLayoutPanel>(form, "exportMaskHelpPanel");
        Label maskHelpTitle = GetField<Label>(form, "exportMaskHelpTitleLabel");
        Label maskDescription = GetField<Label>(form, "exportMaskDescriptionLabel");
        AntdUI.TabPage appearancePage = GetField<AntdUI.TabPage>(form, "appearanceTab");
        AntdUI.TabPage pathsPage = GetField<AntdUI.TabPage>(form, "pathsTab");
        AntdUI.TabPage exportPage = GetField<AntdUI.TabPage>(form, "exportTab");

        Assert.Equal(11, appearance.RowCount);
        Assert.Equal(4, paths.RowCount);
        Assert.Equal(7, export.RowCount);
        Assert.True(appearancePage.AutoScroll);
        Assert.True(pathsPage.AutoScroll);
        Assert.True(exportPage.AutoScroll);
        Assert.Same(appearance, orientation.Parent);
        Assert.Same(appearance, orientationSize.Parent);
        Assert.Same(appearance, face.Parent);
        Assert.Same(paths, stl.Parent);
        Assert.Same(paths, step.Parent);
        Assert.Same(export, screenshotFormat.Parent);
        Assert.Same(export, screenshotNaming.Parent);
        Assert.Same(export, stlNaming.Parent);
        Assert.Same(export, stepNaming.Parent);
        Assert.True(appearance.RowStyles[6].Height > orientation.Font.Height);
        Assert.True(appearance.RowStyles[7].Height > orientationSize.Font.Height);
        Assert.True(appearance.RowStyles[8].Height > face.Font.Height);
        Assert.True(paths.RowStyles[2].Height > stl.Font.Height);
        Assert.True(paths.RowStyles[3].Height > step.Font.Height);
        Assert.True(export.RowStyles[1].Height > screenshotFormat.Font.Height);
        Assert.True(export.RowStyles[2].Height > screenshotNaming.Font.Height);
        Assert.True(export.RowStyles[4].Height > stlNaming.Font.Height);
        Assert.True(export.RowStyles[5].Height > stepNaming.Font.Height);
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
                Assert.True(select.List);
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

    private static int ParseColumnWidth(string? width)
    {
        Assert.False(string.IsNullOrWhiteSpace(width));
        return int.Parse(width!, System.Globalization.CultureInfo.InvariantCulture);
    }
}
