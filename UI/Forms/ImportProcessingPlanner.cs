using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;

namespace DSTVER.UI.Forms
{
    internal sealed class ImportWorkspaceGeneration
    {
        private long current;

        public long Capture() => Interlocked.Read(ref current);

        public long Invalidate() => Interlocked.Increment(ref current);

        public bool IsCurrent(long capturedGeneration, bool isClosing) =>
            !isClosing && capturedGeneration == Interlocked.Read(ref current);
    }

    internal static class PartProcessingIdentity
    {
        private const string PipelineContract =
            "dstver-part-processing-v4|parser=CompatibleKnownDialects-v1|mode=ValidatedSolidPreview";

        public static string Create(string sourceSha256, int arcSegments)
        {
            if (string.IsNullOrWhiteSpace(sourceSha256))
            {
                throw new ArgumentException("A source SHA-256 identity is required.", nameof(sourceSha256));
            }

            if (arcSegments <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(arcSegments));
            }

            return string.Join(
                "|",
                PipelineContract,
                sourceSha256.Trim().ToUpperInvariant(),
                $"segments={arcSegments}",
                $"builder={DstvGeometryBuilder.AlgorithmVersion}",
                $"canonical-b={ManagedBCanonicalSolidEngine.CurrentAlgorithmVersion}");
        }
    }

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

        public static IReadOnlyList<T> CreateSettingsRebuildOrder<T>(
            IEnumerable<T> loadedItems,
            T? selectedItem,
            bool processAll)
        {
            ArgumentNullException.ThrowIfNull(loadedItems);
            T[] uniqueItems = loadedItems.Distinct().ToArray();
            bool hasSelectedItem = selectedItem is not null && uniqueItems.Contains(selectedItem);
            if (!processAll)
            {
                return hasSelectedItem ? [selectedItem!] : [];
            }

            if (!hasSelectedItem)
            {
                return uniqueItems;
            }

            T selected = selectedItem!;
            return uniqueItems
                .Where(item => !EqualityComparer<T>.Default.Equals(item, selected))
                .Prepend(selected)
                .ToArray();
        }
    }
}
