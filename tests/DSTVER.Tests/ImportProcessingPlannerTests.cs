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
}
