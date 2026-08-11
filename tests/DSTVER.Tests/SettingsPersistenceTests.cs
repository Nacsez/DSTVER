using System.Text;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Rendering;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class SettingsPersistenceTests
{
    [Fact]
    public void IniSerialization_IsDeterministicSortedUtf8WithFixedNewlines()
    {
        var first = new IniStore();
        first.SetValue("zeta", "Second", "2");
        first.SetValue("Alpha", "Zulu", "z");
        first.SetValue("Alpha", "Alpha", "a");
        var second = new IniStore();
        second.SetValue("Alpha", "Alpha", "a");
        second.SetValue("Alpha", "Zulu", "z");
        second.SetValue("zeta", "Second", "2");

        const string expected =
            "[Alpha]\r\n" +
            "Alpha=a\r\n" +
            "Zulu=z\r\n" +
            "\r\n" +
            "[zeta]\r\n" +
            "Second=2\r\n";

        Assert.Equal(expected, first.Serialize());
        Assert.Equal(first.Serialize(), second.Serialize());

        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "deterministic.ini");
        first.Save(path);
        byte[] bytes = File.ReadAllBytes(path);
        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.Equal(expected, Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void SaveAndLoad_StampsCurrentSchemaAndIsByteDeterministic()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        AppSettings expected = CreateSettings(7);

        SettingsManager.SaveSettings(expected, path);
        byte[] firstBytes = File.ReadAllBytes(path);
        SettingsManager.SaveSettings(expected, path);
        byte[] secondBytes = File.ReadAllBytes(path);
        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(firstBytes, secondBytes);
        Assert.Equal(SettingsSchemaStatus.Current, result.SchemaStatus);
        Assert.True(result.IsUsable);
        Assert.True(result.MigrationPersisted);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected.ImportPath, result.Settings.ImportPath);
        Assert.Equal(expected.ScreenshotFormat, result.Settings.ScreenshotFormat);
        Assert.Equal(expected.StlNamingMask, result.Settings.StlNamingMask);
        Assert.Equal(expected.StepNamingMask, result.Settings.StepNamingMask);
        Assert.Equal(expected.ScreenshotNamingMask, result.Settings.ScreenshotNamingMask);
        Assert.Contains("[Metadata]\r\nSchemaVersion=1\r\n", Encoding.UTF8.GetString(firstBytes), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-100, AppSettings.MinimumSupportedFontSize)]
    [InlineData(0, AppSettings.MinimumSupportedFontSize)]
    [InlineData(7, AppSettings.MinimumSupportedFontSize)]
    [InlineData(19, AppSettings.MaximumSupportedFontSize)]
    [InlineData(100, AppSettings.MaximumSupportedFontSize)]
    public void Save_OutOfRangeFontSize_ClampsSerializedValueAndReportsWarning(
        int configuredFontSize,
        int expectedFontSize)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        AppSettings settings = CreateSettings(3);
        settings.FontSize = configuredFontSize;

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.True(saveResult.Succeeded);
        SettingsDiagnostic diagnostic = Assert.Single(saveResult.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-FONT-SIZE-NORMALIZED", diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains(configuredFontSize.ToString(), diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains(expectedFontSize.ToString(), diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(expectedFontSize, loadResult.Settings.FontSize);
        Assert.Empty(loadResult.Diagnostics);
    }

    [Theory]
    [InlineData("-100", AppSettings.MinimumSupportedFontSize)]
    [InlineData("7", AppSettings.MinimumSupportedFontSize)]
    [InlineData("19", AppSettings.MaximumSupportedFontSize)]
    [InlineData("100", AppSettings.MaximumSupportedFontSize)]
    public void Load_OutOfRangeFontSize_ClampsRuntimeValueAndReportsWarning(
        string configuredFontSize,
        int expectedFontSize)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            $"[Appearance]\r\nFontSize={configuredFontSize}\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(SettingsSchemaStatus.Current, result.SchemaStatus);
        Assert.Equal(expectedFontSize, result.Settings.FontSize);
        SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-FONT-SIZE-NORMALIZED", diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains(configuredFontSize, diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains(expectedFontSize.ToString(), diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_NonIntegerFontSize_UsesDefaultAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Appearance]\r\nFontSize=oversized\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(AppSettings.DefaultFontSize, result.Settings.FontSize);
        SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-FONT-SIZE-NORMALIZED", diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("not an integer", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains(
            $"{AppSettings.MinimumSupportedFontSize}-{AppSettings.MaximumSupportedFontSize}",
            diagnostic.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Load_InvalidIconDisplayMode_UsesLargeAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Appearance]\r\nIconDisplayMode=medium\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(IconDisplayMode.Large, result.Settings.CommandIconDisplay);
        SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-ICON-DISPLAY-NORMALIZED", diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("medium", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("None, Small, and Large", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_UndefinedIconDisplayMode_WritesLargeAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        AppSettings settings = CreateSettings(3);
        settings.CommandIconDisplay = (IconDisplayMode)999;

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.True(saveResult.Succeeded);
        SettingsDiagnostic diagnostic = Assert.Single(saveResult.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-ICON-DISPLAY-NORMALIZED", diagnostic.Code);
        Assert.Equal(IconDisplayMode.Large, loadResult.Settings.CommandIconDisplay);
        Assert.Contains("IconDisplayMode=Large", File.ReadAllText(path), StringComparison.Ordinal);
    }

    [Fact]
    public void Save_UnsupportedOrientationWidget_WritesClassicAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        AppSettings settings = CreateSettings(3);
        settings.RenderCubeMode = "Match Render Mode";

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.True(saveResult.Succeeded);
        SettingsDiagnostic diagnostic = Assert.Single(
            saveResult.Diagnostics,
            candidate => candidate.Code ==
                "DSTVER-SETTINGS-RENDER-CUBE-MODE-NORMALIZED");
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("Classic", loadResult.Settings.RenderCubeMode);
        Assert.Contains("RenderCubeMode=Classic", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.Empty(loadResult.Diagnostics);
    }

    [Theory]
    [InlineData(-20, OrientationWidgetPresentation.MinimumSizeLevel)]
    [InlineData(0, OrientationWidgetPresentation.MinimumSizeLevel)]
    [InlineData(6, OrientationWidgetPresentation.MaximumSizeLevel)]
    [InlineData(200, OrientationWidgetPresentation.MaximumSizeLevel)]
    public void Save_OutOfRangeOrientationWidgetSize_ClampsAndReportsWarning(
        int configured,
        int expected)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        AppSettings settings = CreateSettings(3);
        settings.OrientationWidgetSize = configured;

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        SettingsDiagnostic diagnostic = Assert.Single(saveResult.Diagnostics);
        Assert.Equal(
            "DSTVER-SETTINGS-ORIENTATION-WIDGET-SIZE-NORMALIZED",
            diagnostic.Code);
        Assert.Equal(expected, loadResult.Settings.OrientationWidgetSize);
        Assert.Contains(
            $"OrientationWidgetSize={expected}",
            File.ReadAllText(path),
            StringComparison.Ordinal);
        Assert.Empty(loadResult.Diagnostics);
    }

    [Fact]
    public void MissingExportSection_UsesBackwardCompatibleDefaultsWithoutDiagnostics()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(ScreenshotExportSettings.DefaultFormat, result.Settings.ScreenshotFormat);
        Assert.Equal(ExportFileNaming.DefaultModelMask, result.Settings.StlNamingMask);
        Assert.Equal(ExportFileNaming.DefaultModelMask, result.Settings.StepNamingMask);
        Assert.Equal(
            ExportFileNaming.DefaultScreenshotMask,
            result.Settings.ScreenshotNamingMask);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void UnsupportedExportPreferences_NormalizeIndependentlyWithDiagnostics()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Export]\r\n" +
            "ScreenshotFormat=TIFF\r\n" +
            "StlNamingMask=..\\{FILENAME}\r\n" +
            "StepNamingMask={UNKNOWN}\r\n" +
            "ScreenshotNamingMask={FILENAME}_{UNKNOWN}\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(ScreenshotExportSettings.DefaultFormat, result.Settings.ScreenshotFormat);
        Assert.Equal(ExportFileNaming.DefaultModelMask, result.Settings.StlNamingMask);
        Assert.Equal(ExportFileNaming.DefaultModelMask, result.Settings.StepNamingMask);
        Assert.Equal(
            ExportFileNaming.DefaultScreenshotMask,
            result.Settings.ScreenshotNamingMask);
        Assert.Equal(4, result.Diagnostics.Length);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTVER-SETTINGS-SCREENSHOT-FORMAT-NORMALIZED");
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTVER-SETTINGS-STL-NAMING-MASK-NORMALIZED");
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTVER-SETTINGS-STEP-NAMING-MASK-NORMALIZED");
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTVER-SETTINGS-SCREENSHOT-NAMING-MASK-NORMALIZED");
    }

    [Fact]
    public void CustomNamingMasks_RoundTripWithoutBeingReducedToPresets()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        var settings = new AppSettings
        {
            StlNamingMask = "CompanyName_{FILENAME}_{DATE}",
            StepNamingMask = "FAB-{ORDER}-{PIECE}-REV_A",
            ScreenshotNamingMask = "Review_{TEXT_3}_{DATE}"
        };

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.True(saveResult.Succeeded);
        Assert.Empty(saveResult.Diagnostics);
        Assert.Empty(loadResult.Diagnostics);
        Assert.Equal(settings.StlNamingMask, loadResult.Settings.StlNamingMask);
        Assert.Equal(settings.StepNamingMask, loadResult.Settings.StepNamingMask);
        Assert.Equal(
            settings.ScreenshotNamingMask,
            loadResult.Settings.ScreenshotNamingMask);
    }

    [Fact]
    public void Load_MaliciouslyHugeFeatureArcSegments_ClampsToCanonicalMaximumAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            $"[Appearance]\r\nFeatureArcSegments={int.MaxValue}\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(4_096, GeometryTessellationLimits.MaximumSegmentsPerCurve);
        Assert.Equal(
            GeometryTessellationLimits.MaximumSegmentsPerCurve,
            result.Settings.FeatureArcSegments);
        SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(
            "DSTVER-SETTINGS-FEATURE-ARC-SEGMENTS-NORMALIZED",
            diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains(int.MaxValue.ToString(), diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains(
            GeometryTessellationLimits.MaximumSegmentsPerCurve.ToString(),
            diagnostic.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Load_LegacyStudioMode_MigratesToMetalWithIndependentOverlayOff()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Appearance]\r\nViewRenderMode=Studio\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal("Metal", result.Settings.ViewRenderMode);
        Assert.False(result.Settings.ShowOverlayLines);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Load_LegacyXRayView_MigratesSurfaceAndOverlayStateIndependently()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Appearance]\r\nViewRenderMode=XRay\r\nLastSolidRenderMode=Wireframe\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal("TranslucentBlue", result.Settings.ViewRenderMode);
        Assert.True(result.Settings.ShowOverlayLines);
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData("XRay", "TranslucentBlue", true)]
    [InlineData("Shaded", "Metal", false)]
    [InlineData("Flat", "LightGray", false)]
    [InlineData("Colorful", "ColoredFaces", false)]
    [InlineData("Wireframe", "LightGray", false)]
    [InlineData("Studio", "Metal", false)]
    [InlineData("0", "Metal", false)]
    [InlineData("1", "LightGray", false)]
    [InlineData("2", "ColoredFaces", false)]
    [InlineData("3", "LightGray", false)]
    [InlineData("4", "TranslucentBlue", true)]
    [InlineData("5", "Metal", false)]
    public void Load_LegacyRenderMode_PreservesClosestSurfaceAndEncodedOverlayState(
        string configuredMode,
        string expectedMode,
        bool expectedOverlay)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            $"[Appearance]\r\nViewRenderMode={configuredMode}\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(expectedMode, result.Settings.ViewRenderMode);
        Assert.Equal(expectedOverlay, result.Settings.ShowOverlayLines);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Save_RenderModeAndOverlay_RoundTripsAsOrthogonalSettings()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        AppSettings settings = CreateSettings(3);
        settings.ViewRenderMode = "LightGray";
        settings.ShowOverlayLines = true;

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.True(saveResult.Succeeded);
        Assert.Empty(saveResult.Diagnostics);
        Assert.Equal("LightGray", loadResult.Settings.ViewRenderMode);
        Assert.True(loadResult.Settings.ShowOverlayLines);
        Assert.Empty(loadResult.Diagnostics);
        string saved = File.ReadAllText(path);
        Assert.Contains("ViewRenderMode=LightGray", saved, StringComparison.Ordinal);
        Assert.Contains("ShowOverlayLines=True", saved, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnsupportedRenderMode_NormalizesToTranslucentBlueAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Appearance]\r\nViewRenderMode=unsupported\r\nShowOverlayLines=False\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal("TranslucentBlue", result.Settings.ViewRenderMode);
        Assert.False(result.Settings.ShowOverlayLines);
        SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-VIEW-RENDER-MODE-NORMALIZED", diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
    }

    [Fact]
    public void LegacyUnversionedFile_LoadsValuesMigratesMetadataAndPreservesUnknownKeys()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "legacy.ini");
        File.WriteAllText(
            path,
            "[Paths]\r\nImportPath=C:\\legacy\\imports\r\n" +
            "[Appearance]\r\nBackgroundColor=DarkBlue\r\nWindowColor=Black\r\n" +
            "[ProducerExtension]\r\nKeepMe=unchanged\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult migrated = SettingsManager.LoadSettingsWithDiagnostics(path);
        string migratedText = File.ReadAllText(path);
        SettingsLoadResult current = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(SettingsSchemaStatus.LegacyMigrated, migrated.SchemaStatus);
        Assert.True(migrated.MigrationPersisted);
        Assert.Equal(@"C:\legacy\imports", migrated.Settings.ImportPath);
        Assert.Equal("Dark", migrated.Settings.ThemeMode);
        Assert.Equal("Dark Blue", migrated.Settings.ViewportBackground);
        Assert.Contains(migrated.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTVER-SETTINGS-SCHEMA-MIGRATED");
        Assert.Contains("[Metadata]\r\nSchemaVersion=1\r\n", migratedText, StringComparison.Ordinal);
        Assert.Contains("[ProducerExtension]\r\nKeepMe=unchanged\r\n", migratedText, StringComparison.Ordinal);
        Assert.Contains("ViewportBackground=Dark Blue", migratedText, StringComparison.Ordinal);
        Assert.Equal(SettingsSchemaStatus.Current, current.SchemaStatus);
    }

    [Fact]
    public void InvalidViewportBackground_UsesThemeAndReportsWarning()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Appearance]\r\nViewportBackground=Purple\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(ViewportBackgroundSettings.Default, result.Settings.ViewportBackground);
        SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DSTVER-SETTINGS-VIEWPORT-BACKGROUND-NORMALIZED", diagnostic.Code);
        Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("Purple", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-a-number", SettingsSchemaStatus.Invalid, "DSTVER-SETTINGS-SCHEMA-INVALID")]
    [InlineData("999", SettingsSchemaStatus.FutureUnsupported, "DSTVER-SETTINGS-SCHEMA-FUTURE")]
    [InlineData("0", SettingsSchemaStatus.Invalid, "DSTVER-SETTINGS-SCHEMA-INVALID")]
    public void InvalidOrFutureSchema_UsesDefaultsReportsDiagnosticAndNeverRewrites(
        string schemaVersion,
        SettingsSchemaStatus expectedStatus,
        string expectedCode)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "unsupported.ini");
        string content =
            $"[Metadata]\r\nSchemaVersion={schemaVersion}\r\n\r\n" +
            "[Paths]\r\nImportPath=C:\\must-not-load\r\n";
        byte[] originalBytes = Encoding.UTF8.GetBytes(content);
        File.WriteAllBytes(path, originalBytes);

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.Equal(expectedStatus, result.SchemaStatus);
        Assert.False(result.IsUsable);
        Assert.False(result.MigrationPersisted);
        Assert.NotEqual(@"C:\must-not-load", result.Settings.ImportPath);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == expectedCode);
        Assert.Equal(originalBytes, File.ReadAllBytes(path));
        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(CreateSettings(1), path);
        Assert.False(saveResult.Succeeded);
        Assert.Contains(saveResult.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTVER-SETTINGS-SAVE-SCHEMA-BLOCKED");
        SettingsManager.SaveSettings(CreateSettings(2), path);
        Assert.Equal(originalBytes, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData(FailureStage.WriteAfterFlush)]
    [InlineData(FailureStage.Commit)]
    public void AtomicSave_FailurePreservesPriorBytesAndCleansTemporaryArtifacts(FailureStage stage)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "atomic.ini");
        byte[] originalBytes = Encoding.UTF8.GetBytes("prior bytes must survive\r\n");
        File.WriteAllBytes(path, originalBytes);
        var replacement = new IniStore();
        replacement.SetValue("Replacement", "Value", new string('x', 4096));
        var fileSystem = new FaultInjectingSettingsFileSystem(stage);

        Assert.Throws<IOException>(() => replacement.Save(path, fileSystem));

        Assert.Equal(originalBytes, File.ReadAllBytes(path));
        AssertNoAtomicArtifacts(temp.Path);
    }

    [Fact]
    public async Task ConcurrentReadModifyWriteTransactions_PreserveEverySectionAndProduceValidSchema()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "dialogs.ini");
        const int writerCount = 40;
        var start = new ManualResetEventSlim(false);
        Task[] writers = Enumerable.Range(0, writerCount)
            .Select(index => Task.Run(() =>
            {
                start.Wait();
                SettingsManager.UpdateIniFile(path, store =>
                    store.SetValue($"Dialog-{index:D2}", "Value", index.ToString()));
            }))
            .ToArray();

        start.Set();
        await Task.WhenAll(writers);

        IniStore loaded = IniStore.Load(path);
        for (int index = 0; index < writerCount; index++)
        {
            Assert.True(loaded.TryGetValue($"Dialog-{index:D2}", "Value", out string value));
            Assert.Equal(index.ToString(), value);
        }

        Assert.True(loaded.TryGetValue("Metadata", "SchemaVersion", out string version));
        Assert.Equal(SettingsSchema.CurrentVersion.ToString(), version);
        AssertNoAtomicArtifacts(temp.Path);
    }

    [Fact]
    public async Task ConcurrentWholeSettingsSaves_EndAsOneCoherentSnapshot()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        const int writerCount = 24;
        var start = new ManualResetEventSlim(false);
        Task[] writers = Enumerable.Range(0, writerCount)
            .Select(index => Task.Run(() =>
            {
                start.Wait();
                SettingsManager.SaveSettings(CreateSettings(index), path);
            }))
            .ToArray();

        start.Set();
        await Task.WhenAll(writers);

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);
        int savedIndex = int.Parse(result.Settings.ImportPath.Split(':')[1]);
        Assert.Equal(8 + (savedIndex % 11), result.Settings.FontSize);
        Assert.Equal($"#00{savedIndex:D4}", result.Settings.AccentColor);
        Assert.Equal(SettingsSchemaStatus.Current, result.SchemaStatus);
        AssertNoAtomicArtifacts(temp.Path);
    }

    private static AppSettings CreateSettings(int index) => new()
    {
        ImportPath = $"writer:{index}",
        PartsPath = $"parts:{index}",
        StlPath = $"stl:{index}",
        StepPath = $"step:{index}",
        ScreenshotFormat = index % 2 == 0
            ? ScreenshotExportSettings.Png
            : ScreenshotExportSettings.Jpeg,
        StlNamingMask = ExportFileNaming.ModelMaskChoices[
            index % ExportFileNaming.ModelMaskChoices.Count],
        StepNamingMask = ExportFileNaming.ModelMaskChoices[
            (index + 1) % ExportFileNaming.ModelMaskChoices.Count],
        ScreenshotNamingMask = ExportFileNaming.ScreenshotMaskChoices[
            index % ExportFileNaming.ScreenshotMaskChoices.Count],
        ReverseScrollWheel = index % 2 == 0,
        ProcessAllPartsOnImport = index % 2 != 0,
        BackgroundColor = "DarkGray",
        WindowColor = "Black",
        ThemeMode = "Dark",
        AccentColor = $"#00{index:D4}",
        ViewportBackground = index % 2 == 0 ? "Dark Blue" : "Light Blue",
        UiDensity = "Compact",
        CommandIconDisplay = (IconDisplayMode)(index % 3),
        ShowLineNumbers = index % 2 != 0,
        ShowStatusHints = index % 3 == 0,
        LastWorkspaceLayout = $"layout:{index}",
        UseCompactCommandBar = true,
        FeatureArcSegments = 24 + index,
        ViewRenderMode = "Metal",
        ShowOverlayLines = index % 2 == 0,
        RenderCubeMode = index % 2 == 0 ? "Classic" : "Directional Arrows",
        OrientationWidgetSize = OrientationWidgetPresentation.MinimumSizeLevel +
            (index % (OrientationWidgetPresentation.MaximumSizeLevel -
                      OrientationWidgetPresentation.MinimumSizeLevel + 1)),
        ShowFace = index % 2 != 0,
        FontSize = 8 + (index % 11)
    };

    private static void AssertNoAtomicArtifacts(string directory)
    {
        string[] artifacts = Directory.GetFiles(directory)
            .Where(path => path.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Empty(artifacts);
    }

    public enum FailureStage
    {
        WriteAfterFlush,
        Commit
    }

    private sealed class FaultInjectingSettingsFileSystem : ISettingsFileSystem
    {
        private readonly FailureStage stage;
        private readonly ISettingsFileSystem inner = PhysicalSettingsFileSystem.Instance;

        public FaultInjectingSettingsFileSystem(FailureStage stage)
        {
            this.stage = stage;
        }

        public bool FileExists(string path) => inner.FileExists(path);

        public void CreateDirectory(string path) => inner.CreateDirectory(path);

        public void WriteAllBytesAndFlushToDisk(string path, ReadOnlySpan<byte> bytes)
        {
            inner.WriteAllBytesAndFlushToDisk(path, bytes);
            if (stage == FailureStage.WriteAfterFlush)
            {
                throw new IOException("Injected failure after temporary-file flush.");
            }
        }

        public void ReplaceFile(string sourcePath, string destinationPath, string backupPath)
        {
            if (stage == FailureStage.Commit)
            {
                throw new IOException("Injected failure before atomic replace.");
            }

            inner.ReplaceFile(sourcePath, destinationPath, backupPath);
        }

        public void MoveFile(string sourcePath, string destinationPath)
        {
            if (stage == FailureStage.Commit)
            {
                throw new IOException("Injected failure before atomic move.");
            }

            inner.MoveFile(sourcePath, destinationPath);
        }

        public void DeleteFile(string path) => inner.DeleteFile(path);
    }

    private sealed class TempDirectory : IDisposable
    {
        private TempDirectory(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public static TempDirectory Create()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "dstver-settings-hardening",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return new TempDirectory(path);
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
