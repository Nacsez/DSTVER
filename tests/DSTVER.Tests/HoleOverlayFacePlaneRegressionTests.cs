using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class HoleOverlayFacePlaneRegressionTests
{
    [Fact]
    public void SemanticOverlayOnly_IWebPartialDepth_AnchorsFrontAndBehindFromTheirRequestedFaces()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000f,
                NbProfileHeight = 300f,
                NbFlangeWidth = 220f,
                NbFlangeThickness = 18f,
                NbWebThickness = 10f
            },
            Holes =
            {
                new DstvHoleOperation
                {
                    LineNumber = 1,
                    Face = DstvFace.Front,
                    X = 250,
                    Y = 150,
                    Diameter = 30,
                    Depth = 3
                },
                new DstvHoleOperation
                {
                    LineNumber = 2,
                    Face = DstvFace.Behind,
                    X = 750,
                    Y = 150,
                    Diameter = 30,
                    Depth = 3
                }
            }
        };

        GeometryBuildResult result = BuildSemanticOverlayPreview(part);

        Assert.Equal(4, result.ContourOverlays.Count);
        AssertOverlayXPlanes(result.ContourOverlays.Take(2), 5f, 2f);
        AssertOverlayXPlanes(result.ContourOverlays.Skip(2).Take(2), -5f, -2f);
    }

    [Fact]
    public void SemanticOverlayOnly_LargeIWebSlotNearFlangeJunction_StaysOnWebPlanes()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000f,
                NbProfileHeight = 300f,
                NbFlangeWidth = 220f,
                NbFlangeThickness = 18f,
                NbWebThickness = 10f
            },
            Holes =
            {
                new DstvHoleOperation
                {
                    LineNumber = 1,
                    Face = DstvFace.Front,
                    X = 500,
                    Y = 275,
                    Diameter = 40,
                    SlotLength = 160,
                    SlotWidth = 40,
                    Angle = 0
                }
            }
        };

        GeometryBuildResult result = BuildSemanticOverlayPreview(part);

        Assert.Equal(2, result.ContourOverlays.Count);
        AssertOverlayXPlanes(result.ContourOverlays, 5f, -5f);
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void SemanticOverlayOnly_HEB400FrontWebHoles_AnchorToBothWebSurfacePlanes()
    {
        DstvPartModel part = DstvPartParser.Parse(
            TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));

        DstvHoleOperation[] frontHoles = part.Holes
            .Where(hole => hole.Face == DstvFace.Front)
            .ToArray();
        Assert.Equal([28, 29, 30], frontHoles.Select(hole => hole.LineNumber).ToArray());

        GeometryBuildResult result = BuildSemanticOverlayPreview(part);

        Assert.Equal(part.Holes.Count * 2, result.ContourOverlays.Count);
        for (int holeIndex = 0; holeIndex < part.Holes.Count; holeIndex++)
        {
            if (part.Holes[holeIndex].Face != DstvFace.Front)
            {
                continue;
            }

            AssertOverlayXPlanes(
                result.ContourOverlays.Skip(holeIndex * 2).Take(2),
                6.75f,
                -6.75f);
        }
    }

    private static GeometryBuildResult BuildSemanticOverlayPreview(DstvPartModel part)
    {
        return DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });
    }

    private static void AssertOverlayXPlanes(
        IEnumerable<Polyline3> overlays,
        float expectedFirst,
        float expectedSecond)
    {
        float[] planes = overlays
            .Select(overlay => overlay.Points.Average(point => point.X))
            .ToArray();

        Assert.Equal(2, planes.Length);
        Assert.Equal(expectedFirst, planes[0], precision: 3);
        Assert.Equal(expectedSecond, planes[1], precision: 3);
    }
}
