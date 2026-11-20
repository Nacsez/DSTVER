using System.Numerics;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    // Divide the chart at each change in loop connectivity and at regular angular stations.
    // Adjacent panels share the complete set of end vertices, including across the longitudinal seam.
    private sealed class DevelopedRoundSurface
    {
        private readonly List<DevelopedRing> rings;
        private readonly float length, radius, inside, period;
        private readonly GeometryBuildOptions options;
        private readonly Mesh mesh = new();
        private readonly List<(DevelopedEdge Edge, int Block, int Winding)> edges = [];
        private readonly HashSet<(Vector2 A, Vector2 B)> border = [];
        private readonly Dictionary<int, List<Vector3>> selected = [];
        private readonly record struct Span(DevelopedEdge Left, DevelopedEdge Right);

        internal DevelopedRoundSurface(List<DevelopedRing> rings, float length, float radius, float inside, GeometryBuildOptions options)
        {
            this.rings = rings; this.length = length; this.radius = radius; this.inside = inside; this.options = options; period = 2 * MathF.PI * radius;
            foreach (var r in rings)
            {
                double area = r.Edges.Sum(e => (double)e.A.X * e.B.Y - (double)e.B.X * e.A.Y);
                if (Math.Abs(area) < 1e-7) throw new InvalidDataException($"Round contour at {r.Block} has no area.");
                int winding = Math.Sign(area) * (r.Inner ? -1 : 1);
                foreach (var e in r.Edges)
                    foreach (float offset in new[] { -period, 0f, period })
                    {
                        Vector2 a = e.A + new Vector2(0, offset), b = e.B + new Vector2(0, offset);
                        if (Math.Max(a.Y, b.Y) < -.001f || Math.Min(a.Y, b.Y) > period + .001f) continue;
                        edges.Add((new(a, b, e.Line), r.Block, winding));
                    }
            }
        }

        private static float Round(float n) => MathF.Round(n, 4);
        private Vector2 Key(float s, float q) => new(Round(s), Math.Abs(q - period) < .0001f ? 0 : Round(q));
        private Vector3 World(Vector2 uv, float r)
        {
            float a = uv.Y / radius;
            return new(r * MathF.Cos(a), r * MathF.Sin(a), uv.X - length / 2);
        }
        private List<Span> Intervals(float q)
        {
            var crossing = edges.Where(e => q > Math.Min(e.Edge.A.Y, e.Edge.B.Y) && q < Math.Max(e.Edge.A.Y, e.Edge.B.Y))
                .Select(e => (X: e.Edge.Station(q), e.Edge, Delta: e.Winding * Math.Sign(e.Edge.A.Y - e.Edge.B.Y))).OrderBy(e => e.X).ToList();
            List<Span> spans = [];
            int winding = 0;
            DevelopedEdge? left = null;
            foreach (var c in crossing)
            {
                int before = winding; winding += c.Delta;
                if (before <= 0 && winding > 0) left = c.Edge;
                if (before > 0 && winding <= 0 && left is not null && c.X - left.Station(q) > .0001f) spans.Add(new(left, c.Edge));
            }
            return spans;
        }
        internal Mesh Build(Dictionary<int, int> mates)
        {
            int count = Math.Clamp(options.ArcSegments, 16, 256);
            var cuts = Enumerable.Range(0, count + 1).Select(i => period * i / count)
                .Concat(edges.SelectMany(e => new[] { e.Edge.A.Y, e.Edge.B.Y }).Where(q => q > 0 && q < period))
                .Append(0).Append(period).Order().ToList();
            List<float> q = [0];
            foreach (var s in cuts) if (s - q[^1] > .0001f) q.Add(s);
            q[^1] = period;
            var slabs = new List<List<Span>>();
            for (int i = 0; i < q.Count - 1; i++)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                slabs.Add(Intervals((q[i] + q[i + 1]) / 2));
            }
            var joints = new List<float[]>();
            for (int i = 0; i < slabs.Count; i++)
            {
                var previous = slabs[(i + slabs.Count - 1) % slabs.Count];
                var previousQ = i == 0 ? period : q[i];
                joints.Add(previous.SelectMany(v => new[] { v.Left.Station(previousQ), v.Right.Station(previousQ) })
                    .Concat(slabs[i].SelectMany(v => new[] { v.Left.Station(q[i]), v.Right.Station(q[i]) })).Select(Round).Distinct().Order().ToArray());
            }
            for (int i = 0; i < slabs.Count; i++)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                foreach (var s in slabs[i])
                {
                    var chart = new List<Vector2>();
                    void AddSide(float level, float[] stations, bool reverse)
                    {
                        float left = Round(s.Left.Station(level)), right = Round(s.Right.Station(level));
                        if (right < left - .0002f) throw new InvalidDataException("Intersecting developed contour edges.");
                        var side = stations.Where(x => x >= left && x <= right);
                        foreach (float x in reverse ? side.Reverse() : side) chart.Add(new(x, level));
                    }
                    AddSide(q[i], joints[i], false);
                    AddSide(q[i + 1], joints[(i + 1) % slabs.Count], true);
                    if (chart.Count < 3) continue;
                    float midQ = (q[i] + q[i + 1]) / 2;
                    var mid = new Vector2((s.Left.Station(midQ) + s.Right.Station(midQ)) / 2, midQ);
                    for (int j = 0; j < chart.Count; j++)
                    {
                        var a = chart[j]; var b = chart[(j + 1) % chart.Count];
                        var ka = Key(a.X, a.Y); var kb = Key(b.X, b.Y);
                        if (ka == kb) continue;
                        Triangle(World(mid, radius), World(kb, radius), World(ka, radius));
                        if (inside > 0) Triangle(World(mid, inside), World(ka, inside), World(kb, inside));
                        if (!border.Remove((ka, kb)) && !border.Add((kb, ka)))
                            throw new InvalidDataException("Two developed panels have overlapping outward boundaries.");
                    }
                }
            }
            var groups = new Dictionary<int, List<(Vector2 A, Vector2 B)>>();
            foreach (var (a, b) in border)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                var ca = a; var cb = b;
                if (Math.Abs(ca.Y - cb.Y) > period / 2)
                {
                    if (ca.Y < cb.Y) ca.Y += period; else cb.Y += period;
                }
                int group = 0;
                foreach (var info in edges)
                {
                    if (!OnSegment(ca, info.Edge) || !OnSegment(cb, info.Edge)) continue;
                    group = info.Block;
                    if (info.Edge.Line > 0)
                    {
                        if (!selected.TryGetValue(info.Edge.Line, out var pairs)) selected.Add(info.Edge.Line, pairs = []);
                        pairs.Add(World(a, radius)); pairs.Add(World(b, radius));
                    }
                }
                if (inside > 0)
                {
                    Triangle(World(b, radius), World(a, radius), World(a, inside));
                    Triangle(World(b, radius), World(a, inside), World(b, inside));
                }
                else
                {
                    int key = mates.ContainsKey(group) ? group : 0;
                    if (!groups.TryGetValue(key, out var list)) groups.Add(key, list = []);
                    list.Add((a, b));
                }
            }
            foreach (var ring in rings.Where(r => r.FirstLine > 0))
            {
                var point = Key(ring.First.X, ring.First.Y % period);
                if (border.Any(e => e.A == point || e.B == point))
                    selected[ring.FirstLine] = [World(point, radius), World(point, radius)];
            }
            if (inside == 0)
            {
                if (groups.TryGetValue(0, out var ends))
                    foreach (var loop in Loops(ends)) CapEnd(loop);
                foreach (var entry in mates.Where(p => p.Key < p.Value))
                {
                    if (!groups.TryGetValue(entry.Key, out var front) || !groups.TryGetValue(entry.Value, out var back))
                        throw new InvalidDataException("A paired bar opening does not lie within the retained cylindrical wall.");
                    JoinPassage(Loops(front).Single(), Loops(back).Single(), rings.Single(r => r.Block == entry.Key), rings.Single(r => r.Block == entry.Value));
                }
            }
            foreach (var (line, pairs) in selected) mesh.DevelopedContourEdges.Add(line, pairs.ToArray());
            return mesh;
        }
        private static bool OnSegment(Vector2 p, DevelopedEdge edge)
        {
            var direction = edge.B - edge.A;
            float k = Math.Clamp(Vector2.Dot(p - edge.A, direction) / direction.LengthSquared(), 0f, 1f);
            return Vector2.DistanceSquared(edge.A + k * direction, p) < 1e-6f;
        }
        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = mesh.Vertices.Count;
            mesh.Vertices.AddRange([a, b, c]); mesh.Triangles.AddRange([i, i + 1, i + 2]); mesh.Indices.AddRange([i, i + 1, i + 2]);
        }
        private static List<List<Vector2>> Loops(List<(Vector2 A, Vector2 B)> edges)
        {
            var next = edges.ToDictionary(e => e.A, e => e.B);
            List<List<Vector2>> loops = [];
            while (next.Count > 0)
            {
                var start = next.First().Key; var p = start; List<Vector2> loop = [];
                do
                {
                    loop.Add(p);
                    if (!next.Remove(p, out p)) throw new InvalidDataException("Open or intersecting cylindrical boundary.");
                } while (p != start);
                loops.Add(loop);
            }
            return loops;
        }
        private void CapEnd(List<Vector2> loop)
        {
            double turn = 0, sum = 0;
            for (int i = 0; i < loop.Count; i++)
            {
                var a = loop[i]; var b = loop[(i + 1) % loop.Count];
                float dq = MathF.IEEERemainder(b.Y - a.Y, period);
                turn += dq; sum += dq * (a.X + b.X) / 2;
            }
            if (Math.Abs(Math.Abs(turn) - period) > .015 || Enumerable.Range(0, loop.Count).Any(i =>
                MathF.IEEERemainder(loop[(i + 1) % loop.Count].Y - loop[i].Y, period) * Math.Sign(turn) < -.001f))
                throw new InvalidDataException("A solid round AK must define a single closed end around the bar. Its interior cutting plane is ambiguous.");
            var pole = new Vector3(0, 0, (float)(sum / turn) - length / 2);
            for (int i = 0; i < loop.Count; i++)
                Triangle(World(loop[(i + 1) % loop.Count], radius), World(loop[i], radius), pole);
        }
        private void JoinPassage(List<Vector2> front, List<Vector2> back, DevelopedRing first, DevelopedRing second)
        {
            // Match in the common longitudinal/transverse plane. Opposite exits can have a
            // different tessellation once the two contours are split at the angular grid.
            Vector2 Reference(Vector2 point, DevelopedRing ring, float sign) => new(point.X, sign * MathF.IEEERemainder(point.Y - ring.MiddleQ, period));
            back.Reverse();
            var anchor = Reference(front[0], first, 1);
            int start = Enumerable.Range(0, back.Count).MinBy(i => Vector2.DistanceSquared(Reference(back[i], second, -1), anchor));
            back = back.Skip(start).Concat(back.Take(start)).ToList();
            float[] Fractions(List<Vector2> loop, DevelopedRing ring, float sign)
            {
                var f = new float[loop.Count + 1];
                for (int i = 0; i < loop.Count; i++) f[i + 1] = f[i] + Vector2.Distance(Reference(loop[i], ring, sign), Reference(loop[(i + 1) % loop.Count], ring, sign));
                for (int i = 1; i < f.Length; i++) f[i] /= f[^1];
                return f;
            }
            var fa = Fractions(front, first, 1); var fb = Fractions(back, second, -1);
            int a = 0, b = 0;
            while (a < front.Count || b < back.Count)
            {
                var va = World(front[a % front.Count], radius); var vb = World(back[b % back.Count], radius);
                if (a < front.Count && (b == back.Count || fa[a + 1] <= fb[b + 1]))
                    Triangle(World(front[(++a) % front.Count], radius), va, vb);
                else
                    Triangle(va, vb, World(back[(++b) % back.Count], radius));
            }
        }
    }
}
