using System.Numerics;

namespace DSTVER.Core.Geometry;

/// <summary>Construct the boundary of longitudinal stock intersected with face-specific material
/// regions. Partition the section at the projected boundaries of planar facets. Within each
/// convex cell the start and end of every material interval are affine functions of position.</summary>
internal static class LongitudinalSectionMesher
{
    internal readonly record struct XY(double X, double Y)
    {
        public static XY operator +(XY a, XY b) => new(a.X + b.X, a.Y + b.Y);
        public static XY operator -(XY a, XY b) => new(a.X - b.X, a.Y - b.Y);
        public static XY operator *(XY a, double k) => new(a.X * k, a.Y * k);
        internal double Cross(XY b) => X * b.Y - Y * b.X;
        internal XY Snap() => new(Math.Round(X, 8), Math.Round(Y, 8));
    }

    internal readonly record struct Plane(double A, double B, double C)
    {
        internal double At(XY p) => A * p.X + B * p.Y + C;
    }

    private readonly record struct Triangle(XY A, XY B, XY C)
    {
        internal bool Contains(XY p) =>
            (B - A).Cross(p - A) >= -1e-9 && (C - B).Cross(p - B) >= -1e-9 && (A - C).Cross(p - C) >= -1e-9;
    }

    private sealed class Patch(Plane plane)
    {
        internal readonly Plane Plane = plane;
        internal readonly List<Triangle> Triangles = [];
        internal readonly HashSet<(XY, XY)> Boundary = [];
        internal double MinX = double.PositiveInfinity, MaxX = double.NegativeInfinity;
        internal double MinY = double.PositiveInfinity, MaxY = double.NegativeInfinity;
        internal void Add(Triangle t)
        {
            Triangles.Add(t);
            foreach (var (a, b) in new[] { (t.A, t.B), (t.B, t.C), (t.C, t.A) })
            {
                var key = EdgeKey(a, b);
                if (!Boundary.Add(key))
                    Boundary.Remove(key);
                MinX = Math.Min(MinX, a.X);
                MaxX = Math.Max(MaxX, a.X);
                MinY = Math.Min(MinY, a.Y);
                MaxY = Math.Max(MaxY, a.Y);
            }
        }
        internal bool Covers(XY p) => p.X >= MinX && p.X <= MaxX && p.Y >= MinY && p.Y <= MaxY &&
            Triangles.Any(t => t.Contains(p));
    }

    internal sealed record Operand(Mesh Mesh, int Group, bool Opening, Func<XY, bool>? InWall = null)
    {
        internal bool Represented;
    }

    private sealed class Column
    {
        internal required XY[] Points;
        internal List<(Plane Start, Plane End)> Material = [];
    }

    private sealed record Interval(Operand Operand, Plane[] Ends)
    {
        internal bool Inside(XY p, double z)
        {
            int count = 0;
            foreach (var end in Ends)
                if (end.At(p) < z) count++;
            return (count & 1) != 0;
        }
    }

    private static (XY A, XY B) EdgeKey(XY a, XY b) =>
        a.X < b.X || (a.X == b.X && a.Y < b.Y) ? (a, b) : (b, a);

    private static List<Patch> Project(Mesh mesh)
    {
        var patches = new Dictionary<(double, double, double), Patch>();
        for (int i = 0; i < mesh.Triangles.Count; i += 3)
        {
            var a = mesh.Vertices[mesh.Triangles[i]];
            var b = mesh.Vertices[mesh.Triangles[i + 1]];
            var c = mesh.Vertices[mesh.Triangles[i + 2]];
            XY p = new(a.X, a.Y), q = new(b.X, b.Y), r = new(c.X, c.Y);
            double det = (q - p).Cross(r - p);
            if (Math.Abs(det) < 1e-8) continue;
            double dz1 = (double)b.Z - a.Z, dz2 = (double)c.Z - a.Z;
            double ax = (dz1 * (r.Y - p.Y) - dz2 * (q.Y - p.Y)) / det;
            double by = ((q.X - p.X) * dz2 - (r.X - p.X) * dz1) / det;
            var plane = new Plane(ax, by, a.Z - ax * p.X - by * p.Y);
            var key = (Math.Round(ax, 8), Math.Round(by, 8), Math.Round(plane.C, 6));
            if (!patches.TryGetValue(key, out var patch)) patches[key] = patch = new(plane);
            patch.Add(det > 0 ? new(p.Snap(), q.Snap(), r.Snap()) : new(p.Snap(), r.Snap(), q.Snap()));
        }
        return patches.Values.ToList();
    }

    internal static Mesh Build(Mesh stock, IReadOnlyList<Operand> masks, Plane start, Plane end, CancellationToken token, bool surfaceWall = false)
    {
        var stockOp = new Operand(stock, -1, false);
        var members = masks.Prepend(stockOp).Select(o => (Op: o, Patches: Project(o.Mesh))).ToArray();
        var patches = members.SelectMany(m => m.Patches).ToList();
        double minX = stock.Vertices.Min(v => v.X), maxX = stock.Vertices.Max(v => v.X);
        double minY = stock.Vertices.Min(v => v.Y), maxY = stock.Vertices.Max(v => v.Y);
        var diagonal = new Vector3((float)(maxX - minX), (float)(maxY - minY),
            stock.Vertices.Max(v => v.Z) - stock.Vertices.Min(v => v.Z)).Length();
        var topology = new PrintableMeshTopologyOptions();
        double weld = Math.Max(topology.MinimumWeldToleranceMillimetres, diagonal * topology.RelativeWeldTolerance);
        double sectionTolerance = Math.Max(0.00001, 2 * weld);
        var lines = new Dictionary<(double, double, double), Plane>();
        void AddLine(double a, double b, double c)
        {
            double norm = Math.Sqrt(a * a + b * b);
            if (norm < 1e-10) return;
            if (a < 0 || (a == 0 && b < 0)) norm = -norm;
            a /= norm;
            b /= norm;
            c /= norm;
            lines.TryAdd((Math.Round(a, 6), Math.Round(b, 6), Math.Round(c, 4)), new(a, b, c));
        }
        foreach (var patch in patches)
            foreach (var (a, b) in patch.Boundary)
                AddLine(b.Y - a.Y, a.X - b.X, a.Y * b.X - b.Y * a.X);

        // Where two active facet heights cross, the ordering of the interval ends changes.
        foreach (var bound in new[] { start, end })
            patches.Add(new Patch(bound) { MinX = minX, MaxX = maxX, MinY = minY, MaxY = maxY });
        for (int i = 0; i < patches.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var a = patches[i];
            for (int j = 0; j < i; j++)
            {
                var b = patches[j];
                double x0 = Math.Max(a.MinX, b.MinX), x1 = Math.Min(a.MaxX, b.MaxX);
                double y0 = Math.Max(a.MinY, b.MinY), y1 = Math.Min(a.MaxY, b.MaxY);
                if (x0 >= x1 || y0 >= y1) continue;
                double u = a.Plane.A - b.Plane.A, v = a.Plane.B - b.Plane.B, w = a.Plane.C - b.Plane.C;
                double low = Math.Min(u * x0, u * x1) + Math.Min(v * y0, v * y1) + w;
                double high = Math.Max(u * x0, u * x1) + Math.Max(v * y0, v * y1) + w;
                if (low < -1e-4 && high > 1e-4) AddLine(u, v, w);
            }
        }
        // Every cut traverses the entire arrangement, so neighbouring cells retain identical
        // boundary vertices even when an operand changes shape on only one wall.
        List<XY[]> cells = [[new(minX, minY), new(maxX, minY), new(maxX, maxY), new(minX, maxY)]];
        foreach (var line in lines.Values)
        {
            token.ThrowIfCancellationRequested();
            var next = new List<XY[]>(cells.Count);
            foreach (var cell in cells) Split(cell, line, next, sectionTolerance);
            cells = next;
            if (cells.Count > 150000) throw new InvalidDataException("Face contour arrangement exceeds the visual mesh budget.");
        }

        var columns = new List<Column>();
        foreach (var polygon in cells)
        {
            token.ThrowIfCancellationRequested();
            XY p = polygon.Aggregate(new XY(), (s, v) => s + v) * (1d / polygon.Length);
            var regions = members.Where(m => m.Op.InWall?.Invoke(p) != false)
                .Select(m => new Interval(m.Op, m.Patches.Where(patch => patch.Covers(p)).Select(patch => patch.Plane).ToArray())).ToList();
            if (regions[0].Ends.Length == 0)
                continue;
            // In reference-plane coordinates the addressed surface is z=0. Pick the
            // single stock interval nearest that surface, independently for each cell.
            double wallLow = double.NegativeInfinity, wallHigh = double.PositiveInfinity;
            if (surfaceWall)
            {
                double nearest = double.PositiveInfinity;
                var heights = regions[0].Ends.Select(e => e.At(p)).Order().ToArray();
                for (int j = 0; j + 1 < heights.Length; j += 2)
                {
                    double distance = Math.Max(0, Math.Max(heights[j], -heights[j + 1]));
                    if (distance >= nearest) continue;
                    nearest = distance;
                    wallLow = heights[j];
                    wallHigh = heights[j + 1];
                }
            }
            var planes = regions.SelectMany(r => r.Ends).Append(start).Append(end).OrderBy(z => z.At(p)).ToList();
            var column = new Column { Points = polygon };
            var required = regions.Where(r => r.Operand.Group >= 0 && !r.Operand.Opening).GroupBy(r => r.Operand.Group).ToArray();
            Plane? open = null;
            for (int k = 0; k + 1 < planes.Count; k++)
            {
                double z0 = planes[k].At(p), z1 = planes[k + 1].At(p);
                if (z1 - z0 < 1e-5) continue;
                double z = (z0 + z1) / 2;
                bool inStock = regions[0].Inside(p, z) && z >= start.At(p) && z <= end.At(p);
                // AKs on one face are additive islands. Independently specified faces
                // all constrain their shared stock, then IKs and BOs remove their union.
                bool addressed = z >= wallLow && z <= wallHigh;
                bool inside = inStock && (!addressed || required.All(group => group.Any(r => r.Inside(p, z))));
                if (inside && addressed)
                {
                    foreach (var region in regions.Where(r => r.Operand.Group >= 0 && r.Inside(p, z)))
                    {
                        region.Operand.Represented = true;
                        if (region.Operand.Opening)
                            inside = false;
                    }
                }
                if (inside)
                    open ??= planes[k];
                else if (open is { } first)
                {
                    column.Material.Add((first, planes[k]));
                    open = null;
                }
            }
            if (open is { } tail) column.Material.Add((tail, planes[^1]));
            if (column.Material.Count > 0) columns.Add(column);
        }
        return Assemble(columns, token, Math.Max(0.00004, sectionTolerance));
    }

    private static void Split(XY[] points, Plane line, List<XY[]> output, double onLine)
    {
        double[] d = points.Select(line.At).ToArray();
        if (d.Min() >= -onLine || d.Max() <= onLine)
        {
            output.Add(points);
            return;
        }
        var low = new List<XY>();
        var high = new List<XY>();
        for (int i = 0; i < points.Length; i++)
        {
            int j = (i + 1) % points.Length;
            if (d[i] <= onLine) low.Add(points[i]);
            if (d[i] >= -onLine) high.Add(points[i]);
            if (d[i] > onLine && d[j] < -onLine || d[i] < -onLine && d[j] > onLine)
            {
                var cut = (points[i] + (points[j] - points[i]) * (d[i] / (d[i] - d[j]))).Snap();
                low.Add(cut);
                high.Add(cut);
            }
        }
        foreach (var half in new[] { low, high })
        {
            var ring = half.Distinct().ToArray();
            if (ring.Length >= 3) output.Add(ring);
        }
    }

    private static Mesh Assemble(List<Column> columns, CancellationToken token, double coincidentHeight)
    {
        var mesh = new Mesh();
        var vertices = new Dictionary<Vector3, int>();
        var edges = new Dictionary<(XY, XY), List<Column>>();
        var levels = new Dictionary<XY, SortedSet<double>>();
        foreach (var column in columns)
            foreach (var p in column.Points)
            {
                if (!levels.TryGetValue(p, out var heights)) levels[p] = heights = [];
                foreach (var interval in column.Material)
                {
                    heights.Add(interval.Start.At(p));
                    heights.Add(interval.End.At(p));
                }
            }
        foreach (var heights in levels.Values)
        {
            double previous = double.NegativeInfinity;
            foreach (double z in heights.ToArray())
                if (z - previous <= coincidentHeight) heights.Remove(z);
                else previous = z;
        }
        double At(Plane plane, XY p)
        {
            double h = plane.At(p);
            var near = levels[p].GetViewBetween(h - coincidentHeight, h + coincidentHeight);
            return near.Count > 0 ? near.Min : h;
        }
        static Vector3 Point(XY p, double z) => new((float)p.X, (float)p.Y, (float)z);
        int Vertex(Vector3 p)
        {
            if (!vertices.TryGetValue(p, out int index))
            {
                index = mesh.Vertices.Count;
                vertices.Add(p, index);
                mesh.Vertices.Add(p);
            }
            return index;
        }
        void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).LengthSquared() < 1e-18f)
                return;
            mesh.Triangles.Add(Vertex(a));
            mesh.Triangles.Add(Vertex(b));
            mesh.Triangles.Add(Vertex(c));
        }
        foreach (var col in columns)
        {
            token.ThrowIfCancellationRequested();
            XY center = col.Points.Aggregate(new XY(), (s, v) => s + v) * (1d / col.Points.Length);
            for (int i = 0; i < col.Points.Length; i++)
            {
                XY a = col.Points[i], b = col.Points[(i + 1) % col.Points.Length];
                var key = EdgeKey(a, b);
                if (!edges.TryGetValue(key, out var list)) edges[key] = list = [];
                list.Add(col);
                foreach (var (lo, hi) in col.Material)
                {
                    Add(Point(center, hi.At(center)), Point(a, At(hi, a)), Point(b, At(hi, b)));
                    Add(Point(center, lo.At(center)), Point(b, At(lo, b)), Point(a, At(lo, a)));
                }
            }
        }
        foreach (var ((a, b), adjacent) in edges)
        {
            token.ThrowIfCancellationRequested();
            XY mid = (a + b) * .5;
            double MidHeight(Plane q) => (At(q, a) + At(q, b)) * .5;
            var ends = adjacent.SelectMany(c => c.Material.SelectMany(p => new[] { p.Start, p.End })).OrderBy(MidHeight).ToArray();
            for (int i = 0; i + 1 < ends.Length; i++)
            {
                var lo = ends[i];
                var hi = ends[i + 1];
                if (MidHeight(hi) - MidHeight(lo) < 1e-7) continue;
                double z = (MidHeight(hi) + MidHeight(lo)) * .5;
                var owners = adjacent.Where(c => c.Material.Any(i => z > MidHeight(i.Start) && z < MidHeight(i.End))).ToArray();
                if (owners.Length != 1) continue;
                bool forward = owners[0].Points[(Array.IndexOf(owners[0].Points, a) + 1) % owners[0].Points.Length] == b;
                // Keep intermediate levels along both vertical edges. Adjacent columns
                // can meet this wall partway up (for example at a bore entrance).
                var ring = new List<Vector3> { Point(a, At(lo, a)), Point(b, At(lo, b)) };
                foreach (double h in levels[b].Where(h => h > At(lo, b) && h < At(hi, b))) ring.Add(Point(b, h));
                ring.Add(Point(b, At(hi, b)));
                ring.Add(Point(a, At(hi, a)));
                foreach (double h in levels[a].Reverse().Where(h => h > At(lo, a) && h < At(hi, a))) ring.Add(Point(a, h));
                Vector3 center = Point(mid, z);
                for (int j = 0; j < ring.Count; j++)
                {
                    var x = ring[j];
                    var y = ring[(j + 1) % ring.Count];
                    if (forward)
                        Add(center, x, y);
                    else
                        Add(center, y, x);
                }
            }
        }
        mesh.Indices.AddRange(mesh.Triangles);
        return mesh;
    }
}
