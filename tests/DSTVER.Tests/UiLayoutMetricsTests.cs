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

    [Theory]
    [InlineData(100, 60, 20, 20)]
    [InlineData(101, 60, 20, 21)]
    [InlineData(40, 60, 0, 0)]
    public void VerticalCenterInsets_BalanceCompleteContentBlock(
        int availableHeight,
        int contentHeight,
        int expectedTop,
        int expectedBottom)
    {
        VerticalCenterInsets result = UiLayoutMetrics.CalculateVerticalCenterInsets(
            availableHeight,
            contentHeight);

        Assert.Equal(expectedTop, result.Top);
        Assert.Equal(expectedBottom, result.Bottom);
    }

    [Theory]
    [InlineData(20, 18, false, 4, 5, 28, 28)]
    [InlineData(20, 18, true, 4, 5, 28, 51)]
    [InlineData(34, 30, true, 7, 8, 40, 86)]
    public void StatusSurfaceHeight_ExpandsForWrappedTextAndProgressRow(
        int messageHeight,
        int progressHeight,
        bool progressVisible,
        int verticalPadding,
        int rowGap,
        int minimumHeight,
        int expected)
    {
        Assert.Equal(
            expected,
            UiLayoutMetrics.CalculateStatusSurfaceHeight(
                messageHeight,
                progressHeight,
                progressVisible,
                verticalPadding,
                rowGap,
                minimumHeight));
    }

    [Fact]
    public void SupportedFontDensityAndDpiMatrix_ContainsMeasuredCaptionsAndHeaders()
    {
        int[] fontSizes = Enumerable.Range(
            AppSettings.MinimumSupportedFontSize,
            AppSettings.MaximumSupportedFontSize - AppSettings.MinimumSupportedFontSize + 1).ToArray();
        int[] dpis = [96, 144, 192];
        bool[] densities = [false, true];
        string[] commandCaptions =
        [
            "Reprocess",
            "Export STL",
            "Export STEP",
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

    [Theory]
    [InlineData(260, 0, 144, 390)]
    [InlineData(390, 144, 192, 520)]
    [InlineData(520, 192, 96, 260)]
    public void PaneWidths_RestoreAcrossDpiIncludingLegacyRawValues(
        int savedPixels,
        int savedDpi,
        int currentDpi,
        int expectedPixels)
    {
        Assert.Equal(
            expectedPixels,
            UiLayoutMetrics.ScalePixelsBetweenDpi(
                savedPixels,
                savedDpi,
                currentDpi));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    [InlineData(192)]
    public void SplitterBounds_ScaleBothPaneReservations(int dpi)
    {
        int leftMinimum = UiLayoutMetrics.ScalePixelsBetweenDpi(180, 96, dpi);
        int rightMinimum = UiLayoutMetrics.ScalePixelsBetweenDpi(220, 96, dpi);
        int splitter = UiLayoutMetrics.ScalePixelsBetweenDpi(8, 96, dpi);
        int container = UiLayoutMetrics.ScalePixelsBetweenDpi(900, 96, dpi);

        int result = UiLayoutMetrics.ClampSplitterDistance(
            int.MaxValue,
            container,
            splitter,
            leftMinimum,
            rightMinimum);

        Assert.True(result >= leftMinimum);
        Assert.True(container - splitter - result >= rightMinimum);
    }

    [Fact]
    public void LegacyBalloonedWindow_IsClampedEntirelyInsideWorkingArea()
    {
        Rectangle workingArea = new(0, 0, 1920, 1080);

        Rectangle result = UiLayoutMetrics.ClampWindowBoundsToWorkingArea(
            new Rectangle(1840, 960, 3136, 2254),
            workingArea,
            new Size(1180, 700));

        Assert.Equal(workingArea, result);
        Assert.True(workingArea.Contains(result));
    }

    [Fact]
    public void WindowClamp_RespectsFeasibleMinimumAndMovesVisibleCandidateFullyOnScreen()
    {
        Rectangle workingArea = new(-1920, 0, 1920, 1080);

        Rectangle result = UiLayoutMetrics.ClampWindowBoundsToWorkingArea(
            new Rectangle(-100, 1000, 800, 500),
            workingArea,
            new Size(1180, 700));

        Assert.Equal(new Size(1180, 700), result.Size);
        Assert.True(workingArea.Contains(result));
    }

    [Fact]
    public void ExportContent_AllSupportedFontsAndDpisNeverShrinksBelowCaptionAndIcon()
    {
        foreach (int fontSize in Enumerable.Range(
                     AppSettings.MinimumSupportedFontSize,
                     AppSettings.MaximumSupportedFontSize - AppSettings.MinimumSupportedFontSize + 1))
        foreach (int dpi in new[] { 96, 144, 192 })
        {
            int measuredCaption = (int)Math.Ceiling(11 * fontSize * dpi / 96f * 0.62f);
            int icon = (int)Math.Ceiling(fontSize * 1.5f * dpi / 96f);
            int contentMinimum = measuredCaption + icon + 24;
            int narrowInspector = Math.Max(1, contentMinimum / 2);

            int result = UiLayoutMetrics.CalculateScrollableContentWidth(
                narrowInspector,
                contentMinimum);

            Assert.True(result >= contentMinimum, $"font={fontSize}; dpi={dpi}");
        }
    }
}
