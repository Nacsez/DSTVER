using System.Numerics;

namespace DSTVER.Core.Geometry;

/// <summary>
/// Keeps stroke text readable from the material side selected by a DSTV face or reference plane.
/// The insertion frame remains unchanged; only the glyph's advance coordinate is reflected inside
/// its existing extent when the source frame is left-handed relative to the outward surface normal.
/// </summary>
internal static class TextMarkingOrientation
{
    private const float DegenerateTolerance = 1e-6f;

    public static bool RequiresAdvanceReflection(
        Vector3 advanceAxis,
        Vector3 upAxis,
        Vector3 outwardNormal)
    {
        Vector3 frameNormal = Vector3.Cross(advanceAxis, upAxis);
        if (!IsFinite(frameNormal) ||
            !IsFinite(outwardNormal) ||
            frameNormal.LengthSquared() <= DegenerateTolerance ||
            outwardNormal.LengthSquared() <= DegenerateTolerance)
        {
            throw new ArgumentException(
                "Text-marking orientation requires finite, non-degenerate frame axes and a surface normal.");
        }

        return Vector3.Dot(frameNormal, outwardNormal) < 0f;
    }

    public static float PlaceAdvanceCoordinate(
        float normalizedCoordinate,
        float normalizedExtent,
        bool reflectAdvance)
    {
        if (!float.IsFinite(normalizedCoordinate) ||
            !float.IsFinite(normalizedExtent) ||
            normalizedExtent < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(normalizedCoordinate),
                "Text-marking advance coordinates and extents must be finite and non-negative.");
        }

        return reflectAdvance
            ? normalizedExtent - normalizedCoordinate
            : normalizedCoordinate;
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) &&
        float.IsFinite(value.Y) &&
        float.IsFinite(value.Z);
}
