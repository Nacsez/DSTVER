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
            GetField<AntdUI.TabPage>(form, "interactionTab"),
            GetField<AntdUI.TabPage>(form, "workspaceTab")
        ];

        Assert.True(root.RowStyles[1].Height >= save.Height + footer.Padding.Vertical);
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
        Assert.Contains("footer", preRender.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            settingsToolTip.GetToolTip(preRenderCheckBox),
            preRenderCheckBox.AccessibleDescription);
        Assert.Contains("Memory use grows", preRenderCheckBox.AccessibleDescription);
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
        AntdUI.Select orientation = GetField<AntdUI.Select>(form, "orientationWidgetCombo");
        AntdUI.Checkbox face = GetField<AntdUI.Checkbox>(form, "showFaceCheckBox");
        AntdUI.Input stl = GetField<AntdUI.Input>(form, "stlPathTextBox");
        AntdUI.Input step = GetField<AntdUI.Input>(form, "stepPathTextBox");
        AntdUI.TabPage appearancePage = GetField<AntdUI.TabPage>(form, "appearanceTab");
        AntdUI.TabPage pathsPage = GetField<AntdUI.TabPage>(form, "pathsTab");

        Assert.Equal(10, appearance.RowCount);
        Assert.Equal(4, paths.RowCount);
        Assert.True(appearancePage.AutoScroll);
        Assert.True(pathsPage.AutoScroll);
        Assert.Same(appearance, orientation.Parent);
        Assert.Same(appearance, face.Parent);
        Assert.Same(paths, stl.Parent);
        Assert.Same(paths, step.Parent);
        Assert.True(appearance.RowStyles[6].Height > orientation.Font.Height);
        Assert.True(appearance.RowStyles[7].Height > face.Font.Height);
        Assert.True(paths.RowStyles[2].Height > stl.Font.Height);
        Assert.True(paths.RowStyles[3].Height > step.Font.Height);
        Assert.Contains("Classic", orientation.AccessibleDescription, StringComparison.Ordinal);
        Assert.Contains("nearest", face.AccessibleDescription, StringComparison.OrdinalIgnoreCase);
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
