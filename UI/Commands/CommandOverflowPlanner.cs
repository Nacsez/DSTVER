namespace DSTVER.UI.Commands
{
    public static class CommandOverflowPlanner
    {
        public static IReadOnlyList<string> GetOverflowedCommandIds(
            IEnumerable<UiCommand> commands,
            IReadOnlyDictionary<string, int> occupiedWidths,
            int occupiedWidth,
            int availableWidth,
            int overflowMenuWidth = 0)
        {
            IReadOnlyList<string> overflowed = Calculate(
                commands,
                occupiedWidths,
                occupiedWidth,
                availableWidth);
            if (overflowed.Count == 0 || overflowMenuWidth <= 0) return overflowed;

            return Calculate(
                commands,
                occupiedWidths,
                occupiedWidth,
                Math.Max(0, availableWidth - overflowMenuWidth));
        }

        private static IReadOnlyList<string> Calculate(
            IEnumerable<UiCommand> commands,
            IReadOnlyDictionary<string, int> occupiedWidths,
            int occupiedWidth,
            int availableWidth)
        {
            var overflowed = new List<string>();
            foreach (UiCommand command in commands
                .Where(command =>
                    command.Group is not ("Help" or "WorkspaceUtility") &&
                    command.Presentation != CommandPresentation.Primary)
                .OrderByDescending(command => command.OverflowPriority)
                .ThenBy(command => command.Id, StringComparer.Ordinal))
            {
                if (occupiedWidth <= Math.Max(0, availableWidth)) break;
                if (!occupiedWidths.TryGetValue(command.Id, out int width) || width <= 0) continue;
                occupiedWidth -= width;
                overflowed.Add(command.Id);
            }
            return overflowed;
        }
    }
}
