using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ExportDirectorySettingsTests
{
    [Fact]
    public void NewSettings_DefaultBothExportDirectoriesToDocuments()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var settings = new AppSettings();

        Assert.Equal(documents, settings.StlPath);
        Assert.Equal(documents, settings.StepPath);
    }

    [Fact]
    public void ResolveExportDirectory_UsesConfiguredExistingFolder()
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
    public void ResolveExportDirectory_MissingFolderFallsBackToExistingLocation()
    {
        string missing = Path.Combine(
            Path.GetTempPath(),
            "dstver-export-path-tests",
            Guid.NewGuid().ToString("N"));

        string resolved = MainForm.ResolveExportDirectory(missing);

        Assert.True(Directory.Exists(resolved));
        Assert.NotEqual(Path.GetFullPath(missing), resolved);
    }

    [Fact]
    public void ExportDialogs_KeepFolderAndBasenameResponsibilitiesSeparate()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));

        Assert.Contains("InitialDirectory = initialDirectory", source, StringComparison.Ordinal);
        Assert.Contains("FileName = defaultFileName", source, StringComparison.Ordinal);
        Assert.Contains(
            "isStep ? appSettings.StepPath : appSettings.StlPath",
            source,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Path.Combine(initialDirectory, defaultFileName)", source, StringComparison.Ordinal);
    }
}
