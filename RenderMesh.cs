// RenderMesh.cs
using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL;

namespace DSTVER
{
    /// <summary>
    /// Manages one mesh instance in GL: builds from your profile data,
    /// uploads to a VAO/VBO/EBO, and draws with DrawElements.
    /// </summary>
    public class RenderMesh : IDisposable
    {
        int _vao, _vbo, _ebo;
        int _indexCount;

        /// <summary>
        /// Build the mesh for a given profile code ('I','L','U', etc.) and dimensions.
        /// </summary>
        public void BuildProfileMesh(
            string profileCode,
            float length,
            float webThickness,
            float flangeWidth,
            float profileHeight,
            float flangeThickness)
        {
            // 1) Get your flat float[] from ProfileRender
            (float[] rawVerts, int vertCount) =
                ProfileRender.CalculateVerticesCount
                             .RenderProfile(
                                profileCode,
                                length,
                                webThickness,
                                flangeWidth,
                                profileHeight,
                                flangeThickness
                             );

            // 2) Extract just the XYZ positions
            var positions = new List<Vector3d>(vertCount);
            for (int i = 0; i < vertCount; i++)
            {
                int o = 6 * i;
                positions.Add(new Vector3d(
                    rawVerts[o + 0],
                    rawVerts[o + 1],
                    rawVerts[o + 2]
                ));
            }

            // 3) Build a simple index list (every 3 verts = one triangle)
            var indices = new List<int>(vertCount);
            for (int i = 0; i < vertCount; i++)
                indices.Add(i);

            // 4) --- Call into your geometry utilities here ---
            // Mesh mesh = BuildMesh.CompileFromData(positions, indices);
            // (float[] vBuf, int[] iBuf) = BuildMesh.RecompileToBuffers(mesh);

            // For now, we’ll pretend rawVerts is our vBuf and indices is iBuf:
            float[] vBuf = rawVerts;
            int[] iBuf = indices.ToArray();

            // 5) Upload to GL
            if (_vao != 0)   // clean up old
                DisposeBuffers();

            _indexCount = iBuf.Length;

            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            _ebo = GL.GenBuffer();

            GL.BindVertexArray(_vao);

            // vertex + color interleaved: 6 floats per vertex
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer,
                          vBuf.Length * sizeof(float),
                          vBuf,
                          BufferUsageHint.StaticDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
            GL.BufferData(BufferTarget.ElementArrayBuffer,
                          iBuf.Length * sizeof(int),
                          iBuf,
                          BufferUsageHint.StaticDraw);

            // layout location 0 = position (vec3)
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0,
                                   3,
                                   VertexAttribPointerType.Float,
                                   false,
                                   6 * sizeof(float),
                                   0);

            // layout location 1 = color (vec3)
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1,
                                   3,
                                   VertexAttribPointerType.Float,
                                   false,
                                   6 * sizeof(float),
                                   3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        /// <summary>
        /// Draws the mesh (assumes your shader is already bound).
        /// </summary>
        public void Draw()
        {
            GL.BindVertexArray(_vao);
            GL.DrawElements(
                PrimitiveType.Triangles,
                _indexCount,
                DrawElementsType.UnsignedInt,
                0
            );
            GL.BindVertexArray(0);
        }

        void DisposeBuffers()
        {
            if (_ebo != 0) GL.DeleteBuffer(_ebo);
            if (_vbo != 0) GL.DeleteBuffer(_vbo);
            if (_vao != 0) GL.DeleteVertexArray(_vao);
            _ebo = _vbo = _vao = 0;
        }

        public void Dispose()
        {
            DisposeBuffers();
            GC.SuppressFinalize(this);
        }
    }
}
