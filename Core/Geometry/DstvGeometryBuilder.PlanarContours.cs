using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    internal readonly record struct PlanarContourFrame(bool Vertical, float Low, float High, float OriginQ, float SignQ)
    {
        internal float Q(float world) => (world - OriginQ) * SignQ;
        internal float World(float q) => OriginQ + SignQ * q;
        internal bool Contains(LongitudinalSectionMesher.XY p)
        {
            double depth = Vertical ? p.X : p.Y;
            return depth > Low - 1e-7 && depth < High + 1e-7;
        }
    }

    internal static bool TryPlanarContourFrame(Headerizer header, DstvFace face, out PlanarContourFrame frame)
    {
        string profile = header.StCodeProfile?.Trim().ToUpperInvariant() ?? string.Empty;
        float w = header.NbFlangeWidth / 2, h = header.NbProfileHeight / 2;
        float tw = header.NbWebThickness, tf = header.NbFlangeThickness;
        frame = (profile, face) switch
        {
            ("L", DstvFace.Front or DstvFace.Behind) => new(true, w - tw, w, -h, 1),
            ("L", DstvFace.Bottom or DstvFace.Top) => new(false, -h, -h + tf, w, -1),
            ("U", DstvFace.Front or DstvFace.Behind) => new(true, w - tw, w, -h, 1),
            ("U", DstvFace.Bottom) => new(false, -h, -h + tf, w, -1),
            ("U", DstvFace.Top) => new(false, h - tf, h, w, -1),
            ("M", DstvFace.Front) => new(true, w - tw, w, -h, 1),
            ("M", DstvFace.Behind) => new(true, -w, -w + tw, -h, 1),
            ("M", DstvFace.Bottom) => new(false, -h, -h + tf, -w, 1),
            ("M", DstvFace.Top) => new(false, h - tf, h, -w, 1),
            ("T", DstvFace.Front or DstvFace.Behind) => new(true, -tw / 2, tw / 2, -h, 1),
            ("T", DstvFace.Top or DstvFace.Bottom) => new(false, h - tf, h, -w, 1),
            _ => default
        };
        return frame.High > frame.Low;
    }

    private static Mesh BuildPlanarProfileContours(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, out Mesh profileBoundarySourceMesh, out Mesh featureEdgeSourceMesh,
        out HashSet<int> applied, Mesh? sectionStock = null,
        Func<DstvFace, PlanarContourFrame?>? sectionFrame = null,
        Action<AddPlanarContourOperand>? addStages = null,
        Func<DstvFace, float, float, PlanarContourFrame?>? openingFrame = null)
    {
        var h = part.Header;
        var stock = sectionStock ?? UnifiedProfileMeshBuilder.BuildNominal(h, options.ArcSegments);
        bool TryFrame(DstvFace face, out PlanarContourFrame frame, out string? reason, (float Min, float Max)? span = null)
        {
            reason = null;
            if (sectionFrame is null) return TryPlanarContourFrame(h, face, out frame);
            try
            {
                var resolved = span.HasValue && openingFrame != null ? openingFrame(face, span.Value.Min, span.Value.Max) : sectionFrame(face);
                frame = resolved.GetValueOrDefault();
                return resolved.HasValue;
            }
            catch (InvalidDataException failure)
            {
                frame = default;
                reason = failure.Message;
                return false;
            }
        }
        // The header end angles constrain the stock, including material in an inside fillet.
        // Taking the intersection with the face loops reconciles equivalent end descriptions.
        LongitudinalSectionMesher.Plane EndPlane(float web, float flange, bool atStart)
        {
            if (Math.Abs(web) >= 89.99f || Math.Abs(flange) >= 89.99f)
                throw new InvalidDataException("Header skew is outside the supported longitudinal projection.");
            double y = -Math.Tan(web * Math.PI / 180);
            double x = -Math.Tan(flange * Math.PI / 180);
            if (web != 0 && TryFrame(DstvFace.Front, out var webFrame, out _))
                y *= webFrame.SignQ;
            if (flange != 0 && TryFrame(DstvFace.Bottom, out var flangeFrame, out _))
                x *= flangeFrame.SignQ;
            double extent = (Math.Abs(x) * h.NbFlangeWidth + Math.Abs(y) * h.NbProfileHeight) / 2;
            return new(x, y, atStart ? -h.NbLength / 2 + extent : h.NbLength / 2 - extent);
        }
        var start = EndPlane(h.NbWebStartCut, h.NbFlangeStartCut, true);
        var end = EndPlane(h.NbWebEndCut, h.NbFlangeEndCut, false);
        var operands = new List<LongitudinalSectionMesher.Operand>();
        var ownership = new List<(LongitudinalSectionMesher.Operand Mask, int[] Rows)>();
        void Warn(int line, string code, string reason) =>
            warnings.Add(new DstvParseWarning { LineNumber = line, Code = code, Message = reason });
        void AddWall(List<Vector2> low, List<Vector2> high, PlanarContourFrame frame, DstvFace face, bool opening,
            int[] rows, Func<LongitudinalSectionMesher.XY, bool>? inWall = null)
        {
            // Section rays run parallel to Z. The two caps are parallel to these rays,
            // so only the connecting faces contribute interval endpoints. Keeping their
            // original vertex correspondence also preserves collinear preparation changes.
            var surface = new Mesh();
            Vector3 Position(Vector2 p, float depth) => frame.Vertical
                ? new(depth, frame.World(p.Y), p.X - h.NbLength / 2)
                : new(frame.World(p.Y), depth, p.X - h.NbLength / 2);
            surface.Vertices.AddRange(low.Select(p => Position(p, frame.Low)));
            surface.Vertices.AddRange(high.Select(p => Position(p, frame.High)));
            for (int i = 0; i < low.Count; i++)
            {
                int j = (i + 1) % low.Count;
                surface.Triangles.AddRange([i, j, j + low.Count, i, j + low.Count, i + low.Count]);
            }
            var operand = new LongitudinalSectionMesher.Operand(surface, (int)face, opening, inWall ?? frame.Contains);
            operands.Add(operand);
            ownership.Add((operand, rows));
        }
        void Add(List<Vector2> low, List<Vector2> high, PlanarContourFrame frame, DstvFace face, bool opening, int[] rows)
        {
            // NC1 rounds coordinates to hundredths. Keep coincident AK and header miter
            // faces on one plane, including both ends of a prepared edge through the web.
            const double endCoordinateTolerance = .011;
            double Height(LongitudinalSectionMesher.Plane plane, Vector2 p, float depth)
            {
                float q = frame.World(p.Y);
                return plane.At(frame.Vertical ? new(depth, q) : new(q, depth)) + h.NbLength / 2;
            }
            bool OnMiter(LongitudinalSectionMesher.Plane plane, Vector2 p, float depth) =>
                (plane.A != 0 || plane.B != 0) && Math.Abs(p.X - Height(plane, p, depth)) <= endCoordinateTolerance;
            Vector2 Snap(Vector2 p, float depth)
            {
                if (OnMiter(start, p, depth)) p.X = (float)Height(start, p, depth);
                else if (OnMiter(end, p, depth)) p.X = (float)Height(end, p, depth);
                return p;
            }
            if (!opening)
            {
                low = low.Select(p => Snap(p, frame.Low)).ToList();
                high = high.Select(p => Snap(p, frame.High)).ToList();
            }
            List<Vector2> ContinueIntoRoot(bool fromLow, float depth)
            {
                var inside = fromLow ? low : high;
                if (opening) return inside;
                return inside.Select((p, i) =>
                {
                    // A separate square setback can touch a skew plane on just one
                    // skin. Continue the miter only when both skins follow that plane.
                    if (OnMiter(start, low[i], frame.Low) && OnMiter(start, high[i], frame.High))
                        p.X = (float)Height(start, p, depth);
                    else if (OnMiter(end, low[i], frame.Low) && OnMiter(end, high[i], frame.High))
                        p.X = (float)Height(end, p, depth);
                    return p;
                }).ToList();
            }
            AddWall(low, high, frame, face, opening, rows);
            // Continue the inside-face contour through the rounded heel. Wall thickness
            // alone leaves a narrow longitudinal rib when both legs have a square setback.
            string profile = h.StCodeProfile.ToUpperInvariant();
            if (profile == "I" && h.NbRadius > 0 && TryFrame(face, out var beamWall, out _))
            {
                // A beam's four root fillets lie between the nominal web/flange slabs.
                // Continue the edge at the inner wall surface through that material only.
                bool Root(LongitudinalSectionMesher.XY p) =>
                    Math.Abs(p.X) > h.NbWebThickness / 2 && Math.Abs(p.Y) < h.NbProfileHeight / 2 - h.NbFlangeThickness;
                if ((frame.Vertical || face == DstvFace.Top) && Math.Abs(frame.Low - beamWall.Low) < 1e-5)
                {
                    var extra = frame with { Low = frame.Low - h.NbRadius, High = frame.Low };
                    AddWall(ContinueIntoRoot(true, extra.Low), low, extra, face, opening, rows, p => extra.Contains(p) && Root(p));
                }
                if ((frame.Vertical || face == DstvFace.Bottom) && Math.Abs(frame.High - beamWall.High) < 1e-5)
                {
                    var extra = frame with { Low = frame.High, High = frame.High + h.NbRadius };
                    AddWall(high, ContinueIntoRoot(false, extra.High), extra, face, opening, rows, p => extra.Contains(p) && Root(p));
                }
                return;
            }
            if (sectionStock != null || profile is not ("L" or "U") || h.NbRadius <= 0 ||
                !TryFrame(face, out var wall, out _))
                return;
            bool towardLow = frame.Vertical || profile == "U" && face == DstvFace.Top;
            if (towardLow ? Math.Abs(frame.Low - wall.Low) > 1e-5 : Math.Abs(frame.High - wall.High) > 1e-5)
                return;
            var extension = towardLow
                ? frame with { Low = frame.Low - h.NbRadius, High = frame.Low }
                : frame with { Low = frame.High, High = frame.High + h.NbRadius };
            bool InFillet(LongitudinalSectionMesher.XY p)
            {
                if (!extension.Contains(p))
                    return false;
                if (!frame.Vertical)
                    return p.X < h.NbFlangeWidth / 2 - h.NbWebThickness;
                return p.Y > -h.NbProfileHeight / 2 + h.NbFlangeThickness &&
                    (profile != "U" || p.Y < h.NbProfileHeight / 2 - h.NbFlangeThickness);
            }
            var ring = towardLow ? low : high;
            var continuation = ContinueIntoRoot(towardLow, towardLow ? extension.Low : extension.High);
            AddWall(towardLow ? continuation : ring, towardLow ? ring : continuation, extension, face, opening, rows, InFillet);
        }
        foreach (var block in part.OuterBorders.Concat(part.InnerBorders))
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            var points = block.Points;
            if (points.Count < 4 || block.ReferencePlane is not null || points.Any(p => p.Face != points[0].Face) ||
                Math.Abs(points[0].X - points[^1].X) > .001 || Math.Abs(points[0].Y - points[^1].Y) > .001)
            {
                Warn(block.StartLine, "CONTOUR-UNRESOLVED", "Contour requires one supported wall and an explicitly closed point sequence.");
                continue;
            }
            var face = points[0].Face;
            // An inner cut removes material only inside its footprint. An outer contour
            // also trims the surrounding stock, so its wall must resolve over the face.
            var span = SectionOpeningSpan(h.StCodeProfile.Trim().ToUpperInvariant(), block, options.ArcSegments);
            if (!TryFrame(face, out var frame, out var wallReason, span))
            {
                Warn(block.StartLine, "CONTOUR-WALL-UNRESOLVED", wallReason ?? "The contour's source face has no supported wall on this profile.");
                continue;
            }
            bool inner = block.Code == "IK";
            ExpandPreparedRing(points, options.ArcSegments, Warn, out var ring, out var edges);
            if (ring.Count < 3 || Math.Abs(SignedArea(ring)) < 1e-8 || HasRingSelfIntersection(ring))
            {
                Warn(block.StartLine, "CONTOUR-INVALID", "Contour is degenerate or self-intersects.");
                continue;
            }
            int[] rows = points.Select(p => p.LineNumber).Prepend(block.StartLine).ToArray();
            if (!edges.Any(p => p.BevelPrimaryAngleDeg != 0 || p.BevelSecondaryAngleDeg != 0))
            {
                Add(ring, ring, frame, face, inner, rows);
                continue;
            }

            // DSTV Phi/Y describes the outgoing edge in cross section. Y is the
            // distance from the lower surface. The bevel affects only material on
            // its side of Y. IK removes material outside the nominal opening.
            bool lowerAtHigh = face is DstvFace.Bottom or DstvFace.Behind ||
                (h.StCodeProfile.Equals("L", StringComparison.OrdinalIgnoreCase) && face == DstvFace.Front);
            if (!TryPreparationSlices(ring, edges, inner, frame.Low, frame.High, lowerAtHigh, out var slices))
            {
                Warn(block.StartLine, block.Code + "-PREPARATION-PREVIEW-APPROXIMATION",
                    "Applied the nominal contour. The preparation depth, angle or offset boundary could not form a valid loft.");
                Add(ring, ring, frame, face, inner, rows);
                continue;
            }
            for (int i = 1; i < slices.Count; i++)
            {
                var layer = frame with { Low = slices.Keys[i - 1], High = slices.Keys[i] };
                Add(slices.Values[i - 1], slices.Values[i], layer, face, inner, rows);
            }
        }
        addStages?.Invoke(Add);
        foreach (var hole in part.Holes)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            if (!TryFrame(hole.Face, out var frame, out var wallReason) || hole.Diameter <= 0 ||
               hole.IsCountersink || hole.Depth > 0 && hole.Depth < frame.High - frame.Low - .05)
            {
                Warn(hole.LineNumber, "BO-WALL-UNRESOLVED", wallReason ?? "This bore requires a different wall or depth construction.");
                continue;
            }
            var ring = hole.SlotLength.HasValue
                ? BuildSlotRing((float)hole.X, (float)hole.Y, (float)hole.Diameter, (float)hole.SlotLength.Value,
                    (float)(hole.SlotWidth ?? 0), (float)(hole.Angle ?? 0), options.ArcSegments)
                : BuildCircleRing((float)hole.X, (float)hole.Y, (float)hole.Diameter / 2, Math.Max(16, options.ArcSegments));
            Add(ring, ring, frame, hole.Face, true, [hole.LineNumber]);
        }

        var mesh = LongitudinalSectionMesher.Build(stock, operands, start, end, options.CancellationToken);
        var report = PrintableMeshTopologyValidator.Validate(mesh, cancellationToken: options.CancellationToken);
        if (!report.IsPrintable && report.ConnectedComponentCount > 1 &&
            report.Issues.All(issue => issue.Code == PrintableMeshTopologyCodes.DisconnectedComponents))
            throw new InvalidDataException($"The contours leave {report.ConnectedComponentCount} disjoint solids. A single connected part is required.");
        if (!report.IsPrintable)
        {
            var failure = new InvalidDataException("Planar contour shell validation failed. " + report.ToDiagnosticText());
            failure.Data[nameof(PrintableMeshTopologyReport)] = report;
            throw failure;
        }
        applied = [];
        foreach (var group in ownership.GroupBy(item => item.Rows))
        {
            if (group.Any(item => item.Mask.Represented))
                applied.UnionWith(group.Key);
            else
                Warn(group.Key[0], "CONTOUR-OUTSIDE-MATERIAL", "This footprint has no material on the addressed wall.");
        }
        profileBoundarySourceMesh = stock;
        featureEdgeSourceMesh = mesh;
        mesh.ContourArcSegments = options.ArcSegments;

        Warn(0, "VALIDATED-SOLID-PREVIEW", $"Built closed {h.StCodeProfile} face-contour stock with {report.AcceptedTriangleCount} triangles.");
        return mesh;
    }
    private static void ExpandPreparedRing(List<DstvContourPoint> points, int segments, Action<int,string,string> Warn,
        out List<Vector2> ring, out List<DstvContourPoint> edges)
    {
        ring = [];
        edges = [];
        for (int i = 0; i < points.Count - 1; i++)
        {
            var point = points[i];
            Vector2 from = new((float)point.X, (float)point.Y);
            Vector2 to = new((float)points[i + 1].X, (float)points[i + 1].Y);
            if (Vector2.DistanceSquared(from, to) <= 1e-10f)
                continue;
            ring.Add(from);
            edges.Add(point);
            if (Math.Abs(point.Radius) > 1e-6)
            {
                if (TryBuildArcSegment(from, to, point.RadiusInCoordinatePlane, segments, out var arc) && arc is not null)
                {
                    ring.AddRange(arc.Take(arc.Count - 1));
                    edges.AddRange(Enumerable.Repeat(point, arc.Count - 1));
                }
                else
                    Warn(point.LineNumber, "CONTOUR-ARC", "The arc radius cannot span its chord. A straight segment is shown.");
            }
        }
    }

    private static bool TryPreparationSlices(List<Vector2> ring, List<DstvContourPoint> edges, bool inner,
        float low, float high, bool lowerAtHigh, out SortedList<float,List<Vector2>> slices)
    {
        float thickness = high - low;
        var depths = new SortedSet<float> { 0, thickness };
        bool valid = true;
        foreach (var point in edges)
        {
            Register(point.BevelPrimaryAngleDeg, point.BevelPrimaryDepth);
            Register(point.BevelSecondaryAngleDeg, point.BevelSecondaryDepth);
        }
        void Register(double angle, double depth)
        {
            // Some producers write (0,T),(-90,0) for a square cut. Its
            // second preparation has zero depth everywhere in the wall.
            if (angle == 0 || (angle == -90 && depth == 0) || (angle == 90 && Math.Abs(depth - thickness) < 1e-5))
                return;
            if (!double.IsFinite(angle) || Math.Abs(angle) >= 89.99 || !double.IsFinite(depth) ||
                depth < -.05 || depth > thickness + .05)
                valid = false;
            else if (depth > .0001 && depth < thickness - .0001)
                depths.Add((float)depth);
        }
        static double Inset(double phi, double y, double depth)
        {
            double height = Math.Max(0, phi > 0 ? depth - y : y - depth);
            return phi == 0 || height < 1e-6 ? 0 : height * Math.Tan(Math.Abs(phi) * Math.PI / 180);
        }
        // A double bevel can switch the limiting edge inside a depth interval.
        var breaks = depths.ToArray();
        foreach (var p in edges.Where(p => p.BevelPrimaryAngleDeg != 0 && p.BevelSecondaryAngleDeg != 0))
            for (int i = 1; i < breaks.Length; i++)
            {
                double Difference(float depth) => Inset(p.BevelPrimaryAngleDeg, p.BevelPrimaryDepth, depth)
                    - Inset(p.BevelSecondaryAngleDeg, p.BevelSecondaryDepth, depth);
                double a = Difference(breaks[i - 1]), b = Difference(breaks[i]);
                if (a * b < -1e-8)
                    depths.Add((float)(breaks[i - 1] + (breaks[i] - breaks[i - 1]) * a / (a - b)));
            }
        slices = new();
        var preparationBreaks = new bool[ring.Count];
        for (int i = 0; i < ring.Count; i++)
        {
            int previous = (i + ring.Count - 1) % ring.Count;
            var before = edges[previous];
            var after = edges[i];
            if ((before.BevelPrimaryAngleDeg, before.BevelPrimaryDepth, before.BevelSecondaryAngleDeg, before.BevelSecondaryDepth)
                == (after.BevelPrimaryAngleDeg, after.BevelPrimaryDepth, after.BevelSecondaryAngleDeg, after.BevelSecondaryDepth))
                continue;
            var a = Vector2.Normalize(ring[i] - ring[previous]);
            var b = Vector2.Normalize(ring[(i + 1) % ring.Count] - ring[i]);
            preparationBreaks[i] = Math.Abs(a.X * b.Y - a.Y * b.X) < 1e-6 && Vector2.Dot(a, b) > 0;
        }
        foreach (float d in depths)
        {
            if (!valid)
                break;
            float[] insets = edges.Select(p => (float)Math.Max(
                Inset(p.BevelPrimaryAngleDeg, p.BevelPrimaryDepth, d),
                Inset(p.BevelSecondaryAngleDeg, p.BevelSecondaryDepth, d))).ToArray();
            if (!TryBuildOffsetRingByEdgeInsets(ring, insets, out var shifted, inner, preparationBreaks))
            {
                valid = false;
                break;
            }
            float world = lowerAtHigh ? high - d : low + d;
            slices[world] = shifted;
        }
        return valid;
    }

}
