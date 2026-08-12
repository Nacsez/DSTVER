using DSTVER.UI.Commands;

namespace DSTVER.Tests;

public sealed class CommandOverflowPlannerTests
{
    [Fact]
    public void PrimaryCommandsNeverOverflowAndSecondaryPriorityIsStable()
    {
        UiCommand[] commands =
        [
            Command("open", CommandPresentation.Primary, 999),
            Command("reset", CommandPresentation.Primary, 999),
            Command("screenshot", CommandPresentation.Output, 100),
            Command("step", CommandPresentation.Output, 300),
            Command("remove", CommandPresentation.Contextual, 200)
        ];
        var widths = commands.ToDictionary(command => command.Id, _ => 100);

        IReadOnlyList<string> overflowed = CommandOverflowPlanner.GetOverflowedCommandIds(
            commands,
            widths,
            occupiedWidth: 500,
            availableWidth: 250);

        Assert.Equal(["step", "remove", "screenshot"], overflowed);
        Assert.DoesNotContain("open", overflowed);
        Assert.DoesNotContain("reset", overflowed);
    }

    [Fact]
    public void SufficientWidthKeepsEveryCommandVisible()
    {
        UiCommand[] commands = [Command("open", CommandPresentation.Primary, 1), Command("remove", CommandPresentation.Contextual, 100)];
        var widths = commands.ToDictionary(command => command.Id, _ => 80);

        Assert.Empty(CommandOverflowPlanner.GetOverflowedCommandIds(commands, widths, 160, 160));
    }

    [Fact]
    public void MoreMenuWidthIsReservedAfterOverflowStarts()
    {
        UiCommand[] commands =
        [
            Command("open", CommandPresentation.Primary, 1),
            Command("secondary-low", CommandPresentation.Contextual, 100),
            Command("secondary-high", CommandPresentation.Output, 200)
        ];
        var widths = commands.ToDictionary(command => command.Id, _ => 100);

        IReadOnlyList<string> overflowed = CommandOverflowPlanner.GetOverflowedCommandIds(
            commands,
            widths,
            occupiedWidth: 300,
            availableWidth: 250,
            overflowMenuWidth: 70);

        Assert.Equal(["secondary-high", "secondary-low"], overflowed);
    }

    [Fact]
    public void FacesAndWorkspaceUtilitiesRemainVisibleWhenSecondaryCommandsOverflow()
    {
        UiCommand[] commands =
        [
            Command("reset-view", CommandPresentation.Primary, 999),
            Command("view-faces", CommandPresentation.Primary, 999),
            Command("toggle-left-pane", CommandPresentation.Utility, 999, "WorkspaceUtility"),
            Command("toggle-right-pane", CommandPresentation.Utility, 999, "WorkspaceUtility"),
            Command("export-step", CommandPresentation.Output, 300)
        ];
        var widths = commands.ToDictionary(command => command.Id, _ => 100);

        IReadOnlyList<string> overflowed = CommandOverflowPlanner.GetOverflowedCommandIds(
            commands,
            widths,
            occupiedWidth: 300,
            availableWidth: 200);

        Assert.Equal(["export-step"], overflowed);
        Assert.DoesNotContain("view-faces", overflowed);
        Assert.DoesNotContain("toggle-left-pane", overflowed);
        Assert.DoesNotContain("toggle-right-pane", overflowed);
    }

    private static UiCommand Command(
        string id,
        CommandPresentation presentation,
        int priority,
        string group = "Test") => new()
    {
        Id = id,
        Text = id,
        Group = group,
        Presentation = presentation,
        OverflowPriority = priority,
        Execute = () => { }
    };
}
