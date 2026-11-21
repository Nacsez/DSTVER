using System.Numerics;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

public sealed class ProfileContourInspectionTests
{
    private static SourceSnapshot Source(string profile, params string[] body)
    {
        string[] header = ["ST", "** synthetic", "ORDER", "DRAWING", "A", "TEST", "S355", "1",
            profile == "C" ? "C50x38x8x4" : "TEST", profile, "200", "50", "38", "4", "4", "0", "0", "0", "0", "0", "0", "0",
            "", "", "", ""];
        return SourceSnapshot.FromBytes("synthetic.nc1", Encoding.UTF8.GetBytes(string.Join("\r\n", header.Concat(body))));
    }

    private static SourceInspectionIndex Inspect(SourceSnapshot source, out GeometryBuildResult geometry)
    {
        var parsed = DstvPartParser.Parse(source);
        geometry = DstvGeometryBuilder.Build(parsed.Part, new GeometryBuildOptions
        {
            ArcSegments = 24,
            LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
        });
        var edges = geometry.FeatureEdgeSourceMesh ?? geometry.ProfileBoundarySourceMesh;
        var buffers = RenderMesh.PrepareMeshBuffers(geometry.SolidMesh, geometry.ContourOverlays,
            geometry.MarkingOverlays, parsed.Part.Header.StCodeProfile,
            deriveFeatureEdges: edges != null, featureEdgeSourceMesh: edges);
        return SourceInspectionIndex.Build(parsed, geometry, buffers, 24, default);
    }

    [Fact]
    public void OffCenterAngleCutoutUsesHeelAsBottomFaceDatum()
    {
        var index = Inspect(Source("L", "IK", "u 72 12 0", "72 6 0", "62 6 0", "62 12 0", "72 12 0", "EN"), out _);
        var edge = Assert.IsType<InspectionTarget>(index.Find(29));
        Assert.False(edge.SharedOutline);
        Assert.Equal(-Vector3.UnitY, edge.Normal);
        Assert.Contains(edge.Vertices, p => Math.Abs(p.X - 7) < .03f);
        Assert.Contains(edge.Vertices, p => Math.Abs(p.X - 13) < .03f);
        Assert.All(edge.Vertices, p =>
        {
            Assert.Equal(-28f, p.Z, 2);
            Assert.InRange(p.Y, -25.03f, -20.97f);
        });
        Assert.Contains("inner contour", index.Describe(27));
    }

    [Fact]
    public void OffStockCutoutDoesNotBorrowAnAppliedContourOrNominalEdge()
    {
        var index = Inspect(Source("L",
            "IK", "u 72 12 0", "72 6 0", "62 6 0", "62 12 0", "72 12 0",
            "IK", "u 72 112 0", "72 106 0", "62 106 0", "62 112 0", "72 112 0", "EN"), out _);
        Assert.True(index.Find(27)?.Bounds.HasValue);
        Assert.All(Enumerable.Range(33, 6), line => Assert.Null(index.Find(line)));
    }

    [Theory]
    [InlineData("M")]
    [InlineData("SO")]
    public void OpposingCutoutsKeepSeparateWallOwnership(string profile)
    {
        string[] section = profile == "SO" ? ["PR",
            "+ 0 0 0", "+ 50 0 0", "+ 50 38 0", "+ 0 38 0", "+ 0 0 0",
            "- 4 4 0", "- 4 34 0", "- 46 34 0", "- 46 4 0", "- 4 4 0"] : [];
        var index = Inspect(Source(profile, [.. section,
            "IK", "v 90 37 0", "90 27 0", "80 27 0", "80 37 0", "90 37 0",
            "IK", "h 90 37 0", "90 27 0", "80 27 0", "80 37 0", "90 37 0", "EN"]), out _);
        var front = Assert.IsType<InspectionTarget>(index.Find(29 + section.Length));
        var back = Assert.IsType<InspectionTarget>(index.Find(35 + section.Length));
        Assert.False(front.SharedOutline);
        Assert.False(back.SharedOutline);
        Assert.All(front.Vertices, p => Assert.InRange(p.X, 14.99f, 19.01f));
        Assert.All(back.Vertices, p => Assert.InRange(p.X, -19.01f, -14.99f));
        Assert.Equal(front.Bounds!.Value.Center.Z, back.Bounds!.Value.Center.Z, 2);
    }

    [Theory]
    [InlineData("C")]
    [InlineData("U")]
    public void ChannelCutoutsStayOnTheirOwnFlangeAndUseItsTransverseDatum(string profile)
    {
        var index = Inspect(Source(profile,
            "IK", "o 90 22 0", "90 12 0", "80 12 0", "80 22 0", "90 22 0",
            "IK", "u 90 22 0", "90 12 0", "80 12 0", "80 22 0", "90 22 0", "EN"), out _);
        var top = Assert.IsType<InspectionTarget>(index.Find(29));
        var bottom = Assert.IsType<InspectionTarget>(index.Find(35));
        Assert.False(top.SharedOutline);
        Assert.False(bottom.SharedOutline);
        Assert.All(top.Vertices, p => Assert.InRange(p.Y, 20.99f, 25.01f));
        Assert.All(bottom.Vertices, p => Assert.InRange(p.Y, -25.01f, -20.99f));
        foreach (var edge in new[] { top, bottom })
        {
            Assert.Equal(2f, edge.Bounds!.Value.Center.X, 2);
            Assert.Equal(5f, edge.Bounds!.Value.HalfExtents.X, 2);
        }
    }

    [Fact]
    public void TeeWebCutoutResolvesOnTheCenteredStem()
    {
        var index = Inspect(Source("T", "IK", "v 80 12 0", "80 6 0", "68 6 0", "68 12 0", "80 12 0", "EN"), out _);
        var row = Assert.IsType<InspectionTarget>(index.Find(29));
        Assert.False(row.SharedOutline);
        Assert.All(row.Vertices, p => Assert.InRange(p.X, -2.01f, 2.01f));
        Assert.Equal(-20f, row.Bounds!.Value.Center.Z, 2);
        Assert.Equal(-16f, row.Bounds!.Value.Center.Y, 2);
    }

    [Theory]
    [InlineData("RO", "TEST")]
    [InlineData("R", "CHS 20x2")]
    public void DevelopedTubeSelectionFollowsTheCurvedCutAndDoesNotDrawTheChartSeam(string code, string designation)
    {
        string body = Source(code, "AK", "v 0 0 0", "100 0 0", "100 62.83 0", "0 62.83 0", "0 0 0",
            "IK", "v 40 10 0", "40 20 0", "50 20 0", "50 10 0", "40 10 0", "EN")
            .Text.Replace("TEST\r\n"+code, designation+"\r\n"+code, StringComparison.Ordinal)
            .Replace("200\r\n50\r\n38\r\n4\r\n4", "100\r\n20\r\n20\r\n2\r\n2", StringComparison.Ordinal);
        var index = Inspect(SourceSnapshot.FromBytes("developed.nc1", Encoding.UTF8.GetBytes(body)), out _);
        var curve = Assert.IsType<InspectionTarget>(index.Find(35));
        Assert.False(curve.SharedOutline);
        Assert.True(curve.Vertices.Length >= 6);
        Assert.All(curve.Vertices, p =>
        {
            Assert.Equal(-10f, p.Z, 2);
            Assert.InRange(new Vector2(p.X, p.Y).Length(), 7.8f, 10.01f);
        });
        var seam = Assert.IsType<InspectionTarget>(index.Find(29));
        Assert.True(seam.SharedOutline);
        for (int i = 0; i < seam.Vertices.Length; i += 2)
            Assert.Equal(seam.Vertices[i].Z, seam.Vertices[i + 1].Z, 2);
        Assert.Contains("inner contour", index.Describe(33));
    }

    [Theory]
    [InlineData("o", true)]
    [InlineData("u", false)]
    [InlineData("h", true)]
    [InlineData("v", false)]
    public void SignedSlotEndsFollowTheOutsideViewOnEveryWall(string face, bool reflected)
    {
        // The same negative radius with the opposite winding on reflected NC1 faces.
        int first = reflected ? 24 : 12, second = reflected ? 12 : 24;
        var index = Inspect(Source("M", "IK", $"{face} 80 {first} 0", $"60 {first} -6",
            $"60 {second} 0", $"80 {second} -6", $"80 {first} 0", "EN"), out _);
        var left = Assert.IsType<InspectionTarget>(index.Find(30));
        var right = Assert.IsType<InspectionTarget>(index.Find(32));
        Assert.False(left.SharedOutline);
        Assert.False(right.SharedOutline);
        Assert.Equal(-46, left.Bounds!.Value.Min.Z, 2);
        Assert.Equal(-40, left.Bounds.Value.Max.Z, 2);
        Assert.Equal(-20, right.Bounds!.Value.Min.Z, 2);
        Assert.Equal(-14, right.Bounds.Value.Max.Z, 2);
    }

    [Fact]
    public void RoundedHeelMeetsBothPreparedLegsOnOneHeaderMiter()
    {
        var text = Source("L", "AK", "v 34.93 0 0", "304.8 0 0", "304.8 38.1 0",
            "34.93 38.1 0 0 0 -45 3.18", "34.93 0 0",
            "AK", "u 0 38.1 0", "38.1 0 0", "304.8 0 0", "304.8 38.1 0", "0 38.1 0", "EN").Text
            .Replace("200\r\n50\r\n38\r\n4\r\n4\r\n0\r\n0\r\n0\r\n0\r\n0\r\n0\r\n0",
                "304.8\r\n38.1\r\n38.1\r\n3.18\r\n3.18\r\n3.18\r\n0\r\n0\r\n0\r\n0\r\n45\r\n0", StringComparison.Ordinal);
        var index = Inspect(SourceSnapshot.FromBytes("miter.nc1", Encoding.UTF8.GetBytes(text)), out var geometry);
        var diagonal = Assert.IsType<InspectionTarget>(index.Find(35));
        Assert.Contains(diagonal.Vertices, p => p.X > 12.70f && p.X < 15.86f && p.Y > -15.86f && p.Y < -12.70f);
        AssertContinuousMiterRim(geometry, diagonal);
    }

    private static void AssertContinuousMiterRim(GeometryBuildResult geometry, InspectionTarget diagonal)
    {
        var mesh = geometry.SolidMesh;
        static bool OnCap(Vector3 p) => Math.Abs(p.Z - p.X + 133.35f) < .001f;
        var uses = new Dictionary<(int, int), int>();
        for (int i = 0; i < mesh.Triangles.Count; i += 3)
        {
            var tri = mesh.Triangles.GetRange(i, 3);
            if (!tri.All(v => OnCap(mesh.Vertices[v]))) continue;
            for (int j = 0; j < 3; j++)
            {
                int a = tri[j], b = tri[(j + 1) % 3];
                var edge = a < b ? (a, b) : (b, a);
                uses[edge] = uses.GetValueOrDefault(edge) + 1;
            }
        }
        var rim = uses.Where(e => e.Value == 1).Select(e => (mesh.Vertices[e.Key.Item1], mesh.Vertices[e.Key.Item2])).ToList();
        Assert.NotEmpty(rim);
        var buffers = RenderMesh.PrepareMeshBuffers(mesh, geometry.ContourOverlays, geometry.MarkingOverlays,
            "L", deriveFeatureEdges: true, featureEdgeSourceMesh: geometry.FeatureEdgeSourceMesh);
        var visible = buffers.ContourLineData.Chunk(12).Select(v =>
            (new Vector3(v[0], v[1], v[2]), new Vector3(v[6], v[7], v[8]))).ToArray();
        var selected = diagonal.Vertices.Chunk(2).Select(v => (v[0], v[1])).ToArray();
        static bool Same(Vector3 a, Vector3 b) => Vector3.DistanceSquared(a, b) < .000001f;
        foreach (var (a, b) in rim)
        {
            Assert.Contains(visible, e => (Same(a, e.Item1) && Same(b, e.Item2)) || (Same(a, e.Item2) && Same(b, e.Item1)));
            var mid = (a + b) * .5f;
            if (mid.X > 12.69f && mid.X < 15.87f && mid.Y > -15.87f && mid.Y < -12.69f)
                Assert.Contains(selected, e => (Same(a, e.Item1) && Same(b, e.Item2)) || (Same(a, e.Item2) && Same(b, e.Item1)));
        }
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void ChannelSlotArcHighlightsTheCurvedRimOnItsOwnFlange()
    {
        var source = SourceSnapshot.Load(TestPaths.Sample("DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1"));
        var index = Inspect(source, out var geometry);
        Assert.True(index.Find(72)?.Bounds.HasValue, string.Join(" ", geometry.BuildWarnings.Select(w => w.Message)));
        var row = Assert.IsType<InspectionTarget>(index.Find(72));
        Assert.False(row.SharedOutline);
        Assert.Equal(Vector3.UnitY, row.Normal);
        Assert.True(row.Vertices.Distinct().Count() > 8);
        Assert.All(row.Vertices, p => Assert.InRange(p.Y, 31.7f, 38.11f));
        Assert.True(row.Bounds!.Value.HalfExtents.Z > 3f);
        Assert.Equal(6.35f, row.Bounds!.Value.HalfExtents.X, 2);
        // Each paired outer/inner flange cut has the same physical racetrack footprint.
        for (int slot = 0; slot < 6; slot++)
        {
            foreach (int block in new[] { 69 + 6 * slot, 105 + 6 * slot })
            {
                var loop = Assert.IsType<InspectionTarget>(index.Find(block));
                var bounds = loop.Bounds!.Value;
                float center = 19.05f + 50.8f * slot - 152.4f;
                Assert.Equal(center, bounds.Center.Z, 2);
                Assert.Equal(12.7f, bounds.HalfExtents.Z, 2);
                Assert.Equal(6.35f, bounds.HalfExtents.X, 2);
                foreach (var (line, extremum) in new[] { (block + 3, center - 12.7f), (block + 5, center + 12.7f) })
                {
                    var arc = Assert.IsType<InspectionTarget>(index.Find(line));
                    Assert.False(arc.SharedOutline);
                    Assert.Contains(arc.Vertices, p => Math.Abs(p.Z - extremum) < .01f);
                }
            }
        }
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void ReportedAngleResolvesAllSevenBlocksAndEveryDisplayedContourPoint()
    {
        var source = SourceSnapshot.Load(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        var index = Inspect(source, out var geometry);
        var contourLines = Enumerable.Range(27, 12).Concat(Enumerable.Range(49, 30)).ToArray();
        foreach (int line in contourLines)
            Assert.True(index.Find(line)?.Bounds.HasValue == true,
                $"Unresolved physical line {line}. {string.Join(" ", geometry.BuildWarnings.Select(w => w.Message))}");
        Assert.DoesNotContain(contourLines, line => index.Find(line)!.SharedOutline);

        // The diagonal is on the bottom leg and spans the 38.10 mm start cut.
        var diagonal = Assert.IsType<InspectionTarget>(index.Find(35));
        Assert.False(diagonal.SharedOutline);
        Assert.True(diagonal.Bounds!.Value.HalfExtents.Z > 16);
        // The diagonal continues from the flat leg onto the curved heel.
        Assert.Contains(diagonal.Vertices, p => p.X > 12.70f && p.X < 15.86f && p.Y > -15.86f && p.Y < -12.70f);
        Assert.All(diagonal.Vertices, p => Assert.InRange(Math.Abs(p.Z - p.X + 133.35f), 0, .012f));
        AssertContinuousMiterRim(geometry, diagonal);
        var cap = geometry.SolidMesh.Vertices.Where(p => Math.Abs(p.Z - p.X + 133.35f) < 6 && p.Z < -110).ToList();
        Assert.NotEmpty(cap);
        Assert.All(cap, p => Assert.InRange(Math.Abs(p.Z - p.X + 133.35f), 0, .001f));

        // Identically shaped squares from different blocks must stay independent.
        foreach (int line in new[] { 49, 55, 61, 67, 73 })
        {
            var bounds = index.Find(line)!.Bounds!.Value;
            Assert.Equal(6.35f, bounds.HalfExtents.Z, 2);
            Assert.Equal(6.35f, bounds.HalfExtents.X, 2);
            Assert.Equal(-76.2f + (line - 49) / 6 * 50.8f, bounds.Center.Z, 2);
        }
    }
}
