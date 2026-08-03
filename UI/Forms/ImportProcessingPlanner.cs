namespace DSTVER.UI.Forms
{
    internal static class ImportProcessingPlanner
    {
        public static IReadOnlyList<T> CreateProcessingOrder<T>(
            IEnumerable<T> importedItems,
            bool processAll)
        {
            ArgumentNullException.ThrowIfNull(importedItems);
            T[] uniqueItems = importedItems.Distinct().ToArray();
            if (processAll || uniqueItems.Length <= 1) return uniqueItems;
            return [uniqueItems[^1]];
        }
    }
}
