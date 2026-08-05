using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class IconDisplaySettingsTests
{
    [Theory]
    [InlineData(IconDisplayMode.None, 18, 0)]
    [InlineData(IconDisplayMode.Small, 18, 12)]
    [InlineData(IconDisplayMode.Large, 18, 27)]
    [InlineData(IconDisplayMode.Small, 17, 11)]
    [InlineData(IconDisplayMode.Large, 17, 26)]
    public void CalculatePixelSize_UsesRequestedTextRelativeRatio(
        IconDisplayMode mode,
        int textHeight,
        int expectedPixels)
    {
        Assert.Equal(expectedPixels, IconDisplaySettings.CalculatePixelSize(mode, textHeight));
    }

    [Theory]
    [InlineData("None", IconDisplayMode.None)]
    [InlineData("small", IconDisplayMode.Small)]
    [InlineData(" LARGE ", IconDisplayMode.Large)]
    public void TryParse_AcceptsOnlyNamedModes(string value, IconDisplayMode expected)
    {
        Assert.True(IconDisplaySettings.TryParse(value, out IconDisplayMode actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("medium")]
    public void TryParse_InvalidValueFallsBackToLarge(string value)
    {
        Assert.False(IconDisplaySettings.TryParse(value, out IconDisplayMode actual));
        Assert.Equal(IconDisplayMode.Large, actual);
    }
}
