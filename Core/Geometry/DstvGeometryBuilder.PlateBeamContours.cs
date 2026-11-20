using System.Numerics;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Geometry;

public static partial class DstvGeometryBuilder
{
    private delegate void AddPlanarContourOperand(List<Vector2> low, List<Vector2> high,
        PlanarContourFrame frame, DstvFace face, bool opening, int[] sourceRows);

    private static T BuildWithContourTopologyRetry<T>(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, Func<GeometryBuildOptions, List<DstvParseWarning>, T> construct)
    {
        var attemptWarnings = new List<DstvParseWarning>();
        T result;
        try
        {
            result = construct(options, attemptWarnings);
        }
        catch (InvalidDataException failure) when (
            options.LegacyPreviewOperationMode == LegacyPreviewOperationMode.ValidatedSolidPreview &&
            options.ArcSegments > GeometryBuildOptions.DefaultArcSegments &&
            failure.Data[nameof(PrintableMeshTopologyReport)] is PrintableMeshTopologyReport)
        {
            // With close bore edges or rounded contour corners, finer facets can
            // collapse within the topology weld tolerance. Retry the complete source
            // once, before entering the partial-stock recovery path.
            options.CancellationToken.ThrowIfCancellationRequested();
            var normalDetail = new GeometryBuildOptions
            {
                ArcSegments = GeometryBuildOptions.DefaultArcSegments,
                CancellationToken = options.CancellationToken,
                LegacyPreviewOperationMode = options.LegacyPreviewOperationMode
            };
            attemptWarnings.Clear();
            result = construct(normalDetail, attemptWarnings);
            var report = (PrintableMeshTopologyReport)failure.Data[nameof(PrintableMeshTopologyReport)]!;
            attemptWarnings.Add(new DstvParseWarning
            {
                LineNumber = part.OuterBorders.Concat(part.InnerBorders).Min(b => b.StartLine),
                Code = "CONTOUR-RESOLUTION-RECOVERY",
                Message = $"{part.Header.StCodeProfile} contour geometry at {options.ArcSegments} arc segments failed topology " +
                    $"validation ({report.BoundaryEdgeCount} boundary edges, {report.NonManifoldEdgeCount} non-manifold edges). " +
                    $"Rebuilt the source at {normalDetail.ArcSegments} segments and verified the closed shell."
            });
        }
        warnings.AddRange(attemptWarnings);
        return result;
    }

    private static bool RequiresPlanarPlateContours(DstvPartModel part) =>
        part.OuterBorders.Count > 1 ||
        part.OuterBorders.Concat(part.InnerBorders).Any(block =>
            block.ReferencePlane is not null || block.Points.Count < 4 ||
            block.Points.Any(p => p.Face is not (DstvFace.Front or DstvFace.Behind) ||
                p.Face != block.Points[0].Face ||
                (block.Code == "IK" && (p.BevelPrimaryAngleDeg != 0 || p.BevelSecondaryAngleDeg != 0))) ||
            Math.Abs(block.Points[0].X - block.Points[^1].X) > .001 ||
            Math.Abs(block.Points[0].Y - block.Points[^1].Y) > .001);

    private static Mesh BuildPlanarPlateContours(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, ISet<int> previewAppliedLines, ISet<DstvHoleOperation> integratedHoles) =>
        BuildWithContourTopologyRetry(part, options, warnings, (detail, attemptWarnings) =>
            BuildPlanarPlateAtResolution(part, detail, attemptWarnings, previewAppliedLines, integratedHoles));

    private static Mesh BuildPlanarPlateAtResolution(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, ISet<int> previewAppliedLines, ISet<DstvHoleOperation> integratedHoles)
    {
        float height = part.Header.NbProfileHeight, length = part.Header.NbLength;
        float thickness = (float)ResolvePlateThickness(part.Header);
        var broad = new PlanarContourFrame(true, -thickness / 2, thickness / 2, -height / 2, 1);
        var narrow = new PlanarContourFrame(false, -height / 2, height / 2, -thickness / 2, 1);
        PlanarContourFrame? Frame(DstvFace face) => face switch
        {
            DstvFace.Front or DstvFace.Behind => broad,
            DstvFace.Top or DstvFace.Bottom => narrow,
            _ => null
        };

        // Preserve the existing staged through-core/countersink pairing. Each half uses the
        // same source rows so that attribution survives only when it touches material.
        var groups = FindBProfileCountersinkGroups(part.Holes, thickness);
        var paired = groups.SelectMany(g => new[] { g.Countersink, g.Core }).ToHashSet();
        void Stages(AddPlanarContourOperand add)
        {
            foreach (var group in groups)
            {
                var entry = group.Countersink;
                var core = group.Core;
                var coreRing = BuildCircleRing((float)core.X, (float)core.Y, (float)core.Diameter / 2, options.ArcSegments);
                var entryRing = BuildCircleRing((float)entry.X, (float)entry.Y, (float)entry.Diameter / 2, options.ArcSegments);
                bool front = entry.Face == DstvFace.Front;
                float shoulder = front ? broad.High - (float)entry.Depth : broad.Low + (float)entry.Depth;
                int[] rows = [entry.LineNumber, core.LineNumber];
                add(front ? coreRing : entryRing, coreRing, broad with { High = shoulder }, entry.Face, true, rows);
                add(coreRing, front ? entryRing : coreRing, broad with { Low = shoulder }, entry.Face, true, rows);
            }
        }
        var stock = UnifiedProfileMeshBuilder.BuildPlanarRegion(
            [new(-thickness / 2, -height / 2), new(thickness / 2, -height / 2), new(thickness / 2, height / 2), new(-thickness / 2, height / 2)],
            null, -length / 2, length / 2, UnifiedProfileMeshBuilder.ExtrusionMapping.CrossSectionXyAlongZ);
        var maskInput = new DstvPartModel
        {
            Header = part.Header,
            OuterBorders = part.OuterBorders,
            InnerBorders = part.InnerBorders,
            // The established B pipeline applies blind and edge bores and SC after the face stock.
            Holes = part.Holes.Where(h => !paired.Contains(h) && h.Face is (DstvFace.Front or DstvFace.Behind)
                && !h.IsCountersink && (h.Depth == 0 || h.Depth >= thickness)).ToList()
        };
        var result = BuildPlanarProfileContours(maskInput, options, warnings, out _, out _, out var applied, stock, Frame, Stages);
        previewAppliedLines.UnionWith(applied);
        integratedHoles.UnionWith(paired.Where(h => applied.Contains(h.LineNumber)));
        // The section mesher uses longitudinal Z. A B model uses longitudinal X and front +Z.
        // Swapping the axes is a reflection, so reverse the winding of both index lists.
        for (int i = 0; i < result.Vertices.Count; i++)
        {
            var point = result.Vertices[i];
            result.Vertices[i] = new(point.Z, point.Y, point.X);
        }
        foreach (var indices in new[] { result.Triangles, result.Indices })
            for (int i = 0; i < indices.Count; i += 3)
                (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
        return result;
    }

    private static Mesh BuildPlanarBeamContours(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, out Mesh nominal, out Mesh featureEdges, out HashSet<int> applied)
    {
        var result = BuildWithContourTopologyRetry(part, options, warnings, (detail, attemptWarnings) =>
        {
            var mesh = BuildPlanarBeamAtResolution(part, detail, attemptWarnings, out var stock, out var edges, out var lines);
            return (Mesh: mesh, Stock: stock, Edges: edges, Lines: lines);
        });
        nominal = result.Stock;
        featureEdges = result.Edges;
        applied = result.Lines;
        return result.Mesh;
    }

    private static Mesh BuildPlanarBeamAtResolution(DstvPartModel part, GeometryBuildOptions options,
        List<DstvParseWarning> warnings, out Mesh nominal, out Mesh featureEdges, out HashSet<int> applied)
    {
        var h = part.Header;
        float ht = h.NbProfileHeight / 2, w = h.NbFlangeWidth / 2;
        var web = new PlanarContourFrame(true, -h.NbWebThickness / 2, h.NbWebThickness / 2, -ht, 1);
        PlanarContourFrame? Frame(DstvFace face) => face switch
        {
            DstvFace.Front or DstvFace.Behind => web,
            DstvFace.Top => new(false, ht - h.NbFlangeThickness, ht, -w, 1),
            DstvFace.Bottom => new(false, -ht, -ht + h.NbFlangeThickness, -w, 1),
            _ => null
        };
        var input = part;
        if (part.Holes.Any(hole => Frame(hole.Face) is not { } f || hole.Depth < 0 || hole.IsCountersink ||
            hole.Depth > 0 && hole.Depth < f.High - f.Low - .05))
        {
            // Keep the established conservative BO admission rules when depths or overlaps
            // are ambiguous, while allowing independent contours to use the full section.
            var usable = new HashSet<int>();
            if (ValidatedProfileThroughHoleBuilder.TryBuild(part, options.ArcSegments, options.CancellationToken,
                out var recovery, out _) && recovery is not null)
            {
                usable.UnionWith(recovery.AppliedHoleLines);
                foreach (var note in recovery.ConstructionNotes.Where(n => n.Contains("not recovered", StringComparison.OrdinalIgnoreCase)))
                    warnings.Add(new DstvParseWarning { Code = "BO-SOLID-RECOVERY-OMITTED", Message = note });
            }
            foreach (var hole in part.Holes.Where(hole => !usable.Contains(hole.LineNumber)))
                warnings.Add(new DstvParseWarning
                {
                    LineNumber = hole.LineNumber,
                    Code = "BO-WALL-UNRESOLVED",
                    Message = "This row could not be bound to an unambiguous through bore on the addressed I-section wall."
                });
            warnings.Add(new DstvParseWarning
            {
                Code = "VALIDATED-SOLID-PREVIEW-PARTIAL",
                Message = "Retained independent I-section contours and the through bores that could be verified."
            });
            input = new DstvPartModel
            {
                Header = h,
                OuterBorders = part.OuterBorders,
                InnerBorders = part.InnerBorders,
                Holes = part.Holes.Where(hole => usable.Contains(hole.LineNumber)).ToList(),
                Cuts = part.Cuts
            };
        }
        return BuildPlanarProfileContours(input, options, warnings, out nominal, out featureEdges, out applied, sectionFrame: Frame);
    }
}
