using System.Reflection;
using DSTVER.Core.Export;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class SettingsTests
{
    [Fact]
    public async Task IniDirectoryTestScope_IsNestedAndFlowsWithoutLeakingIntoItsParent()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            "dstver-ini-scope-tests",
            Guid.NewGuid().ToString("N"));
        string outer = Path.Combine(root, "outer");
        string inner = Path.Combine(root, "inner");

        try
        {
            using IDisposable outerScope = SettingsManager.UseIniDirectoryForTests(outer);
            Assert.Equal(
                Path.Combine(outer, "dlgs.ini"),
                SettingsManager.GetIniFilePath("dlgs.ini"));

            await Task.Run(() =>
            {
                Assert.Equal(
                    Path.Combine(outer, "appConfig.ini"),
                    SettingsManager.GetIniFilePath("appConfig.ini"));
                using IDisposable innerScope = SettingsManager.UseIniDirectoryForTests(inner);
                Assert.Equal(
                    Path.Combine(inner, "dlgs.ini"),
                    SettingsManager.GetIniFilePath("dlgs.ini"));
            });

            Assert.Equal(
                Path.Combine(outer, "dlgs.ini"),
                SettingsManager.GetIniFilePath("dlgs.ini"));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void WorkspaceLayoutSerializer_ReadsLegacyRawWidthsAndWritesCaptureDpi()
    {
        WorkspaceLayoutState legacy = WorkspaceLayoutSerializer.DeserializeOrDefault(
            "{\"LeftPaneWidth\":260,\"CenterPaneWidth\":820}");

        Assert.Equal(0, legacy.PaneWidthDpi);
        Assert.Equal(260, legacy.LeftPaneWidth);
        Assert.Equal(820, legacy.CenterPaneWidth);

        string serialized = WorkspaceLayoutSerializer.Serialize(new WorkspaceLayoutState
        {
            PaneWidthDpi = 144,
            LeftPaneWidth = 390,
            CenterPaneWidth = 1230
        });
        WorkspaceLayoutState restored = WorkspaceLayoutSerializer.DeserializeOrDefault(serialized);

        Assert.Equal(144, restored.PaneWidthDpi);
        Assert.Equal(390, restored.LeftPaneWidth);
        Assert.Equal(1230, restored.CenterPaneWidth);
    }

    [Fact]
    public void SaveAndLoadSettings_RoundTripsCurrentSchema()
    {
        var settings = new AppSettings
        {
            ImportPath = @"C:\temp\import",
            PartsPath = @"C:\temp\parts",
            StlPath = @"C:\temp\stl",
            StepPath = @"C:\temp\step",
            ScreenshotFormat = ScreenshotExportSettings.Jpeg,
            StlNamingMask = "{FILENAME}_{DATE}",
            StepNamingMask = "{DATE}_{FILENAME}",
            ScreenshotNamingMask = "Screenshot_{FILENAME}_{DATE}",
            ReverseScrollWheel = true,
            ProcessAllPartsOnImport = true,
            BackgroundColor = "DarkGray",
            WindowColor = "Black",
            ThemeMode = "Dark",
            AccentColor = "#123456",
            ViewportBackground = "Light Blue",
            UiDensity = "Compact",
            CommandIconDisplay = IconDisplayMode.Small,
            ShowLineNumbers = false,
            ShowStatusHints = false,
            LastWorkspaceLayout = "{\"LeftPaneWidth\":300}",
            UseCompactCommandBar = true,
            FeatureArcSegments = 32,
            ViewRenderMode = "Metal",
            ShowOverlayLines = false,
            RenderCubeMode = "Directional Arrows",
            OrientationWidgetSize = 5,
            ShowFace = true,
            FontSize = 12
        };

        string tempDir = Path.Combine(Path.GetTempPath(), "dstver-settings-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string iniPath = Path.Combine(tempDir, "appConfig.ini");

        try
        {
            SettingsManager.SaveSettings(settings, iniPath);
            AppSettings loaded = SettingsManager.LoadSettings(iniPath);

            Assert.Equal(settings.ImportPath, loaded.ImportPath);
            Assert.Equal(settings.PartsPath, loaded.PartsPath);
            Assert.Equal(settings.StlPath, loaded.StlPath);
            Assert.Equal(settings.StepPath, loaded.StepPath);
            Assert.Equal(settings.ScreenshotFormat, loaded.ScreenshotFormat);
            Assert.Equal(settings.StlNamingMask, loaded.StlNamingMask);
            Assert.Equal(settings.StepNamingMask, loaded.StepNamingMask);
            Assert.Equal(settings.ScreenshotNamingMask, loaded.ScreenshotNamingMask);
            Assert.Equal(settings.ReverseScrollWheel, loaded.ReverseScrollWheel);
            Assert.Equal(settings.ProcessAllPartsOnImport, loaded.ProcessAllPartsOnImport);
            Assert.Equal(settings.BackgroundColor, loaded.BackgroundColor);
            Assert.Equal(settings.WindowColor, loaded.WindowColor);
            Assert.Equal(settings.ThemeMode, loaded.ThemeMode);
            Assert.Equal(settings.AccentColor, loaded.AccentColor);
            Assert.Equal(settings.ViewportBackground, loaded.ViewportBackground);
            Assert.Equal(settings.UiDensity, loaded.UiDensity);
            Assert.Equal(settings.CommandIconDisplay, loaded.CommandIconDisplay);
            Assert.Equal(settings.ShowLineNumbers, loaded.ShowLineNumbers);
            Assert.Equal(settings.ShowStatusHints, loaded.ShowStatusHints);
            Assert.Equal(settings.LastWorkspaceLayout, loaded.LastWorkspaceLayout);
            Assert.Equal(settings.UseCompactCommandBar, loaded.UseCompactCommandBar);
            Assert.Equal(settings.FeatureArcSegments, loaded.FeatureArcSegments);
            Assert.Equal(settings.ViewRenderMode, loaded.ViewRenderMode);
            Assert.Equal(settings.ShowOverlayLines, loaded.ShowOverlayLines);
            Assert.Equal(settings.RenderCubeMode, loaded.RenderCubeMode);
            Assert.Equal(settings.OrientationWidgetSize, loaded.OrientationWidgetSize);
            Assert.Equal(settings.ShowFace, loaded.ShowFace);
            Assert.Equal(settings.FontSize, loaded.FontSize);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void LegacyIniFolder_IsMigratedToTargetFolder_WhenTargetMissing()
    {
        Type managerType = typeof(SettingsManager);
        MethodInfo? ensureMethod = managerType.GetMethod("EnsureIniDirectoryReady", BindingFlags.NonPublic | BindingFlags.Static);
        FieldInfo? checkedField = managerType.GetField("iniMigrationChecked", BindingFlags.NonPublic | BindingFlags.Static);

        Assert.NotNull(ensureMethod);
        Assert.NotNull(checkedField);

        string migrationToken = Guid.NewGuid().ToString("N");
        string legacyFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IniFiles");
        string legacyFile = Path.Combine(legacyFolder, $"legacy-{migrationToken}.ini");
        string targetFolder = Path.Combine(Path.GetTempPath(), "dstver-migration-tests", migrationToken);
        string targetFile = Path.Combine(targetFolder, Path.GetFileName(legacyFile));

        try
        {
            checkedField!.SetValue(null, false);
            Directory.CreateDirectory(legacyFolder);
            File.WriteAllText(legacyFile, "[Test]\r\nKey=Value\r\n");

            ensureMethod!.Invoke(null, [targetFolder]);

            Assert.True(Directory.Exists(targetFolder));
            Assert.True(File.Exists(targetFile));
        }
        finally
        {
            checkedField!.SetValue(null, false);

            if (File.Exists(legacyFile))
            {
                File.Delete(legacyFile);
            }

            if (Directory.Exists(targetFolder))
            {
                Directory.Delete(targetFolder, recursive: true);
            }
        }
    }
}
