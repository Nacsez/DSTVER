using System.Numerics;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;

namespace DSTVER.Tests;

public sealed class CameraIntegrationTests
{
    [Fact]
    public void NavigationAdapter_AllCameraActionsAreViewportOnly()
    {
        CameraController controller = new();
        CameraState state = CreateState(controller);
        CameraNavigationAdapter adapter = new(controller);

        CameraNavigationUpdate[] updates =
        [
            adapter.Orbit(state, new Vector2(12f, -8f)),
            adapter.Zoom(state, 240d, reverseDirection: false),
            adapter.Pan(state, new Vector2(20f, 10f), 900d),
            adapter.ResetAndFit(state),
            adapter.SnapCanonical(state, CanonicalCameraView.Top),
            adapter.Resize(state, 0.5d)
        ];

        Assert.All(updates, update =>
        {
            Assert.Equal(CameraInvalidationScope.Viewport, update.InvalidationScope);
            Assert.False(update.RequiresGeometryRebuild);
        });
    }

    [Fact]
    public void NavigationAdapter_ResetFitsWhileCubeSnapPreservesTargetAndDistance()
    {
        CameraController controller = new();
        CameraNavigationAdapter adapter = new(controller);
        CameraState initial = CreateState(controller);
        CameraState moved = adapter.Pan(
            adapter.Zoom(initial, 120d, reverseDirection: false).State,
            new Vector2(80f, -30f),
            1000d).State;

        CameraState snapped = adapter.SnapCanonical(moved, CanonicalCameraView.Bottom).State;
        CameraState reset = adapter.ResetAndFit(moved).State;

        Assert.Equal(moved.TargetWorld, snapped.TargetWorld);
        Assert.Equal(moved.Distance, snapped.Distance);
        Assert.True(snapped.Orientation.TryGetCanonicalView(1e-5d, out CanonicalCameraView view));
        Assert.Equal(CanonicalCameraView.Bottom, view);
        Assert.Equal(moved.SceneBounds.Center, reset.TargetWorld);
        Assert.Equal(
            controller.ComputeFitDistance(
                moved.SceneBounds,
                moved.Projection.VerticalFieldOfViewRadians,
                moved.Projection.AspectRatio),
            reset.Distance,
            precision: 10);
    }

    [Fact]
    public void NavigationAdapter_WheelUsesFullDeltaAndReverseSettingOnlyChangesSign()
    {
        CameraController controller = new();
        CameraNavigationAdapter adapter = new(controller);
        CameraState initial = CreateState(controller);

        CameraState normal = adapter.Zoom(initial, 240d, reverseDirection: false).State;
        CameraState reversedEquivalent = adapter.Zoom(initial, -240d, reverseDirection: true).State;
        CameraState partial = initial;
        for (int index = 0; index < 8; index++)
        {
            partial = adapter.Zoom(partial, 30d, reverseDirection: false).State;
        }

        Assert.Equal(normal.Distance, reversedEquivalent.Distance, precision: 10);
        Assert.Equal(normal.Distance, partial.Distance, precision: 10);
    }

    [Fact]
    public void BoundedMotionSmoothing_PreservesFinalZoomAndDpiNormalizedOrbit()
    {
        CameraController controller = new();
        CameraNavigationAdapter adapter = new(controller);
        CameraState initial = CreateState(controller);
        Vector2 deviceDeltaAtTwoHundredPercent = new(24f, -12f);
        Vector2 logicalDelta = DpiScale.FromDpi(192f, 192f)
            .DeviceDeltaToLogical(deviceDeltaAtTwoHundredPercent);
        const double wheelDelta = 120d;

        CameraState direct = adapter.Zoom(
            adapter.Orbit(initial, logicalDelta).State,
            wheelDelta,
            reverseDirection: false).State;
        CameraState smoothed = initial;
        var accumulator = new CameraMotionAccumulator();
        accumulator.Queue(logicalDelta, wheelDelta);
        int ticks = 0;
        while (accumulator.HasPending)
        {
            CameraMotionStep step = accumulator.Consume(0.016d);
            smoothed = adapter.Orbit(smoothed, step.OrbitLogicalPixels).State;
            smoothed = adapter.Zoom(
                smoothed,
                step.WheelDelta,
                reverseDirection: false).State;
            ticks++;
            Assert.True(ticks <= 9);
        }

        Assert.Equal(direct.Distance, smoothed.Distance, precision: 8);
        AssertVectorNear(direct.Orientation.Forward, smoothed.Orientation.Forward, 2e-6f);
        AssertVectorNear(direct.Orientation.Up, smoothed.Orientation.Up, 2e-6f);
        Assert.Equal(
            new Vector2(12f, -6f),
            logicalDelta);
    }

    [Fact]
    public void NavigationAdapter_OrbitRemainsFiniteAndPoleSafe()
    {
        CameraController controller = new();
        CameraNavigationAdapter adapter = new(controller);
        CameraState top = adapter.SnapCanonical(
            CreateState(controller),
            CanonicalCameraView.Top).State;

        CameraState orbited = adapter.Orbit(top, new Vector2(5000f, -5000f)).State;
        Matrix4x4 view = orbited.CreateViewMatrix();

        Assert.True(Math.Abs(Vector3.Dot(orbited.Orientation.Forward, Vector3.UnitY)) < 1f);
        Assert.True(Math.Abs(Vector3.Dot(orbited.Orientation.Forward, orbited.Orientation.Up)) < 1e-5f);
        AssertMatrixFinite(view);
    }

    [Theory]
    [InlineData(CanonicalCameraView.Front)]
    [InlineData(CanonicalCameraView.Back)]
    [InlineData(CanonicalCameraView.Left)]
    [InlineData(CanonicalCameraView.Right)]
    [InlineData(CanonicalCameraView.Top)]
    [InlineData(CanonicalCameraView.Bottom)]
    public void OrientationCube_CenterHitUsesRenderedOrientation(CanonicalCameraView view)
    {
        DevicePixelRect viewport = OrientationCubeInteraction.CalculateViewport(1200, 800);
        Vector2 center = new(viewport.X + viewport.Width * 0.5f, viewport.Y + viewport.Height * 0.5f);

        CanonicalCameraView? hit = OrientationCubeInteraction.HitTest(
            center,
            viewport,
            CameraOrientation.ForCanonicalView(view));

        Assert.Equal(view, hit);
    }

    [Theory]
    [InlineData(1200, 800, 160, 16)]
    [InlineData(400, 1000, 80, 8)]
    [InlineData(3000, 2000, 400, 40)]
    public void OrientationCube_LayoutMatchesDynamicRenderedViewport(
        int width,
        int height,
        int expectedSize,
        int expectedMargin)
    {
        DevicePixelRect viewport = OrientationCubeInteraction.CalculateViewport(width, height);

        Assert.Equal(expectedSize, viewport.Width);
        Assert.Equal(expectedSize, viewport.Height);
        Assert.Equal(width - expectedSize - expectedMargin, viewport.X);
        Assert.Equal(expectedMargin, viewport.Y);
    }

    [Theory]
    [InlineData(1, 0.6f, 96)]
    [InlineData(2, 0.8f, 128)]
    [InlineData(3, 1.0f, 160)]
    [InlineData(4, 1.2f, 192)]
    [InlineData(5, 1.4f, 224)]
    public void OrientationCube_SizeLevelsScaleViewportAndKeepLevelThreeExact(
        int sizeLevel,
        float expectedFactor,
        int expectedSize)
    {
        DevicePixelRect viewport = OrientationCubeInteraction.CalculateViewport(
            1200,
            800,
            sizeLevel);

        Assert.Equal(expectedFactor, OrientationCubeInteraction.GetViewportScaleFactor(sizeLevel));
        Assert.Equal(expectedSize, viewport.Width);
        Assert.Equal(expectedSize, viewport.Height);
        Assert.Equal(1200 - expectedSize - 16, viewport.X);
        Assert.Equal(16, viewport.Y);

        if (sizeLevel == OrientationWidgetPresentation.DefaultSizeLevel)
        {
            Assert.Equal(
                OrientationCubeInteraction.CalculateViewport(1200, 800),
                viewport);
        }
    }

    [Fact]
    public void OrientationCube_SizeLevelsClampBeforeApplyingScale()
    {
        Assert.Equal(
            0.6f,
            OrientationCubeInteraction.GetViewportScaleFactor(int.MinValue));
        Assert.Equal(
            1.4f,
            OrientationCubeInteraction.GetViewportScaleFactor(int.MaxValue));
    }

    [Fact]
    public void OrientationCube_ClickRequiresSameTargetAndDpiAwareMovementThreshold()
    {
        var press = new OrientationCubePointerPress(
            CanonicalCameraView.Front,
            new Vector2(100f, 100f));
        DpiScale twoHundredPercent = DpiScale.FromDpi(192f, 192f);

        Assert.True(OrientationCubeInteraction.TryCompleteClick(
            press,
            CanonicalCameraView.Front,
            new Vector2(108f, 100f),
            twoHundredPercent,
            out CanonicalCameraView selected));
        Assert.Equal(CanonicalCameraView.Front, selected);

        Assert.False(OrientationCubeInteraction.TryCompleteClick(
            press,
            CanonicalCameraView.Top,
            new Vector2(102f, 100f),
            twoHundredPercent,
            out _));
        Assert.False(OrientationCubeInteraction.TryCompleteClick(
            press,
            CanonicalCameraView.Front,
            new Vector2(109f, 100f),
            twoHundredPercent,
            out _));
        Assert.False(OrientationCubeInteraction.TryCompleteClick(
            press,
            releaseTarget: null,
            new Vector2(100f, 100f),
            twoHundredPercent,
            out _));
    }

    [Fact]
    public void OrientationCube_DragPromotesAfterThresholdUsingLatestPointerDelta()
    {
        var press = new OrientationCubePointerPress(
            CanonicalCameraView.Front,
            new Vector2(100f, 100f));
        DpiScale twoHundredPercent = DpiScale.FromDpi(192f, 192f);

        OrientationCubePointerMove clickCandidate =
            OrientationCubeInteraction.EvaluatePointerMove(
                press,
                previousDevicePoint: new Vector2(104f, 100f),
                currentDevicePoint: new Vector2(108f, 100f),
                dpiScale: twoHundredPercent);

        Assert.False(clickCandidate.PromoteToOrbit);
        Assert.Equal(Vector2.Zero, clickCandidate.OrbitDeviceDelta);

        OrientationCubePointerMove promoted =
            OrientationCubeInteraction.EvaluatePointerMove(
                press,
                previousDevicePoint: new Vector2(108f, 100f),
                currentDevicePoint: new Vector2(109f, 100f),
                dpiScale: twoHundredPercent);

        Assert.True(promoted.PromoteToOrbit);
        Assert.Equal(new Vector2(1f, 0f), promoted.OrbitDeviceDelta);
    }

    [Fact]
    public void OrientationCube_HitOutsideActualViewportReturnsNoTarget()
    {
        DevicePixelRect viewport = OrientationCubeInteraction.CalculateViewport(1200, 800);

        CanonicalCameraView? hit = OrientationCubeInteraction.HitTest(
            new Vector2(viewport.X - 1f, viewport.Y),
            viewport,
            CameraOrientation.ForCanonicalView(CanonicalCameraView.Front));

        Assert.Null(hit);
    }

    private static CameraState CreateState(CameraController controller)
    {
        SceneBounds bounds = SceneBounds.Create(
            new Vector3(-500f, -100f, -50f),
            new Vector3(1500f, 100f, 50f));
        return controller.CreateFitted(bounds, 1.78d);
    }

    private static void AssertVectorNear(Vector3 expected, Vector3 actual, float tolerance)
    {
        Assert.True(
            Vector3.Distance(expected, actual) <= tolerance,
            $"Expected {expected}, actual {actual}, tolerance {tolerance}.");
    }

    private static void AssertMatrixFinite(Matrix4x4 matrix)
    {
        float[] values =
        [
            matrix.M11, matrix.M12, matrix.M13, matrix.M14,
            matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34,
            matrix.M41, matrix.M42, matrix.M43, matrix.M44
        ];
        Assert.All(values, value => Assert.True(float.IsFinite(value)));
    }
}
