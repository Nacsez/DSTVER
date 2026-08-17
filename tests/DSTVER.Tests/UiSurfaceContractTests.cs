using System.Text.RegularExpressions;

namespace DSTVER.Tests;

public sealed class UiSurfaceContractTests
{
    [Fact]
    public void CommandBar_ExposesFourSurfaceModesAndIndependentOverlayCommand()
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

        Assert.Contains("Id = \"render-translucent-blue\"", source, StringComparison.Ordinal);
        Assert.Contains("Id = \"render-light-gray\"", source, StringComparison.Ordinal);
        Assert.Contains("Id = \"render-colored-faces\"", source, StringComparison.Ordinal);
        Assert.Contains("Id = \"render-metal\"", source, StringComparison.Ordinal);
        Assert.Contains("Shortcut = Keys.Control | Keys.D1", source, StringComparison.Ordinal);
        Assert.Contains("Shortcut = Keys.Control | Keys.D2", source, StringComparison.Ordinal);
        Assert.Contains("Shortcut = Keys.Control | Keys.D3", source, StringComparison.Ordinal);
        Assert.Contains("Shortcut = Keys.Control | Keys.D4", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Shortcut = Keys.Control | Keys.D5", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Shortcut = Keys.Control | Keys.D6", source, StringComparison.Ordinal);

        Match toggle = Regex.Match(
            source,
            "private void ToggleOverlayLines\\(\\)(?<body>.*?)private void SyncRenderModeFromSettings",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(toggle.Success);
        Assert.Contains("showOverlayLines = !showOverlayLines", toggle.Value, StringComparison.Ordinal);
        Assert.Contains("appSettings.ShowOverlayLines = showOverlayLines", toggle.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("SetRenderMode", toggle.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("ViewportRenderMode", toggle.Value, StringComparison.Ordinal);
        Match sync = Regex.Match(
            source,
            "private void SyncRenderModeFromSettings\\(\\)(?<body>.*?)" +
            "private static string GetRenderModeDisplayName",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(sync.Success);
        Assert.Contains("appSettings.ShowOverlayLines", sync.Value, StringComparison.Ordinal);

        Match cycle = Regex.Match(
            source,
            "private void CycleRenderMode\\(\\)(?<body>.*?)private void SetRenderMode",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(cycle.Success);
        Assert.Contains("ViewportPresentationContract.SupportedModes", cycle.Value, StringComparison.Ordinal);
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
    public void OverlayOnlyGatesContours_WhileMarkingsAlwaysRenderAndToggleRefreshesHud()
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
            "if \\(renderPlan.DrawContourOverlays && canDrawSelectedGeometry\\)\\s*\\{\\s*" +
            "DrawOverlayPasses\\(meshRenderer\\);\\s*\\}",
            rendering);
        Assert.Matches(
            "if \\(canDrawSelectedGeometry &&\\s*" +
            "renderPlan.DrawGeometryMarkings &&\\s*" +
            "renderPlan.DrawTextMarkings\\)\\s*\\{\\s*" +
            "DrawMarkingPass\\(meshRenderer\\);\\s*\\}",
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
        Assert.Equal(
            2,
            Regex.Matches(rendering, "renderer\\.DrawMarkingOverlays\\(").Count);
        Assert.Equal(
            2,
            Regex.Matches(rendering, "renderer\\.DrawTextMarkingOverlays\\(").Count);

        Match setMode = Regex.Match(
            commands,
            "private void SetRenderMode\\(.*?\\)(?<body>.*?)private void ToggleOverlayLines",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(setMode.Success);
        Assert.Contains("UpdateHud();", setMode.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("showOverlayLines =", setMode.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeForms_UseDpiScalingAndPartsGridDefersStatePersistence()
    {
        string main = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Designer.cs"));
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
        string fileReader = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Controls",
            "DSTVFileReader.Designer.cs"));

        Assert.Contains("AutoScaleDimensions = new SizeF(96F, 96F);", main, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", main, StringComparison.Ordinal);
        Assert.DoesNotContain("AutoScaleMode = AutoScaleMode.Font;", main, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", commandPalette, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", settings, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", partsList, StringComparison.Ordinal);
        Assert.Contains("AutoScaleDimensions = new SizeF(96F, 96F);", fileReader, StringComparison.Ordinal);
        Assert.Contains("AutoScaleMode = AutoScaleMode.Dpi;", fileReader, StringComparison.Ordinal);
        Assert.DoesNotContain("AutoScaleMode = AutoScaleMode.Font;", fileReader, StringComparison.Ordinal);
        Assert.Contains("suppressGridStatePersistence = true", partsList, StringComparison.Ordinal);
        Assert.Contains("if (!suppressGridStatePersistence)", partsList, StringComparison.Ordinal);
        Assert.Contains("suppressGridStatePersistence = false", partsList, StringComparison.Ordinal);
    }

    [Fact]
    public void RibbonExports_RemainWhileRedundantInspectorExportSurfaceIsAbsent()
    {
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));
        string designer = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Designer.cs"));

        Assert.Contains("Id = \"export-stl\"", commands, StringComparison.Ordinal);
        Assert.Contains("Id = \"export-step\"", commands, StringComparison.Ordinal);
        Assert.Contains("Id = \"screenshot\"", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("exportTabPage", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("exportSTLInlineButton", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("captureInlineButton", designer, StringComparison.Ordinal);
        Assert.DoesNotContain("Experimental Wire STEP", commands, StringComparison.Ordinal);
    }

    [Fact]
    public void PartsListBestFit_RebuildsRenderedWidthsAndProvidesFolderAndFooterSurfaces()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "PartsListForm.cs"));

        Assert.Contains("CreateCommandButton(\"Use Best Fit\")", source, StringComparison.Ordinal);
        Assert.Contains("partsGridView.LoadLayout();", source, StringComparison.Ordinal);
        Assert.Contains("maximumWidth: 4096", source, StringComparison.Ordinal);
        Assert.Contains("AccessibleName = \"Select parts folder\"", source, StringComparison.Ordinal);
        Assert.Contains("Total parts: 0    Showing: 0", source, StringComparison.Ordinal);
        Assert.Contains("Selected: 0", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProcessAllPartsOnImport_IsSharedByEveryBulkImportEntryPoint()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));

        Assert.Equal(3, source.Split("await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);", StringSplitOptions.None).Length - 1);
        Assert.Contains("appSettings.ProcessAllPartsOnImport", source, StringComparison.Ordinal);
        Assert.Contains("TrackImportBatchAsync", source, StringComparison.Ordinal);
        Assert.Contains("QueuePartProcessing(fileNode)", source, StringComparison.Ordinal);
        Assert.Contains("Background processing never drives the tree selection", source, StringComparison.Ordinal);
        Assert.Equal(3, source.Split("importWorkspaceGeneration.Capture()", StringSplitOptions.None).Length - 1);
        Assert.Contains("CanContinueImport(workspaceGeneration)", source, StringComparison.Ordinal);
        Assert.Contains("Another import entry point may have completed the same path", source, StringComparison.Ordinal);
        Assert.Contains("importWorkspaceGeneration.Invalidate();", source, StringComparison.Ordinal);
        Assert.Equal(
            3,
            source.Split("refreshWorkspacePartView: false", StringSplitOptions.None).Length - 1);
        Assert.Contains(
            "[DSTV-WORKSPACE-PARTS-BATCH-VIEW]",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AsyncImportPublication_IsGenerationGuardedAndDuplicateSafe()
    {
        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        string settings = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Settings.cs"));
        string designer = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Designer.cs"));

        Match importMethod = Regex.Match(
            import,
            "private async Task<AntdUI.TreeItem\\?> ImportFileAsync(?<body>.*?)" +
            "private void LoadFileData",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(importMethod.Success);
        int postAwaitGuard = importMethod.Value.IndexOf(
            "if (!CanContinueImport(workspaceGeneration))",
            importMethod.Value.IndexOf("await Task.Run", StringComparison.Ordinal),
            StringComparison.Ordinal);
        int duplicateRecheck = importMethod.Value.IndexOf(
            "Another import entry point may have completed the same path",
            StringComparison.Ordinal);
        int nodeConstruction = importMethod.Value.IndexOf(
            "var fileNode = new FileNode(snapshot);",
            StringComparison.Ordinal);
        Assert.True(postAwaitGuard > 0 && postAwaitGuard < nodeConstruction);
        Assert.True(duplicateRecheck > postAwaitGuard && duplicateRecheck < nodeConstruction);
        Assert.Contains("importWorkspaceGeneration.Invalidate();", settings, StringComparison.Ordinal);
        Assert.Contains("importWorkspaceGeneration.Invalidate();", designer, StringComparison.Ordinal);
    }

    [Fact]
    public void GeometryOptionChange_InvalidatesEveryLoadedIdentityAndRequeuesByPolicy()
    {
        string settings = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Settings.cs"));
        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));

        Assert.Contains("int previousArcSegments", settings, StringComparison.Ordinal);
        Assert.Contains("int currentArcSegments", settings, StringComparison.Ordinal);
        Assert.Contains("await HandleFeatureArcSegmentsChangedAsync", settings, StringComparison.Ordinal);

        Match rebuild = Regex.Match(
            import,
            "private async Task HandleFeatureArcSegmentsChangedAsync(?<body>.*?)" +
            "private async void ReloadAndReprocessSelected",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(rebuild.Success);
        Assert.Contains("RemovePartProcessing(fileNode);", rebuild.Value, StringComparison.Ordinal);
        Assert.Contains("SetPartNodeState(fileNode, KeyedBackgroundWorkState.Cancelled);", rebuild.Value, StringComparison.Ordinal);
        Assert.Contains("geometryBuildCache.Clear();", rebuild.Value, StringComparison.Ordinal);
        Assert.Contains("preserveCamera: true", rebuild.Value, StringComparison.Ordinal);
        Assert.Contains("CreateSettingsRebuildOrder", rebuild.Value, StringComparison.Ordinal);
        Assert.Contains("appSettings.ProcessAllPartsOnImport", rebuild.Value, StringComparison.Ordinal);
        Assert.Contains("stage: \"Updating loaded parts\"", rebuild.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_ExposeIconModesAndDescribePreRenderingAccessibly()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "SettingsForm.cs"));

        Assert.Contains(
            "IconDisplayChoices = [\"None\", \"Small\", \"Large\"]",
            source,
            StringComparison.Ordinal);
        Assert.Contains("ViewportBackgroundSettings.Choices", source, StringComparison.Ordinal);
        Assert.Contains("Viewport background", source, StringComparison.Ordinal);
        Assert.Contains("CommandIconDisplay", source, StringComparison.Ordinal);
        Assert.Contains("Pre-render all imported parts", source, StringComparison.Ordinal);
        Assert.Contains(
            "settingsToolTip.SetToolTip(processAllPartsOnImportCheckBox, preRenderToolTip)",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "processAllPartsOnImportCheckBox.AccessibleDescription = preRenderToolTip",
            source,
            StringComparison.Ordinal);
        Assert.Contains("without changing your selection", source, StringComparison.Ordinal);
        Assert.Contains("completed results remain available while the files are loaded", source, StringComparison.Ordinal);
        Assert.Contains("Memory use grows with the number and complexity", source, StringComparison.Ordinal);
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
    public void ReloadAndReprocess_IsPerNodeGuardedAndInvalidatedByWorkspaceRemoval()
    {
        string state = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.State.cs"));
        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));
        string settings = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Settings.cs"));

        Assert.Contains("KeyedRequestGeneration<FileNode> sourceReloadRequests", state, StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.TryBegin(fileNode", import, StringComparison.Ordinal);
        Assert.Contains("CanPublishSourceReload(fileNode, reloadGeneration)", import, StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.Complete", import, StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.Invalidate(fileNode)", File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.GeometryProcessing.cs")), StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.InvalidateAll();", import, StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.InvalidateAll();", settings, StringComparison.Ordinal);
        Assert.Contains("CanExecute = CanReloadAndReprocessSelected", commands, StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.IsActive(fileNode)", commands, StringComparison.Ordinal);

        Match batchHandler = Regex.Match(
            import,
            "private async void ReloadAndReprocessSelected(?<body>.*?)" +
            "private async Task<bool> ReloadAndReprocessPartAsync",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(batchHandler.Success);
        Assert.Contains("try", batchHandler.Value, StringComparison.Ordinal);
        Assert.Contains("catch (Exception ex)", batchHandler.Value, StringComparison.Ordinal);
        Assert.Contains(
            "[DSTV-SOURCE-RELOAD-BATCH-ITEM-FAILED]",
            batchHandler.Value,
            StringComparison.Ordinal);
        Assert.Contains("if (mainFormClosing)", batchHandler.Value, StringComparison.Ordinal);
        Assert.Contains("if (!batch)", batchHandler.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void ProcessingCleanup_InvalidatesQueueFirstAndRollsBackOnlyExactCacheValue()
    {
        string processing = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.GeometryProcessing.cs"));
        Match cleanup = Regex.Match(
            processing,
            "private void RemovePartProcessing(?<body>.*?)" +
            "private void RemoveGeometryPreviewWork",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(cleanup.Success);
        Assert.True(
            cleanup.Value.IndexOf("partProcessingQueue.CancelAndRemove(fileNode)", StringComparison.Ordinal) <
            cleanup.Value.IndexOf("geometryPreviews.TryRemove(fileNode", StringComparison.Ordinal));
        Assert.True(
            cleanup.Value.IndexOf("partProcessingQueue.CancelAndRemove(fileNode)", StringComparison.Ordinal) <
            cleanup.Value.IndexOf("RemoveGeometryPreviewWork(fileNode", StringComparison.Ordinal));
        Assert.Contains("context.CancellationToken.Register", processing, StringComparison.Ordinal);
        Assert.Contains("RollBackUnpublishedGeometryCacheEntry", processing, StringComparison.Ordinal);
        Assert.Contains("RemoveIfSameReference", processing, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue.IsCurrent", processing, StringComparison.Ordinal);
    }

    [Fact]
    public void BatchProgress_AggregatesOverlappingTicketsAndTerminalMappingIsShared()
    {
        string state = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.State.cs"));
        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        string processing = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.GeometryProcessing.cs"));

        Assert.Contains("KeyedBatchProgressLedger<FileNode> partBatchProgress", state, StringComparison.Ordinal);
        Assert.Contains("partBatchProgress.Register", import, StringComparison.Ordinal);
        Assert.Contains("GroupBy(ticket => new KeyedBatchWorkId<FileNode>", import, StringComparison.Ordinal);
        Assert.Contains("TrackImportBatchTicketAsync", import, StringComparison.Ordinal);
        Assert.Contains("partBatchProgress.TryComplete", import, StringComparison.Ordinal);
        Assert.Contains("partBatchProgress.AbandonKeys", import, StringComparison.Ordinal);
        Assert.Contains("if (progress.Total == 0)", import, StringComparison.Ordinal);
        Assert.DoesNotContain("++importBatchVersion", import, StringComparison.Ordinal);
        Assert.True(
            import.Split("ResolvePartProcessingDisplayState(", StringSplitOptions.None).Length > 1);
        Assert.True(
            processing.Split("ResolvePartProcessingDisplayState(", StringSplitOptions.None).Length > 2);
    }

    [Fact]
    public void GeometryProcessing_UsesKeyedBackgroundQueuePromptPreviewAndStableNodeCache()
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
        string modernStatus = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Controls",
            "ModernStatusBar.cs"));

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
        Assert.Contains("KeyedBackgroundWorkQueue<FileNode, GeometryWorkPayload>", state, StringComparison.Ordinal);
        Assert.Contains("BoundedLruCache", state, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue.Enqueue", processing, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue.TryGetSucceeded", processing, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue.TryGetCurrentSucceeded", processing, StringComparison.Ordinal);
        Assert.Contains("UnifiedProfileMeshBuilder.BuildNominal", processing, StringComparison.Ordinal);
        Assert.Contains("maximumConcurrency: 1", state, StringComparison.Ordinal);
        Assert.Contains("StartSelectedGeometryPreview", processing, StringComparison.Ordinal);
        Assert.Contains("CancelAllGeometryPreviewWork", processing, StringComparison.Ordinal);
        Assert.Contains("SourceSnapshot?.Sha256", processing, StringComparison.Ordinal);
        Assert.Contains("DstvGeometryBuilder.AlgorithmVersion", processing, StringComparison.Ordinal);
        Assert.Contains("CanonicalWeight(presentation.CanonicalResult)", processing, StringComparison.Ordinal);
        Assert.Contains("OverlayDebugLogger.Write(message)", processing, StringComparison.Ordinal);
        Assert.Contains("forceRebuild", processing, StringComparison.Ordinal);
        Assert.Contains("statusBar = new ModernStatusBar()", designer, StringComparison.Ordinal);
        Assert.Contains("private readonly AntdUI.Progress progress", modernStatus, StringComparison.Ordinal);
        Assert.Contains("progress.Loading = !fraction.HasValue", modernStatus, StringComparison.Ordinal);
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
        Assert.Contains("CanPublishPartWork", processing, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue.IsCurrent", processing, StringComparison.Ordinal);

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
        Match finalize = Regex.Match(
            import,
            "private async Task FinalizeImportedNodesAsync(?<body>.*?)" +
            "private async Task TrackImportBatchAsync",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(finalize.Success);
        Assert.DoesNotContain(
            "projectTreeView.SelectItem = node;",
            finalize.Value,
            StringComparison.Ordinal);
        Assert.Contains(
            "partProcessingQueue.TryGetSucceeded",
            import,
            StringComparison.Ordinal);
        Assert.Contains(
            "without first\n                // presenting PROCESSING",
            import.Replace("\r\n", "\n", StringComparison.Ordinal),
            StringComparison.Ordinal);
        Match load = Regex.Match(
            import,
            "private void LoadFileData(?<body>.*?)private void PopulateHeaderInspector",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(load.Success);
        Assert.True(
            load.Value.IndexOf("partProcessingQueue.TryGetSucceeded", StringComparison.Ordinal) <
            load.Value.IndexOf("documentProcessingStateOverride = \"PROCESSING\"", StringComparison.Ordinal));
        Assert.Contains(
            "if (selectedProcessingIdentity is not null)",
            rendering,
            StringComparison.Ordinal);
        Assert.Contains("bool canDrawSelectedGeometry", rendering, StringComparison.Ordinal);
        Assert.Contains("renderPlan.DrawContourOverlays && canDrawSelectedGeometry", rendering, StringComparison.Ordinal);
        Assert.Contains(
            "headerizer = new Headerizer();",
            import,
            StringComparison.Ordinal);
    }

    [Fact]
    public void PartStatusPresentation_UsesSimpleStatesAndKeepsFidelityOutOfUiLabels()
    {
        string status = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Status.cs"));
        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        string processing = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.GeometryProcessing.cs"));
        string partStatus = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "WorkspacePartStatus.cs"));
        string statusPresentation = string.Join(
            Environment.NewLine,
            import,
            processing,
            status,
            partStatus,
            File.ReadAllText(Path.Combine(
                TestPaths.RepoRoot,
                "UI",
                "Forms",
                "MainForm.PartStatus.cs")));

        Assert.Contains("ProcessingStateText", status, StringComparison.Ordinal);
        Assert.DoesNotContain("ProcessedBadgeText", status, StringComparison.Ordinal);
        Assert.DoesNotContain("PROCESSED ·", status, StringComparison.Ordinal);
        Assert.DoesNotContain("DisplayApproximationStatement", import, StringComparison.Ordinal);
        Assert.Contains("DisplayModelReviewStatement", import, StringComparison.Ordinal);
        Assert.Contains("CreateWorkspacePartNode(fileNode)", import, StringComparison.Ordinal);
        Assert.Contains("\"PROCESSING\"", processing, StringComparison.Ordinal);
        Assert.Contains("\"PROCESSING ERROR\"", processing, StringComparison.Ordinal);
        Assert.Contains("SetWorkspacePartStatus(node, fileNode, status)", processing, StringComparison.Ordinal);
        Assert.Contains("item.Text = fileNode.FileName", partStatus, StringComparison.Ordinal);
        Assert.Contains("WorkspacePartVisualState.BlockingIssue", partStatus, StringComparison.Ordinal);
        Assert.Contains("BlockingIssue => \"Display issue\"", partStatus, StringComparison.Ordinal);
        Assert.Contains("item.IconSvg = GetSvg(status.State)", partStatus, StringComparison.Ordinal);
        Assert.Contains("item.Name = $\"{fileNode.FileName}; {status.StateText}\"", partStatus, StringComparison.Ordinal);
        Assert.Contains("choose View Blockers", partStatus, StringComparison.Ordinal);
        Assert.DoesNotMatch(
            new Regex(
                @"\[(?:NOT PROCESSED|PROCESSING|PROCESSED|PROCESSING ERROR|CACHED)\]",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase),
            statusPresentation);
        Assert.Contains("documentProcessingStateOverride", status, StringComparison.Ordinal);
        Assert.Contains(
            "currentGeometryResult is null && documentProcessingStateOverride is not null",
            status,
            StringComparison.Ordinal);

        string partsList = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "PartsListForm.cs"));
        Assert.Contains("RangeSelectionCommitted", partsList, StringComparison.Ordinal);
        Assert.Contains("protected override void OnMouseUp", partsList, StringComparison.Ordinal);
    }
}
