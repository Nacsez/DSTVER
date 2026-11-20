using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Rendering;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    // The mesh builder may trim or split a source segment. Intersect the source
    // footprint with the emitted edge, so inspection cannot restore discarded stock.
    private const float InspectionEdgeTolerance = 0.025f;

    internal static void IndexPhysicalContours(DstvPartModel part, PreparedRenderMeshBuffers buffers,
        bool canonical, HashSet<int> applied, int arcSegments,
        Action<int, string, IEnumerable<Vector3>, Vector3> add, CancellationToken token)
    {
        var data = buffers.ContourLineData;
        int count = canonical ? data.Length : buffers.PhysicalEdgeFloatCount;
        if (count == 0 || applied.Count == 0) return;
        bool plate = string.Equals(part.Header.StCodeProfile, "B", StringComparison.OrdinalIgnoreCase);
        var mode = plate ? HoleCoordinateMode.BProfile : HoleCoordinateMode.LegacyProfile;
        var edges = new List<(Vector3 A, Vector3 B)>(count / 12);
        for (int i = 0; i + 11 < count; i += 12)
        {
            edges.Add((new(data[i], data[i + 1], data[i + 2]), new(data[i + 6], data[i + 7], data[i + 8])));
        }

        bool beam = string.Equals(part.Header.StCodeProfile, "I", StringComparison.OrdinalIgnoreCase);
        foreach (var block in part.OuterBorders.Concat(part.InnerBorders))
        foreach (var faceRows in block.Points.GroupBy(point => point.Face))
        {
            var points = faceRows.ToList();
            if (block.ReferencePlane is not null || !points.Any(p => applied.Contains(p.LineNumber))) continue;
            var face = points[0].Face;
            if (!TryResolveHoleMapping(new DstvHoleOperation { Face = face }, part.Header, mode,
                out var axis, out _, out float u, out float v)) continue;
            var offset = new Vector2(u, v);
            var normal = SourceInspectionIndex.FaceNormal(plate, face);
            string label = $"{block.Code} contour · Face {SourceInspectionIndex.FaceCode(face)}";
            // Preproject once per contour. Reject disjoint projected boxes before doing line math.
            bool BelongsToComponent(Vector3 p)
            {
                if (!beam) return true;
                float flangeInner = part.Header.NbProfileHeight / 2 - part.Header.NbFlangeThickness;
                return face switch
                {
                    DstvFace.Top => p.Y >= flangeInner - InspectionEdgeTolerance,
                    DstvFace.Bottom => p.Y <= -flangeInner + InspectionEdgeTolerance,
                    _ => Math.Abs(p.X) <= part.Header.NbWebThickness / 2 + InspectionEdgeTolerance
                };
            }
            var projected = edges.Where(e => BelongsToComponent(e.A) && BelongsToComponent(e.B))
                .Select(e => (e.A, e.B, P: GetFootprintCoordinates(e.A, mode, axis),
                    Q: GetFootprintCoordinates(e.B, mode, axis))).ToArray();
            for (int i = 0; i < points.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var point = points[i];
                if (!applied.Contains(point.LineNumber) || point.Face != face) continue;
                var end = new Vector2((float)point.X, (float)point.Y) + offset;
                var vertices = new List<Vector3>();
                if (i == 0)
                {
                    Vector3? locator = null;
                    void Consider(Vector2 uv, Vector3 world)
                    {
                        if (Vector2.DistanceSquared(uv, end) <= InspectionEdgeTolerance * InspectionEdgeTolerance &&
                            (locator is null || Vector3.Dot(world - locator.Value, normal) > 0)) locator = world;
                    }
                    foreach (var edge in projected) { Consider(edge.P, edge.A); Consider(edge.Q, edge.B); }
                    if (locator.HasValue) { vertices.Add(locator.Value); vertices.Add(locator.Value); }
                    add(point.LineNumber, $"{label} · Start point", vertices, normal);
                    continue;
                }
                var previous = points[i - 1];
                var start = new Vector2((float)previous.X, (float)previous.Y) + offset;
                List<Vector2> steps = [end];
                if (Math.Abs(previous.Radius) > 1e-6 &&
                    TryBuildArcSegment(start, end, previous.Radius, arcSegments, out var arc) && arc is not null)
                    steps = arc;
                foreach (var step in steps)
                {
                    var delta = step - start;
                    float length = delta.Length();
                    if (length <= Epsilon) continue;
                    var unit = delta / length;
                    var low = Vector2.Min(start, step) - new Vector2(InspectionEdgeTolerance);
                    var high = Vector2.Max(start, step) + new Vector2(InspectionEdgeTolerance);
                    foreach (var e in projected)
                    {
                        if (Math.Max(e.P.X, e.Q.X) < low.X || Math.Min(e.P.X, e.Q.X) > high.X ||
                            Math.Max(e.P.Y, e.Q.Y) < low.Y || Math.Min(e.P.Y, e.Q.Y) > high.Y) continue;
                        var p = e.P - start;
                        var q = e.Q - start;
                        if (Math.Abs(p.X * unit.Y - p.Y * unit.X) > InspectionEdgeTolerance ||
                            Math.Abs(q.X * unit.Y - q.Y * unit.X) > InspectionEdgeTolerance) continue;
                        float a = Vector2.Dot(p, unit), b = Vector2.Dot(q, unit);
                        float from = Math.Max(0, Math.Min(a, b)), to = Math.Min(length, Math.Max(a, b));
                        if (to - from <= Epsilon) continue;
                        vertices.Add(Vector3.Lerp(e.A, e.B, (from - a) / (b - a)));
                        vertices.Add(Vector3.Lerp(e.A, e.B, (to - a) / (b - a)));
                    }
                    start = step;
                }
                if (vertices.Count > 0)
                {
                    var endpoint = vertices.Where(p => Vector2.DistanceSquared(GetFootprintCoordinates(p, mode, axis), end) <=
                        InspectionEdgeTolerance * InspectionEdgeTolerance).OrderByDescending(p => Vector3.Dot(p, normal)).Take(1).ToArray();
                    if (endpoint.Length > 0) { vertices.Add(endpoint[0]); vertices.Add(endpoint[0]); }
                }
                add(point.LineNumber, $"{label} · Incoming segment", vertices, normal);
            }
        }
        foreach (var cut in part.Cuts.Where(c => applied.Contains(c.LineNumber)))
        {
            token.ThrowIfCancellationRequested();
            var origin = MapPiecePointToWorld(new((float)cut.PointX, (float)cut.PointY, (float)cut.PointZ), part.Header, mode);
            var raw = new Vector3((float)cut.NormalX, (float)cut.NormalY, (float)cut.NormalZ);
            if (raw.LengthSquared() < Epsilon * Epsilon) continue;
            var normal = Vector3.Normalize(plate ? raw : new Vector3(raw.Y, raw.Z, raw.X));
            var vertices = new List<Vector3>();
            foreach (var e in edges)
                if (Math.Abs(Vector3.Dot(e.A - origin, normal)) <= InspectionEdgeTolerance &&
                    Math.Abs(Vector3.Dot(e.B - origin, normal)) <= InspectionEdgeTolerance)
                { vertices.Add(e.A); vertices.Add(e.B); }
            add(cut.LineNumber, "SC cut · Displayed cut boundary", vertices, normal);
        }
    }
}
