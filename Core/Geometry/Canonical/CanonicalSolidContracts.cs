using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Topology;
using DSTVER.Core.Parsing;
using DSTVER.Core.Semantics;

namespace DSTVER.Core.Geometry.Canonical;

public interface ICanonicalSolidEngine
{
    string AlgorithmVersion { get; }

    CanonicalSolidBuildResult Build(DstvParseResult parseResult, CanonicalBuildOptions? options = null);
}

public sealed class CanonicalBuildOptions
{
    public CanonicalBuildOptions(
        GeometryToleranceContext? tolerances = null,
        int minimumCurveSegments = 24)
    {
        if (minimumCurveSegments is
            < GeometryTessellationLimits.MinimumSegmentsPerCurve or
            > GeometryTessellationLimits.MaximumSegmentsPerCurve)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumCurveSegments),
                $"Curve segment count must be between " +
                $"{GeometryTessellationLimits.MinimumSegmentsPerCurve} and " +
                $"{GeometryTessellationLimits.MaximumSegmentsPerCurve}.");
        }

        Tolerances = tolerances ?? GeometryToleranceContext.ManufacturingDefault;
        MinimumCurveSegments = minimumCurveSegments;
    }

    public GeometryToleranceContext Tolerances { get; }

    public int MinimumCurveSegments { get; }
}

public enum CanonicalSemanticEdgeCategory
{
    ProfileBoundary,
    MachiningBoundary,
    PreparationBoundary
}

public abstract record CanonicalCurve3D;

public sealed record CanonicalLine3D(Point3D Start, Point3D End) : CanonicalCurve3D;

/// <summary>
/// A manufacturing edge remains stable independently of display tessellation. The topology edge
/// identifies its current canonical realization; SemanticEdgeId and analytic curve carry identity.
/// </summary>
public sealed record CanonicalSemanticEdge(
    string SemanticEdgeId,
    EdgeId TopologyEdgeId,
    string FeatureId,
    ImmutableArray<SourceSpan> SourceSpans,
    CanonicalSemanticEdgeCategory Category,
    CanonicalCurve3D Curve,
    TopologyProvenance Provenance);

public sealed class CanonicalSolidBuildResult
{
    public CanonicalSolidBuildResult(
        CanonicalGeometryIdentity identity,
        CanonicalTopology? topology,
        TopologyValidationReport? validation,
        IEnumerable<FaceFrame> faceFrames,
        IEnumerable<CanonicalSemanticEdge> semanticEdges,
        IEnumerable<OperationAccountingRecord> operationAccounting,
        IEnumerable<Diagnostic> diagnostics,
        PartLifecycleStatus lifecycleStatus)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(faceFrames);
        ArgumentNullException.ThrowIfNull(semanticEdges);
        ArgumentNullException.ThrowIfNull(operationAccounting);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(lifecycleStatus);

        Identity = identity;
        Topology = topology;
        Validation = validation;
        FaceFrames = faceFrames.ToImmutableArray();
        SemanticEdges = semanticEdges.ToImmutableArray();
        OperationAccounting = operationAccounting.ToImmutableArray();
        Diagnostics = diagnostics.ToImmutableArray();
        LifecycleStatus = lifecycleStatus;

        if ((Topology is null) != (Validation is null))
        {
            throw new ArgumentException("Topology and validation evidence must be present or absent together.");
        }

        if (Topology is null && Identity.GeometrySha256 is not null)
        {
            throw new ArgumentException("A failed identity cannot carry a geometry hash without topology.");
        }

        if (Topology is not null && Identity.GeometrySha256 is null)
        {
            throw new ArgumentException("Canonical topology requires a deterministic geometry hash.");
        }
    }

    public CanonicalGeometryIdentity Identity { get; }

    public CanonicalTopology? Topology { get; }

    public TopologyValidationReport? Validation { get; }

    public ImmutableArray<FaceFrame> FaceFrames { get; }

    public ImmutableArray<CanonicalSemanticEdge> SemanticEdges { get; }

    public ImmutableArray<OperationAccountingRecord> OperationAccounting { get; }

    public ImmutableArray<Diagnostic> Diagnostics { get; }

    public PartLifecycleStatus LifecycleStatus { get; }

    public GeometryFidelity Fidelity => LifecycleStatus.GeometryFidelity;

    public ExportEligibility ExportEligibility => LifecycleStatus.ExportEligibility;

    public bool IsExactValidated =>
        Fidelity == GeometryFidelity.ExactValidated &&
        Validation?.IsValid == true &&
        ExportEligibility.IsEligible;
}
