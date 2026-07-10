using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Semantics
{
    public enum ContourBoundaryKind
    {
        Outer,
        Inner,
        Marking,
        Unknown
    }

    public enum ContourEdgeIntent
    {
        LineToNext,
        ArcToNext,
        Unresolved
    }

    public sealed record EdgePreparationSource(
        double SignedPhiDegrees,
        double DepthMm,
        string RawPhi,
        string RawDepth);

    /// <summary>
    /// Lossless typed contour source record. Edge intent and signed preparation fields are retained,
    /// while unresolved normative topology remains explicitly blocking in ManufacturingPart.Diagnostics.
    /// </summary>
    public sealed record ContourSourceFeature(
        string FeatureId,
        string BlockCode,
        ContourBoundaryKind BoundaryKind,
        DstvFace Face,
        LocalPoint2 Point,
        double SignedRadiusMm,
        ContourEdgeIntent EdgeIntent,
        EdgePreparationSource? PrimaryPreparation,
        EdgePreparationSource? SecondaryPreparation,
        DstvSourceRow SourceRow);

    public sealed record DstvNotchInformation(
        string BlockCode,
        string Marker,
        DstvSourceRow SourceRow);

    public sealed record UnresolvedSemanticOperation(
        string FeatureId,
        string SemanticKind,
        DstvSourceRow SourceRow,
        Diagnostic Diagnostic);

    public sealed record ManufacturingPart(
        string SourceSha256,
        ImmutableArray<FaceFrame> FaceFrames,
        ImmutableArray<HoleFeature> HoleFeatures,
        ImmutableArray<ContourSourceFeature> Contours,
        ImmutableArray<DstvNotchInformation> NotchInformation,
        ImmutableArray<UnresolvedSemanticOperation> UnresolvedOperations,
        ImmutableArray<Diagnostic> Diagnostics,
        SemanticCompleteness Completeness);
}
