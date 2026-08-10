using System.Text;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class OrientationWidgetIntegrationTests
{
    [Fact]
    public void NewSettingsKeepTheExistingClassicCubeAndFaceIndicatorOff()
    {
        var settings = new AppSettings();

        Assert.Equal(
            OrientationWidgetPresentation.ClassicSettingValue,
            settings.RenderCubeMode);
        Assert.Equal(
            OrientationWidgetPresentation.DefaultSizeLevel,
            settings.OrientationWidgetSize);
        Assert.False(settings.ShowFace);
    }

    [Fact]
    public void RemoteDirectionalArrowSettingRoundTripsWithoutChangingIconSettings()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-orientation-widget-settings",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appConfig.ini");
        try
        {
            var settings = new AppSettings
            {
                RenderCubeMode = "Directional Arrows",
                OrientationWidgetSize = 5,
                ShowFace = true,
                CommandIconDisplay = IconDisplayMode.Large
            };

            SettingsManager.SaveSettings(settings, path);
            SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

            Assert.Equal("Directional Arrows", result.Settings.RenderCubeMode);
            Assert.Equal(5, result.Settings.OrientationWidgetSize);
            Assert.True(result.Settings.ShowFace);
            Assert.Equal(IconDisplayMode.Large, result.Settings.CommandIconDisplay);
            Assert.DoesNotContain(
                result.Diagnostics,
                diagnostic => diagnostic.Code ==
                    "DSTVER-SETTINGS-RENDER-CUBE-MODE-NORMALIZED");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ObsoleteRenderModeMatchedWidgetFailsSafeToClassicWithDiagnostic()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-orientation-widget-settings",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "appConfig.ini");
        try
        {
            File.WriteAllText(
                path,
                $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
                "[Appearance]\r\nRenderCubeMode=Match Render Mode\r\n",
                new UTF8Encoding(false));

            SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(path);

            Assert.Equal("Classic", result.Settings.RenderCubeMode);
            SettingsDiagnostic diagnostic = Assert.Single(
                result.Diagnostics,
                candidate => candidate.Code ==
                    "DSTVER-SETTINGS-RENDER-CUBE-MODE-NORMALIZED");
            Assert.Equal(SettingsDiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Contains("Directional Arrows", diagnostic.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MainViewportBranchesOnlyTheWidgetDrawAndClassicPicking()
    {
        string rendering = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));

        Assert.Contains(
            "GetOrientationWidgetMode() == OrientationWidgetMode.DirectionalArrows",
            rendering,
            StringComparison.Ordinal);
        Assert.Contains("renderCube.DrawDirectionalArrows();", rendering, StringComparison.Ordinal);
        Assert.Contains("renderCube.Draw();", rendering, StringComparison.Ordinal);
        Assert.Contains("appSettings.OrientationWidgetSize", rendering, StringComparison.Ordinal);
        Assert.Equal(
            1.0f,
            OrientationCubeInteraction.GetViewportScaleFactor(
                OrientationWidgetPresentation.DefaultSizeLevel));
        Assert.True(
            rendering.Split(
                "OrientationWidgetPresentation.SupportsFacePicking(",
                StringSplitOptions.None).Length - 1 >= 2);

        int widgetBranch = rendering.IndexOf(
            "if (GetOrientationWidgetMode() == OrientationWidgetMode.DirectionalArrows)",
            StringComparison.Ordinal);
        int branchEnd = rendering.IndexOf(
            "GL.BindVertexArray(0);",
            widgetBranch,
            StringComparison.Ordinal);
        Assert.True(widgetBranch >= 0 && branchEnd > widgetBranch);
        string widgetDraw = rendering[widgetBranch..branchEnd];
        Assert.DoesNotContain("showOverlayLines", widgetDraw, StringComparison.Ordinal);
        Assert.DoesNotContain("renderViewMode", widgetDraw, StringComparison.Ordinal);
        Assert.DoesNotContain("DrawMarking", widgetDraw, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsAndHudExposeOnlyTheConservativeWidgetOptions()
    {
        string settingsForm = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "SettingsForm.cs"));
        string status = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Status.cs"));

        Assert.Contains("OrientationWidgetChoices", settingsForm, StringComparison.Ordinal);
        Assert.Contains("Orientation widget", settingsForm, StringComparison.Ordinal);
        Assert.Contains("Classic keeps the current clickable colored cube", settingsForm, StringComparison.Ordinal);
        Assert.Contains("IconDisplayChoices = [\"None\", \"Small\", \"Large\"]", settingsForm, StringComparison.Ordinal);
        Assert.DoesNotContain("ButtonIconMode", settingsForm, StringComparison.Ordinal);
        Assert.Contains("appSettings.ShowFace", status, StringComparison.Ordinal);
        Assert.Contains("OrientationFaceResolver.GetNearestFace", status, StringComparison.Ordinal);
        Assert.Contains("Environment.NewLine", status, StringComparison.Ordinal);
        Assert.Contains("Nearest face:", status, StringComparison.Ordinal);
    }

    [Fact]
    public void WidgetChoiceIsOutsideThePartPresentationPlanAndDrawOrder()
    {
        string contract = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "Core",
            "Rendering",
            "ViewportPresentationContract.cs"));
        string rendering = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));

        Assert.DoesNotContain("OrientationWidget", contract, StringComparison.Ordinal);
        int plan = rendering.IndexOf(
            "ViewportRenderPlan renderPlan = ViewportPresentationContract.CreatePlan(",
            StringComparison.Ordinal);
        int markings = rendering.IndexOf("DrawMarkingPass(meshRenderer);", plan, StringComparison.Ordinal);
        int widget = rendering.IndexOf(
            "if (GetOrientationWidgetMode() == OrientationWidgetMode.DirectionalArrows)",
            markings,
            StringComparison.Ordinal);
        Assert.True(plan >= 0 && markings > plan && widget > markings);
        Assert.DoesNotContain(
            "GetOrientationWidgetMode",
            rendering[plan..markings],
            StringComparison.Ordinal);
        Assert.Contains("try", rendering[markings..widget], StringComparison.Ordinal);
        int widgetFinally = rendering.IndexOf("finally", widget, StringComparison.Ordinal);
        int swap = rendering.IndexOf("glControl.SwapBuffers();", widget, StringComparison.Ordinal);
        Assert.True(widgetFinally > widget && swap > widgetFinally);

        foreach (ViewportRenderMode surfaceMode in ViewportPresentationContract.SupportedModes)
        {
            foreach (bool overlaysEnabled in new[] { false, true })
            {
                ViewportRenderPlan planForSurface = ViewportPresentationContract.CreatePlan(
                    surfaceMode,
                    overlaysEnabled);
                Assert.True(planForSurface.DrawGeometryMarkings);
                Assert.True(planForSurface.DrawTextMarkings);
                Assert.Equal(overlaysEnabled, planForSurface.DrawContourOverlays);
            }
        }
    }

    [Fact]
    public void RejectedRemoteIconContractCannotLeakIntoProtectedUiSources()
    {
        string[] protectedFiles =
        [
            "Infrastructure/Settings/AppSettings.cs",
            "Infrastructure/Settings/SettingsManager.cs",
            "UI/Forms/SettingsForm.cs",
            "UI/Controls/ModernCommandBar.cs",
            "Infrastructure/Branding/BrandIconProvider.cs"
        ];

        foreach (string relativePath in protectedFiles)
        {
            string source = File.ReadAllText(Path.Combine(
                TestPaths.RepoRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            Assert.DoesNotContain("ButtonIconMode", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Simplified", source, StringComparison.Ordinal);
        }

        string settingsForm = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "SettingsForm.cs"));
        Assert.Contains(
            "IconDisplayChoices = [\"None\", \"Small\", \"Large\"]",
            settingsForm,
            StringComparison.Ordinal);
    }
}
