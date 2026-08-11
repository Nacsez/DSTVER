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

    [Theory]
    [InlineData("beam", "beam.validated-beta.stl")]
    [InlineData("beam.stl", "beam.validated-beta.stl")]
    [InlineData("beam.step", "beam.validated-beta.stl")]
    [InlineData("beam.faceted-beta.step", "beam.validated-beta.stl")]
    [InlineData("beam.validated-beta.stl", "beam.validated-beta.stl")]
    [InlineData("beam.validated-beta.validated-beta.stl", "beam.validated-beta.stl")]
    [InlineData("beam.validated-beta.stl.stl", "beam.validated-beta.stl")]
    public void ValidatedStlDestination_NormalizesTheFinalUserSelectedName(
        string requested,
        string expected)
    {
        string normalized = ExportFileNaming.NormalizeValidatedStlDestination(requested);

        Assert.Equal(expected, normalized);
        Assert.Equal(
            normalized,
            ExportFileNaming.NormalizeValidatedStlDestination(normalized));
    }

    [Theory]
    [InlineData("beam", "beam.faceted-beta.step")]
    [InlineData("beam.step", "beam.faceted-beta.step")]
    [InlineData("beam.stp", "beam.faceted-beta.stp")]
    [InlineData("beam.validated-beta.stl", "beam.faceted-beta.step")]
    [InlineData("beam.faceted-beta.step", "beam.faceted-beta.step")]
    [InlineData("beam.faceted-beta.faceted-beta.stp", "beam.faceted-beta.stp")]
    [InlineData("beam.faceted-beta.stp.stp", "beam.faceted-beta.stp")]
    [InlineData("beam.FACETED-BETA.STP", "beam.faceted-beta.stp")]
    public void FacetedStepDestination_NormalizesDisclosureAndPreservesStepExtensionChoice(
        string requested,
        string expected)
    {
        string normalized = ExportFileNaming.NormalizeFacetedStepDestination(requested);

        Assert.Equal(expected, normalized);
        Assert.Equal(
            normalized,
            ExportFileNaming.NormalizeFacetedStepDestination(normalized));
    }

    [Fact]
    public void DestinationNormalization_PreservesTheSelectedDirectory()
    {
        string directory = Path.Combine(
            Path.GetPathRoot(Environment.SystemDirectory)!,
            "review exports.with.dots",
            "nested folder");
        string requestedStl = Path.Combine(directory, "beam.faceted-beta.step");
        string requestedStp = Path.Combine(directory, "beam.stp");

        string stl = ExportFileNaming.NormalizeValidatedStlDestination(requestedStl);
        string stp = ExportFileNaming.NormalizeFacetedStepDestination(requestedStp);

        Assert.Equal(directory, Path.GetDirectoryName(stl));
        Assert.Equal("beam.validated-beta.stl", Path.GetFileName(stl));
        Assert.Equal(directory, Path.GetDirectoryName(stp));
        Assert.Equal("beam.faceted-beta.stp", Path.GetFileName(stp));
    }

    [Fact]
    public void NormalizedDestinationOverwrite_RequiresConfirmationOnlyForExistingRedirectedTarget()
    {
        string dialogPath = Path.Combine(
            Path.GetPathRoot(Environment.SystemDirectory)!,
            "review exports",
            "beam.stl");
        string normalizedPath = ExportFileNaming.NormalizeValidatedStlDestination(dialogPath);

        Assert.True(
            ExportFileNaming.RequiresNormalizedDestinationOverwriteConfirmation(
                dialogPath,
                normalizedPath,
                normalizedDestinationExists: true));
        Assert.False(
            ExportFileNaming.RequiresNormalizedDestinationOverwriteConfirmation(
                dialogPath,
                normalizedPath,
                normalizedDestinationExists: false));
        Assert.False(
            ExportFileNaming.RequiresNormalizedDestinationOverwriteConfirmation(
                normalizedPath,
                normalizedPath,
                normalizedDestinationExists: true));
        Assert.False(
            ExportFileNaming.RequiresNormalizedDestinationOverwriteConfirmation(
                normalizedPath.ToUpperInvariant(),
                normalizedPath.ToLowerInvariant(),
                normalizedDestinationExists: true));
        Assert.False(
            ExportFileNaming.RequiresNormalizedDestinationOverwriteConfirmation(
                Path.Combine(
                    Path.GetDirectoryName(normalizedPath)!,
                    ".",
                    Path.GetFileName(normalizedPath)),
                normalizedPath,
                normalizedDestinationExists: true));
    }

    [Fact]
    public void PreviewExportRoute_ConfirmsRedirectedExistingTargetBeforeCreatingExportRequest()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        int normalization = source.IndexOf(
            "string destinationPath = isStep",
            StringComparison.Ordinal);
        Assert.True(normalization >= 0, "The export route must normalize the dialog destination.");

        int existenceCheck = source.IndexOf(
            "File.Exists(destinationPath)",
            normalization,
            StringComparison.Ordinal);
        Assert.True(existenceCheck > normalization, "The normalized target must be checked for existence.");

        int overwriteDecision = source.IndexOf(
            "RequiresNormalizedDestinationOverwriteConfirmation(",
            normalization,
            StringComparison.Ordinal);
        Assert.True(overwriteDecision > existenceCheck, "The overwrite decision must use the existence check.");

        int confirmation = source.IndexOf(
            "bool replaceConfirmed = ThemedDialog.Confirm(",
            overwriteDecision,
            StringComparison.Ordinal);
        Assert.True(confirmation > overwriteDecision, "A redirected existing target must receive a themed confirmation.");

        int cancellationGuard = source.IndexOf(
            "if (!replaceConfirmed)",
            confirmation,
            StringComparison.Ordinal);
        Assert.True(cancellationGuard > confirmation, "The confirmation must have an explicit cancellation guard.");

        int cancellationReturn = source.IndexOf(
            "return;",
            cancellationGuard,
            StringComparison.Ordinal);
        Assert.True(cancellationReturn > cancellationGuard, "Cancellation must return before export starts.");

        int requestCreation = source.IndexOf(
            "new PreviewExportRequest(",
            normalization,
            StringComparison.Ordinal);
        Assert.True(requestCreation > cancellationReturn, "The export request must be created only after the cancellation exit.");
        Assert.Contains(
            "existing destination was preserved",
            source[cancellationGuard..requestCreation],
            StringComparison.Ordinal);
    }

    [Fact]
    public void ExpandMask_ChecksReservedDeviceNameAfterLongValueIsTruncatedAndTrimmed()
    {
        var header = new Headerizer
        {
            StPieceIdentification = "CON" + new string(' ', 177) + "X"
        };

        string result = ExportFileNaming.ExpandMask(
            "{PIECE}",
            "beam.nc1",
            new DateTime(2026, 8, 10),
            header);

        Assert.Equal("_CON", result);
    }

    [Fact]
    public void NamingMaskPresets_NormalizeCaseInsensitivelyAndCustomMasksRemainEditable()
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
        Assert.True(ExportFileNaming.TryNormalizeModelMask(
            "CompanyName_{FILENAME}_{DATE}",
            out string customModel));
        Assert.Equal("CompanyName_{FILENAME}_{DATE}", customModel);
        Assert.True(ExportFileNaming.TryNormalizeScreenshotMask(
            " QA-{PIECE}-Screenshot ",
            out string customScreenshot));
        Assert.Equal("QA-{PIECE}-Screenshot", customScreenshot);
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
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("folder/{FILENAME}")]
    [InlineData("folder\\{FILENAME}")]
    [InlineData("{FILENAME}\r\nInjected=Value")]
    [InlineData("{NOT_A_SUPPORTED_TOKEN}")]
    [InlineData("Prefix_{FILENAME")]
    [InlineData("{PIECE-NUMBER}")]
    [InlineData("CompanyName")]
    public void NamingMasks_RejectUnsafeOrUnsupportedCustomValues(string mask)
    {
        Assert.False(ExportFileNaming.TryNormalizeModelMask(mask, out _));
        Assert.False(ExportFileNaming.TryNormalizeScreenshotMask(mask, out _));
    }

    [Fact]
    public void NamingMasks_RejectValuesBeyondDocumentedLimit()
    {
        string accepted = ExportFileNaming.FileNameToken + new string(
            'A',
            ExportFileNaming.MaximumMaskLength - ExportFileNaming.FileNameToken.Length);
        string rejected = accepted + "A";

        Assert.True(ExportFileNaming.TryNormalizeModelMask(accepted, out _));
        Assert.False(ExportFileNaming.TryNormalizeModelMask(rejected, out _));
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
