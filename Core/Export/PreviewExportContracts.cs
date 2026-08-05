using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;

namespace DSTVER.Core.Export;

/// <summary>
/// Display and visualization output formats derived from the mutable display-mesh boundary.
/// These formats preserve the processed shape as a faceted approximation; they do not claim
/// an analytic or parametric CAD representation.
/// </summary>
public enum PreviewExportFormat
{
    StlAsciiPreview,
    StepWireExperimental,

    /// <summary>
    /// Deterministic ASCII STL written only after closed, consistently oriented,
    /// single-component two-manifold validation of the captured beta solid mesh. Slicer
    /// and toolpath success remain separate consumer gates.
    /// </summary>
    StlValidatedBeta,

    /// <summary>
    /// AP203 faceted B-rep written from the same validated beta solid mesh. This is a
    /// shading-capable polygonal solid, not an analytic or parametric STEP representation.
    /// </summary>
    StepFacetedBeta
}

public enum PreviewExportOutcome
{
    Succeeded,
    Blocked,
    Failed,
    Cancelled
}

public static class PreviewExportCodes
{
    public const string EmptyMesh = "DSTV-PREVIEW-EXPORT-EMPTY-MESH";
    public const string EmptyTriangles = "DSTV-PREVIEW-EXPORT-EMPTY-TRIANGLES";
    public const string IncompleteTriangle = "DSTV-PREVIEW-EXPORT-INCOMPLETE-TRIANGLE";
    public const string NonFiniteVertex = "DSTV-PREVIEW-EXPORT-NONFINITE-VERTEX";
    public const string InvalidIndex = "DSTV-PREVIEW-EXPORT-INVALID-INDEX";
    public const string DegenerateTriangle = "DSTV-PREVIEW-EXPORT-DEGENERATE-TRIANGLE";
    // Stable compatibility code. The implemented failure boundary is the closed-manifold
    // beta exchange gate, not a complete slicer/toolpath printability proof.
    public const string MeshNotPrintable = "DSTV-PREVIEW-EXPORT-MESH-NOT-PRINTABLE";
    public const string FidelityUnavailable = "DSTV-PREVIEW-EXPORT-FIDELITY-UNAVAILABLE";
    public const string SemanticsInvalid = "DSTV-PREVIEW-EXPORT-SEMANTICS-INVALID";
    public const string WriteFailed = "DSTV-PREVIEW-EXPORT-WRITE-FAILED";
    public const string Cancelled = "DSTV-PREVIEW-EXPORT-CANCELLED";
}

public sealed record PreviewExportIssue
{
    public PreviewExportIssue(string code, string message, int? triangleIndex = null, int? vertexIndex = null)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A stable preview-export issue code is required.", nameof(code));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A preview-export issue message is required.", nameof(message));
        }

        Code = code.Trim();
        Message = message.Trim();
        TriangleIndex = triangleIndex;
        VertexIndex = vertexIndex;
    }

    public string Code { get; }

    public string Message { get; }

    public int? TriangleIndex { get; }

    public int? VertexIndex { get; }
}

/// <summary>
/// One source operation that is not represented by certified geometry in the exported
/// display mesh. The source identity is retained in the report even though STL/STEP
/// preview containers can carry only compact summary metadata.
/// </summary>
public sealed record PreviewOmittedOperation
{
    public PreviewOmittedOperation(
        string sourceFeatureId,
        string semanticKind,
        OperationAccountingStatus status,
        IEnumerable<SourceSpan> sourceSpans,
        string? diagnosticCode)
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

        SourceFeatureId = sourceFeatureId.Trim();
        SemanticKind = semanticKind.Trim();
        Status = status;
        SourceSpans = spans;
        DiagnosticCode = string.IsNullOrWhiteSpace(diagnosticCode) ? null : diagnosticCode.Trim();
    }

    public string SourceFeatureId { get; }

    public string SemanticKind { get; }

    public OperationAccountingStatus Status { get; }

    public ImmutableArray<SourceSpan> SourceSpans { get; }

    public string? DiagnosticCode { get; }

    public static PreviewOmittedOperation FromAccounting(OperationAccountingRecord operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return new PreviewOmittedOperation(
            operation.SourceFeatureId,
            operation.SemanticKind,
            operation.Status,
            operation.SourceSpans,
            operation.Diagnostic?.Code);
    }
}

/// <summary>
/// One source operation physically represented wholly or in a disclosed approximate/partial
/// form in the beta mesh, but still blocked from canonical/manufacturing certification. Keeping
/// this separate from omitted operations prevents a present hole or contour from being reported
/// as absent.
/// </summary>
public sealed record PreviewAppliedOperation
{
    public PreviewAppliedOperation(
        string sourceFeatureId,
        string semanticKind,
        IEnumerable<SourceSpan> sourceSpans,
        IEnumerable<string> geometryResultIds,
        string? diagnosticCode)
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
        ArgumentNullException.ThrowIfNull(geometryResultIds);
        ImmutableArray<SourceSpan> spans = sourceSpans.ToImmutableArray();
        ImmutableArray<string> resultIds = geometryResultIds.ToImmutableArray();
        if (spans.IsEmpty || spans.Any(span => span is null))
        {
            throw new ArgumentException(
                "At least one non-null source span is required.",
                nameof(sourceSpans));
        }

        if (resultIds.IsEmpty || resultIds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException(
                "At least one non-empty preview geometry result ID is required.",
                nameof(geometryResultIds));
        }

        SourceFeatureId = sourceFeatureId.Trim();
        SemanticKind = semanticKind.Trim();
        SourceSpans = spans;
        GeometryResultIds = resultIds;
        DiagnosticCode = string.IsNullOrWhiteSpace(diagnosticCode) ? null : diagnosticCode.Trim();
    }

    public string SourceFeatureId { get; }

    public string SemanticKind { get; }

    public ImmutableArray<SourceSpan> SourceSpans { get; }

    public ImmutableArray<string> GeometryResultIds { get; }

    public string? DiagnosticCode { get; }

    public static PreviewAppliedOperation FromAccounting(OperationAccountingRecord operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Status != OperationAccountingStatus.PreviewApplied)
        {
            throw new ArgumentException(
                "Only preview-applied accounting records can create this disclosure.",
                nameof(operation));
        }

        return new PreviewAppliedOperation(
            operation.SourceFeatureId,
            operation.SemanticKind,
            operation.SourceSpans,
            operation.GeometryResultIds,
            operation.Diagnostic?.Code);
    }
}

/// <summary>
/// One source operation represented by geometry whose accounting status is canonically
/// <see cref="OperationAccountingStatus.Applied"/>. This category is kept separate from
/// preview-applied/partial and omitted/unresolved operations so export disclosures reconcile
/// to the complete source-operation ledger.
/// </summary>
public sealed record CanonicalAppliedOperation
{
    public CanonicalAppliedOperation(
        string sourceFeatureId,
        string semanticKind,
        IEnumerable<SourceSpan> sourceSpans,
        IEnumerable<string> geometryResultIds,
        string? diagnosticCode)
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
        ArgumentNullException.ThrowIfNull(geometryResultIds);
        ImmutableArray<SourceSpan> spans = sourceSpans.ToImmutableArray();
        ImmutableArray<string> resultIds = geometryResultIds.ToImmutableArray();
        if (spans.IsEmpty || spans.Any(span => span is null))
        {
            throw new ArgumentException(
                "At least one non-null source span is required.",
                nameof(sourceSpans));
        }

        if (resultIds.IsEmpty || resultIds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException(
                "At least one non-empty canonical geometry result ID is required.",
                nameof(geometryResultIds));
        }

        SourceFeatureId = sourceFeatureId.Trim();
        SemanticKind = semanticKind.Trim();
        SourceSpans = spans;
        GeometryResultIds = resultIds;
        DiagnosticCode = string.IsNullOrWhiteSpace(diagnosticCode) ? null : diagnosticCode.Trim();
    }

    public string SourceFeatureId { get; }

    public string SemanticKind { get; }

    public ImmutableArray<SourceSpan> SourceSpans { get; }

    public ImmutableArray<string> GeometryResultIds { get; }

    public string? DiagnosticCode { get; }

    public static CanonicalAppliedOperation FromAccounting(OperationAccountingRecord operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Status != OperationAccountingStatus.Applied)
        {
            throw new ArgumentException(
                "Only canonically applied accounting records can create this disclosure.",
                nameof(operation));
        }

        return new CanonicalAppliedOperation(
            operation.SourceFeatureId,
            operation.SemanticKind,
            operation.SourceSpans,
            operation.GeometryResultIds,
            operation.Diagnostic?.Code);
    }
}

/// <summary>
/// Immutable request for a reasonable display/visualization approximation derived from the
/// processed mesh. It intentionally does not implement or reuse the analytic/canonical
/// <see cref="ExportSnapshot"/> contract.
/// </summary>
public sealed class PreviewExportRequest
{
    public const string DisplayModelReviewStatement =
        "FACETED DISPLAY MODEL FOR REVIEW AND VISUALIZATION";

    // Retained in serialized export metadata for backward-compatible machine-readable
    // identification. Human-facing UI uses DisplayModelReviewStatement.
    public const string DisplayApproximationStatement =
        "REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION";

    public const string UnitsStatement = "millimetres assumed";

    public const string OverlayStatement =
        "Display line overlays are excluded from mesh-derived STL and STEP output.";

    public PreviewExportRequest(
        PreviewExportFormat format,
        string destinationPath,
        string sourceSha256,
        GeometryFidelity fidelity,
        SemanticCompleteness semanticCompleteness,
        IEnumerable<OperationAccountingRecord>? operationAccounting = null,
        string? modelName = null)
    {
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown preview export format.");
        }

        if (!Enum.IsDefined(fidelity))
        {
            throw new ArgumentOutOfRangeException(nameof(fidelity), fidelity, "Unknown geometry fidelity.");
        }

        if (!Enum.IsDefined(semanticCompleteness))
        {
            throw new ArgumentOutOfRangeException(
                nameof(semanticCompleteness),
                semanticCompleteness,
                "Unknown semantic-completeness state.");
        }

        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            throw new ArgumentException("A preview export destination is required.", nameof(destinationPath));
        }

        string destination = Path.GetFullPath(destinationPath);
        if (string.IsNullOrWhiteSpace(Path.GetFileName(destination)))
        {
            throw new ArgumentException("The preview export destination must identify a file.", nameof(destinationPath));
        }

        IEnumerable<OperationAccountingRecord> accounting = operationAccounting ?? [];
        ImmutableArray<OperationAccountingRecord> copiedAccounting = accounting.ToImmutableArray();
        if (copiedAccounting.Any(operation => operation is null))
        {
            throw new ArgumentException("Operation accounting cannot contain null records.", nameof(operationAccounting));
        }

        Format = format;
        DestinationPath = destination;
        SourceSha256 = ExportIdentityValidation.RequireSha256(sourceSha256, nameof(sourceSha256));
        Fidelity = fidelity;
        SemanticCompleteness = semanticCompleteness;
        ModelName = string.IsNullOrWhiteSpace(modelName) ? "DSTVER Preview" : modelName.Trim();
        AppliedOperations = copiedAccounting
            .Where(operation => operation.Status == OperationAccountingStatus.Applied)
            .OrderBy(operation => operation.SourceSpans[0].StartLine)
            .ThenBy(operation => operation.SourceFeatureId, StringComparer.Ordinal)
            .Select(CanonicalAppliedOperation.FromAccounting)
            .ToImmutableArray();
        PreviewAppliedOperations = copiedAccounting
            .Where(operation => operation.Status == OperationAccountingStatus.PreviewApplied)
            .OrderBy(operation => operation.SourceSpans[0].StartLine)
            .ThenBy(operation => operation.SourceFeatureId, StringComparer.Ordinal)
            .Select(PreviewAppliedOperation.FromAccounting)
            .ToImmutableArray();
        OmittedOperations = copiedAccounting
            .Where(operation =>
                operation.Status is not OperationAccountingStatus.Applied and
                    not OperationAccountingStatus.PreviewApplied)
            .OrderBy(operation => operation.SourceSpans[0].StartLine)
            .ThenBy(operation => operation.SourceFeatureId, StringComparer.Ordinal)
            .Select(PreviewOmittedOperation.FromAccounting)
            .ToImmutableArray();
        OperationAccountingCount = copiedAccounting.Length;

        if (AppliedOperations.Length +
            PreviewAppliedOperations.Length +
            OmittedOperations.Length != OperationAccountingCount)
        {
            throw new InvalidOperationException(
                "Preview export operation disclosure did not reconcile to the source ledger.");
        }
    }

    public PreviewExportFormat Format { get; }

    public string DestinationPath { get; }

    public string SourceSha256 { get; }

    public GeometryFidelity Fidelity { get; }

    public SemanticCompleteness SemanticCompleteness { get; }

    public string ModelName { get; }

    public ImmutableArray<CanonicalAppliedOperation> AppliedOperations { get; }

    public ImmutableArray<PreviewAppliedOperation> PreviewAppliedOperations { get; }

    public ImmutableArray<PreviewOmittedOperation> OmittedOperations { get; }

    public int OperationAccountingCount { get; }

    public int RepresentedOperationCount =>
        AppliedOperations.Length + PreviewAppliedOperations.Length;
}

/// <summary>
/// Machine-readable result for a faceted display/visualization export. Successful output is
/// bound to the immutable display-mesh snapshot and written bytes.
/// </summary>
public sealed class PreviewExportReport
{
    internal PreviewExportReport(
        PreviewExportOutcome outcome,
        PreviewExportRequest request,
        IEnumerable<PreviewExportIssue> issues,
        int vertexCount,
        int triangleCount,
        string? geometrySha256 = null,
        long? outputByteCount = null,
        string? outputSha256 = null,
        PrintableMeshTopologyReport? topologyValidation = null)
    {
        Request = request ?? throw new ArgumentNullException(nameof(request));
        ArgumentNullException.ThrowIfNull(issues);

        Outcome = outcome;
        Issues = issues.ToImmutableArray();
        VertexCount = vertexCount;
        TriangleCount = triangleCount;
        GeometrySha256 = geometrySha256;
        OutputByteCount = outputByteCount;
        OutputSha256 = outputSha256;
        TopologyValidation = topologyValidation;
    }

    public PreviewExportOutcome Outcome { get; }

    public PreviewExportRequest Request { get; }

    public ImmutableArray<PreviewExportIssue> Issues { get; }

    public int VertexCount { get; }

    public int TriangleCount { get; }

    public string? GeometrySha256 { get; }

    public long? OutputByteCount { get; }

    public string? OutputSha256 { get; }

    /// <summary>
    /// Closed/two-manifold evidence for validated beta solid formats. Legacy preview and
    /// wire-only formats intentionally leave this null.
    /// </summary>
    public PrintableMeshTopologyReport? TopologyValidation { get; }

    public GeometryFidelity Fidelity => Request.Fidelity;

    public ImmutableArray<PreviewOmittedOperation> OmittedOperations => Request.OmittedOperations;

    public ImmutableArray<CanonicalAppliedOperation> AppliedOperations => Request.AppliedOperations;

    public ImmutableArray<PreviewAppliedOperation> PreviewAppliedOperations =>
        Request.PreviewAppliedOperations;

    public int OperationAccountingCount => Request.OperationAccountingCount;

    public int RepresentedOperationCount => Request.RepresentedOperationCount;

    public bool IsDisplayApproximation => true;

    public bool ExcludesDisplayOverlays => true;

    public bool IsWireOnly => Request.Format == PreviewExportFormat.StepWireExperimental;

    public bool IsValidatedSolidMesh =>
        Request.Format is PreviewExportFormat.StlValidatedBeta or PreviewExportFormat.StepFacetedBeta;

    public string DisplayStatement => PreviewExportRequest.DisplayApproximationStatement;

    public string UnitsStatement => PreviewExportRequest.UnitsStatement;

    public bool Succeeded => Outcome == PreviewExportOutcome.Succeeded;
}
