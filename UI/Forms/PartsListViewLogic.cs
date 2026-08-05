using System.Drawing;

namespace DSTVER.UI.Forms
{
    internal readonly record struct PartsListFilter(string Key, bool Visible, string Text);

    internal static class PartsListViewLogic
    {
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

        public static int[] BuildOneBasedDragRange(
            int anchorRow,
            int currentRow,
            int rowCount)
        {
            if (rowCount <= 0 ||
                anchorRow <= 0 || anchorRow > rowCount ||
                currentRow <= 0 || currentRow > rowCount) return [];

            int first = Math.Min(anchorRow, currentRow);
            int last = Math.Max(anchorRow, currentRow);
            return Enumerable.Range(first, (last - first) + 1).ToArray();
        }

        public static int HitTestVerticallyScrolledRow(
            int clientY,
            int verticalScrollOffset,
            int rowCount,
            Func<int, Rectangle> getContentRowRectangle)
        {
            ArgumentNullException.ThrowIfNull(getContentRowRectangle);
            if (rowCount <= 0) return -1;

            // AntdUI.Table.CellRectangle returns the stable, unscrolled content
            // rectangle. Convert the pointer once into that same coordinate space.
            long contentY = (long)clientY + Math.Max(0, verticalScrollOffset);

            int low = 1;
            int high = rowCount;
            while (low <= high)
            {
                int row = low + ((high - low) / 2);
                Rectangle rowRectangle = getContentRowRectangle(row);
                if (rowRectangle.IsEmpty) return -1;

                if (contentY < rowRectangle.Top) high = row - 1;
                else if (contentY >= rowRectangle.Bottom) low = row + 1;
                else return row;
            }

            return -1;
        }

        public static bool IsWithinFixedHeader(
            int clientY,
            Rectangle fixedHeaderRectangle) =>
            !fixedHeaderRectangle.IsEmpty &&
            clientY >= fixedHeaderRectangle.Top &&
            clientY < fixedHeaderRectangle.Bottom;

        public static int[]? CaptureCommittedDragRange(
            bool leftButtonReleased,
            bool rangeSelectionActive,
            bool rangeSelectionCommitted,
            IEnumerable<int> selectedIndices)
        {
            ArgumentNullException.ThrowIfNull(selectedIndices);
            if (!leftButtonReleased || !rangeSelectionActive || !rangeSelectionCommitted) return null;

            int[] snapshot = selectedIndices.ToArray();
            return snapshot.Length == 0 ? null : snapshot;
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
    }
}
