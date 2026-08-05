using OpenTK.Graphics.OpenGL;

namespace DSTVER.Core.Rendering
{
    /// <summary>
    /// OpenGL resources for the orientation widget. The classic cube is retained
    /// byte-for-byte visually, while the directional option uses solid model-space
    /// arrows that rotate under the same camera transform as the cube.
    /// </summary>
    public sealed class RenderCube : IDisposable
    {
        private int cubeVao;
        private int cubeVbo;
        private int cubeEbo;
        private int arrowVao;
        private int arrowVbo;

        private static readonly float[] CubeVertices =
        [
            // Front face (red)
            -0.5f, -0.5f,  0.5f,  1.0f, 0.0f, 0.0f,
             0.5f, -0.5f,  0.5f,  1.0f, 0.0f, 0.0f,
             0.5f,  0.5f,  0.5f,  1.0f, 0.0f, 0.0f,
            -0.5f,  0.5f,  0.5f,  1.0f, 0.0f, 0.0f,

            // Back face (green)
            -0.5f, -0.5f, -0.5f,  0.0f, 1.0f, 0.0f,
             0.5f, -0.5f, -0.5f,  0.0f, 1.0f, 0.0f,
             0.5f,  0.5f, -0.5f,  0.0f, 1.0f, 0.0f,
            -0.5f,  0.5f, -0.5f,  0.0f, 1.0f, 0.0f,

            // Top face (blue)
            -0.5f,  0.5f, -0.5f,  0.0f, 0.0f, 1.0f,
             0.5f,  0.5f, -0.5f,  0.0f, 0.0f, 1.0f,
             0.5f,  0.5f,  0.5f,  0.0f, 0.0f, 1.0f,
            -0.5f,  0.5f,  0.5f,  0.0f, 0.0f, 1.0f,

            // Bottom face (yellow)
            -0.5f, -0.5f, -0.5f,  1.0f, 1.0f, 0.0f,
             0.5f, -0.5f, -0.5f,  1.0f, 1.0f, 0.0f,
             0.5f, -0.5f,  0.5f,  1.0f, 1.0f, 0.0f,
            -0.5f, -0.5f,  0.5f,  1.0f, 1.0f, 0.0f,

            // Right face (magenta)
             0.5f, -0.5f, -0.5f,  1.0f, 0.0f, 1.0f,
             0.5f,  0.5f, -0.5f,  1.0f, 0.0f, 1.0f,
             0.5f,  0.5f,  0.5f,  1.0f, 0.0f, 1.0f,
             0.5f, -0.5f,  0.5f,  1.0f, 0.0f, 1.0f,

            // Left face (cyan)
            -0.5f, -0.5f, -0.5f,  0.0f, 1.0f, 1.0f,
            -0.5f,  0.5f, -0.5f,  0.0f, 1.0f, 1.0f,
            -0.5f,  0.5f,  0.5f,  0.0f, 1.0f, 1.0f,
            -0.5f, -0.5f,  0.5f,  0.0f, 1.0f, 1.0f,
        ];

        private static readonly uint[] CubeIndices =
        [
            0, 1, 2, 2, 3, 0,
            4, 5, 6, 6, 7, 4,
            8, 9, 10, 10, 11, 8,
            12, 13, 14, 14, 15, 12,
            16, 17, 18, 18, 19, 16,
            20, 21, 22, 22, 23, 20
        ];

        private const float ArrowShaftStart = 0.08f;
        private const float ArrowShaftEnd = 0.48f;
        private const float ArrowHeadBase = 0.43f;
        private const float ArrowTip = 0.76f;
        private const float ArrowShaftRadius = 0.06f;
        private const float ArrowHeadRadius = 0.17f;

        // A fixed key light is baked into the vertex colors because render mode 0
        // intentionally bypasses the application's surface-lighting pipeline.
        // Facet-to-facet variation keeps the small gizmo visibly three-dimensional.
        private static readonly System.Numerics.Vector3 ArrowLightDirection =
            System.Numerics.Vector3.Normalize(new(-0.35f, 0.45f, 0.82f));

        private static readonly float[] ArrowVertices = CreateDirectionalArrowVertices();

        internal static ReadOnlySpan<float> DirectionalArrowVertexData => ArrowVertices;

        private static float[] CreateDirectionalArrowVertices()
        {
            List<float> vertices = new(capacity: 4 * 18 * 3 * 6);

            AddVolumetricArrow(
                vertices,
                System.Numerics.Vector3.UnitX,
                new(1.0f, 0.0f, 1.0f));
            AddVolumetricArrow(
                vertices,
                -System.Numerics.Vector3.UnitX,
                new(0.0f, 1.0f, 1.0f));
            AddVolumetricArrow(
                vertices,
                System.Numerics.Vector3.UnitY,
                new(0.0f, 0.35f, 1.0f));
            AddVolumetricArrow(
                vertices,
                -System.Numerics.Vector3.UnitY,
                new(1.0f, 0.82f, 0.0f));

            return vertices.ToArray();
        }

        private static void AddVolumetricArrow(
            List<float> vertices,
            System.Numerics.Vector3 axis,
            System.Numerics.Vector3 color)
        {
            // side x up points along axis, giving every arrow the same winding.
            System.Numerics.Vector3 side = System.Numerics.Vector3.Cross(
                System.Numerics.Vector3.UnitZ,
                axis);
            System.Numerics.Vector3 up = System.Numerics.Vector3.UnitZ;

            System.Numerics.Vector3 shaftStart = axis * ArrowShaftStart;
            System.Numerics.Vector3 shaftEnd = axis * ArrowShaftEnd;
            System.Numerics.Vector3 shaftSide = side * ArrowShaftRadius;
            System.Numerics.Vector3 shaftUp = up * ArrowShaftRadius;

            System.Numerics.Vector3 startPositivePositive = shaftStart + shaftSide + shaftUp;
            System.Numerics.Vector3 startNegativePositive = shaftStart - shaftSide + shaftUp;
            System.Numerics.Vector3 startNegativeNegative = shaftStart - shaftSide - shaftUp;
            System.Numerics.Vector3 startPositiveNegative = shaftStart + shaftSide - shaftUp;
            System.Numerics.Vector3 endPositivePositive = shaftEnd + shaftSide + shaftUp;
            System.Numerics.Vector3 endNegativePositive = shaftEnd - shaftSide + shaftUp;
            System.Numerics.Vector3 endNegativeNegative = shaftEnd - shaftSide - shaftUp;
            System.Numerics.Vector3 endPositiveNegative = shaftEnd + shaftSide - shaftUp;

            // Closed rectangular shaft: rear, front, +side, -side, +up, -up.
            AddQuad(vertices, startPositivePositive, startPositiveNegative,
                startNegativeNegative, startNegativePositive, color);
            AddQuad(vertices, endPositivePositive, endNegativePositive,
                endNegativeNegative, endPositiveNegative, color);
            AddQuad(vertices, startPositivePositive, endPositivePositive,
                endPositiveNegative, startPositiveNegative, color);
            AddQuad(vertices, startNegativePositive, startNegativeNegative,
                endNegativeNegative, endNegativePositive, color);
            AddQuad(vertices, startPositivePositive, startNegativePositive,
                endNegativePositive, endPositivePositive, color);
            AddQuad(vertices, startPositiveNegative, endPositiveNegative,
                endNegativeNegative, startNegativeNegative, color);

            // The square pyramid overlaps the shaft slightly. This avoids a seam
            // at small sizes while keeping both pieces closed from every view.
            System.Numerics.Vector3 headCenter = axis * ArrowHeadBase;
            System.Numerics.Vector3 headSide = side * ArrowHeadRadius;
            System.Numerics.Vector3 headUp = up * ArrowHeadRadius;
            System.Numerics.Vector3 headPositivePositive = headCenter + headSide + headUp;
            System.Numerics.Vector3 headNegativePositive = headCenter - headSide + headUp;
            System.Numerics.Vector3 headNegativeNegative = headCenter - headSide - headUp;
            System.Numerics.Vector3 headPositiveNegative = headCenter + headSide - headUp;
            System.Numerics.Vector3 tip = axis * ArrowTip;

            AddQuad(vertices, headPositivePositive, headPositiveNegative,
                headNegativeNegative, headNegativePositive, color);
            AddTriangle(vertices, headPositivePositive, tip, headPositiveNegative, color);
            AddTriangle(vertices, headNegativePositive, headNegativeNegative, tip, color);
            AddTriangle(vertices, headPositivePositive, headNegativePositive, tip, color);
            AddTriangle(vertices, headPositiveNegative, tip, headNegativeNegative, color);
        }

        private static void AddQuad(
            List<float> vertices,
            System.Numerics.Vector3 first,
            System.Numerics.Vector3 second,
            System.Numerics.Vector3 third,
            System.Numerics.Vector3 fourth,
            System.Numerics.Vector3 color)
        {
            AddTriangle(vertices, first, second, third, color);
            AddTriangle(vertices, first, third, fourth, color);
        }

        private static void AddTriangle(
            List<float> vertices,
            System.Numerics.Vector3 first,
            System.Numerics.Vector3 second,
            System.Numerics.Vector3 third,
            System.Numerics.Vector3 color)
        {
            System.Numerics.Vector3 normal = System.Numerics.Vector3.Normalize(
                System.Numerics.Vector3.Cross(second - first, third - first));
            float shade = 0.68f + (0.32f * MathF.Max(
                0f,
                System.Numerics.Vector3.Dot(normal, ArrowLightDirection)));
            System.Numerics.Vector3 shadedColor = color * shade;

            AddVertex(vertices, first, shadedColor);
            AddVertex(vertices, second, shadedColor);
            AddVertex(vertices, third, shadedColor);
        }

        private static void AddVertex(
            List<float> vertices,
            System.Numerics.Vector3 position,
            System.Numerics.Vector3 color)
        {
            vertices.Add(position.X);
            vertices.Add(position.Y);
            vertices.Add(position.Z);
            vertices.Add(color.X);
            vertices.Add(color.Y);
            vertices.Add(color.Z);
        }

        public RenderCube()
        {
            InitializeCubeBuffers();
            InitializeArrowBuffers();
        }

        private void InitializeCubeBuffers()
        {
            cubeVao = GL.GenVertexArray();
            cubeVbo = GL.GenBuffer();
            cubeEbo = GL.GenBuffer();

            GL.BindVertexArray(cubeVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, cubeVbo);
            GL.BufferData(
                BufferTarget.ArrayBuffer,
                CubeVertices.Length * sizeof(float),
                CubeVertices,
                BufferUsageHint.StaticDraw);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, cubeEbo);
            GL.BufferData(
                BufferTarget.ElementArrayBuffer,
                CubeIndices.Length * sizeof(uint),
                CubeIndices,
                BufferUsageHint.StaticDraw);
            ConfigureVertexAttributes();
            GL.BindVertexArray(0);
        }

        private void InitializeArrowBuffers()
        {
            arrowVao = GL.GenVertexArray();
            arrowVbo = GL.GenBuffer();

            GL.BindVertexArray(arrowVao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, arrowVbo);
            GL.BufferData(
                BufferTarget.ArrayBuffer,
                ArrowVertices.Length * sizeof(float),
                ArrowVertices,
                BufferUsageHint.StaticDraw);
            ConfigureVertexAttributes();
            GL.BindVertexArray(0);
        }

        private static void ConfigureVertexAttributes()
        {
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(
                0,
                3,
                VertexAttribPointerType.Float,
                false,
                6 * sizeof(float),
                0);
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(
                1,
                3,
                VertexAttribPointerType.Float,
                false,
                6 * sizeof(float),
                3 * sizeof(float));
        }

        public void DrawClassic()
        {
            GL.BindVertexArray(cubeVao);
            GL.DrawElements(
                PrimitiveType.Triangles,
                CubeIndices.Length,
                DrawElementsType.UnsignedInt,
                0);
            GL.BindVertexArray(0);
        }

        public void DrawDirectionalArrows()
        {
            GL.BindVertexArray(arrowVao);
            GL.DrawArrays(PrimitiveType.Triangles, 0, ArrowVertices.Length / 6);
            GL.BindVertexArray(0);
        }

        public void Dispose()
        {
            if (arrowVbo != 0) GL.DeleteBuffer(arrowVbo);
            if (arrowVao != 0) GL.DeleteVertexArray(arrowVao);
            if (cubeEbo != 0) GL.DeleteBuffer(cubeEbo);
            if (cubeVbo != 0) GL.DeleteBuffer(cubeVbo);
            if (cubeVao != 0) GL.DeleteVertexArray(cubeVao);
            arrowVbo = arrowVao = 0;
            cubeEbo = cubeVbo = cubeVao = 0;
        }
    }
}
