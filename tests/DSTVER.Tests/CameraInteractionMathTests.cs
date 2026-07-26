using System.Numerics;
using DSTVER.Core.Rendering.Camera;

namespace DSTVER.Tests;

public sealed class CameraInteractionMathTests
{
    [Theory]
    [InlineData(96f, 4f)]
    [InlineData(144f, 6f)]
    [InlineData(192f, 8f)]
    public void MovementThreshold_IsFourLogicalPixelsAtEveryDpi(float dpi, float deviceThreshold)
    {
        DpiScale scale = DpiScale.FromDpi(dpi, dpi);
        Vector2 press = new(100f, 100f);

        Assert.True(CameraInteractionMath.MovementWithinLogicalThreshold(
            press,
            press + new Vector2(deviceThreshold, 0f),
            scale));
        Assert.False(CameraInteractionMath.MovementWithinLogicalThreshold(
            press,
            press + new Vector2(deviceThreshold + 0.1f, 0f),
            scale));
    }

    [Fact]
    public void IsClickWithinTarget_RequiresPressReleaseAndMovementThreshold()
    {
        DevicePixelRect target = new(100f, 100f, 80f, 80f);
        DpiScale scale = DpiScale.FromDpi(192f, 192f);

        Assert.True(CameraInteractionMath.IsClickWithinTarget(
            new Vector2(120f, 120f),
            new Vector2(128f, 120f),
            target,
            scale));
        Assert.False(CameraInteractionMath.IsClickWithinTarget(
            new Vector2(95f, 120f),
            new Vector2(100f, 120f),
            target,
            scale));
        Assert.False(CameraInteractionMath.IsClickWithinTarget(
            new Vector2(120f, 120f),
            new Vector2(129f, 120f),
            target,
            scale));
        Assert.False(CameraInteractionMath.IsClickWithinTarget(
            new Vector2(175f, 120f),
            new Vector2(183f, 120f),
            target,
            scale));
    }

    [Fact]
    public void IsClickOnSameTarget_DoesNotSnapAcrossCubeFacesOrAfterDrag()
    {
        DpiScale scale = DpiScale.FromDpi(144f, 144f);
        Vector2 press = new(200f, 200f);

        Assert.True(CameraInteractionMath.IsClickOnSameTarget(
            CanonicalCameraView.Front,
            CanonicalCameraView.Front,
            press,
            press + new Vector2(3f, 2f),
            scale));
        Assert.False(CameraInteractionMath.IsClickOnSameTarget(
            CanonicalCameraView.Front,
            CanonicalCameraView.Top,
            press,
            press + new Vector2(3f, 2f),
            scale));
        Assert.False(CameraInteractionMath.IsClickOnSameTarget(
            CanonicalCameraView.Front,
            CanonicalCameraView.Front,
            press,
            press + new Vector2(20f, 0f),
            scale));
    }

    [Fact]
    public void NonUniformDpi_UsesLogicalTwoAxisMovement()
    {
        DpiScale scale = DpiScale.FromDpi(192f, 96f);
        Vector2 press = new(0f, 0f);

        Assert.True(CameraInteractionMath.MovementWithinLogicalThreshold(
            press,
            new Vector2(4f, 3.45f),
            scale));
        Assert.False(CameraInteractionMath.MovementWithinLogicalThreshold(
            press,
            new Vector2(4.5f, 3.45f),
            scale));
    }
}
