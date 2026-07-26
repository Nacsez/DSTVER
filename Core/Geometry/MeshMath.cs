// File: MeshMath.cs
using System;
using System.Collections.Generic;
using System.Numerics;

namespace DSTVER.Core.Geometry
{
    /// <summary>
    /// MeshMath: boolean subtractions, planar cuts, extrusions, etc.
    /// </summary>
    public static class MeshMath
    {
        private const float Epsilon = 1e-6f;

        /// <summary>
        /// Subtract mesh B from mesh A ? returns a new Mesh.
        /// </summary>
        public static Mesh BooleanSubtract(Mesh a, Mesh b)
        {
            throw new NotImplementedException("BooleanSubtract is not implemented in this version.");
        }

        /// <summary>
        /// Cut a mesh by an infinite plane, keeping only the side where
        /// dot((P - planePoint), planeNormal) >= 0.
        /// The resulting mesh is open at the cut boundary.
        /// </summary>
        public static Mesh PlaneCut(Mesh mesh, Vector3 planePoint, Vector3 planeNormal)
        {
            var output = new Mesh();
            if (planeNormal.LengthSquared() <= Epsilon)
            {
                return output;
            }

            planeNormal = Vector3.Normalize(planeNormal);
            var triangles = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
            if (triangles.Count < 3)
            {
                return output;
            }

            for (int t = 0; t <= triangles.Count - 3; t += 3)
            {
                Vector3 v0 = mesh.Vertices[triangles[t]];
                Vector3 v1 = mesh.Vertices[triangles[t + 1]];
                Vector3 v2 = mesh.Vertices[triangles[t + 2]];

                float d0 = SignedDistance(v0, planePoint, planeNormal);
                float d1 = SignedDistance(v1, planePoint, planeNormal);
                float d2 = SignedDistance(v2, planePoint, planeNormal);

                ClipTriangleByPlane(v0, d0, v1, d1, v2, d2, planePoint, planeNormal, output);
            }

            return output;
        }

        /// <summary>
        /// Extrude a flat mesh along its vertex normals by 'distance',
        /// capping the ends. Useful to turn a polygonal sheet into a block.
        /// </summary>
        public static Mesh Extrude(Mesh mesh, float distance)
        {
            throw new NotImplementedException("Extrude is not implemented in this version.");
        }

        /// <summary>
        /// Signed distance from point to plane.
        /// </summary>
        public static float SignedDistance(Vector3 point, Vector3 planePoint, Vector3 planeNormal)
        {
            return Vector3.Dot(point - planePoint, planeNormal);
        }

        private static void ClipTriangleByPlane(
            Vector3 v0,
            float d0,
            Vector3 v1,
            float d1,
            Vector3 v2,
            float d2,
            Vector3 planePoint,
            Vector3 planeNormal,
            Mesh output)
        {
            var inside = new List<(Vector3 v, float d)>(3);
            var outside = new List<(Vector3 v, float d)>(3);

            ClassifyVertex(v0, d0, inside, outside);
            ClassifyVertex(v1, d1, inside, outside);
            ClassifyVertex(v2, d2, inside, outside);

            if (inside.Count == 0)
            {
                return;
            }

            if (inside.Count == 3)
            {
                AddTriangle(output, inside[0].v, inside[1].v, inside[2].v);
                return;
            }

            if (inside.Count == 1 && outside.Count == 2)
            {
                Vector3 a = inside[0].v;
                Vector3 i0 = IntersectEdgeWithPlane(inside[0].v, outside[0].v, planePoint, planeNormal);
                Vector3 i1 = IntersectEdgeWithPlane(inside[0].v, outside[1].v, planePoint, planeNormal);
                AddTriangle(output, a, i0, i1);
                return;
            }

            if (inside.Count == 2 && outside.Count == 1)
            {
                Vector3 a = inside[0].v;
                Vector3 b = inside[1].v;
                Vector3 i0 = IntersectEdgeWithPlane(inside[0].v, outside[0].v, planePoint, planeNormal);
                Vector3 i1 = IntersectEdgeWithPlane(inside[1].v, outside[0].v, planePoint, planeNormal);

                AddTriangle(output, a, b, i1);
                AddTriangle(output, a, i1, i0);
            }
        }

        private static void ClassifyVertex(
            Vector3 vertex,
            float distance,
            List<(Vector3 v, float d)> inside,
            List<(Vector3 v, float d)> outside)
        {
            if (distance >= -Epsilon)
            {
                inside.Add((vertex, distance));
            }
            else
            {
                outside.Add((vertex, distance));
            }
        }

        private static Vector3 IntersectEdgeWithPlane(Vector3 a, Vector3 b, Vector3 planePoint, Vector3 planeNormal)
        {
            Vector3 ab = b - a;
            float denominator = Vector3.Dot(planeNormal, ab);
            if (Math.Abs(denominator) <= Epsilon)
            {
                return a;
            }

            float t = Vector3.Dot(planeNormal, planePoint - a) / denominator;
            t = Math.Clamp(t, 0f, 1f);
            return a + ab * t;
        }

        private static void AddTriangle(Mesh mesh, Vector3 a, Vector3 b, Vector3 c)
        {
            int ia = mesh.Vertices.Count;
            mesh.Vertices.Add(a);
            int ib = mesh.Vertices.Count;
            mesh.Vertices.Add(b);
            int ic = mesh.Vertices.Count;
            mesh.Vertices.Add(c);

            mesh.Indices.Add(ia);
            mesh.Indices.Add(ib);
            mesh.Indices.Add(ic);

            mesh.Triangles.Add(ia);
            mesh.Triangles.Add(ib);
            mesh.Triangles.Add(ic);
        }
    }
}
