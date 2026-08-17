using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class ModernStatusBarTests
{
    [Theory]
    [InlineData(8, "Compact", 320)]
    [InlineData(18, "Compact", 320)]
    [InlineData(8, "Comfortable", 900)]
    [InlineData(18, "Comfortable", 900)]
    [InlineData(8, "Comfortable", 1800)]
    [InlineData(18, "Comfortable", 1800)]
    public void ActiveProgress_ContainsEveryPrioritySurface(
        int fontSize,
        string density,
        int width)
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Light",
            FontSize = fontSize,
            UiDensity = density
        });
        using var statusBar = new ModernStatusBar
        {
            Size = new Size(width, 32)
        };

        statusBar.ApplyTheme(theme);
        statusBar.Message =
            "Generating detailed geometry while the current preview remains available for navigation.";
        statusBar.SetLifecycle("PROCESSING ERROR");
        statusBar.ShowProgress(
            "Processing imported parts 123/1,000 · a-long-part-name-that-must-remain-readable.nc1",
            1d);
        PerformAllLayouts(statusBar);

        TableLayoutPanel layout = GetField<TableLayoutPanel>(statusBar, "layout");
        TableLayoutPanel progressLayout = GetField<TableLayoutPanel>(statusBar, "progressLayout");
        Label message = GetField<Label>(statusBar, "messageLabel");
        Label lifecycle = GetField<Label>(statusBar, "lifecycleLabel");
        Label stage = GetField<Label>(statusBar, "progressLabel");
        AntdUI.Progress progress = GetField<AntdUI.Progress>(statusBar, "progress");

        Assert.Equal("100%", progress.Text);
        Assert.True(progress.UseSystemText);
        Assert.False(message.AutoEllipsis);
        Assert.False(lifecycle.AutoEllipsis);
        Assert.False(stage.AutoEllipsis);
        AssertContained(layout, message);
        AssertContained(layout, lifecycle);
        AssertContained(layout, progressLayout);
        AssertContained(progressLayout, stage);
        AssertContained(progressLayout, progress);
        AssertWrappedTextFits(message);
        AssertWrappedTextFits(lifecycle);
        AssertWrappedTextFits(stage);

        Size progressText = TextRenderer.MeasureText(
            "100%",
            progress.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        Assert.True(progress.ClientSize.Width >= progressText.Width);
        Assert.True(progress.ClientSize.Height >= progressText.Height);
        Assert.True(statusBar.Height >= layout.Height + statusBar.Padding.Vertical);
    }

    [Fact]
    public void NarrowWidth_StacksLifecycleAndProgressWithoutDiscardingText()
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Dark",
            FontSize = 18,
            UiDensity = "Comfortable"
        });
        using var statusBar = new ModernStatusBar
        {
            Size = new Size(320, 32)
        };

        statusBar.ApplyTheme(theme);
        statusBar.Message = "The selected part is processing in the background.";
        statusBar.SetLifecycle("PROCESSING ERROR");
        statusBar.ShowProgress("Processing imported parts 123/1,000");
        PerformAllLayouts(statusBar);

        TableLayoutPanel layout = GetField<TableLayoutPanel>(statusBar, "layout");
        TableLayoutPanel progressLayout = GetField<TableLayoutPanel>(statusBar, "progressLayout");
        Label lifecycle = GetField<Label>(statusBar, "lifecycleLabel");
        Label stage = GetField<Label>(statusBar, "progressLabel");
        AntdUI.Progress progress = GetField<AntdUI.Progress>(statusBar, "progress");

        Assert.Equal(1, layout.GetPositionFromControl(lifecycle).Row);
        Assert.Equal(1, progressLayout.GetPositionFromControl(progress).Row);
        Assert.Equal("Working", progress.Text);
        Assert.True(progress.Loading);
        AssertWrappedTextFits(lifecycle);
        AssertWrappedTextFits(stage);
        AssertContained(progressLayout, progress);
    }

    [Fact]
    public void WideWidth_KeepsCompactSingleRowsWhenEverythingFits()
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Light",
            FontSize = 8,
            UiDensity = "Compact"
        });
        using var statusBar = new ModernStatusBar
        {
            Size = new Size(1400, 32)
        };

        statusBar.ApplyTheme(theme);
        statusBar.SetLifecycle("PROCESSING");
        statusBar.ShowProgress("Processing geometry", 0.2d);
        PerformAllLayouts(statusBar);

        TableLayoutPanel layout = GetField<TableLayoutPanel>(statusBar, "layout");
        TableLayoutPanel progressLayout = GetField<TableLayoutPanel>(statusBar, "progressLayout");
        Label lifecycle = GetField<Label>(statusBar, "lifecycleLabel");
        AntdUI.Progress progress = GetField<AntdUI.Progress>(statusBar, "progress");

        Assert.Equal(0, layout.GetPositionFromControl(lifecycle).Row);
        Assert.Equal(0, progressLayout.GetPositionFromControl(progress).Row);
        Assert.Equal("20%", progress.Text);
    }

    [Fact]
    public void ResizeTransition_ReflowsAndReturnsToCompactHeight()
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Dark",
            FontSize = 18,
            UiDensity = "Comfortable"
        });
        using var statusBar = new ModernStatusBar
        {
            Size = new Size(1400, 32)
        };

        statusBar.ApplyTheme(theme);
        statusBar.SetLifecycle("PROCESSING ERROR");
        statusBar.ShowProgress(
            "Processing imported parts 123/1,000 · a-long-part-name-that-must-remain-readable.nc1",
            0.42d);
        PerformAllLayouts(statusBar);
        int wideHeight = statusBar.Height;

        statusBar.Width = 320;
        PerformAllLayouts(statusBar);
        int narrowHeight = statusBar.Height;

        statusBar.Width = 1400;
        PerformAllLayouts(statusBar);

        TableLayoutPanel layout = GetField<TableLayoutPanel>(statusBar, "layout");
        TableLayoutPanel progressLayout = GetField<TableLayoutPanel>(statusBar, "progressLayout");
        Label lifecycle = GetField<Label>(statusBar, "lifecycleLabel");
        AntdUI.Progress progress = GetField<AntdUI.Progress>(statusBar, "progress");

        Assert.True(narrowHeight > wideHeight);
        Assert.Equal(wideHeight, statusBar.Height);
        Assert.Equal(0, layout.GetPositionFromControl(lifecycle).Row);
        Assert.Equal(0, progressLayout.GetPositionFromControl(progress).Row);
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void AutoSizeHostRowExpandsToTheAdaptiveFooterHeight(string themeMode)
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = themeMode,
            FontSize = 18,
            UiDensity = "Comfortable"
        });
        using var root = new TableLayoutPanel
        {
            Size = new Size(420, 360),
            ColumnCount = 1,
            RowCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        using var content = new Panel { Dock = DockStyle.Fill };
        using var statusBar = new ModernStatusBar { Dock = DockStyle.Fill };
        root.Controls.Add(content, 0, 0);
        root.Controls.Add(statusBar, 0, 1);

        root.CreateControl();
        root.PerformLayout();
        statusBar.ApplyTheme(theme);
        statusBar.Message = "The selected part remains available while detailed geometry is built.";
        statusBar.SetLifecycle("PROCESSING ERROR");
        statusBar.ShowProgress(
            "Processing_" + new string('W', 80) + ".nc1",
            0.99d);
        PerformAllLayouts(statusBar);
        root.PerformLayout();
        PerformAllLayouts(statusBar);
        root.PerformLayout();

        int footerRowHeight = root.GetRowHeights()[1];
        Assert.True(footerRowHeight >= statusBar.Height);
        Assert.True(statusBar.Bottom <= root.ClientSize.Height);
        Assert.Equal("99%", GetField<AntdUI.Progress>(statusBar, "progress").Text);
        AssertWrappedTextFits(GetField<Label>(statusBar, "progressLabel"));
    }

    private static void PerformAllLayouts(ModernStatusBar statusBar)
    {
        statusBar.CreateControl();
        statusBar.PerformLayout();
        GetField<TableLayoutPanel>(statusBar, "layout").PerformLayout();
        GetField<TableLayoutPanel>(statusBar, "progressLayout").PerformLayout();
    }

    private static void AssertContained(Control parent, Control child)
    {
        Assert.True(child.Left >= parent.Padding.Left);
        Assert.True(child.Top >= parent.Padding.Top);
        Assert.True(child.Right <= parent.ClientSize.Width - parent.Padding.Right);
        Assert.True(child.Bottom <= parent.ClientSize.Height - parent.Padding.Bottom);
    }

    private static void AssertWrappedTextFits(Label label)
    {
        int width = Math.Max(1, label.ClientSize.Width - label.Padding.Horizontal);
        Size measured = TextRenderer.MeasureText(
            string.IsNullOrEmpty(label.Text) ? " " : label.Text,
            label.Font,
            new Size(width, int.MaxValue),
            TextFormatFlags.WordBreak |
            TextFormatFlags.TextBoxControl |
            TextFormatFlags.NoPadding);
        Assert.True(
            label.ClientSize.Height - label.Padding.Vertical >= measured.Height,
            $"Label '{label.Text}' has client {label.ClientSize} but needs {measured} at width {width}.");
    }

    private static T GetField<T>(object instance, string name) where T : class
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (T)field.GetValue(instance)!;
    }
}
