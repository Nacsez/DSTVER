using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// One immutable increment of pending camera input. Orbit values are expressed
/// in logical pixels and wheel values retain the platform wheel-delta units.
/// </summary>
public readonly record struct CameraMotionStep(
    Vector2 OrbitLogicalPixels,
    double WheelDelta)
{
    public static CameraMotionStep Empty { get; } = new(Vector2.Zero, 0d);

    public bool HasMotion =>
        OrbitLogicalPixels != Vector2.Zero ||
        WheelDelta != 0d;
}

/// <summary>
/// Pure, bounded smoothing for camera input. The accumulator subdivides only
/// deltas that have actually been queued: it does not estimate velocity or add
/// inertia. Consequently, the sum of emitted steps is exactly the sum of the
/// accepted input once the accumulator settles.
/// </summary>
public sealed class CameraMotionAccumulator
{
    public const double DefaultResponseTimeSeconds = 0.035d;
    public const double DefaultMaximumTailSeconds = 0.140d;
    public const float DefaultOrbitSettleEpsilonLogicalPixels = 0.01f;
    public const double DefaultWheelSettleEpsilon = 0.05d;

    private readonly double responseTimeSeconds;
    private readonly double maximumTailSeconds;
    private readonly float orbitSettleEpsilonLogicalPixels;
    private readonly double wheelSettleEpsilon;

    private Vector2 pendingOrbitLogicalPixels;
    private double pendingWheelDelta;
    private double secondsSinceLatestInput;

    public CameraMotionAccumulator(
        double responseTimeSeconds = DefaultResponseTimeSeconds,
        double maximumTailSeconds = DefaultMaximumTailSeconds,
        float orbitSettleEpsilonLogicalPixels = DefaultOrbitSettleEpsilonLogicalPixels,
        double wheelSettleEpsilon = DefaultWheelSettleEpsilon)
    {
        if (!double.IsFinite(responseTimeSeconds) || responseTimeSeconds <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(responseTimeSeconds),
                "Response time must be finite and positive.");
        }

        if (!double.IsFinite(maximumTailSeconds) || maximumTailSeconds <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumTailSeconds),
                "Maximum tail must be finite and positive.");
        }

        if (!float.IsFinite(orbitSettleEpsilonLogicalPixels) ||
            orbitSettleEpsilonLogicalPixels < 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(orbitSettleEpsilonLogicalPixels),
                "Orbit settle epsilon must be finite and nonnegative.");
        }

        if (!double.IsFinite(wheelSettleEpsilon) || wheelSettleEpsilon < 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wheelSettleEpsilon),
                "Wheel settle epsilon must be finite and nonnegative.");
        }

        this.responseTimeSeconds = responseTimeSeconds;
        this.maximumTailSeconds = maximumTailSeconds;
        this.orbitSettleEpsilonLogicalPixels = orbitSettleEpsilonLogicalPixels;
        this.wheelSettleEpsilon = wheelSettleEpsilon;
    }

    public bool HasPending =>
        pendingOrbitLogicalPixels != Vector2.Zero ||
        pendingWheelDelta != 0d;

    public Vector2 PendingOrbitLogicalPixels => pendingOrbitLogicalPixels;

    public double PendingWheelDelta => pendingWheelDelta;

    /// <summary>
    /// Queues orbit and wheel input atomically. If either value is invalid or
    /// combining it with pending input would overflow, no state is changed.
    /// </summary>
    public void Queue(Vector2 orbitLogicalPixelDelta, double wheelDelta)
    {
        ValidateOrbitDelta(orbitLogicalPixelDelta);
        ValidateWheelDelta(wheelDelta);

        Vector2 combinedOrbit = pendingOrbitLogicalPixels + orbitLogicalPixelDelta;
        double combinedWheel = pendingWheelDelta + wheelDelta;
        if (!IsFinite(combinedOrbit))
        {
            throw new ArgumentOutOfRangeException(
                nameof(orbitLogicalPixelDelta),
                "Combined pending orbit must remain finite.");
        }

        if (!double.IsFinite(combinedWheel))
        {
            throw new ArgumentOutOfRangeException(
                nameof(wheelDelta),
                "Combined pending wheel delta must remain finite.");
        }

        if (orbitLogicalPixelDelta == Vector2.Zero && wheelDelta == 0d)
        {
            return;
        }

        pendingOrbitLogicalPixels = combinedOrbit;
        pendingWheelDelta = combinedWheel;
        secondsSinceLatestInput = 0d;
        NormalizeEmptyState();
    }

    public void QueueOrbit(Vector2 logicalPixelDelta) =>
        Queue(logicalPixelDelta, 0d);

    public void QueueWheel(double wheelDelta) =>
        Queue(Vector2.Zero, wheelDelta);

    /// <summary>
    /// Emits an exponential fraction of pending input for the elapsed interval.
    /// Tiny remainders and any tail reaching the configured duration are emitted
    /// in full, preventing an asymptotic drift tail.
    /// </summary>
    public CameraMotionStep Consume(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elapsedSeconds),
                "Elapsed time must be finite and positive.");
        }

        if (!HasPending)
        {
            return CameraMotionStep.Empty;
        }

        secondsSinceLatestInput += elapsedSeconds;
        Vector2 originalOrbit = pendingOrbitLogicalPixels;
        double originalWheel = pendingWheelDelta;

        if (secondsSinceLatestInput >= maximumTailSeconds)
        {
            Clear();
            return new CameraMotionStep(originalOrbit, originalWheel);
        }

        double fraction = Math.Clamp(
            1d - Math.Exp(-elapsedSeconds / responseTimeSeconds),
            0d,
            1d);
        var orbitStep = new Vector2(
            (float)(originalOrbit.X * fraction),
            (float)(originalOrbit.Y * fraction));
        double wheelStep = originalWheel * fraction;

        Vector2 remainingOrbit = originalOrbit - orbitStep;
        double remainingWheel = originalWheel - wheelStep;

        SnapOrbitAxis(
            originalOrbit.X,
            ref orbitStep.X,
            ref remainingOrbit.X);
        SnapOrbitAxis(
            originalOrbit.Y,
            ref orbitStep.Y,
            ref remainingOrbit.Y);
        if (Math.Abs(remainingWheel) <= wheelSettleEpsilon)
        {
            wheelStep = originalWheel;
            remainingWheel = 0d;
        }

        pendingOrbitLogicalPixels = remainingOrbit;
        pendingWheelDelta = remainingWheel;
        NormalizeEmptyState();

        return new CameraMotionStep(orbitStep, wheelStep);
    }

    /// <summary>
    /// Cancels all queued motion without emitting it.
    /// </summary>
    public void Clear()
    {
        pendingOrbitLogicalPixels = Vector2.Zero;
        pendingWheelDelta = 0d;
        secondsSinceLatestInput = 0d;
    }

    private void SnapOrbitAxis(float original, ref float step, ref float remaining)
    {
        if (MathF.Abs(remaining) <= orbitSettleEpsilonLogicalPixels)
        {
            step = original;
            remaining = 0f;
        }
    }

    private void NormalizeEmptyState()
    {
        if (!HasPending)
        {
            secondsSinceLatestInput = 0d;
        }
    }

    private static void ValidateOrbitDelta(Vector2 value)
    {
        if (!IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Orbit delta must be finite.");
        }
    }

    private static void ValidateWheelDelta(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Wheel delta must be finite.");
        }
    }

    private static bool IsFinite(Vector2 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y);
}
