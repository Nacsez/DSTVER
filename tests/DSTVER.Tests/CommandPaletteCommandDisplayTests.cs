using DSTVER.UI.Commands;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class CommandPaletteCommandDisplayTests
{
    [Theory]
    [InlineData("L", "Toggle left Workspace Parts panel")]
    [InlineData("R", "Toggle right inspector panel")]
    public void CompactWorkspaceUtilitiesUseDescriptivePaletteLabels(
        string compactText,
        string accessibleName)
    {
        var command = new UiCommand
        {
            Id = $"test-{compactText}",
            Text = compactText,
            AccessibleName = accessibleName,
            Group = "WorkspaceUtility",
            Execute = () => { }
        };

        Assert.Equal(accessibleName, CommandPaletteForm.GetDisplayText(command));
        Assert.Equal("Workspace", CommandPaletteForm.GetDisplayGroup(command));
    }

    [Fact]
    public void OrdinaryCommandFallsBackToItsVisibleTextAndGroup()
    {
        var command = new UiCommand
        {
            Id = "test-reset",
            Text = "Reset View",
            Group = "View",
            Execute = () => { }
        };

        Assert.Equal("Reset View", CommandPaletteForm.GetDisplayText(command));
        Assert.Equal("View", CommandPaletteForm.GetDisplayGroup(command));
    }
}
