using System.Collections.Immutable;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Export;

public static class CertifiedStlExportCodes
{
    public const string CertifiedModeRequired = "DSTV-STL-CERTIFIED-MODE-REQUIRED";
    public const string StlFormatRequired = "DSTV-STL-FORMAT-REQUIRED";
    public const string SerializationFailed = "DSTV-STL-SERIALIZATION-FAILED";
    public const string ReadBackFailed = "DSTV-STL-READBACK-FAILED";
    public const string AtomicCommitFailed = "DSTV-STL-ATOMIC-COMMIT-FAILED";
    public const string Cancelled = "DSTV-STL-CANCELLED";
    public const string TriangleCountMismatch = "DSTV-STL-TRIANGLE-COUNT-MISMATCH";
    public const string BoundsMismatch = "DSTV-STL-BOUNDS-MISMATCH";
    public const string DimensionsMismatch = "DSTV-STL-DIMENSIONS-MISMATCH";
    public const string SignedVolumeMismatch = "DSTV-STL-SIGNED-VOLUME-MISMATCH";
    public const string AbsoluteVolumeMismatch = "DSTV-STL-ABSOLUTE-VOLUME-MISMATCH";
    public const string InvalidStl = "DSTV-STL-INVALID-DATA";
}

public enum CertifiedStlProgressStage
{
    Preflight,
    Serialization,
    ReadBackValidation,
    AtomicCommit,
    Completed
}

public sealed record CertifiedStlExportProgress
{
    public CertifiedStlExportProgress(
        CertifiedStlProgressStage stage,
        long completedTriangles,
        long totalTriangles,
        string message)
    {
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "Unknown STL export progress stage.");
        }

        if (completedTriangles < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(completedTriangles));
        }

        if (totalTriangles < 0 || completedTriangles > totalTriangles)
        {
            throw new ArgumentOutOfRangeException(nameof(totalTriangles));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A progress message is required.", nameof(message));
        }

        Stage = stage;
        CompletedTriangles = completedTriangles;
        TotalTriangles = totalTriangles;
        Message = message.Trim();
    }

    public CertifiedStlProgressStage Stage { get; }

    public long CompletedTriangles { get; }

    public long TotalTriangles { get; }

    public string Message { get; }

    public double Fraction => TotalTriangles == 0 ? 0.0 : (double)CompletedTriangles / TotalTriangles;
}

public sealed record StlGeometryMetrics(
    long TriangleCount,
    AxisAlignedBounds3D? Bounds,
    double SignedVolumeCubicMillimetres,
    double AbsoluteVolumeCubicMillimetres);

public sealed record StlReadBackIssue(string Code, string Message);

/// <summary>Independent in-project read-back comparison for one serialized STL.</summary>
public sealed class StlReadBackValidationReport
{
    public const string ReaderIdentity = "DSTVER independent STL reader v1";

    internal StlReadBackValidationReport(
        ExportFormat format,
        StlGeometryMetrics expected,
        StlGeometryMetrics actual,
        double boundsToleranceMillimetres,
        double volumeToleranceCubicMillimetres,
        IEnumerable<StlReadBackIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(issues);

        ImmutableArray<StlReadBackIssue> copiedIssues = issues.ToImmutableArray();
        if (copiedIssues.Any(issue => issue is null))
        {
            throw new ArgumentException("Read-back issues cannot contain null values.", nameof(issues));
        }

        Format = format;
        Expected = expected;
        Actual = actual;
        BoundsToleranceMillimetres = boundsToleranceMillimetres;
        VolumeToleranceCubicMillimetres = volumeToleranceCubicMillimetres;
        Issues = copiedIssues;
    }

    public ExportFormat Format { get; }

    public StlGeometryMetrics Expected { get; }

    public StlGeometryMetrics Actual { get; }

    public double BoundsToleranceMillimetres { get; }

    public double VolumeToleranceCubicMillimetres { get; }

    public ImmutableArray<StlReadBackIssue> Issues { get; }

    public bool IsValid => Issues.IsEmpty;

    public string UnitsStatement => CertifiedStlExportReport.UnitsStatement;
}

public enum ThirdPartyStlValidationStatus
{
    PendingUnavailableOffline
}

/// <summary>
/// Complete certified-STL result. The external-reader state is intentionally explicit:
/// this build has no separately pinned third-party reader available offline.
/// </summary>
public sealed class CertifiedStlExportReport
{
    public const string UnitsStatement = "millimetres assumed";
    public const string ExternalValidationMessage =
        "Pending: a separately pinned third-party STL reader is unavailable in the offline build environment.";
    public const string FeatureDimensionValidationMessage =
        "Pending: internal read-back validates triangle count, bounds, overall dimensions, and signed/absolute volume; " +
        "individual manufacturing-feature dimensions are not yet independently measured from the STL.";

    public CertifiedStlExportReport(
        ExportReport pipelineReport,
        StlReadBackValidationReport? readBackValidation)
    {
        PipelineReport = pipelineReport ?? throw new ArgumentNullException(nameof(pipelineReport));
        ReadBackValidation = readBackValidation;
        ThirdPartyValidation = ThirdPartyStlValidationStatus.PendingUnavailableOffline;
        Metadata = ImmutableDictionary<string, string>.Empty
            .Add("units", UnitsStatement)
            .Add("internalReader", StlReadBackValidationReport.ReaderIdentity)
            .Add("thirdPartyValidation", ThirdPartyValidation.ToString())
            .Add("thirdPartyValidationMessage", ExternalValidationMessage)
            .Add("featureDimensionValidation", FeatureDimensionValidationMessage)
            .Add("releaseCertification", "blocked: third-party and per-feature validation gates remain pending");

        if (pipelineReport.Outcome == ExportOutcome.Succeeded && readBackValidation?.IsValid != true)
        {
            throw new ArgumentException(
                "A successful certified STL report requires passing internal read-back validation.",
                nameof(readBackValidation));
        }
    }

    /// <summary>
    /// Internal pipeline evidence. Its mode-level <see cref="ExportReport.IsCertifiedOutput"/>
    /// does not imply release certification; callers must use <see cref="IsReleaseCertified"/>.
    /// </summary>
    public ExportReport PipelineReport { get; }

    public StlReadBackValidationReport? ReadBackValidation { get; }

    public ThirdPartyStlValidationStatus ThirdPartyValidation { get; }

    public ImmutableDictionary<string, string> Metadata { get; }

    public ExportOutcome Outcome => PipelineReport.Outcome;

    public bool IsInternallyValidated => ReadBackValidation?.IsValid == true;

    public bool IsThirdPartyValidationComplete => false;

    /// <summary>
    /// Release certification remains false until separately pinned third-party read-back
    /// and independent per-feature dimension validation are available and passing.
    /// </summary>
    public bool IsReleaseCertified => false;

    public bool CertificationGatePassed => IsReleaseCertified;
}
