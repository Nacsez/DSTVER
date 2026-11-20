using System.Numerics;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class PlateBeamContourTests
{
    private static readonly GeometryBuildOptions Options = new()
    {
        ArcSegments = 24,
        LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
    };

    private static GeometryBuildResult Plate(params string[] rows)
    {
        string[] header = ["ST","** plate test","O","D","P","T","S355","1","PL","B","100","40","4","4","4",
            "0","0","0","0","0","0","0","","","",""];
        var part = DstvPartParser.Parse(SourceSnapshot.FromBytes("plate.nc1",
            Encoding.ASCII.GetBytes(string.Join("\r\n", header.Concat(rows).Append("EN"))))).Part;
        var result = DstvGeometryBuilder.Build(part, Options);
        var report = PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        Assert.True(report.IsPrintable, report.ToDiagnosticText());
        return result;
    }

    [Fact]
    public void PlateUnitesOverlappingOuterContoursAndReportsBothBoundaries()
    {
        var g = Plate("AK", "v 5 0 0", "55 0 0", "55 30 0", "5 30 0", "5 0 0",
            "AK", "v 45 10 0", "95 10 0", "95 40 0", "45 40 0", "45 10 0");
        bool Material(float x, float q) => DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(x - 50, q - 20, 0));
        Assert.True(Material(15, 5));
        Assert.True(Material(85, 35));
        Assert.True(Material(50, 20));
        Assert.False(Material(85, 5));
        Assert.False(Material(15, 35));
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
    }

    [Fact]
    public void DisjointPlateContoursDiscloseBothOmissionsAndShowUncutStock()
    {
        var g = Plate("AK", "v 5 0 0", "30 0 0", "30 30 0", "5 30 0", "5 0 0",
            "AK", "v 60 10 0", "95 10 0", "95 40 0", "60 40 0", "60 10 0");
        Assert.Equal(2, g.BuildWarnings.Count(w => w.Code == "CONTOUR-UNRESOLVED" && w.Message.Contains("disjoint solids")));
        Assert.DoesNotContain(g.OperationAccounting, op => op.Status == OperationAccountingStatus.PreviewApplied);
        Assert.Empty(g.ContourOverlays);
        Assert.True(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(0, 0, 0)));
    }

    [Fact]
    public void NarrowPlateOpeningSpansHeightAndKeepsMaterialBesideIt()
    {
        var g = Plate("IK", "o 40 1 0", "40 3 0", "60 3 0", "60 1 0", "40 1 0");
        foreach (float height in new[] { -18f, 0f, 18f })
        {
            Assert.False(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(0, height, 0)));
            Assert.True(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(0, height, 1.7f)));
        }
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
    }

    [Fact]
    public void PreparedOpeningKeepsAnIndependentStagedCountersinkAndCore()
    {
        var g = Plate("IK", "v 40 10 0 45 0", "40 30 0", "60 30 0", "60 10 0", "40 10 0",
            "BO", "v 75 20 10 2 0 0 90", "v 75 20 6 0 0 0 0");
        Assert.False(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(25, 0, 0)));
        Assert.True(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(29, 0, -1.75f)));
        Assert.False(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(29, 0, 1.75f)));
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
    }

    [Fact]
    public void PlatePreparedInternalEdgeRemovesMaterialOnTheSpecifiedSide()
    {
        var g = Plate("IK", "v 40 10 0 45 0", "40 30 0", "60 30 0", "60 10 0", "40 10 0");
        bool Material(float station, float depth) =>
            DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, new(station - 50, 0, depth));
        Assert.False(Material(50, 0));
        Assert.False(Material(39, 1.8f));
        Assert.True(Material(39, -1.8f));
        Assert.True(Material(33, 1.8f));
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
    }

    [Theory]
    [Trait("FixtureSource", "Local")]
    [InlineData("Frame_1__DNA__I_UC206-4-204-12-5__L3500.nc1")]
    [InlineData("Frame_2__DNA__I_UC206-4-204-12-5__L3500.nc1")]
    [InlineData("Frame_3__DNA__I_UC206-4-204-12-5__L3500.nc1")]
    [InlineData("Frame_4__DNA__I_UC206-4-204-12-5__L3500.nc1")]
    [InlineData("0008-SE0008__DNA__I_S12X31-8__L943p7.nc1")]
    public void BeamRetainsEveryContourAndMaterialIsMissingAtTheBoreCenters(string file)
    {
        var part = DstvPartParser.Parse(TestPaths.Sample(file));
        var g = DstvGeometryBuilder.Build(part, Options);
        var report = PrintableMeshTopologyValidator.Validate(g.SolidMesh);
        Assert.True(report.IsPrintable, report.ToDiagnosticText());
        var h = part.Header;
        Assert.All(g.OperationAccounting.Where(op => op.SemanticKind is "AK" or "IK" or "BO"),
            op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
        foreach (var hole in part.Holes)
        {
            float q = (float)hole.Y, z = (float)hole.X - h.NbLength / 2;
            var point = hole.Face switch
            {
                DstvFace.Front or DstvFace.Behind => new Vector3(0, q - h.NbProfileHeight / 2, z),
                DstvFace.Top => new Vector3(q - h.NbFlangeWidth / 2, (h.NbProfileHeight - h.NbFlangeThickness) / 2, z),
                _ => new Vector3(q - h.NbFlangeWidth / 2, (-h.NbProfileHeight + h.NbFlangeThickness) / 2, z)
            };
            Assert.False(DevelopedRoundContourTests.ContainsMaterial(g.SolidMesh, point), $"BO L{hole.LineNumber} still contains material.");
        }
    }
}
