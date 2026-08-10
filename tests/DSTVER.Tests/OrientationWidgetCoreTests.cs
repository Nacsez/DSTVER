using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;

namespace DSTVER.Tests;

public sealed class OrientationWidgetCoreTests
{
    [Fact]
    public void ClassicCube_DataDigestMatchesEstablishedPresentation()
    {
        ReadOnlySpan<float> vertices = RenderCube.ClassicCubeVertexData;
        ReadOnlySpan<uint> indices = RenderCube.ClassicCubeIndexData;
        Assert.Equal(144, vertices.Length);
        Assert.Equal(36, indices.Length);

        byte[] bytes = new byte[(vertices.Length + indices.Length) * sizeof(uint)];
        int offset = 0;
        foreach (float value in vertices)
        {
            BinaryPrimitives.WriteInt32LittleEndian(
                bytes.AsSpan(offset, sizeof(int)),
                BitConverter.SingleToInt32Bits(value));
            offset += sizeof(int);
        }

        foreach (uint index in indices)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(
                bytes.AsSpan(offset, sizeof(uint)),
                index);
            offset += sizeof(uint);
        }

        Assert.Equal(
            "7B49BD80CAFCF36F0576F982FB3FEF92A4C059DDEDAB6E90A1741F513E96651D",
            Convert.ToHexString(SHA256.HashData(bytes)));
    }

    [Fact]
    public void ClassicDraw_RemainsIndexedAndDirectionalBuffersRemainLazy()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "Core",
            "Rendering",
            "RenderCube.cs"));

        Match constructor = Regex.Match(
            source,
            "public RenderCube\\(\\)(?<body>.*?)private void InitializeBuffers",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Match classicDraw = Regex.Match(
            source,
            "public void Draw\\(\\)(?<body>.*?)public void DrawDirectionalArrows",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        Match directionalDraw = Regex.Match(
            source,
            "public void DrawDirectionalArrows\\(\\)(?<body>.*?)" +
            "private static float\\[\\] CreateDirectionalArrowVertices",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        Assert.True(constructor.Success);
        Assert.Contains("InitializeBuffers();", constructor.Value, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "EnsureDirectionalArrowBuffersInitialized",
            constructor.Value,
            StringComparison.Ordinal);
        Assert.True(classicDraw.Success);
        Assert.Contains("GL.BindVertexArray(_vao);", classicDraw.Value, StringComparison.Ordinal);
        Assert.Contains("GL.DrawElements(", classicDraw.Value, StringComparison.Ordinal);
        Assert.Contains("_indexCount", classicDraw.Value, StringComparison.Ordinal);
        Assert.True(directionalDraw.Success);
        Assert.Contains(
            "EnsureDirectionalArrowBuffersInitialized();",
            directionalDraw.Value,
            StringComparison.Ordinal);
    }

    [Fact]
    public void DirectionalArrowMesh_IsFiniteClosedAndCoversAllSixAxes()
    {
        ReadOnlySpan<float> data = RenderCube.DirectionalArrowVertexData;
        Assert.Equal(0, data.Length % 18);
        Assert.Equal(108, data.Length / 18);
        Assert.All(data.ToArray(), value => Assert.True(float.IsFinite(value)));

        Vector3[] positions = ReadVertices(data)
            .Select(vertex => vertex.Position)
            .ToArray();
        Vector3 minimum = positions.Aggregate(Vector3.Min);
        Vector3 maximum = positions.Aggregate(Vector3.Max);
        Assert.InRange(minimum.X, -0.761f, -0.759f);
        Assert.InRange(maximum.X, 0.759f, 0.761f);
        Assert.InRange(minimum.Y, -0.761f, -0.759f);
        Assert.InRange(maximum.Y, 0.759f, 0.761f);
        Assert.InRange(minimum.Z, -0.761f, -0.759f);
        Assert.InRange(maximum.Z, 0.759f, 0.761f);

        var edgeUseCounts = new Dictionary<EdgeKey, int>();
        for (int triangleOffset = 0; triangleOffset < data.Length; triangleOffset += 18)
        {
            PositionKey first = ReadPositionKey(data, triangleOffset);
            PositionKey second = ReadPositionKey(data, triangleOffset + 6);
            PositionKey third = ReadPositionKey(data, triangleOffset + 12);
            IncrementEdge(edgeUseCounts, new EdgeKey(first, second));
            IncrementEdge(edgeUseCounts, new EdgeKey(second, third));
            IncrementEdge(edgeUseCounts, new EdgeKey(third, first));
        }

        Assert.NotEmpty(edgeUseCounts);
        Assert.All(edgeUseCounts.Values, count => Assert.Equal(2, count));
    }

    [Fact]
    public void DirectionalArrowTips_MapAllAxesToClassicCubeFaceColors()
    {
        WidgetVertex[] vertices = ReadVertices(
            RenderCube.DirectionalArrowVertexData);

        AssertTipColors(
            vertices.Where(vertex => vertex.Position.X > 0.759f),
            color => color.X > 0f && color.Y == 0f && Near(color.X, color.Z),
            "+X should use the Classic Right-face magenta hue.");
        AssertTipColors(
            vertices.Where(vertex => vertex.Position.X < -0.759f),
            color => color.X == 0f && color.Y > 0f && Near(color.Y, color.Z),
            "-X should use the Classic Left-face cyan hue.");
        AssertTipColors(
            vertices.Where(vertex => vertex.Position.Y > 0.759f),
            color => color.X == 0f && color.Y > 0f && color.Z > color.Y &&
                Near(color.Y / color.Z, 0.35f),
            "+Y should use the Classic Top-face blue hue.");
        AssertTipColors(
            vertices.Where(vertex => vertex.Position.Y < -0.759f),
            color => color.Z == 0f && color.X > color.Y && color.Y > 0f &&
                Near(color.Y / color.X, 0.82f),
            "-Y should use the Classic Bottom-face yellow hue.");
        AssertTipColors(
            vertices.Where(vertex => vertex.Position.Z > 0.759f),
            color => color.X > 0f && color.Y == 0f && color.Z == 0f,
            "+Z should use the Classic Front-face red hue.");
        AssertTipColors(
            vertices.Where(vertex => vertex.Position.Z < -0.759f),
            color => color.X == 0f && color.Y > 0f && color.Z == 0f,
            "-Z should use the Classic Back-face green hue.");
    }

    [Fact]
    public void OrientationWidgetMode_DefaultsToClassicAndRejectsRenderModeCoupling()
    {
        Assert.Equal(1, OrientationWidgetPresentation.MinimumSizeLevel);
        Assert.Equal(5, OrientationWidgetPresentation.MaximumSizeLevel);
        Assert.Equal(3, OrientationWidgetPresentation.DefaultSizeLevel);
        Assert.Equal(1, OrientationWidgetPresentation.NormalizeSizeLevel(0));
        Assert.Equal(3, OrientationWidgetPresentation.NormalizeSizeLevel(3));
        Assert.Equal(5, OrientationWidgetPresentation.NormalizeSizeLevel(6));
        Assert.Equal(
            OrientationWidgetMode.Classic,
            OrientationWidgetPresentation.DefaultMode);
        Assert.True(OrientationWidgetPresentation.TryParse(
            " Classic ",
            out OrientationWidgetMode classic));
        Assert.Equal(OrientationWidgetMode.Classic, classic);
        Assert.True(OrientationWidgetPresentation.TryParse(
            "directional arrows",
            out OrientationWidgetMode arrows));
        Assert.Equal(OrientationWidgetMode.DirectionalArrows, arrows);
        Assert.False(OrientationWidgetPresentation.TryParse(
            "Match Render Mode",
            out OrientationWidgetMode rejected));
        Assert.Equal(OrientationWidgetMode.Classic, rejected);
        Assert.False(OrientationWidgetPresentation.TryParse(null, out _));
        Assert.True(OrientationWidgetPresentation.SupportsFacePicking(classic));
        Assert.False(OrientationWidgetPresentation.SupportsFacePicking(arrows));
        Assert.Equal(
            "Directional Arrows",
            OrientationWidgetPresentation.ToSettingValue(arrows));
    }

    [Theory]
    [InlineData(CanonicalCameraView.Front)]
    [InlineData(CanonicalCameraView.Back)]
    [InlineData(CanonicalCameraView.Left)]
    [InlineData(CanonicalCameraView.Right)]
    [InlineData(CanonicalCameraView.Top)]
    [InlineData(CanonicalCameraView.Bottom)]
    public void FaceResolver_RecognizesAllCanonicalViews(CanonicalCameraView expected)
    {
        CameraOrientation orientation = CameraOrientation.ForCanonicalView(expected);

        Assert.Equal(expected, OrientationFaceResolver.GetNearestFace(orientation));
    }

    [Fact]
    public void FaceResolver_IgnoresRollAndUsesOnlyGazeDirection()
    {
        CameraOrientation upright = CameraOrientation.LookToward(
            -Vector3.UnitZ,
            Vector3.UnitY);
        CameraOrientation rolledNinetyDegrees = CameraOrientation.LookToward(
            -Vector3.UnitZ,
            Vector3.UnitX);

        Assert.NotEqual(upright.Up, rolledNinetyDegrees.Up);
        Assert.Equal(
            CanonicalCameraView.Front,
            OrientationFaceResolver.GetNearestFace(upright));
        Assert.Equal(
            CanonicalCameraView.Front,
            OrientationFaceResolver.GetNearestFace(rolledNinetyDegrees));
    }

    private static WidgetVertex[] ReadVertices(ReadOnlySpan<float> data)
    {
        var vertices = new WidgetVertex[data.Length / 6];
        for (int offset = 0, index = 0; offset < data.Length; offset += 6, index++)
        {
            vertices[index] = new WidgetVertex(
                new Vector3(data[offset], data[offset + 1], data[offset + 2]),
                new Vector3(data[offset + 3], data[offset + 4], data[offset + 5]));
        }

        return vertices;
    }

    private static void AssertTipColors(
        IEnumerable<WidgetVertex> vertices,
        Func<Vector3, bool> predicate,
        string message)
    {
        WidgetVertex[] tipVertices = vertices.ToArray();
        Assert.NotEmpty(tipVertices);
        Assert.All(tipVertices, vertex => Assert.True(predicate(vertex.Color), message));
    }

    private static bool Near(float actual, float expected) =>
        MathF.Abs(actual - expected) <= 1e-5f;

    private static PositionKey ReadPositionKey(ReadOnlySpan<float> data, int offset) => new(
        BitConverter.SingleToInt32Bits(data[offset]),
        BitConverter.SingleToInt32Bits(data[offset + 1]),
        BitConverter.SingleToInt32Bits(data[offset + 2]));

    private static void IncrementEdge(IDictionary<EdgeKey, int> counts, EdgeKey edge) =>
        counts[edge] = counts.TryGetValue(edge, out int count) ? count + 1 : 1;

    private readonly record struct WidgetVertex(Vector3 Position, Vector3 Color);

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
