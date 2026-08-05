using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Status;

public enum DocumentStatusBadge
{
    Validated,
    Approximate,
    Unsupported,
    Invalid
}

public enum DocumentStatusReasonSeverity
{
    Information,
    Warning,
    Blocking
}

public static class DocumentStatusDiagnosticCodes
{
    public const string SourceStale = "DSTV-STATUS-SOURCE-STALE";
    public const string SemanticIncomplete = "DSTV-STATUS-SEMANTIC-INCOMPLETE";
    public const string SemanticInvalid = "DSTV-STATUS-SEMANTIC-INVALID";
    public const string DialectWarning = "DSTV-STATUS-DIALECT-WARNING";
    public const string GeometryPreview = "DSTV-STATUS-GEOMETRY-PREVIEW";
    public const string GeometryUnsupported = "DSTV-STATUS-GEOMETRY-UNSUPPORTED";
    public const string GeometryFailed = "DSTV-STATUS-GEOMETRY-FAILED";
    public const string OperationBlocked = "DSTV-STATUS-OPERATION-BLOCKED";
    public const string OperationPreviewApplied = "DSTV-STATUS-OPERATION-PREVIEW-APPLIED";
    public const string OperationUnaccounted = "DSTV-STATUS-OPERATION-UNACCOUNTED";
    public const string OperationDuplicate = "DSTV-STATUS-OPERATION-DUPLICATE";
    public const string ValidationMissing = "DSTV-STATUS-VALIDATION-MISSING";
}

public sealed record DocumentValidationFinding
{
    public DocumentValidationFinding(string code, string message, bool isBlocking)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A validation finding code is required.", nameof(code));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A validation finding message is required.", nameof(message));
        }

        Code = code.Trim();
        Message = message.Trim();
        IsBlocking = isBlocking;
    }

    public string Code { get; }

    public string Message { get; }

    public bool IsBlocking { get; }
}

/// <summary>
/// Geometry-validation evidence decoupled from a particular validator. Production
/// callers can project a <see cref="TopologyValidationReport"/> while tests and
/// future validators can provide equivalent deterministic evidence.
/// </summary>
public sealed class DocumentValidationEvidence
{
    private DocumentValidationEvidence(
        bool wasPerformed,
        ImmutableArray<DocumentValidationFinding> findings)
    {
        WasPerformed = wasPerformed;
        Findings = findings;
    }

    public bool WasPerformed { get; }

    public ImmutableArray<DocumentValidationFinding> Findings { get; }

    public bool Passed => WasPerformed && Findings.All(finding => !finding.IsBlocking);

    public static DocumentValidationEvidence NotPerformed() =>
        new(false, ImmutableArray<DocumentValidationFinding>.Empty);

    public static DocumentValidationEvidence Performed(
        IEnumerable<DocumentValidationFinding>? findings = null)
    {
        ImmutableArray<DocumentValidationFinding> supplied = (findings ?? []).ToImmutableArray();
        if (supplied.Any(finding => finding is null))
        {
            throw new ArgumentException("Validation findings cannot contain null entries.", nameof(findings));
        }

        ImmutableArray<DocumentValidationFinding> copied = supplied
            .OrderBy(finding => finding.Code, StringComparer.Ordinal)
            .ThenBy(finding => finding.Message, StringComparer.Ordinal)
            .ToImmutableArray();
        return new DocumentValidationEvidence(true, copied);
    }

    public static DocumentValidationEvidence FromTopologyReport(TopologyValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return Performed(report.Issues.Select(issue => new DocumentValidationFinding(
            issue.Code,
            issue.Message,
            issue.Severity == TopologyValidationSeverity.Error)));
    }
}

public sealed record DocumentStatusReason
{
    public DocumentStatusReason(
        string code,
        DocumentStatusReasonSeverity severity,
        string message,
        string? featureId = null,
        SourceSpan? sourceSpan = null,
        string? relatedDiagnosticCode = null)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A status reason code is required.", nameof(code));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A status reason message is required.", nameof(message));
        }

        Code = code.Trim();
        Severity = severity;
        Message = message.Trim();
        FeatureId = string.IsNullOrWhiteSpace(featureId) ? null : featureId.Trim();
        SourceSpan = sourceSpan;
        RelatedDiagnosticCode = string.IsNullOrWhiteSpace(relatedDiagnosticCode)
            ? null
            : relatedDiagnosticCode.Trim();
    }

    public string Code { get; }

    public DocumentStatusReasonSeverity Severity { get; }

    public string Message { get; }

    public string? FeatureId { get; }

    public SourceSpan? SourceSpan { get; }

    public string? RelatedDiagnosticCode { get; }
}

public sealed record DocumentCommandEligibility(
    bool CanInspectSource,
    bool CanDisplayGeometry,
    bool CanMeasure,
    bool CanExport,
    bool CanNavigateDiagnostics);

public sealed class DocumentStatusResult
{
    internal DocumentStatusResult(
        string sourceSha256,
        string evaluatedSourceSha256,
        DocumentStatusBadge badge,
        ImmutableArray<DocumentStatusReason> reasons,
        DocumentCommandEligibility commands)
    {
        SourceSha256 = sourceSha256;
        EvaluatedSourceSha256 = evaluatedSourceSha256;
        Badge = badge;
        Reasons = reasons;
        Commands = commands;
    }

    public string SourceSha256 { get; }

    public string EvaluatedSourceSha256 { get; }

    public DocumentStatusBadge Badge { get; }

    public string BadgeText => Badge.ToString().ToUpperInvariant();

    /// <summary>
    /// User-facing processing state used after parsing and geometry evaluation have
    /// completed. Detailed fidelity remains available through <see cref="Badge"/> and
    /// <see cref="Reasons"/> without adding a fidelity qualifier to the normal status.
    /// </summary>
    public string ProcessingStateText => Badge switch
    {
        DocumentStatusBadge.Validated or DocumentStatusBadge.Approximate => "PROCESSED",
        DocumentStatusBadge.Unsupported or DocumentStatusBadge.Invalid => "PROCESSING ERROR",
        _ => "PROCESSING ERROR"
    };

    /// <summary>
    /// Compatibility alias retained for callers compiled against the earlier presentation
    /// property. It now follows the simplified processing-state vocabulary.
    /// </summary>
    public string ProcessedBadgeText => ProcessingStateText;

    public ImmutableArray<DocumentStatusReason> Reasons { get; }

    public DocumentCommandEligibility Commands { get; }
}

/// <summary>
/// Pure fail-closed composition of source identity, lifecycle, operation coverage,
/// validation evidence, and export policy into one persistent document status.
/// </summary>
public sealed class DocumentStatusEvaluator
{
    public DocumentStatusResult Evaluate(
        SourceSnapshot sourceSnapshot,
        PartLifecycleStatus lifecycle,
        IEnumerable<OperationAccountingRecord> operationAccounting,
        DocumentValidationEvidence validation)
    {
        ArgumentNullException.ThrowIfNull(sourceSnapshot);
        ArgumentNullException.ThrowIfNull(lifecycle);
        ArgumentNullException.ThrowIfNull(operationAccounting);
        ArgumentNullException.ThrowIfNull(validation);

        ImmutableArray<OperationAccountingRecord> operations = operationAccounting.ToImmutableArray();
        if (operations.Any(operation => operation is null))
        {
            throw new ArgumentException(
                "Operation accounting cannot contain null entries.",
                nameof(operationAccounting));
        }

        var reasons = new List<RankedReason>();
        bool invalid = false;
        bool unsupported = false;
        bool approximate = false;

        if (!string.Equals(sourceSnapshot.Sha256, lifecycle.SourceSha256, StringComparison.Ordinal))
        {
            invalid = true;
            AddReason(
                reasons,
                0,
                new DocumentStatusReason(
                    DocumentStatusDiagnosticCodes.SourceStale,
                    DocumentStatusReasonSeverity.Blocking,
                    "The evaluated lifecycle hash does not match the current immutable source snapshot."));
        }

        switch (lifecycle.SemanticCompleteness)
        {
            case SemanticCompleteness.Complete:
                break;
            case SemanticCompleteness.CompleteWithDialectWarnings:
                AddReason(
                    reasons,
                    10,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.DialectWarning,
                        DocumentStatusReasonSeverity.Warning,
                        "Semantic interpretation used a known dialect adapter; review the persistent warning context."));
                break;
            case SemanticCompleteness.Incomplete:
                if (lifecycle.GeometryFidelity == GeometryFidelity.ApproximatePreview)
                {
                    approximate = true;
                }
                else
                {
                    unsupported = true;
                }
                AddReason(
                    reasons,
                    10,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.SemanticIncomplete,
                        DocumentStatusReasonSeverity.Blocking,
                        "Semantic interpretation is incomplete; the document remains available for review with unresolved source intent disclosed."));
                break;
            case SemanticCompleteness.Invalid:
                invalid = true;
                AddReason(
                    reasons,
                    10,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.SemanticInvalid,
                        DocumentStatusReasonSeverity.Blocking,
                        "Semantic interpretation is invalid."));
                break;
            default:
                invalid = true;
                AddReason(
                    reasons,
                    10,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.SemanticInvalid,
                        DocumentStatusReasonSeverity.Blocking,
                        "Semantic interpretation has an unknown lifecycle value."));
                break;
        }

        switch (lifecycle.GeometryFidelity)
        {
            case GeometryFidelity.ExactValidated:
                break;
            case GeometryFidelity.ApproximatePreview:
                approximate = true;
                AddReason(
                    reasons,
                    20,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.GeometryPreview,
                        DocumentStatusReasonSeverity.Warning,
                        "Geometry is a faceted display model. Eligible beta STL/STEP exports retain its operation and representation disclosures."));
                break;
            case GeometryFidelity.Unsupported:
                unsupported = true;
                AddReason(
                    reasons,
                    20,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.GeometryUnsupported,
                        DocumentStatusReasonSeverity.Blocking,
                        "Geometry is unsupported for this document."));
                break;
            case GeometryFidelity.Failed:
                invalid = true;
                AddReason(
                    reasons,
                    20,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.GeometryFailed,
                        DocumentStatusReasonSeverity.Blocking,
                        "Geometry construction failed."));
                break;
            default:
                invalid = true;
                AddReason(
                    reasons,
                    20,
                    new DocumentStatusReason(
                        DocumentStatusDiagnosticCodes.GeometryFailed,
                        DocumentStatusReasonSeverity.Blocking,
                        "Geometry fidelity has an unknown lifecycle value."));
                break;
        }

        foreach (OperationAccountingRecord operation in operations
                     .OrderBy(operation => operation.SourceFeatureId, StringComparer.Ordinal)
                     .ThenBy(operation => operation.SourceSpans[0].StartLine))
        {
            switch (operation.Status)
            {
                case OperationAccountingStatus.Applied:
                    break;
                case OperationAccountingStatus.PreviewApplied:
                    approximate = true;
                    AddReason(
                        reasons,
                        30,
                        new DocumentStatusReason(
                            DocumentStatusDiagnosticCodes.OperationPreviewApplied,
                            DocumentStatusReasonSeverity.Blocking,
                            operation.Diagnostic?.Message ??
                                "A source operation is represented only in the display geometry and has not passed canonical certification.",
                            operation.SourceFeatureId,
                            operation.SourceSpans[0],
                            operation.Diagnostic?.Code));
                    break;
                case OperationAccountingStatus.Blocked:
                    if (lifecycle.GeometryFidelity == GeometryFidelity.ApproximatePreview)
                    {
                        approximate = true;
                    }
                    else
                    {
                        unsupported = true;
                    }
                    AddReason(
                        reasons,
                        30,
                        new DocumentStatusReason(
                            DocumentStatusDiagnosticCodes.OperationBlocked,
                            DocumentStatusReasonSeverity.Blocking,
                            operation.Diagnostic?.Message ?? "A source operation was not applied to the display geometry.",
                            operation.SourceFeatureId,
                            operation.SourceSpans[0],
                            operation.Diagnostic?.Code));
                    break;
                case OperationAccountingStatus.Unaccounted:
                    invalid = true;
                    AddReason(
                        reasons,
                        30,
                        new DocumentStatusReason(
                            DocumentStatusDiagnosticCodes.OperationUnaccounted,
                            DocumentStatusReasonSeverity.Blocking,
                            "A source operation has no applied geometry or explanatory diagnostic.",
                            operation.SourceFeatureId,
                            operation.SourceSpans[0]));
                    break;
                case OperationAccountingStatus.DuplicateApplication:
                    invalid = true;
                    AddReason(
                        reasons,
                        30,
                        new DocumentStatusReason(
                            DocumentStatusDiagnosticCodes.OperationDuplicate,
                            DocumentStatusReasonSeverity.Blocking,
                            "A source operation was applied more than once.",
                            operation.SourceFeatureId,
                            operation.SourceSpans[0]));
                    break;
                default:
                    invalid = true;
                    AddReason(
                        reasons,
                        30,
                        new DocumentStatusReason(
                            DocumentStatusDiagnosticCodes.OperationUnaccounted,
                            DocumentStatusReasonSeverity.Blocking,
                            "A source operation has an unknown accounting state.",
                            operation.SourceFeatureId,
                            operation.SourceSpans[0]));
                    break;
            }
        }

        if (!validation.WasPerformed)
        {
            if (lifecycle.GeometryFidelity == GeometryFidelity.ExactValidated)
            {
                invalid = true;
            }
            else
            {
                approximate = true;
            }

            AddReason(
                reasons,
                40,
                new DocumentStatusReason(
                    DocumentStatusDiagnosticCodes.ValidationMissing,
                    lifecycle.GeometryFidelity == GeometryFidelity.ExactValidated
                        ? DocumentStatusReasonSeverity.Blocking
                        : DocumentStatusReasonSeverity.Warning,
                    "No geometry validation evidence is attached to this evaluation."));
        }
        else
        {
            foreach (DocumentValidationFinding finding in validation.Findings)
            {
                if (finding.IsBlocking)
                {
                    invalid = true;
                }

                AddReason(
                    reasons,
                    40,
                    new DocumentStatusReason(
                        finding.Code,
                        finding.IsBlocking
                            ? DocumentStatusReasonSeverity.Blocking
                            : DocumentStatusReasonSeverity.Warning,
                        finding.Message));
            }
        }

        foreach (ExportBlockReason reason in lifecycle.ExportEligibility.BlockingReasons
                     .OrderBy(reason => reason.Code, StringComparer.Ordinal)
                     .ThenBy(reason => reason.FeatureId, StringComparer.Ordinal))
        {
            AddReason(
                reasons,
                50,
                new DocumentStatusReason(
                    reason.Code,
                    DocumentStatusReasonSeverity.Blocking,
                    reason.Message,
                    reason.FeatureId,
                    reason.SourceSpan));
        }

        DocumentStatusBadge badge = invalid
            ? DocumentStatusBadge.Invalid
            : unsupported
                ? DocumentStatusBadge.Unsupported
                : approximate
                    ? DocumentStatusBadge.Approximate
                    : DocumentStatusBadge.Validated;

        ImmutableArray<DocumentStatusReason> orderedReasons = reasons
            .OrderBy(item => item.Rank)
            .ThenBy(item => item.Reason.Code, StringComparer.Ordinal)
            .ThenBy(item => item.Reason.FeatureId, StringComparer.Ordinal)
            .ThenBy(item => item.Reason.SourceSpan?.StartLine ?? int.MaxValue)
            .ThenBy(item => item.Reason.Message, StringComparer.Ordinal)
            .Select(item => item.Reason)
            .ToImmutableArray();

        bool canDisplay = badge != DocumentStatusBadge.Invalid &&
            lifecycle.GeometryFidelity is GeometryFidelity.ExactValidated or GeometryFidelity.ApproximatePreview;
        bool isValidated = badge == DocumentStatusBadge.Validated;
        var commands = new DocumentCommandEligibility(
            CanInspectSource: true,
            CanDisplayGeometry: canDisplay,
            CanMeasure: isValidated,
            CanExport: isValidated && lifecycle.ExportEligibility.IsEligible,
            CanNavigateDiagnostics: !orderedReasons.IsEmpty);

        return new DocumentStatusResult(
            sourceSnapshot.Sha256,
            lifecycle.SourceSha256,
            badge,
            orderedReasons,
            commands);
    }

    private static void AddReason(
        ICollection<RankedReason> reasons,
        int rank,
        DocumentStatusReason reason) =>
        reasons.Add(new RankedReason(rank, reason));

    private sealed record RankedReason(int Rank, DocumentStatusReason Reason);
}
