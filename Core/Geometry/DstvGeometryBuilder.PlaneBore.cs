using System.Numerics;
using LibTessDotNet;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    // A through bore between two planar skins can be built directly in the plane
    // chart. This also preserves other openings in a long, thin PR extrusion.
    private static Mesh? TryPlaneWallBore(Mesh stock, List<Vector2> ring, CancellationToken token)
    {
        if (SignedArea(ring) < 0) ring.Reverse();
        var walls = ring.Select(p => PlaneWallAt(stock, p)).ToArray();
        if (walls.Any(w => w is null)) return null;
        var lower = walls.Select(w => w!.Value.Low).ToArray();
        var upper = walls.Select(w => w!.Value.High).ToArray();

        var candidate = new Mesh { Vertices = [.. stock.Vertices] };
        var consumed = new HashSet<int>();
        if (!ReplaceSkin(lower, false) || !ReplaceSkin(upper, true)) return null;
        for (int i = 0; i < stock.Triangles.Count; i += 3)
            if (!consumed.Contains(i)) AddTriangle(candidate, stock.Triangles[i], stock.Triangles[i + 1], stock.Triangles[i + 2]);

        for (int i = 0; i < ring.Count; i++)
        {
            int j = (i + 1) % ring.Count;
            int a = candidate.Vertices.Count;
            candidate.Vertices.AddRange([new(ring[i], lower[i]), new(ring[j], lower[j]), new(ring[j], upper[j]), new(ring[i], upper[i])]);
            AddTriangle(candidate, a, a + 2, a + 1);
            AddTriangle(candidate, a, a + 3, a + 2);
        }
        return PrintableMeshTopologyValidator.Validate(candidate, cancellationToken: token).IsPrintable
            ? candidate : BspMeshBoolean.TryConformEdges(candidate, token);

        bool ReplaceSkin(float[] heights, bool top)
        {
            var a = new Vector3(ring[0], heights[0]);
            var b = new Vector3(ring[ring.Count / 3], heights[ring.Count / 3]);
            var c = new Vector3(ring[2 * ring.Count / 3], heights[2 * ring.Count / 3]);
            var normal = Vector3.Cross(b - a, c - a);
            if (Math.Abs(normal.Z) < 1e-7f) return false;
            float Height(Vector2 xy) => (float)(a.Z - ((double)normal.X * (xy.X - a.X) + (double)normal.Y * (xy.Y - a.Y)) / normal.Z);
            const float onPlane = .001f;
            if (ring.Where((p, i) => Math.Abs(Height(p) - heights[i]) > onPlane).Any()) return false;
            var tess = new Tess();
            var original = new Dictionary<Vector2, int>();
            for (int i = 0; i < stock.Triangles.Count; i += 3)
            {
                token.ThrowIfCancellationRequested();
                int[] indices = [stock.Triangles[i], stock.Triangles[i + 1], stock.Triangles[i + 2]];
                var points = indices.Select(k => stock.Vertices[k]).ToArray();
                var uv = points.Select(p => new Vector2(p.X, p.Y)).ToList();
                if (points.Where((p, j) => Math.Abs(p.Z - Height(uv[j])) > onPlane).Any() || (SignedArea(uv) > 0) != top) continue;
                consumed.Add(i);
                for (int j = 0; j < 3; j++) original[uv[j]] = indices[j];
                AddContourToTess(tess, uv, true);
            }
            if (original.Count < 3) return false;
            for (int i = 0; i < ring.Count; i++)
            {
                original[ring[i]] = candidate.Vertices.Count;
                candidate.Vertices.Add(new(ring[i], heights[i]));
            }
            AddContourToTess(tess, [.. ring], false);
            tess.Tessellate(WindingRule.Positive, ElementType.Polygons, 3, normal: new Vec3(0, 0, 1));
            int Vertex(int index)
            {
                var position = tess.Vertices[index].Position;
                var uv = new Vector2(position.X, position.Y);
                if (original.TryGetValue(uv, out int old)) return old;
                original[uv] = candidate.Vertices.Count;
                candidate.Vertices.Add(new(uv, Height(uv)));
                return original[uv];
            }
            for (int i = 0; i < tess.ElementCount * 3; i += 3)
            {
                int x = Vertex(tess.Elements[i]), y = Vertex(tess.Elements[i + 1]), z = Vertex(tess.Elements[i + 2]);
                AddTriangle(candidate, x, top ? y : z, top ? z : y);
            }
            return true;
        }
    }
}
