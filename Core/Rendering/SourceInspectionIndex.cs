using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering.Camera;

namespace DSTVER.Core.Rendering;

/// <summary>Selection geometry is independent of both the normal overlay switch and the export mesh.</summary>
internal sealed class InspectionTarget
{
    internal InspectionTarget(string text, IEnumerable<Vector3> vertices, Vector3 normal = default, bool sharedOutline = false)
    {
        Text = text;
        Vertices = vertices.ToImmutableArray();
        Normal = normal;
        SharedOutline = sharedOutline;
        if (Vertices.Length > 0) Bounds = SceneBounds.FromPoints(Vertices);
    }

    internal string Text { get; }
    internal ImmutableArray<Vector3> Vertices { get; }
    internal Vector3 Normal { get; }
    internal bool SharedOutline { get; }
    internal SceneBounds? Bounds { get; }
}

internal sealed class SourceInspectionIndex
{
    private readonly Dictionary<int, InspectionTarget> targets = new();
    private readonly Dictionary<int, string> displayNotices = new();
    private readonly DstvSourceDocument source;
    internal string SourceHash => source.ContentHash;
    internal long EstimatedByteWeight { get; private set; }

    private SourceInspectionIndex(DstvSourceDocument source) => this.source = source;

    internal InspectionTarget? Find(int line) => targets.GetValueOrDefault(line);

    internal string Describe(int line)
    {
        if (Find(line) is { } target)
            return displayNotices.TryGetValue(line, out var detail) ? $"{target.Text} · {detail}" : target.Text;
        if (displayNotices.TryGetValue(line, out var explanation)) return $"No displayed feature · {explanation}";
        if (line < 1 || line > source.Rows.Length) return "Source row unavailable";
        var row = source.Rows[line - 1];
        if (row.RawText.TrimStart().StartsWith("**", StringComparison.Ordinal)) return "Comment";
        if (string.IsNullOrWhiteSpace(row.RawText)) return "Blank line";
        return row.Kind switch
        {
            DstvSourceRowKind.EndMarker => "End of part",
            DstvSourceRowKind.Header => "Header field",
            _ => "No displayed feature for this line"
        };
    }

    internal static SourceInspectionIndex Build(DstvParseResult parsed, GeometryBuildResult geometry,
        PreparedRenderMeshBuffers buffers, int arcSegments, CancellationToken token)
    {
        var index = new SourceInspectionIndex(parsed.SourceDocument);
        var solid = new HashSet<int>();
        var ambiguous = new HashSet<int>();
        foreach (var op in geometry.OperationAccounting)
        {
            token.ThrowIfCancellationRequested();
            foreach (var span in op.SourceSpans)
                for (int line = Math.Max(span.StartLine, 1); line <= Math.Min(span.EndLine, parsed.SourceDocument.Rows.Length); line++)
                {
                    if (op.Status is OperationAccountingStatus.Applied or OperationAccountingStatus.PreviewApplied) solid.Add(line);
                    if (op.Status == OperationAccountingStatus.DuplicateApplication) ambiguous.Add(line);
                }
        }
        solid.ExceptWith(ambiguous);
        var part = parsed.Part;
        bool plate = string.Equals(part.Header.StCodeProfile, "B", StringComparison.OrdinalIgnoreCase);
        var contours = geometry.ContourOverlays.Where(p => p.SourceLine > 0).ToLookup(p => p.SourceLine);
        foreach (var hole in part.Holes)
        {
            token.ThrowIfCancellationRequested();
            if (!solid.Contains(hole.LineNumber)) continue;
            string kind = hole.SlotLength.HasValue ? "Slot" : "Bore";
            string diameter = hole.Diameter.ToString("0.###", CultureInfo.CurrentCulture);
            index.Add(hole.LineNumber, $"{kind} · Face {FaceCode(hole.Face)} · Ø{diameter} mm",
                Paths(contours[hole.LineNumber]), FaceNormal(plate, hole.Face));
        }
        var markings = geometry.MarkingOverlays.ToLookup(p => p.SourceLine);
        foreach (var mark in part.Markings)
        {
            if (ambiguous.Contains(mark.LineNumber)) continue;
            index.Add(mark.LineNumber, $"{mark.Code} marking · Display overlay",
                Paths(markings[mark.LineNumber]), mark.ReferencePlane is null ? FaceNormal(plate, mark.Face) : default);
        }
        foreach (var block in part.ContourMarkings)
        {
            bool clipped = geometry.BuildWarnings.Any(warning => warning.LineNumber == block.StartLine && warning.Code == "MARKING-CLIPPED-TO-MATERIAL");
            string scope = clipped ? "Partially shown · Whole displayed path" : "Whole displayed path";
            var target = new InspectionTarget($"{block.Code} marking · Display overlay · {scope}", Paths(markings[block.StartLine]));
            if (!target.Bounds.HasValue) continue;
            foreach (var point in block.Points.Where(p => !ambiguous.Contains(p.LineNumber)))
                index.targets[point.LineNumber] = target;
        }

        int contourSegments = geometry.SolidMesh.ContourArcSegments ?? arcSegments;
        DstvGeometryBuilder.IndexPhysicalContours(part, buffers, geometry.Fidelity == GeometryFidelity.ExactValidated, solid, contourSegments, geometry.SolidMesh.PlaneBoreSegments, index.Add, token);
        index.IndexContourOwnership(part, geometry.SolidMesh, solid, token);
        foreach (var block in part.OuterBorders.Concat(part.InnerBorders).Concat(part.PlaneContours))
            foreach (var (marker, boundary) in block.ReliefBoundaryLines)
                if (solid.Contains(marker) && index.Find(boundary) is { } edge)
                    index.Add(marker, "Notch instruction ? Relief boundary", edge.Vertices, edge.Normal);
        foreach (int line in ambiguous) index.targets[line] = new("Ambiguous mapping", []);
        index.IndexBlockHeaders(token);
        foreach (var notice in ContourDisplayNotice.Read(parsed.SourceDocument, geometry))
        {
            if (notice.Span is not { } span) continue;
            for (int line = span.StartLine; line <= span.EndLine; line++)
            {
                var row = parsed.SourceDocument.Rows[line - 1];
                if (row.Kind == DstvSourceRowKind.Blank || row.RawText.TrimStart().StartsWith("**", StringComparison.Ordinal)) continue;
                if (index.displayNotices.TryGetValue(line, out string? previous))
                    index.displayNotices[line] = previous + " " + notice.Message;
                else index.displayNotices[line] = notice.Message;
            }
        }
        index.EstimatedByteWeight = index.targets.Count * 48L +
            index.targets.Values.Distinct().Sum(t => t.Vertices.Length * 12L + t.Text.Length * 2L + 96) +
            index.displayNotices.Count * 32L + index.displayNotices.Values.Distinct().Sum(s => s.Length * 2L);
        return index;
    }

    private void Add(int line, string text, IEnumerable<Vector3> vertices, Vector3 normal)
    {
        var target = new InspectionTarget(text, vertices, normal);
        if (line > 0 && target.Bounds.HasValue) targets[line] = target;
    }

    private void IndexContourOwnership(DstvPartModel part, Mesh mesh, HashSet<int> applied, CancellationToken token)
    {
        foreach (var contour in part.OuterBorders.Concat(part.InnerBorders))
        foreach (var face in contour.Points.GroupBy(p => p.Face))
        {
            token.ThrowIfCancellationRequested();
            var rows = face.Where(p => applied.Contains(p.LineNumber)).ToList();
            if (rows.Count == 0) continue;
            string label = $"{contour.Code} contour · Face {FaceCode(face.Key)}";
            foreach (var point in rows)
            {
                if (!mesh.DevelopedContourEdges.TryGetValue(point.LineNumber, out var edges) || edges.Length < 2) continue;
                Vector3 radial = Vector3.Zero;
                foreach (var p in edges) radial += new Vector3(p.X, p.Y, 0);
                radial /= edges.Length;
                // A complete circumference has no single facing direction.
                float radius = new Vector2(edges[0].X, edges[0].Y).Length();
                Vector3 normal = radial.Length() > radius * .05f ? Vector3.Normalize(radial) : Vector3.Zero;
                bool start = point.LineNumber == face.First().LineNumber;
                Add(point.LineNumber, $"{label} · {(start ? "Start point" : "Incoming segment")}", edges, normal);
            }

            var missing = rows.Where(p => !targets.ContainsKey(p.LineNumber)).ToList();
            if (missing.Count == 0) continue;
            // A shared stock boundary or a periodic seam may have no distinct edge.
            // Each such applied row can frame the proven remainder of its own loop.
            // Blocked rows never enter this group, even when nominal stock coincides.
            var confirmed = rows.Select(p => Find(p.LineNumber)).OfType<InspectionTarget>().ToList();
            if (!confirmed.Any(t => t.Vertices.Length > 1 && t.Vertices.Distinct().Skip(1).Any())) continue;
            var whole = new InspectionTarget($"{label} · Whole displayed outline",
                confirmed.SelectMany(t => t.Vertices), sharedOutline: true);
            foreach (var point in missing) targets[point.LineNumber] = whole;
        }
    }

    private void IndexBlockHeaders(CancellationToken token)
    {
        for (int i = 0; i < source.Rows.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            DstvSourceRow row = source.Rows[i];
            if (row.Kind != DstvSourceRowKind.BlockHeader) continue;
            var members = new HashSet<InspectionTarget>();
            int missing = 0;
            for (int j = i + 1; j < source.Rows.Length; j++)
            {
                var child = source.Rows[j];
                if (child.Kind is DstvSourceRowKind.BlockHeader or DstvSourceRowKind.EndMarker) break;
                if (child.Kind != DstvSourceRowKind.BlockData || child.RawText.TrimStart().StartsWith("**", StringComparison.Ordinal)) continue;
                if (Find(child.LineNumber) is { Bounds: not null } member)
                {
                    if (!member.SharedOutline) members.Add(member);
                }
                else missing++;
            }
            if (members.Count == 0) continue;
            string noun = row.BlockCode == "BO" && members.All(m => m.Text.StartsWith("Bore", StringComparison.Ordinal)) ? "bore" :
                row.BlockCode == "BO" && members.All(m => m.Text.StartsWith("Slot", StringComparison.Ordinal)) ? "slot" : "displayed feature";
            string label = row.BlockCode switch
            {
                "AK" => "AK block · Displayed outer contour",
                "IK" => "IK block · Displayed inner contour",
                _ => $"{row.BlockCode} block · {members.Count} {noun}{(members.Count == 1 ? "" : "s")}"
            };
            if (missing > 0) label += $" · {missing} unmapped row(s)";
            Add(row.LineNumber, label, members.SelectMany(m => m.Vertices), default);
        }
    }

    private static IEnumerable<Vector3> Paths(IEnumerable<Polyline3> paths)
    {
        foreach (var path in paths)
        {
            for (int i = 1; i < path.Points.Count; i++)
            {
                yield return path.Points[i - 1];
                yield return path.Points[i];
            }
            if (path.Closed && path.Points.Count > 2)
            {
                yield return path.Points[^1];
                yield return path.Points[0];
            }
        }
    }

    internal static string FaceCode(DstvFace face) => face switch
    {
        DstvFace.Front => "v", DstvFace.Behind => "h", DstvFace.Top => "o", DstvFace.Bottom => "u", _ => "?"
    };

    internal static Vector3 FaceNormal(bool plate, DstvFace face) => face switch
    {
        DstvFace.Front => plate ? Vector3.UnitZ : Vector3.UnitX,
        DstvFace.Behind => plate ? -Vector3.UnitZ : -Vector3.UnitX,
        DstvFace.Top => Vector3.UnitY, DstvFace.Bottom => -Vector3.UnitY, _ => Vector3.Zero
    };
}
