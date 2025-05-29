// MeshIO.cs
using DSTVER.Utilities;                   // for your Mesh class
using System;
using System.IO;
using System.Numerics;            // or OpenTK.Mathematics.Vector3 if you switch

namespace DSTVER
{
    public static class MeshIO
    {
        /// <summary>
        /// Exports the given mesh as an ASCII STL file.
        /// </summary>
        public static void ExportAsStl(Mesh mesh, string filePath)
        {
            using var sw = new StreamWriter(filePath);
            sw.WriteLine("solid Export");
            var verts = mesh.Vertices;
            var tris = mesh.Triangles;
            for (int i = 0; i < tris.Count; i += 3)
            {
                var v1 = verts[tris[i + 0]];
                var v2 = verts[tris[i + 1]];
                var v3 = verts[tris[i + 2]];
                // compute normal
                var edge1 = v2 - v1;
                var edge2 = v3 - v1;
                var normal = Vector3.Normalize(Vector3.Cross(edge1, edge2));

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
        /// Stub for STEP export.  Implement STEP writing here or plug in a library.
        /// </summary>
        public static void ExportAsStep(Mesh mesh, string filePath)
        {
            // TODO: implement STEP (ISO 10303) export.
            throw new NotImplementedException("STEP export not yet implemented.");
        }
    }
}
