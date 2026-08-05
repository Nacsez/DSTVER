using System.Text;
using DSTVER.Core.Rendering.Camera;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class AppearanceAndExportSettingsTests
{
    [Fact]
    public void NewAppearanceDefaultsPreserveTheExistingPresentation()
    {
        var settings = new AppSettings();

        Assert.Equal("Classic", settings.RenderCubeMode);
        Assert.False(settings.ShowFace);
        Assert.Equal("Simplified", settings.ButtonIconMode);
        Assert.False(string.IsNullOrWhiteSpace(settings.StlPath));
        Assert.False(string.IsNullOrWhiteSpace(settings.StepPath));
    }

    [Theory]
    [InlineData("RenderCubeMode", "Unknown widget", "Classic", "DSTVER-SETTINGS-RENDER-CUBE-MODE-NORMALIZED")]
    [InlineData("ButtonIconMode", "Huge", "Simplified", "DSTVER-SETTINGS-BUTTON-ICON-MODE-NORMALIZED")]
    public void UnsupportedAppearanceChoiceUsesSafeDefaultAndReportsDiagnostic(
        string key,
        string configuredValue,
        string expectedValue,
        string expectedDiagnostic)
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-appearance-settings-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appConfig.ini");
        try
        {
            File.WriteAllText(
                path,
                $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
                $"[Appearance]\r\n{key}={configuredValue}\r\n",
                new UTF8Encoding(false));

            SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

            string actualValue = key == "RenderCubeMode"
                ? result.Settings.RenderCubeMode
                : result.Settings.ButtonIconMode;
            Assert.Equal(expectedValue, actualValue);
            SettingsDiagnostic diagnostic = Assert.Single(result.Diagnostics);
            Assert.Equal(expectedDiagnostic, diagnostic.Code);
            Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(CanonicalCameraView.Front)]
    [InlineData(CanonicalCameraView.Back)]
    [InlineData(CanonicalCameraView.Left)]
    [InlineData(CanonicalCameraView.Right)]
    [InlineData(CanonicalCameraView.Top)]
    [InlineData(CanonicalCameraView.Bottom)]
    public void FaceResolverRecognizesCanonicalViews(CanonicalCameraView expected)
    {
        CameraOrientation orientation = CameraOrientation.ForCanonicalView(expected);

        Assert.Equal(expected, OrientationFaceResolver.GetNearestFace(orientation));
    }

    [Fact]
    public void ExportDirectoryUsesConfiguredExistingFolder()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-export-path-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Assert.Equal(
                Path.GetFullPath(directory),
                MainForm.ResolveExportDirectory(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ExportDirectoryFallsBackWhenConfiguredFolderIsMissing()
    {
        string missing = Path.Combine(
            Path.GetTempPath(),
            "dstver-export-path-tests",
            Guid.NewGuid().ToString("N"));

        string resolved = MainForm.ResolveExportDirectory(missing);

        Assert.True(Directory.Exists(resolved));
        Assert.NotEqual(Path.GetFullPath(missing), resolved);
    }
}
