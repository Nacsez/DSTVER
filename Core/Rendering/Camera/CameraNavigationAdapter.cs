using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

[Flags]
public enum CameraInvalidationScope
{
    None = 0,
    Viewport = 1,
    Geometry = 2
}

public sealed record CameraNavigationUpdate(
    CameraState State,
    CameraInvalidationScope InvalidationScope)
{
    public bool RequiresGeometryRebuild =>
        (InvalidationScope & CameraInvalidationScope.Geometry) != 0;
}

/// <summary>
/// Converts navigation input into immutable camera transitions. Every transition
/// is viewport-only; geometry generation remains a separate application concern.
/// </summary>
public sealed class CameraNavigationAdapter
{
    public const double DefaultOrbitDegreesPerPixel = 0.5d;
    public const double MaximumPitchDegrees = 89d;

    private readonly CameraController controller;

    public CameraNavigationAdapter(CameraController controller)
    {
        this.controller = controller ?? throw new ArgumentNullException(nameof(controller));
    }

    public CameraNavigationUpdate Orbit(
        CameraState state,
        Vector2 pixelDelta,
        double degreesPerPixel = DefaultOrbitDegreesPerPixel)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!float.IsFinite(pixelDelta.X) || !float.IsFinite(pixelDelta.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(pixelDelta), "Orbit delta must be finite.");
        }

        if (!double.IsFinite(degreesPerPixel) || degreesPerPixel <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(degreesPerPixel),
                "Orbit sensitivity must be finite and positive.");
        }

        if (pixelDelta == Vector2.Zero)
        {
            return ViewportOnly(state);
        }

        Vector3 eyeDirection = -state.Orientation.Forward;
        double yaw = Math.Atan2(eyeDirection.X, eyeDirection.Z);
        double pitch = Math.Asin(Math.Clamp(eyeDirection.Y, -1f, 1f));
        double radiansPerPixel = Math.PI / 180d * degreesPerPixel;
        yaw += pixelDelta.X * radiansPerPixel;
        pitch -= pixelDelta.Y * radiansPerPixel;
        double maximumPitch = Math.PI / 180d * MaximumPitchDegrees;
        pitch = Math.Clamp(pitch, -maximumPitch, maximumPitch);

        double cosPitch = Math.Cos(pitch);
        var updatedEyeDirection = Vector3.Normalize(new Vector3(
            (float)(cosPitch * Math.Sin(yaw)),
            (float)Math.Sin(pitch),
            (float)(cosPitch * Math.Cos(yaw))));
        CameraOrientation orientation = CameraOrientation.LookToward(
            -updatedEyeDirection,
            Vector3.UnitY);

        return ViewportOnly(
            controller.OrientPreservingTargetAndDistance(state, orientation));
    }

    public CameraNavigationUpdate Zoom(
        CameraState state,
        double wheelDelta,
        bool reverseDirection)
    {
        double effectiveDelta = reverseDirection ? -wheelDelta : wheelDelta;
        return ViewportOnly(controller.Zoom(state, effectiveDelta));
    }

    public CameraNavigationUpdate Pan(
        CameraState state,
        Vector2 pixelDelta,
        double viewportHeightPixels) =>
        ViewportOnly(controller.PanByPixels(state, pixelDelta, viewportHeightPixels));

    public CameraNavigationUpdate ResetAndFit(CameraState state) =>
        ViewportOnly(controller.ResetAndFit(state));

    public CameraNavigationUpdate SnapCanonical(
        CameraState state,
        CanonicalCameraView view) =>
        ViewportOnly(controller.OrientPreservingTargetAndDistance(state, view));

    public CameraNavigationUpdate Resize(CameraState state, double aspectRatio) =>
        ViewportOnly(controller.ResizeViewport(state, aspectRatio));

    private static CameraNavigationUpdate ViewportOnly(CameraState state) =>
        new(state, CameraInvalidationScope.Viewport);
}
