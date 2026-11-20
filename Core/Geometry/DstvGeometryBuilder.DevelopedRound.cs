using System.Numerics;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    // DSTV pp. 13–14 define v as an unrolled plate whose width is the outside circumference.
    // Use one periodic chart and sew it at q=0. A partial chart on a tube retains its radial walls.
    private static Mesh BuildDevelopedRound(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, out Mesh profileBoundarySourceMesh, out Mesh featureEdgeSourceMesh,
        out HashSet<int> applied)
    {
        var header = part.Header;
        float length = header.NbLength, radius = header.NbProfileHeight / 2;
        bool hollow = RoundProfileDesignation.Resolve(header) == "RO";
        float thickness = header.NbFlangeThickness > 0 ? header.NbFlangeThickness : header.NbWebThickness;
        profileBoundarySourceMesh = UnifiedProfileMeshBuilder.BuildNominal(header, options.ArcSegments);
        float period = 2 * MathF.PI * radius;
        var rings = new List<DevelopedRing>();
        void Warn(int line, string message, string code = "ROUND-CONTOUR-DISPLAY") => warnings.Add(new DstvParseWarning
        { LineNumber = line, Code = code, Message = message });
        void Read(DstvContourBlock block, bool inner)
        {
            if (block.Points.Count < 4 || block.ReferencePlane is not null ||
                block.Points.Any(p => p.Face != DstvFace.Front))
            {
                Warn(block.StartLine, "A developed round contour requires a closed loop on face v.");
                return;
            }
            var points = block.Points;
            static Vector2 UV(DstvContourPoint p) => new((float)p.X, (float)p.Y);
            if (Vector2.Distance(UV(points[0]), UV(points[^1])) > .011f)
            {
                Warn(block.StartLine, "The developed contour does not close at its first coordinate.");
                return;
            }
            var path = new List<DevelopedEdge>();
            for (int i = 1; i < points.Count; i++)
            {
                var a = UV(points[i - 1]);
                var b = UV(points[i]);
                List<Vector2> steps = [b];
                if (Math.Abs(points[i - 1].Radius) > Epsilon)
                {
                    if (!TryBuildArcSegment(a, b, points[i - 1].Radius, options.ArcSegments, out var arc) || arc is null)
                    {
                        Warn(points[i - 1].LineNumber, "The developed contour arc cannot connect its endpoints.");
                        return;
                    }
                    steps = arc;
                }
                foreach (var step in steps)
                {
                    if (Vector2.Distance(a, step) > Epsilon) path.Add(new(a, step, points[i].LineNumber));
                    a = step;
                }
            }
            if (path.Count < 3 || path.Any(e => !float.IsFinite(e.A.X) || !float.IsFinite(e.A.Y) ||
                e.A.X < -.011f || e.A.X > length + .011f) ||
                path.Max(e => e.A.Y) - path.Min(e => e.A.Y) > period + .012f)
            {
                Warn(block.StartLine, "The developed contour exceeds the stock length or a full turn of the outside circumference.");
                return;
            }
            if (points.Any(p => Math.Abs(p.BevelPrimaryAngleDeg) > Epsilon || Math.Abs(p.BevelSecondaryAngleDeg) > Epsilon))
                Warn(block.StartLine, "The developed footprint is displayed; its through-thickness edge preparation is omitted.", "ROUND-PREPARATION-OMITTED");
            // Normalize the coordinate chart, including circumference rounded to NC1 precision.
            float shift = MathF.Floor((path.Min(e => e.A.Y) + .006f) / period) * period;
            Vector2 Align(Vector2 p)
            {
                float q = p.Y - shift;
                float seam = MathF.Round(q / period) * period;
                return new(p.X, Math.Abs(q - seam) < .006f ? seam : q);
            }
            path = path.Select(e => new DevelopedEdge(Align(e.A), Align(e.B), e.Line)).ToList();
            var polygon = path.Select(e => e.A).ToList();
            if (Math.Abs(SignedArea(polygon)) < 1e-7 || HasRingSelfIntersection(polygon))
            {
                Warn(block.StartLine, "The developed contour crosses itself or has zero area.");
                return;
            }
            rings.Add(new(inner, block.StartLine, points[0].LineNumber, Align(UV(points[0])), path));
        }
        foreach (var b in part.OuterBorders) Read(b, false);
        foreach (var b in part.InnerBorders) Read(b, true);
        if (hollow && (thickness <= 0 || thickness >= radius))
            throw new InvalidDataException("Round tube wall thickness must be positive and smaller than the outside radius.");

        Vector2[] stock = [new(0, 0), new(length, 0), new(length, period), new(0, period)];
        var nominal = new DevelopedRing(false, 0, 0, stock[0], Enumerable.Range(0, 4)
            .Select(i => new DevelopedEdge(stock[i], stock[(i + 1) % 4], 0)).ToList());
        if (!rings.Any(r => !r.Inner)) rings.Insert(0, nominal);
        var mates = new Dictionary<int, int>();
        if (!hollow)
        {
            foreach (var r in rings.Where(r => r.Inner).ToArray())
            {
                if (mates.ContainsKey(r.Block)) continue;
                var candidates = rings.Where(s => s.Inner && r.Block != s.Block && !mates.ContainsKey(s.Block) && r.Mirrors(s, period)).ToArray();
                if (candidates.Length == 1 && rings.Count(s => s.Inner && s != candidates[0] && s.Mirrors(candidates[0], period)) == 1)
                {
                    mates[r.Block] = candidates[0].Block;
                    mates[candidates[0].Block] = r.Block;
                }
            }
            rings.RemoveAll(r =>
            {
                if (!r.Inner || mates.ContainsKey(r.Block)) return false;
                Warn(r.Block, "This solid-bar opening has no unique opposite contour defining a through passage. Its depth is unspecified.");
                return true;
            });
        }
        Mesh Validate(List<DevelopedRing> candidate)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            var activePairs = mates.Where(p => candidate.Any(r => r.Block == p.Key)).ToDictionary();
            var builder = new DevelopedRoundSurface(candidate, length, radius, hollow ? radius - thickness : 0, options);
            Mesh solid = builder.Build(activePairs);
            var report = PrintableMeshTopologyValidator.Validate(solid, cancellationToken: options.CancellationToken);
            if (!report.IsPrintable) throw new InvalidDataException(report.ToDiagnosticText());
            return solid;
        }
        Mesh mesh;
        try
        {
            mesh = Validate(rings);
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or ArgumentException)
        {
            // Keep independent, printable cuts if a conflicting pair of cutouts, a disconnected
            // outer loop, or an indeterminate solid-bar end prevents the combined publication.
            List<DevelopedRing> accepted = [nominal];
            mesh = Validate(accepted);
            foreach (var r in rings.Where(r => r.Block != 0))
            {
                if (mates.TryGetValue(r.Block, out int mate) && mate < r.Block) continue;
                var trial = accepted.Where(item => r.Inner || item.Block != 0).Append(r).ToList();
                if (mate != 0) trial.Add(rings.Single(other => other.Block == mate));
                try
                {
                    mesh = Validate(trial);
                    accepted = trial;
                }
                catch (Exception failure) when (failure is InvalidDataException or InvalidOperationException or ArgumentException)
                {
                    Warn(r.Block, $"Omitted developed contour at row {r.Block}: {failure.Message}");
                    if (mate != 0) Warn(mate, $"The matching through passage at row {r.Block} could not be constructed.");
                }
            }
            rings = accepted;
        }
        applied = new HashSet<int>();
        foreach (var ring in rings.Where(r => r.Block > 0))
        {
            if (!ring.Edges.Any(e => mesh.DevelopedContourEdges.ContainsKey(e.Line)))
            {
                Warn(ring.Block, "The contour produced no boundary on the retained cylindrical material.");
                continue;
            }
            applied.Add(ring.Block);
            applied.Add(ring.FirstLine);
            foreach (var e in ring.Edges) applied.Add(e.Line);
        }
        foreach (var hole in part.Holes)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            if (!TryCreateHoleCutDescriptor(hole, header, HoleCoordinateMode.LegacyProfile, ExtractTriangleSoup(mesh), out var descriptor, out string reason))
            {
                Warn(hole.LineNumber, reason);
                continue;
            }
            MeshBooleanResult result;
            try
            {
                var cutter = BuildValidatedHoleCutter(descriptor, options.ArcSegments);
                result = BspMeshBoolean.Subtract(mesh, cutter, cancellationToken: options.CancellationToken);
            }
            catch (Exception failure) when (failure is InvalidDataException or InvalidOperationException or ArgumentException)
            {
                Warn(hole.LineNumber, $"The round solid retains its contours. BO could not be applied: {failure.Message}");
                continue;
            }
            if (!result.Succeeded || result.Mesh is null || !PrintableMeshTopologyValidator.Validate(result.Mesh, cancellationToken: options.CancellationToken).IsPrintable)
            {
                Warn(hole.LineNumber, "The BO subtraction did not produce a closed cylindrical display mesh.");
                continue;
            }
            // The Boolean can trim a contour. Only retain handles still supported by output edges.
            var remaining = ExtractTriangleSoup(result.Mesh);
            foreach (var (line, segments) in mesh.DevelopedContourEdges)
            {
                var kept = new List<Vector3>();
                for (int i = 0; i < segments.Length; i += 2)
                {
                    var a = segments[i]; var b = segments[i + 1];
                    if (remaining.Any(t => SegmentOnTriangleEdge(a, b, t))) { kept.Add(a); kept.Add(b); }
                }
                if (kept.Count > 0) result.Mesh.DevelopedContourEdges[line] = kept.ToArray();
            }
            mesh = result.Mesh;
            applied.Add(hole.LineNumber);
        }
        AddUnappliedCutPlaneWarning(part, warnings);
        warnings.Add(new DstvParseWarning
        {
            Code = "VALIDATED-SOLID-PREVIEW",
            Message = $"Published closed {header.StCodeProfile} developed-contour geometry with {mesh.Triangles.Count / 3} triangles and {mesh.DevelopedContourEdges.Count} traceable contour rows."
        });
        featureEdgeSourceMesh = mesh;
        return mesh;
    }

    private static bool SegmentOnTriangleEdge(Vector3 a, Vector3 b, TriangleFace t)
    {
        static bool On(Vector3 p, Vector3 u, Vector3 v)
        {
            var d = v - u; float k = Math.Clamp(Vector3.Dot(p - u, d) / Math.Max(d.LengthSquared(), 1e-15f), 0, 1);
            return Vector3.DistanceSquared(p, u + k * d) < 1e-7f;
        }
        return On(a, t.A, t.B) && On(b, t.A, t.B) || On(a, t.B, t.C) && On(b, t.B, t.C) || On(a, t.C, t.A) && On(b, t.C, t.A);
    }

    private sealed record DevelopedEdge(Vector2 A, Vector2 B, int Line)
    {
        public float Station(float q) => A.X + (q - A.Y) * (B.X - A.X) / (B.Y - A.Y);
    }

    private sealed record DevelopedRing(bool Inner, int Block, int FirstLine, Vector2 First, List<DevelopedEdge> Edges)
    {
        public float MiddleQ => (Edges.Min(e => e.A.Y) + Edges.Max(e => e.A.Y)) * .5f;
        public bool Mirrors(DevelopedRing other, float period)
        {
            if (Edges.Count != other.Edges.Count) return false;
            float half = period / 2;
            if (Math.Abs(Math.Abs(MathF.IEEERemainder(other.MiddleQ - MiddleQ, period)) - half) > .012f) return false;
            Vector2 Mirror(Vector2 p) => new(p.X, other.MiddleQ - (p.Y - MiddleQ));
            static bool Near(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < .012f;
            return Edges.All(e => other.Edges.Any(f => Near(Mirror(e.A), f.B) && Near(Mirror(e.B), f.A) ||
                Near(Mirror(e.A), f.A) && Near(Mirror(e.B), f.B)));
        }
    }
}
