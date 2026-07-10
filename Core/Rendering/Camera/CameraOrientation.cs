using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// Exact named camera directions. Front places the eye on +Z, Right places it
/// on +X, and Top places it on +Y.
/// </summary>
public enum CanonicalCameraView
{
    Front,
    Back,
    Left,
    Right,
    Top,
    Bottom
}

/// <summary>
/// Immutable camera rotation. Local camera axes are +X right, +Y up, and -Z
/// forward. All construction paths normalize and validate the quaternion.
/// </summary>
public sealed class CameraOrientation : IEquatable<CameraOrientation>
{
    private const float DirectionEpsilonSquared = 1e-12f;

    private CameraOrientation(Quaternion rotation)
    {
        Rotation = rotation;
    }

    public Quaternion Rotation { get; }

    public Vector3 Forward => NormalizeTransformedAxis(-Vector3.UnitZ);

    public Vector3 Right => NormalizeTransformedAxis(Vector3.UnitX);

    public Vector3 Up => NormalizeTransformedAxis(Vector3.UnitY);

    public static CameraOrientation FromQuaternion(Quaternion rotation)
    {
        if (!IsFinite(rotation) || rotation.LengthSquared() <= DirectionEpsilonSquared)
        {
            throw new ArgumentOutOfRangeException(nameof(rotation), "Camera rotation must be finite and nonzero.");
        }

        return new CameraOrientation(Canonicalize(Quaternion.Normalize(rotation)));
    }

    public static CameraOrientation LookToward(Vector3 forward, Vector3 upHint)
    {
        if (!SceneBounds.IsFinite(forward) || forward.LengthSquared() <= DirectionEpsilonSquared)
        {
            throw new ArgumentOutOfRangeException(nameof(forward), "Camera forward direction must be finite and nonzero.");
        }

        if (!SceneBounds.IsFinite(upHint) || upHint.LengthSquared() <= DirectionEpsilonSquared)
        {
            throw new ArgumentOutOfRangeException(nameof(upHint), "Camera up hint must be finite and nonzero.");
        }

        Vector3 normalizedForward = Vector3.Normalize(forward);
        Vector3 normalizedUpHint = Vector3.Normalize(upHint);
        Vector3 right = Vector3.Cross(normalizedForward, normalizedUpHint);

        if (right.LengthSquared() <= DirectionEpsilonSquared)
        {
            normalizedUpHint = SelectPoleSafeUp(normalizedForward);
            right = Vector3.Cross(normalizedForward, normalizedUpHint);
        }

        right = Vector3.Normalize(right);
        Vector3 up = Vector3.Normalize(Vector3.Cross(right, normalizedForward));
        Vector3 backward = -normalizedForward;

        Matrix4x4 basis = new(
            right.X, right.Y, right.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            backward.X, backward.Y, backward.Z, 0f,
            0f, 0f, 0f, 1f);

        return FromQuaternion(Quaternion.CreateFromRotationMatrix(basis));
    }

    public static CameraOrientation ForCanonicalView(CanonicalCameraView view) => view switch
    {
        CanonicalCameraView.Front => LookToward(-Vector3.UnitZ, Vector3.UnitY),
        CanonicalCameraView.Back => LookToward(Vector3.UnitZ, Vector3.UnitY),
        CanonicalCameraView.Left => LookToward(Vector3.UnitX, Vector3.UnitY),
        CanonicalCameraView.Right => LookToward(-Vector3.UnitX, Vector3.UnitY),
        CanonicalCameraView.Top => LookToward(-Vector3.UnitY, -Vector3.UnitZ),
        CanonicalCameraView.Bottom => LookToward(Vector3.UnitY, Vector3.UnitZ),
        _ => throw new ArgumentOutOfRangeException(nameof(view), view, "Unknown canonical camera view.")
    };

    public bool TryGetCanonicalView(double angularToleranceRadians, out CanonicalCameraView view)
    {
        if (!double.IsFinite(angularToleranceRadians) || angularToleranceRadians < 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(angularToleranceRadians),
                "Angular tolerance must be finite and nonnegative.");
        }

        foreach (CanonicalCameraView candidate in Enum.GetValues<CanonicalCameraView>())
        {
            CameraOrientation canonical = ForCanonicalView(candidate);
            if (AngleBetween(Forward, canonical.Forward) <= angularToleranceRadians &&
                AngleBetween(Up, canonical.Up) <= angularToleranceRadians)
            {
                view = candidate;
                return true;
            }
        }

        view = default;
        return false;
    }

    public bool Equals(CameraOrientation? other) =>
        other is not null && Rotation.Equals(other.Rotation);

    public override bool Equals(object? obj) => Equals(obj as CameraOrientation);

    public override int GetHashCode() => Rotation.GetHashCode();

    private Vector3 NormalizeTransformedAxis(Vector3 axis) =>
        Vector3.Normalize(Vector3.Transform(axis, Rotation));

    private static Vector3 SelectPoleSafeUp(Vector3 forward)
    {
        Vector3[] candidates = [Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX];
        return candidates.MinBy(candidate => Math.Abs(Vector3.Dot(forward, candidate)));
    }

    private static double AngleBetween(Vector3 left, Vector3 right)
    {
        double cosine = Math.Clamp(Vector3.Dot(left, right), -1f, 1f);
        return Math.Acos(cosine);
    }

    private static bool IsFinite(Quaternion value) =>
        float.IsFinite(value.X) &&
        float.IsFinite(value.Y) &&
        float.IsFinite(value.Z) &&
        float.IsFinite(value.W);

    private static Quaternion Canonicalize(Quaternion value)
    {
        bool negate = value.W < 0f ||
            (value.W == 0f && value.Z < 0f) ||
            (value.W == 0f && value.Z == 0f && value.Y < 0f) ||
            (value.W == 0f && value.Z == 0f && value.Y == 0f && value.X < 0f);
        return negate
            ? new Quaternion(-value.X, -value.Y, -value.Z, -value.W)
            : value;
    }
}
