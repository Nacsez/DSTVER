using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// Finite axis-aligned bounds for the scene geometry used by camera calculations.
/// The radius is never zero so that degenerate point/line previews still have a
/// usable navigation scale.
/// </summary>
public readonly record struct SceneBounds
{
    public const double DefaultMinimumRadius = 1e-3;

    private SceneBounds(Vector3 min, Vector3 max, Vector3 center, Vector3 halfExtents, double radius)
    {
        Min = min;
        Max = max;
        Center = center;
        HalfExtents = halfExtents;
        Radius = radius;
    }

    public Vector3 Min { get; }

    public Vector3 Max { get; }

    public Vector3 Center { get; }

    public Vector3 HalfExtents { get; }

    public double Radius { get; }

    public bool IsValid =>
        IsFinite(Min) &&
        IsFinite(Max) &&
        IsFinite(Center) &&
        IsFinite(HalfExtents) &&
        double.IsFinite(Radius) &&
        Radius > 0d &&
        Min.X <= Max.X &&
        Min.Y <= Max.Y &&
        Min.Z <= Max.Z;

    public static SceneBounds Create(
        Vector3 min,
        Vector3 max,
        double minimumRadius = DefaultMinimumRadius)
    {
        if (!IsFinite(min))
        {
            throw new ArgumentOutOfRangeException(nameof(min), "Scene bounds minimum must be finite.");
        }

        if (!IsFinite(max))
        {
            throw new ArgumentOutOfRangeException(nameof(max), "Scene bounds maximum must be finite.");
        }

        if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
        {
            throw new ArgumentException("Scene bounds minimum cannot exceed maximum on any axis.", nameof(min));
        }

        if (!double.IsFinite(minimumRadius) || minimumRadius <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumRadius),
                "The degenerate-bounds fallback radius must be finite and positive.");
        }

        Vector3 center = (min * 0.5f) + (max * 0.5f);
        Vector3 halfExtents = (max * 0.5f) - (min * 0.5f);
        if (!IsFinite(center) || !IsFinite(halfExtents))
        {
            throw new ArgumentOutOfRangeException(
                nameof(max),
                "Scene bounds are too large to produce finite single-precision center and extents.");
        }
        double geometricRadius = Math.Sqrt(
            ((double)halfExtents.X * halfExtents.X) +
            ((double)halfExtents.Y * halfExtents.Y) +
            ((double)halfExtents.Z * halfExtents.Z));

        return new SceneBounds(
            min,
            max,
            center,
            halfExtents,
            Math.Max(geometricRadius, minimumRadius));
    }

    public static SceneBounds FromPoints(
        IEnumerable<Vector3> points,
        double minimumRadius = DefaultMinimumRadius)
    {
        ArgumentNullException.ThrowIfNull(points);

        using IEnumerator<Vector3> enumerator = points.GetEnumerator();
        if (!enumerator.MoveNext())
        {
            throw new ArgumentException("At least one scene point is required.", nameof(points));
        }

        Vector3 first = enumerator.Current;
        if (!IsFinite(first))
        {
            throw new ArgumentException("Scene points must all be finite.", nameof(points));
        }

        Vector3 min = first;
        Vector3 max = first;
        while (enumerator.MoveNext())
        {
            Vector3 point = enumerator.Current;
            if (!IsFinite(point))
            {
                throw new ArgumentException("Scene points must all be finite.", nameof(points));
            }

            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }

        return Create(min, max, minimumRadius);
    }

    public IReadOnlyList<Vector3> GetCorners()
    {
        return
        [
            new Vector3(Min.X, Min.Y, Min.Z),
            new Vector3(Max.X, Min.Y, Min.Z),
            new Vector3(Min.X, Max.Y, Min.Z),
            new Vector3(Max.X, Max.Y, Min.Z),
            new Vector3(Min.X, Min.Y, Max.Z),
            new Vector3(Max.X, Min.Y, Max.Z),
            new Vector3(Min.X, Max.Y, Max.Z),
            new Vector3(Max.X, Max.Y, Max.Z)
        ];
    }

    internal static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) &&
        float.IsFinite(value.Y) &&
        float.IsFinite(value.Z);
}
