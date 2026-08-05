using System.Numerics;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

public sealed class ViewportPresentationContractTests
{
    public static TheoryData<ViewportRenderMode, bool> ModeOverlayMatrix => new()
    {
        { ViewportRenderMode.TranslucentBlue, false },
        { ViewportRenderMode.TranslucentBlue, true },
        { ViewportRenderMode.LightGray, false },
        { ViewportRenderMode.LightGray, true },
        { ViewportRenderMode.ColoredFaces, false },
        { ViewportRenderMode.ColoredFaces, true },
        { ViewportRenderMode.Metal, false },
        { ViewportRenderMode.Metal, true }
    };

    [Fact]
    public void SupportedModes_AreExactlyTheFourUserFacingSurfaceChoices()
    {
        Assert.Equal(
            [
                ViewportRenderMode.TranslucentBlue,
                ViewportRenderMode.LightGray,
                ViewportRenderMode.ColoredFaces,
                ViewportRenderMode.Metal
            ],
            ViewportPresentationContract.SupportedModes);
        Assert.Equal("Translucent Blue", ViewportPresentationContract.GetDisplayName(ViewportRenderMode.TranslucentBlue));
        Assert.Equal("Light Grey", ViewportPresentationContract.GetDisplayName(ViewportRenderMode.LightGray));
        Assert.Equal("Colored Faces", ViewportPresentationContract.GetDisplayName(ViewportRenderMode.ColoredFaces));
        Assert.Equal("Metal Material", ViewportPresentationContract.GetDisplayName(ViewportRenderMode.Metal));
    }

    [Theory]
    [MemberData(nameof(ModeOverlayMatrix))]
    public void FramePlan_OverlayOnlyControlsContoursAndMarkingsAreAlwaysPresent(
        ViewportRenderMode mode,
        bool overlayEnabled)
    {
        ViewportRenderPlan plan = ViewportPresentationContract.CreatePlan(mode, overlayEnabled);

        Assert.Equal(overlayEnabled, plan.DrawContourOverlays);
        Assert.True(plan.DrawGeometryMarkings);
        Assert.True(plan.DrawTextMarkings);

        ViewportRenderPlan opposite = ViewportPresentationContract.CreatePlan(mode, !overlayEnabled);
        Assert.Equal(plan.TriangleShaderMode, opposite.TriangleShaderMode);
        Assert.Equal(plan.SurfaceAlpha, opposite.SurfaceAlpha);
        Assert.Equal(plan.EnableSurfaceBlend, opposite.EnableSurfaceBlend);
        Assert.Equal(plan.DrawGeometryMarkings, opposite.DrawGeometryMarkings);
        Assert.Equal(plan.DrawTextMarkings, opposite.DrawTextMarkings);
        Assert.NotEqual(plan.DrawContourOverlays, opposite.DrawContourOverlays);
    }

    [Fact]
    public void SurfacePlans_AssignTransparencyOnlyToTranslucentBlue()
    {
        ViewportRenderPlan translucent = ViewportPresentationContract.CreatePlan(
            ViewportRenderMode.TranslucentBlue,
            showContourOverlays: false);
        Assert.True(translucent.EnableSurfaceBlend);
        Assert.InRange(translucent.SurfaceAlpha, 0.3f, 0.4f);
        Assert.Equal(4, translucent.TriangleShaderMode);

        foreach (ViewportRenderMode mode in ViewportPresentationContract.SupportedModes.Skip(1))
        {
            ViewportRenderPlan opaque = ViewportPresentationContract.CreatePlan(mode, false);
            Assert.False(opaque.EnableSurfaceBlend);
            Assert.Equal(1f, opaque.SurfaceAlpha);
        }
    }

    [Fact]
    public void LightGrayBase_IsNeutralThemeIndependentAndNormalized()
    {
        Assert.Equal(new Vector3(0.78f, 0.80f, 0.86f), ViewportPresentationContract.LightGraySurface);
        Assert.InRange(ViewportPresentationContract.LightGraySurface.X, 0f, 1f);
        Assert.InRange(ViewportPresentationContract.LightGraySurface.Y, 0f, 1f);
        Assert.InRange(ViewportPresentationContract.LightGraySurface.Z, 0f, 1f);
    }
}
