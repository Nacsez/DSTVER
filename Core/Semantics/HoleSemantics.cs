using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Semantics
{
    public enum HoleBottomCondition
    {
        ThroughExit,
        Flat,
        Conical,
        Unresolved
    }

    public abstract record HoleStage(double StartDepthMm, double? EndDepthMm);

    public sealed record CylindricalHoleStage(
        double StartDepthMm,
        double? EndDepthMm,
        double RadiusMm,
        HoleBottomCondition BottomCondition)
        : HoleStage(StartDepthMm, EndDepthMm);

    public sealed record ConicalHoleStage(
        double StartDepthMm,
        double TransitionDepthMm,
        double EntryRadiusMm,
        double ExitRadiusMm)
        : HoleStage(StartDepthMm, TransitionDepthMm);

    public sealed record SlotHoleStage(
        double StartDepthMm,
        double? EndDepthMm,
        double OverallLengthMm,
        double OverallWidthMm,
        double AngleDegrees,
        HoleBottomCondition BottomCondition)
        : HoleStage(StartDepthMm, EndDepthMm);

    public abstract record HoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        ImmutableArray<HoleStage> Stages);

    public sealed record ThroughHoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        double DiameterMm,
        ImmutableArray<HoleStage> Stages)
        : HoleFeature(FeatureId, Face, Center, SourceSpans, Stages);

    public sealed record BlindHoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        double DiameterMm,
        double DepthMm,
        HoleBottomCondition BottomCondition,
        ImmutableArray<HoleStage> Stages)
        : HoleFeature(FeatureId, Face, Center, SourceSpans, Stages);

    public sealed record SlotHoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        double OverallLengthMm,
        double OverallWidthMm,
        double AngleDegrees,
        double? DepthMm,
        ImmutableArray<HoleStage> Stages)
        : HoleFeature(FeatureId, Face, Center, SourceSpans, Stages);

    public sealed record CountersinkHoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        double EntryDiameterMm,
        double CoreDiameterMm,
        double ShoulderDepthMm,
        double IncludedAngleDegrees,
        ImmutableArray<HoleStage> Stages)
        : HoleFeature(FeatureId, Face, Center, SourceSpans, Stages);

    public sealed record CounterboreHoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        double EntryDiameterMm,
        double CoreDiameterMm,
        double ShoulderDepthMm,
        ImmutableArray<HoleStage> Stages)
        : HoleFeature(FeatureId, Face, Center, SourceSpans, Stages);

    public sealed record CompoundHoleFeature(
        string FeatureId,
        DstvFace Face,
        LocalPoint2 Center,
        ImmutableArray<SourceSpan> SourceSpans,
        ImmutableArray<HoleStage> Stages,
        string CompoundKind)
        : HoleFeature(FeatureId, Face, Center, SourceSpans, Stages);

    /// <summary>
    /// Normalized BO input retained before deterministic grouping. All raw lexemes remain available
    /// through SourceRow, including qualifiers and producer-specific fields.
    /// </summary>
    public sealed record BoHoleCandidate(
        string FeatureId,
        DstvSourceRow SourceRow,
        DstvFace Face,
        LocalPoint2 Center,
        double DiameterMm,
        double DepthMm,
        string? CoordinateQualifier,
        string? FabricationCode,
        double? SlotLengthMm,
        double? SlotWidthMm,
        double? AngleDegrees);

    public sealed record CompoundHoleGroupingResult(
        ImmutableArray<HoleFeature> Features,
        ImmutableArray<Diagnostic> Diagnostics);
}
