using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// Bounds-derived camera distance limits.
/// </summary>
public readonly record struct CameraDistanceLimits(double Minimum, double Maximum)
{
    public bool IsValid =>
        double.IsFinite(Minimum) &&
        double.IsFinite(Maximum) &&
        Minimum > 0d &&
        Maximum >= Minimum;
}

/// <summary>
/// Perspective projection parameters attached to a camera state.
/// </summary>
public readonly record struct CameraProjection(
    double VerticalFieldOfViewRadians,
    double AspectRatio,
    double NearPlane,
    double FarPlane)
{
    public double HorizontalFieldOfViewRadians =>
        2d * Math.Atan(Math.Tan(VerticalFieldOfViewRadians * 0.5d) * AspectRatio);

    public bool IsValid =>
        double.IsFinite(VerticalFieldOfViewRadians) &&
        VerticalFieldOfViewRadians > 0d &&
        VerticalFieldOfViewRadians < Math.PI &&
        double.IsFinite(AspectRatio) &&
        AspectRatio > 0d &&
        AspectRatio <= float.MaxValue &&
        double.IsFinite(NearPlane) &&
        NearPlane > 0d &&
        double.IsFinite(FarPlane) &&
        FarPlane > NearPlane &&
        FarPlane <= float.MaxValue;

    public Matrix4x4 CreateMatrix()
    {
        if (!IsValid)
        {
            throw new InvalidOperationException("Cannot create a matrix from invalid projection parameters.");
        }

        return Matrix4x4.CreatePerspectiveFieldOfView(
            (float)VerticalFieldOfViewRadians,
            (float)AspectRatio,
            (float)NearPlane,
            (float)FarPlane);
    }
}

/// <summary>
/// Immutable camera state. Use <see cref="CameraController"/> for every state
/// transition so distance limits and clip planes remain coherent.
/// </summary>
public sealed class CameraState
{
    internal CameraState(
        SceneBounds sceneBounds,
        Vector3 targetWorld,
        CameraOrientation orientation,
        double distance,
        CameraDistanceLimits distanceLimits,
        CameraProjection projection)
    {
        if (!sceneBounds.IsValid)
        {
            throw new ArgumentException("Camera scene bounds must be valid.", nameof(sceneBounds));
        }

        if (!SceneBounds.IsFinite(targetWorld))
        {
            throw new ArgumentOutOfRangeException(nameof(targetWorld), "Camera target must be finite.");
        }

        ArgumentNullException.ThrowIfNull(orientation);

        if (!double.IsFinite(distance) || distance <= 0d || distance > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(distance), "Camera distance must be finite, positive, and representable.");
        }

        if (!distanceLimits.IsValid || distance < distanceLimits.Minimum || distance > distanceLimits.Maximum)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceLimits), "Camera distance must lie within valid bounds-derived limits.");
        }

        if (!projection.IsValid)
        {
            throw new ArgumentException("Camera projection must be valid.", nameof(projection));
        }

        SceneBounds = sceneBounds;
        TargetWorld = targetWorld;
        Orientation = orientation;
        Distance = distance;
        DistanceLimits = distanceLimits;
        Projection = projection;
    }

    public SceneBounds SceneBounds { get; }

    public Vector3 TargetWorld { get; }

    public CameraOrientation Orientation { get; }

    public double Distance { get; }

    public CameraDistanceLimits DistanceLimits { get; }

    public CameraProjection Projection { get; }

    public Vector3 Position =>
        TargetWorld - (Orientation.Forward * checked((float)Distance));

    public Matrix4x4 CreateViewMatrix() =>
        Matrix4x4.CreateLookAt(Position, TargetWorld, Orientation.Up);

    public Matrix4x4 CreateProjectionMatrix() => Projection.CreateMatrix();
}
