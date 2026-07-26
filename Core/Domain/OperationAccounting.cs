using System.Collections.Immutable;

namespace DSTVER.Core.Domain
{
    public enum OperationAccountingStatus
    {
        Applied,
        PreviewApplied,
        Blocked,
        Unaccounted,
        DuplicateApplication
    }

    /// <summary>
    /// Maps one source manufacturing operation to its geometry result or blocking diagnostic.
    /// Collections are copied at construction to keep build evidence immutable.
    /// </summary>
    public sealed record OperationAccountingRecord
    {
        public OperationAccountingRecord(
            string sourceFeatureId,
            IEnumerable<SourceSpan> sourceSpans,
            string semanticKind,
            IEnumerable<string>? geometryResultIds,
            OperationAccountingStatus status,
            Diagnostic? diagnostic = null)
        {
            if (string.IsNullOrWhiteSpace(sourceFeatureId))
            {
                throw new ArgumentException("A source feature ID is required.", nameof(sourceFeatureId));
            }

            if (string.IsNullOrWhiteSpace(semanticKind))
            {
                throw new ArgumentException("A semantic operation kind is required.", nameof(semanticKind));
            }

            ArgumentNullException.ThrowIfNull(sourceSpans);
            ImmutableArray<SourceSpan> spans = sourceSpans.ToImmutableArray();
            if (spans.IsEmpty || spans.Any(span => span is null))
            {
                throw new ArgumentException(
                    "At least one non-null source span is required.",
                    nameof(sourceSpans));
            }

            ImmutableArray<string> resultIds = (geometryResultIds ?? [])
                .Select(resultId => resultId is null ? string.Empty : resultId.Trim())
                .ToImmutableArray();
            if (resultIds.Any(string.IsNullOrWhiteSpace))
            {
                throw new ArgumentException(
                    "Geometry result IDs cannot contain empty values.",
                    nameof(geometryResultIds));
            }

            if (resultIds.Distinct(StringComparer.Ordinal).Count() != resultIds.Length)
            {
                throw new ArgumentException(
                    "Geometry result IDs must be unique within an accounting record.",
                    nameof(geometryResultIds));
            }

            ValidateStatus(status, resultIds, diagnostic);

            SourceFeatureId = sourceFeatureId.Trim();
            SourceSpans = spans;
            SemanticKind = semanticKind.Trim();
            GeometryResultIds = resultIds;
            Status = status;
            Diagnostic = diagnostic;
        }

        public string SourceFeatureId { get; }
        public ImmutableArray<SourceSpan> SourceSpans { get; }
        public string SemanticKind { get; }
        public ImmutableArray<string> GeometryResultIds { get; }
        public OperationAccountingStatus Status { get; }
        public Diagnostic? Diagnostic { get; }
        public bool IsAccounted =>
            Status is OperationAccountingStatus.Applied or
                OperationAccountingStatus.PreviewApplied or
                OperationAccountingStatus.Blocked;
        public bool BlocksCertification => Status != OperationAccountingStatus.Applied || Diagnostic?.IsBlocking == true;

        public static OperationAccountingRecord Applied(
            string sourceFeatureId,
            IEnumerable<SourceSpan> sourceSpans,
            string semanticKind,
            IEnumerable<string> geometryResultIds,
            Diagnostic? diagnostic = null)
        {
            return new OperationAccountingRecord(
                sourceFeatureId,
                sourceSpans,
                semanticKind,
                geometryResultIds,
                OperationAccountingStatus.Applied,
                diagnostic);
        }

        public static OperationAccountingRecord Blocked(
            string sourceFeatureId,
            IEnumerable<SourceSpan> sourceSpans,
            string semanticKind,
            Diagnostic diagnostic)
        {
            return new OperationAccountingRecord(
                sourceFeatureId,
                sourceSpans,
                semanticKind,
                [],
                OperationAccountingStatus.Blocked,
                diagnostic);
        }

        public static OperationAccountingRecord PreviewApplied(
            string sourceFeatureId,
            IEnumerable<SourceSpan> sourceSpans,
            string semanticKind,
            IEnumerable<string> geometryResultIds,
            Diagnostic diagnostic)
        {
            return new OperationAccountingRecord(
                sourceFeatureId,
                sourceSpans,
                semanticKind,
                geometryResultIds,
                OperationAccountingStatus.PreviewApplied,
                diagnostic);
        }

        private static void ValidateStatus(
            OperationAccountingStatus status,
            ImmutableArray<string> geometryResultIds,
            Diagnostic? diagnostic)
        {
            if (status is OperationAccountingStatus.Applied or
                    OperationAccountingStatus.PreviewApplied &&
                geometryResultIds.IsEmpty)
            {
                throw new ArgumentException(
                    "An applied or preview-applied operation requires at least one geometry result ID.");
            }

            if (status == OperationAccountingStatus.Applied && diagnostic?.IsBlocking == true)
            {
                throw new ArgumentException("An applied operation cannot carry a blocking diagnostic.");
            }

            if (status == OperationAccountingStatus.PreviewApplied &&
                diagnostic?.IsBlocking != true)
            {
                throw new ArgumentException(
                    "A preview-applied operation requires a blocking diagnostic that preserves " +
                    "the certification boundary.");
            }

            if (status == OperationAccountingStatus.Blocked)
            {
                if (!geometryResultIds.IsEmpty)
                {
                    throw new ArgumentException("A blocked operation cannot identify applied geometry results.");
                }

                if (diagnostic?.IsBlocking != true)
                {
                    throw new ArgumentException("A blocked operation requires a blocking diagnostic.");
                }
            }

            if (status == OperationAccountingStatus.Unaccounted && !geometryResultIds.IsEmpty)
            {
                throw new ArgumentException("An unaccounted operation cannot identify geometry results.");
            }

            if (status == OperationAccountingStatus.DuplicateApplication && geometryResultIds.IsEmpty)
            {
                throw new ArgumentException("A duplicate application requires at least one geometry result ID.");
            }
        }
    }
}
