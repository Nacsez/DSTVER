// File: BuildMesh.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;    // or OpenTK.Mathematics if you prefer

namespace DSTVER.Core.Geometry
{
    /// <summary>
    /// Simple triangle‐mesh container: positions + 3-index triangles.
    /// </summary>
    public class Mesh
    {
        // World-space boundary pairs emitted by the developed cylindrical surface builder.
        internal Dictionary<int, Vector3[]> DevelopedContourEdges { get; } = new();
        // Source inspection must reconstruct AK/IK arcs at the detail actually accepted by the mesh validator.
        internal Dictionary<int,int> PlaneBoreSegments { get; } = new();
        internal int? ContourArcSegments { get; set; }
        public List<Vector3> Vertices { get; set; }
        public List<int> Indices { get; set; }
                /// <summary>Triangle index list (3 indices per triangle).</summary>
        public List<int> Triangles { get; } = new List<int>();

        public Mesh()
        {
            Vertices = new List<Vector3>();
            Indices = new List<int>();
        }
    }

    /// <summary>
    /// BuildMesh: import/export your GPU buffers to/from Mesh.
    /// </summary>
    public static class BuildMesh
    {
        /// <summary>
        /// Create a Mesh from flat arrays of positions + indices.
        /// vertexData: [x,y,z, x,y,z, …]
        /// indexData:  [i0,i1,i2, i3,i4,i5, …]
        /// </summary>
        public static Mesh CompileFromRaw(float[] vertexData, int[] indexData)
        {
            if (vertexData.Length % 3 != 0)
                throw new ArgumentException("vertexData length must be multiple of 3");

            var mesh = new Mesh();
            for (int i = 0; i < vertexData.Length; i += 3)
                mesh.Vertices.Add(new Vector3(
                    vertexData[i + 0],
                    vertexData[i + 1],
                    vertexData[i + 2]));

            mesh.Indices.AddRange(indexData);
            mesh.Triangles.AddRange(indexData);
            return mesh;
        }
        /// <summary>
        /// Creates a new Mesh from raw vertex positions and triangle indices.
        /// </summary>
        public static Mesh CompileFromData(IEnumerable<Vector3> positions, IEnumerable<int> triangles)
        {
            var mesh = new Mesh();
            mesh.Vertices.AddRange(positions);
            var triangleList = triangles as ICollection<int> ?? triangles.ToArray();
            mesh.Triangles.AddRange(triangleList);
            mesh.Indices.AddRange(triangleList);
            return mesh;
        }
        /// <summary>
        /// Flatten Mesh back to GPU-style arrays.
        /// </summary>
        public static void RecompileToRaw(Mesh mesh, out float[] vertexData, out int[] indexData)
        {
            int vcount = mesh.Vertices.Count;
            vertexData = new float[vcount * 3];
            for (int i = 0; i < vcount; i++)
            {
                var p = mesh.Vertices[i];
                vertexData[3 * i + 0] = p.X;
                vertexData[3 * i + 1] = p.Y;
                vertexData[3 * i + 2] = p.Z;
            }

            var indicesSource = mesh.Indices.Count > 0 ? mesh.Indices : mesh.Triangles;
            indexData = indicesSource.ToArray();
        }

        /// <summary>
        /// Apply a uniform translation to all vertices.
        /// </summary>
        public static void Translate(Mesh mesh, Vector3 offset)
        {
            for (int i = 0; i < mesh.Vertices.Count; i++)
                mesh.Vertices[i] += offset;
        }

        /// <summary>
        /// Scale all vertices around the origin.
        /// </summary>
        public static void Scale(Mesh mesh, Vector3 scale)
        {
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                var v = mesh.Vertices[i];
                mesh.Vertices[i] = new Vector3(v.X * scale.X, v.Y * scale.Y, v.Z * scale.Z);
            }
        }

        // TODO: Add any other helpers you need for buffer creation,
        //       normal generation, bounding volumes, etc.
    }
}
