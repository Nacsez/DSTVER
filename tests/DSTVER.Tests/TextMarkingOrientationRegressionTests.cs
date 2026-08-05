using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class TextMarkingOrientationRegressionTests
{
    private const float AngleDegrees = 27f;
    private const float LetterHeight = 10f;
    private const string AsymmetricText = "LF2";

    public static IEnumerable<object[]> StandardFaceCases()
    {
        yield return ["B", DstvFace.Front, false];
        yield return ["B", DstvFace.Behind, true];
        yield return ["B", DstvFace.Top, true];
        yield return ["B", DstvFace.Bottom, false];
        yield return ["M", DstvFace.Front, true];
        yield return ["M", DstvFace.Behind, false];
        yield return ["M", DstvFace.Top, false];
        yield return ["M", DstvFace.Bottom, true];
    }

    [Theory]
    [MemberData(nameof(StandardFaceCases))]
    public void StandardFaceText_IsReadableWithoutMovingItsPlaneAnchorOrFootprint(
        string profileCode,
        DstvFace face,
        bool expectedAdvanceReflection)
    {
        DstvPartModel part = CreatePart(profileCode, face);
        DstvMarkingOperation marking = Assert.Single(part.Markings);
        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 16,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });

        (Vector3 anchor, Vector3 uncorrectedAdvance, Vector3 up, Vector3 outwardNormal) =
            ResolveExpectedRawFrame(part.Header, profileCode, face, marking);
        AssertReadablePlacementWithoutMovingFootprint(
            result,
            anchor,
            uncorrectedAdvance,
            up,
            outwardNormal,
            expectedAdvanceReflection,
            $"{profileCode}/{face}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferencePlaneText_UsesAlignedSurfaceNormalWithoutMovingItsPlaneOrFootprint(
        bool reversePlaneAdvance)
    {
        DstvPartModel part = CreateReferencePlanePart(reversePlaneAdvance);
        DstvMarkingOperation marking = Assert.Single(part.Markings);
        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 16 });

        Vector3 planeAdvance = reversePlaneAdvance ? -Vector3.UnitX : Vector3.UnitX;
        Vector3 planeUp = Vector3.UnitY;
        Vector3 planeOrigin = reversePlaneAdvance
            ? new Vector3(200f, -60f, 6f)
            : new Vector3(-200f, -60f, 6f);
        Vector3 anchor = planeOrigin +
            planeAdvance * (float)marking.X +
            planeUp * (float)marking.Y +
            Vector3.UnitZ * 0.2f;
        (Vector3 rawAdvance, Vector3 rawUp) = RotateFrame(
            planeAdvance,
            planeUp,
            AngleDegrees);

        AssertReadablePlacementWithoutMovingFootprint(
            result,
            anchor,
            rawAdvance,
            rawUp,
            Vector3.UnitZ,
            reversePlaneAdvance,
            reversePlaneAdvance ? "reference/reversed-normal" : "reference/outward-normal");
    }

    [Fact]
    public void ReferencePlaneText_NearThinStockEdge_IgnoresPerpendicularSideWall()
    {
        const float thickness = 1f;
        DstvPartModel part = CreateReferencePlanePart(
            reversePlaneAdvance: true,
            thickness: thickness,
            markingX: 0f,
            markingY: 0f);
        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 16 });

        Vector3 planeAdvance = -Vector3.UnitX;
        Vector3 planeUp = Vector3.UnitY;
        Vector3 anchor = new(200f, -60f, thickness * 0.5f + 0.2f);
        (Vector3 rawAdvance, Vector3 rawUp) = RotateFrame(
            planeAdvance,
            planeUp,
            AngleDegrees);

        AssertReadablePlacementWithoutMovingFootprint(
            result,
            anchor,
            rawAdvance,
            rawUp,
            Vector3.UnitZ,
            expectedAdvanceReflection: true,
            caseName: "reference/thin-stock-edge");
    }

    [Fact]
    public void AdvanceCoordinateReflection_PreservesBothExtentEndpoints()
    {
        const float extent = 37.25f;
        Assert.Equal(0f, TextMarkingOrientation.PlaceAdvanceCoordinate(0f, extent, false));
        Assert.Equal(extent, TextMarkingOrientation.PlaceAdvanceCoordinate(extent, extent, false));
        Assert.Equal(extent, TextMarkingOrientation.PlaceAdvanceCoordinate(0f, extent, true));
        Assert.Equal(0f, TextMarkingOrientation.PlaceAdvanceCoordinate(extent, extent, true));
    }

    private static void AssertReadablePlacementWithoutMovingFootprint(
        GeometryBuildResult result,
        Vector3 anchor,
        Vector3 uncorrectedAdvance,
        Vector3 up,
        Vector3 outwardNormal,
        bool expectedAdvanceReflection,
        string caseName)
    {
        Polyline3[] textOverlays = result.MarkingOverlays
            .Where(line => line.DisplayLayer == PolylineDisplayLayer.TextMarking)
            .ToArray();
        Assert.NotEmpty(textOverlays);

        Assert.Equal(
            expectedAdvanceReflection,
            TextMarkingOrientation.RequiresAdvanceReflection(
                uncorrectedAdvance,
                up,
                outwardNormal));

        List<StrokeSegment2> sourceSegments = [];
        ManufacturingStrokeFont.BuildSegments(AsymmetricText, sourceSegments, out _);
        (float minX, float minY, float maxX, float maxY) = GetExtents(sourceSegments);
        float scale = LetterHeight / ManufacturingStrokeFont.CapHeight;
        float advanceExtent = (maxX - minX) * scale;
        float heightExtent = (maxY - minY) * scale;

        Vector3 readableAdvance = expectedAdvanceReflection
            ? -uncorrectedAdvance
            : uncorrectedAdvance;
        Vector3 readableAnchor = expectedAdvanceReflection
            ? anchor + uncorrectedAdvance * advanceExtent
            : anchor;

        Assert.True(
            Vector3.Dot(Vector3.Cross(readableAdvance, up), outwardNormal) > 0.999f,
            $"{caseName} text frame must be right-handed from the outward material side.");
        Assert.Equal(sourceSegments.Count, textOverlays.Length);

        for (int index = 0; index < sourceSegments.Count; index++)
        {
            StrokeSegment2 expectedStroke = sourceSegments[index];
            Vector3 expectedStart = readableAnchor +
                readableAdvance * ((expectedStroke.Start.X - minX) * scale) +
                up * ((expectedStroke.Start.Y - minY) * scale);
            Vector3 expectedEnd = readableAnchor +
                readableAdvance * ((expectedStroke.End.X - minX) * scale) +
                up * ((expectedStroke.End.Y - minY) * scale);

            AssertPointNear(expectedStart, textOverlays[index].Points[0]);
            AssertPointNear(expectedEnd, textOverlays[index].Points[1]);
        }

        Vector3[] renderedPoints = textOverlays
            .SelectMany(line => line.Points)
            .ToArray();
        float[] rawAdvanceCoordinates = renderedPoints
            .Select(point => Vector3.Dot(point - anchor, uncorrectedAdvance))
            .ToArray();
        float[] rawUpCoordinates = renderedPoints
            .Select(point => Vector3.Dot(point - anchor, up))
            .ToArray();

        // Reflecting inside the exact glyph extent leaves the old uncorrected rectangle,
        // its insertion corner, and the selected face plane exactly where they were.
        AssertNear(0f, rawAdvanceCoordinates.Min());
        AssertNear(advanceExtent, rawAdvanceCoordinates.Max());
        AssertNear(0f, rawUpCoordinates.Min());
        AssertNear(heightExtent, rawUpCoordinates.Max());
        Assert.All(
            renderedPoints,
            point => AssertNear(0f, Vector3.Dot(point - anchor, outwardNormal)));
    }

    private static DstvPartModel CreatePart(string profileCode, DstvFace face)
    {
        const float length = 400f;
        const float height = 120f;
        const float width = 80f;
        const float thickness = 12f;
        float markingY = face is DstvFace.Top or DstvFace.Bottom
            ? (profileCode == "B" ? thickness * 0.5f : width * 0.5f)
            : height * 0.5f;

        return new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = profileCode,
                NbLength = length,
                NbProfileHeight = height,
                NbFlangeWidth = width,
                NbFlangeThickness = thickness,
                NbWebThickness = thickness
            },
            Markings =
            [
                new DstvMarkingOperation
                {
                    LineNumber = 100,
                    Code = "SI",
                    Face = face,
                    X = length * 0.35f,
                    Y = markingY,
                    AngleDeg = AngleDegrees,
                    LetterHeight = LetterHeight,
                    Text = AsymmetricText
                }
            ]
        };
    }

    private static DstvPartModel CreateReferencePlanePart(
        bool reversePlaneAdvance,
        float thickness = 12f,
        float markingX = 100f,
        float markingY = 50f)
    {
        Vector3 origin = reversePlaneAdvance
            ? new Vector3(400f, 0f, thickness)
            : new Vector3(0f, 0f, thickness);
        Vector3 advancePoint = origin +
            (reversePlaneAdvance ? -Vector3.UnitX : Vector3.UnitX) * 100f;
        Vector3 upPoint = origin + Vector3.UnitY * 100f;
        var plane = new DstvReferencePlaneDefinition
        {
            PlaneNumber = 1,
            StartLine = 90,
            Origin = origin,
            XAxisPoint = advancePoint,
            YAxisPoint = upPoint
        };

        return new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "B",
                NbLength = 400f,
                NbProfileHeight = 120f,
                NbFlangeWidth = 80f,
                NbFlangeThickness = thickness,
                NbWebThickness = thickness
            },
            ReferencePlanes = [plane],
            Markings =
            [
                new DstvMarkingOperation
                {
                    LineNumber = 100,
                    Code = "S1",
                    ReferencePlane = plane,
                    X = markingX,
                    Y = markingY,
                    AngleDeg = AngleDegrees,
                    LetterHeight = LetterHeight,
                    Text = AsymmetricText
                }
            ]
        };
    }

    private static (Vector3 Anchor, Vector3 Advance, Vector3 Up, Vector3 Normal)
        ResolveExpectedRawFrame(
            Headerizer header,
            string profileCode,
            DstvFace face,
            DstvMarkingOperation marking)
    {
        bool bProfile = profileCode == "B";
        bool frontOrBehind = face is DstvFace.Front or DstvFace.Behind;
        int entrySign = face is DstvFace.Front or DstvFace.Top ? 1 : -1;
        float lengthCoordinate = (float)marking.X - header.NbLength * 0.5f;
        float faceSpan = bProfile ? header.NbFlangeThickness : header.NbFlangeWidth;
        float transverseCoordinate = (float)marking.Y -
            (frontOrBehind ? header.NbProfileHeight : faceSpan) * 0.5f;

        Vector3 normal = frontOrBehind
            ? (bProfile ? Vector3.UnitZ : Vector3.UnitX) * entrySign
            : Vector3.UnitY * entrySign;
        Vector3 anchor = bProfile
            ? frontOrBehind
                ? new Vector3(
                    lengthCoordinate,
                    transverseCoordinate,
                    entrySign * header.NbFlangeThickness * 0.5f) + normal * 0.2f
                : new Vector3(
                    lengthCoordinate,
                    entrySign * header.NbProfileHeight * 0.5f,
                    transverseCoordinate) + normal * 0.2f
            : frontOrBehind
                ? new Vector3(
                    entrySign * header.NbFlangeWidth * 0.5f,
                    transverseCoordinate,
                    lengthCoordinate) + normal * 0.2f
                : new Vector3(
                    transverseCoordinate,
                    entrySign * header.NbProfileHeight * 0.5f,
                    lengthCoordinate) + normal * 0.2f;

        Vector3 basisAdvance = bProfile ? Vector3.UnitX : Vector3.UnitZ;
        Vector3 basisUp = frontOrBehind
            ? Vector3.UnitY
            : bProfile
                ? Vector3.UnitZ
                : Vector3.UnitX;
        (Vector3 advance, Vector3 up) = RotateFrame(
            basisAdvance,
            basisUp,
            AngleDegrees);
        return (anchor, advance, up, normal);
    }

    private static (Vector3 Advance, Vector3 Up) RotateFrame(
        Vector3 basisAdvance,
        Vector3 basisUp,
        float angleDegrees)
    {
        float angleRadians = MathF.PI * angleDegrees / 180f;
        float cosine = MathF.Cos(angleRadians);
        float sine = MathF.Sin(angleRadians);
        Vector3 advance = Vector3.Normalize(basisAdvance * cosine + basisUp * sine);
        Vector3 up = Vector3.Normalize(basisUp * cosine - basisAdvance * sine);
        return (advance, up);
    }

    private static (float MinX, float MinY, float MaxX, float MaxY) GetExtents(
        IEnumerable<StrokeSegment2> segments)
    {
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        foreach (StrokeSegment2 segment in segments)
        {
            minX = Math.Min(minX, Math.Min(segment.Start.X, segment.End.X));
            minY = Math.Min(minY, Math.Min(segment.Start.Y, segment.End.Y));
            maxX = Math.Max(maxX, Math.Max(segment.Start.X, segment.End.X));
            maxY = Math.Max(maxY, Math.Max(segment.Start.Y, segment.End.Y));
        }

        return (minX, minY, maxX, maxY);
    }

    private static void AssertPointNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(
            Vector3.Distance(expected, actual) <= 0.025f,
            $"Expected point {expected}, but found {actual}.");
    }

    private static void AssertNear(float expected, float actual)
    {
        Assert.True(
            Math.Abs(expected - actual) <= 0.025f,
            $"Expected {expected}, but found {actual}.");
    }
}
