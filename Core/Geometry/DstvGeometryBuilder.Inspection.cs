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
        bool canonical, HashSet<int> applied, int arcSegments, IReadOnlyDictionary<int, int> boreDetail,
        Action<int, string, IEnumerable<Vector3>, Vector3> add, CancellationToken token)
    {
        if (applied.Count == 0) return;
        bool plate = string.Equals(part.Header.StCodeProfile, "B", StringComparison.OrdinalIgnoreCase);
        var mode = plate ? HoleCoordinateMode.BProfile : HoleCoordinateMode.LegacyProfile;
        var edges = buffers.PhysicalInspectionEdges;
        if (canonical)
        {
            var data = buffers.ContourLineData;
            edges = new (Vector3, Vector3)[data.Length / 12];
            for (int i = 0; i + 11 < data.Length; i += 12)
            {
                edges[i / 12] = (new(data[i], data[i + 1], data[i + 2]), new(data[i + 6], data[i + 7], data[i + 8]));
            }
        }
        if (edges.Length == 0) return;

        string profile = RoundProfileDesignation.Resolve(part.Header);
        bool beam = profile == "I";
        var projectedWalls = new Dictionary<(DstvFace, PlanarContourFrame?, bool), List<ProjectedInspectionEdge>>();
        var frames = new Dictionary<(DstvFace, (float, float)?), PlanarContourFrame?>();
        foreach (var block in part.OuterBorders.Concat(part.InnerBorders))
            foreach (var faceRows in block.Points.GroupBy(point => point.Face))
            {
                var points = faceRows.ToList();
                // Developed contours own actual three-dimensional edges on the mesh.
                // A flat projection would incorrectly connect opposite sides of the cylinder.
                if (profile is "RO" or "RU" || block.ReferencePlane is not null ||
                    !points.Any(p => applied.Contains(p.LineNumber))) continue;
                var face = points[0].Face;
                if (!TryResolveHoleMapping(new DstvHoleOperation { Face = face }, part.Header, mode,
                    out var axis, out _, out float u, out float v)) continue;
                var offset = new Vector2(u, v);
                var normal = SourceInspectionIndex.FaceNormal(plate, face);
                string label = $"{block.Code} contour · Face {SourceInspectionIndex.FaceCode(face)}";
                var span = SectionOpeningSpan(profile, block, arcSegments);
                if (!frames.TryGetValue((face, span), out var frame))
                {
                    frame = profile is "C" or "SO" ? TryCustomSectionFrame(part, face, arcSegments, span) :
                        TryPlanarContourFrame(part.Header, face, out var planar) ? planar : null;
                    frames.Add((face, span), frame);
                }
                if (profile is "C" or "SO" && frame == null) continue;
                Vector2 Project(Vector3 p) => frame is { } wall
                    ? new Vector2(p.Z + part.Header.NbLength / 2, wall.Q(wall.Vertical ? p.Y : p.X))
                    : GetFootprintCoordinates(p, mode, axis) - offset;
                // Preproject once per face. Reject disjoint projected boxes before doing line math.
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
                bool includeRoot = block.Code == "AK" && profile is ("L" or "U") && part.Header.NbRadius > 0;
                if (!projectedWalls.TryGetValue((face, frame, includeRoot), out var projected))
                {
                    projected = [];
                    foreach (var edge in edges)
                    {
                        var (a, b) = edge;
                        if (!BelongsToComponent(a) || !BelongsToComponent(b)) continue;
                        if (frame is not { } wall || ClipEdgeToWall(ref a, ref b, wall.Vertical, wall.Low, wall.High))
                            projected.Add(new(a, b, Project(a), Project(b)));
                        if (includeRoot)
                        {
                            // The AK also trims the rounded material between the nominal slabs.
                            // Restrict the extra projection to the actual heel of this wall.
                            var h = part.Header;
                            float web = h.NbFlangeWidth / 2 - h.NbWebThickness;
                            float flange = h.NbProfileHeight / 2 - h.NbFlangeThickness;
                            void AddRoot(float lowY, float highY)
                            {
                                var (p, q) = edge;
                                if (ClipEdgeToWall(ref p, ref q, true, web - h.NbRadius, web) &&
                                    ClipEdgeToWall(ref p, ref q, false, lowY, highY))
                                    projected.Add(new(p, q, Project(p), Project(q)));
                            }
                            if (profile == "L" || face != DstvFace.Top) AddRoot(-flange, -flange + h.NbRadius);
                            if (profile == "U" && face != DstvFace.Bottom) AddRoot(flange - h.NbRadius, flange);
                        }
                    }
                    projectedWalls.Add((face, frame, includeRoot), projected);
                }
                IndexRing(points, projected, label, normal, Project);
            }
        foreach (var plane in part.ReferencePlanes)
        {
            var origin = MapPiecePointToWorld(plane.Origin, part.Header, mode);
            var axisX = Vector3.Normalize(MapPiecePointToWorld(plane.XAxisPoint, part.Header, mode) - origin);
            var axisY = Vector3.Normalize(MapPiecePointToWorld(plane.YAxisPoint, part.Header, mode) - origin);
            var normal = Vector3.Normalize(Vector3.Cross(axisX, axisY));
            Vector2 Project(Vector3 p) => new(Vector3.Dot(p - origin, axisX), Vector3.Dot(p - origin, axisY));
            var projected = edges.Select(e => new ProjectedInspectionEdge(e.Item1, e.Item2, Project(e.Item1), Project(e.Item2))).ToList();
            foreach (var block in part.PlaneContours.Where(b => ReferenceEquals(b.ReferencePlane, plane)))
                IndexRing(block.Points, projected, $"{block.Code} contour ? Plane E{plane.PlaneNumber}", normal, Project);
            foreach (var item in part.PlaneHoles.Where(h => ReferenceEquals(h.Plane, plane) && applied.Contains(h.Hole.LineNumber)))
            {
                var hole = item.Hole;
                var ring = PlaneHoleRing(hole, boreDetail.GetValueOrDefault(hole.LineNumber, arcSegments));
                var boundary = new List<Vector3>();
                for (int i = 0; i < ring.Count; i++)
                    AppendSegment(ring[i], ring[(i + 1) % ring.Count], projected, boundary);
                add(hole.LineNumber, $"{(hole.SlotLength.HasValue ? "Slot" : "Bore")} ? Plane E{plane.PlaneNumber}", boundary, normal);
            }
        }
        void IndexRing(List<DstvContourPoint> points, List<ProjectedInspectionEdge> projected, string label,
            Vector3 normal, Func<Vector3, Vector2> Project)
        {
            for (int i = 0; i < points.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                var point = points[i];
                if (!applied.Contains(point.LineNumber)) continue;
                var end = new Vector2((float)point.X, (float)point.Y);
                var vertices = new List<Vector3>();
                if (i == 0)
                {
                    Vector3? locator = null;
                    void Consider(Vector2 uv, Vector3 world)
                    {
                        if (Vector2.DistanceSquared(uv, end) <= InspectionEdgeTolerance * InspectionEdgeTolerance &&
                            (locator is null || Vector3.Dot(world - locator.Value, normal) > 0)) locator = world;
                    }
                    foreach (var edge in projected)
                    {
                        // The start may lie on the interior of a longer, merged physical edge.
                        Vector2 direction = edge.Q - edge.P;
                        float lengthSquared = direction.LengthSquared();
                        if (lengthSquared <= Epsilon * Epsilon)
                        {
                            Consider(edge.P, edge.A);
                            Consider(edge.Q, edge.B);
                            continue;
                        }
                        float t = Math.Clamp(Vector2.Dot(end - edge.P, direction) / lengthSquared, 0f, 1f);
                        Consider(Vector2.Lerp(edge.P, edge.Q, t), Vector3.Lerp(edge.A, edge.B, t));
                    }
                    if (locator.HasValue) { vertices.Add(locator.Value); vertices.Add(locator.Value); }
                    add(point.LineNumber, $"{label} · Start point", vertices, normal);
                    continue;
                }
                var previous = points[i - 1];
                var start = new Vector2((float)previous.X, (float)previous.Y);
                List<Vector2> steps = [end];
                if (Math.Abs(previous.Radius) > 1e-6 &&
                    TryBuildArcSegment(start, end, previous.RadiusInCoordinatePlane, arcSegments, out var arc) && arc is not null)
                    steps = arc;
                foreach (var step in steps)
                {
                    AppendSegment(start, step, projected, vertices);
                    start = step;
                }
                if (vertices.Count > 0)
                {
                    var endpoint = vertices.Where(p => Vector2.DistanceSquared(Project(p), end) <=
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
            var normal = Vector3.Normalize(MapPiecePointToWorld(raw, part.Header, mode) - MapPiecePointToWorld(Vector3.Zero, part.Header, mode));
            var vertices = new List<Vector3>();
            foreach (var e in edges)
                if (Math.Abs(Vector3.Dot(e.A - origin, normal)) <= InspectionEdgeTolerance &&
                    Math.Abs(Vector3.Dot(e.B - origin, normal)) <= InspectionEdgeTolerance)
                { vertices.Add(e.A); vertices.Add(e.B); }
            add(cut.LineNumber, "SC cut · Displayed cut boundary", vertices, normal);
        }
    }

    private static void AppendSegment(Vector2 start, Vector2 step, List<ProjectedInspectionEdge> projected, List<Vector3> vertices)
    {
        var delta = step - start;
        float length = delta.Length();
        if (length <= Epsilon) return;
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
    }

    private readonly record struct ProjectedInspectionEdge(Vector3 A, Vector3 B, Vector2 P, Vector2 Q);

    // A merged physical edge can run across a wall junction. Keep its actual
    // portion within this wall, including a shorter edge that starts at the joint.
    private static bool ClipEdgeToWall(ref Vector3 a, ref Vector3 b, bool vertical, float low, float high)
    {
        float start = vertical ? a.X : a.Y;
        float end = vertical ? b.X : b.Y;
        if (Math.Min(start, end) > high + InspectionEdgeTolerance ||
            Math.Max(start, end) < low - InspectionEdgeTolerance) return false;
        float delta = end - start;
        if (Math.Abs(delta) <= InspectionEdgeTolerance) return true;
        float t1 = (low - start) / delta;
        float t2 = (high - start) / delta;
        float from = Math.Clamp(Math.Min(t1, t2), 0, 1);
        float to = Math.Clamp(Math.Max(t1, t2), 0, 1);
        Vector3 direction = b - a;
        b = a + direction * to;
        a += direction * from;
        return true;
    }
}
