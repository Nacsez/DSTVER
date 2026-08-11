using System.Reflection;
using System.Text;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ViewportLegendSettingsTests
{
    [Fact]
    public void NewAndExistingConfigurationsKeepTheViewportLegendVisible()
    {
        Assert.True(new AppSettings().ShowViewportLegend);

        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-viewport-legend-settings",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appConfig.ini");
        try
        {
            File.WriteAllText(
                path,
                $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
                "[Workspace]\r\nShowLineNumbers=False\r\n",
                new UTF8Encoding(false));

            SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

            Assert.True(result.Settings.ShowViewportLegend);
            Assert.Equal(SettingsSchemaStatus.Current, result.SchemaStatus);
            Assert.Empty(result.Diagnostics);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ViewportLegendPreferenceRoundTripsIndependently(bool expectedVisibility)
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-viewport-legend-settings",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appConfig.ini");
        try
        {
            var settings = new AppSettings
            {
                ShowViewportLegend = expectedVisibility,
                ShowOverlayLines = !expectedVisibility,
                ShowFace = !expectedVisibility,
                ShowStatusHints = !expectedVisibility
            };

            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, path);
            SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(path);

            Assert.True(saveResult.Succeeded);
            Assert.Empty(saveResult.Diagnostics);
            Assert.Equal(expectedVisibility, loadResult.Settings.ShowViewportLegend);
            Assert.Equal(!expectedVisibility, loadResult.Settings.ShowOverlayLines);
            Assert.Equal(!expectedVisibility, loadResult.Settings.ShowFace);
            Assert.Equal(!expectedVisibility, loadResult.Settings.ShowStatusHints);
            Assert.Contains(
                $"ShowViewportLegend={expectedVisibility}",
                File.ReadAllText(path),
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MainFormAppliesLegendPreferenceOnlyToTheHudPanel() =>
        RunOnStaThread(() =>
        {
            using var form = new MainForm();
            AppSettings settings = GetField<AppSettings>(form, "appSettings");
            Panel legend = GetField<Panel>(form, "viewportHudPanel");
            Control viewport = GetField<Control>(form, "glControl");
            Control footer = GetField<Control>(form, "statusBar");
            bool viewportWasLocallyVisible = GetLocalVisibleState(viewport);
            bool footerWasLocallyVisible = GetLocalVisibleState(footer);
            bool overlayWasEnabled = GetField<bool>(form, "showOverlayLines");

            settings.ShowViewportLegend = false;
            Invoke(form, "ApplyViewportLegendVisibility");

            Assert.False(GetLocalVisibleState(legend));
            Assert.Equal(viewportWasLocallyVisible, GetLocalVisibleState(viewport));
            Assert.Equal(footerWasLocallyVisible, GetLocalVisibleState(footer));
            Assert.Equal(overlayWasEnabled, GetField<bool>(form, "showOverlayLines"));

            settings.ShowViewportLegend = true;
            Invoke(form, "ApplyViewportLegendVisibility");

            Assert.True(GetLocalVisibleState(legend));
            Assert.Equal(viewportWasLocallyVisible, GetLocalVisibleState(viewport));
            Assert.Equal(footerWasLocallyVisible, GetLocalVisibleState(footer));
            Assert.Equal(overlayWasEnabled, GetField<bool>(form, "showOverlayLines"));
        });

    private static bool GetLocalVisibleState(Control control)
    {
        const int stateVisible = 0x00000002;
        MethodInfo method = typeof(Control).GetMethod(
            "GetState",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (bool)method.Invoke(control, [stateVisible])!;
    }

    private static T GetField<T>(object instance, string name)
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (T)field.GetValue(instance)!;
    }

    private static void Invoke(object instance, string methodName)
    {
        MethodInfo method = instance.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        method.Invoke(instance, null);
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER viewport legend settings test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(
            thread.Join(TimeSpan.FromSeconds(15)),
            "STA viewport legend settings test did not complete within 15 seconds.");
        if (failure is not null)
        {
            throw new AggregateException(
                "STA viewport legend settings test failed.",
                failure);
        }
    }
}
