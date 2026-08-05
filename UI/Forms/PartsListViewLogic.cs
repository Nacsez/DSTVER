namespace DSTVER.UI.Forms
{
    internal readonly record struct PartsListFilter(string Key, bool Visible, string Text);

    internal static class PartsListViewLogic
    {
        private static readonly System.Reflection.FieldInfo? CachedColumnWidthsField =
            typeof(AntdUI.Table).GetField(
                "tmpcol_width",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public static bool MatchesFilters(
            IEnumerable<PartsListFilter> filters,
            Func<string, string> valueAccessor)
        {
            foreach (PartsListFilter filter in filters)
            {
                if (!filter.Visible || string.IsNullOrWhiteSpace(filter.Text)) continue;
                if (!valueAccessor(filter.Key).Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
            }

            return true;
        }

        public static IReadOnlyList<T> OrderBySavedDisplayIndex<T>(
            IReadOnlyList<T> items,
            Func<T, string> keySelector,
            IReadOnlyDictionary<string, (int DisplayIndex, int Width)> savedState)
        {
            return items
                .Select((item, defaultIndex) => (item, defaultIndex))
                .OrderBy(entry => savedState.TryGetValue(keySelector(entry.item), out var state)
                    ? state.DisplayIndex
                    : 10_000 + entry.defaultIndex)
                .Select(entry => entry.item)
                .ToArray();
        }

        public static IReadOnlyList<T> ResolveSelectedRows<T>(
            IReadOnlyList<T> rows,
            IEnumerable<int> oneBasedRealRowIndices)
        {
            return oneBasedRealRowIndices
                .Where(index => index > 0 && index <= rows.Count)
                .Distinct()
                .Select(index => rows[index - 1])
                .ToArray();
        }

        public static IReadOnlyList<T> OrderByVisibleIndex<T>(
            IReadOnlyList<T> items,
            Func<T, int> visibleIndexSelector)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(visibleIndexSelector);
            return items
                .Select((item, originalIndex) => (item, originalIndex, visibleIndex: visibleIndexSelector(item)))
                .OrderBy(entry => entry.visibleIndex >= 0 ? entry.visibleIndex : int.MaxValue)
                .ThenBy(entry => entry.originalIndex)
                .Select(entry => entry.item)
                .ToArray();
        }

        public static int CalculateBestFitWidth(
            string title,
            IEnumerable<string> values,
            Func<string, int> measureText,
            int minimumWidth = 96,
            int maximumWidth = 420,
            int headerPadding = 44,
            int cellPadding = 24)
        {
            if (measureText is null) throw new ArgumentNullException(nameof(measureText));
            int lowerBound = Math.Max(1, minimumWidth);
            int upperBound = Math.Max(lowerBound, maximumWidth);
            int desired = measureText(title ?? string.Empty) + Math.Max(0, headerPadding);
            foreach (string value in values ?? Array.Empty<string>())
            {
                desired = Math.Max(desired, measureText(value ?? string.Empty) + Math.Max(0, cellPadding));
                if (desired >= upperBound) return upperBound;
            }

            return Math.Clamp(desired, lowerBound, upperBound);
        }

        public static bool ResetCachedColumnWidths(AntdUI.Table table)
        {
            ArgumentNullException.ThrowIfNull(table);

            // AntdUI keeps widths produced by header dragging in a private cache and
            // gives those values precedence over Column.Width during LoadLayout().
            // Best Fit is an explicit reset of those user-resized values.
            if (CachedColumnWidthsField?.GetValue(table) is not IDictionary<int, int> cachedWidths)
            {
                return false;
            }

            cachedWidths.Clear();
            return true;
        }
    }
}
