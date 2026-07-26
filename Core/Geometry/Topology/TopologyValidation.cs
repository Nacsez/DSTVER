using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace DSTVER.Core.Geometry.Topology;

public enum TopologyValidationSeverity
{
    Information,
    Warning,
    Error
}

/// <summary>Stable machine-readable codes emitted by <see cref="TopologyValidator"/>.</summary>
public static class TopologyValidationCodes
{
    public const string EmptyTopology = "TOP001";
    public const string NonFiniteCoordinate = "TOP002";
    public const string InvalidReference = "TOP003";
    public const string DegenerateEdge = "TOP004";
    public const string DegenerateLoop = "TOP005";
    public const string DegenerateFacet = "TOP006";
    public const string DuplicateFacet = "TOP007";
    public const string NonManifoldEdge = "TOP008";
    public const string InconsistentWinding = "TOP009";
    public const string DisconnectedShell = "TOP010";
    public const string InvalidOwnership = "TOP011";
    public const string NonPositiveSignedVolume = "TOP012";
}

/// <summary>A source-aware, stable validation finding.</summary>
public sealed record TopologyValidationIssue(
    string Code,
    TopologyValidationSeverity Severity,
    string Message,
    TopologyElementReference? Element = null,
    TopologyProvenance? Provenance = null);

/// <summary>Immutable result of one canonical-topology validation pass.</summary>
public sealed class TopologyValidationReport
{
    private readonly ReadOnlyCollection<TopologyValidationIssue> issues;

    internal TopologyValidationReport(
        IEnumerable<TopologyValidationIssue> issues,
        GeometryToleranceContext tolerances,
        AxisAlignedBounds3D? bounds,
        double signedVolumeCubicMillimetres,
        int connectedComponentCount)
    {
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(tolerances);

        this.issues = Array.AsReadOnly(issues.ToArray());
        Tolerances = tolerances;
        Bounds = bounds;
        SignedVolumeCubicMillimetres = signedVolumeCubicMillimetres;
        ConnectedComponentCount = connectedComponentCount;
    }

    public IReadOnlyList<TopologyValidationIssue> Issues => issues;

    public GeometryToleranceContext Tolerances { get; }

    public AxisAlignedBounds3D? Bounds { get; }

    public double SignedVolumeCubicMillimetres { get; }

    public int ConnectedComponentCount { get; }

    public bool IsValid => issues.All(issue => issue.Severity != TopologyValidationSeverity.Error);
}
