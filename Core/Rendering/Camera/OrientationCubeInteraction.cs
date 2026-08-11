using System.Numerics;
using DSTVER.Core.Rendering;

namespace DSTVER.Core.Rendering.Camera;

public readonly record struct OrientationCubePointerPress(
    CanonicalCameraView Target,
    Vector2 DevicePoint);

public readonly record struct OrientationCubePointerMove(
    bool PromoteToOrbit,
    Vector2 OrbitDeviceDelta);

/// <summary>
/// Shared dynamic viewport layout, orientation-aware picking, and DPI-aware click
/// completion for the orientation cube. Coordinates use a top-left device origin.
/// </summary>
public static class OrientationCubeInteraction
{
    public const float CubeScale = 0.8f;
    public const float CubeCameraDistance = 2f;
    public const double CubeVerticalFieldOfViewRadians = Math.PI / 4d;

    public static DevicePixelRect CalculateViewport(
        int controlWidth,
        int controlHeight,
        int sizeLevel = OrientationWidgetPresentation.DefaultSizeLevel)
    {
        if (controlWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(controlWidth));
        }

        if (controlHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(controlHeight));
        }

        int minimumDimension = Math.Min(controlWidth, controlHeight);
        int baselineCubeSize = Math.Max(80, (int)(minimumDimension * 0.20f));
        int cubeSize = (int)Math.Round(
            baselineCubeSize * GetViewportScaleFactor(sizeLevel),
            MidpointRounding.AwayFromZero);
        cubeSize = Math.Min(cubeSize, minimumDimension);
        int margin = Math.Max(8, (int)(minimumDimension * 0.02f));
        margin = Math.Min(margin, Math.Max(0, minimumDimension - cubeSize));
        return new DevicePixelRect(
            controlWidth - cubeSize - margin,
            margin,
            cubeSize,
            cubeSize);
    }

    public static float GetViewportScaleFactor(int sizeLevel) =>
        OrientationWidgetPresentation.NormalizeSizeLevel(sizeLevel) switch
        {
            1 => 0.6f,
            2 => 0.8f,
            3 => 1.0f,
            4 => 1.2f,
            5 => 1.4f,
            _ => throw new InvalidOperationException(
                "Normalized orientation-widget size is outside the supported range.")
        };

    public static CanonicalCameraView? HitTest(
        Vector2 devicePoint,
        DevicePixelRect viewport,
        CameraOrientation orientation)
    {
        ArgumentNullException.ThrowIfNull(orientation);
        if (!viewport.Contains(devicePoint) || viewport.Width <= 0f || viewport.Height <= 0f)
        {
            return null;
        }

        float normalizedX = ((devicePoint.X - viewport.X) / viewport.Width * 2f) - 1f;
        float normalizedY = 1f - ((devicePoint.Y - viewport.Y) / viewport.Height * 2f);
        float tangent = (float)Math.Tan(CubeVerticalFieldOfViewRadians * 0.5d);
        var localDirection = Vector3.Normalize(new Vector3(
            normalizedX * tangent,
            normalizedY * tangent,
            -1f));
        Vector3 worldDirection = Vector3.Normalize(
            Vector3.Transform(localDirection, orientation.Rotation));
        Vector3 rayOrigin = -orientation.Forward * CubeCameraDistance;

        float halfExtent = 0.5f * CubeScale;
        if (!TryIntersectCube(rayOrigin, worldDirection, halfExtent, out Vector3 normal))
        {
            return null;
        }

        if (normal.Z > 0.5f) return CanonicalCameraView.Front;
        if (normal.Z < -0.5f) return CanonicalCameraView.Back;
        if (normal.Y > 0.5f) return CanonicalCameraView.Top;
        if (normal.Y < -0.5f) return CanonicalCameraView.Bottom;
        if (normal.X > 0.5f) return CanonicalCameraView.Right;
        if (normal.X < -0.5f) return CanonicalCameraView.Left;
        return null;
    }

    public static bool TryCompleteClick(
        OrientationCubePointerPress press,
        CanonicalCameraView? releaseTarget,
        Vector2 releaseDevicePoint,
        DpiScale dpiScale,
        out CanonicalCameraView selectedView)
    {
        if (releaseTarget.HasValue &&
            CameraInteractionMath.IsClickOnSameTarget(
                press.Target,
                releaseTarget.Value,
                press.DevicePoint,
                releaseDevicePoint,
                dpiScale))
        {
            selectedView = press.Target;
            return true;
        }

        selectedView = default;
        return false;
    }

    /// <summary>
    /// Classifies a pending cube click as either still inside the DPI-aware click
    /// tolerance or promoted to a normal orbit drag. The orbit delta is measured
    /// from the most recent pointer sample rather than the original press so the
    /// camera does not jump when the gesture crosses the click threshold.
    /// </summary>
    public static OrientationCubePointerMove EvaluatePointerMove(
        OrientationCubePointerPress press,
        Vector2 previousDevicePoint,
        Vector2 currentDevicePoint,
        DpiScale dpiScale)
    {
        if (!float.IsFinite(previousDevicePoint.X) ||
            !float.IsFinite(previousDevicePoint.Y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(previousDevicePoint),
                "Previous pointer point must be finite.");
        }

        if (CameraInteractionMath.MovementWithinLogicalThreshold(
                press.DevicePoint,
                currentDevicePoint,
                dpiScale))
        {
            return new OrientationCubePointerMove(false, Vector2.Zero);
        }

        return new OrientationCubePointerMove(
            true,
            currentDevicePoint - previousDevicePoint);
    }

    private static bool TryIntersectCube(
        Vector3 rayOrigin,
        Vector3 rayDirection,
        float halfExtent,
        out Vector3 entryNormal)
    {
        float minimumDistance = float.NegativeInfinity;
        float maximumDistance = float.PositiveInfinity;
        entryNormal = Vector3.Zero;

        if (!IntersectAxis(rayOrigin.X, rayDirection.X, halfExtent, Vector3.UnitX,
                ref minimumDistance, ref maximumDistance, ref entryNormal) ||
            !IntersectAxis(rayOrigin.Y, rayDirection.Y, halfExtent, Vector3.UnitY,
                ref minimumDistance, ref maximumDistance, ref entryNormal) ||
            !IntersectAxis(rayOrigin.Z, rayDirection.Z, halfExtent, Vector3.UnitZ,
                ref minimumDistance, ref maximumDistance, ref entryNormal))
        {
            return false;
        }

        return maximumDistance >= 0f && minimumDistance >= 0f;
    }

    private static bool IntersectAxis(
        float origin,
        float direction,
        float halfExtent,
        Vector3 positiveAxis,
        ref float minimumDistance,
        ref float maximumDistance,
        ref Vector3 entryNormal)
    {
        const float parallelEpsilon = 1e-7f;
        if (Math.Abs(direction) <= parallelEpsilon)
        {
            return origin >= -halfExtent && origin <= halfExtent;
        }

        float firstDistance = (-halfExtent - origin) / direction;
        float secondDistance = (halfExtent - origin) / direction;
        Vector3 firstNormal = -positiveAxis;
        Vector3 secondNormal = positiveAxis;
        if (firstDistance > secondDistance)
        {
            (firstDistance, secondDistance) = (secondDistance, firstDistance);
            (firstNormal, secondNormal) = (secondNormal, firstNormal);
        }

        if (firstDistance > minimumDistance)
        {
            minimumDistance = firstDistance;
            entryNormal = firstNormal;
        }

        maximumDistance = Math.Min(maximumDistance, secondDistance);
        return minimumDistance <= maximumDistance;
    }
}
