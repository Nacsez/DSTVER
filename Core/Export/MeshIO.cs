// MeshIO.cs
using DSTVER.Core.Geometry;
using System;
using System.IO;
using System.Numerics;            // or OpenTK.Mathematics.Vector3 if you switch

namespace DSTVER.Core.Export
{
    public static partial class MeshIO
    {
        /// <summary>
        /// Legacy direct ASCII STL writer. This API bypasses canonical export preflight.
        /// </summary>
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static void ExportAsStl(Mesh mesh, string filePath)
        {
            ArgumentNullException.ThrowIfNull(mesh);
            ArgumentNullException.ThrowIfNull(filePath);

            using var sw = new StreamWriter(filePath);
            sw.WriteLine("solid Export");
            var verts = mesh.Vertices;
            var tris = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int i1 = tris[i + 0];
                int i2 = tris[i + 1];
                int i3 = tris[i + 2];
                if (i1 < 0 || i2 < 0 || i3 < 0 || i1 >= verts.Count || i2 >= verts.Count || i3 >= verts.Count)
                {
                    continue;
                }

                var v1 = verts[i1];
                var v2 = verts[i2];
                var v3 = verts[i3];
                // compute normal
                var edge1 = v2 - v1;
                var edge2 = v3 - v1;
                var cross = Vector3.Cross(edge1, edge2);
                var normal = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.Zero;

                sw.WriteLine($"  facet normal {normal.X} {normal.Y} {normal.Z}");
                sw.WriteLine("    outer loop");
                sw.WriteLine($"      vertex {v1.X} {v1.Y} {v1.Z}");
                sw.WriteLine($"      vertex {v2.X} {v2.Y} {v2.Z}");
                sw.WriteLine($"      vertex {v3.X} {v3.Y} {v3.Z}");
                sw.WriteLine("    endloop");
                sw.WriteLine("  endfacet");
            }
            sw.WriteLine("endsolid Export");
        }

        /// <summary>
        /// Developer-experimental wire-only STEP writer. This is not a solid CAD export.
        /// </summary>
        [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
        public static void ExportAsStep(Mesh mesh, string filePath)
        {
            MeshIO.Step.Export(mesh, filePath);
        }
    }
}
