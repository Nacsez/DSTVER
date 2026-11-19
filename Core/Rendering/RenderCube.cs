using OpenTK.Graphics.OpenGL4;
using NumericsVector3 = System.Numerics.Vector3;

namespace DSTVER.Core.Rendering
{
    /// <summary>
    /// OpenGL resources for the orientation widget. <see cref="Draw"/> retains the
    /// original clickable cube presentation. The directional-arrow buffer is
    /// created lazily so the default cube path has no additional GPU allocation.
    /// </summary>
    public class RenderCube : IDisposable
    {
        private int _vao, _vbo, _ebo;
        private int _indexCount;
        private int _directionalArrowVao, _directionalArrowVbo;

        // Cube vertices (position + color). Keep these values byte-for-byte stable:
        // they are the established Classic cube appearance.
        private static readonly float[] CubeVertices =
        {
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
        };

        // Indices for each face (2 triangles per face). These are also part of the
        // Classic presentation compatibility contract.
        private static readonly uint[] CubeIndices =
        {
            0, 1, 2, 2, 3, 0,       // Front
            4, 5, 6, 6, 7, 4,       // Back
            8, 9, 10, 10, 11, 8,    // Top
            12, 13, 14, 14, 15, 12, // Bottom
            16, 17, 18, 18, 19, 16, // Right
            20, 21, 22, 22, 23, 20  // Left
        };

        private const float ArrowShaftStart = 0.08f;
        private const float ArrowShaftEnd = 0.48f;
        private const float ArrowHeadBase = 0.43f;
        private const float ArrowTip = 0.76f;
        private const float ArrowShaftRadius = 0.06f;
        private const float ArrowHeadRadius = 0.17f;

        // Render mode zero consumes vertex colors directly. Baked facet lighting
        // gives the small solid arrows readable volume without coupling the widget
        // to the part's render mode or overlay state.
        private static readonly NumericsVector3 ArrowLightDirection =
            NumericsVector3.Normalize(new(-0.35f, 0.45f, 0.82f));

        private static readonly float[] DirectionalArrowVertices =
            CreateDirectionalArrowVertices();

        internal static ReadOnlySpan<float> ClassicCubeVertexData => CubeVertices;

        internal static ReadOnlySpan<uint> ClassicCubeIndexData => CubeIndices;

        internal static ReadOnlySpan<float> DirectionalArrowVertexData =>
            DirectionalArrowVertices;

        public RenderCube()
        {
            InitializeBuffers();
        }

        private void InitializeBuffers()
        {
            _indexCount = CubeIndices.Length;

            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            _ebo = GL.GenBuffer();

            GL.BindVertexArray(_vao);

            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(
                BufferTarget.ArrayBuffer,
                CubeVertices.Length * sizeof(float),
                CubeVertices,
                BufferUsageHint.StaticDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
            GL.BufferData(
                BufferTarget.ElementArrayBuffer,
                CubeIndices.Length * sizeof(uint),
                CubeIndices,
                BufferUsageHint.StaticDraw);

            ConfigureVertexAttributes();
            GL.BindVertexArray(0);
        }

        private void EnsureDirectionalArrowBuffersInitialized()
        {
            if (_directionalArrowVao != 0)
            {
                return;
            }

            int vao = GL.GenVertexArray();
            int vbo = GL.GenBuffer();
            try
            {
                GL.BindVertexArray(vao);
                GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
                GL.BufferData(
                    BufferTarget.ArrayBuffer,
                    DirectionalArrowVertices.Length * sizeof(float),
                    DirectionalArrowVertices,
                    BufferUsageHint.StaticDraw);
                ConfigureVertexAttributes();
                GL.BindVertexArray(0);
                _directionalArrowVao = vao;
                _directionalArrowVbo = vbo;
            }
            catch
            {
                GL.BindVertexArray(0);
                if (vbo != 0) GL.DeleteBuffer(vbo);
                if (vao != 0) GL.DeleteVertexArray(vao);
                throw;
            }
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

        /// <summary>
        /// Draws the established Classic cube. This method deliberately retains the
        /// original name and indexed draw behavior used by the existing viewport.
        /// </summary>
        public void Draw()
        {
            GL.BindVertexArray(_vao);
            GL.DrawElements(
                PrimitiveType.Triangles,
                _indexCount,
                DrawElementsType.UnsignedInt,
                0);
            GL.BindVertexArray(0);
        }

        /// <summary>
        /// Draws six display-only arrows for model-space +X, -X, +Y, -Y, +Z, and -Z.
        /// The caller owns the orientation-widget MVP and render state.
        /// </summary>
        public void DrawDirectionalArrows()
        {
            EnsureDirectionalArrowBuffersInitialized();
            GL.BindVertexArray(_directionalArrowVao);
            GL.DrawArrays(
                PrimitiveType.Triangles,
                0,
                DirectionalArrowVertices.Length / 6);
            GL.BindVertexArray(0);
        }

        private static float[] CreateDirectionalArrowVertices()
        {
            var vertices = new List<float>(capacity: 6 * 18 * 3 * 6);
            AddVolumetricArrow(vertices, NumericsVector3.UnitX, new(1.0f, 0.0f, 1.0f));
            AddVolumetricArrow(vertices, -NumericsVector3.UnitX, new(0.0f, 1.0f, 1.0f));
            AddVolumetricArrow(vertices, NumericsVector3.UnitY, new(0.0f, 0.35f, 1.0f));
            AddVolumetricArrow(vertices, -NumericsVector3.UnitY, new(1.0f, 0.82f, 0.0f));
            AddVolumetricArrow(vertices, NumericsVector3.UnitZ, new(1.0f, 0.0f, 0.0f));
            AddVolumetricArrow(vertices, -NumericsVector3.UnitZ, new(0.0f, 1.0f, 0.0f));
            return vertices.ToArray();
        }

        private static void AddVolumetricArrow(
            List<float> vertices,
            NumericsVector3 axis,
            NumericsVector3 color)
        {
            // Choose a helper that cannot be parallel to the arrow, then build an
            // orthonormal frame where side x up points along the arrow axis. This
            // keeps the winding stable for all six axes, including +/-Z.
            NumericsVector3 helper = MathF.Abs(axis.Z) > 0.9f
                ? NumericsVector3.UnitY
                : NumericsVector3.UnitZ;
            NumericsVector3 side = NumericsVector3.Normalize(
                NumericsVector3.Cross(helper, axis));
            NumericsVector3 up = NumericsVector3.Normalize(
                NumericsVector3.Cross(axis, side));

            NumericsVector3 shaftStart = axis * ArrowShaftStart;
            NumericsVector3 shaftEnd = axis * ArrowShaftEnd;
            NumericsVector3 shaftSide = side * ArrowShaftRadius;
            NumericsVector3 shaftUp = up * ArrowShaftRadius;

            NumericsVector3 startPositivePositive = shaftStart + shaftSide + shaftUp;
            NumericsVector3 startNegativePositive = shaftStart - shaftSide + shaftUp;
            NumericsVector3 startNegativeNegative = shaftStart - shaftSide - shaftUp;
            NumericsVector3 startPositiveNegative = shaftStart + shaftSide - shaftUp;
            NumericsVector3 endPositivePositive = shaftEnd + shaftSide + shaftUp;
            NumericsVector3 endNegativePositive = shaftEnd - shaftSide + shaftUp;
            NumericsVector3 endNegativeNegative = shaftEnd - shaftSide - shaftUp;
            NumericsVector3 endPositiveNegative = shaftEnd + shaftSide - shaftUp;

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

            // The separately closed square pyramid overlaps the shaft slightly so
            // the two solid pieces have no visible gap at orientation-widget scale.
            NumericsVector3 headCenter = axis * ArrowHeadBase;
            NumericsVector3 headSide = side * ArrowHeadRadius;
            NumericsVector3 headUp = up * ArrowHeadRadius;
            NumericsVector3 headPositivePositive = headCenter + headSide + headUp;
            NumericsVector3 headNegativePositive = headCenter - headSide + headUp;
            NumericsVector3 headNegativeNegative = headCenter - headSide - headUp;
            NumericsVector3 headPositiveNegative = headCenter + headSide - headUp;
            NumericsVector3 tip = axis * ArrowTip;

            AddQuad(vertices, headPositivePositive, headPositiveNegative,
                headNegativeNegative, headNegativePositive, color);
            AddTriangle(vertices, headPositivePositive, tip, headPositiveNegative, color);
            AddTriangle(vertices, headNegativePositive, headNegativeNegative, tip, color);
            AddTriangle(vertices, headPositivePositive, headNegativePositive, tip, color);
            AddTriangle(vertices, headPositiveNegative, tip, headNegativeNegative, color);
        }

        private static void AddQuad(
            List<float> vertices,
            NumericsVector3 first,
            NumericsVector3 second,
            NumericsVector3 third,
            NumericsVector3 fourth,
            NumericsVector3 color)
        {
            AddTriangle(vertices, first, second, third, color);
            AddTriangle(vertices, first, third, fourth, color);
        }

        private static void AddTriangle(
            List<float> vertices,
            NumericsVector3 first,
            NumericsVector3 second,
            NumericsVector3 third,
            NumericsVector3 color)
        {
            NumericsVector3 normal = NumericsVector3.Normalize(
                NumericsVector3.Cross(second - first, third - first));
            float shade = 0.68f + (0.32f * MathF.Max(
                0f,
                NumericsVector3.Dot(normal, ArrowLightDirection)));
            NumericsVector3 shadedColor = color * shade;

            AddVertex(vertices, first, shadedColor);
            AddVertex(vertices, second, shadedColor);
            AddVertex(vertices, third, shadedColor);
        }

        private static void AddVertex(
            List<float> vertices,
            NumericsVector3 position,
            NumericsVector3 color)
        {
            vertices.Add(position.X);
            vertices.Add(position.Y);
            vertices.Add(position.Z);
            vertices.Add(color.X);
            vertices.Add(color.Y);
            vertices.Add(color.Z);
        }

        public void Dispose()
        {
            if (_directionalArrowVbo != 0) GL.DeleteBuffer(_directionalArrowVbo);
            if (_directionalArrowVao != 0) GL.DeleteVertexArray(_directionalArrowVao);
            if (_ebo != 0) GL.DeleteBuffer(_ebo);
            if (_vbo != 0) GL.DeleteBuffer(_vbo);
            if (_vao != 0) GL.DeleteVertexArray(_vao);
            _directionalArrowVbo = _directionalArrowVao = 0;
            _ebo = _vbo = _vao = 0;
        }
    }
}
