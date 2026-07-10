using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// Device-to-logical scaling for pointer gesture classification.
/// </summary>
public readonly record struct DpiScale(float X, float Y)
{
    public static DpiScale Identity { get; } = new(1f, 1f);

    public static DpiScale FromDpi(float dpiX, float dpiY)
    {
        if (!float.IsFinite(dpiX) || dpiX <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(dpiX), "Horizontal DPI must be finite and positive.");
        }

        if (!float.IsFinite(dpiY) || dpiY <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(dpiY), "Vertical DPI must be finite and positive.");
        }

        return new DpiScale(dpiX / 96f, dpiY / 96f);
    }

    public bool IsValid =>
        float.IsFinite(X) && X > 0f &&
        float.IsFinite(Y) && Y > 0f;

    public Vector2 DeviceDeltaToLogical(Vector2 deviceDelta)
    {
        if (!IsValid)
        {
            throw new InvalidOperationException("DPI scale must be finite and positive.");
        }

        return new Vector2(deviceDelta.X / X, deviceDelta.Y / Y);
    }
}

/// <summary>
/// Pointer target rectangle expressed in device pixels.
/// </summary>
public readonly record struct DevicePixelRect(float X, float Y, float Width, float Height)
{
    public bool IsValid =>
        float.IsFinite(X) &&
        float.IsFinite(Y) &&
        float.IsFinite(Width) && Width >= 0f &&
        float.IsFinite(Height) && Height >= 0f;

    public bool Contains(Vector2 devicePoint)
    {
        if (!IsValid)
        {
            throw new InvalidOperationException("Pointer target rectangle must be finite and nonnegative.");
        }

        return float.IsFinite(devicePoint.X) &&
            float.IsFinite(devicePoint.Y) &&
            devicePoint.X >= X &&
            devicePoint.X <= X + Width &&
            devicePoint.Y >= Y &&
            devicePoint.Y <= Y + Height;
    }
}

/// <summary>
/// Pure helpers for distinguishing a DPI-aware click from an orbit drag.
/// </summary>
public static class CameraInteractionMath
{
    public const float DefaultClickMovementThresholdLogicalPixels = 4f;

    public static bool MovementWithinLogicalThreshold(
        Vector2 pressDevicePoint,
        Vector2 releaseDevicePoint,
        DpiScale dpiScale,
        float thresholdLogicalPixels = DefaultClickMovementThresholdLogicalPixels)
    {
        if (!float.IsFinite(pressDevicePoint.X) || !float.IsFinite(pressDevicePoint.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(pressDevicePoint), "Press point must be finite.");
        }

        if (!float.IsFinite(releaseDevicePoint.X) || !float.IsFinite(releaseDevicePoint.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(releaseDevicePoint), "Release point must be finite.");
        }

        if (!dpiScale.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(dpiScale), "DPI scale must be finite and positive.");
        }

        if (!float.IsFinite(thresholdLogicalPixels) || thresholdLogicalPixels < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(thresholdLogicalPixels),
                "Movement threshold must be finite and nonnegative.");
        }

        Vector2 logicalDelta = dpiScale.DeviceDeltaToLogical(releaseDevicePoint - pressDevicePoint);
        return logicalDelta.LengthSquared() <= thresholdLogicalPixels * thresholdLogicalPixels;
    }

    public static bool IsClickWithinTarget(
        Vector2 pressDevicePoint,
        Vector2 releaseDevicePoint,
        DevicePixelRect targetDeviceRect,
        DpiScale dpiScale,
        float thresholdLogicalPixels = DefaultClickMovementThresholdLogicalPixels)
    {
        return targetDeviceRect.Contains(pressDevicePoint) &&
            targetDeviceRect.Contains(releaseDevicePoint) &&
            MovementWithinLogicalThreshold(
                pressDevicePoint,
                releaseDevicePoint,
                dpiScale,
                thresholdLogicalPixels);
    }

    public static bool IsClickOnSameTarget<TTarget>(
        TTarget pressTarget,
        TTarget releaseTarget,
        Vector2 pressDevicePoint,
        Vector2 releaseDevicePoint,
        DpiScale dpiScale,
        float thresholdLogicalPixels = DefaultClickMovementThresholdLogicalPixels)
        where TTarget : notnull
    {
        return EqualityComparer<TTarget>.Default.Equals(pressTarget, releaseTarget) &&
            MovementWithinLogicalThreshold(
                pressDevicePoint,
                releaseDevicePoint,
                dpiScale,
                thresholdLogicalPixels);
    }
}
