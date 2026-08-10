using System.Drawing;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DSTVER.Core.Domain;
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

            Assert.Equal("Remove from workspace", remove.Text);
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
        Assert.Contains("RemovePartProcessing(removedFile);", command.Value, StringComparison.Ordinal);
        Assert.Contains("if (projectTreeView.Items.Count == 1)", command.Value, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.ClearItemsAndInvalidate();", command.Value, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.Items.Remove(selectedNode);", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Delete", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Move", command.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("Directory.Delete", command.Value, StringComparison.Ordinal);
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
