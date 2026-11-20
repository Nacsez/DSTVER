using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class ContourDisplayNoticeTests
{
    private static (DstvParseResult Parsed, GeometryBuildResult Geometry, WorkspacePartStatus Status) Build(string code, string name, params string[] blocks)
    {
        string[] header = ["ST", "** display", "O", "D", "P", "T", "S355", "1", name, code,
            "100", "20", "20", "2", "2", "0", "0", "0", "0", "0", "0", "0", "", "", "", ""];
        var snapshot = SourceSnapshot.FromBytes("status.nc1", Encoding.ASCII.GetBytes(string.Join("\r\n", header.Concat(blocks).Append("EN"))));
        var parsed = DstvPartParser.Parse(snapshot);
        var geometry = DstvGeometryBuilder.Build(parsed.Part, new GeometryBuildOptions { LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview });
        return (parsed, geometry, WorkspacePartStatusFactory.FromCompleted(snapshot, parsed, geometry, null, geometry.SolidMesh.Triangles.Count > 0));
    }

    [Fact]
    public void TubePreparationRetainsThePhysicalCutAndDisclosesTheMissingBevel()
    {
        var (parsed, g, status) = Build("RO", "round", "IK", "v 40 10 0 30 1", "40 20 0", "50 20 0", "50 10 0", "40 10 0");
        var issue = Assert.Single(status.Blockers);
        Assert.Equal("ROUND-PREPARATION-OMITTED", issue.Code);
        Assert.Equal(27, issue.SourceSpan!.StartLine);
        var edges = RenderMesh.PrepareMeshBuffers(g.SolidMesh, featureEdgeSourceMesh: g.FeatureEdgeSourceMesh);
        var index = SourceInspectionIndex.Build(parsed, g, edges, 24, default);
        Assert.True(index.Find(29)?.Bounds.HasValue);
        Assert.Contains("preparation", index.Describe(29), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnmatchedBarOpeningOnlyReportsTheReasonTheCutIsAbsent()
    {
        var (parsed, g, status) = Build("RU", "round", "IK", "v 40 10 0 30 1", "40 20 0", "50 20 0", "50 10 0", "40 10 0");
        var issue = Assert.Single(status.Blockers);
        Assert.Equal("ROUND-CONTOUR-DISPLAY", issue.Code);
        Assert.Contains("depth", issue.Message);
        var index = SourceInspectionIndex.Build(parsed, g, RenderMesh.PrepareMeshBuffers(g.SolidMesh), 24, default);
        Assert.Null(index.Find(29));
        Assert.Contains("depth", index.Describe(29));
        Assert.DoesNotContain("footprint is displayed", index.Describe(29));
    }

    [Fact]
    public void AmbiguousDepthOnAnIrregularSectionExplainsTheWholeBlockedContour()
    {
        var (parsed, g, status) = Build("SO", "custom", "PR", "+ 0 0 0", "+ 20 0 0", "+ 20 20 0", "+ 0 20 0", "+ 0 0 0",
            "- 2 2 0", "- 2 6 0", "- 8 6 0", "- 8 2 0", "- 2 2 0",
            "- 12 14 0", "- 12 18 0", "- 18 18 0", "- 18 14 0", "- 12 14 0",
            "IK", "v 40 3 0", "40 16 0", "50 16 0", "50 3 0", "40 3 0",
            "IK", "v 65 3 0", "65 6 0", "69 6 0", "69 3 0", "65 3 0");
        Assert.NotEmpty(g.SolidMesh.Triangles);
        var issue = Assert.Single(status.Blockers);
        Assert.Equal("CONTOUR-WALL-UNRESOLVED", issue.Code);
        Assert.Contains("overlapping depth", issue.Message);
        Assert.Equal(43, issue.SourceSpan!.StartLine);
        var buffers = RenderMesh.PrepareMeshBuffers(g.SolidMesh);
        var index = SourceInspectionIndex.Build(parsed, g, buffers, 24, default);
        Assert.Null(index.Find(45));
        Assert.Contains("overlapping depth", index.Describe(45));
        var local = Assert.IsType<InspectionTarget>(index.Find(51));
        Assert.False(local.SharedOutline);
        Assert.Contains(local.Vertices, p => Math.Abs(p.X + 4) < .01f);
        Assert.Contains(local.Vertices, p => Math.Abs(p.X - 10) < .01f);
        Assert.All(local.Vertices, p => Assert.InRange(p.X, -4.01f, 10.01f));
    }

    [Theory]
    [InlineData("SO", "missing", "PR")]
    [InlineData("C", "C20", "return")]
    public void MissingSectionDimensionsExplainWhyThereIsNoDisplayOrExport(string code, string name, string detail)
    {
        var (_, g, status) = Build(code, name);
        Assert.Empty(g.SolidMesh.Triangles);
        var issue = Assert.Single(status.Blockers);
        Assert.Equal("SECTION-STOCK-UNAVAILABLE", issue.Code);
        Assert.Contains(detail, issue.Message);
        Assert.DoesNotContain(g.BuildWarnings, w => w.Message.Contains("A coherent nominal section is shown"));
    }

    [Theory]
    [InlineData("C", "C20x20x6x2")]
    [InlineData("SO", "custom")]
    public async Task ValidSectionStockAndCutExportTheDisplayedMesh(string code, string name)
    {
        string[] section = code == "SO" ? ["PR", "+ 0 0 0", "+ 20 0 0", "+ 20 20 0", "+ 0 20 0", "+ 0 0 0"] : [];
        var (parsed, g, status) = Build(code, name, [.. section, "IK", "v 40 8 0", "40 12 0", "50 12 0", "50 8 0", "40 8 0"]);
        Assert.Same(WorkspacePartStatus.Processed, status);
        var directory = Directory.CreateTempSubdirectory("dstver-contour-export-");
        try
        {
            string? fingerprint = null;
            foreach (var format in new[] { PreviewExportFormat.StlValidatedBeta, PreviewExportFormat.StepFacetedBeta })
            {
                string destination = Path.Combine(directory.FullName, format == PreviewExportFormat.StlValidatedBeta ? "part.stl" : "part.step");
                var report = await new PreviewExportService().ExportAsync(new PreviewExportRequest(format, destination,
                    parsed.SourceDocument.ContentHash, g.Fidelity, parsed.Part.SemanticCompleteness, g.OperationAccounting, name), g.SolidMesh);
                Assert.True(report.Succeeded);
                Assert.Equal(g.SolidMesh.Triangles.Count / 3, report.TriangleCount);
                Assert.Equal(fingerprint ?? report.GeometrySha256, report.GeometrySha256);
                fingerprint = report.GeometrySha256;
            }
        }
        finally { directory.Delete(recursive: true); }
    }
}
