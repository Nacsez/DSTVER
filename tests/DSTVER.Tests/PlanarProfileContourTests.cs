using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class PlanarProfileContourTests
{
    [Fact]
    public void ChannelInnerPreparationWidensTheOpeningOnlyAboveItsDepthMark()
    {
        var result = Build("U", "IK", "v 40 10 0 45 1 0 0", "50 10 0", "50 20 0", "40 20 0", "40 10 0");
        // The four-millimetre web loses a 10 x 10 opening plus a triangular
        // bevel with legs of 3 mm and an edge length of 10 mm.
        var topology = PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        Assert.True(topology.IsPrintable, topology.ToDiagnosticText());
        Assert.Equal(100 * (40 * 4 + 2 * 26 * 2) - 400 - 45, Math.Abs(topology.SignedVolumeCubicMillimetres), 1);
        Assert.Contains(result.SolidMesh.Vertices, p => Near(p.X, 15) && Near(p.Y, -13) && Near(p.Z, -10));
        Assert.Contains(result.SolidMesh.Vertices, p => Near(p.X, 11) && Near(p.Y, -10) && Near(p.Z, -10));
        Assert.All(result.OperationAccounting, op => Assert.Equal(OperationAccountingStatus.PreviewApplied, op.Status));
    }

    [Fact]
    public void CollinearPreparationStopsAtItsSourceVertex()
    {
        var result = Build("U", "IK", "v 40 10 0 45 1 0 0", "45 10 0", "50 10 0", "50 20 0", "40 20 0", "40 10 0");
        var topology = PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        Assert.True(topology.IsPrintable, topology.ToDiagnosticText());
        Assert.Equal(100 * (40 * 4 + 2 * 26 * 2) - 400 - 22.5, Math.Abs(topology.SignedVolumeCubicMillimetres), 1);
        Assert.Contains(result.SolidMesh.Vertices, p => Near(p.X, 15) && Near(p.Y, -13) && Near(p.Z, -5));
    }

    [Theory]
    [InlineData("U", "o", 20)]
    [InlineData("U", "u", -20)]
    [InlineData("T", "o", 20)]
    [InlineData("M", "u", -20)]
    public void FlangeOpeningLeavesTheRestOfTheStockIntact(string profile, string face, float y)
    {
        var result = Build(profile, "IK", face + " 30 5 0", "40 5 0", "40 10 0", "30 10 0", "30 5 0");
        var topology = PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        var stock = PrintableMeshTopologyValidator.Validate(result.ProfileBoundarySourceMesh!);
        Assert.True(topology.IsPrintable, topology.ToDiagnosticText());
        Assert.Equal(100, Math.Abs(stock.SignedVolumeCubicMillimetres) - Math.Abs(topology.SignedVolumeCubicMillimetres), 1);
        float x = profile == "U" ? 10 : -10;
        Assert.Contains(result.SolidMesh.Vertices, p => Near(p.X, x) && Near(p.Y, y) && Near(p.Z, -20));
    }

    private static bool Near(float actual, float expected) => MathF.Abs(actual - expected) < .001f;

    private static GeometryBuildResult Build(string profile, params string[] body)
    {
        string[] header = ["ST", "** test", "", "", "", "", "", "1", profile, profile,
            "100", "40", "30", "2", "4", "0", "0", "0", "0", "0", "0", "0", "", "", "", ""];
        var contents = Encoding.ASCII.GetBytes(string.Join("\r\n", header.Concat(body).Append("EN")));
        var part = DstvPartParser.Parse(SourceSnapshot.FromBytes("profiles.nc1", contents)).Part;
        return DstvGeometryBuilder.Build(part, new GeometryBuildOptions
        {
            LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
        });
    }
}
