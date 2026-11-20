using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

public sealed class PreparedPlateContourRegressionTests
{
    [Theory]
    [Trait("FixtureSource", "Local")]
    [InlineData("1__Dp39__B_PL1__L478p47.nc1", 48, true)]
    [InlineData("1__Dp39__B_PL1__L478p47.nc1", 96, false)]
    [InlineData("DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1", 48, true)]
    [InlineData("DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1", 96, true)]
    public void HigherDetailKeepsEveryContourAndRetriesOnlyAfterTopologyFailure(string sample, int segments, bool retry)
    {
        var parsed = DstvPartParser.Parse(SourceSnapshot.Load(TestPaths.Sample(sample)));
        var part = parsed.Part;
        GeometryBuildResult Build(int resolution) => DstvGeometryBuilder.Build(part, new GeometryBuildOptions
        {
            ArcSegments = resolution,
            LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
        });
        var result = Build(segments);
        var topology = PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        Assert.True(topology.IsPrintable, topology.ToDiagnosticText());
        var rows = result.OperationAccounting.Where(row => row.SemanticKind is "AK" or "IK").ToArray();
        Assert.Equal(part.OuterBorders.Concat(part.InnerBorders).Sum(block => block.Points.Count + block.ReliefBoundaryLines.Count), rows.Length);
        Assert.All(rows, row => Assert.Equal(OperationAccountingStatus.PreviewApplied, row.Status));

        var notices = result.BuildWarnings.Where(w => w.Code == "CONTOUR-RESOLUTION-RECOVERY").ToList();
        if (!retry)
        {
            Assert.Empty(notices);
            return;
        }
        var notice = Assert.Single(notices);
        Assert.True(notice.LineNumber > 0);
        Assert.Contains($"{segments} arc segments", notice.Message);
        Assert.Contains("24 segments", notice.Message);
        var standard = Build(GeometryBuildOptions.DefaultArcSegments);
        Assert.Equal(standard.SolidMesh.Triangles, result.SolidMesh.Triangles);
        Assert.Equal(standard.SolidMesh.Vertices, result.SolidMesh.Vertices);
        Assert.Equal(standard.OperationAccounting.Select(row => row.Status), result.OperationAccounting.Select(row => row.Status));
        var buffers = RenderMesh.PrepareMeshBuffers(result.SolidMesh, result.ContourOverlays, result.MarkingOverlays,
            part.Header.StCodeProfile, deriveFeatureEdges: true,
            featureEdgeSourceMesh: result.FeatureEdgeSourceMesh ?? result.ProfileBoundarySourceMesh);
        var expectedIndex = SourceInspectionIndex.Build(parsed, standard, buffers, GeometryBuildOptions.DefaultArcSegments, default);
        var displayIndex = SourceInspectionIndex.Build(parsed, result, buffers, segments, default);
        var contours = part.OuterBorders.Concat(part.InnerBorders);
        foreach (var block in contours)
        {
            for (int i = 1; i < block.Points.Count; i++)
            {
                if (block.Points[i - 1].Radius == 0)
                    continue;
                int row = block.Points[i].LineNumber;
                var expected = Assert.IsType<InspectionTarget>(expectedIndex.Find(row));
                var actual = Assert.IsType<InspectionTarget>(displayIndex.Find(row));
                Assert.NotEmpty(actual.Vertices);
                Assert.True(expected.Vertices.SequenceEqual(actual.Vertices), $"Contour arc at source line {row} differs from the accepted physical edge.");
            }
        }
    }

    [Theory]
    [Trait("FixtureSource", "Local")]
    [InlineData("1-EM1__D1__B_PL1-2X18__L457p2.nc1")]
    [InlineData("1__Dp39__B_PL1__L478p47.nc1")]
    public void PreparedPlatesRetainTheirSourceContoursInOneClosedExportableShell(string sample)
    {
        var part = DstvPartParser.Parse(SourceSnapshot.Load(TestPaths.Sample(sample))).Part;
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions
        {
            ArcSegments = 24,
            LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
        });
        var topology = PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        Assert.True(topology.IsPrintable, topology.ToDiagnosticText());
        var contourRows = result.OperationAccounting.Where(row => row.SemanticKind is "AK" or "IK").ToArray();
        Assert.Equal(part.OuterBorders.Concat(part.InnerBorders).Sum(block => block.Points.Count + block.ReliefBoundaryLines.Count), contourRows.Length);
        Assert.All(contourRows, row => Assert.Equal(OperationAccountingStatus.PreviewApplied, row.Status));
    }
}
