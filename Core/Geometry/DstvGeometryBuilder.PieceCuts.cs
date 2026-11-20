using System.Numerics;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    private static Mesh TransformMesh(Mesh source, Func<Vector3, Vector3> transform)
    {
        var mesh = CloneMesh(source);
        mesh.Vertices = source.Vertices.Select(transform).ToList();
        mesh.ContourArcSegments = source.ContourArcSegments;
        return mesh;
    }

    private static Mesh ApplyPieceCuts(DstvPartModel part, Mesh stock, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, HashSet<int> applied, bool plate)
    {
        var mesh = stock;
        var boreDetail = new Dictionary<int, int>();
        if (stock.Triangles.Count == 0) return stock;
        var h = part.Header;
        var mode = plate ? HoleCoordinateMode.BProfile : HoleCoordinateMode.LegacyProfile;
        Vector3 World(Vector3 p) => MapPiecePointToWorld(p, h, mode);
        void Clip(Vector3 point, Vector3 normal, int line, bool explicitCut)
        {
            if (!IsFiniteVector(normal) || normal.LengthSquared() < 1e-12f || !IsFiniteVector(point))
            {
                warnings.Add(new() { LineNumber = line, Code = "SC", Message = "Cut plane needs a finite point and outward normal." });
                return;
            }
            normal = Vector3.Normalize(normal);
            var limits = mesh.Vertices.Select(v => Vector3.Dot(v - point, normal)).ToArray();
            if (limits.Max() <= .0001f || limits.Min() >= -.0001f)
            {
                if (explicitCut && Math.Abs(limits.Max()) <= .0001f && limits.Min() < -.0001f &&
                    mesh.Triangles.Chunk(3).Any(t => t.Length == 3 && t.All(i => Math.Abs(limits[i]) <= .0001f)))
                    applied.Add(line);
                else if (explicitCut) warnings.Add(new() { LineNumber = line, Code = "SC", Message = "Cut plane does not intersect the retained part interior." });
                return;
            }
            // Use a cyclic permutation to preserve winding and avoid a near-vertical height plane.
            var n = Vector3.Abs(normal);
            int axis = n.X >= n.Y && n.X >= n.Z ? 0 : n.Y >= n.Z ? 1 : 2;
            Vector3 Local(Vector3 p) => axis == 0 ? new(p.Y, p.Z, p.X) : axis == 1 ? new(p.Z, p.X, p.Y) : p;
            Vector3 Back(Vector3 p) => axis == 0 ? new(p.Z, p.X, p.Y) : axis == 1 ? new(p.Y, p.Z, p.X) : p;
            var local = TransformMesh(mesh, Local);
            var direction = Local(normal);
            var plane = new LongitudinalSectionMesher.Plane(-direction.X / direction.Z, -direction.Y / direction.Z,
                Vector3.Dot(point, normal) / direction.Z);
            var lo = new LongitudinalSectionMesher.Plane(0, 0, local.Vertices.Min(v => v.Z) - 1);
            var hi = new LongitudinalSectionMesher.Plane(0, 0, local.Vertices.Max(v => v.Z) + 1);
            try
            {
                var result = LongitudinalSectionMesher.Build(local, [], direction.Z < 0 ? plane : lo, direction.Z > 0 ? plane : hi, options.CancellationToken);
                var retained = Verified(TransformMesh(result, Back), options.CancellationToken);
                if (part.Holes.Any(hole => applied.Contains(hole.LineNumber)))
                {
                    var before = ExtractTriangleSoup(mesh);
                    foreach (var hole in part.Holes.Where(hole => applied.Contains(hole.LineNumber)))
                    {
                        if (!TryCreateHoleCutDescriptor(hole, h, mode, before, out var descriptor, out _)) continue;
                        var rings = new List<Polyline3>();
                        AddDescriptorRing(rings, descriptor, descriptor.EntryCoord, options.ArcSegments);
                        AddDescriptorRing(rings, descriptor, descriptor.EntryCoord - descriptor.EntrySign * descriptor.Depth, options.ArcSegments);
                        if (rings.Count > 0 && rings.SelectMany(r => r.Points).All(p => Vector3.Dot(p - point, normal) > .0001f))
                        {
                            applied.Remove(hole.LineNumber);
                            warnings.Add(new()
                            {
                                Code = "CUT-REMOVED-BORE",
                                LineNumber = hole.LineNumber,
                                Message = "The end cut removes the material containing this bore."
                            });
                        }
                    }
                }
                mesh = retained;
                if (explicitCut) applied.Add(line);
            }
            catch (InvalidDataException e) { warnings.Add(new() { Code = "SC", LineNumber = line, Message = e.Message }); }
        }

        // The four header angles also describe a part with no AK or SC records.
        if ((h.NbWebStartCut != 0 || h.NbFlangeStartCut != 0 || h.NbWebEndCut != 0 || h.NbFlangeEndCut != 0) &&
            !(h.StCodeProfile.ToUpperInvariant() is "L" or "U" or "M" or "T" or "C" or "SO"))
        {
            End(h.NbWebStartCut, h.NbFlangeStartCut, true);
            End(h.NbWebEndCut, h.NbFlangeEndCut, false);
        }
        void End(float web, float flange, bool start)
        {
            if (web == 0 && flange == 0) return;
            if (Math.Abs(web) >= 89.99f || Math.Abs(flange) >= 89.99f)
            {
                warnings.Add(new() { Code = "SC", Message = "Header skew is outside the supported longitudinal projection." });
                return;
            }
            float a = MathF.Tan(web * MathF.PI / 180), b = MathF.Tan(flange * MathF.PI / 180);
            float height = h.NbProfileHeight, width = ResolveTopBottomSpan(h, mode);
            float setback = (Math.Abs(a) * height + Math.Abs(b) * width) / 2;
            var p = new Vector3(start ? setback : h.NbLength - setback, height / 2, width / 2);
            var normal = new Vector3(1, a, b) * (start ? -1 : 1);
            Clip(World(p), World(normal) - World(Vector3.Zero), 0, false);
        }
        foreach (var cut in part.Cuts)
        {
            var p = new Vector3((float)cut.PointX, (float)cut.PointY, (float)cut.PointZ);
            var n = new Vector3((float)cut.NormalX, (float)cut.NormalY, (float)cut.NormalZ);
            Clip(World(p), World(n) - World(Vector3.Zero), cut.LineNumber, true);
        }
        foreach (var plane in part.ReferencePlanes)
            mesh = ApplyReferencePlane(part, plane, mesh, World, options, warnings, applied, boreDetail);
        if (!ReferenceEquals(stock, mesh))
        {
            mesh.ContourArcSegments = stock.ContourArcSegments;
            foreach (var (line, detail) in boreDetail) mesh.PlaneBoreSegments[line] = detail;
            if (stock.DevelopedContourEdges.Count > 0)
            {
                var edges = ExtractContourEdgeCandidates(ExtractTriangleSoup(mesh));
                foreach (var (line, pairs) in stock.DevelopedContourEdges)
                {
                    var kept = new List<Vector3>();
                    for (int i = 0; i + 1 < pairs.Length; i += 2)
                        ClipPhysicalSegment(pairs[i], pairs[i + 1], edges, kept);
                    if (kept.Count > 0) mesh.DevelopedContourEdges[line] = [.. kept];
                }
            }
        }
        return mesh;
    }

    private static Mesh ApplyReferencePlane(DstvPartModel part, DstvReferencePlaneDefinition plane, Mesh mesh,
        Func<Vector3, Vector3> World, GeometryBuildOptions options, List<DstvParseWarning> warnings,
        HashSet<int> applied, Dictionary<int, int> boreDetail)
    {
        var contours = part.PlaneContours.Where(b => ReferenceEquals(b.ReferencePlane, plane)).ToArray();
        var holes = part.PlaneHoles.Where(v => ReferenceEquals(v.Plane, plane)).Select(v => v.Hole).ToArray();
        if (contours.Length + holes.Length == 0) return mesh;
        var rows = new List<(LongitudinalSectionMesher.Operand Operand, int[] Lines)>();
        try
        {
            var origin = World(plane.Origin);
            var x = Vector3.Normalize(World(plane.XAxisPoint) - origin);
            var y = Vector3.Normalize(World(plane.YAxisPoint) - origin);
            var n = Vector3.Cross(x, y);
            if (!IsFiniteVector(n) || Math.Abs(Vector3.Dot(x, y)) > .001f)
                throw new InvalidDataException("Reference plane axes must be nonzero and perpendicular.");
            n = Vector3.Normalize(n);
            var local = TransformMesh(mesh, p => new(Vector3.Dot(p - origin, x), Vector3.Dot(p - origin, y), Vector3.Dot(p - origin, n)));
            float lo = local.Vertices.Min(v => v.Z) - 1, hi = local.Vertices.Max(v => v.Z) + 1;
            void Add(List<Vector2> ring, bool opening, int[] lines, float low, float high, List<Vector2>? upperRing = null)
            {
                if (ring.Count < 3 || HasRingSelfIntersection(ring) || Math.Abs(SignedArea(ring)) < 1e-8)
                {
                    warnings.Add(new() { Code = "PLANE-CUT", LineNumber = lines[0], Message = "Degenerate or crossing plane footprint." });
                    return;
                }
                var cutter = upperRing is null ? UnifiedProfileMeshBuilder.BuildPlanarRegion(ring, null, low, high,
                    UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ) :
                    UnifiedProfileMeshBuilder.BuildLoftedRegion(ring, upperRing, low, high,
                    UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ);
                rows.Add((new(cutter, 0, opening), lines));
            }
            foreach (var block in contours)
            {
                var pts = block.Points;
                if (pts.Count < 4 || Math.Abs(pts[0].X - pts[^1].X) > .001 || Math.Abs(pts[0].Y - pts[^1].Y) > .001)
                {
                    warnings.Add(new() { Code = "PLANE-CUT", LineNumber = block.StartLine, Message = "Reference-plane contour requires a closed loop." });
                    continue;
                }
                void Warn(int line, string code, string message) => warnings.Add(new() { LineNumber = line, Code = code, Message = message });
                ExpandPreparedRing(pts, options.ArcSegments, Warn, out var ring, out var edgeRows);
                bool inner = block.Code[0] == 'I';
                int[] lines = pts.Select(p => p.LineNumber).Prepend(block.StartLine).ToArray();
                if (edgeRows.Any(p => p.BevelPrimaryAngleDeg != 0 || p.BevelSecondaryAngleDeg != 0))
                {
                    var walls = ring.Select(p => PlaneWallAt(local, p)).OfType<(float Low, float High)>().ToArray();
                    if (walls.Length > 0 && walls.All(w => Math.Abs(w.Low - walls[0].Low) < .025f && Math.Abs(w.High - walls[0].High) < .025f) &&
                        TryPreparationSlices(ring, edgeRows, inner, walls[0].Low, walls[0].High,
                            Math.Abs(walls[0].Low) < Math.Abs(walls[0].High), out var slices))
                    {
                        for (int i = 1; i < slices.Count; i++)
                            Add(slices.Values[i - 1], inner, lines, slices.Keys[i - 1], slices.Keys[i], slices.Values[i]);
                        continue;
                    }
                    Warn(block.StartLine, inner ? "IK-PREPARATION-PREVIEW-APPROXIMATION" : "AK-PREPARATION-PREVIEW-APPROXIMATION",
                        "The plane footprint is shown with square edges because its preparation could not resolve a constant wall thickness.");
                }
                Add(ring, inner, lines, lo, hi);
            }
            var boundedBores = new List<(Mesh Cutter, DstvHoleOperation Hole, float Low, float High)>();
            foreach (var hole in holes)
            {
                if (hole.Diameter <= 0 || hole.Depth < 0 || hole.SlotLength < 0 || hole.SlotWidth < 0) { warnings.Add(new() { Code = "PLANE-CUT", LineNumber = hole.LineNumber, Message = "Plane bore has invalid dimensions." }); continue; }
                var ring = PlaneHoleRing(hole, options.ArcSegments);
                if (hole.Depth <= 0)
                {
                    var samples = ring.Append(new((float)hole.X, (float)hole.Y)).Select(p => PlaneIntervalsAt(local, p)).ToArray();
                    if (samples.All(w => w.Count > 0))
                    {
                        float low = samples.Min(w => w[0].Low) - .002f, high = samples.Max(w => w[0].High) + .002f;
                        if (!samples.Any(w => w.Skip(1).Any(other => other.High > low && other.Low < high)))
                        {
                            var cutter = UnifiedProfileMeshBuilder.BuildPlanarRegion(ring, null, low, high,
                                UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ);
                            boundedBores.Add((cutter, hole, low, high));
                            continue;
                        }
                    }
                    Add(ring, true, [hole.LineNumber], lo, hi);
                    continue;
                }
                var wall = PlaneWallAt(local, new((float)hole.X, (float)hole.Y));
                if (wall is null)
                {
                    warnings.Add(new() { Code = "PLANE-CUT", LineNumber = hole.LineNumber, Message = "Blind bore has no resolved wall at its entry." });
                    continue;
                }
                var (bottom, top) = wall.Value;
                bool fromLow = Math.Abs(bottom) < Math.Abs(top);
                float entry = fromLow ? bottom : top;
                float depth = Math.Min((float)hole.Depth, top - bottom);
                float exit = entry + (fromLow ? depth : -depth);
                var endRing = ring;
                if (hole.IsCountersink && hole.CountersinkAngleDeg.HasValue)
                {
                    float r = ResolveCountersinkEndRadius(hole, (float)hole.Diameter / 2, depth);
                    if (r < Epsilon) r = .001f;
                    endRing = BuildCircleRing((float)hole.X, (float)hole.Y, r, options.ArcSegments);
                }
                if (endRing != ring)
                {
                    var cutter = UnifiedProfileMeshBuilder.BuildLoftedRegion(fromLow ? ring : endRing, fromLow ? endRing : ring,
                        Math.Min(entry, exit), Math.Max(entry, exit), UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ);
                    boundedBores.Add((cutter, hole, Math.Min(entry, exit), Math.Max(entry, exit)));
                }
                else Add(ring, true, [hole.LineNumber], Math.Min(entry, exit), Math.Max(entry, exit));
            }
            if (rows.Count == 0 && boundedBores.Count == 0) return mesh;
            var shaped = rows.Count == 0 ? local : LongitudinalSectionMesher.Build(local, rows.Select(r => r.Operand).ToArray(),
                new(0, 0, lo), new(0, 0, hi), options.CancellationToken, surfaceWall: true);
            var cutRows = rows.Where(r => r.Operand.Represented).SelectMany(r => r.Lines).ToHashSet();
            Vector3 ToWorld(Vector3 p) => origin + x * p.X + y * p.Y + n * p.Z;
            Vector3 ToPlane(Vector3 p) => new(Vector3.Dot(p - origin, x), Vector3.Dot(p - origin, y), Vector3.Dot(p - origin, n));
            var worldShaped = rows.Count == 0 ? mesh : Verified(TransformMesh(shaped, ToWorld), options.CancellationToken);
            foreach (var bore in boundedBores)
            {
                if (bore.Hole.Depth == 0 && TryPlaneWallBore(TransformMesh(worldShaped, ToPlane), PlaneHoleRing(bore.Hole, options.ArcSegments), options.CancellationToken) is { } patched)
                {
                    var replacement = TransformMesh(patched, ToWorld);
                    if (PrintableMeshTopologyValidator.Validate(replacement, cancellationToken: options.CancellationToken).IsPrintable)
                    {
                        worldShaped = replacement;
                        cutRows.Add(bore.Hole.LineNumber);
                        continue;
                    }
                }
                var worldCutter = TransformMesh(bore.Cutter, ToWorld);
                var cut = BspMeshBoolean.Subtract(worldShaped, worldCutter, cancellationToken: options.CancellationToken);
                if (!cut.Succeeded && bore.Hole.Depth > 0)
                {
                    var localCut = BspMeshBoolean.Subtract(TransformMesh(worldShaped, ToPlane), bore.Cutter, cancellationToken: options.CancellationToken);
                    if (localCut.Mesh is { } cutMesh && localCut.LeftInputValidation!.SignedVolumeCubicMillimetres - localCut.OutputValidation!.SignedVolumeCubicMillimetres > 1e-5)
                    {
                        var candidate = TransformMesh(cutMesh, ToWorld);
                        if (PrintableMeshTopologyValidator.Validate(candidate, cancellationToken: options.CancellationToken).IsPrintable)
                        {
                            worldShaped = candidate;
                            cutRows.Add(bore.Hole.LineNumber);
                            continue;
                        }
                    }
                }
                if (!cut.Succeeded)
                {
                    // A different sampling density avoids near-coincident facet intersections on a thin wall.
                    foreach (int detail in new[] { 20, 16, 32, 12 }.Where(d => d != options.ArcSegments && bore.Hole.Depth == 0))
                    {
                        var ring = PlaneHoleRing(bore.Hole, detail);
                        var retry = UnifiedProfileMeshBuilder.BuildPlanarRegion(ring, null, bore.Low, bore.High,
                            UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ);
                        cut = BspMeshBoolean.Subtract(worldShaped, TransformMesh(retry, ToWorld), cancellationToken: options.CancellationToken);
                        if (cut.Succeeded)
                        {
                            boreDetail[bore.Hole.LineNumber] = detail;
                            warnings.Add(new()
                            {
                                Code = "PLANE-BORE-DETAIL",
                                LineNumber = bore.Hole.LineNumber,
                                Message = $"Plane bore used {detail} arc segments after its first mesh failed validation."
                            });
                            break;
                        }
                    }
                }
                if (cut.Mesh is { } result && cut.LeftInputValidation!.SignedVolumeCubicMillimetres - cut.OutputValidation!.SignedVolumeCubicMillimetres > 1e-5)
                {
                    worldShaped = result;
                    cutRows.Add(bore.Hole.LineNumber);
                }
                else
                {
                    // Long, thin custom sections can lose precision in a BSP split.
                    // Sweep along the plane X axis and retain the identical bounded cutter.
                    try
                    {
                        static Vector3 AlongX(Vector3 p) => new(p.Y, p.Z, p.X);
                        static Vector3 Back(Vector3 p) => new(p.Z, p.X, p.Y);
                        var oriented = TransformMesh(worldShaped, p => AlongX(ToPlane(p)));
                        var operand = new LongitudinalSectionMesher.Operand(TransformMesh(bore.Cutter, AlongX), 0, true);
                        var candidate = LongitudinalSectionMesher.Build(oriented, [operand], new(0, 0, oriented.Vertices.Min(p => p.Z) - 1),
                            new(0, 0, oriented.Vertices.Max(p => p.Z) + 1), options.CancellationToken);
                        if (!operand.Represented) throw new InvalidDataException("No intersection with the addressed material.");
                        worldShaped = Verified(TransformMesh(candidate, p => ToWorld(Back(p))), options.CancellationToken);
                        cutRows.Add(bore.Hole.LineNumber);
                    }
                    catch (InvalidDataException failure)
                    {
                        warnings.Add(new() { Code = "PLANE-CUT", LineNumber = bore.Hole.LineNumber, Message = "The plane bore could not remove a validated volume. " + failure.Message });
                    }
                }
            }
            mesh = worldShaped;
            applied.UnionWith(cutRows);
            foreach (var row in rows.Where(r => !r.Operand.Represented))
                warnings.Add(new() { Code = "PLANE-CUT", LineNumber = row.Lines[0], Message = "Plane footprint does not overlap the addressed material." });
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException)
        {
            foreach (var line in contours.Select(c => c.StartLine).Concat(holes.Select(h => h.LineNumber)))
                warnings.Add(new() { Code = "PLANE-CUT", LineNumber = line, Message = $"E{plane.PlaneNumber} cut could not be committed. {e.Message}" });
        }
        return mesh;
    }

    // Intersect a line in plane-local Z with the current shell. Coalesce the two
    // triangles of a planar face before pairing the material entry/exit heights.
    private static (float Low, float High)? PlaneWallAt(Mesh mesh, Vector2 p) =>
        PlaneIntervalsAt(mesh, p) is { Count: > 0 } walls ? walls[0] : null;

    private static List<(float Low, float High)> PlaneIntervalsAt(Mesh mesh, Vector2 p)
    {
        var hits = new List<float>();
        for (int i = 0; i < mesh.Triangles.Count; i += 3)
        {
            var a = mesh.Vertices[mesh.Triangles[i]];
            var b = mesh.Vertices[mesh.Triangles[i + 1]] - a;
            var c = mesh.Vertices[mesh.Triangles[i + 2]] - a;
            double det = (double)b.X * c.Y - (double)b.Y * c.X;
            if (Math.Abs(det) < 1e-10) continue;
            double x = p.X - a.X, y = p.Y - a.Y;
            double u = (x * c.Y - y * c.X) / det, v = (b.X * y - b.Y * x) / det;
            if (u >= -1e-6 && v >= -1e-6 && u + v <= 1.000001) hits.Add(a.Z + (float)(u * b.Z + v * c.Z));
        }
        hits.Sort();
        var heights = new List<float>();
        foreach (float hit in hits) if (heights.Count == 0 || hit - heights[^1] > .0001f) heights.Add(hit);
        if (heights.Count % 2 != 0) return [];
        var walls = new List<(float Low, float High)>();
        for (int i = 0; i < heights.Count; i += 2) walls.Add((heights[i], heights[i + 1]));
        return walls.OrderBy(w => Math.Max(0, Math.Max(w.Low, -w.High))).ToList();
    }

    private static List<Vector2> PlaneHoleRing(DstvHoleOperation hole, int segments) =>
        hole.SlotLength.HasValue ? BuildSlotRing((float)hole.X, (float)hole.Y, (float)hole.Diameter,
                        (float)hole.SlotLength.Value, (float)(hole.SlotWidth ?? 0), (float)(hole.Angle ?? 0), segments) :
                        BuildCircleRing((float)hole.X, (float)hole.Y, (float)hole.Diameter / 2, segments);

    private static void ClipPhysicalSegment(Vector3 a, Vector3 b, List<ContourEdgeCandidate> edges, List<Vector3> kept)
    {
        const float tolerance = .035f;
        Vector3 delta = b - a;
        float length = delta.Length();
        if (length < 1e-5f)
        {
            if (edges.Any(e => Vector3.DistanceSquared(e.A, a) < tolerance * tolerance || Vector3.DistanceSquared(e.B, a) < tolerance * tolerance))
                kept.AddRange([a, a]);
            return;
        }
        Vector3 unit = delta / length;
        foreach (var edge in edges)
        {
            float u = Vector3.Dot(edge.A - a, unit), v = Vector3.Dot(edge.B - a, unit);
            float from = Math.Max(0, Math.Min(u, v)), to = Math.Min(length, Math.Max(u, v));
            if (to - from < 1e-5f || Vector3.DistanceSquared(a + u * unit, edge.A) > tolerance * tolerance ||
                Vector3.DistanceSquared(a + v * unit, edge.B) > tolerance * tolerance) continue;
            kept.Add(Vector3.Lerp(edge.A, edge.B, (from - u) / (v - u)));
            kept.Add(Vector3.Lerp(edge.A, edge.B, (to - u) / (v - u)));
        }
    }

    private static List<Polyline3> SurvivingHolePaths(List<Polyline3> paths, Mesh final, List<DstvHoleOperation> holes)
    {
        if (holes.Count == 0 || paths.Count == 0) return paths;
        var edges = ExtractContourEdgeCandidates(ExtractTriangleSoup(final));
        var result = new List<Polyline3>();
        var sourceLines = holes.Select(h => h.LineNumber).ToHashSet();
        foreach (var path in paths)
        {
            if (!sourceLines.Contains(path.SourceLine)) { result.Add(path); continue; }
            var kept = new List<Vector3>();
            int count = path.Points.Count;
            for (int i = 0; i < (path.Closed ? count : count - 1); i++) ClipPhysicalSegment(path.Points[i], path.Points[(i + 1) % count], edges, kept);
            for (int i = 0; i + 1 < kept.Count; i += 2)
                result.Add(new() { SourceLine = path.SourceLine, DisplayLayer = path.DisplayLayer, Points = [kept[i], kept[i + 1]] });
        }
        return result;
    }

    private static Mesh Verified(Mesh candidate, CancellationToken token)
    {
        var topology = PrintableMeshTopologyValidator.Validate(candidate, cancellationToken: token);
        if (!topology.IsPrintable) throw new InvalidDataException("Cut failed closed-solid validation. " + topology.ToDiagnosticText());
        return candidate;
    }
}
