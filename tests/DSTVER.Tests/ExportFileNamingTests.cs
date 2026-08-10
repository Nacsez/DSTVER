using DSTVER.Core.Export;
using DSTVER.Core.Parsing;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class ExportFileNamingTests
{
    [Fact]
    public void ExpandMask_UsesSourceBasenameAndInvariantTimestampTokens()
    {
        string result = ExportFileNaming.ExpandMask(
            "{FILENAME}_{DATE}_{TIME}",
            @"C:\parts\BEAM-104.nc1",
            new DateTime(2026, 8, 10, 14, 5, 9));

        Assert.Equal("BEAM-104_20260810_140509", result);
    }

    [Fact]
    public void ExpandMask_RemovesOnlyTheSourceExtension()
    {
        string result = ExportFileNaming.ExpandMask(
            ExportFileNaming.DefaultModelMask,
            @"C:\parts\BEAM.rev-2.nc1",
            new DateTime(2026, 8, 10));

        Assert.Equal("BEAM.rev-2", result);
    }

    [Fact]
    public void ExpandMask_DoesNotInterpretTokensInsideSourceBasename()
    {
        string result = ExportFileNaming.ExpandMask(
            ExportFileNaming.DefaultModelMask,
            "{DATE}_{TIME}.nc1",
            new DateTime(2026, 8, 10, 14, 5, 9));

        Assert.Equal("{DATE}_{TIME}", result);
    }

    [Fact]
    public void ExpandMask_UsesSelectedNc1HeaderValues()
    {
        var header = new Headerizer
        {
            StOrderIdentification = "ORDER-42",
            StDrawingIdentification = "DWG-7",
            StPieceIdentification = "PIECE-9",
            StSteelQuality = "S355",
            StProfile = "HEB400",
            StLength = "2000.0"
        };

        string result = ExportFileNaming.ExpandMask(
            "{ORDER}_{DRAWING}_{PIECE}_{STEEL}_{PROFILE}_{LENGTH}",
            "beam.nc1",
            new DateTime(2026, 8, 10),
            header);

        Assert.Equal("ORDER-42_DWG-7_PIECE-9_S355_HEB400_2000.0", result);
    }

    [Fact]
    public void ExpandMask_BlankHeaderValueUsesNaWithoutRecursiveExpansion()
    {
        var header = new Headerizer
        {
            StPieceIdentification = "{DATE}",
            StSteelQuality = " "
        };

        string result = ExportFileNaming.ExpandMask(
            "{PIECE}_{STEEL}_{DATE}",
            "beam.nc1",
            new DateTime(2026, 8, 10),
            header);

        Assert.Equal("{DATE}_NA_20260810", result);
    }

    [Theory]
    [InlineData("CON.nc1", "_CON")]
    [InlineData("lpt1.detail.nc1", "_lpt1.detail")]
    public void ExpandMask_PrefixesWindowsReservedDeviceBasenames(
        string sourceName,
        string expected)
    {
        string result = ExportFileNaming.ExpandMask(
            ExportFileNaming.DefaultModelMask,
            sourceName,
            new DateTime(2026, 8, 10));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void ExpandMask_ProducesABasenameAndSanitizesInvalidSourceCharacters()
    {
        string result = ExportFileNaming.ExpandMask(
            "Screenshot_{FILENAME}_{DATE}",
            "A<1>.nc1",
            new DateTime(2026, 8, 10));

        Assert.DoesNotContain(Path.DirectorySeparatorChar, result);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar, result);
        Assert.DoesNotContain(result, character =>
            Path.GetInvalidFileNameChars().Contains(character));
        Assert.EndsWith("_20260810", result, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingSourceName_UsesSafeDstverFallback()
    {
        string result = ExportFileNaming.ExpandMask(
            ExportFileNaming.DefaultModelMask,
            sourceFileName: null,
            new DateTime(2026, 8, 10));

        Assert.Equal("DSTVER", result);
    }

    [Fact]
    public void DisplayModelNames_KeepMandatoryBetaDisclosureSuffixesOutsideMask()
    {
        DateTime timestamp = new(2026, 8, 10);

        Assert.Equal(
            "PLATE-7_20260810.validated-beta.stl",
            ExportFileNaming.BuildValidatedStlFileName(
                "{FILENAME}_{DATE}",
                "PLATE-7.nc1",
                timestamp));
        Assert.Equal(
            "20260810_PLATE-7.faceted-beta.step",
            ExportFileNaming.BuildFacetedStepFileName(
                "{DATE}_{FILENAME}",
                "PLATE-7.nc1",
                timestamp));
    }

    [Fact]
    public void NamingMasks_AreFiniteAndNormalizeCaseInsensitively()
    {
        Assert.True(ExportFileNaming.TryNormalizeModelMask(
            "{filename}_{date}",
            out string model));
        Assert.Equal("{FILENAME}_{DATE}", model);
        Assert.True(ExportFileNaming.TryNormalizeScreenshotMask(
            "dstver_screenshot_{date}_{time}",
            out string screenshot));
        Assert.Equal(ExportFileNaming.DefaultScreenshotMask, screenshot);
        Assert.False(ExportFileNaming.TryNormalizeModelMask(
            "..\\{FILENAME}",
            out _));
        Assert.False(ExportFileNaming.TryNormalizeScreenshotMask(
            "{FILENAME}_{UNKNOWN}",
            out _));
        Assert.Equal(26, ExportFileNaming.HeaderTokenChoices.Count);
        Assert.All(
            ExportFileNaming.HeaderTokenChoices,
            token =>
            {
                Assert.Contains(
                    $"{ExportFileNaming.FileNameToken}_{token}",
                    ExportFileNaming.ModelMaskChoices);
                Assert.Contains(
                    $"Screenshot_{token}_{ExportFileNaming.DateToken}",
                    ExportFileNaming.ScreenshotMaskChoices);
            });
    }

    [Theory]
    [InlineData("PNG", "PNG")]
    [InlineData("jpg", "JPEG")]
    [InlineData("bmp", "BMP")]
    public void ScreenshotFormat_NormalizesSupportedValues(
        string configured,
        string expected)
    {
        Assert.True(ScreenshotExportSettings.TryNormalizeFormat(
            configured,
            out string normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(".png", "PNG", true)]
    [InlineData("jpg", "JPEG", true)]
    [InlineData(".JPEG", "JPEG", true)]
    [InlineData(".bmp", "BMP", true)]
    [InlineData(".gif", "", false)]
    public void ScreenshotFormat_RecognizesOnlySupportedFileExtensions(
        string extension,
        string expected,
        bool supported)
    {
        bool result = ScreenshotExportSettings.TryGetFormatForExtension(
            extension,
            out string format);

        Assert.Equal(supported, result);
        Assert.Equal(expected, format);
    }

}
