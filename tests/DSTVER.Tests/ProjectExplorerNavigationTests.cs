using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class ProjectExplorerNavigationTests
{
    [Theory]
    [InlineData(4, 1, 1, 2)]
    [InlineData(4, 2, -1, 1)]
    [InlineData(4, 3, 1, 3)]
    [InlineData(4, 0, -1, 0)]
    public void ArrowNavigationMovesOneRowAndStopsAtListBoundaries(
        int count,
        int selectedIndex,
        int direction,
        int expectedIndex)
    {
        Assert.Equal(
            expectedIndex,
            ProjectExplorerNavigation.GetAdjacentIndex(count, selectedIndex, direction));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 3)]
    public void ArrowNavigationStartsAtTheDirectionalEdgeWhenNothingIsSelected(
        int direction,
        int expectedIndex)
    {
        Assert.Equal(
            expectedIndex,
            ProjectExplorerNavigation.GetAdjacentIndex(4, -1, direction));
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(-2, -1)]
    public void ArrowNavigationReturnsNoSelectionForAnEmptyList(int count, int expectedIndex)
    {
        Assert.Equal(
            expectedIndex,
            ProjectExplorerNavigation.GetAdjacentIndex(count, -1, 1));
    }

    [Fact]
    public void ProjectExplorerTreeOwnsFocusAndHandlesArrowKeysBeforeItsParent()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Controls",
            "ProjectExplorerTree.cs"));

        Assert.Contains("Focus();", source, StringComparison.Ordinal);
        Assert.Contains("protected override bool ProcessCmdKey", source, StringComparison.Ordinal);
        Assert.Contains("keyCode is Keys.Up or Keys.Down", source, StringComparison.Ordinal);
        Assert.Contains("Select(nextItem);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectExplorerRightClickSelectsThePartAndUsesTheExistingRemoveCommand()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.ProjectExplorer.cs"));

        Assert.Contains("e.Button != MouseButtons.Right", source, StringComparison.Ordinal);
        Assert.Contains("projectTreeView.Select(e.Item);", source, StringComparison.Ordinal);
        Assert.Contains("new ToolStripMenuItem(\"Delete Part\")", source, StringComparison.Ordinal);
        Assert.Contains("ExecuteCommand(\"remove-part\")", source, StringComparison.Ordinal);
        Assert.Contains(
            "projectExplorerContextMenu.Font = projectTreeView.Font;",
            source,
            StringComparison.Ordinal);
        Assert.DoesNotContain("CreateFont()", source, StringComparison.Ordinal);
    }
}
