using System.Drawing;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.UI.Controls;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ProjectExplorerNavigationTests
{
    [Theory]
    [InlineData(4, 1, 1, 2)]
    [InlineData(4, 2, -1, 1)]
    [InlineData(4, 3, 1, 3)]
    [InlineData(4, 0, -1, 0)]
    [InlineData(4, -1, 1, 0)]
    [InlineData(4, -1, -1, 3)]
    [InlineData(0, -1, 1, -1)]
    [InlineData(4, 1, 0, -1)]
    public void AdjacentNavigationMovesOneRowAndClampsAtBoundaries(
        int count,
        int selectedIndex,
        int direction,
        int expectedIndex) =>
        Assert.Equal(
            expectedIndex,
            ProjectExplorerNavigation.GetAdjacentIndex(
                count,
                selectedIndex,
                direction));

    [Fact]
    public void FocusedTreeHandlesUnmodifiedArrowKeysAndSkipsUnavailableRows() =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(360, 260),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        var first = new AntdUI.TreeItem("First");
        var hidden = new AntdUI.TreeItem("Hidden") { Visible = false };
        var disabled = new AntdUI.TreeItem("Disabled") { Enabled = false };
        var last = new AntdUI.TreeItem("Last");
        tree.Items.Add(first);
        tree.Items.Add(hidden);
        tree.Items.Add(disabled);
        tree.Items.Add(last);
        host.Controls.Add(tree);
        host.Show();
        Application.DoEvents();

        MethodInfo processKey = Assert.IsAssignableFrom<MethodInfo>(typeof(ProjectExplorerTree).GetMethod(
            "ProcessCmdKey",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        object?[] downArguments = [new Message(), Keys.Down];
        bool firstHandled = Assert.IsType<bool>(processKey.Invoke(tree, downArguments));
        object?[] secondDownArguments = [new Message(), Keys.Down];
        bool secondHandled = Assert.IsType<bool>(processKey.Invoke(tree, secondDownArguments));

        Assert.True(firstHandled);
        Assert.True(secondHandled);
        Assert.Same(last, tree.SelectItem);

        object?[] modifiedArguments = [new Message(), Keys.Control | Keys.Down];
        processKey.Invoke(tree, modifiedArguments);
        Assert.Same(last, tree.SelectItem);

        host.Hide();
    });

    [Fact]
    public void FocusedTreeRaisesKeyboardContextRequestForMenuKeyAndShiftF10() =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(360, 260),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        var part = new AntdUI.TreeItem("Part");
        tree.Items.Add(part);
        host.Controls.Add(tree);
        host.Show();
        tree.SelectItem = part;
        tree.Focus();
        Application.DoEvents();

        int requestCount = 0;
        tree.KeyboardContextMenuRequested += (_, _) => requestCount++;
        MethodInfo processKey = Assert.IsAssignableFrom<MethodInfo>(typeof(ProjectExplorerTree).GetMethod(
            "ProcessCmdKey",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));

        bool appsHandled = Assert.IsType<bool>(processKey.Invoke(
            tree,
            [new Message(), Keys.Apps]));
        bool shiftF10Handled = Assert.IsType<bool>(processKey.Invoke(
            tree,
            [new Message(), Keys.Shift | Keys.F10]));

        Assert.True(appsHandled);
        Assert.True(shiftF10Handled);
        Assert.Equal(2, requestCount);
        host.Hide();
    });

    [Fact]
    public void ClearingTheLastExplorerItemRequestsAnAsynchronousRepaint() =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(360, 260),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        var part = new AntdUI.TreeItem("Part");
        tree.Items.Add(part);
        host.Controls.Add(tree);
        host.Show();
        Application.DoEvents();
        tree.SelectItem = part;
        Assert.Same(part, tree.SelectItem);

        int invalidationCount = 0;
        tree.Invalidated += (_, _) => invalidationCount++;

        tree.ClearItemsAndInvalidate();
        Application.DoEvents();

        Assert.Empty(tree.Items.Cast<AntdUI.TreeItem>());
        Assert.Null(tree.SelectItem);
        Assert.True(
            invalidationCount > 0,
            "Clearing the final AntdUI tree item must explicitly invalidate the explorer.");
        host.Hide();
    });

    [Fact]
    public void RightClickSelectsOnlyFileNodesAndRemoveMenuDelegatesWithoutDeletingSource() =>
        RunOnStaThread(() =>
    {
        string sourcePath = Path.Combine(
            Path.GetTempPath(),
            $"dstver-project-explorer-{Guid.NewGuid():N}.nc1");
        File.WriteAllText(sourcePath, "ST\r\nEN\r\n");
        try
        {
            using var host = new Form { ShowInTaskbar = false, Opacity = 0 };
            using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
            var plainItem = new AntdUI.TreeItem("Group");
            var fileItem = new AntdUI.TreeItem("Part")
            {
                Tag = new FileNode(sourcePath)
            };
            tree.Items.Add(plainItem);
            tree.Items.Add(fileItem);
            host.Controls.Add(tree);
            host.Show();
            Application.DoEvents();

            Assert.False(ProjectExplorerSessionActions.TrySelectContextPart(
                tree,
                MouseButtons.Right,
                plainItem));
            Assert.False(ProjectExplorerSessionActions.TrySelectContextPart(
                tree,
                MouseButtons.Left,
                fileItem));
            Assert.True(ProjectExplorerSessionActions.TrySelectContextPart(
                tree,
                MouseButtons.Right,
                fileItem));
            Assert.Same(fileItem, tree.SelectItem);

            int delegatedActions = 0;
            using ToolStripMenuItem remove =
                ProjectExplorerSessionActions.CreateRemoveMenuItem(
                    () => delegatedActions++);
            remove.PerformClick();

            Assert.Equal("Remove Part", remove.Text);
            Assert.Equal("remove-part", ProjectExplorerSessionActions.RemoveCommandId);
            Assert.Equal(1, delegatedActions);
            Assert.True(File.Exists(sourcePath));
            host.Hide();
        }
        finally
        {
            File.Delete(sourcePath);
        }
    });

    [Fact]
    public void ModifierSelectionBuildsAnOrderedActionGroupWithoutChangingDisplayItem() =>
        RunOnStaThread(() =>
    {
        using var tree = new ProjectExplorerTree();
        AntdUI.TreeItem[] items = Enumerable.Range(0, 6)
            .Select(index => new AntdUI.TreeItem($"Part {index}"))
            .ToArray();
        foreach (AntdUI.TreeItem item in items)
        {
            tree.Items.Add(item);
        }

        tree.SelectItem = items[1];
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.ApplyModifierSelection(items[4], Keys.Shift, fromDrag: false);

        Assert.Same(items[1], tree.SelectItem);
        Assert.Equal(items[1..5], tree.ActionSelection);
        Assert.False(tree.IsDisplaySelectionOnly);

        tree.ApplyModifierSelection(items[0], Keys.Control, fromDrag: false);
        Assert.Equal(items[0..5], tree.ActionSelection);
        Assert.Same(items[1], tree.SelectItem);

        tree.ApplyModifierSelection(items[2], Keys.Control, fromDrag: false);
        Assert.Equal(
            new[] { items[0], items[1], items[3], items[4] },
            tree.ActionSelection);
        Assert.Same(items[1], tree.SelectItem);

        // A Ctrl drag only adds rows. Revisiting a row must not toggle it back out.
        tree.ApplyModifierSelection(items[2], Keys.Control, fromDrag: true);
        tree.ApplyModifierSelection(items[2], Keys.Control, fromDrag: true);
        Assert.Equal(items[0..5], tree.ActionSelection);
        Assert.Same(items[1], tree.SelectItem);
    });

    [Fact]
    public void ContextTargetPreservesExistingGroupOrCollapsesPredictablyToClickedPart() =>
        RunOnStaThread(() =>
    {
        using var tree = new ProjectExplorerTree();
        AntdUI.TreeItem[] items = Enumerable.Range(0, 5)
            .Select(index => new AntdUI.TreeItem($"Part {index}"))
            .ToArray();
        foreach (AntdUI.TreeItem item in items)
        {
            tree.Items.Add(item);
        }

        tree.SelectItem = items[0];
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.ApplyModifierSelection(items[2], Keys.Control, fromDrag: false);
        AntdUI.TreeItem? requested = null;
        tree.DisplayItemRequested += (_, e) => requested = e.Item;

        Assert.False(tree.SetContextTarget(items[2]));
        Assert.Equal(new[] { items[0], items[2] }, tree.ActionSelection);
        Assert.Same(items[0], tree.SelectItem);
        Assert.Null(requested);

        Assert.True(tree.SetContextTarget(items[4]));
        Assert.Equal(new[] { items[4] }, tree.ActionSelection);
        Assert.Same(items[4], tree.SelectItem);
        Assert.Same(items[4], requested);
        Assert.True(tree.IsDisplaySelectionOnly);
    });

    [Fact]
    public void EmptyActionSetFallsBackToDisplayedPartAsASingleTarget() =>
        RunOnStaThread(() =>
    {
        using var tree = new ProjectExplorerTree();
        var displayed = new AntdUI.TreeItem("Displayed part");
        tree.Items.Add(displayed);
        tree.SelectItem = displayed;
        tree.SynchronizeSingleSelectionFromDisplayChange();

        tree.ApplyModifierSelection(displayed, Keys.Control, fromDrag: false);

        Assert.Empty(tree.ActionSelection);
        Assert.Same(displayed, tree.SelectItem);
        Assert.True(tree.IsDisplaySelectionOnly);
    });

    [Fact]
    public void RemovingActionRowsPrunesTheGroupAndKeepsTheDisplayedPartStable() =>
        RunOnStaThread(() =>
    {
        using var tree = new ProjectExplorerTree();
        AntdUI.TreeItem[] items = Enumerable.Range(0, 4)
            .Select(index => new AntdUI.TreeItem($"Part {index}"))
            .ToArray();
        foreach (AntdUI.TreeItem item in items)
        {
            tree.Items.Add(item);
        }

        tree.SelectItem = items[0];
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.ApplyModifierSelection(items[2], Keys.Control, fromDrag: false);
        tree.Items.Remove(items[2]);
        tree.PruneActionSelection();

        Assert.Equal(new[] { items[0] }, tree.ActionSelection);
        Assert.Same(items[0], tree.SelectItem);
        Assert.True(tree.IsDisplaySelectionOnly);
    });

    [Fact]
    public void ExistingRemovePartCommandMutatesOnlySessionState()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        Match command = Regex.Match(
            source,
            "private void clearPartButton_Click.*?(?=private void clearAllPartsButton_Click)",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(command.Success);
        Assert.Contains("GetProjectPartActionItems().ToArray()", command.Value, StringComparison.Ordinal);
        Assert.Contains("AbandonRemovedPartBatchWork(removedFiles);", command.Value, StringComparison.Ordinal);
        Assert.Contains("foreach (FileNode removedFile", command.Value, StringComparison.Ordinal);
        Assert.Contains("RemovePartProcessing(removedFile);", command.Value, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.ClearItemsAndInvalidate();", command.Value, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.Items.Remove(selectedNode);", command.Value, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.ResetActionSelectionToDisplayedItem();", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Delete", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Move", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Delete", command.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkspaceContextMenuAndRibbonCommandsShareBatchSelectionRoutes()
    {
        string interactions = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "ProjectExplorerInteractions.cs"));
        string commands = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Commands.cs"));
        string import = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));

        foreach (string label in new[]
                 {
                     "Remove Part",
                     "Reprocess",
                     "Export STL",
                     "Export STEP",
                     "View Blockers"
                 })
        {
            Assert.Contains(label, interactions, StringComparison.Ordinal);
        }

        Assert.Contains("CanExecute = CanReloadAndReprocessSelected", commands, StringComparison.Ordinal);
        Assert.Contains("CanExecute = CanPreviewExportSelection", commands, StringComparison.Ordinal);
        Assert.Contains("GetProjectPartActionItems()", import, StringComparison.Ordinal);
        Assert.Contains("ReloadAndReprocessPartAsync", import, StringComparison.Ordinal);
        Assert.Contains("ExecuteBatchPreviewExportRouteAsync", import, StringComparison.Ordinal);
        Assert.Contains("partProcessingQueue.TryGetCurrentSucceeded", import, StringComparison.Ordinal);
        Assert.Contains("FolderBrowserDialog", import, StringComparison.Ordinal);

        Match batchExport = Regex.Match(
            import,
            "private async Task ExecuteBatchPreviewExportRouteAsync.*?(?=private static IEnumerable<OperationAccountingRecord>)",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Assert.True(batchExport.Success);
        Assert.DoesNotContain(
            "projectTreeView.SelectItem =",
            batchExport.Value,
            StringComparison.Ordinal);
    }

    [Fact]
    public void PreviewExportsRetainAndRevalidateSourceProvenanceAndCancelOnShutdown()
    {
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
        string status = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Status.cs"));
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
        string interactions = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "ProjectExplorerInteractions.cs"));

        Assert.Contains("SourceSnapshot SourceSnapshot", import, StringComparison.Ordinal);
        Assert.Contains("TryCreatePreviewExportCandidate", import, StringComparison.Ordinal);
        Assert.Contains("sourceReloadRequests.IsActive(fileNode)", import, StringComparison.Ordinal);
        Assert.Contains("ReferenceEquals(sourceSnapshot, payloadSnapshot)", import, StringComparison.Ordinal);
        Assert.Contains("EvaluateRetainedDocumentStatus", import, StringComparison.Ordinal);
        Assert.Contains("ReferenceEquals(retainedPayload, candidate.Payload)", import, StringComparison.Ordinal);
        Assert.Contains("candidate.SourceSnapshot.Sha256", import, StringComparison.Ordinal);
        Assert.DoesNotContain("fileNode.SourceSnapshot!.Sha256", import, StringComparison.Ordinal);
        Assert.Contains("cancellationToken));", import, StringComparison.Ordinal);
        Assert.Contains(
            "(index + 1) / (double)Math.Max(1, candidates.Count)",
            import,
            StringComparison.Ordinal);

        Assert.Contains("CanExecute = CanRemoveSelectedParts", commands, StringComparison.Ordinal);
        Assert.Contains("CanExecute = CanClearAllParts", commands, StringComparison.Ordinal);
        Assert.Contains("!previewExportInProgress", commands, StringComparison.Ordinal);
        Assert.Contains(
            "removeProjectPartMenuItem.Enabled = CanRemoveSelectedParts()",
            interactions,
            StringComparison.Ordinal);
        Assert.Contains("RejectWorkspaceMutationDuringPreviewExport(\"Remove Part\")", import, StringComparison.Ordinal);
        Assert.Contains("RejectWorkspaceMutationDuringPreviewExport(\"Clear All\")", import, StringComparison.Ordinal);
        Assert.Contains("RejectWorkspaceMutationDuringPreviewExport(\"Reprocess\")", import, StringComparison.Ordinal);

        Assert.Contains("private DocumentStatusResult EvaluateRetainedDocumentStatus", status, StringComparison.Ordinal);
        Assert.Contains("CancelActivePreviewExport(\"main form closing\")", settings, StringComparison.Ordinal);
        Assert.Contains("CancelActivePreviewExport(\"main form disposing\")", designer, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PreviewExportFormat.StlValidatedBeta, "Part.validated-beta.stl")]
    [InlineData(PreviewExportFormat.StepFacetedBeta, "Part.faceted-beta.step")]
    public void BatchExportReservesNonCollidingDisclosureSuffixedDestinations(
        PreviewExportFormat format,
        string generatedName)
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            $"dstver-batch-export-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, generatedName), "existing");
            MethodInfo reserve = Assert.IsAssignableFrom<MethodInfo>(typeof(MainForm).GetMethod(
                "ReserveBatchExportDestination",
                BindingFlags.Static | BindingFlags.NonPublic));
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string first = Assert.IsType<string>(reserve.Invoke(
                null,
                [directory, generatedName, format, reserved]));
            string second = Assert.IsType<string>(reserve.Invoke(
                null,
                [directory, generatedName, format, reserved]));

            Assert.NotEqual(first, second);
            Assert.False(File.Exists(first));
            Assert.EndsWith(
                format == PreviewExportFormat.StepFacetedBeta
                    ? ".faceted-beta.step"
                    : ".validated-beta.stl",
                first,
                StringComparison.OrdinalIgnoreCase);
            Assert.Contains("_2", first, StringComparison.Ordinal);
            Assert.Contains("_3", second, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ClearAllConfirmsBeforeMutationAndKeepsSourceFilesOnDisk()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Import.cs"));
        Match command = Regex.Match(
            source,
            "private void clearAllPartsButton_Click.*?(?=private async void exportSTLButton_Click)",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(command.Success);
        int confirmationIndex = command.Value.IndexOf(
            "ThemedDialog.Confirm(",
            StringComparison.Ordinal);
        int firstMutationIndex = command.Value.IndexOf(
            "importWorkspaceGeneration.Invalidate();",
            StringComparison.Ordinal);
        Assert.True(confirmationIndex >= 0);
        Assert.True(firstMutationIndex > confirmationIndex);
        Assert.Contains("if (!confirmed)", command.Value, StringComparison.Ordinal);
        Assert.Contains("remain on disk. Nothing is deleted", command.Value, StringComparison.Ordinal);
        Assert.Contains("partBatchProgress.Reset();", command.Value, StringComparison.Ordinal);
        Assert.Contains("statusBar.HideProgress();", command.Value, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.ClearItemsAndInvalidate();", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Delete", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Move", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Delete", command.Value, StringComparison.Ordinal);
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
            catch (Exception ex)
            {
                failure = ex;
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER Project Explorer interaction test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(
            thread.Join(TimeSpan.FromSeconds(15)),
            "STA Project Explorer test did not complete within 15 seconds.");
        if (failure is not null)
        {
            throw new AggregateException(
                "STA Project Explorer test failed.",
                failure);
        }
    }
}
