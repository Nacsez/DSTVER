using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Core.Export;

public enum ExportFormat
{
    StlAscii,
    StlBinary,
    StepDeveloperExperimental
}

public enum ExportUnits
{
    Millimetres
}

public enum ExportMode
{
    CertifiedProduction,
    DeveloperReference
}

/// <summary>
/// Immutable user intent for one export. Manufacturing tolerances and display chord
/// tolerances remain separate through <see cref="GeometryToleranceContext"/>.
/// </summary>
public sealed class ExportRequest
{
    public ExportRequest(
        ExportFormat format,
        string destinationPath,
        ExportMode mode,
        GeometryToleranceContext? tolerances = null,
        ExportUnits units = ExportUnits.Millimetres)
    {
        if (!Enum.IsDefined(format))
        {
            throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown export format.");
        }

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown export mode.");
        }

        if (units != ExportUnits.Millimetres)
        {
            throw new ArgumentOutOfRangeException(
                nameof(units),
                units,
                "DSTVER export geometry is defined in millimetres.");
        }

        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            throw new ArgumentException("An export destination path is required.", nameof(destinationPath));
        }

        string canonicalDestination = Path.GetFullPath(destinationPath);
        if (string.IsNullOrWhiteSpace(Path.GetFileName(canonicalDestination)))
        {
            throw new ArgumentException("The export destination must identify a file.", nameof(destinationPath));
        }

        Format = format;
        DestinationPath = canonicalDestination;
        Mode = mode;
        Tolerances = tolerances ?? GeometryToleranceContext.ManufacturingDefault;
        Units = units;
    }

    public ExportFormat Format { get; }

    public string DestinationPath { get; }

    public ExportMode Mode { get; }

    public GeometryToleranceContext Tolerances { get; }

    public ExportUnits Units { get; }

    public bool RequestsCertifiedOutput => Mode == ExportMode.CertifiedProduction;
}

/// <summary>
/// Immutable geometry captured for export together with the identity of the exact source,
/// geometry algorithm, and normalized options that produced it.
/// </summary>
public sealed class ExportSnapshot
{
    public ExportSnapshot(
        CanonicalTopology topology,
        TopologyValidationReport topologyValidation,
        string sourceSha256,
        string geometrySha256,
        string geometryAlgorithmVersion,
        string geometryOptionsFingerprint)
    {
        Topology = topology ?? throw new ArgumentNullException(nameof(topology));
        TopologyValidation = topologyValidation ?? throw new ArgumentNullException(nameof(topologyValidation));
        SourceSha256 = ExportIdentityValidation.RequireSha256(sourceSha256, nameof(sourceSha256));
        GeometrySha256 = ExportIdentityValidation.RequireSha256(geometrySha256, nameof(geometrySha256));
        GeometryAlgorithmVersion = ExportIdentityValidation.RequireIdentityText(
            geometryAlgorithmVersion,
            nameof(geometryAlgorithmVersion));
        GeometryOptionsFingerprint = ExportIdentityValidation.RequireIdentityText(
            geometryOptionsFingerprint,
            nameof(geometryOptionsFingerprint));
    }

    public CanonicalTopology Topology { get; }

    public TopologyValidationReport TopologyValidation { get; }

    public string SourceSha256 { get; }

    public string GeometrySha256 { get; }

    public string GeometryAlgorithmVersion { get; }

    public string GeometryOptionsFingerprint { get; }
}

/// <summary>
/// Current application identity and safety evidence evaluated against an export snapshot.
/// Collections are copied so a preflight decision cannot observe later mutations.
/// </summary>
public sealed class ExportEvaluationContext
{
    public ExportEvaluationContext(
        string activeSourceSha256,
        string activeGeometrySha256,
        string activeGeometryAlgorithmVersion,
        string activeGeometryOptionsFingerprint,
        PartLifecycleStatus lifecycleStatus,
        IEnumerable<OperationAccountingRecord> operationAccounting)
    {
        ArgumentNullException.ThrowIfNull(operationAccounting);

        ActiveSourceSha256 = ExportIdentityValidation.RequireSha256(
            activeSourceSha256,
            nameof(activeSourceSha256));
        ActiveGeometrySha256 = ExportIdentityValidation.RequireSha256(
            activeGeometrySha256,
            nameof(activeGeometrySha256));
        ActiveGeometryAlgorithmVersion = ExportIdentityValidation.RequireIdentityText(
            activeGeometryAlgorithmVersion,
            nameof(activeGeometryAlgorithmVersion));
        ActiveGeometryOptionsFingerprint = ExportIdentityValidation.RequireIdentityText(
            activeGeometryOptionsFingerprint,
            nameof(activeGeometryOptionsFingerprint));
        LifecycleStatus = lifecycleStatus ?? throw new ArgumentNullException(nameof(lifecycleStatus));

        ImmutableArray<OperationAccountingRecord> accounting = operationAccounting.ToImmutableArray();
        if (accounting.Any(record => record is null))
        {
            throw new ArgumentException(
                "Operation accounting cannot contain null records.",
                nameof(operationAccounting));
        }

        OperationAccounting = accounting;
    }

    public string ActiveSourceSha256 { get; }

    public string ActiveGeometrySha256 { get; }

    public string ActiveGeometryAlgorithmVersion { get; }

    public string ActiveGeometryOptionsFingerprint { get; }

    public PartLifecycleStatus LifecycleStatus { get; }

    public ImmutableArray<OperationAccountingRecord> OperationAccounting { get; }
}

internal static class ExportIdentityValidation
{
    public static string RequireSha256(string? value, string parameterName)
    {
        if (value is not { Length: 64 } || !value.All(Uri.IsHexDigit))
        {
            throw new ArgumentException(
                "A 64-character SHA-256 hexadecimal value is required.",
                parameterName);
        }

        return value.ToLowerInvariant();
    }

    public static string RequireIdentityText(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A stable identity value is required.", parameterName);
        }

        return value.Trim();
    }
}
