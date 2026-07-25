namespace DSTVER.Core.Geometry;

/// <summary>
/// Shared defensive bounds for polygonal curve tessellation. The upper bound matches the
/// canonical solid contract so settings, preview geometry, cache identity, and canonical
/// geometry cannot interpret the same configured value differently.
/// </summary>
public static class GeometryTessellationLimits
{
    public const int MinimumSegmentsPerCurve = 8;
    public const int MaximumSegmentsPerCurve = 4_096;

    public static int ClampSegmentsPerCurve(int requestedSegments) =>
        Math.Clamp(
            requestedSegments,
            MinimumSegmentsPerCurve,
            MaximumSegmentsPerCurve);
}
