// File: MeshMath.cs
using System;
using System.Collections.Generic;
using System.Numerics;
using DSTVER.Utilities;

namespace DSTVER.Utilities
{
    /// <summary>
    /// MeshMath: boolean subtractions, planar cuts, extrusions, etc.
    /// </summary>
    public static class MeshMath
    {
        /// <summary>
        /// Subtract mesh B from mesh A → returns a new Mesh.
        /// TODO: Port only the triangle-split + re-triangulate logic you need.
        /// </summary>
        public static Mesh BooleanSubtract(Mesh a, Mesh b)
        {
            // 1) Compute intersection edges between A and B
            // 2) Cut triangles along those loops
            // 3) Discard pieces inside B
            // 4) Stitch the boundary loops
            throw new NotImplementedException("BooleanSubtract: implement your CSG routine here");
        }

        /// <summary>
        /// Cut a mesh by an infinite plane, keeping only the side where
        /// dot((P - planePoint), planeNormal) >= 0.
        /// </summary>
        public static Mesh PlaneCut(Mesh mesh, Vector3 planePoint, Vector3 planeNormal)
        {
            var output = new Mesh();
            planeNormal = Vector3.Normalize(planeNormal);

            for (int t = 0; t < mesh.Indices.Count; t += 3)
            {
                // get the three vertices of this triangle
                Vector3 v0 = mesh.Vertices[mesh.Indices[t + 0]];
                Vector3 v1 = mesh.Vertices[mesh.Indices[t + 1]];
                Vector3 v2 = mesh.Vertices[mesh.Indices[t + 2]];

                float d0 = SignedDistance(v0, planePoint, planeNormal);
                float d1 = SignedDistance(v1, planePoint, planeNormal);
                float d2 = SignedDistance(v2, planePoint, planeNormal);

                // TODO: if all di >= 0, keep triangle; if all di < 0, discard;
                // else, compute clipped poly (3→4 verts) and re-triangulate.
            }

            return output;
        }

        /// <summary>
        /// Extrude a flat mesh along its vertex normals by 'distance',
        /// capping the ends. Useful to turn a polygonal sheet into a block.
        /// </summary>
        public static Mesh Extrude(Mesh mesh, float distance)
        {
            // 1) Compute or supply per-vertex normals
            // 2) For each vertex, compute v' = v + normal * distance
            // 3) Build side faces between original and extruded rim
            // 4) Cap front and back with original mesh and its reversed copy
            throw new NotImplementedException("Extrude: implement your extrusion here");
        }

        /// <summary>
        /// Signed distance from point to plane.
        /// </summary>
        public static float SignedDistance(Vector3 point, Vector3 planePoint, Vector3 planeNormal)
        {
            return Vector3.Dot(point - planePoint, planeNormal);
        }

        // TODO: Add helpers for:
        //  - LineSegmentPlaneIntersection
        //  - TrianglesToMesh (to pack newly generated triangles into a Mesh)
        //  - Loop stitching, fan triangulation, etc.
    }
}
