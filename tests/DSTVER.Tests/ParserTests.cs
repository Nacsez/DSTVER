using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class ParserTests
{
    [Theory]
    [InlineData("DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1", "UC152.4*152.4*6.35", "I", 304.8f, 12, 3, 1, 8, 0, 0)]
    [InlineData("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1", "L38.1*38.1*3.18", "L", 304.8f, 12, 2, 5, 5, 0, 0)]
    [InlineData("Sample1__D1__B_PL16X348__L503p16.nc1", "PL16X348", "B", 503.16f, 5, 1, 0, 4, 0, 0)]
    public void Parse_ReturnsExpectedHeaderAndOperationCounts(
        string sampleFile,
        string expectedProfile,
        string expectedCode,
        float expectedLength,
        int expectedMaxWarnings,
        int expectedOuter,
        int expectedInner,
        int expectedMinHoles,
        int expectedMinCuts,
        int expectedMinMarkings)
    {
        string filePath = TestPaths.Sample(sampleFile);
        var part = DstvPartParser.Parse(filePath);

        Assert.Equal(expectedProfile, part.Header.StProfile);
        Assert.Equal(expectedCode, part.Header.StCodeProfile);
        Assert.Equal(expectedLength, part.Header.NbLength, precision: 3);
        Assert.InRange(part.Warnings.Count, 0, expectedMaxWarnings);
        Assert.Equal(expectedOuter, part.OuterBorders.Count);
        Assert.Equal(expectedInner, part.InnerBorders.Count);
        Assert.True(part.Holes.Count >= expectedMinHoles);
        Assert.True(part.Cuts.Count >= expectedMinCuts);
        Assert.True(part.Markings.Count >= expectedMinMarkings);
    }

    [Fact]
    public void Parse_SiRow_PreservesEtchingTextToken()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-PL0001__DNA__B_196-451x12-7-PL__L282p824.nc1"));

        var siMarking = Assert.Single(part.Markings);
        Assert.Equal("SI", siMarking.Code);
        Assert.Equal("0008-PL0001", siMarking.Text);
    }

    [Fact]
    public void Parse_KoRows_AreCapturedAsContourMarkings_NotTextRows()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("2-C2__D2__M_HSS6X6X1-2__L2787p65.nc1"));

        Assert.Equal(3, part.Markings.Count);
        Assert.Equal(2, part.ContourMarkings.Count);
        Assert.All(part.ContourMarkings, block => Assert.Equal("KO", block.Code));
        Assert.DoesNotContain(
            part.Warnings,
            warning => warning.Code == "KO" &&
                       warning.Message.Contains("too short", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Parse_PlaneScopedMarkings_AttachActiveReferencePlaneDefinition()
    {
        string filePath = CreateTempNc1FromHeader(
            "Sample4__D1__B_PL3-4X9__L508.nc1",
            "E1",
            "      0.00      0.00     19.05",
            "    100.00      0.00     19.05",
            "      0.00    100.00     19.05",
            "K1",
            "     20.00     10.00      0.00",
            "     60.00     10.00      0.00",
            "     60.00     30.00      0.00",
            "     20.00     30.00      0.00",
            "     20.00     10.00      0.00",
            "S1",
            "     20.00     35.00      0.00     10 TEST",
            "EN");

        try
        {
            var part = DstvPartParser.Parse(filePath);

            DstvReferencePlaneDefinition plane = Assert.Single(part.ReferencePlanes);
            DstvMarkingOperation textMarking = Assert.Single(part.Markings);
            DstvContourBlock contourMarking = Assert.Single(part.ContourMarkings);

            Assert.Equal(1, plane.PlaneNumber);
            Assert.Equal("S1", textMarking.Code);
            Assert.Equal(DstvFace.Unknown, textMarking.Face);
            Assert.Same(plane, textMarking.ReferencePlane);
            Assert.Equal("K1", contourMarking.Code);
            Assert.Same(plane, contourMarking.ReferencePlane);
            Assert.DoesNotContain(
                part.Warnings,
                warning => warning.Message.Contains("Reference plane", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void Parse_AkRows_CapturesPrimaryAndSecondaryWeldPrepPairs()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("BasePlate__DNA__B_FB254-0-12-7__L762.nc1"));

        DstvContourBlock outer = Assert.Single(part.OuterBorders);
        DstvContourPoint first = outer.Points[0];

        Assert.Equal(0.0, first.BevelPrimaryAngleDeg, precision: 3);
        Assert.Equal(0.0, first.BevelPrimaryDepth, precision: 3);
        Assert.Equal(45.0, first.BevelSecondaryAngleDeg, precision: 3);
        Assert.Equal(6.35, first.BevelSecondaryDepth, precision: 3);
    }

    [Fact]
    public void Parse_BoSlotRows_ParsesSlotDimensionsOnlyWhenSlotCodeIsPresent()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));

        DstvHoleOperation slot = Assert.Single(part.Holes, hole =>
            hole.Face == DstvFace.Front &&
            hole.SlotLength.HasValue &&
            Math.Abs(hole.SlotLength.Value - 100.0) < 0.01);

        Assert.True(slot.SlotWidth.HasValue);
        Assert.True(slot.Angle.HasValue);
        Assert.Equal(60.0, slot.SlotWidth.Value, precision: 3);
        Assert.Equal(10.0, slot.Angle.Value, precision: 3);

        Assert.Contains(part.Holes, hole =>
            hole.Face == DstvFace.Top &&
            hole.SlotLength.HasValue &&
            Math.Abs(hole.SlotLength.Value - 70.0) < 0.01);
    }

    [Fact]
    public void Parse_BoRows_WithoutSlotCode_DoNotPopulateSlotFields()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("Frame_11__DNA__B_FB100-0-12__L175.nc1"));

        Assert.NotEmpty(part.Holes);
        Assert.DoesNotContain(part.Holes, hole => hole.SlotLength.HasValue || hole.SlotWidth.HasValue || hole.Angle.HasValue);
    }

    [Fact]
    public void Parse_BoCountersinkRows_CapturesCountersinkMetadata()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));

        DstvHoleOperation countersink = Assert.Single(part.Holes, hole =>
            hole.Face == DstvFace.Front &&
            Math.Abs(hole.X - 660.40) < 0.01 &&
            Math.Abs(hole.Y - 127.00) < 0.01 &&
            Math.Abs(hole.Diameter - 114.30) < 0.01);
        Assert.True(countersink.IsCountersink);
        Assert.True(countersink.CountersinkAngleDeg.HasValue);
        Assert.Equal(90.0, countersink.CountersinkAngleDeg!.Value, precision: 3);

        DstvHoleOperation coreHole = Assert.Single(part.Holes, hole =>
            hole.Face == DstvFace.Front &&
            Math.Abs(hole.X - 660.40) < 0.01 &&
            Math.Abs(hole.Y - 127.00) < 0.01 &&
            Math.Abs(hole.Diameter - 101.60) < 0.01);
        Assert.False(coreHole.IsCountersink);
        Assert.False(coreHole.CountersinkAngleDeg.HasValue);
    }

    private static string CreateTempNc1FromHeader(string sampleHeaderSource, params string[] bodyLines)
    {
        string[] header = File.ReadAllLines(TestPaths.Sample(sampleHeaderSource))
            .Take(26)
            .ToArray();

        string filePath = Path.Combine(Path.GetTempPath(), $"dstver-parser-{Guid.NewGuid():N}.nc1");
        File.WriteAllLines(filePath, header.Concat(bodyLines));
        return filePath;
    }
}
