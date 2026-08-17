using System.Drawing;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class ThemedDialogLayoutTests
{
    [Theory]
    [InlineData(8, "Compact", "Clear all")]
    [InlineData(18, "Compact", "Clear all")]
    [InlineData(8, "Comfortable", "Clear all")]
    [InlineData(18, "Comfortable", "Clear all")]
    [InlineData(8, "Compact", "Choose output file")]
    [InlineData(18, "Compact", "Choose output file")]
    [InlineData(8, "Comfortable", "Choose output file")]
    [InlineData(18, "Comfortable", "Choose output file")]
    public void ConfirmationButtons_AutoSizePastTheirMeasuredEnglishCaptions(
        int fontSize,
        string density,
        string acceptText)
    {
        ThemeContext theme = ThemeManager.GetContext(new AppSettings
        {
            FontSize = fontSize,
            UiDensity = density
        });
        using Font font = theme.CreateFont();
        using var owner = new Form
        {
            Font = font,
            Size = new Size(1100, 760)
        };
        AntdUI.Modal.Config config = ThemedDialog.CreateConfig(
            owner,
            "Confirm action",
            "This operation keeps the source NC1 file on disk and preserves the previous immutable snapshot.",
            AntdUI.TType.Info,
            acceptText,
            "Cancel");
        using var accept = new AntdUI.Button { Text = acceptText };
        using var cancel = new AntdUI.Button { Text = "Cancel" };

        Assert.NotNull(config.OnButtonStyle);
        config.OnButtonStyle!("ok", accept);
        config.OnButtonStyle!("cancel", cancel);

        AssertButtonContainsCaption(accept);
        AssertButtonContainsCaption(cancel);
        AssertOutlinedDefaultButtonContrast(cancel);
        Assert.Equal(AntdUI.TAutoSize.None, accept.AutoSizeMode);
        Assert.Equal(AntdUI.TAutoSize.None, cancel.AutoSizeMode);
        Assert.True(config.BtnHeight > accept.MinimumSize.Height);
        Assert.True(config.BtnHeight > cancel.MinimumSize.Height);
        Assert.True(config.Width >= config.MinimumSize!.Value.Width);
        int dpi = Math.Max(96, owner.DeviceDpi);
        int outerPadding = (int)Math.Ceiling(24 * dpi / 96f);
        int buttonGap = (int)Math.Ceiling(8 * dpi / 96f);
        Assert.True(
            config.Width >=
            accept.MinimumSize.Width + cancel.MinimumSize.Width + buttonGap + (outerPadding * 2));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    [InlineData(192)]
    public void ConfirmationButtonMetrics_ScalePaddingAndHeightWithDpi(int dpi)
    {
        var measuredCaption = new Size(142, 30);

        Size result = ThemedDialog.CalculateButtonMinimumSize(measuredCaption, dpi);
        int horizontalPadding = (int)Math.Ceiling(40 * dpi / 96f);
        int verticalPadding = (int)Math.Ceiling(14 * dpi / 96f);

        Assert.True(result.Width >= measuredCaption.Width + horizontalPadding);
        Assert.True(result.Height >= measuredCaption.Height + verticalPadding);
    }

    private static void AssertButtonContainsCaption(AntdUI.Button button)
    {
        Size measured = TextRenderer.MeasureText(
            button.Text,
            button.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        Assert.False(button.AutoEllipsis);
        Assert.Equal(ContentAlignment.MiddleCenter, button.TextAlign);
        Assert.True(button.MinimumSize.Width >= measured.Width + 32);
        Assert.True(button.MinimumSize.Height > measured.Height);
        Assert.Equal(button.MinimumSize, button.Size);
    }

    private static void AssertOutlinedDefaultButtonContrast(AntdUI.Button button)
    {
        Assert.Equal(AntdUI.TTypeMini.Default, button.Type);
        Assert.True(button.BorderWidth > 0f);
        Color surface = button.DefaultBack.GetValueOrDefault(
            button.BackColor.GetValueOrDefault());
        Assert.True(ThemeManager.GetContrastRatio(
            button.ForeColor.GetValueOrDefault(),
            surface) >= UiStyler.MinimumButtonTextContrast);
        // AntdUI's Default/outlined paint path renders these Back* values as
        // the hover/pressed caption and border colors over the unchanged surface.
        Assert.True(ThemeManager.GetContrastRatio(
            button.BackHover.GetValueOrDefault(),
            surface) >= UiStyler.MinimumButtonTextContrast);
        Assert.True(ThemeManager.GetContrastRatio(
            button.BackActive.GetValueOrDefault(),
            surface) >= UiStyler.MinimumButtonTextContrast);
    }
}
