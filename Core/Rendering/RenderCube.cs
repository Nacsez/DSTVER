using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL;
using System;

namespace DSTVER.Core.Rendering
{
    public class RenderCube : IDisposable
    {
        private int _vao, _vbo, _ebo;
        private int _indexCount;
        private int _controlWidth;
        private int _controlHeight;

        // Define face orientations (in degrees)
        private readonly (float X, float Y)[] _faceOrientations = new[]
        {
            (0f, 0f),    // Front
            (180f, 0f),  // Back
            (0f, 90f),   // Top
            (0f, -90f),  // Bottom
            (90f, 0f),   // Right
            (-90f, 0f)   // Left
        };

        // Face normals for intersection testing
        private readonly Vector3[] _faceNormals = new[]
        {
            new Vector3(0, 0, 1),   // Front
            new Vector3(0, 0, -1),  // Back
            new Vector3(0, 1, 0),   // Top
            new Vector3(0, -1, 0),  // Bottom
            new Vector3(1, 0, 0),   // Right
            new Vector3(-1, 0, 0)   // Left
        };

        // Cube vertices (position + color)
        private readonly float[] _vertices = new float[]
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

        // Indices for each face (2 triangles per face)
        private readonly uint[] _indices = new uint[]
        {
            0, 1, 2, 2, 3, 0,     // Front
            4, 5, 6, 6, 7, 4,     // Back
            8, 9, 10, 10, 11, 8,  // Top
            12, 13, 14, 14, 15, 12, // Bottom
            16, 17, 18, 18, 19, 16, // Right
            20, 21, 22, 22, 23, 20  // Left
        };

        public RenderCube(int controlWidth, int controlHeight)
        {
            _controlWidth = controlWidth;
            _controlHeight = controlHeight;
            InitializeBuffers();
        }

        private void InitializeBuffers()
        {
            _indexCount = _indices.Length;

            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            _ebo = GL.GenBuffer();

            GL.BindVertexArray(_vao);

            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, _vertices.Length * sizeof(float), _vertices, BufferUsageHint.StaticDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
            GL.BufferData(BufferTarget.ElementArrayBuffer, _indices.Length * sizeof(uint), _indices, BufferUsageHint.StaticDraw);

            // Position attribute
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 0);

            // Color attribute
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 3 * sizeof(float));

            GL.BindVertexArray(0);
        }

        public void Draw()
        {
            GL.BindVertexArray(_vao);
            GL.DrawElements(PrimitiveType.Triangles, _indexCount, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }

        public void UpdateControlSize(int width, int height)
        {
            _controlWidth = width;
            _controlHeight = height;
        }

        public bool IsPointInside(Vector2 point)
        {
            // Convert point to normalized coordinates relative to the cube viewport
            int cubeSize = 150;
            int margin = 10;
            int x0 = _controlWidth - cubeSize - margin;
            int y0 = _controlHeight - cubeSize - margin;

            // Check if point is within the cube viewport
            return point.X >= x0 && point.X <= x0 + cubeSize &&
                   point.Y >= y0 && point.Y <= y0 + cubeSize;
        }

        public int GetFaceAtPoint(Vector2 point)
        {
            // Convert point to normalized coordinates relative to the cube viewport
            int cubeSize = 150;
            int margin = 10;
            int x0 = _controlWidth - cubeSize - margin;
            int y0 = _controlHeight - cubeSize - margin;

            // Convert to normalized device coordinates (-1 to 1)
            Vector2 normalizedPoint = new Vector2(
                (point.X - x0) / cubeSize * 2 - 1,
                -((point.Y - y0) / cubeSize * 2 - 1)
            );

            // Create ray from camera to point
            Vector3 rayDir = new Vector3(normalizedPoint.X, normalizedPoint.Y, -1.0f);
            rayDir = Vector3.Normalize(rayDir);

            // Test intersection with each face
            float bestT = float.MaxValue;
            int bestFace = -1;

            for (int i = 0; i < 6; i++)
            {
                float t = Vector3.Dot(_faceNormals[i], rayDir);
                if (Math.Abs(t) > 0.0001f)
                {
                    float d = 0.5f; // Half cube size
                    float t0 = d / t;
                    if (t0 > 0 && t0 < bestT)
                    {
                        Vector3 intersection = rayDir * t0;
                        // Check if intersection is within face bounds
                        if (IsPointOnFace(intersection, i))
                        {
                            bestT = t0;
                            bestFace = i;
                        }
                    }
                }
            }

            return bestFace;
        }

        private bool IsPointOnFace(Vector3 point, int face)
        {
            // Check if point is within face bounds
            switch (face)
            {
                case 0: // Front
                case 1: // Back
                    return Math.Abs(point.X) <= 0.5f && Math.Abs(point.Y) <= 0.5f;
                case 2: // Top
                case 3: // Bottom
                    return Math.Abs(point.X) <= 0.5f && Math.Abs(point.Z) <= 0.5f;
                case 4: // Right
                case 5: // Left
                    return Math.Abs(point.Y) <= 0.5f && Math.Abs(point.Z) <= 0.5f;
                default:
                    return false;
            }
        }

        public (float X, float Y) GetFaceOrientation(int face)
        {
            if (face >= 0 && face < _faceOrientations.Length)
            {
                return _faceOrientations[face];
            }
            return (0f, 0f);
        }

        public void Dispose()
        {
            if (_ebo != 0) GL.DeleteBuffer(_ebo);
            if (_vbo != 0) GL.DeleteBuffer(_vbo);
            if (_vao != 0) GL.DeleteVertexArray(_vao);
            _ebo = _vbo = _vao = 0;
        }
    }
} 