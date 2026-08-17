using System.Numerics;
using DSTVER.Core.Rendering.Camera;

namespace DSTVER.Tests;

public sealed class CameraMotionAccumulatorTests
{
    [Fact]
    public void Consume_ConservesQueuedMotionAndSettlesWithinBoundedTail()
    {
        var accumulator = new CameraMotionAccumulator();
        Vector2 queuedOrbit = new(18.25f, -7.5f);
        const double queuedWheel = 120d;
        accumulator.Queue(queuedOrbit, queuedWheel);

        Vector2 emittedOrbit = Vector2.Zero;
        double emittedWheel = 0d;
        int frames = 0;
        while (accumulator.HasPending)
        {
            CameraMotionStep step = accumulator.Consume(0.016d);
            emittedOrbit += step.OrbitLogicalPixels;
            emittedWheel += step.WheelDelta;
            frames++;
            Assert.True(frames <= 9, "Motion must settle no later than the 140 ms tail bound.");
        }

        Assert.Equal(queuedOrbit.X, emittedOrbit.X, precision: 5);
        Assert.Equal(queuedOrbit.Y, emittedOrbit.Y, precision: 5);
        Assert.Equal(queuedWheel, emittedWheel, precision: 10);
        Assert.False(accumulator.HasPending);
    }

    [Fact]
    public void Consume_UsesElapsedTimeRatherThanFrameCount()
    {
        var oneFrame = new CameraMotionAccumulator(maximumTailSeconds: 1d);
        var twoFrames = new CameraMotionAccumulator(maximumTailSeconds: 1d);
        oneFrame.Queue(new Vector2(40f, -20f), 120d);
        twoFrames.Queue(new Vector2(40f, -20f), 120d);

        CameraMotionStep whole = oneFrame.Consume(0.020d);
        CameraMotionStep firstHalf = twoFrames.Consume(0.010d);
        CameraMotionStep secondHalf = twoFrames.Consume(0.010d);
        Vector2 splitOrbit = firstHalf.OrbitLogicalPixels + secondHalf.OrbitLogicalPixels;
        double splitWheel = firstHalf.WheelDelta + secondHalf.WheelDelta;

        Assert.Equal(whole.OrbitLogicalPixels.X, splitOrbit.X, precision: 5);
        Assert.Equal(whole.OrbitLogicalPixels.Y, splitOrbit.Y, precision: 5);
        Assert.Equal(whole.WheelDelta, splitWheel, precision: 10);
        Assert.True(whole.WheelDelta > firstHalf.WheelDelta);
        Assert.True(whole.WheelDelta < 120d);
    }

    [Fact]
    public void Queue_EqualOppositeInputCancelsBeforeEmission()
    {
        var accumulator = new CameraMotionAccumulator();
        accumulator.Queue(new Vector2(12f, -4f), 120d);
        accumulator.Queue(new Vector2(-12f, 4f), -120d);

        Assert.False(accumulator.HasPending);
        Assert.Equal(Vector2.Zero, accumulator.PendingOrbitLogicalPixels);
        Assert.Equal(0d, accumulator.PendingWheelDelta);
        Assert.Equal(CameraMotionStep.Empty, accumulator.Consume(0.016d));
    }

    [Theory]
    [InlineData(20f, -12f, 120d)]
    [InlineData(-20f, 12f, -120d)]
    public void Consume_NeverOvershootsPendingMotion(float x, float y, double wheel)
    {
        var accumulator = new CameraMotionAccumulator(maximumTailSeconds: 1d);
        accumulator.Queue(new Vector2(x, y), wheel);

        CameraMotionStep step = accumulator.Consume(0.016d);

        AssertInSignedRange(step.OrbitLogicalPixels.X, x);
        AssertInSignedRange(step.OrbitLogicalPixels.Y, y);
        AssertInSignedRange(step.WheelDelta, wheel);
        AssertInSignedRange(accumulator.PendingOrbitLogicalPixels.X, x);
        AssertInSignedRange(accumulator.PendingOrbitLogicalPixels.Y, y);
        AssertInSignedRange(accumulator.PendingWheelDelta, wheel);
    }

    [Fact]
    public void Clear_DiscardsPendingMotionWithoutEmission()
    {
        var accumulator = new CameraMotionAccumulator();
        accumulator.Queue(new Vector2(9f, 3f), -240d);

        accumulator.Clear();

        Assert.False(accumulator.HasPending);
        Assert.Equal(Vector2.Zero, accumulator.PendingOrbitLogicalPixels);
        Assert.Equal(0d, accumulator.PendingWheelDelta);
        Assert.Equal(CameraMotionStep.Empty, accumulator.Consume(0.016d));
    }

    [Fact]
    public void Consume_RejectsInvalidElapsedTimeWithoutChangingPendingMotion()
    {
        var accumulator = new CameraMotionAccumulator();
        Vector2 pendingOrbit = new(8f, -2f);
        accumulator.Queue(pendingOrbit, 120d);

        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.Consume(0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.Consume(-0.001d));
        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.Consume(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.Consume(double.PositiveInfinity));
        Assert.Equal(pendingOrbit, accumulator.PendingOrbitLogicalPixels);
        Assert.Equal(120d, accumulator.PendingWheelDelta);
    }

    [Fact]
    public void Queue_RejectsNonFiniteInputAtomically()
    {
        var accumulator = new CameraMotionAccumulator();
        Vector2 pendingOrbit = new(3f, 4f);
        accumulator.Queue(pendingOrbit, 120d);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            accumulator.Queue(new Vector2(float.NaN, 0f), -120d));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            accumulator.Queue(Vector2.Zero, double.NegativeInfinity));
        Assert.Equal(pendingOrbit, accumulator.PendingOrbitLogicalPixels);
        Assert.Equal(120d, accumulator.PendingWheelDelta);
    }

    private static void AssertInSignedRange(double actual, double total)
    {
        if (total >= 0d)
        {
            Assert.InRange(actual, 0d, total);
        }
        else
        {
            Assert.InRange(actual, total, 0d);
        }
    }
}
