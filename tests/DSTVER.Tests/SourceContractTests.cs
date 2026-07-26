using DSTVER.Core.Domain;

namespace DSTVER.Tests;

public sealed class SourceContractTests
{
    [Fact]
    public void Diagnostic_CarriesSourceAndManufacturingContext()
    {
        var span = new SourceSpan(31, 7, 31, 18);
        var diagnostic = new Diagnostic(
            "DSTV-BO-AMBIGUOUS-COMPOUND",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.SemanticNormalization,
            "The BO rows cannot be grouped deterministically.",
            "Preview only; export blocked.",
            "Correct the BO rows or select a certified dialect adapter.",
            span,
            "bo-31",
            "v 10 20 30",
            "face=v; center=(10,20); diameter=30");

        Assert.True(diagnostic.IsBlocking);
        Assert.Equal(span, diagnostic.SourceSpan);
        Assert.Equal("bo-31", diagnostic.FeatureId);
        Assert.Equal("v 10 20 30", diagnostic.RawValue);
        Assert.Contains("diameter=30", diagnostic.NormalizedValue);
        Assert.Equal(DiagnosticStage.SemanticNormalization, diagnostic.Stage);
    }

    [Fact]
    public void SourceSpan_UsesOneBasedOrderedCoordinates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceSpan(0, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceSpan(1, 0, 1, 1));
        Assert.Throws<ArgumentException>(() => new SourceSpan(2, 1, 1, 1));
        Assert.Throws<ArgumentException>(() => new SourceSpan(2, 5, 2, 4));

        SourceSpan point = SourceSpan.AtLine(9);
        Assert.Equal(new SourceSpan(9, 1, 9, 1), point);
    }

    [Fact]
    public void LegacyWarning_ConvertsToStructuredDiagnosticWithoutBreakingLegacyText()
    {
        var warning = new DstvParseWarning
        {
            LineNumber = 42,
            Code = "BO",
            Message = "Hole row is incomplete."
        };

        Diagnostic diagnostic = warning.ToDiagnostic();

        Assert.Equal("L42: [BO] Hole row is incomplete.", warning.ToString());
        Assert.Equal("BO", diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(SourceSpan.AtLine(42), diagnostic.SourceSpan);
    }

    [Fact]
    public void ExportEligibility_BlockedRequiresAndCopiesReasons()
    {
        var reasons = new List<ExportBlockReason>
        {
            new("DSTV-EXPORT-APPROXIMATE", "Approximate geometry cannot be certified.")
        };

        ExportEligibility eligibility = ExportEligibility.Blocked(reasons);
        reasons.Clear();

        Assert.False(eligibility.IsEligible);
        Assert.Equal(ExportEligibilityStatus.Blocked, eligibility.Status);
        Assert.Single(eligibility.BlockingReasons);
        Assert.Throws<ArgumentException>(() => ExportEligibility.Blocked(Array.Empty<ExportBlockReason>()));

        ExportEligibility eligible = ExportEligibility.Eligible();
        Assert.True(eligible.IsEligible);
        Assert.Empty(eligible.BlockingReasons);
    }

    [Fact]
    public void LifecycleStatus_BindsEvaluationToSourceHash()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes("part.nc1", "ST\r\nEN"u8);
        ExportEligibility export = ExportEligibility.Blocked(
            new ExportBlockReason("DSTV-EXPORT-PREVIEW", "Preview geometry is not exportable."));

        var status = new PartLifecycleStatus(
            snapshot.Sha256,
            SemanticCompleteness.Complete,
            GeometryFidelity.ApproximatePreview,
            export);

        Assert.Equal(snapshot.Sha256, status.SourceSha256);
        Assert.False(status.IsExactValidated);
        Assert.False(status.IsCertifiedForExport);
        Assert.False(status.ExportEligibility.IsEligible);
        Assert.Throws<ArgumentException>(() => new PartLifecycleStatus(
            "not-a-hash",
            SemanticCompleteness.Invalid,
            GeometryFidelity.Failed,
            export));

        Assert.Throws<ArgumentException>(() => new PartLifecycleStatus(
            snapshot.Sha256,
            SemanticCompleteness.Complete,
            GeometryFidelity.ApproximatePreview,
            ExportEligibility.Eligible()));
    }

    [Fact]
    public void OperationAccounting_AppliedAndBlockedRecordsEnforceInvariant()
    {
        var spans = new List<SourceSpan> { new(31, 1, 31, 20) };
        var resultIds = new List<string> { "face:hole-wall-1" };
        OperationAccountingRecord applied = OperationAccountingRecord.Applied(
            "bo-31",
            spans,
            "ThroughHole",
            resultIds);
        spans.Clear();
        resultIds.Clear();

        Assert.True(applied.IsAccounted);
        Assert.False(applied.BlocksCertification);
        Assert.Single(applied.SourceSpans);
        Assert.Single(applied.GeometryResultIds);

        var blockingDiagnostic = new Diagnostic(
            "DSTV-BO-UNSUPPORTED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The feature is unsupported on this face.",
            "Geometry is preview-only; export blocked.",
            "Use a certified feature/profile combination.",
            SourceSpan.AtLine(31),
            "bo-31");
        OperationAccountingRecord previewApplied = OperationAccountingRecord.PreviewApplied(
            "bo-31",
            [SourceSpan.AtLine(31)],
            "ThroughHole",
            ["preview-solid:bo-31"],
            blockingDiagnostic);
        OperationAccountingRecord blocked = OperationAccountingRecord.Blocked(
            "bo-31",
            [SourceSpan.AtLine(31)],
            "ThroughHole",
            blockingDiagnostic);

        Assert.True(blocked.IsAccounted);
        Assert.True(blocked.BlocksCertification);
        Assert.Empty(blocked.GeometryResultIds);
        Assert.Same(blockingDiagnostic, blocked.Diagnostic);
        Assert.Equal(OperationAccountingStatus.PreviewApplied, previewApplied.Status);
        Assert.True(previewApplied.IsAccounted);
        Assert.True(previewApplied.BlocksCertification);
        Assert.Single(previewApplied.GeometryResultIds);
        Assert.Same(blockingDiagnostic, previewApplied.Diagnostic);
        Assert.Throws<ArgumentException>(() => OperationAccountingRecord.Applied(
            "bo-31",
            [SourceSpan.AtLine(31)],
            "ThroughHole",
            []));
        Assert.Throws<ArgumentException>(() => OperationAccountingRecord.PreviewApplied(
            "bo-31",
            [SourceSpan.AtLine(31)],
            "ThroughHole",
            [],
            blockingDiagnostic));
    }

    [Fact]
    public void LegacyModels_DefaultToFailClosedMigrationStates()
    {
        var part = new DstvPartModel();
        var geometry = new GeometryBuildResult();

        Assert.Equal(SemanticCompleteness.Incomplete, part.SemanticCompleteness);
        Assert.Equal(GeometryFidelity.ApproximatePreview, geometry.Fidelity);
        Assert.Empty(part.Diagnostics);
        Assert.Empty(geometry.OperationAccounting);
    }

    [Fact]
    public void FileNode_CanHoldOnlyAPathMatchingSnapshot()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes("matching.nc1", "ST"u8);
        var node = new FileNode("matching.nc1");

        node.AttachSourceSnapshot(snapshot);

        Assert.Same(snapshot, node.SourceSnapshot);
        SourceSnapshot other = SourceSnapshot.FromBytes("other.nc1", "ST"u8);
        Assert.Throws<ArgumentException>(() => node.AttachSourceSnapshot(other));
    }
}
