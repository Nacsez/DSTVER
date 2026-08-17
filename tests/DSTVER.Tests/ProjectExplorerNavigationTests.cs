using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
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

    [Theory]
    [InlineData(Keys.Control, VirtualKeyControl, MouseKeyControl, false)]
    [InlineData(Keys.Shift, VirtualKeyShift, MouseKeyShift, true)]
    public void NativeModifierClickKeepsActionGroupThroughMouseUpContextAndCommandFocus(
        Keys modifier,
        byte virtualKey,
        int mouseKey,
        bool selectsRange) =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(420, 320),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var command = new Button { Dock = DockStyle.Bottom, Text = "Command" };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        AntdUI.TreeItem[] items = Enumerable.Range(0, 5)
            .Select(index => new AntdUI.TreeItem($"Part {index}"))
            .ToArray();
        foreach (AntdUI.TreeItem item in items)
        {
            tree.Items.Add(item);
        }

        host.Controls.Add(tree);
        host.Controls.Add(command);
        host.Show();
        tree.SelectChanged += (_, _) =>
        {
            if (!tree.SuppressDisplaySelectionChange)
            {
                tree.SynchronizeSingleSelectionFromDisplayChange();
            }
        };
        tree.NodeMouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                tree.SetContextTarget(e.Item);
            }
        };
        tree.SelectItem = items[0];
        tree.SynchronizeSingleSelectionFromDisplayChange();
        Application.DoEvents();

        Point target = FindTreeItemPoint(tree, items[2]);
        byte[] originalKeyboardState = new byte[256];
        Assert.True(GetKeyboardState(originalKeyboardState));
        byte[] controlKeyboardState = originalKeyboardState.ToArray();
        controlKeyboardState[virtualKey] |= 0x80;
        Assert.True(SetKeyboardState(controlKeyboardState));
        try
        {
            Assert.True((Control.ModifierKeys & modifier) != Keys.None);
            SendMouseMessage(
                tree,
                WindowMessageLeftButtonDown,
                MouseKeyLeftButton | mouseKey,
                target);
            Assert.Equal(
                selectsRange ? items[0..3] : new[] { items[0], items[2] },
                tree.ActionSelection);
            SendMouseMessage(
                tree,
                WindowMessageLeftButtonUp,
                mouseKey,
                target);
            Application.DoEvents();
        }
        finally
        {
            SetKeyboardState(originalKeyboardState);
        }

        AntdUI.TreeItem[] expected = selectsRange
            ? items[0..3]
            : new[] { items[0], items[2] };
        Assert.Equal(expected, tree.ActionSelection);
        Assert.Same(items[0], tree.SelectItem);

        // A right-click inside the group is how the user normally reaches its
        // context commands. Its native mouse-up selection must not collapse it.
        SendMouseMessage(
            tree,
            WindowMessageRightButtonDown,
            MouseKeyRightButton,
            target);
        SendMouseMessage(
            tree,
            WindowMessageRightButtonUp,
            0,
            target);
        Application.DoEvents();
        Assert.Equal(expected, tree.ActionSelection);
        Assert.Same(items[0], tree.SelectItem);

        IReadOnlyList<AntdUI.TreeItem>? commandTargets = null;
        command.Click += (_, _) => commandTargets = tree.ActionSelection.ToArray();
        command.Focus();
        command.PerformClick();
        Application.DoEvents();

        Assert.Equal(expected, commandTargets);
        Assert.Equal(expected, tree.ActionSelection);
        Assert.Same(items[0], tree.SelectItem);

        // Outside the group, the same context gesture deliberately retargets both
        // the action and display selections to that one row.
        Point outsideTarget = FindTreeItemPoint(tree, items[4]);
        SendMouseMessage(
            tree,
            WindowMessageRightButtonDown,
            MouseKeyRightButton,
            outsideTarget);
        SendMouseMessage(
            tree,
            WindowMessageRightButtonUp,
            0,
            outsideTarget);
        Application.DoEvents();
        Assert.Equal(new[] { items[4] }, tree.ActionSelection);
        Assert.Same(items[4], tree.SelectItem);
        host.Hide();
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
    public void GroupedPresentationPreservesPartIdentitySelectionAndExpansionState() =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(420, 320),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        AntdUI.TreeItem[] parts = Enumerable.Range(0, 4)
            .Select(index => new AntdUI.TreeItem($"Part {index}"))
            .ToArray();
        foreach (AntdUI.TreeItem part in parts)
        {
            tree.AddPartItem(part);
        }
        host.Controls.Add(tree);
        host.Show();
        tree.SelectItem = parts[0];
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.ApplyModifierSelection(parts[2], Keys.Control, fromDrag: false);
        Application.DoEvents();

        tree.RebuildPartView(
            [parts[3], parts[2], parts[1], parts[0]],
            [
                new ProjectExplorerPartGroup("CodeProfile:B", "Code Profile: B", [parts[3], parts[2]]),
                new ProjectExplorerPartGroup("CodeProfile:M", "Code Profile: M", [parts[1], parts[0]])
            ],
            resetGroupExpansion: true);

        AntdUI.TreeItem[] headers = tree.Items.Cast<AntdUI.TreeItem>().ToArray();
        Assert.Equal(2, headers.Length);
        Assert.All(headers, header => Assert.IsType<ProjectExplorerGroupTag>(header.Tag));
        Assert.All(headers, header => Assert.False(header.Expand));
        Assert.Equal([parts[3], parts[2], parts[1], parts[0]], tree.PartItems);
        Assert.Equal([parts[2], parts[0]], tree.ActionSelection);
        Assert.Same(parts[0], tree.SelectItem);
        Assert.Empty(tree.VisiblePartItems);

        headers[0].Expand = true;
        tree.RebuildPartView(
            [parts[1], parts[0], parts[3], parts[2]],
            [
                new ProjectExplorerPartGroup("CodeProfile:M", "Code Profile: M", [parts[1], parts[0]]),
                new ProjectExplorerPartGroup("CodeProfile:B", "Code Profile: B", [parts[3], parts[2]])
            ],
            resetGroupExpansion: false);

        headers = tree.Items.Cast<AntdUI.TreeItem>().ToArray();
        Assert.False(headers[0].Expand);
        Assert.True(headers[1].Expand);
        Assert.Equal([parts[3], parts[2]], tree.VisiblePartItems);
        Assert.Equal([parts[0], parts[2]], tree.ActionSelection);
        Assert.Same(parts[0], tree.SelectItem);
        host.Hide();
    });

    [Fact]
    public void GroupHeadersToggleWithoutBecomingDisplayOrActionTargets() =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(420, 320),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        var displayed = new AntdUI.TreeItem("Displayed part");
        var second = new AntdUI.TreeItem("Second part");
        tree.AddPartItem(displayed);
        tree.AddPartItem(second);
        host.Controls.Add(tree);
        host.Show();
        tree.SelectItem = displayed;
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.RebuildPartView(
            [displayed, second],
            [new ProjectExplorerPartGroup("Profile:I", "Profile: I", [displayed, second])],
            resetGroupExpansion: true);
        Application.DoEvents();

        AntdUI.TreeItem header = Assert.Single(tree.Items.Cast<AntdUI.TreeItem>());
        Assert.False(tree.SetContextTarget(header));
        tree.ApplyModifierSelection(header, Keys.Control, fromDrag: false);
        Assert.Equal([displayed], tree.ActionSelection);

        Point headerPoint = FindTreeItemPoint(tree, header);
        SendMouseMessage(tree, WindowMessageLeftButtonDown, MouseKeyLeftButton, headerPoint);
        SendMouseMessage(tree, WindowMessageLeftButtonUp, 0, headerPoint);
        Application.DoEvents();

        Assert.True(header.Expand);
        Assert.Same(displayed, tree.SelectItem);
        Assert.Equal([displayed], tree.ActionSelection);
        Assert.Equal([displayed, second], tree.VisiblePartItems);

        SendMouseMessage(tree, WindowMessageLeftButtonDown, MouseKeyLeftButton, headerPoint);
        SendMouseMessage(tree, WindowMessageLeftButtonUp, 0, headerPoint);
        Application.DoEvents();

        Assert.False(header.Expand);
        Assert.Same(displayed, tree.SelectItem);
        Assert.Equal([displayed], tree.ActionSelection);
        Assert.Empty(tree.VisiblePartItems);
        host.Hide();
    });

    [Fact]
    public void GroupedNavigationAndRangesUseOnlyVisiblePartRows() =>
        RunOnStaThread(() =>
    {
        using var tree = new ProjectExplorerTree();
        AntdUI.TreeItem[] parts = Enumerable.Range(0, 6)
            .Select(index => new AntdUI.TreeItem($"Part {index}"))
            .ToArray();
        foreach (AntdUI.TreeItem part in parts)
        {
            tree.AddPartItem(part);
        }
        tree.RebuildPartView(
            parts,
            [
                new ProjectExplorerPartGroup("A", "Profile: A", parts[0..2]),
                new ProjectExplorerPartGroup("B", "Profile: B", parts[2..4]),
                new ProjectExplorerPartGroup("C", "Profile: C", parts[4..6])
            ],
            resetGroupExpansion: true);
        AntdUI.TreeItem[] groups = tree.Items.Cast<AntdUI.TreeItem>().ToArray();
        groups[0].Expand = true;
        groups[2].Expand = true;

        tree.SelectPartItem(parts[0]);
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.ApplyModifierSelection(parts[5], Keys.Shift, fromDrag: false);

        Assert.Equal([parts[0], parts[1], parts[4], parts[5]], tree.VisiblePartItems);
        Assert.Equal([parts[0], parts[1], parts[4], parts[5]], tree.ActionSelection);
        Assert.Same(parts[0], tree.SelectItem);

        tree.SelectPartItem(parts[1]);
        Assert.True(tree.TryMoveSelection(1));
        Assert.Same(parts[4], tree.SelectItem);

        tree.RemovePartItems([parts[4]]);
        Assert.DoesNotContain(parts[4], tree.PartItems);
        Assert.DoesNotContain(parts[4], tree.ActionSelection);
        Assert.Contains(parts[5], tree.PartItems);
    });

    [Fact]
    public void ArrowKeysDoNotSelectGroupHeadersWhenEveryGroupIsCollapsed() =>
        RunOnStaThread(() =>
    {
        using var host = new Form
        {
            ClientSize = new Size(360, 260),
            ShowInTaskbar = false,
            Opacity = 0
        };
        using var tree = new ProjectExplorerTree { Dock = DockStyle.Fill };
        var displayed = new AntdUI.TreeItem("Displayed part");
        var other = new AntdUI.TreeItem("Other part");
        tree.AddPartItem(displayed);
        tree.AddPartItem(other);
        host.Controls.Add(tree);
        host.Show();
        tree.SelectPartItem(displayed);
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.RebuildPartView(
            [displayed, other],
            [
                new ProjectExplorerPartGroup("A", "Profile: A", [displayed]),
                new ProjectExplorerPartGroup("B", "Profile: B", [other])
            ],
            resetGroupExpansion: true);
        Application.DoEvents();

        MethodInfo processKey = Assert.IsAssignableFrom<MethodInfo>(
            typeof(ProjectExplorerTree).GetMethod(
                "ProcessCmdKey",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        bool upHandled = Assert.IsType<bool>(processKey.Invoke(
            tree,
            [new Message(), Keys.Up]));
        bool downHandled = Assert.IsType<bool>(processKey.Invoke(
            tree,
            [new Message(), Keys.Down]));

        Assert.True(upHandled);
        Assert.True(downHandled);
        Assert.Empty(tree.VisiblePartItems);
        Assert.Same(displayed, tree.SelectItem);
        Assert.Equal([displayed], tree.ActionSelection);
        host.Hide();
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
        Assert.Contains("projectTreeView.RemovePartItems(selectedNodes);", command.Value, StringComparison.Ordinal);
        Assert.Contains("ApplyWorkspacePartView(resetGroupExpansion: false);", command.Value, StringComparison.Ordinal);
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

    private static Point FindTreeItemPoint(
        ProjectExplorerTree tree,
        AntdUI.TreeItem target)
    {
        AntdUI.TreeItem? hovered = null;
        tree.NodeMouseMove += (_, e) => hovered = e.Item;
        int x = Math.Min(40, Math.Max(1, tree.ClientSize.Width - 1));
        for (int y = 1; y < tree.ClientSize.Height; y += 2)
        {
            var point = new Point(x, y);
            SendMouseMessage(tree, WindowMessageMouseMove, 0, point);
            if (ReferenceEquals(hovered, target))
            {
                return point;
            }
        }

        throw new InvalidOperationException($"Could not locate tree item '{target.Text}'.");
    }

    private static void SendMouseMessage(
        Control control,
        int message,
        int mouseKeys,
        Point point)
    {
        int coordinates = (point.Y << 16) | (point.X & 0xFFFF);
        SendMessage(control.Handle, message, (nint)mouseKeys, (nint)coordinates);
    }

    private const byte VirtualKeyControl = 0x11;
    private const byte VirtualKeyShift = 0x10;
    private const int WindowMessageMouseMove = 0x0200;
    private const int WindowMessageLeftButtonDown = 0x0201;
    private const int WindowMessageLeftButtonUp = 0x0202;
    private const int WindowMessageRightButtonDown = 0x0204;
    private const int WindowMessageRightButtonUp = 0x0205;
    private const int MouseKeyLeftButton = 0x0001;
    private const int MouseKeyRightButton = 0x0002;
    private const int MouseKeyShift = 0x0004;
    private const int MouseKeyControl = 0x0008;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(
        nint window,
        int message,
        nint wParam,
        nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState([Out] byte[] keyboardState);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keyboardState);
}
