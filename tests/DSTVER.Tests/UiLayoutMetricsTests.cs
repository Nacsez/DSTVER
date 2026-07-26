using System.Drawing;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class UiLayoutMetricsTests
{
    [Fact]
    public void CommandButtonWidth_ContainsMeasuredLongLabel()
    {
        Size measuredText = new(214, 27);

        Size result = UiLayoutMetrics.CalculateCommandButtonSize(
            measuredText,
            new Size(40, 40),
            hasImage: true,
            compact: false,
            fontScale: 1.8f);

        Assert.True(result.Width > measuredText.Width);
        Assert.True(result.Height >= measuredText.Height + 40);
    }

    [Fact]
    public void CommandButtonWidth_GrowsWithLabelInsteadOfClippingAtGenericWidth()
    {
        Size shortLabel = UiLayoutMetrics.CalculateCommandButtonSize(
            new Size(48, 18),
            Size.Empty,
            hasImage: false,
            compact: true,
            fontScale: 1f);
        Size longLabel = UiLayoutMetrics.CalculateCommandButtonSize(
            new Size(168, 18),
            Size.Empty,
            hasImage: false,
            compact: true,
            fontScale: 1f);

        Assert.True(longLabel.Width > shortLabel.Width);
        Assert.True(longLabel.Width > 168);
    }

    [Fact]
    public void VerticalStack_IncludesFourthHudRowWithoutOverlap()
    {
        Size[] labels =
        [
            new Size(250, 20),
            new Size(130, 20),
            new Size(360, 20),
            new Size(220, 24)
        ];

        VerticalStackLayout result = UiLayoutMetrics.CalculateVerticalStack(
            labels,
            padding: 10,
            gap: 5,
            minimumWidth: 260,
            maximumWidth: 320);

        Assert.Equal(4, result.ItemBounds.Count);
        Assert.Equal(320, result.ContainerSize.Width);
        for (int index = 1; index < result.ItemBounds.Count; index++)
        {
            Assert.True(
                result.ItemBounds[index].Top >= result.ItemBounds[index - 1].Bottom + 5);
        }

        Assert.True(result.ContainerSize.Height >= result.ItemBounds[3].Bottom + 10);
        Assert.All(
            result.ItemBounds,
            bounds => Assert.True(bounds.Right <= result.ContainerSize.Width - 10));
    }

    [Theory]
    [InlineData(15, 5, 30, 30)]
    [InlineData(25, 5, 30, 35)]
    [InlineData(40, 8, 30, 56)]
    public void TextControlHeight_UsesMeasuredTextAndPadding(
        int textHeight,
        int verticalPadding,
        int minimumHeight,
        int expected)
    {
        Assert.Equal(
            expected,
            UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                verticalPadding,
                minimumHeight));
    }

    [Theory]
    [InlineData(25, 14, 12, 2, 40, 53)]
    [InlineData(32, 14, 12, 2, 40, 60)]
    public void OccupiedTextControlHeight_IncludesStylePaddingMarginAndBorder(
        int textHeight,
        int contentPaddingVertical,
        int externalMarginVertical,
        int borderHeight,
        int minimumHeight,
        int expected)
    {
        Assert.Equal(
            expected,
            UiLayoutMetrics.CalculateOccupiedTextControlHeight(
                textHeight,
                contentPaddingVertical,
                externalMarginVertical,
                borderHeight,
                minimumHeight));
    }

    [Fact]
    public void TextControlWidth_ReservesPaddingAndHeaderChrome()
    {
        int width = UiLayoutMetrics.CalculateTextControlWidth(
            measuredTextWidth: 196,
            horizontalPadding: 16,
            chromeWidth: 22,
            minimumWidth: 72);

        Assert.Equal(234, width);
    }

    [Fact]
    public void SupportedFontDensityAndDpiMatrix_ContainsMeasuredCaptionsAndHeaders()
    {
        int[] fontSizes = [8, 13, 18];
        int[] dpis = [96, 144, 192];
        bool[] densities = [false, true];
        string[] commandCaptions =
        [
            "Reload & Reprocess",
            "Validated STL (Beta)",
            "Faceted STEP (Beta)",
            "Command Search"
        ];
        string[] headerCaptions =
        [
            "Header Info",
            "DSTV source search",
            "Selected line details",
            "Validation status"
        ];

        foreach (int fontSize in fontSizes)
        foreach (int dpi in dpis)
        foreach (bool compact in densities)
        {
            float scale = fontSize / 10f * dpi / 96f;
            int measuredTextHeight = (int)Math.Ceiling(fontSize * dpi / 72f * 1.35f);

            foreach (string caption in commandCaptions)
            {
                int measuredTextWidth = (int)Math.Ceiling(
                    caption.Length * fontSize * dpi / 96f * 0.62f);
                Size button = UiLayoutMetrics.CalculateCommandButtonSize(
                    new Size(measuredTextWidth, measuredTextHeight),
                    new Size(
                        (int)Math.Ceiling(28 * dpi / 96f),
                        (int)Math.Ceiling(28 * dpi / 96f)),
                    hasImage: true,
                    compact,
                    scale);

                Assert.True(
                    button.Width > measuredTextWidth,
                    $"{caption}; font={fontSize}; dpi={dpi}; compact={compact}");
                Assert.True(
                    button.Height > measuredTextHeight,
                    $"{caption}; font={fontSize}; dpi={dpi}; compact={compact}");
            }

            foreach (string caption in headerCaptions)
            {
                int measuredTextWidth = (int)Math.Ceiling(
                    caption.Length * fontSize * dpi / 96f * 0.62f);
                int width = UiLayoutMetrics.CalculateTextControlWidth(
                    measuredTextWidth,
                    horizontalPadding: (int)Math.Ceiling(16 * dpi / 96f),
                    chromeWidth: (int)Math.Ceiling(22 * dpi / 96f),
                    minimumWidth: 72);
                int height = UiLayoutMetrics.CalculateTextControlHeight(
                    measuredTextHeight,
                    verticalPadding: (int)Math.Ceiling(6 * dpi / 96f),
                    minimumHeight: 28);

                Assert.True(
                    width > measuredTextWidth,
                    $"{caption}; font={fontSize}; dpi={dpi}; compact={compact}");
                Assert.True(
                    height > measuredTextHeight,
                    $"{caption}; font={fontSize}; dpi={dpi}; compact={compact}");
            }
        }
    }
}
