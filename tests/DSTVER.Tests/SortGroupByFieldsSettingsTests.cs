using System.Reflection;
using System.Text;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class SortGroupByFieldsSettingsTests
{
    [Fact]
    public void MissingPreferenceUsesDefaultFalseWithoutSchemaMigration()
    {
        Assert.False(new AppSettings().SortGroupByFields);

        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            path,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Workspace]\r\nShowLineNumbers=False\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.False(result.Settings.SortGroupByFields);
        Assert.Equal(SettingsSchemaStatus.Current, result.SchemaStatus);
        Assert.True(result.MigrationPersisted);
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreferenceRoundTripsUnderWorkspace(bool expected)
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        var settings = new AppSettings
        {
            SortGroupByFields = expected,
            ShowViewportLegend = !expected
        };

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

        Assert.True(saveResult.Succeeded);
        Assert.Empty(saveResult.Diagnostics);
        Assert.Empty(loadResult.Diagnostics);
        Assert.Equal(expected, loadResult.Settings.SortGroupByFields);
        Assert.Equal(!expected, loadResult.Settings.ShowViewportLegend);
        string saved = File.ReadAllText(path);
        Assert.Contains("[Workspace]", saved, StringComparison.Ordinal);
        Assert.Contains($"SortGroupByFields={expected}", saved, StringComparison.Ordinal);
        Assert.Contains(
            $"SchemaVersion={SettingsSchema.CurrentVersion}",
            saved,
            StringComparison.Ordinal);
    }

    [Fact]
    public void OptionsCheckboxIsAccessibleAndSavesAnIsolatedCandidate()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        var ownerSettings = new AppSettings { SortGroupByFields = false };
        using var form = new SettingsForm(ownerSettings, path);
        AntdUI.Checkbox checkbox =
            GetField<AntdUI.Checkbox>(form, "sortGroupByFieldsCheckBox");
        ToolTip toolTip = GetField<ToolTip>(form, "settingsToolTip");

        Assert.Equal("Sort Group By Fields", checkbox.Text);
        Assert.Equal("Sort Group By Fields", checkbox.AccessibleName);
        Assert.False(checkbox.Checked);
        Assert.Contains("group headers", checkbox.AccessibleDescription, StringComparison.Ordinal);
        Assert.Equal(checkbox.AccessibleDescription, toolTip.GetToolTip(checkbox));

        checkbox.Checked = true;
        InvokeSave(form);

        Assert.False(ownerSettings.SortGroupByFields);
        Assert.True(SettingsManager.LoadSettings(path).SortGroupByFields);
    }

    [Fact]
    public void CancelAndFailedCandidateSaveLeaveOwnerPreferenceUnchanged()
    {
        using TempDirectory temp = TempDirectory.Create();
        string path = Path.Combine(temp.Path, "appConfig.ini");
        var ownerSettings = new AppSettings { SortGroupByFields = false };
        SettingsManager.SaveSettings(ownerSettings, path);
        byte[] originalBytes = File.ReadAllBytes(path);

        using (var form = new SettingsForm(ownerSettings, path))
        {
            GetField<AntdUI.Checkbox>(form, "sortGroupByFieldsCheckBox").Checked = true;
            form.DialogResult = DialogResult.Cancel;
        }

        Assert.False(ownerSettings.SortGroupByFields);
        Assert.Equal(originalBytes, File.ReadAllBytes(path));

        string unsupportedPath = Path.Combine(temp.Path, "future.ini");
        byte[] unsupportedBytes = Encoding.UTF8.GetBytes(
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion + 1}\r\n");
        File.WriteAllBytes(unsupportedPath, unsupportedBytes);
        AppSettings candidate = ownerSettings.CreateSnapshot();
        candidate.SortGroupByFields = true;

        SettingsSaveResult result = SettingsManager.TrySaveSettings(candidate, unsupportedPath);

        Assert.False(result.Succeeded);
        Assert.False(ownerSettings.SortGroupByFields);
        Assert.Equal(unsupportedBytes, File.ReadAllBytes(unsupportedPath));
    }

    private static T GetField<T>(object instance, string name)
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing field '{name}'.");
        return (T)field.GetValue(instance)!;
    }

    private static void InvokeSave(SettingsForm form)
    {
        MethodInfo method = typeof(SettingsForm).GetMethod(
            "SaveButton_Click",
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException("Missing SettingsForm save handler.");
        method.Invoke(form, [null, EventArgs.Empty]);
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
                "dstver-sort-group-settings",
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
