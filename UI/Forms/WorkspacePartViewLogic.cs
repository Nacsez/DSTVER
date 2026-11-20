using System.Globalization;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.UI.Forms
{
    internal enum WorkspacePartField
    {
        None = 0,
        Filename,
        OrderIdentification,
        DrawingIdentification,
        PhaseIdentification,
        PieceIdentification,
        SteelQuality,
        QuantityOfPieces,
        Profile,
        CodeProfile,
        Length,
        WeightByMeter,
        PaintingSurfaceByMeter
    }

    internal readonly record struct WorkspacePartFieldOption(
        WorkspacePartField Field,
        string DisplayName);

    internal sealed record WorkspacePartViewOptions
    {
        public WorkspacePartField? GroupBy { get; init; }
        public WorkspacePartField SortBy { get; init; } = WorkspacePartField.Filename;
        public bool Descending { get; init; } = true;
        public bool SortGroupByFields { get; init; }
    }

    /// <summary>
    /// The Workspace Parts values captured directly from an immutable source snapshot.
    /// Raw header text is retained so missing or malformed numeric fields never silently
    /// become valid zeroes for sorting purposes.
    /// </summary>
    internal sealed record WorkspacePartMetadata(
        string SourcePath,
        string Filename,
        string OrderIdentification,
        string DrawingIdentification,
        string PhaseIdentification,
        string PieceIdentification,
        string SteelQuality,
        string QuantityOfPieces,
        string Profile,
        string CodeProfile,
        string Length,
        string WeightByMeter,
        string PaintingSurfaceByMeter)
    {
        public const string NotSpecifiedDisplayValue = "(Not specified)";

        public static WorkspacePartMetadata FromSourceSnapshot(SourceSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);

            // Incomplete legacy lists can contain only a few header slots with no profile
            // or quantity to disambiguate the old unmarked second line.
            var fields = snapshot.LineIndex.Length<25 && !snapshot.LineIndex.Any(r=>DstvInputFields.IsComment(snapshot.GetLineText(r.LineNumber)))
                ? snapshot.LineIndex.Select(r=>snapshot.GetLineText(r.LineNumber)).ToArray() : DstvInputFields.HeaderValues(snapshot);
            string Field(int slot) => fields.ElementAtOrDefault(slot-1)?.Trim() ?? string.Empty;
            return new WorkspacePartMetadata(
                snapshot.CanonicalPath,
                snapshot.FileName,
                Field(3),
                Field(4),
                Field(5),
                Field(6),
                Field(7),
                Field(8),
                Field(9),
                Field(10),
                Field(11).Split(',')[0].Trim(),
                Field(17),
                Field(18));
        }

        public string GetRawValue(WorkspacePartField field) => field switch
        {
            WorkspacePartField.Filename => Filename,
            WorkspacePartField.OrderIdentification => OrderIdentification,
            WorkspacePartField.DrawingIdentification => DrawingIdentification,
            WorkspacePartField.PhaseIdentification => PhaseIdentification,
            WorkspacePartField.PieceIdentification => PieceIdentification,
            WorkspacePartField.SteelQuality => SteelQuality,
            WorkspacePartField.QuantityOfPieces => QuantityOfPieces,
            WorkspacePartField.Profile => Profile,
            WorkspacePartField.CodeProfile => CodeProfile,
            WorkspacePartField.Length => Length,
            WorkspacePartField.WeightByMeter => WeightByMeter,
            WorkspacePartField.PaintingSurfaceByMeter => PaintingSurfaceByMeter,
            _ => string.Empty
        };

        public string GetDisplayValue(WorkspacePartField field)
        {
            string value = GetRawValue(field).Trim();
            return value.Length == 0 ? NotSpecifiedDisplayValue : value;
        }

        public bool TryGetNumericValue(WorkspacePartField field, out double value)
        {
            value = default;
            if (!WorkspacePartViewLogic.IsNumericField(field))
            {
                return false;
            }

            return double.TryParse(
                       GetRawValue(field).Trim(),
                       NumberStyles.Float,
                       CultureInfo.InvariantCulture,
                       out value) &&
                   double.IsFinite(value);
        }


    }

    internal sealed record WorkspacePartGroup<T>(
        string Key,
        string DisplayValue,
        string HeaderText,
        IReadOnlyList<T> Items);

    /// <summary>
    /// Contains either one flat ordered list or ordered groups. The original item instances
    /// are returned unchanged so the tree layer can retain node identity and interaction state.
    /// </summary>
    internal sealed record WorkspacePartArrangement<T>(
        WorkspacePartField? GroupBy,
        IReadOnlyList<T> UngroupedItems,
        IReadOnlyList<WorkspacePartGroup<T>> Groups)
    {
        public bool IsGrouped => GroupBy.HasValue;
    }

    internal static class WorkspacePartViewLogic
    {
        private static readonly WorkspacePartFieldOption[] GroupFieldsValue =
        [
            new(WorkspacePartField.OrderIdentification, "Order Identification"),
            new(WorkspacePartField.DrawingIdentification, "Drawing Identification"),
            new(WorkspacePartField.PhaseIdentification, "Phase Identification"),
            new(WorkspacePartField.PieceIdentification, "Piece Identification"),
            new(WorkspacePartField.SteelQuality, "Steel Quality"),
            new(WorkspacePartField.Profile, "Profile"),
            new(WorkspacePartField.CodeProfile, "Code Profile")
        ];

        private static readonly WorkspacePartFieldOption[] SortFieldsValue =
        [
            new(WorkspacePartField.Filename, "Filename"),
            new(WorkspacePartField.OrderIdentification, "Order Identification"),
            new(WorkspacePartField.DrawingIdentification, "Drawing Identification"),
            new(WorkspacePartField.PhaseIdentification, "Phase Identification"),
            new(WorkspacePartField.PieceIdentification, "Piece Identification"),
            new(WorkspacePartField.SteelQuality, "Steel Quality"),
            new(WorkspacePartField.QuantityOfPieces, "Quantity Of Pieces"),
            new(WorkspacePartField.Profile, "Profile"),
            new(WorkspacePartField.CodeProfile, "Code Profile"),
            new(WorkspacePartField.Length, "Length"),
            new(WorkspacePartField.WeightByMeter, "Weight By Meter"),
            new(WorkspacePartField.PaintingSurfaceByMeter, "Painting Surface By Meter")
        ];

        private static readonly WorkspacePartFieldOption[] GroupMenuOptionsValue =
        [
            new(WorkspacePartField.None, "None"),
            .. GroupFieldsValue
        ];

        public static IReadOnlyList<WorkspacePartFieldOption> GroupFields => GroupFieldsValue;
        public static IReadOnlyList<WorkspacePartFieldOption> GroupMenuOptions => GroupMenuOptionsValue;
        public static IReadOnlyList<WorkspacePartFieldOption> SortFields => SortFieldsValue;

        public static WorkspacePartViewOptions NormalizeOptions(WorkspacePartViewOptions? options)
        {
            options ??= new WorkspacePartViewOptions();
            WorkspacePartField? groupBy = options.GroupBy is WorkspacePartField candidate &&
                                          IsGroupField(candidate)
                ? candidate
                : null;
            WorkspacePartField sortBy = IsSortField(options.SortBy)
                ? options.SortBy
                : WorkspacePartField.Filename;

            return options with
            {
                GroupBy = groupBy,
                SortBy = sortBy
            };
        }

        public static WorkspacePartField? NormalizeGroupField(string? value)
        {
            return TryResolveOption(value, GroupFieldsValue, out WorkspacePartField field)
                ? field
                : null;
        }

        public static WorkspacePartField NormalizeSortField(string? value)
        {
            return TryResolveOption(value, SortFieldsValue, out WorkspacePartField field)
                ? field
                : WorkspacePartField.Filename;
        }

        public static string GetDisplayName(WorkspacePartField field)
        {
            if (field == WorkspacePartField.None)
            {
                return "None";
            }

            WorkspacePartFieldOption? option = SortFieldsValue
                .Cast<WorkspacePartFieldOption?>()
                .FirstOrDefault(candidate => candidate?.Field == field);
            return option?.DisplayName ?? string.Empty;
        }

        public static bool IsGroupField(WorkspacePartField field) =>
            GroupFieldsValue.Any(option => option.Field == field);

        public static bool IsSortField(WorkspacePartField field) =>
            SortFieldsValue.Any(option => option.Field == field);

        public static bool IsNumericField(WorkspacePartField field) => field is
            WorkspacePartField.QuantityOfPieces or
            WorkspacePartField.Length or
            WorkspacePartField.WeightByMeter or
            WorkspacePartField.PaintingSurfaceByMeter;

        public static WorkspacePartArrangement<T> Arrange<T>(
            IEnumerable<T> items,
            Func<T, WorkspacePartMetadata> metadataSelector,
            WorkspacePartViewOptions? options = null)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(metadataSelector);

            WorkspacePartViewOptions normalized = NormalizeOptions(options);
            Entry<T>[] entries = items
                .Select((item, originalIndex) => new Entry<T>(
                    item,
                    metadataSelector(item) ?? throw new InvalidOperationException(
                        "Workspace Parts metadata cannot be null."),
                    originalIndex))
                .ToArray();

            if (normalized.GroupBy is not WorkspacePartField groupField)
            {
                T[] orderedItems = OrderEntries(entries, normalized)
                    .Select(entry => entry.Item)
                    .ToArray();
                return new WorkspacePartArrangement<T>(null, orderedItems, []);
            }

            var grouped = new Dictionary<string, List<Entry<T>>>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry<T> entry in entries)
            {
                string displayValue = entry.Metadata.GetDisplayValue(groupField);
                if (!grouped.TryGetValue(displayValue, out List<Entry<T>>? groupEntries))
                {
                    groupEntries = [];
                    grouped.Add(displayValue, groupEntries);
                }

                groupEntries.Add(entry);
            }

            var groups = grouped
                .Select(pair =>
                {
                    string displayValue = pair.Value
                        .Select(entry => entry.Metadata.GetDisplayValue(groupField))
                        .OrderBy(value => value, StringComparer.Ordinal)
                        .First();
                    return new WorkspacePartGroup<T>(
                        CreateGroupKey(groupField, displayValue),
                        displayValue,
                        $"{GetDisplayName(groupField)}: {displayValue}",
                        OrderEntries(pair.Value, normalized)
                            .Select(entry => entry.Item)
                            .ToArray());
                })
                .OrderBy(
                    group => group.DisplayValue,
                    CreateGroupComparer(
                        normalized.Descending && normalized.SortGroupByFields))
                .ToArray();

            return new WorkspacePartArrangement<T>(groupField, [], groups);
        }

        private static IOrderedEnumerable<Entry<T>> OrderEntries<T>(
            IEnumerable<Entry<T>> entries,
            WorkspacePartViewOptions options)
        {
            return entries.OrderBy(
                entry => entry,
                Comparer<Entry<T>>.Create((left, right) => CompareEntries(left, right, options)));
        }

        private static int CompareEntries<T>(
            Entry<T> left,
            Entry<T> right,
            WorkspacePartViewOptions options)
        {
            int primary = CompareField(
                left.Metadata,
                right.Metadata,
                options.SortBy,
                options.Descending);
            if (primary != 0)
            {
                return primary;
            }

            int filename = StringComparer.OrdinalIgnoreCase.Compare(
                left.Metadata.Filename,
                right.Metadata.Filename);
            if (filename != 0)
            {
                return filename;
            }

            int sourcePath = StringComparer.OrdinalIgnoreCase.Compare(
                left.Metadata.SourcePath,
                right.Metadata.SourcePath);
            if (sourcePath != 0)
            {
                return sourcePath;
            }

            sourcePath = StringComparer.Ordinal.Compare(
                left.Metadata.SourcePath,
                right.Metadata.SourcePath);
            return sourcePath != 0
                ? sourcePath
                : left.OriginalIndex.CompareTo(right.OriginalIndex);
        }

        private static int CompareField(
            WorkspacePartMetadata left,
            WorkspacePartMetadata right,
            WorkspacePartField field,
            bool descending)
        {
            int comparison;
            if (IsNumericField(field))
            {
                bool leftValid = left.TryGetNumericValue(field, out double leftValue);
                bool rightValid = right.TryGetNumericValue(field, out double rightValue);
                if (leftValid != rightValid)
                {
                    // Missing and malformed numbers stay last in either direction.
                    return leftValid ? -1 : 1;
                }

                comparison = leftValid ? leftValue.CompareTo(rightValue) : 0;
            }
            else
            {
                comparison = StringComparer.OrdinalIgnoreCase.Compare(
                    left.GetDisplayValue(field),
                    right.GetDisplayValue(field));
            }

            return descending ? ReverseComparison(comparison) : comparison;
        }

        private static IComparer<string> CreateGroupComparer(bool descending)
        {
            return Comparer<string>.Create((left, right) =>
            {
                int comparison = StringComparer.OrdinalIgnoreCase.Compare(left, right);
                if (comparison == 0)
                {
                    comparison = StringComparer.Ordinal.Compare(left, right);
                }

                return descending ? ReverseComparison(comparison) : comparison;
            });
        }

        private static string CreateGroupKey(WorkspacePartField field, string displayValue) =>
            $"{field}:{displayValue.ToUpperInvariant()}";

        private static int ReverseComparison(int comparison) => comparison switch
        {
            < 0 => 1,
            > 0 => -1,
            _ => 0
        };

        private static bool TryResolveOption(
            string? value,
            IEnumerable<WorkspacePartFieldOption> options,
            out WorkspacePartField field)
        {
            string candidate = value?.Trim() ?? string.Empty;
            foreach (WorkspacePartFieldOption option in options)
            {
                if (string.Equals(candidate, option.DisplayName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(candidate, option.Field.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    field = option.Field;
                    return true;
                }
            }

            field = default;
            return false;
        }

        private sealed record Entry<T>(
            T Item,
            WorkspacePartMetadata Metadata,
            int OriginalIndex);
    }
}
