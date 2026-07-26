using System.Text;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

public sealed class CanonicalPresentationTests
{
    [Fact]
    public void Adapter_DerivesSurfaceAndLinesOnlyFromCanonicalCollections()
    {
        DstvParseResult parsed = DstvPartParser.Parse(CreatePlainB());
        CanonicalSolidBuildResult result = new ManagedBCanonicalSolidEngine().Build(parsed);

        CanonicalPresentationSnapshot presentation = CanonicalPresentationAdapter.Create(result);

        Assert.Equal(8, presentation.SurfaceMesh.Vertices.Count);
        Assert.Equal(36, presentation.SurfaceMesh.Triangles.Count);
        Assert.Equal(12, presentation.SemanticEdgeOverlays.Length);
        Assert.All(presentation.SemanticEdgeOverlays, overlay =>
        {
            Assert.False(overlay.Closed);
            Assert.Equal(2, overlay.Points.Count);
        });
    }

    [Fact]
    public void Adapter_DisplayOptionsDoNotChangeSemanticLineCoordinates()
    {
        DstvParseResult parsed = DstvPartParser.Parse(CreatePlainB());
        var engine = new ManagedBCanonicalSolidEngine();
        CanonicalSolidBuildResult coarse = engine.Build(parsed, new CanonicalBuildOptions(minimumCurveSegments: 8));
        CanonicalSolidBuildResult fine = engine.Build(parsed, new CanonicalBuildOptions(minimumCurveSegments: 256));

        CanonicalPresentationSnapshot coarsePresentation = CanonicalPresentationAdapter.Create(coarse);
        CanonicalPresentationSnapshot finePresentation = CanonicalPresentationAdapter.Create(fine);

        Assert.Equal(
            coarsePresentation.SemanticEdgeOverlays.Select(Describe),
            finePresentation.SemanticEdgeOverlays.Select(Describe));
    }

    [Fact]
    public void Registry_NormalizesKnownProfileAndDoesNotInventFallbackEngines()
    {
        CanonicalEngineRegistry registry = CanonicalEngineRegistry.BetaDefault;

        Assert.True(registry.TryResolve(" b ", out ICanonicalSolidEngine engine));
        Assert.IsType<ManagedBCanonicalSolidEngine>(engine);
        Assert.False(registry.TryResolve("I", out _));
        Assert.Equal(new[] { "B" }, registry.RegisteredProfileCodes.ToArray());
    }

    private static string Describe(DSTVER.Core.Domain.Polyline3 line) =>
        string.Join("|", line.Points.Select(point => $"{point.X:R},{point.Y:R},{point.Z:R}"));

    private static DSTVER.Core.Domain.SourceSnapshot CreatePlainB()
    {
        string[] header =
        [
            "ST", "canonical presentation", "ORDER", "DRAWING", "PHASE", "PIECE", "S355", "1",
            "PL10X400", "B", "1000", "400", "0", "0", "10", "0", "0", "0", "0", "0", "0", "0",
            "", "", "", ""
        ];
        string text = string.Join("\r\n", header.Append("EN"));
        return DSTVER.Core.Domain.SourceSnapshot.FromBytes(
            "canonical-presentation.nc1",
            Encoding.UTF8.GetBytes(text));
    }
}
