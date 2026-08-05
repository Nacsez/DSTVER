using System.Drawing;
using System.Text.RegularExpressions;
using DSTVER.Core.Rendering;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ViewportRenderingInteractionTests
{
    [Fact]
    public void DirectionalArrowMesh_IsClosedVolumetricGeometryInFourDirections()
    {
        ReadOnlySpan<float> data = RenderCube.DirectionalArrowVertexData;

        Assert.Equal(0, data.Length % 18);
        Assert.Equal(72, data.Length / 18);

        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity;
        float maxY = float.NegativeInfinity;
        float minZ = float.PositiveInfinity;
        float maxZ = float.NegativeInfinity;
        var faceColors = new HashSet<(int R, int G, int B)>();
        var edgeUseCounts = new Dictionary<EdgeKey, int>();

        for (int triangleOffset = 0; triangleOffset < data.Length; triangleOffset += 18)
        {
            PositionKey first = ReadPosition(data, triangleOffset);
            PositionKey second = ReadPosition(data, triangleOffset + 6);
            PositionKey third = ReadPosition(data, triangleOffset + 12);
            IncrementEdge(edgeUseCounts, new EdgeKey(first, second));
            IncrementEdge(edgeUseCounts, new EdgeKey(second, third));
            IncrementEdge(edgeUseCounts, new EdgeKey(third, first));

            for (int vertexOffset = triangleOffset;
                 vertexOffset < triangleOffset + 18;
                 vertexOffset += 6)
            {
                minX = Math.Min(minX, data[vertexOffset]);
                maxX = Math.Max(maxX, data[vertexOffset]);
                minY = Math.Min(minY, data[vertexOffset + 1]);
                maxY = Math.Max(maxY, data[vertexOffset + 1]);
                minZ = Math.Min(minZ, data[vertexOffset + 2]);
                maxZ = Math.Max(maxZ, data[vertexOffset + 2]);
                faceColors.Add((
                    BitConverter.SingleToInt32Bits(data[vertexOffset + 3]),
                    BitConverter.SingleToInt32Bits(data[vertexOffset + 4]),
                    BitConverter.SingleToInt32Bits(data[vertexOffset + 5])));
            }
        }

        Assert.InRange(minX, -0.77f, -0.75f);
        Assert.InRange(maxX, 0.75f, 0.77f);
        Assert.InRange(minY, -0.77f, -0.75f);
        Assert.InRange(maxY, 0.75f, 0.77f);
        Assert.True(minZ <= -0.16f && maxZ >= 0.16f);
        Assert.True(faceColors.Count > 8, "Expected baked per-face shading on the 3D arrows.");
        Assert.All(edgeUseCounts.Values, count => Assert.Equal(2, count));
    }

    [Theory]
    [InlineData("Directional Arrows", true)]
    [InlineData("directional arrows", true)]
    [InlineData("Classic", false)]
    [InlineData("Match Render Mode", false)]
    [InlineData(null, false)]
    public void DirectionalWidgetMode_IsRecognizedWithoutChangingClassicPicking(
        string? configuredMode,
        bool expected)
    {
        Assert.Equal(expected, MainForm.UsesDirectionalArrowWidget(configuredMode));
    }

    [Fact]
    public void DirectionalWidget_DisablesTheInvisibleCubeMousePath()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));
        Match mouseDown = Regex.Match(
            source,
            "private void glControl_MouseDown(?<body>.*?)private void glControl_MouseMove",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Match mouseUp = Regex.Match(
            source,
            "private void glControl_MouseUp(?<body>.*?)private void glControl_MouseWheel",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(mouseDown.Success);
        Assert.True(mouseUp.Success);
        Assert.Contains(
            "!UsesDirectionalArrowWidget(appSettings.RenderCubeMode)",
            mouseDown.Value,
            StringComparison.Ordinal);
        Assert.Contains(
            "if (UsesDirectionalArrowWidget(appSettings.RenderCubeMode)) return;",
            mouseUp.Value,
            StringComparison.Ordinal);
    }

    [Fact]
    public void RightPointerMotion_MustCrossDragThresholdBeforePanning()
    {
        Point press = new(100, 100);
        Size dragSize = new(8, 8);

        Assert.False(ViewportContextInteraction.HasExceededDragThreshold(
            press,
            new Point(102, 102),
            dragSize));
        Assert.True(ViewportContextInteraction.HasExceededDragThreshold(
            press,
            new Point(104, 100),
            dragSize));
    }

    [Fact]
    public void MatchRenderModeXRay_MirrorsTheSurfaceDepthPrepass()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));
        Match blendBranch = Regex.Match(
            source,
            "if \\(partModeProfile\\.EnableSurfaceBlend\\)(?<body>.*?)else",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(blendBranch.Success);
        Assert.Contains(
            "GL.ColorMask(false, false, false, false);",
            blendBranch.Value,
            StringComparison.Ordinal);
        Assert.Contains(
            "ResolveSurfaceColorDepthFunction(depthPrepassCompleted: true)",
            blendBranch.Value,
            StringComparison.Ordinal);
        Assert.True(
            Regex.Matches(blendBranch.Value, "widget\\.DrawClassic\\(\\)")
                .Count >= 2);
    }

    [Fact]
    public void DirectionalWidget_UsesTheClassicCubeMvpWithoutAScreenSpaceOverride()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));
        Match paint = Regex.Match(
            source,
            "private void glControl_Paint(?<body>.*?)private void DrawOrientationWidget",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Match directionalBranch = Regex.Match(
            source,
            @"if \(directionalArrows\)(?<body>.*?)if \(matchRenderMode\)",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(paint.Success);
        Assert.True(directionalBranch.Success);
        Assert.Contains(
            "Matrix4 mvpCube = Matrix4.CreateScale(OrientationCubeInteraction.CubeScale) * viewCube * projCube;",
            paint.Value,
            StringComparison.Ordinal);
        Assert.Contains(
            "GL.UniformMatrix4(mvpUniformLocation, false, ref mvpCube);",
            paint.Value,
            StringComparison.Ordinal);
        Assert.Contains("widget.DrawDirectionalArrows();", directionalBranch.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("UniformMatrix4", directionalBranch.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateRotation", directionalBranch.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("LookAt", directionalBranch.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("CreatePerspective", directionalBranch.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void CameraFitAndOverlayContextMenu_RefreshWithoutPerClickFontAllocation()
    {
        string rendering = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.Rendering.cs"));
        string context = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.ViewportContext.cs"));
        Match fitMethod = Regex.Match(
            rendering,
            "private void FitCameraToMesh\\(Mesh mesh\\)(?<body>.*?)" +
            "private void RebindCameraToMeshPreservingView",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(fitMethod.Success);
        Assert.Contains("UpdateOrientationWidgetLayout();", fitMethod.Value, StringComparison.Ordinal);
        Assert.Contains("AttachViewportContextMenu(viewportHostPanel);", context, StringComparison.Ordinal);
        Assert.Contains("viewportOverlay_MouseUp", context, StringComparison.Ordinal);
        Assert.DoesNotContain("theme.CreateFont()", context, StringComparison.Ordinal);
    }

    private static PositionKey ReadPosition(ReadOnlySpan<float> data, int offset) => new(
        BitConverter.SingleToInt32Bits(data[offset]),
        BitConverter.SingleToInt32Bits(data[offset + 1]),
        BitConverter.SingleToInt32Bits(data[offset + 2]));

    private static void IncrementEdge(
        IDictionary<EdgeKey, int> counts,
        EdgeKey edge) =>
        counts[edge] = counts.TryGetValue(edge, out int count) ? count + 1 : 1;

    private readonly record struct PositionKey(int X, int Y, int Z) : IComparable<PositionKey>
    {
        public int CompareTo(PositionKey other)
        {
            int x = X.CompareTo(other.X);
            if (x != 0) return x;
            int y = Y.CompareTo(other.Y);
            return y != 0 ? y : Z.CompareTo(other.Z);
        }
    }

    private readonly record struct EdgeKey
    {
        public EdgeKey(PositionKey first, PositionKey second)
        {
            if (first.CompareTo(second) <= 0)
            {
                First = first;
                Second = second;
            }
            else
            {
                First = second;
                Second = first;
            }
        }

        public PositionKey First { get; }
        public PositionKey Second { get; }
    }
}
