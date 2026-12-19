using System.Numerics;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class SourceInspectionTests
{
    private static SourceSnapshot Source(params string[] body) => SourceSnapshot.FromBytes("bracket.nc1",
        Encoding.UTF8.GetBytes(string.Join("\r\n", new[] { "ST", "** inspection fixture", "ORDER", "DRAWING", "A",
            "BRACKET", "S355", "1", "PL12X150", "B", "320", "150", "12", "12", "12", "0", "0", "0", "0", "0", "0", "0",
            "", "", "", "" }.Concat(body))));

    private static (SourceInspectionIndex Index, GeometryBuildResult Geometry) Build(SourceSnapshot source)
    {
        var parsed = DstvPartParser.Parse(source);
        var g = DstvGeometryBuilder.Build(parsed.Part, new GeometryBuildOptions
        { ArcSegments = 24, LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview });
        var edgeMesh = g.FeatureEdgeSourceMesh ?? g.ProfileBoundarySourceMesh;
        var buffers = RenderMesh.PrepareMeshBuffers(g.SolidMesh, g.ContourOverlays, g.MarkingOverlays,
            parsed.Part.Header.StCodeProfile, deriveFeatureEdges: edgeMesh is not null, featureEdgeSourceMesh: edgeMesh);
        return (SourceInspectionIndex.Build(parsed, g, buffers, 24, default), g);
    }

    private static SourceSnapshot Bracket() => Source("AK", "v 0 0 0", "280 0 0", "320 40 0", "320 150 0", "0 150 0",
        "0 0 0", "BO", "v 60 45 24", "v 225 95 36", "SI", "v 85 90 0 12 QA", "EN", "");

    [Fact]
    public void BracketRowsResolveTheirOwnBoresMarkAndBlockWithoutChangingTheMesh()
    {
        var source = Bracket();
        var (index, geometry) = Build(source);
        Assert.Equal(source.Sha256, index.SourceHash);
        var first = Assert.IsType<InspectionTarget>(index.Find(35));
        var second = Assert.IsType<InspectionTarget>(index.Find(36));
        var block = Assert.IsType<InspectionTarget>(index.Find(34));
        Assert.Contains("2 bores", block.Text);
        Assert.Equal(first.Vertices.Length + second.Vertices.Length, block.Vertices.Length);
        Assert.Contains("Ø24", first.Text);
        Assert.Contains("Ø36", second.Text);
        Assert.Equal(-100f, first.Bounds!.Value.Center.X, 2);
        Assert.Equal(65f, second.Bounds!.Value.Center.X, 2);
        Assert.Equal(12f, first.Bounds.Value.HalfExtents.X, 2);
        Assert.Equal(18f, second.Bounds.Value.HalfExtents.X, 2);
        Assert.Contains("Display overlay", index.Describe(38));
        Assert.Contains("End of part", index.Describe(39));
        Assert.Null(index.Find(39));
        Assert.Equal("Blank line", index.Describe(40));
        Assert.Equal("Comment", index.Describe(2));
        Assert.Equal("Header field", index.Describe(3));
        var operations = MainForm.SummarizeOperations(geometry.OperationAccounting);
        string counts = operations.Details;
        Assert.Contains("8 preview or partial", MainForm.DescribeModelExport(false, operations));
        Assert.Contains("1 omitted", MainForm.DescribeModelExport(true, operations));
        Assert.DoesNotContain("Source operations", MainForm.DescribeModelExport(false, new(3, 0, 0)));
        Assert.Contains("partial operations: 8", counts);
        Assert.Contains("unresolved operations: 1", counts);
        Assert.Contains("Total source operations: 9", counts);
    }

    [Fact]
    public void IncomingChamferAndClosureUsePhysicalEdgesAndTheFirstRowIsAPoint()
    {
        var (index, _) = Build(Bracket());
        var start = Assert.IsType<InspectionTarget>(index.Find(28));
        Assert.Equal(2, start.Vertices.Length);
        Assert.Equal(start.Vertices[0], start.Vertices[1]);
        var chamfer = Assert.IsType<InspectionTarget>(index.Find(30));
        Assert.Contains(chamfer.Vertices, p => Math.Abs(p.X - 120) < .01f && Math.Abs(p.Y + 75) < .01f);
        Assert.Contains(chamfer.Vertices, p => Math.Abs(p.X - 160) < .01f && Math.Abs(p.Y + 35) < .01f);
        Assert.All(index.Find(33)!.Vertices, p => Assert.Equal(-160f, p.X, 2));
    }

    [Fact]
    public void UnknownRowsAndBoresOutsideMaterialHaveNoTargets()
    {
        var (index, _) = Build(Source("BO", "v 40 45 20", "v 9000 45 20", "ZZ", "1 2 3", "EN"));
        Assert.NotNull(index.Find(28));
        Assert.Null(index.Find(29));
        Assert.Null(index.Find(31));
        Assert.Contains("No displayed feature", index.Describe(29));
        Assert.DoesNotContain("2 bores", index.Describe(27));
    }

    [Fact]
    public void CurvedInnerContourAndClosingRowRemainSeparate()
    {
        var (index, _) = Build(Source("IK", "v 75 40 25", "125 40 0", "125 90 0", "75 90 0", "75 40 0", "EN"));
        var arc = Assert.IsType<InspectionTarget>(index.Find(29));
        Assert.True(arc.Vertices.Distinct().Select(p => p.Y).Distinct().Count() >= 3, "Arc must keep intermediate displayed points.");
        Assert.All(index.Find(32)!.Vertices, p => Assert.Equal(-85f, p.X, 2));
    }

    [Fact]
    public void OpposingBlindOpeningsAtOneCenterRetainTheirFaceAndDepth()
    {
        var source = Source("BO", "v 80 70 24 3", "h 80 70 16 4", "EN");
        var (unmapped, actual) = Build(source);
        foreach (var omitted in actual.OperationAccounting.Where(op => op.Status == OperationAccountingStatus.Blocked))
            Assert.Null(unmapped.Find(omitted.SourceSpans.Single().StartLine));

        // Feed known emitted boundaries at identical source coordinates to exercise
        // ownership even on a machine where the solid builder omits both blind cuts.
        var parsed = DstvPartParser.Parse(source);
        static Polyline3 Rim(int line, float radius, float depth) => new()
        {
            SourceLine = line, Closed = true,
            Points = [new(-80 - radius, -5, depth), new(-80, -5 + radius, depth),
                new(-80 + radius, -5, depth), new(-80, -5 - radius, depth)]
        };
        var geometry = new GeometryBuildResult
        {
            OperationAccounting = [.. parsed.Part.Holes.Select(h => new OperationAccountingRecord(
                $"BO-L{h.LineNumber}", [SourceSpan.AtLine(h.LineNumber)], "BO", [$"wall-{h.LineNumber}"], OperationAccountingStatus.Applied))],
            ContourOverlays = [Rim(28, 12, 6), Rim(28, 12, 3), Rim(29, 8, -6), Rim(29, 8, -2)]
        };
        var index = SourceInspectionIndex.Build(parsed, geometry, RenderMesh.PrepareMeshBuffers(geometry.SolidMesh), 24, default);
        var front = Assert.IsType<InspectionTarget>(index.Find(28));
        var back = Assert.IsType<InspectionTarget>(index.Find(29));
        Assert.Equal(Vector3.UnitZ, front.Normal);
        Assert.Equal(-Vector3.UnitZ, back.Normal);
        Assert.True(front.Bounds!.Value.Min.Z > back.Bounds!.Value.Max.Z);
        Assert.Equal(front.Bounds.Value.Center.X, back.Bounds.Value.Center.X, 3);
    }

    [Fact]
    public void SlotAndCutRetainTheirActualFootprints()
    {
        var (slots, _) = Build(Source("BO", "v 100 65 12 0l 50 12 0", "EN"));
        var slot = Assert.IsType<InspectionTarget>(slots.Find(28));
        Assert.Contains("Slot", slot.Text);
        Assert.Equal(31, slot.Bounds!.Value.HalfExtents.X, 1);
        Assert.Equal(12, slot.Bounds.Value.HalfExtents.Y, 1);
        var (cuts, _) = Build(Source("SC", "290 0 0 1 0 0", "EN"));
        var cut = Assert.IsType<InspectionTarget>(cuts.Find(28));
        Assert.True(cut.Vertices.Length >= 8);
        Assert.All(cut.Vertices, p => Assert.Equal(130, p.X, 2));
    }

    [Fact]
    public void BeamWebBoreAndTopFlangeOutlineUseTheDisplayedBeamAxes()
    {
        var source = Source("AK", "o 0 0 0", "285 0 0", "320 35 0", "320 110 0", "0 110 0", "0 0 0",
            "BO", "v 150 95 20", "EN");
        string text = source.Text.Replace("PL12X150\r\nB\r\n320\r\n150\r\n12\r\n12\r\n12",
            "I200\r\nI\r\n320\r\n200\r\n110\r\n11\r\n7");
        var (index, _) = Build(SourceSnapshot.FromBytes("beam.nc1", Encoding.UTF8.GetBytes(text)));
        var bore = Assert.IsType<InspectionTarget>(index.Find(35));
        Assert.Equal(Vector3.UnitX, bore.Normal);
        Assert.Equal(-10f, bore.Bounds!.Value.Center.Z, 2);
        var flange = Assert.IsType<InspectionTarget>(index.Find(30));
        Assert.Equal(Vector3.UnitY, flange.Normal);
        Assert.All(flange.Vertices, p => Assert.True(p.Y >= 88.9f));
        Assert.True(flange.Bounds!.Value.HalfExtents.Z > 10);
    }

    [Fact]
    public void DuplicateOwnershipSuppressesTheOtherwiseVisibleBore()
    {
        var parsed = DstvPartParser.Parse(Bracket());
        var conflict = new OperationAccountingRecord("conflict", [SourceSpan.AtLine(35)], "BO",
            ["ambiguous"], OperationAccountingStatus.DuplicateApplication);
        var geometry = new GeometryBuildResult { OperationAccounting = [conflict],
            ContourOverlays = [new Polyline3 { SourceLine = 35, Points = [Vector3.Zero, Vector3.UnitX] }] };
        var buffers = RenderMesh.PrepareMeshBuffers(geometry.SolidMesh);
        var index = SourceInspectionIndex.Build(parsed, geometry, buffers, 24, default);
        Assert.Equal("Ambiguous mapping", index.Describe(35));
        Assert.Empty(index.Find(35)!.Vertices);
        Assert.Null(index.Find(34));
    }

    [Fact]
    public void SourceOnlyMarkingCannotGrowAStockOrBoreTarget()
    {
        var parsed = DstvPartParser.Parse(Bracket());
        var empty = new GeometryBuildResult();
        var buffers = RenderMesh.PrepareMeshBuffers(empty.SolidMesh);
        var index = SourceInspectionIndex.Build(parsed, empty, buffers, 24, default);
        Assert.All(new[] { 27, 30, 34, 35, 38 }, line => Assert.Null(index.Find(line)));
        Assert.Throws<OperationCanceledException>(() => SourceInspectionIndex.Build(parsed, empty, buffers, 24, new CancellationToken(true)));
    }

    [Theory]
    [InlineData("part.NC1", true)]
    [InlineData("part.dStV", true)]
    [InlineData("part.TXT", true)]
    [InlineData("part.stl", false)]
    [InlineData("part", false)]
    public void AllImportEntryPointsUseTheSameFilePolicy(string file, bool expected) =>
        Assert.Equal(expected, DstvFileTypes.Supports(file));
}
