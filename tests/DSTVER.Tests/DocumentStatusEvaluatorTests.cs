using System.Text.Json;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;
using DSTVER.Core.Status;

namespace DSTVER.Tests;

public sealed class DocumentStatusEvaluatorTests
{
    private static readonly SourceSpan OperationSpan = new(31, 1, 31, 20);

    [Fact]
    public void Evaluate_AllGatesGreenReturnsValidatedAndEnablesCertifiedCommands()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ExactValidated,
            ExportEligibility.Eligible());

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [Applied("bo-31")],
            DocumentValidationEvidence.Performed());

        Assert.Equal(DocumentStatusBadge.Validated, result.Badge);
        Assert.Equal("VALIDATED", result.BadgeText);
        Assert.Empty(result.Reasons);
        Assert.True(result.Commands.CanInspectSource);
        Assert.True(result.Commands.CanDisplayGeometry);
        Assert.True(result.Commands.CanMeasure);
        Assert.True(result.Commands.CanExport);
        Assert.False(result.Commands.CanNavigateDiagnostics);
    }

    [Fact]
    public void Evaluate_ValidatedGeometryCanRemainExportBlockedByConsumerGate()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        ExportEligibility blockedExport = ExportEligibility.Blocked(
            new ExportBlockReason(
                "DSTV-STL-EXTERNAL-VALIDATION-PENDING",
                "Geometry is validated, but the STL consumer certification gate is incomplete."));
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ExactValidated,
            blockedExport);

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [Applied("profile-stock")],
            DocumentValidationEvidence.Performed());

        Assert.Equal(DocumentStatusBadge.Validated, result.Badge);
        Assert.True(result.Commands.CanDisplayGeometry);
        Assert.True(result.Commands.CanMeasure);
        Assert.False(result.Commands.CanExport);
        Assert.Equal("DSTV-STL-EXTERNAL-VALIDATION-PENDING", Assert.Single(result.Reasons).Code);
    }

    [Fact]
    public void Evaluate_StaleHashFailsClosedEvenWhenLifecycleClaimsEligibility()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        string staleHash = new('a', 64);
        if (snapshot.Sha256 == staleHash)
        {
            staleHash = new string('b', 64);
        }

        var staleLifecycle = new PartLifecycleStatus(
            staleHash,
            SemanticCompleteness.Complete,
            GeometryFidelity.ExactValidated,
            ExportEligibility.Eligible());

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            staleLifecycle,
            [Applied("bo-31")],
            DocumentValidationEvidence.Performed());

        Assert.Equal(DocumentStatusBadge.Invalid, result.Badge);
        Assert.Equal(DocumentStatusDiagnosticCodes.SourceStale, Assert.Single(result.Reasons).Code);
        Assert.False(result.Commands.CanDisplayGeometry);
        Assert.False(result.Commands.CanMeasure);
        Assert.False(result.Commands.CanExport);
    }

    [Fact]
    public void Evaluate_UnaccountedAndDuplicateOperationsAreInvalidAndDeterministicallyOrdered()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ExactValidated,
            ExportEligibility.Eligible());
        OperationAccountingRecord zeta = Unaccounted("zeta-feature", 50);
        OperationAccountingRecord alpha = Duplicate("alpha-feature", 40);

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [zeta, alpha],
            DocumentValidationEvidence.Performed());

        Assert.Equal(DocumentStatusBadge.Invalid, result.Badge);
        Assert.Equal(
            ["alpha-feature", "zeta-feature"],
            result.Reasons.Select(reason => reason.FeatureId));
        Assert.Equal(
            [DocumentStatusDiagnosticCodes.OperationDuplicate, DocumentStatusDiagnosticCodes.OperationUnaccounted],
            result.Reasons.Select(reason => reason.Code));
        Assert.False(result.Commands.CanExport);
    }

    [Fact]
    public void Evaluate_BlockedOperationIsUnsupportedAndPreservesSourceDiagnostic()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ExactValidated,
            ExportEligibility.Eligible());
        var diagnostic = new Diagnostic(
            "DSTV-BO-FACE-NOT-IMPLEMENTED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "This face/feature combination is not implemented.",
            "Certified geometry is unavailable.",
            "Use a supported capability cell.",
            OperationSpan,
            "bo-31");
        OperationAccountingRecord blocked = OperationAccountingRecord.Blocked(
            "bo-31",
            [OperationSpan],
            "Hole",
            diagnostic);

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [blocked],
            DocumentValidationEvidence.Performed());

        Assert.Equal(DocumentStatusBadge.Unsupported, result.Badge);
        DocumentStatusReason reason = Assert.Single(result.Reasons);
        Assert.Equal(DocumentStatusDiagnosticCodes.OperationBlocked, reason.Code);
        Assert.Equal(diagnostic.Code, reason.RelatedDiagnosticCode);
        Assert.Equal(diagnostic.SourceSpan, reason.SourceSpan);
        Assert.True(result.Commands.CanDisplayGeometry);
        Assert.False(result.Commands.CanMeasure);
        Assert.False(result.Commands.CanExport);
    }

    [Fact]
    public void Evaluate_IncompletePreviewWithBlockedOperationIsApproximateAndStillFailClosed()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Incomplete,
            GeometryFidelity.ApproximatePreview,
            PreviewBlocked());
        var diagnostic = new Diagnostic(
            "DSTV-PREVIEW-OPERATION-NOT-APPLIED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The operation is represented only as preview intent.",
            "Canonical manufacturing topology is unavailable.",
            "Use a certified feature implementation.",
            OperationSpan,
            "bo-31");
        OperationAccountingRecord blocked = OperationAccountingRecord.Blocked(
            "bo-31",
            [OperationSpan],
            "Hole",
            diagnostic);

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [blocked],
            DocumentValidationEvidence.NotPerformed());

        Assert.Equal(DocumentStatusBadge.Approximate, result.Badge);
        Assert.Contains(result.Reasons, reason => reason.Code == DocumentStatusDiagnosticCodes.SemanticIncomplete);
        Assert.Contains(result.Reasons, reason => reason.Code == DocumentStatusDiagnosticCodes.OperationBlocked);
        Assert.True(result.Commands.CanDisplayGeometry);
        Assert.False(result.Commands.CanMeasure);
        Assert.False(result.Commands.CanExport);
    }

    [Fact]
    public void Evaluate_PreviewAppliedOperationIsPresentButRemainsFailClosed()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Incomplete,
            GeometryFidelity.ApproximatePreview,
            PreviewBlocked());
        var diagnostic = new Diagnostic(
            "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The hole is present in approximate beta geometry but is not certified.",
            "Certified geometry remains unavailable.",
            "Use a certified feature implementation.",
            OperationSpan,
            "bo-31");
        OperationAccountingRecord previewApplied = OperationAccountingRecord.PreviewApplied(
            "bo-31",
            [OperationSpan],
            "Hole",
            ["preview-solid:bo-31"],
            diagnostic);

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [previewApplied],
            DocumentValidationEvidence.NotPerformed());

        Assert.Equal(DocumentStatusBadge.Approximate, result.Badge);
        DocumentStatusReason reason = Assert.Single(
            result.Reasons,
            candidate => candidate.Code == DocumentStatusDiagnosticCodes.OperationPreviewApplied);
        Assert.Equal(diagnostic.Code, reason.RelatedDiagnosticCode);
        Assert.False(result.Commands.CanMeasure);
        Assert.False(result.Commands.CanExport);
    }

    [Fact]
    public void Evaluate_PreviewRetainsInternalFidelityWhilePresentingProcessedState()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ApproximatePreview,
            PreviewBlocked());

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.NotPerformed());

        Assert.Equal(DocumentStatusBadge.Approximate, result.Badge);
        Assert.Equal("APPROXIMATE", result.BadgeText);
        Assert.Equal("PROCESSED", result.ProcessingStateText);
        Assert.Equal(result.ProcessingStateText, result.ProcessedBadgeText);
        Assert.Equal(
            [
                DocumentStatusDiagnosticCodes.GeometryPreview,
                DocumentStatusDiagnosticCodes.ValidationMissing,
                "DSTV-EXPORT-PREVIEW"
            ],
            result.Reasons.Select(reason => reason.Code));
        Assert.True(result.Commands.CanDisplayGeometry);
        Assert.False(result.Commands.CanMeasure);
        Assert.False(result.Commands.CanExport);
    }

    [Theory]
    [InlineData(SemanticCompleteness.Complete, GeometryFidelity.ExactValidated, "PROCESSED")]
    [InlineData(SemanticCompleteness.Complete, GeometryFidelity.ApproximatePreview, "PROCESSED")]
    [InlineData(SemanticCompleteness.Complete, GeometryFidelity.Unsupported, "PROCESSING ERROR")]
    [InlineData(SemanticCompleteness.Invalid, GeometryFidelity.Failed, "PROCESSING ERROR")]
    public void Evaluate_UsesSimpleUserFacingProcessingVocabulary(
        SemanticCompleteness semantic,
        GeometryFidelity geometry,
        string expectedState)
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            semantic,
            geometry,
            ExportEligibility.Blocked(
                new ExportBlockReason("DSTV-EXPORT-BLOCKED", "Lifecycle is not exportable.")));

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.Performed());

        Assert.Equal(expectedState, result.ProcessingStateText);
        Assert.DoesNotContain("APPROXIMATE", result.ProcessingStateText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Evaluate_CertifiedDialectWarningRemainsVisibleWithoutForcingDowngrade()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.CompleteWithDialectWarnings,
            GeometryFidelity.ExactValidated,
            ExportEligibility.Eligible());

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.Performed());

        Assert.Equal(DocumentStatusBadge.Validated, result.Badge);
        Assert.Equal(DocumentStatusDiagnosticCodes.DialectWarning, Assert.Single(result.Reasons).Code);
        Assert.True(result.Commands.CanMeasure);
        Assert.True(result.Commands.CanExport);
        Assert.True(result.Commands.CanNavigateDiagnostics);
    }

    [Fact]
    public void Evaluate_MissingOrFailedValidationInvalidatesExactGeometry()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ExactValidated,
            ExportEligibility.Eligible());
        var evaluator = new DocumentStatusEvaluator();

        DocumentStatusResult missing = evaluator.Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.NotPerformed());
        DocumentStatusResult failed = evaluator.Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.Performed(
                [new DocumentValidationFinding("TOP008", "A non-manifold edge was found.", true)]));

        Assert.Equal(DocumentStatusBadge.Invalid, missing.Badge);
        Assert.Equal(DocumentStatusDiagnosticCodes.ValidationMissing, Assert.Single(missing.Reasons).Code);
        Assert.Equal(DocumentStatusBadge.Invalid, failed.Badge);
        Assert.Equal("TOP008", Assert.Single(failed.Reasons).Code);
        Assert.False(failed.Commands.CanExport);
    }

    [Theory]
    [InlineData(SemanticCompleteness.Incomplete, GeometryFidelity.ExactValidated, DocumentStatusBadge.Unsupported)]
    [InlineData(SemanticCompleteness.Invalid, GeometryFidelity.ExactValidated, DocumentStatusBadge.Invalid)]
    [InlineData(SemanticCompleteness.Complete, GeometryFidelity.Failed, DocumentStatusBadge.Invalid)]
    [InlineData(SemanticCompleteness.Complete, GeometryFidelity.Unsupported, DocumentStatusBadge.Unsupported)]
    public void Evaluate_SemanticAndGeometryFailureStatesHaveExplicitBadges(
        SemanticCompleteness semantic,
        GeometryFidelity geometry,
        DocumentStatusBadge expectedBadge)
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            semantic,
            geometry,
            ExportEligibility.Blocked(
                new ExportBlockReason("DSTV-EXPORT-BLOCKED", "Lifecycle is not exportable.")));

        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.Performed());

        Assert.Equal(expectedBadge, result.Badge);
        Assert.False(result.Commands.CanExport);
    }

    [Fact]
    public void ValidationEvidence_ProjectsTopologyReportWithoutFixtures()
    {
        var empty = new CanonicalTopology(
            [],
            [],
            [],
            [],
            [],
            [],
            []);
        TopologyValidationReport report = TopologyValidator.Validate(empty);

        DocumentValidationEvidence evidence = DocumentValidationEvidence.FromTopologyReport(report);

        Assert.True(evidence.WasPerformed);
        Assert.False(evidence.Passed);
        Assert.Contains(evidence.Findings, finding =>
            finding.Code == TopologyValidationCodes.EmptyTopology && finding.IsBlocking);
    }

    [Fact]
    public void StatusDto_IsDeterministicStringValuedAndSourceLinked()
    {
        SourceSnapshot snapshot = CreateSnapshot();
        PartLifecycleStatus lifecycle = CreateLifecycle(
            snapshot,
            SemanticCompleteness.Complete,
            GeometryFidelity.ApproximatePreview,
            PreviewBlocked());
        DocumentStatusResult result = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            [],
            DocumentValidationEvidence.NotPerformed());

        DocumentStatusDto dto = result.ToDto();
        string first = JsonSerializer.Serialize(dto);
        string second = JsonSerializer.Serialize(result.ToDto());

        Assert.Equal(first, second);
        Assert.Equal(snapshot.Sha256, dto.SourceSha256);
        Assert.Equal("APPROXIMATE", dto.Badge);
        Assert.Contains("\"Severity\":\"Warning\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Badge\":1", first, StringComparison.Ordinal);
    }

    private static SourceSnapshot CreateSnapshot() =>
        SourceSnapshot.FromBytes("status-part.nc1", "ST\r\nstatus\r\nEN"u8);

    private static PartLifecycleStatus CreateLifecycle(
        SourceSnapshot snapshot,
        SemanticCompleteness semantic,
        GeometryFidelity geometry,
        ExportEligibility export) =>
        new(snapshot.Sha256, semantic, geometry, export);

    private static ExportEligibility PreviewBlocked() =>
        ExportEligibility.Blocked(
            new ExportBlockReason(
                "DSTV-EXPORT-PREVIEW",
                "Preview geometry cannot be exported as certified output."));

    private static OperationAccountingRecord Applied(string featureId) =>
        OperationAccountingRecord.Applied(
            featureId,
            [OperationSpan],
            "Hole",
            [$"geometry:{featureId}"]);

    private static OperationAccountingRecord Unaccounted(string featureId, int line) =>
        new(
            featureId,
            [SourceSpan.AtLine(line)],
            "Hole",
            [],
            OperationAccountingStatus.Unaccounted);

    private static OperationAccountingRecord Duplicate(string featureId, int line) =>
        new(
            featureId,
            [SourceSpan.AtLine(line)],
            "Hole",
            [$"geometry:{featureId}:first", $"geometry:{featureId}:second"],
            OperationAccountingStatus.DuplicateApplication);
}
