using System.Collections.Immutable;

namespace DSTVER.Core.Domain
{
    public enum SemanticCompleteness
    {
        Complete,
        CompleteWithDialectWarnings,
        Incomplete,
        Invalid
    }

    public enum GeometryFidelity
    {
        ExactValidated,
        ApproximatePreview,
        Unsupported,
        Failed
    }

    public enum ExportEligibilityStatus
    {
        Eligible,
        Blocked
    }

    public sealed record ExportBlockReason
    {
        public ExportBlockReason(
            string code,
            string message,
            string? featureId = null,
            SourceSpan? sourceSpan = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("A stable blocking-reason code is required.", nameof(code));
            }

            if (string.IsNullOrWhiteSpace(message))
            {
                throw new ArgumentException("A blocking-reason message is required.", nameof(message));
            }

            Code = code.Trim();
            Message = message.Trim();
            FeatureId = string.IsNullOrWhiteSpace(featureId) ? null : featureId.Trim();
            SourceSpan = sourceSpan;
        }

        public string Code { get; }
        public string Message { get; }
        public string? FeatureId { get; }
        public SourceSpan? SourceSpan { get; }
    }

    /// <summary>
    /// Structured fail-closed export state. A blocked state is invalid without at least one reason.
    /// </summary>
    public sealed class ExportEligibility
    {
        private ExportEligibility(
            ExportEligibilityStatus status,
            ImmutableArray<ExportBlockReason> blockingReasons)
        {
            Status = status;
            BlockingReasons = blockingReasons;
        }

        public ExportEligibilityStatus Status { get; }
        public ImmutableArray<ExportBlockReason> BlockingReasons { get; }
        public bool IsEligible => Status == ExportEligibilityStatus.Eligible;

        public static ExportEligibility Eligible()
        {
            return new ExportEligibility(
                ExportEligibilityStatus.Eligible,
                ImmutableArray<ExportBlockReason>.Empty);
        }

        public static ExportEligibility Blocked(IEnumerable<ExportBlockReason> blockingReasons)
        {
            ArgumentNullException.ThrowIfNull(blockingReasons);
            ImmutableArray<ExportBlockReason> reasons = blockingReasons.ToImmutableArray();
            if (reasons.IsEmpty)
            {
                throw new ArgumentException(
                    "A blocked export state requires at least one reason.",
                    nameof(blockingReasons));
            }

            if (reasons.Any(reason => reason is null))
            {
                throw new ArgumentException(
                    "Blocking reasons cannot contain null entries.",
                    nameof(blockingReasons));
            }

            return new ExportEligibility(ExportEligibilityStatus.Blocked, reasons);
        }

        public static ExportEligibility Blocked(params ExportBlockReason[] blockingReasons)
        {
            return Blocked((IEnumerable<ExportBlockReason>)blockingReasons);
        }
    }

    /// <summary>
    /// Immutable status of one source/semantic/geometry/export evaluation. The source hash binds
    /// the result to the exact snapshot for stale-result detection.
    /// </summary>
    public sealed record PartLifecycleStatus
    {
        public PartLifecycleStatus(
            string sourceSha256,
            SemanticCompleteness semanticCompleteness,
            GeometryFidelity geometryFidelity,
            ExportEligibility exportEligibility)
        {
            if (!IsSha256(sourceSha256))
            {
                throw new ArgumentException(
                    "The lifecycle source hash must be a 64-character SHA-256 hexadecimal value.",
                    nameof(sourceSha256));
            }

            SourceSha256 = sourceSha256.ToLowerInvariant();
            SemanticCompleteness = semanticCompleteness;
            GeometryFidelity = geometryFidelity;
            ExportEligibility = exportEligibility ?? throw new ArgumentNullException(nameof(exportEligibility));

            if (ExportEligibility.IsEligible && GeometryFidelity != GeometryFidelity.ExactValidated)
            {
                throw new ArgumentException(
                    "Export cannot be eligible unless geometry is exact and validated.",
                    nameof(exportEligibility));
            }

            if (ExportEligibility.IsEligible &&
                SemanticCompleteness is SemanticCompleteness.Incomplete or SemanticCompleteness.Invalid)
            {
                throw new ArgumentException(
                    "Export cannot be eligible when semantic coverage is incomplete or invalid.",
                    nameof(exportEligibility));
            }
        }

        public string SourceSha256 { get; }
        public SemanticCompleteness SemanticCompleteness { get; }
        public GeometryFidelity GeometryFidelity { get; }
        public ExportEligibility ExportEligibility { get; }
        public bool IsExactValidated => GeometryFidelity == GeometryFidelity.ExactValidated;
        public bool IsCertifiedForExport => IsExactValidated && ExportEligibility.IsEligible;

        private static bool IsSha256(string? value)
        {
            return value is { Length: 64 } && value.All(Uri.IsHexDigit);
        }
    }
}
