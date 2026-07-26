using System.Text.RegularExpressions;

namespace DSTVER.Tests;

public sealed class UiSurfaceContractTests
{
    [Fact]
    public void CommandBar_UsesOneCombinedOverlayAndXRayCommand()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));

        Assert.Single(
            Regex.Matches(
                source,
                "Id\\s*=\\s*\"toggle-overlays\"",
                RegexOptions.CultureInvariant)
                .Cast<Match>());

        Assert.DoesNotContain("Id = \"render-xray\"", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Shortcut = Keys.Control | Keys.D5", source, StringComparison.Ordinal);

        Match toggle = Regex.Match(
            source,
            "private void ToggleOverlayLines\\(\\)(?<body>.*?)private void SyncRenderModeFromSettings",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(toggle.Success);
        Assert.Contains("RenderViewMode.XRay", toggle.Value, StringComparison.Ordinal);
        Assert.Contains("lastSolidRenderViewMode", toggle.Value, StringComparison.Ordinal);
        Assert.Contains(
            "appSettings.LastSolidRenderMode = mode.ToString();",
            source,
            StringComparison.Ordinal);
        Match sync = Regex.Match(
            source,
            "private void SyncRenderModeFromSettings\\(\\)(?<body>.*?)" +
            "private static bool TryParseSolidRenderMode",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(sync.Success);
        Assert.Contains(
            "appSettings.LastSolidRenderMode",
            sync.Value,
            StringComparison.Ordinal);

        Match cycle = Regex.Match(
            source,
            "private void CycleRenderMode\\(\\)(?<body>.*?)private void SetRenderMode",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(cycle.Success);
        Assert.DoesNotContain("RenderViewMode.XRay", cycle.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void ResetView_IsOneCommandBoundToResetAndFit()
    {
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));
        string rendering = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));

        Assert.Single(
            Regex.Matches(
                commands,
                "Id\\s*=\\s*\"reset-view\"",
                RegexOptions.CultureInvariant)
                .Cast<Match>());
        Assert.Contains(
            "Execute = () => redrawButton_Click(this, EventArgs.Empty)",
            commands,
            StringComparison.Ordinal);
        Assert.Contains(
            "cameraNavigation.ResetAndFit(cameraState)",
            rendering,
            StringComparison.Ordinal);
    }

    [Fact]
    public void OverlayOff_GatesContourAndMarkingPassesAndToggleRefreshesHud()
    {
        string rendering = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));

        Assert.Matches(
            "if \\(showOverlayLines\\)\\s*\\{\\s*" +
            "DrawOverlayPasses\\(meshRenderer, modeProfile\\);\\s*" +
            "DrawMarkingPass\\(meshRenderer, modeProfile\\);\\s*\\}",
            rendering);
        Assert.Contains(
            "renderer.DrawMarkingOverlays",
            rendering,
            StringComparison.Ordinal);
        Assert.Contains(
            "renderer.DrawTextMarkingOverlays",
            rendering,
            StringComparison.Ordinal);
        Assert.Contains(
            "viewportVisualPalette.GeometryMarking",
            rendering,
            StringComparison.Ordinal);
        Assert.Contains(
            "viewportVisualPalette.TextMarking",
            rendering,
            StringComparison.Ordinal);

        Match setMode = Regex.Match(
            commands,
            "private void SetRenderMode\\(.*?\\)(?<body>.*?)private void ToggleOverlayLines",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(setMode.Success);
        Assert.Contains("UpdateHud();", setMode.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeForms_UseDpiScalingAndPartsGridDefersStatePersistence()
    {
        string commandPalette = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "CommandPaletteForm.cs"));
        string settings = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "SettingsForm.cs"));
        string partsList = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "PartsListForm.cs"));

        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", commandPalette, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", settings, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", partsList, StringComparison.Ordinal);
        Assert.Contains("suppressGridStatePersistence = true", partsList, StringComparison.Ordinal);
        Assert.Contains("if (!suppressGridStatePersistence)", partsList, StringComparison.Ordinal);
        Assert.Contains("suppressGridStatePersistence = false", partsList, StringComparison.Ordinal);
    }

    [Fact]
    public void InlineExportCaptions_NameValidatedBetaFormatsAndKeepDetailsInTooltips()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));

        Assert.Contains("exportSTLInlineButton.Text = \"Validated STL (Beta)\";", source, StringComparison.Ordinal);
        Assert.Contains("exportSTEPInlineButton.Text = \"Faceted STEP (Beta)\";", source, StringComparison.Ordinal);
        Assert.Contains("captureInlineButton.Text = \"Screenshot\";", source, StringComparison.Ordinal);
        Assert.Contains("\"Export topology-validated STL beta (millimetres assumed).\"", source, StringComparison.Ordinal);
        Assert.Contains("\"Export a shaded, topology-validated faceted STEP beta solid.\"", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Experimental Wire STEP", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ReloadAndReprocess_PreservesCameraWhileNewSelectionsStillFit()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));

        Assert.Contains("preserveCamera: true", source, StringComparison.Ordinal);
        Assert.Contains("forceGeometryRebuild: true", source, StringComparison.Ordinal);
        Assert.Contains(
            "InvalidateGeometryCache(fitCameraOnNextBuild: !preserveCamera);",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void GeometryProcessing_UsesBackgroundGenerationNominalPreviewAndSessionCache()
    {
        string rendering = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));
        string processing = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.GeometryProcessing.cs"));
        string designer = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Designer.cs"));

        Match ensure = Regex.Match(
            rendering,
            "private void EnsureGeometryBuilt\\(\\)(?<body>.*?)" +
            "private void FitCameraToMesh",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(ensure.Success);
        Assert.DoesNotContain("DstvGeometryBuilder.Build", ensure.Value, StringComparison.Ordinal);
        Assert.DoesNotContain(".Build(currentParseResult", ensure.Value, StringComparison.Ordinal);
        Assert.Contains("ApplyPendingGeometryWork();", ensure.Value, StringComparison.Ordinal);

        string state = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.State.cs"));
        Assert.Contains("GenerationWorkCoordinator", state, StringComparison.Ordinal);
        Assert.Contains("BoundedLruCache", state, StringComparison.Ordinal);
        Assert.Contains("RunLatestAsync", processing, StringComparison.Ordinal);
        Assert.Contains("UnifiedProfileMeshBuilder.BuildNominal", processing, StringComparison.Ordinal);
        Assert.Contains("geometryBuildSemaphore", processing, StringComparison.Ordinal);
        Assert.Contains("SourceSnapshot?.Sha256", processing, StringComparison.Ordinal);
        Assert.Contains("DstvGeometryBuilder.AlgorithmVersion", processing, StringComparison.Ordinal);
        Assert.Contains("CanonicalWeight(presentation.CanonicalResult)", processing, StringComparison.Ordinal);
        Assert.Contains("OverlayDebugLogger.Write(message)", processing, StringComparison.Ordinal);
        Assert.Contains("forceRebuild", processing, StringComparison.Ordinal);
        Assert.Contains("geometryProgressBar", designer, StringComparison.Ordinal);
        Assert.Contains("ProgressBarStyle.Marquee", designer, StringComparison.Ordinal);
        Assert.Contains("PrepareDetailedRenderBuffers", processing, StringComparison.Ordinal);
        Assert.Contains("BuildFromPreparedBuffers", processing, StringComparison.Ordinal);
        Assert.Contains(
            "CreateGeometryBuildOptions(arcSegments, cancellationToken)",
            processing,
            StringComparison.Ordinal);
        Assert.Contains(
            "bool fitFinalCamera = finalUpload.FitCamera && cameraFitPending;",
            processing,
            StringComparison.Ordinal);

        Match publish = Regex.Match(
            processing,
            "private void ApplyPendingGeometryWork\\(\\)(?<body>.*?)" +
            "private void HandleGeometryProcessingFailure",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(publish.Success);
        Assert.DoesNotContain("BuildFromMesh(", publish.Value, StringComparison.Ordinal);

        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        Assert.Contains(
            "CancelGeometryProcessing();",
            import,
            StringComparison.Ordinal);
        Assert.Contains(
            "headerizer = new Headerizer();",
            import,
            StringComparison.Ordinal);
    }
}
