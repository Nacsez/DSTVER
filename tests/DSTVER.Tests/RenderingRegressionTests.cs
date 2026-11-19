using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Rendering;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;
using OpenTK.Graphics.OpenGL4;

namespace DSTVER.Tests;

public sealed class RenderingRegressionTests
{
    [Fact]
    public void TranslucentDepthPrepass_AllowsEqualDepthSurfaceColorPass()
    {
        Assert.Equal(
            DepthFunction.Lequal,
            MainForm.ResolveSurfaceColorDepthFunction(depthPrepassCompleted: true));
        Assert.Equal(
            DepthFunction.Less,
            MainForm.ResolveSurfaceColorDepthFunction(depthPrepassCompleted: false));
    }

    [Fact]
    public void NewSettings_DefaultToTranslucentBlueWithContoursEnabled()
    {
        Assert.Equal("TranslucentBlue", new AppSettings().ViewRenderMode);
        Assert.True(new AppSettings().ShowOverlayLines);
    }

    [Fact]
    public void ViewportShader_UsesFaceOrientationAndUnbiasedStrictDepthSemanticLayers()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));

        Assert.DoesNotContain("normalize(abs(vPosition)", source, StringComparison.Ordinal);
        Assert.Contains("vec3 weights = n * n;", source, StringComparison.Ordinal);
        Assert.Contains("float surfaceTone = 0.50 + 0.50 * inspection;", source, StringComparison.Ordinal);
        Assert.Contains("lightGraySurfaceColor * surfaceTone", source, StringComparison.Ordinal);
        Assert.Contains("orientationColor * surfaceTone", source, StringComparison.Ordinal);
        Assert.Contains("translucentSurfaceColor *", source, StringComparison.Ordinal);
        Assert.Contains("diffuseMetal + coolHighlight", source, StringComparison.Ordinal);
        Assert.Contains("halfLengthSquared > 0.000001", source, StringComparison.Ordinal);
        Assert.Contains("translucentSurfaceColor", source, StringComparison.Ordinal);
        Assert.Contains("uniform float clipDepthBias;", source, StringComparison.Ordinal);
        Assert.Contains(
            "gl_Position.z -= clipDepthBias * gl_Position.w;",
            source,
            StringComparison.Ordinal);
        Assert.Contains("GL.DepthMask(false);", source, StringComparison.Ordinal);
        Assert.Contains("DepthFunction.Lequal", source, StringComparison.Ordinal);

        string overlayPass = ExtractMethod(source, "private void DrawOverlayPasses", "internal static DepthFunction");
        string markingPass = ExtractMethod(source, "private void DrawMarkingPass", "private static RenderModeVisualProfile");
        Assert.DoesNotContain("0.000010f", overlayPass, StringComparison.Ordinal);
        Assert.DoesNotContain("0.000020f", markingPass, StringComparison.Ordinal);
        Assert.DoesNotContain("0.000030f", markingPass, StringComparison.Ordinal);
        Assert.Contains("GL.DepthFunc(DepthFunction.Less);", overlayPass, StringComparison.Ordinal);
        Assert.Contains("GL.DepthFunc(DepthFunction.Less);", markingPass, StringComparison.Ordinal);
        Assert.Contains(
            "viewportVisualPalette.TranslucentSurface",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ViewportCameraInput_QueuesDpiNormalizedBoundedMotion()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));

        Assert.Contains(
            "GetViewportDpiScale().DeviceDeltaToLogical(delta)",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "dpiScale.DeviceDeltaToLogical(pointerMove.OrbitDeviceDelta)",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "QueueCameraMotion(NumericsVector2.Zero, effectiveWheelDelta);",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "CameraMotionStep step = cameraMotion.Consume(elapsedSeconds);",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "if (!cameraMotion.HasPending)",
            source,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "ApplyCameraUpdate(cameraNavigation.Zoom(\n                cameraState",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void CpuRenderPreparation_FlattensTrianglesAndSeparatesMarkingLayersWithoutOpenGl()
    {
        var mesh = new Mesh
        {
            Vertices =
            [
                new Vector3(0f, 0f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 1f, 0f)
            ]
        };
        mesh.Triangles.AddRange([0, 1, 2]);
        var contour = new Polyline3
        {
            DisplayLayer = PolylineDisplayLayer.SemanticContour,
            Points = [Vector3.Zero, Vector3.UnitX]
        };
        var geometryMark = new Polyline3
        {
            DisplayLayer = PolylineDisplayLayer.GeometryMarking,
            Points = [Vector3.Zero, Vector3.UnitY]
        };
        var textMark = new Polyline3
        {
            DisplayLayer = PolylineDisplayLayer.TextMarking,
            Points = [Vector3.Zero, Vector3.UnitZ]
        };

        PreparedRenderMeshBuffers prepared = RenderMesh.PrepareMeshBuffers(
            mesh,
            [contour],
            [geometryMark, textMark],
            deriveFeatureEdges: false);

        Assert.Equal(18, prepared.TriangleVertexData.Length);
        Assert.Equal([0, 1, 2], prepared.TriangleIndices);
        Assert.Equal(12, prepared.ContourLineData.Length);
        Assert.Equal(12, prepared.GeometryMarkingLineData.Length);
        Assert.Equal(12, prepared.TextMarkingLineData.Length);
        Assert.Equal(
            (18L + 12L + 12L + 12L) * sizeof(float) + 3L * sizeof(int),
            prepared.EstimatedByteWeight);
    }

    private static string ExtractMethod(string source, string startToken, string endToken)
    {
        int start = source.IndexOf(startToken, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Missing source token: {startToken}");
        int end = source.IndexOf(endToken, start, StringComparison.Ordinal);
        Assert.True(end > start, $"Missing source token after {startToken}: {endToken}");
        return source[start..end];
    }
}
