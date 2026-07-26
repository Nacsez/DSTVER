using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class UnifiedProfileMeshBuilderTests
{
    [Theory]
    [InlineData("I", 400, 300, 24, 13.5, 27)]
    [InlineData("L", 50, 50, 7, 7, 0)]
    [InlineData("U", 76.2, 38.1, 6.35, 6.35, 0)]
    [InlineData("T", 152.4, 152.4, 9.75, 6.35, 0)]
    [InlineData("M", 152.4, 152.4, 9.525, 9.525, 0)]
    [InlineData("RU", 114.3, 114.3, 6.35, 6.35, 0)]
    [InlineData("RO", 50, 50, 1, 1, 0)]
    public void NominalProfile_IsOneClosedConsistentlyOrientedSolid(
        string profile,
        float height,
        float width,
        float flangeThickness,
        float webThickness,
        float radius)
    {
        var header = new Headerizer
        {
            StCodeProfile = profile,
            NbLength = 500,
            NbProfileHeight = height,
            NbFlangeWidth = width,
            NbFlangeThickness = flangeThickness,
            NbWebThickness = webThickness,
            NbRadius = radius
        };

        Mesh mesh = UnifiedProfileMeshBuilder.BuildNominal(header, curveSegments: 48);
        PrintableMeshTopologyReport report = PrintableMeshTopologyValidator.Validate(mesh);

        Assert.True(report.IsPrintable, report.ToDiagnosticText());
        Assert.Equal(1, report.ConnectedComponentCount);
        Assert.Equal(0, report.BoundaryEdgeCount);
        Assert.Equal(0, report.NonManifoldEdgeCount);
        Assert.Equal(0, report.WindingConflictCount);
        Assert.True(report.SignedVolumeCubicMillimetres > 0);
    }

    [Fact]
    public void ChannelLegacyArtifact_IsRejectedWhileUnifiedReplacementIsPrintable()
    {
        var header = new Headerizer
        {
            StCodeProfile = "U",
            NbLength = 304.8f,
            NbProfileHeight = 76.2f,
            NbFlangeWidth = 38.1f,
            NbFlangeThickness = 6.35f,
            NbWebThickness = 6.35f
        };

        Mesh legacy = BuildLegacy(header);
        Mesh unified = UnifiedProfileMeshBuilder.BuildNominal(header, curveSegments: 36);

        PrintableMeshTopologyReport legacyReport =
            PrintableMeshTopologyValidator.Validate(legacy);
        PrintableMeshTopologyReport unifiedReport =
            PrintableMeshTopologyValidator.Validate(unified);

        Assert.False(legacyReport.IsPrintable);
        Assert.True(
            legacyReport.BoundaryEdgeCount > 0 ||
            legacyReport.NonManifoldEdgeCount > 0 ||
            legacyReport.WindingConflictCount > 0,
            legacyReport.ToDiagnosticText());
        Assert.True(unifiedReport.IsPrintable, unifiedReport.ToDiagnosticText());
    }

    private static Mesh BuildLegacy(Headerizer header)
    {
        (float[] raw, int count) = Core.Rendering.ProfileRender.CalculateVerticesCount.RenderProfile(
            header.StCodeProfile,
            header.NbLength,
            header.NbWebThickness,
            header.NbFlangeWidth,
            header.NbProfileHeight,
            header.NbFlangeThickness);
        var mesh = new Mesh();
        for (int index = 0; index < count; index++)
        {
            int offset = index * 6;
            mesh.Vertices.Add(new System.Numerics.Vector3(
                raw[offset],
                raw[offset + 1],
                raw[offset + 2]));
            mesh.Indices.Add(index);
            mesh.Triangles.Add(index);
        }

        return mesh;
    }
}
