using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ImportProcessingPlannerTests
{
    [Fact]
    public void Disabled_ProcessesOnlyTheLastImportedPart()
    {
        Assert.Equal(
            ["C"],
            ImportProcessingPlanner.CreateProcessingOrder(["A", "B", "C"], processAll: false));
    }

    [Fact]
    public void Enabled_ProcessesEveryImportedPartInOrderWithoutDuplicates()
    {
        Assert.Equal(
            ["A", "B", "C"],
            ImportProcessingPlanner.CreateProcessingOrder(["A", "B", "A", "C"], processAll: true));
    }

    [Fact]
    public void SingleImport_IsProcessedInEitherMode()
    {
        Assert.Equal(["A"], ImportProcessingPlanner.CreateProcessingOrder(["A"], processAll: false));
        Assert.Equal(["A"], ImportProcessingPlanner.CreateProcessingOrder(["A"], processAll: true));
    }

    [Fact]
    public void ProcessingIdentity_IsDeterministicAndIncludesSourceAndRenderOptions()
    {
        string first = PartProcessingIdentity.Create(new string('a', 64), 24);
        string same = PartProcessingIdentity.Create(new string('A', 64), 24);
        string changedSource = PartProcessingIdentity.Create(new string('b', 64), 24);
        string changedSegments = PartProcessingIdentity.Create(new string('a', 64), 48);

        Assert.Equal(first, same);
        Assert.NotEqual(first, changedSource);
        Assert.NotEqual(first, changedSegments);
        Assert.Contains("segments=24", first, StringComparison.Ordinal);
        Assert.Contains("builder=", first, StringComparison.Ordinal);
        Assert.Contains("canonical-b=", first, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsRebuildOrder_PrioritizesSelectionWithoutDroppingLoadedNodes()
    {
        Assert.Equal(
            ["C", "A", "B"],
            ImportProcessingPlanner.CreateSettingsRebuildOrder(
                ["A", "B", "C", "A"],
                "C",
                processAll: true));
        Assert.Equal(
            ["C"],
            ImportProcessingPlanner.CreateSettingsRebuildOrder(
                ["A", "B", "C"],
                "C",
                processAll: false));
        Assert.Empty(ImportProcessingPlanner.CreateSettingsRebuildOrder(
            ["A", "B"],
            "missing",
            processAll: false));
        Assert.Equal(
            ["A", "B"],
            ImportProcessingPlanner.CreateSettingsRebuildOrder(
                ["A", "B"],
                selectedItem: null,
                processAll: true));
    }

    [Fact]
    public void WorkspaceGeneration_InvalidatesWholeImportRequestOnClearOrClose()
    {
        var generation = new ImportWorkspaceGeneration();
        long captured = generation.Capture();

        Assert.True(generation.IsCurrent(captured, isClosing: false));
        Assert.False(generation.IsCurrent(captured, isClosing: true));
        Assert.True(generation.Invalidate() > captured);
        Assert.False(generation.IsCurrent(captured, isClosing: false));
    }
}
