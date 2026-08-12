namespace DSTVER.UI.Commands
{
    public enum CommandPresentation
    {
        Primary,
        Contextual,
        Output,
        Utility
    }

    public sealed class UiCommand
    {
        public required string Id { get; init; }
        public required string Text { get; init; }
        public string? AccessibleName { get; init; }
        public string? Description { get; init; }
        public string Group { get; init; } = "General";
        public Keys Shortcut { get; init; } = Keys.None;
        public bool ShowInCommandBar { get; init; } = true;
        public CommandPresentation Presentation { get; init; } = CommandPresentation.Utility;
        public int OverflowPriority { get; init; } = 100;
        public IReadOnlyList<string> DropDownCommandIds { get; init; } = Array.Empty<string>();
        public required Action Execute { get; init; }
        public Func<bool>? CanExecute { get; init; }

        public bool IsEnabled => CanExecute?.Invoke() ?? true;
        public bool HasDropDown => DropDownCommandIds.Count > 0;
    }
}
