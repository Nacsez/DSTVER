using System.Numerics;
using DSTVER.Core.Rendering.Camera;

namespace DSTVER.Tests;

public sealed class CameraControllerTests
{
    private static readonly double[] FixtureScales = [63.5d, 500d, 2000d, 9740.9d];
    private static readonly double[] AspectRatios = [0.5d, 1d, 1.78d, 2.5d];

    public static IEnumerable<object[]> ScaleAndAspectCases =>
        from scale in FixtureScales
        from aspect in AspectRatios
        select new object[] { scale, aspect };

    public static IEnumerable<object[]> CanonicalViewCases =>
    [
        [CanonicalCameraView.Front, new Vector3(0f, 0f, -1f), Vector3.UnitY],
        [CanonicalCameraView.Back, new Vector3(0f, 0f, 1f), Vector3.UnitY],
        [CanonicalCameraView.Left, new Vector3(1f, 0f, 0f), Vector3.UnitY],
        [CanonicalCameraView.Right, new Vector3(-1f, 0f, 0f), Vector3.UnitY],
        [CanonicalCameraView.Top, new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, -1f)],
        [CanonicalCameraView.Bottom, new Vector3(0f, 1f, 0f), Vector3.UnitZ]
    ];

    [Theory]
    [MemberData(nameof(ScaleAndAspectCases))]
    public void CreateFitted_FramesBoundsAtFixtureScalesAndAspectRatios(double scale, double aspect)
    {
        CameraController controller = new();
        SceneBounds bounds = CreateOffsetBounds(scale);

        CameraState state = controller.CreateFitted(bounds, aspect);
        Matrix4x4 viewProjection = state.CreateViewMatrix() * state.CreateProjectionMatrix();

        Assert.Equal(bounds.Center, state.TargetWorld);
        Assert.True(state.Distance >= state.DistanceLimits.Minimum);
        Assert.True(state.Distance <= state.DistanceLimits.Maximum);

        foreach (Vector3 corner in bounds.GetCorners())
        {
            Vector4 clip = Vector4.Transform(new Vector4(corner, 1f), viewProjection);
            Assert.True(clip.W > 0f, $"Corner {corner} is behind the fitted camera at scale {scale} and aspect {aspect}.");

            double ndcX = clip.X / clip.W;
            double ndcY = clip.Y / clip.W;
            double ndcZ = clip.Z / clip.W;
            Assert.InRange(ndcX, -1d, 1d);
            Assert.InRange(ndcY, -1d, 1d);
            Assert.InRange(ndcZ, 0d, 1d);
        }
    }

    [Fact]
    public void Zoom_UsesFullDeltaAndIsChunkEquivalent()
    {
        CameraController controller = new();
        CameraState initial = controller.CreateFitted(CreateOffsetBounds(2000d), 1.78d);

        CameraState oneEvent = controller.Zoom(initial, 240d);
        CameraState twoEvents = controller.Zoom(controller.Zoom(initial, 120d), 120d);
        CameraState partialEvents = initial;
        for (int index = 0; index < 8; index++)
        {
            partialEvents = controller.Zoom(partialEvents, 30d);
        }

        AssertRelativeEqual(oneEvent.Distance, twoEvents.Distance, 1e-12d);
        AssertRelativeEqual(oneEvent.Distance, partialEvents.Distance, 1e-12d);
        AssertRelativeEqual(
            initial.Distance * Math.Exp(-0.12d * 2d),
            oneEvent.Distance,
            1e-12d);
    }

    [Fact]
    public void Zoom_EqualOppositeDeltasAreReciprocalAwayFromLimits()
    {
        CameraController controller = new();
        CameraState initial = controller.CreateFitted(CreateOffsetBounds(500d), 1d);

        CameraState zoomedIn = controller.Zoom(initial, 120d);
        CameraState restored = controller.Zoom(zoomedIn, -120d);

        AssertRelativeEqual(initial.Distance, restored.Distance, 1e-12d);
        AssertRelativeEqual(Math.Exp(-0.12d), zoomedIn.Distance / initial.Distance, 1e-12d);
    }

    [Theory]
    [MemberData(nameof(ScaleAndAspectCases))]
    public void DynamicClipPlanes_ContainFittedSceneBounds(double scale, double aspect)
    {
        CameraController controller = new();
        SceneBounds bounds = CreateOffsetBounds(scale);
        CameraState state = controller.CreateFitted(bounds, aspect);

        AssertCornersInsideClipPlanes(state);
        Assert.True(state.Projection.FarPlane > state.Projection.NearPlane);
    }

    [Fact]
    public void DynamicClipPlanes_TrackSceneCenterDepthAfterPanAndOrientationChange()
    {
        CameraController controller = new();
        SceneBounds bounds = CreateOffsetBounds(2000d);
        CameraState initial = controller.CreateFitted(
            bounds,
            1.78d,
            CameraOrientation.ForCanonicalView(CanonicalCameraView.Front));
        CameraState panned = controller.PanByPixels(initial, new Vector2(300f, 0f), 900d);
        CameraState right = controller.OrientPreservingTargetAndDistance(panned, CanonicalCameraView.Right);
        AssertCornersInsideClipPlanes(right);
    }

    [Fact]
    public void DynamicClipPlanes_RemainPreciseAcrossFormerSphereRadiusCliff()
    {
        CameraController controller = new();
        SceneBounds bounds = SceneBounds.Create(
            new Vector3(-1000f, -100f, -50f),
            new Vector3(1000f, 100f, 50f));
        CameraOrientation orientation = CameraController.DefaultOrientation;
        double fartherDistance = 1.51d * bounds.Radius;
        double nearerDistance = 1.49d * bounds.Radius;

        (double fartherNear, double fartherFar) = controller.ComputeClipPlanes(
            bounds,
            bounds.Center,
            orientation,
            fartherDistance);
        (double nearerNear, double nearerFar) = controller.ComputeClipPlanes(
            bounds,
            bounds.Center,
            orientation,
            nearerDistance);

        Assert.True(fartherNear > bounds.Radius * 0.25d);
        Assert.True(nearerNear > bounds.Radius * 0.25d);
        AssertRelativeEqual(
            fartherDistance - nearerDistance,
            fartherNear - nearerNear,
            1e-10d);
        Assert.True(nearerFar / nearerNear < 4d);
        AssertClipPlanesContainCorners(
            bounds,
            bounds.Center,
            orientation,
            fartherDistance,
            fartherNear,
            fartherFar);
        AssertClipPlanesContainCorners(
            bounds,
            bounds.Center,
            orientation,
            nearerDistance,
            nearerNear,
            nearerFar);
    }

    [Theory]
    [InlineData(63.5d)]
    [InlineData(500d)]
    [InlineData(2000d)]
    [InlineData(9740.9d)]
    public void DistanceLimits_AreDerivedFromToleranceRadiusAndFit(double scale)
    {
        CameraController controller = new();
        SceneBounds bounds = CreateOffsetBounds(scale);
        const double aspect = 1.78d;
        CameraDistanceLimits limits = controller.ComputeDistanceLimits(
            bounds,
            CameraController.DefaultVerticalFieldOfViewRadians,
            aspect);
        double fit = controller.ComputeFitDistance(
            bounds,
            CameraController.DefaultVerticalFieldOfViewRadians,
            aspect);

        AssertRelativeEqual(Math.Max(0.5d, 0.002d * bounds.Radius), limits.Minimum, 1e-12d);
        AssertRelativeEqual(Math.Max(100d * fit, 100d * bounds.Radius), limits.Maximum, 1e-12d);
    }

    [Fact]
    public void PanByPixels_UsesWorldSpaceAxesAndScalesWithDistance()
    {
        CameraController controller = new();
        CameraState initial = controller.CreateFitted(
            CreateOffsetBounds(500d),
            1.78d,
            CameraOrientation.ForCanonicalView(CanonicalCameraView.Front));
        Vector2 pixels = new(100f, 50f);
        const double viewportHeight = 1000d;
        double worldPerPixel = controller.ComputeWorldUnitsPerPixel(initial, viewportHeight);

        CameraState panned = controller.PanByPixels(initial, pixels, viewportHeight);
        Vector3 expected = initial.TargetWorld +
            (initial.Orientation.Right * (float)(-pixels.X * worldPerPixel)) +
            (initial.Orientation.Up * (float)(pixels.Y * worldPerPixel));

        AssertVectorNear(expected, panned.TargetWorld, 1e-5f);
        Assert.Equal(initial.Distance, panned.Distance);
        Assert.Equal(initial.Orientation, panned.Orientation);

        CameraState twiceAsFar = controller.SetDistance(initial, initial.Distance * 2d);
        CameraState farPanned = controller.PanByPixels(twiceAsFar, pixels, viewportHeight);
        double nearTranslation = Vector3.Distance(initial.TargetWorld, panned.TargetWorld);
        double farTranslation = Vector3.Distance(twiceAsFar.TargetWorld, farPanned.TargetWorld);
        AssertRelativeEqual(2d, farTranslation / nearTranslation, 1e-6d);
    }

    [Theory]
    [MemberData(nameof(CanonicalViewCases))]
    public void CanonicalViews_HaveExactPoleSafeAxesAndFiniteMatrices(
        CanonicalCameraView view,
        Vector3 expectedForward,
        Vector3 expectedUp)
    {
        CameraController controller = new();
        CameraState initial = controller.CreateFitted(CreateOffsetBounds(2000d), 0.5d);
        CameraState oriented = controller.OrientPreservingTargetAndDistance(initial, view);

        AssertVectorNear(expectedForward, oriented.Orientation.Forward, 1e-6f);
        AssertVectorNear(expectedUp, oriented.Orientation.Up, 1e-6f);
        Assert.InRange(Math.Abs(Vector3.Dot(oriented.Orientation.Forward, oriented.Orientation.Up)), 0f, 1e-6f);
        AssertMatrixFinite(oriented.CreateViewMatrix());
        AssertMatrixFinite(oriented.CreateProjectionMatrix());
        Assert.True(oriented.Orientation.TryGetCanonicalView(1e-5d, out CanonicalCameraView detected));
        Assert.Equal(view, detected);
    }

    [Fact]
    public void OrientationOnlyAndOrientAndFit_HaveDistinctStateSemantics()
    {
        CameraController controller = new();
        SceneBounds bounds = CreateOffsetBounds(2000d);
        CameraState initial = controller.CreateFitted(bounds, 1.78d);
        CameraState moved = controller.PanByPixels(
            controller.Zoom(initial, 120d),
            new Vector2(75f, -20f),
            900d);

        CameraState orientationOnly = controller.OrientPreservingTargetAndDistance(moved, CanonicalCameraView.Top);
        Assert.Equal(moved.TargetWorld, orientationOnly.TargetWorld);
        Assert.Equal(moved.Distance, orientationOnly.Distance);

        CameraState orientAndFit = controller.OrientAndFit(moved, CanonicalCameraView.Top);
        Assert.Equal(bounds.Center, orientAndFit.TargetWorld);
        AssertRelativeEqual(
            controller.ComputeFitDistance(
                bounds,
                moved.Projection.VerticalFieldOfViewRadians,
                moved.Projection.AspectRatio),
            orientAndFit.Distance,
            1e-12d);

        CameraState reset = controller.ResetAndFit(moved);
        Assert.Equal(bounds.Center, reset.TargetWorld);
        Assert.False(reset.Orientation.TryGetCanonicalView(1e-5d, out _));
    }

    [Fact]
    public void RebindSceneBoundsPreservingView_KeepsUserCameraAndRefreshesClipping()
    {
        CameraController controller = new();
        CameraState initial = controller.CreateFitted(CreateOffsetBounds(500d), 1.78d);
        CameraState moved = controller.PanByPixels(
            controller.Zoom(initial, 120d),
            new Vector2(80f, -25f),
            900d);
        SceneBounds regeneratedBounds = CreateOffsetBounds(520d);

        CameraState rebound = controller.RebindSceneBoundsPreservingView(
            moved,
            regeneratedBounds);

        Assert.Equal(moved.TargetWorld, rebound.TargetWorld);
        Assert.Equal(moved.Orientation, rebound.Orientation);
        Assert.Equal(moved.Distance, rebound.Distance);
        Assert.Equal(regeneratedBounds, rebound.SceneBounds);
        Assert.NotEqual(moved.Projection.NearPlane, rebound.Projection.NearPlane);
        Assert.NotEqual(moved.Projection.FarPlane, rebound.Projection.FarPlane);
    }

    [Fact]
    public void SceneBounds_RejectNonFiniteInputAndGiveDegenerateBoundsScale()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneBounds.Create(new Vector3(float.NaN, 0f, 0f), Vector3.One));
        Assert.Throws<ArgumentException>(() =>
            SceneBounds.FromPoints([Vector3.Zero, new Vector3(0f, float.PositiveInfinity, 0f)]));

        SceneBounds point = SceneBounds.Create(Vector3.One, Vector3.One);
        Assert.Equal(SceneBounds.DefaultMinimumRadius, point.Radius);
        Assert.True(point.IsValid);
    }

    private static SceneBounds CreateOffsetBounds(double scale)
    {
        Vector3 center = new(321.25f, -87.5f, 42.75f);
        Vector3 halfExtents = new((float)(scale * 0.5d), (float)(scale * 0.125d), (float)(scale * 0.05d));
        return SceneBounds.Create(center - halfExtents, center + halfExtents);
    }

    private static void AssertCornersInsideClipPlanes(CameraState state)
    {
        AssertClipPlanesContainCorners(
            state.SceneBounds,
            state.TargetWorld,
            state.Orientation,
            state.Distance,
            state.Projection.NearPlane,
            state.Projection.FarPlane);
    }

    private static void AssertClipPlanesContainCorners(
        SceneBounds bounds,
        Vector3 target,
        CameraOrientation orientation,
        double distance,
        double near,
        double far)
    {
        foreach (Vector3 corner in bounds.GetCorners())
        {
            double depth = distance +
                (((double)corner.X - target.X) * orientation.Forward.X) +
                (((double)corner.Y - target.Y) * orientation.Forward.Y) +
                (((double)corner.Z - target.Z) * orientation.Forward.Z);

            Assert.True(depth > 0d, $"Corner {corner} is behind the camera.");
            Assert.True(near <= depth, $"Near plane {near:R} clips corner {corner} at depth {depth:R}.");
            Assert.True(far >= depth, $"Far plane {far:R} clips corner {corner} at depth {depth:R}.");
        }
    }

    private static void AssertRelativeEqual(double expected, double actual, double tolerance)
    {
        double scale = Math.Max(1d, Math.Abs(expected));
        Assert.True(
            Math.Abs(expected - actual) <= scale * tolerance,
            $"Expected {expected:R}, actual {actual:R}, tolerance {scale * tolerance:R}.");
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
