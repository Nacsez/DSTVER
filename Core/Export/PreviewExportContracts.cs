using System.Collections.Immutable;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Export;

/// <summary>
/// Explicitly non-certified output formats derived from the mutable display-mesh boundary.
/// These values must never be presented as manufacturing or canonical CAD output.
/// </summary>
public enum PreviewExportFormat
{
    StlAsciiPreview,
    StepWireExperimental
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
/// Immutable request for an explicitly approximate display-mesh export. It intentionally
/// does not implement or reuse the certified <see cref="ExportSnapshot"/> contract.
/// </summary>
public sealed class PreviewExportRequest
{
    public const string NotForManufacturingStatement =
        "APPROXIMATE PREVIEW - NOT FOR MANUFACTURING";

    public const string UnitsStatement = "millimetres assumed";

    public const string OverlayStatement =
        "Display line overlays are excluded from STL and experimental wire STEP output.";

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
        OmittedOperations = copiedAccounting
            .Where(operation => operation.BlocksCertification)
            .OrderBy(operation => operation.SourceSpans[0].StartLine)
            .ThenBy(operation => operation.SourceFeatureId, StringComparer.Ordinal)
            .Select(PreviewOmittedOperation.FromAccounting)
            .ToImmutableArray();
    }

    public PreviewExportFormat Format { get; }

    public string DestinationPath { get; }

    public string SourceSha256 { get; }

    public GeometryFidelity Fidelity { get; }

    public SemanticCompleteness SemanticCompleteness { get; }

    public string ModelName { get; }

    public ImmutableArray<PreviewOmittedOperation> OmittedOperations { get; }
}

/// <summary>
/// Machine-readable result for an explicitly non-manufacturing preview export.
/// Successful output is bound to the immutable display-mesh snapshot and written bytes.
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
        string? outputSha256 = null)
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
    }

    public PreviewExportOutcome Outcome { get; }

    public PreviewExportRequest Request { get; }

    public ImmutableArray<PreviewExportIssue> Issues { get; }

    public int VertexCount { get; }

    public int TriangleCount { get; }

    public string? GeometrySha256 { get; }

    public long? OutputByteCount { get; }

    public string? OutputSha256 { get; }

    public GeometryFidelity Fidelity => Request.Fidelity;

    public ImmutableArray<PreviewOmittedOperation> OmittedOperations => Request.OmittedOperations;

    public bool IsNotForManufacturing => true;

    public bool ExcludesDisplayOverlays => true;

    public bool IsWireOnly => Request.Format == PreviewExportFormat.StepWireExperimental;

    public string SafetyStatement => PreviewExportRequest.NotForManufacturingStatement;

    public string UnitsStatement => PreviewExportRequest.UnitsStatement;

    public bool Succeeded => Outcome == PreviewExportOutcome.Succeeded;
}
