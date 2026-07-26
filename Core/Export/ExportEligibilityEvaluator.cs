using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Export;

/// <summary>
/// Central fail-closed preflight for authoritative canonical export entry points. The
/// topology-gated display-model STL/STEP route has its own explicit approximation contract.
/// An eligible decision here means the immutable snapshot still matches active state and
/// every canonical evidence gate passed.
/// </summary>
public static class ExportEligibilityEvaluator
{
    public static ExportEligibility Evaluate(
        ExportRequest request,
        ExportSnapshot snapshot,
        ExportEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(context);

        var reasons = new List<ExportBlockReason>();

        ValidateFormat(request, reasons);
        ValidateIdentity(snapshot, context, reasons);
        ValidateLifecycle(context.LifecycleStatus, reasons);
        ValidateTopology(request, snapshot, reasons);
        ValidateOperationAccounting(context.OperationAccounting, reasons);

        return reasons.Count == 0
            ? ExportEligibility.Eligible()
            : ExportEligibility.Blocked(reasons);
    }

    private static void ValidateFormat(
        ExportRequest request,
        ICollection<ExportBlockReason> reasons)
    {
        if (request.Format == ExportFormat.StepDeveloperExperimental && request.RequestsCertifiedOutput)
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.CertifiedStepForbidden,
                "The developer wire-reference STEP writer cannot satisfy an authoritative canonical export request. Use the faceted beta STEP route for eligible display geometry."));
        }
    }

    private static void ValidateIdentity(
        ExportSnapshot snapshot,
        ExportEvaluationContext context,
        ICollection<ExportBlockReason> reasons)
    {
        if (!string.Equals(snapshot.SourceSha256, context.ActiveSourceSha256, StringComparison.Ordinal))
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.SourceSnapshotStale,
                "The export snapshot source hash no longer matches the active source."));
        }

        if (!string.Equals(
                context.LifecycleStatus.SourceSha256,
                context.ActiveSourceSha256,
                StringComparison.Ordinal))
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.LifecycleSourceMismatch,
                "Lifecycle evidence was evaluated for a different source hash."));
        }

        if (!string.Equals(snapshot.GeometrySha256, context.ActiveGeometrySha256, StringComparison.Ordinal))
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.GeometrySnapshotStale,
                "The export snapshot geometry hash no longer matches the active geometry."));
        }

        if (!string.Equals(
                snapshot.GeometryAlgorithmVersion,
                context.ActiveGeometryAlgorithmVersion,
                StringComparison.Ordinal))
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.GeometryAlgorithmMismatch,
                "The export snapshot was produced by a different geometry algorithm version."));
        }

        if (!string.Equals(
                snapshot.GeometryOptionsFingerprint,
                context.ActiveGeometryOptionsFingerprint,
                StringComparison.Ordinal))
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.GeometryOptionsMismatch,
                "The export snapshot was produced with different normalized geometry options."));
        }
    }

    private static void ValidateLifecycle(
        PartLifecycleStatus lifecycle,
        ICollection<ExportBlockReason> reasons)
    {
        switch (lifecycle.SemanticCompleteness)
        {
            case SemanticCompleteness.Complete:
            case SemanticCompleteness.CompleteWithDialectWarnings:
                break;
            case SemanticCompleteness.Incomplete:
                reasons.Add(new ExportBlockReason(
                    ExportBlockCodes.SemanticIncomplete,
                    "Source semantics are incomplete and cannot satisfy an authoritative canonical export request."));
                break;
            case SemanticCompleteness.Invalid:
            default:
                reasons.Add(new ExportBlockReason(
                    ExportBlockCodes.SemanticInvalid,
                    "Source semantics are invalid or have an unknown completeness state."));
                break;
        }

        switch (lifecycle.GeometryFidelity)
        {
            case GeometryFidelity.ExactValidated:
                break;
            case GeometryFidelity.ApproximatePreview:
                reasons.Add(new ExportBlockReason(
                    ExportBlockCodes.GeometryApproximate,
                    "Approximate geometry cannot satisfy this authoritative canonical export request. It may still qualify for topology-gated beta display-model export."));
                break;
            case GeometryFidelity.Unsupported:
                reasons.Add(new ExportBlockReason(
                    ExportBlockCodes.GeometryUnsupported,
                    "The active profile or feature combination is unsupported for export."));
                break;
            case GeometryFidelity.Failed:
            default:
                reasons.Add(new ExportBlockReason(
                    ExportBlockCodes.GeometryFailed,
                    "Geometry construction failed or has an unknown fidelity state."));
                break;
        }

        if (!lifecycle.ExportEligibility.IsEligible)
        {
            foreach (ExportBlockReason lifecycleReason in lifecycle.ExportEligibility.BlockingReasons)
            {
                reasons.Add(new ExportBlockReason(
                    ExportBlockCodes.LifecycleBlocked,
                    $"Lifecycle block {lifecycleReason.Code}: {lifecycleReason.Message}",
                    lifecycleReason.FeatureId,
                    lifecycleReason.SourceSpan));
            }
        }
    }

    private static void ValidateTopology(
        ExportRequest request,
        ExportSnapshot snapshot,
        ICollection<ExportBlockReason> reasons)
    {
        CanonicalTopology topology = snapshot.Topology;
        if (topology.Vertices.Count == 0 || topology.Facets.Count == 0 || topology.Solids.Count == 0)
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.EmptyGeometry,
                "The export snapshot does not contain an exportable solid."));
        }

        if (!ToleranceContextsMatch(request.Tolerances, snapshot.TopologyValidation.Tolerances))
        {
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.ToleranceMismatch,
                "Topology validation used tolerances different from the export request."));
        }

        // Revalidate the immutable geometry during preflight. A report is useful evidence,
        // but it cannot prove by itself that a caller paired it with the same topology.
        TopologyValidationReport currentValidation = TopologyValidator.Validate(
            topology,
            request.Tolerances);
        IEnumerable<TopologyValidationIssue> errors = snapshot.TopologyValidation.Issues
            .Concat(currentValidation.Issues)
            .Where(issue => issue.Severity == TopologyValidationSeverity.Error)
            .DistinctBy(issue => (
                issue.Code,
                issue.Message,
                issue.Element,
                issue.Provenance?.SourceFeatureId,
                issue.Provenance?.SourceLine));

        foreach (TopologyValidationIssue issue in errors)
        {
            int? sourceLine = issue.Provenance?.SourceLine;
            SourceSpan? span = sourceLine is > 0
                ? SourceSpan.AtLine(sourceLine.Value)
                : null;
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.InvalidTopology,
                $"Topology validation {issue.Code}: {issue.Message}",
                issue.Provenance?.SourceFeatureId,
                span));
        }
    }

    private static void ValidateOperationAccounting(
        IReadOnlyCollection<OperationAccountingRecord> accounting,
        ICollection<ExportBlockReason> reasons)
    {
        foreach (OperationAccountingRecord record in accounting)
        {
            switch (record.Status)
            {
                case OperationAccountingStatus.Applied:
                    break;
                case OperationAccountingStatus.PreviewApplied:
                    reasons.Add(new ExportBlockReason(
                        ExportBlockCodes.OperationBlocked,
                        $"Source operation {record.SourceFeatureId} is present only in " +
                        "approximate display geometry and is not canonical.",
                        record.SourceFeatureId,
                        record.Diagnostic?.SourceSpan ?? record.SourceSpans[0]));
                    break;
                case OperationAccountingStatus.Blocked:
                    reasons.Add(new ExportBlockReason(
                        ExportBlockCodes.OperationBlocked,
                        $"Source operation {record.SourceFeatureId} has a blocking diagnostic.",
                        record.SourceFeatureId,
                        record.Diagnostic?.SourceSpan ?? record.SourceSpans[0]));
                    break;
                case OperationAccountingStatus.Unaccounted:
                    reasons.Add(new ExportBlockReason(
                        ExportBlockCodes.OperationUnaccounted,
                        $"Source operation {record.SourceFeatureId} was not applied or blocked deterministically.",
                        record.SourceFeatureId,
                        record.SourceSpans[0]));
                    break;
                case OperationAccountingStatus.DuplicateApplication:
                default:
                    reasons.Add(new ExportBlockReason(
                        ExportBlockCodes.OperationDuplicate,
                        $"Source operation {record.SourceFeatureId} was applied more than once or has an unknown accounting state.",
                        record.SourceFeatureId,
                        record.SourceSpans[0]));
                    break;
            }
        }

        foreach (IGrouping<string, OperationAccountingRecord> duplicateFeature in accounting
                     .GroupBy(record => record.SourceFeatureId, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
        {
            OperationAccountingRecord first = duplicateFeature.First();
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.OperationDuplicate,
                $"Source feature {duplicateFeature.Key} has {duplicateFeature.Count()} accounting records; exactly one is required.",
                duplicateFeature.Key,
                first.SourceSpans[0]));
        }

        foreach (IGrouping<string, OperationAccountingRecord> duplicateGeometryResult in accounting
                     .SelectMany(record => record.GeometryResultIds.Select(resultId => (ResultId: resultId, Record: record)))
                     .GroupBy(entry => entry.ResultId, entry => entry.Record, StringComparer.Ordinal)
                     .Where(group => group.Count() > 1))
        {
            OperationAccountingRecord first = duplicateGeometryResult.First();
            reasons.Add(new ExportBlockReason(
                ExportBlockCodes.OperationDuplicate,
                $"Geometry result {duplicateGeometryResult.Key} is claimed by more than one manufacturing operation.",
                first.SourceFeatureId,
                first.SourceSpans[0]));
        }
    }

    private static bool ToleranceContextsMatch(
        GeometryToleranceContext requested,
        GeometryToleranceContext validated) =>
        requested.DimensionalToleranceMillimetres == validated.DimensionalToleranceMillimetres &&
        requested.DisplayChordToleranceMillimetres == validated.DisplayChordToleranceMillimetres &&
        requested.DegenerateEdgeLengthMillimetres == validated.DegenerateEdgeLengthMillimetres &&
        requested.DegenerateFacetAreaSquareMillimetres == validated.DegenerateFacetAreaSquareMillimetres &&
        requested.SignedVolumeToleranceCubicMillimetres == validated.SignedVolumeToleranceCubicMillimetres;
}
