namespace DSTVER.Core.Export;

/// <summary>Stable machine-readable reasons emitted by export preflight.</summary>
public static class ExportBlockCodes
{
    public const string CertifiedStepForbidden = "DSTV-EXPORT-STEP-EXPERIMENTAL";
    public const string SourceSnapshotStale = "DSTV-EXPORT-SOURCE-STALE";
    public const string LifecycleSourceMismatch = "DSTV-EXPORT-LIFECYCLE-STALE";
    public const string GeometrySnapshotStale = "DSTV-EXPORT-GEOMETRY-STALE";
    public const string GeometryAlgorithmMismatch = "DSTV-EXPORT-ALGORITHM-STALE";
    public const string GeometryOptionsMismatch = "DSTV-EXPORT-OPTIONS-STALE";
    public const string SemanticIncomplete = "DSTV-EXPORT-SEMANTICS-INCOMPLETE";
    public const string SemanticInvalid = "DSTV-EXPORT-SEMANTICS-INVALID";
    public const string GeometryApproximate = "DSTV-EXPORT-GEOMETRY-PREVIEW";
    public const string GeometryUnsupported = "DSTV-EXPORT-GEOMETRY-UNSUPPORTED";
    public const string GeometryFailed = "DSTV-EXPORT-GEOMETRY-FAILED";
    public const string LifecycleBlocked = "DSTV-EXPORT-LIFECYCLE-BLOCKED";
    public const string EmptyGeometry = "DSTV-EXPORT-GEOMETRY-EMPTY";
    public const string InvalidTopology = "DSTV-EXPORT-TOPOLOGY-INVALID";
    public const string ToleranceMismatch = "DSTV-EXPORT-TOLERANCE-MISMATCH";
    public const string OperationUnaccounted = "DSTV-EXPORT-OPERATION-UNACCOUNTED";
    public const string OperationBlocked = "DSTV-EXPORT-OPERATION-BLOCKED";
    public const string OperationDuplicate = "DSTV-EXPORT-OPERATION-DUPLICATE";
}
