using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class MarkingMaterialDomainRegressionTests
{
    public static IEnumerable<object[]> PlateConstructionLineCases()
    {
        yield return
        [
            "Frame_26__DNA__B_FB361-27-0-10__L415p46.nc1",
            new Vector2(0f, 277.776f),
            new Vector2(207.73f, 0f)
        ];
        yield return
        [
            "Frame_28__DNA__B_FB148-75-0-10__L356p14.nc1",
            new Vector2(253.97f, 122.53f),
            new Vector2(0f, 99.59f)
        ];
        yield return
        [
            "Frame_37__DNA__B_FB147-63-0-8__L206p22.nc1",
            new Vector2(119.59f, 34.03f),
            new Vector2(17.018f, 129.318f)
        ];
    }

    [Theory]
    [MemberData(nameof(PlateConstructionLineCases))]
    public void OpenKoConstructionLine_IsClippedToItsAkMaterialDomain(
        string fixtureName,
        Vector2 expectedStart,
        Vector2 expectedEnd)
    {
        DstvPartModel part = ParseFixture(fixtureName);
        GeometryBuildResult result = BuildPreview(part);

        Polyline3 marking = Assert.Single(result.MarkingOverlays);
        Assert.False(marking.Closed);
        Assert.Equal(
            PolylineDisplayLayer.GeometryMarking,
            marking.DisplayLayer);
        Assert.True(marking.Points.Count >= 2);

        List<Vector2> materialDomain = GetFaceAkDomain(part, DstvFace.Front);
        Vector2[] localPoints = marking.Points
            .Select(point => BFrontWorldToSource(point, part.Header))
            .ToArray();

        Assert.All(
            localPoints,
            point => Assert.True(
                IsPointInPolygonInclusive(point, materialDomain, 0.05f),
                $"Clipped marking point {point} escaped the AK domain in {fixtureName}."));
        AssertPointNear(expectedStart, localPoints[0], 0.08f);
        AssertPointNear(expectedEnd, localPoints[^1], 0.08f);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "MARKING-OPEN-CONTOUR-DIALECT");
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "MARKING-CLIPPED-TO-MATERIAL");
    }

    [Fact]
    public void HssKoAndSiMarkings_StayWithinTheMappedFrontFaceAkDomain()
    {
        DstvPartModel part = ParseFixture("6-B1__D6__M_HSS12X6X3-8__L8674p1.nc1");
        GeometryBuildResult result = BuildPreview(part);
        List<Vector2> materialDomain = GetFaceAkDomain(part, DstvFace.Front);

        float expectedFrontPlane = part.Header.NbFlangeWidth * 0.5f + 0.2f;
        float expectedTopPlane = part.Header.NbProfileHeight * 0.5f + 0.2f;
        Assert.All(
            result.MarkingOverlays,
            overlay => Assert.True(
                overlay.Points.All(point => Math.Abs(point.X - expectedFrontPlane) <= 0.05f) ||
                overlay.Points.All(point => Math.Abs(point.Y - expectedTopPlane) <= 0.05f),
                "An HSS SI/KO overlay floated away from both requested source faces."));

        Polyline3[] frontFaceMarkings = result.MarkingOverlays
            .Where(polyline =>
                polyline.Points.Count >= 2 &&
                polyline.Points.All(point => Math.Abs(point.X - expectedFrontPlane) <= 0.05f))
            .ToArray();

        Assert.NotEmpty(frontFaceMarkings);
        Assert.Contains(frontFaceMarkings, polyline => polyline.Points.Count > 2);
        Assert.Contains(
            result.MarkingOverlays,
            overlay => overlay.DisplayLayer == PolylineDisplayLayer.GeometryMarking);
        Assert.Contains(
            result.MarkingOverlays,
            overlay => overlay.DisplayLayer == PolylineDisplayLayer.TextMarking);
        foreach (Polyline3 marking in frontFaceMarkings)
        {
            foreach (Vector3 point in marking.Points)
            {
                Vector2 local = LegacyFrontWorldToSource(point, part.Header);
                Assert.True(
                    IsPointInPolygonInclusive(local, materialDomain, 0.05f),
                    $"Front-face HSS marking point {local} escaped the AK domain.");
            }
        }

        // The marked tool corners are outside the path. Its actual relief arcs fit the face.
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "MARKING-CLIPPED-TO-MATERIAL");
    }

    [Fact]
    public void LongISectionKoConstructionLines_StayOnTheirRequestedSemanticFaces()
    {
        DstvPartModel part = ParseFixture("Frame_1__DNA__I_UC206-4-204-12-5__L3500.nc1");
        GeometryBuildResult result = BuildPreview(part);

        Assert.Equal(2, result.MarkingOverlays.Count);
        Assert.All(
            result.MarkingOverlays,
            overlay => Assert.Equal(
                PolylineDisplayLayer.GeometryMarking,
                overlay.DisplayLayer));
        float expectedFrontPlane = part.Header.NbWebThickness * 0.5f + 0.2f;
        float expectedBottomPlane = -part.Header.NbProfileHeight * 0.5f - 0.2f;
        Polyline3 front = Assert.Single(
            result.MarkingOverlays,
            overlay => overlay.Points.All(point => Math.Abs(point.X - expectedFrontPlane) <= 0.05f));
        Polyline3 bottom = Assert.Single(
            result.MarkingOverlays,
            overlay => overlay.Points.All(point => Math.Abs(point.Y - expectedBottomPlane) <= 0.05f));

        Assert.True(front.Points.Count >= 2);
        Assert.True(bottom.Points.Count >= 2);
        Assert.All(front.Points, point => Assert.Equal(expectedFrontPlane, point.X, precision: 2));
        Assert.All(bottom.Points, point => Assert.Equal(expectedBottomPlane, point.Y, precision: 2));
    }

    private static DstvPartModel ParseFixture(string fixtureName)
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(TestPaths.Sample(fixtureName));
        return new TextParser().ParsePart(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects }).Part;
    }

    private static GeometryBuildResult BuildPreview(DstvPartModel part)
    {
        return DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });
    }

    private static List<Vector2> GetFaceAkDomain(DstvPartModel part, DstvFace face)
    {
        DstvContourBlock block = Assert.Single(
            part.OuterBorders,
            candidate => candidate.Points.Any(point => point.Face == face));
        List<Vector2> points = block.Points
            .Where(point => point.Face == face)
            .Select(point => new Vector2((float)point.X, (float)point.Y))
            .ToList();

        Assert.True(points.Count >= 4);
        if (Vector2.DistanceSquared(points[0], points[^1]) <= 1e-8f)
        {
            points.RemoveAt(points.Count - 1);
        }

        Assert.True(points.Count >= 3);
        return points;
    }

    private static Vector2 BFrontWorldToSource(Vector3 point, Headerizer header)
    {
        return new Vector2(
            point.X + header.NbLength * 0.5f,
            point.Y + header.NbProfileHeight * 0.5f);
    }

    private static Vector2 LegacyFrontWorldToSource(Vector3 point, Headerizer header)
    {
        return new Vector2(
            point.Z + header.NbLength * 0.5f,
            point.Y + header.NbProfileHeight * 0.5f);
    }

    private static void AssertPointNear(Vector2 expected, Vector2 actual, float tolerance)
    {
        Assert.True(
            Vector2.Distance(expected, actual) <= tolerance,
            $"Expected point near {expected}, but found {actual}.");
    }

    private static bool IsPointInPolygonInclusive(
        Vector2 point,
        IReadOnlyList<Vector2> polygon,
        float tolerance)
    {
        float toleranceSquared = tolerance * tolerance;
        bool inside = false;
        for (int i = 0, previous = polygon.Count - 1; i < polygon.Count; previous = i++)
        {
            Vector2 a = polygon[previous];
            Vector2 b = polygon[i];
            if (DistanceSquaredToSegment(point, a, b) <= toleranceSquared)
            {
                return true;
            }

            bool crosses = (a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
            if (crosses)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static float DistanceSquaredToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment = end - start;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared <= 1e-12f)
        {
            return Vector2.DistanceSquared(point, start);
        }

        float parameter = Math.Clamp(Vector2.Dot(point - start, segment) / lengthSquared, 0f, 1f);
        return Vector2.DistanceSquared(point, start + segment * parameter);
    }
}
