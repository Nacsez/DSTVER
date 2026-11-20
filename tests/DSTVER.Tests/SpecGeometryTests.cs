using System.Numerics;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

public sealed class SpecGeometryTests
{
    private static string[] Header(string profile = "B") =>
        ["ST", "ORD", "DRAW", "PH", "PART", "S355", "1", "demo", profile, "100", "40", "20", "10", "10",
        "0", "0", "0", "0", "0", "0", "0", "", "", "", ""];

    private static (DstvParseResult Parsed, GeometryBuildResult Geometry, double Volume) Build(string[] header, params string[] blocks)
    {
        var source = SourceSnapshot.FromBytes("spec.nc", Encoding.ASCII.GetBytes(string.Join("\r\n", header.Concat(blocks).Append("EN"))));
        var parsed = DstvPartParser.Parse(source);
        var g = DstvGeometryBuilder.Build(parsed.Part, new GeometryBuildOptions { LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview });
        var t = PrintableMeshTopologyValidator.Validate(g.SolidMesh);
        Assert.True(t.IsPrintable, t.ToDiagnosticText());
        return (parsed, g, t.SignedVolumeCubicMillimetres);
    }

    private static void Applied(DstvParseResult p, GeometryBuildResult g, string code)
    {
        var rows = p.SourceDocument.Rows.Where(r => r.Kind == DstvSourceRowKind.BlockData && r.BlockCode == code).ToList();
        Assert.NotEmpty(rows);
        foreach (var r in rows)
            Assert.True(g.OperationAccounting.Any(a => a.SourceSpans.Any(s => s.StartLine == r.LineNumber) && a.Status == OperationAccountingStatus.PreviewApplied),
                $"{code} row {r.LineNumber}: {string.Join(" / ", g.BuildWarnings.Select(w => w.Message))}");
    }

    [Theory]
    [InlineData(1, 8000, -50, -30)]
    [InlineData(-1, 32000, -30, 50)]
    public void OutwardCutNormalDeterminesTheRetainedSide(int normal, int volume, int low, int high)
    {
        var (p, g, v) = Build(Header(), "SC", $"20 0 0 {normal} 0 0");
        Applied(p, g, "SC");
        Assert.Equal(volume, v, 2);
        Assert.Equal(low, g.SolidMesh.Vertices.Min(v => v.X), 3);
        Assert.Equal(high, g.SolidMesh.Vertices.Max(v => v.X), 3);
    }

    [Fact]
    public void BoreInDiscardedStockClearsItsPhysicalHighlight()
    {
        var (p, g, v) = Build(Header(), "BO", "v 80 20 8 0", "SC", "20 0 0 1 0 0");
        Assert.Equal(8000, v, 1);
        var bore = Assert.Single(p.Part.Holes);
        Assert.DoesNotContain(g.OperationAccounting, r => r.SemanticKind == "BO" && r.Status == OperationAccountingStatus.PreviewApplied);
        var buffers = RenderMesh.PrepareMeshBuffers(g.SolidMesh, deriveFeatureEdges: true, featureEdgeSourceMesh: g.FeatureEdgeSourceMesh);
        Assert.Null(SourceInspectionIndex.Build(p, g, buffers, 24, default).Find(bore.LineNumber));
        Assert.DoesNotContain(g.ContourOverlays, path => path.SourceLine == bore.LineNumber);
    }

    [Theory]
    [InlineData("I")]
    [InlineData("L")]
    [InlineData("U")]
    [InlineData("M")]
    [InlineData("T")]
    [InlineData("RO")]
    [InlineData("RU")]
    [InlineData("C")]
    [InlineData("SO")]
    public void EndCutHalvesEveryStockFamily(string profile)
    {
        var h = Header(profile);
        h[11] = "40"; h[12] = h[13] = "2";
        h[7] = profile == "C" ? "C40x40x8x2" : profile;
        string[] section = profile == "SO" ? ["PR", "+ 0 0 0", "+ 40 0 0", "+ 40 40 0", "+ 0 40 0", "+ 0 0 0"] : [];
        var (_, _, whole) = Build(h, section);
        var (p, g, half) = Build(h, [.. section, "SC", "50 0 0 1 0 0"]);
        Applied(p, g, "SC");
        Assert.InRange(half / whole, .4999, .5001);
    }

    [Theory]
    [InlineData("I")]
    [InlineData("L")]
    [InlineData("U")]
    [InlineData("T")]
    [InlineData("C")]
    [InlineData("RO")]
    [InlineData("RU")]
    [InlineData("SO")]
    public void ReferencedBoreCutsOrdinaryAndCurvedSectionWalls(string profile)
    {
        var h = Header(profile);
        h[11] = "40"; h[12] = h[13] = "2";
        h[7] = profile == "C" ? "C40x40x8x2" : profile;
        string[] section = profile == "SO" ? ["PR", "+ 0 0 0", "+ 40 0 0", "+ 40 2 0", "+ 0 2 0", "+ 0 0 0"] : [];
        var (_, _, whole) = Build(h, section);
        var (p, g, v) = Build(h, [.. section, "E7", "0 0 40", "100 0 40", "0 100 40", "B7", "50 20 4 0"]);
        Applied(p, g, "B7");
        Assert.InRange(whole - v, profile == "RU" ? 475 : 23, profile == "RU" ? 505 : 27);
    }

    [Fact]
    public void TwoPlaneBoresCanCrossDifferentSkinsOfOneCustomSection()
    {
        var h=Header("SO");
        h[10]="80";
        string[] section=["PR","+ 0 2 0","+ 20 2 0","+ 40 7 0","+ 80 7 0",
            "+ 80 9 0","+ 40 9 0","+ 20 4 0","+ 0 4 0","+ 0 2 0"];
        var (_,_,whole)=Build(h,section);
        var (p,g,cut)=Build(h,[..section,"E1","0 0 0","100 0 0","0 100 0","B1","80 20 6 0","80 60 6 0"]);
        Applied(p,g,"B1");
        Assert.InRange(whole-cut,110,115);
    }

    [Fact]
    public async Task NumberedPlaneCutExportsTheDisplayedClosedMesh()
    {
        var (p, g, _) = Build(Header(), "E4", "0 0 10", "100 0 10", "0 100 10", "B4", "50 20 6 0");
        Applied(p, g, "B4");
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            string? fingerprint = null;
            foreach (var format in new[] { PreviewExportFormat.StlValidatedBeta, PreviewExportFormat.StepFacetedBeta })
            {
                var destination = Path.Combine(dir.FullName, format == PreviewExportFormat.StlValidatedBeta ? "part.stl" : "part.step");
                var report = await new PreviewExportService().ExportAsync(new(format, destination, p.SourceDocument.ContentHash, g.Fidelity,
                    p.Part.SemanticCompleteness, g.OperationAccounting, "spec"), g.SolidMesh);
                Assert.True(report.Succeeded);
                Assert.Equal(g.SolidMesh.Triangles.Count / 3, report.TriangleCount);
                Assert.Equal(fingerprint ?? report.GeometrySha256, report.GeometrySha256);
                fingerprint = report.GeometrySha256;
            }
        }
        finally { dir.Delete(recursive: true); }
    }

    [Fact]
    public void BrokenRedefinitionCannotBindLaterRowsToAnEarlierPlane()
    {
        var (p, g, _) = Build(Header(), "E0", "0 0 10", "100 0 10", "0 100 10", "B0", "20 20 6 0", "E0", "bad", "B0", "50 20 6 0");
        Assert.Single(p.Part.PlaneHoles);
        Assert.Contains(g.BuildWarnings, w => w.Code == "PLANE-CUT" && w.Message.Contains("undefined"));
        Assert.Single(g.OperationAccounting, r => r.SemanticKind == "B0" && r.Status == OperationAccountingStatus.PreviewApplied);
    }

    [Fact]
    public void SeparatedDatumAndOrderedTreatmentUseTheCorrectPhysicalFields()
    {
        var (p, g, _) = Build(Header(), "BO", "v 50 u 20 s 10 2 0 0 90", "v 80u20m0 0");
        var hole = Assert.Single(p.Part.Holes);
        Assert.True(hole.IsCountersink);
        Assert.Equal(20, hole.Y);
        Assert.Equal(10, hole.Diameter);
        Assert.Equal(2, hole.Depth);
        Assert.NotEqual(SemanticCompleteness.Invalid, p.Part.SemanticCompleteness);
        Assert.Contains(g.BuildWarnings, w => w.Code == "BO-MARK");
    }

    [Fact]
    public void HeaderSkewAloneCutsThePlate()
    {
        var header = Header();
        header[17] = "45";
        var (_, _, v) = Build(header);
        Assert.Equal(32000, v, 1);
    }

    [Fact]
    public void DifferentPlaneOperationsRemainBoundToTheirOwnDefinition()
    {
        var (p, g, v) = Build(Header(), "E0", "0 0 10", "100 0 10", "0 100 10",
            "A0", "0 0 0", "80 0 0", "80 40 0", "0 40 0", "0 0 0",
            "I0", "10 10 0", "20 10 0", "20 20 0", "10 20 0", "10 10 0",
            "E0", "0 40 0", "100 40 0", "0 40 100", "B0", "30 5 4 0");
        Applied(p, g, "A0"); Applied(p, g, "I0"); Applied(p, g, "B0");
        Assert.InRange(v, 30490, 30515);
        var buffers = RenderMesh.PrepareMeshBuffers(g.SolidMesh, deriveFeatureEdges: true, featureEdgeSourceMesh: g.FeatureEdgeSourceMesh);
        var index = SourceInspectionIndex.Build(p, g, buffers, 24, default);
        foreach (string code in new[] { "B0", "I0" })
            foreach (var row in p.SourceDocument.Rows.Where(r => r.BlockCode == code && r.Kind == DstvSourceRowKind.BlockData))
                Assert.NotNull(index.Find(row.LineNumber));
    }

    [Fact]
    public void InclinedBoreOnACutEndIsNormalToItsReferencePlane()
    {
        var (p, g, v) = Build(Header(), "SC", "50 0 0 1 0 -1", "E3", "50 0 0", "120.710678 0 70.710678", "50 100 0", "B3", "7 20 4 0");
        Applied(p, g, "SC"); Applied(p, g, "B3");
        Assert.InRange(v, 21600, 21980);
        var buffers = RenderMesh.PrepareMeshBuffers(g.SolidMesh, deriveFeatureEdges: true, featureEdgeSourceMesh: g.FeatureEdgeSourceMesh);
        var target = Assert.IsType<InspectionTarget>(SourceInspectionIndex.Build(p, g, buffers, 24, default).Find(p.Part.PlaneHoles.Single().Hole.LineNumber));
        Assert.InRange(Math.Abs(Vector3.Dot(target.Normal, Vector3.Normalize(new(1, 0, -1)))), .999f, 1.001f);
    }

    [Fact]
    public void TubeBoreRemovesOnlyTheAddressedWall()
    {
        var h = Header("M"); h[12] = h[13] = "2";
        var (_, _, original) = Build(h);
        var (p, g, v) = Build(h, "E9", "0 0 20", "100 0 20", "0 100 20", "B9", "50 20 6 0");
        Applied(p, g, "B9"); Assert.InRange(original - v, 55, 57);
    }

    [Fact]
    public void PlaneBlindCountersinkUsesOnlyItsSpecifiedDepth()
    {
        var (p, g, v) = Build(Header(), "E2", "0 0 10", "100 0 10", "0 100 10", "B2", "50 20 10 2s 0 0 90");
        Applied(p, g, "B2");
        Assert.InRange(40000 - v, 99, 104);
    }

    [Fact]
    public void PlanePreparationChangesTheCutOpeningAtTheSurface()
    {
        var (p, g, v) = Build(Header(), "E2", "0 0 10", "100 0 10", "0 100 10", "I2",
            "20 10 0 45 5", "40 10 0", "40 20 0", "20 20 0", "20 10 0");
        Applied(p, g, "I2"); Assert.Equal(37750, v, 1);
        Assert.DoesNotContain(g.BuildWarnings, w => w.Code.Contains("APPROXIMATION"));
    }

    [Fact]
    public void CompactFieldsCommentsAndSawLengthPreservePhysicalSourceLines()
    {
        var h = Header().ToList(); h[9] = "100,103"; h.Insert(3, "** inside header");
        var (p, g, _) = Build(h.ToArray(), "** between blocks", "BO", "v50u20 8 0", "** inside block");
        Assert.Equal(100, p.Part.Header.NbLength);
        Assert.Equal(103, p.Part.Header.SawLength);
        var hole = Assert.Single(p.Part.Holes);
        Assert.Equal(50, hole.X); Assert.Equal(20, hole.Y);
        var row = p.SourceDocument.Rows[hole.LineNumber - 1];
        Assert.Equal("50u", row.Lexemes[1].RawField);
        Assert.Equal(2, row.Lexemes[1].SourceSpan.StartColumn);
        Assert.Equal(3, p.SourceDocument.Rows.Count(r => r.Kind == DstvSourceRowKind.Comment));
        Applied(p, g, "BO");
        Assert.True(DstvFileTypes.Supports("part.NC"));
    }
}
