namespace DSTVER.UI.Commands
{
    public sealed class UiCommand
    {
        public required string Id { get; init; }
        public required string Text { get; init; }
        public string IconKey { get; init; } = string.Empty;
        public string Group { get; init; } = "General";
        public Keys Shortcut { get; init; } = Keys.None;
        public bool ShowInCommandBar { get; init; } = true;
        public required Action Execute { get; init; }
        public Func<bool>? CanExecute { get; init; }

        public bool IsEnabled => CanExecute?.Invoke() ?? true;
    }
}
