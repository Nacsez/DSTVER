using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// Tunable camera constants. Defaults implement the QA remediation contract.
/// </summary>
public sealed record CameraControllerOptions(
    double FitMargin = 1.15d,
    double ZoomRatePerNotch = 0.12d,
    double WheelDeltaPerNotch = 120d,
    double GeometryTolerance = 0.05d,
    double MinimumDistanceRadiusFactor = 0.002d,
    double MaximumFitDistanceFactor = 100d,
    double MaximumRadiusDistanceFactor = 100d,
    double ClipMarginRadiusFactor = 1.05d,
    double MinimumFarNearRatio = 1.01d,
    double AbsoluteMinimumNearPlane = 1e-4d);

/// <summary>
/// Pure, immediate camera mathematics. This type owns no UI, timer, smoothing,
/// or OpenGL state.
/// </summary>
public sealed class CameraController
{
    public const double DefaultVerticalFieldOfViewRadians = Math.PI / 4d;

    private static readonly CameraOrientation DefaultObliqueOrientation =
        CameraOrientation.LookToward(
            Vector3.Normalize(new Vector3(-1f, -0.8164966f, -1f)),
            Vector3.UnitY);

    private readonly CameraControllerOptions options;

    public CameraController(CameraControllerOptions? options = null)
    {
        this.options = options ?? new CameraControllerOptions();
        ValidateOptions(this.options);
    }

    public CameraControllerOptions Options => options;

    public static CameraOrientation DefaultOrientation => DefaultObliqueOrientation;

    public CameraState CreateFitted(
        SceneBounds bounds,
        double aspectRatio,
        CameraOrientation? orientation = null,
        double verticalFieldOfViewRadians = DefaultVerticalFieldOfViewRadians)
    {
        CameraOrientation resolvedOrientation = orientation ?? DefaultObliqueOrientation;
        double fitDistance = ComputeFitDistance(bounds, verticalFieldOfViewRadians, aspectRatio);
        return CreateState(
            bounds,
            bounds.Center,
            resolvedOrientation,
            fitDistance,
            verticalFieldOfViewRadians,
            aspectRatio);
    }

    /// <summary>
    /// Restores the documented default orientation, scene center, and fitted
    /// distance. This is intentionally different from an orientation-only snap.
    /// </summary>
    public CameraState ResetAndFit(CameraState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateFitted(
            state.SceneBounds,
            state.Projection.AspectRatio,
            DefaultObliqueOrientation,
            state.Projection.VerticalFieldOfViewRadians);
    }

    /// <summary>
    /// Retains the current orientation while recentering and fitting new or
    /// existing scene bounds.
    /// </summary>
    public CameraState FitPreservingOrientation(CameraState state, SceneBounds? bounds = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateFitted(
            bounds ?? state.SceneBounds,
            state.Projection.AspectRatio,
            state.Orientation,
            state.Projection.VerticalFieldOfViewRadians);
    }

    /// <summary>
    /// Replaces scene bounds after regenerating the same document while retaining
    /// the user's target, orientation, and requested distance. Distance is clamped
    /// only when the new bounds make the prior value unsafe, and clip planes are
    /// always recomputed for the regenerated geometry.
    /// </summary>
    public CameraState RebindSceneBoundsPreservingView(
        CameraState state,
        SceneBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateState(
            bounds,
            state.TargetWorld,
            state.Orientation,
            state.Distance,
            state.Projection.VerticalFieldOfViewRadians,
            state.Projection.AspectRatio);
    }

    /// <summary>
    /// Changes to an exact canonical orientation, recenters on scene bounds,
    /// and recomputes fit distance.
    /// </summary>
    public CameraState OrientAndFit(CameraState state, CanonicalCameraView view)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateFitted(
            state.SceneBounds,
            state.Projection.AspectRatio,
            CameraOrientation.ForCanonicalView(view),
            state.Projection.VerticalFieldOfViewRadians);
    }

    /// <summary>
    /// Changes orientation only. Target and distance are preserved exactly.
    /// This is the intended primitive for orientation-cube face snaps.
    /// </summary>
    public CameraState OrientPreservingTargetAndDistance(CameraState state, CanonicalCameraView view)
    {
        return OrientPreservingTargetAndDistance(
            state,
            CameraOrientation.ForCanonicalView(view));
    }

    public CameraState OrientPreservingTargetAndDistance(
        CameraState state,
        CameraOrientation orientation)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(orientation);
        return CreateState(
            state.SceneBounds,
            state.TargetWorld,
            orientation,
            state.Distance,
            state.Projection.VerticalFieldOfViewRadians,
            state.Projection.AspectRatio);
    }

    public CameraState ResizeViewport(CameraState state, double aspectRatio)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateState(
            state.SceneBounds,
            state.TargetWorld,
            state.Orientation,
            state.Distance,
            state.Projection.VerticalFieldOfViewRadians,
            aspectRatio);
    }

    public CameraState SetDistance(CameraState state, double distance)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(distance))
        {
            throw new ArgumentOutOfRangeException(nameof(distance), "Camera distance must be finite.");
        }

        return CreateState(
            state.SceneBounds,
            state.TargetWorld,
            state.Orientation,
            Math.Clamp(distance, state.DistanceLimits.Minimum, state.DistanceLimits.Maximum),
            state.Projection.VerticalFieldOfViewRadians,
            state.Projection.AspectRatio);
    }

    /// <summary>
    /// Applies the complete wheel delta. A positive delta moves toward the
    /// target; callers can negate the delta to honor a reverse-scroll setting.
    /// </summary>
    public CameraState Zoom(CameraState state, double wheelDelta)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(wheelDelta))
        {
            throw new ArgumentOutOfRangeException(nameof(wheelDelta), "Wheel delta must be finite.");
        }

        if (wheelDelta == 0d)
        {
            return state;
        }

        double notches = wheelDelta / options.WheelDeltaPerNotch;
        double exponent = -options.ZoomRatePerNotch * notches;
        double minimumExponent = Math.Log(state.DistanceLimits.Minimum / state.Distance);
        double maximumExponent = Math.Log(state.DistanceLimits.Maximum / state.Distance);
        double requestedDistance = exponent <= minimumExponent
            ? state.DistanceLimits.Minimum
            : exponent >= maximumExponent
                ? state.DistanceLimits.Maximum
                : state.Distance * Math.Exp(exponent);
        return SetDistance(state, requestedDistance);
    }

    public CameraState PanByPixels(CameraState state, Vector2 pixelDelta, double viewportHeightPixels)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!float.IsFinite(pixelDelta.X) || !float.IsFinite(pixelDelta.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(pixelDelta), "Pan delta must be finite.");
        }

        double worldUnitsPerPixel = ComputeWorldUnitsPerPixel(state, viewportHeightPixels);
        Vector3 translation =
            state.Orientation.Right * checked((float)(-pixelDelta.X * worldUnitsPerPixel)) +
            state.Orientation.Up * checked((float)(pixelDelta.Y * worldUnitsPerPixel));
        Vector3 target = state.TargetWorld + translation;

        return CreateState(
            state.SceneBounds,
            target,
            state.Orientation,
            state.Distance,
            state.Projection.VerticalFieldOfViewRadians,
            state.Projection.AspectRatio);
    }

    public double ComputeWorldUnitsPerPixel(CameraState state, double viewportHeightPixels)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(viewportHeightPixels) || viewportHeightPixels <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(viewportHeightPixels),
                "Viewport height must be finite and positive.");
        }

        return 2d * state.Distance *
            Math.Tan(state.Projection.VerticalFieldOfViewRadians * 0.5d) /
            viewportHeightPixels;
    }

    public double ComputeFitDistance(
        SceneBounds bounds,
        double verticalFieldOfViewRadians,
        double aspectRatio)
    {
        ValidateBoundsAndPerspective(bounds, verticalFieldOfViewRadians, aspectRatio);

        double halfVertical = verticalFieldOfViewRadians * 0.5d;
        double halfHorizontal = Math.Atan(Math.Tan(halfVertical) * aspectRatio);
        double limitingHalfFieldOfView = Math.Min(halfVertical, halfHorizontal);
        return options.FitMargin * bounds.Radius / Math.Sin(limitingHalfFieldOfView);
    }

    public CameraDistanceLimits ComputeDistanceLimits(
        SceneBounds bounds,
        double verticalFieldOfViewRadians,
        double aspectRatio)
    {
        double fitDistance = ComputeFitDistance(bounds, verticalFieldOfViewRadians, aspectRatio);
        double minimum = Math.Max(
            10d * options.GeometryTolerance,
            options.MinimumDistanceRadiusFactor * bounds.Radius);
        double maximum = Math.Max(
            options.MaximumFitDistanceFactor * fitDistance,
            options.MaximumRadiusDistanceFactor * bounds.Radius);
        return new CameraDistanceLimits(minimum, maximum);
    }

    public (double Near, double Far) ComputeClipPlanes(SceneBounds bounds, double distance)
    {
        return ComputeClipPlanes(
            bounds,
            bounds.Center,
            CameraOrientation.ForCanonicalView(CanonicalCameraView.Front),
            distance);
    }

    /// <summary>
    /// Computes clip planes from the camera-forward projection of the actual
    /// axis-aligned scene bounds. This remains correct after panning followed
    /// by an orientation change without sacrificing depth-buffer precision for
    /// long, narrow parts.
    /// </summary>
    public (double Near, double Far) ComputeClipPlanes(
        SceneBounds bounds,
        Vector3 target,
        CameraOrientation orientation,
        double distance)
    {
        if (!bounds.IsValid)
        {
            throw new ArgumentException("Scene bounds must be valid.", nameof(bounds));
        }

        if (!double.IsFinite(distance) || distance <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(distance), "Camera distance must be finite and positive.");
        }

        if (!SceneBounds.IsFinite(target))
        {
            throw new ArgumentOutOfRangeException(nameof(target), "Camera target must be finite.");
        }

        ArgumentNullException.ThrowIfNull(orientation);

        double minimumNear = Math.Max(
            options.AbsoluteMinimumNearPlane,
            Math.Max(options.GeometryTolerance * 0.1d, bounds.Radius * 1e-6d));
        Vector3 forward = orientation.Forward;
        double sceneCenterDepth = distance +
            (((double)bounds.Center.X - target.X) * forward.X) +
            (((double)bounds.Center.Y - target.Y) * forward.Y) +
            (((double)bounds.Center.Z - target.Z) * forward.Z);
        double projectedHalfDepth =
            (Math.Abs((double)forward.X) * bounds.HalfExtents.X) +
            (Math.Abs((double)forward.Y) * bounds.HalfExtents.Y) +
            (Math.Abs((double)forward.Z) * bounds.HalfExtents.Z);
        double clipPadding = Math.Max(
            10d * options.GeometryTolerance,
            bounds.Radius * 1e-6d);
        double clipHalfDepth =
            (options.ClipMarginRadiusFactor * projectedHalfDepth) + clipPadding;

        if (!double.IsFinite(sceneCenterDepth) ||
            !double.IsFinite(projectedHalfDepth) ||
            !double.IsFinite(clipHalfDepth))
        {
            throw new InvalidOperationException(
                "Camera clip-plane inputs exceeded the finite projection range.");
        }

        double near = Math.Max(minimumNear, sceneCenterDepth - clipHalfDepth);
        double far = Math.Max(sceneCenterDepth + clipHalfDepth, near * options.MinimumFarNearRatio);
        if (!double.IsFinite(near) || !double.IsFinite(far))
        {
            throw new InvalidOperationException(
                "Camera clip planes exceeded the finite projection range.");
        }

        return (near, far);
    }

    private CameraState CreateState(
        SceneBounds bounds,
        Vector3 target,
        CameraOrientation orientation,
        double requestedDistance,
        double verticalFieldOfViewRadians,
        double aspectRatio)
    {
        ValidateBoundsAndPerspective(bounds, verticalFieldOfViewRadians, aspectRatio);
        if (!SceneBounds.IsFinite(target))
        {
            throw new ArgumentOutOfRangeException(nameof(target), "Camera target must be finite.");
        }

        ArgumentNullException.ThrowIfNull(orientation);
        CameraDistanceLimits limits = ComputeDistanceLimits(bounds, verticalFieldOfViewRadians, aspectRatio);
        double distance = Math.Clamp(requestedDistance, limits.Minimum, limits.Maximum);
        (double near, double far) = ComputeClipPlanes(bounds, target, orientation, distance);
        CameraProjection projection = new(verticalFieldOfViewRadians, aspectRatio, near, far);
        return new CameraState(bounds, target, orientation, distance, limits, projection);
    }

    private static void ValidateBoundsAndPerspective(
        SceneBounds bounds,
        double verticalFieldOfViewRadians,
        double aspectRatio)
    {
        if (!bounds.IsValid)
        {
            throw new ArgumentException("Scene bounds must be finite and valid.", nameof(bounds));
        }

        if (!double.IsFinite(verticalFieldOfViewRadians) ||
            verticalFieldOfViewRadians <= 0d ||
            verticalFieldOfViewRadians >= Math.PI)
        {
            throw new ArgumentOutOfRangeException(
                nameof(verticalFieldOfViewRadians),
                "Vertical field of view must be finite and between zero and pi radians.");
        }

        if (!double.IsFinite(aspectRatio) || aspectRatio <= 0d || aspectRatio > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), "Aspect ratio must be finite and positive.");
        }
    }

    private static void ValidateOptions(CameraControllerOptions value)
    {
        if (!double.IsFinite(value.FitMargin) || value.FitMargin < 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Fit margin must be finite and at least one.");
        }

        if (!double.IsFinite(value.ZoomRatePerNotch) || value.ZoomRatePerNotch <= 0d ||
            !double.IsFinite(value.WheelDeltaPerNotch) || value.WheelDeltaPerNotch <= 0d ||
            !double.IsFinite(value.GeometryTolerance) || value.GeometryTolerance <= 0d ||
            !double.IsFinite(value.MinimumDistanceRadiusFactor) || value.MinimumDistanceRadiusFactor <= 0d ||
            !double.IsFinite(value.MaximumFitDistanceFactor) || value.MaximumFitDistanceFactor <= 1d ||
            !double.IsFinite(value.MaximumRadiusDistanceFactor) || value.MaximumRadiusDistanceFactor <= 1d ||
            !double.IsFinite(value.ClipMarginRadiusFactor) || value.ClipMarginRadiusFactor < 1d ||
            !double.IsFinite(value.MinimumFarNearRatio) || value.MinimumFarNearRatio <= 1d ||
            !double.IsFinite(value.AbsoluteMinimumNearPlane) || value.AbsoluteMinimumNearPlane <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Camera options contain an invalid scale, rate, or clipping value.");
        }
    }
}
