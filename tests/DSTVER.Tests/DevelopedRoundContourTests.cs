using System.Numerics;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class DevelopedRoundContourTests
{
    private static GeometryBuildResult Build(string profile, params string[] blocks)
        => BuildWithDesignation(profile, "D20", "20", "2", blocks);

    private static GeometryBuildResult BuildWithDesignation(string profile, string designation, string width, string wall, params string[] blocks)
    {
        string[] header = ["ST", "** radial test", "O", "D", "P", "T", "S355", "1", designation, profile,
            "100", "20", width, wall, wall, "0", "0", "0", "0", "0", "0", "0", "", "", "", ""];
        var source = SourceSnapshot.FromBytes("round.nc1", Encoding.UTF8.GetBytes(string.Join("\r\n", header.Concat(blocks).Append("EN"))));
        return DstvGeometryBuilder.Build(DstvPartParser.Parse(source).Part, new GeometryBuildOptions
        {
            ArcSegments = 32,
            LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
        });
    }

    // A non-axis-aligned ray avoids shared axis/edge degeneracies on the nominal cylinder.
    private static bool Material(Mesh mesh, float station, float arc, float radius)
    {
        float phi = arc / 10;
        var point = new Vector3(radius * MathF.Cos(phi), radius * MathF.Sin(phi), station - 50);
        return ContainsMaterial(mesh, point);
    }

    internal static bool ContainsMaterial(Mesh mesh, Vector3 point)
    {
        var direction = new Vector3(.3271f, .489f, .9121f);
        var hits = new HashSet<int>();
        for (int i = 0; i < mesh.Triangles.Count; i += 3)
        {
            var a = mesh.Vertices[mesh.Triangles[i]];
            var u = mesh.Vertices[mesh.Triangles[i + 1]] - a;
            var v = mesh.Vertices[mesh.Triangles[i + 2]] - a;
            var cross = Vector3.Cross(direction, v);
            float det = Vector3.Dot(u, cross);
            if (Math.Abs(det) < 1e-8) continue;
            var origin = point - a;
            float s = Vector3.Dot(origin, cross) / det;
            var q = Vector3.Cross(origin, u);
            float t = Vector3.Dot(q, direction) / det;
            float distance = Vector3.Dot(q, v) / det;
            if (s >= 0 && t >= 0 && s + t <= 1 && distance > 0) hits.Add((int)MathF.Round(distance * 1000));
        }
        return hits.Count % 2 == 1;
    }

    private static void CheckTopology(GeometryBuildResult geometry)
    {
        var report = PrintableMeshTopologyValidator.Validate(geometry.SolidMesh);
        Assert.True(report.IsPrintable, report.ToDiagnosticText());
    }

    [Theory]
    [InlineData("CHS 20x2", true)]
    [InlineData("PIPE", true)]
    [InlineData("RO20*2", true)]
    [InlineData("Solid Round Bar 20", false)]
    [InlineData("RU20", false)]
    [InlineData("SOLID", false)]
    public void GenericRoundUsesExplicitConsistentStockAndItsContour(string designation, bool hollow)
    {
        var g = BuildWithDesignation("R", designation, "20", hollow ? "2" : "0", "AK", "v 10 0 0",
            "100 0 0", "100 62.83 0", "10 62.83 0", "0 31.416 0", "10 0 0");
        CheckTopology(g);
        Assert.Equal(!hollow, Material(g.SolidMesh, 50, 30, 1));
        Assert.False(Material(g.SolidMesh, 3, 3, 9));
        Assert.True(Material(g.SolidMesh, 3, 31, 9));
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
        Assert.Contains(g.BuildWarnings, w => w.Code == "ROUND-DESIGNATION-RESOLVED" && w.LineNumber == 9);
    }

    [Theory]
    [InlineData("D20", "20", "2")]
    [InlineData("R20", "20", "0")]
    [InlineData("RO18x2", "20", "2")]
    [InlineData("RO20x3", "20", "2")]
    [InlineData("PIPE", "12", "2")]
    [InlineData("PIPE", "20", "0")]
    [InlineData("RU20", "20", "2")]
    [InlineData("PIPE 2 SCH40", "20", "2")]
    public void GenericRoundWithAmbiguousOrContradictoryStockRemainsUnavailable(string designation, string width, string wall)
    {
        var g = BuildWithDesignation("R", designation, width, wall, "IK", "v 40 10 0", "40 20 0", "50 20 0", "50 10 0", "40 10 0");
        Assert.Empty(g.SolidMesh.Triangles);
        Assert.DoesNotContain(g.OperationAccounting, op => op.Status == OperationAccountingStatus.PreviewApplied);
        Assert.Contains(g.BuildWarnings,w => w.Code == "SECTION-STOCK-UNAVAILABLE" && w.LineNumber == 9);
    }
    [Fact]
    public void RoundTubeUsesDevelopedOuterBoundaryAndThroughWallSquare()
    {
        var g = Build("RO", "AK", "v 10 0 0", "100 0 0", "100 62.83 0", "10 62.83 0", "0 31.416 0", "10 0 0",
            "IK", "v 40 10 0", "40 20 0", "50 20 0", "50 10 0", "40 10 0");
        CheckTopology(g);
        Assert.False(Material(g.SolidMesh, 3, 3, 9));
        Assert.True(Material(g.SolidMesh, 3, 31, 9));
        Assert.False(Material(g.SolidMesh, 45, 15, 9));
        Assert.True(Material(g.SolidMesh, 55, 15, 9));
        Assert.False(Material(g.SolidMesh, 55, 15, 4));
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
        Assert.NotEmpty(g.SolidMesh.DevelopedContourEdges);
    }

    [Fact]
    public void WrappedTubeOpeningCrossesTheSeamAndKeepsOppositeWall()
    {
        var g = Build("RO", "IK", "v 40 -3 0", "40 3 0", "50 3 0", "50 -3 0", "40 -3 0");
        CheckTopology(g);
        Assert.False(Material(g.SolidMesh, 45, 1, 9));
        Assert.False(Material(g.SolidMesh, 45, 61.8f, 9));
        Assert.True(Material(g.SolidMesh, 45, 31.4f, 9));
        Assert.NotEmpty(g.SolidMesh.DevelopedContourEdges);
    }

    [Fact]
    public void SolidRoundHasFilledCoreAndRetainsEndWhenAnUnpairedIkLacksDepth()
    {
        var g = Build("RU", "AK", "v 10 0 0", "100 0 0", "100 62.83 0", "10 62.83 0", "0 31.416 0", "10 0 0",
            "IK", "v 40 10 0", "40 20 0", "50 20 0", "50 10 0", "40 10 0");
        CheckTopology(g);
        Assert.True(Material(g.SolidMesh, 50, 15, .5f));
        Assert.False(Material(g.SolidMesh, 3, 3, 9));
        Assert.True(Material(g.SolidMesh, 45, 15, 9));
        Assert.Contains(g.BuildWarnings, w => w.LineNumber == 34 && w.Message.Contains("depth", StringComparison.Ordinal));
        Assert.Contains(g.OperationAccounting, o => o.SemanticKind == "AK" && o.Status == OperationAccountingStatus.PreviewApplied);
        Assert.DoesNotContain(g.OperationAccounting, o => o.SemanticKind == "IK" && o.Status == OperationAccountingStatus.PreviewApplied);
    }

    [Fact]
    public void RejectedOuterContourKeepsAnIndependentDevelopedTubeOpening()
    {
        var g = Build("RO", "AK", "u 0 0 0", "100 0 0", "100 40 0", "0 40 0", "0 0 0",
            "IK", "v 40 10 0", "40 20 0", "50 20 0", "50 10 0", "40 10 0");
        CheckTopology(g);
        Assert.False(Material(g.SolidMesh, 45, 15, 9));
        Assert.True(Material(g.SolidMesh, 55, 15, 9));
        Assert.Contains(g.BuildWarnings, w => w.LineNumber == 27 && w.Message.Contains("face v", StringComparison.Ordinal));
        Assert.DoesNotContain(g.OperationAccounting, o => o.SemanticKind == "AK" && o.Status == OperationAccountingStatus.PreviewApplied);
    }

    [Fact]
    public void TubeArcBoundaryUsesIncomingSourceRowAndClosesTheHole()
    {
        var g = Build("RO", "IK", "v 45 10 5", "50 15 5", "45 20 5", "40 15 5", "45 10 0");
        CheckTopology(g);
        Assert.False(Material(g.SolidMesh, 45, 15, 9));
        Assert.True(Material(g.SolidMesh, 49.35f, 19.35f, 9));
        Assert.True(g.SolidMesh.DevelopedContourEdges[29].Length > 4);
        Assert.True(g.SolidMesh.DevelopedContourEdges[32].Length > 4);
    }

    [Fact]
    public void MirroredExitOnSolidBarCreatesThroughPassage()
    {
        var g = Build("RU", "IK", "v 40 10 0", "40 20 0", "50 20 0", "50 10 0", "40 10 0",
            "IK", "v 40 41.416 0", "40 51.416 0", "50 51.416 0", "50 41.416 0", "40 41.416 0");
        CheckTopology(g);
        Assert.False(Material(g.SolidMesh, 45, 15, .5f));
        Assert.False(Material(g.SolidMesh, 45, 15, 9));
        Assert.False(Material(g.SolidMesh, 45, 46.4f, 9));
        Assert.True(Material(g.SolidMesh, 65, 15, .5f));
        Assert.All(g.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
    }
}
