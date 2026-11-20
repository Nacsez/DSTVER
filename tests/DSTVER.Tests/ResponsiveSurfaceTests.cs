using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ResponsiveSurfaceTests
{
    [Theory]
    [InlineData(8, "Compact")]
    [InlineData(18, "Compact")]
    [InlineData(8, "Comfortable")]
    [InlineData(18, "Comfortable")]
    public void StatusBar_AllocatesSeparateMeasuredProgressRow(
        int fontSize,
        string density)
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            ThemeMode = "Dark",
            FontSize = fontSize,
            UiDensity = density
        });
        using var statusBar = new ModernStatusBar { Width = 900 };

        statusBar.ApplyTheme(theme);
        int idleHeight = statusBar.Height;
        statusBar.Message =
            "Generating detailed geometry from the immutable source snapshot while the preview remains usable.";
        statusBar.ShowProgress(
            "Parts 3/15 · 0008-PL0001__DNA__B_196-451X12-7-PL__L282p824.nc1",
            0.2d);
        statusBar.PerformLayout();

        TableLayoutPanel progressLayout = GetField<TableLayoutPanel>(statusBar, "progressLayout");
        Label messageLabel = GetField<Label>(statusBar, "messageLabel");
        Label progressLabel = GetField<Label>(statusBar, "progressLabel");

        Assert.True(progressLayout.Visible);
        Assert.False(messageLabel.AutoEllipsis);
        Assert.False(progressLabel.AutoEllipsis);
        Assert.True(progressLabel.MinimumSize.Width > 0);
        Assert.True(progressLabel.MinimumSize.Height >= progressLabel.Font.Height);
        Assert.True(statusBar.Height > idleHeight);

        statusBar.HideProgress();

        Assert.False(progressLayout.Visible);
        Assert.True(statusBar.Height >= messageLabel.MinimumSize.Height + statusBar.Padding.Vertical);
    }

    [Theory]
    [InlineData(8f)]
    [InlineData(18f)]
    public void ModalConfig_DerivesFontWrappingAndButtonsFromOwner(float fontSize)
    {
        using var owner = new Form
        {
            Font = new Font("Segoe UI", fontSize),
            Size = new Size(1000, 700)
        };
        string message =
            "Processing could not complete for a source file with a long descriptive name. " +
            "The previous immutable snapshot remains available and no destination was replaced.";

        AntdUI.Modal.Config config = ThemedDialog.CreateConfig(
            owner,
            "Processing message",
            message,
            AntdUI.TType.Warn,
            "Continue processing",
            "Cancel safely");

        int textHeight = TextRenderer.MeasureText(
            "Ag",
            owner.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        Font configFont = Assert.IsAssignableFrom<Font>(config.Font);
        Font okFont = Assert.IsAssignableFrom<Font>(config.OkFont);
        Assert.Equal(owner.Font.SizeInPoints, configFont.SizeInPoints);
        Assert.Equal(owner.Font.SizeInPoints, okFont.SizeInPoints);
        Assert.True(config.Width >= config.MinimumSize!.Value.Width);
        Assert.True(config.BtnHeight > textHeight);
        Assert.True(config.ContentPadding.Width > 0);
        Assert.True(config.ContentPadding.Height > 0);
        Assert.True(config.UseIconPadding);
        Assert.True(config.Resizable);

        using var button = new AntdUI.Button { Text = "Continue processing" };
        Assert.NotNull(config.OnButtonStyle);
        config.OnButtonStyle!("ok", button);
        int measuredCaption = TextRenderer.MeasureText(
            button.Text,
            button.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
        Assert.False(button.AutoEllipsis);
        Assert.True(button.MinimumSize.Width > measuredCaption);
        Assert.Equal(button.MinimumSize, button.Size);
        Assert.True(button.MinimumSize.Height > textHeight);
        Assert.True(config.BtnHeight > button.MinimumSize.Height);

        AntdUI.Message.Config toast = ThemedDialog.CreateToastConfig(
            owner,
            message,
            AntdUI.TType.Success,
            3);
        Assert.Equal(owner.Font.SizeInPoints, Assert.IsAssignableFrom<Font>(toast.Font).SizeInPoints);
        Assert.True(toast.MaxWidth.GetValueOrDefault() > 0);
        Assert.True(toast.Padding.Width > 0);
        Assert.True(toast.Padding.Height > 0);
        Assert.True(toast.ShowInWindow == true);
    }

    [Fact]
    public void StatusBar_LargeProgressMinimumDoesNotPreventLaterCompactShrink()
    {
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
        using var statusBar = new ModernStatusBar { Width = 900 };

        statusBar.ApplyTheme(largeTheme);
        statusBar.ShowProgress("Parts 12/120 · a-long-part-name-that-remains-readable.nc1", 0.1d);
        int largeProgressHeight = statusBar.Height;

        statusBar.HideProgress();
        statusBar.ApplyTheme(smallTheme);

        Assert.True(statusBar.Height < largeProgressHeight);
        Assert.Equal(statusBar.Height, statusBar.MinimumSize.Height);
    }

    [Theory]
    [InlineData(8, "Compact")]
    [InlineData(18, "Compact")]
    [InlineData(8, "Comfortable")]
    [InlineData(18, "Comfortable")]
    public void PartsList_BannerFooterAndCommandsContainMeasuredText(
        int fontSize,
        string density)
    {
        string dialogIni = Directory.CreateTempSubdirectory("dstver-parts-layout-").FullName;
        try
        {
            using var iniScope = SettingsManager.UseIniDirectoryForTests(dialogIni);
            using var form = new PartsListForm(
                new AppSettings
                {
                    FontSize = fontSize,
                    UiDensity = density,
                    ThemeMode = "Dark"
                },
                Path.Combine(dialogIni, "settings.ini"))
            {
                Size = new Size(1000, 700)
            };
            form.PerformLayout();

            Panel bannerPanel = GetField<Panel>(form, "bannerPanel");
            Label bannerLabel = GetField<Label>(form, "bannerLabel");
            Panel footerPanel = GetField<Panel>(form, "footerPanel");
            Label footerSummary = GetField<Label>(form, "footerSummaryLabel");
            FlowLayoutPanel commandStrip = GetField<FlowLayoutPanel>(form, "commandStrip");

            Assert.False(bannerLabel.AutoEllipsis);
            Assert.True(bannerPanel.Height >= bannerLabel.Font.Height + bannerLabel.Padding.Vertical);
            Assert.True(footerPanel.Height >= footerSummary.Font.Height + footerPanel.Padding.Vertical);
            Assert.True(commandStrip.AutoScroll);
            foreach (AntdUI.Button button in commandStrip.Controls.OfType<AntdUI.Button>())
            {
                Size measured = TextRenderer.MeasureText(
                    button.Text,
                    button.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                Assert.False(button.AutoEllipsis);
                Assert.True(button.Width > measured.Width);
                Assert.True(button.Height > measured.Height);
            }
        }
        finally { Directory.Delete(dialogIni, recursive: true); }
    }

    [Fact]
    public void PartsListAndMainWorkspace_UseWrappingMeasuredResponsiveSurfaces()
    {
        string partsList = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "PartsListForm.cs"));
        string settings = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Settings.cs"));
        string designer = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Designer.cs"));
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));

        Assert.Contains("UpdateBannerHeight", partsList, StringComparison.Ordinal);
        Assert.Contains("TextFormatFlags.WordBreak", partsList, StringComparison.Ordinal);
        Assert.Contains("CalculateTextControlHeight", partsList, StringComparison.Ordinal);
        Assert.Contains("AutoEllipsis = false", partsList, StringComparison.Ordinal);
        Assert.Contains("leftPaneLayout.RowCount = 2", designer, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.Dock = DockStyle.Fill", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("importQueueListBox", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("exportButtonsFlow", designer, StringComparison.Ordinal);
        Assert.Contains("labels[index].AutoEllipsis = false", settings, StringComparison.Ordinal);
        Assert.Contains("propertiesTextHeight", settings, StringComparison.Ordinal);
        Assert.Contains("bool compactRibbon = theme.Compact;", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("toggle-command-mode", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("ToggleCommandBarMode", commands, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "CompactCommandBar = appSettings.UseCompactCommandBar",
            settings,
            StringComparison.Ordinal);

        string status = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Status.cs"));
        Assert.DoesNotContain("appSettings.ShowStatusHints", status, StringComparison.Ordinal);
        Assert.Contains("statusBar.Message = message;", status, StringComparison.Ordinal);
        Assert.Contains("commandStrip.MinimumSize = Size.Empty", commands, StringComparison.Ordinal);
    }

    private static T GetField<T>(object instance, string name) where T : class
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (T)field.GetValue(instance)!;
    }

}
