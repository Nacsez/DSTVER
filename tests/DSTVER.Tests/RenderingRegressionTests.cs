using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;
using OpenTK.Graphics.OpenGL;

namespace DSTVER.Tests;

public sealed class RenderingRegressionTests
{
    [Fact]
    public void XRayDepthPrepass_AllowsEqualDepthSurfaceColorPass()
    {
        Assert.Equal(
            DepthFunction.Lequal,
            MainForm.ResolveSurfaceColorDepthFunction(depthPrepassCompleted: true));
        Assert.Equal(
            DepthFunction.Less,
            MainForm.ResolveSurfaceColorDepthFunction(depthPrepassCompleted: false));
    }

    [Fact]
    public void NewSettings_DefaultToXRayMode()
    {
        Assert.Equal("XRay", new AppSettings().ViewRenderMode);
    }
}
