using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class CustomSectionContourTests
{
    private static (DstvPartModel Part, GeometryBuildResult Result) Build(string code, string name, params string[] body)
    {
        string[] header = ["ST", "** test", "", "", "", "", "", "1", name, code, "100", "30", "20", "2", "2", "0", "0", "0", "0", "0", "0", "0", "", "", "", ""];
        var part = DstvPartParser.Parse(SourceSnapshot.FromBytes("test.nc1", Encoding.ASCII.GetBytes(string.Join("\r\n", header.Concat(body).Append("EN"))))).Part;
        return (part, DstvGeometryBuilder.Build(part, new GeometryBuildOptions { LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview }));
    }

    [Fact]
    public void CustomExtrusionUsesItsSourceOuterContourAndSquareOpening()
    {
        var (part, g) = Build("SO", "custom", "PR", "+ 0 0 0", "+ 30 0 0", "+ 30 20 0", "+ 0 20 0", "+ 0 0 0",
            "AK", "v 10 0 0", "100 0 0", "100 30 0", "10 30 0", "10 0 0",
            "IK", "v 40 10 0", "40 16 0", "46 16 0", "46 10 0", "40 10 0");
        var section = Assert.Single(part.ProfileSections);
        Assert.All(section.Points, point => Assert.Contains(g.OperationAccounting, row =>
            row.SourceSpans.Any(span => span.StartLine == point.LineNumber) && row.Status == OperationAccountingStatus.PreviewApplied));
        Assert.Equal(-40f, g.SolidMesh.Vertices.Min(p => p.Z), 3);
        Assert.True(PrintableMeshTopologyValidator.Validate(g.SolidMesh).IsPrintable);
        Assert.All(g.OperationAccounting.Where(o => o.SemanticKind is "AK" or "IK"), o => Assert.Equal(OperationAccountingStatus.PreviewApplied, o.Status));
        Assert.Equal((90 * 30 - 36) * 20, Volume(g.SolidMesh), 1);
    }

    [Fact]
    public void LippedChannelInnerContourOnlyRemovesMaterialFromTheAddressedWall()
    {
        var (_, g) = Build("C", "C30x20x5x2", "AK", "v 0 0 0", "100 0 0", "100 30 0", "0 30 0", "0 0 0",
            "IK", "v 40 10 0", "40 16 0", "46 16 0", "46 10 0", "40 10 0");
        Assert.True(PrintableMeshTopologyValidator.Validate(g.SolidMesh).IsPrintable);
        Assert.All(g.OperationAccounting.Where(o => o.SemanticKind is "AK" or "IK"), o => Assert.Equal(OperationAccountingStatus.PreviewApplied, o.Status));
        Assert.Equal((30 * 2 + 2 * (20 - 2) * 2 + 2 * (5 - 2) * 2) * 100 - 36 * 2, Volume(g.SolidMesh), 1);
    }

    [Fact]
    public void SectionCoordinatesMeasureAnOffCenterVoidFromTheDeclaredDatum()
    {
        var (_, g) = Build("SO", "custom", "PR", "+ 0 0 0", "+ 30 0 0", "+ 30 20 0", "+ 0 20 0", "+ 0 0 0",
            "- 5 2 0", "- 5 6 0", "- 11 6 0", "- 11 2 0", "- 5 2 0");
        Assert.True(PrintableMeshTopologyValidator.Validate(g.SolidMesh).IsPrintable);
        Assert.Equal((30 * 20 - 6 * 4) * 100, Volume(g.SolidMesh), 1);
        Assert.Contains(g.SolidMesh.Vertices, p => Math.Abs(p.X + 8) < .01f && Math.Abs(p.Y + 10) < .01f);
        Assert.DoesNotContain(g.SolidMesh.Vertices, p => Math.Abs(p.X - 8) < .01f && Math.Abs(p.Y + 10) < .01f);
    }

    [Fact]
    public void MissingLipSizeAndOpenPrSectionsProduceNoInventedStock()
    {
        var (_, channel) = Build("C", "C30", "IK", "v 10 5 0", "10 9 0", "14 9 0", "10 5 0");
        Assert.Empty(channel.SolidMesh.Triangles);
        var (part, custom) = Build("SO", "custom", "PR", "+ 0 0 0", "+ 30 0 0", "+ 30 20 0");
        Assert.Contains(part.Warnings, w => w.Code == "PR-INVALID");
        Assert.Empty(custom.SolidMesh.Triangles);
    }

    private static double Volume(Mesh m)
    {
        double value = 0;
        for (int i = 0; i < m.Triangles.Count; i += 3)
        {
            var a = m.Vertices[m.Triangles[i]]; var b = m.Vertices[m.Triangles[i + 1]]; var c = m.Vertices[m.Triangles[i + 2]];
            value += System.Numerics.Vector3.Dot(a, System.Numerics.Vector3.Cross(b, c)) / 6d;
        }
        return Math.Abs(value);
    }
}
