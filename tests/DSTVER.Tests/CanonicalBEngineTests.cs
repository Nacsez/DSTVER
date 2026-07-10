using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Geometry.Topology;
using DSTVER.Core.Parsing;
using DSTVER.Core.Semantics;
using SemanticVector3D = DSTVER.Core.Semantics.Vector3D;

namespace DSTVER.Tests;

public sealed class CanonicalBEngineTests
{
    private readonly ManagedBCanonicalSolidEngine engine = new();

    [Fact]
    public void Build_EmptyBPlate_IsClosedManifoldPositiveAndDimensionallyExact()
    {
        const double length = 123.456789;
        const double height = 78.25;
        const double thickness = 9.75;
        DstvParseResult parsed = Parse(CreateSource("B", length, height, thickness, "EN"));

        CanonicalSolidBuildResult result = engine.Build(parsed);

        Assert.True(result.IsExactValidated, Describe(result));
        Assert.Equal(GeometryFidelity.ExactValidated, result.Fidelity);
        Assert.True(result.ExportEligibility.IsEligible);
        Assert.Equal(SemanticCompleteness.Complete, result.LifecycleStatus.SemanticCompleteness);
        Assert.Equal(parsed.SourceDocument.ContentHash, result.LifecycleStatus.SourceSha256);
        Assert.Empty(result.OperationAccounting);
        Assert.Empty(result.Diagnostics);

        CanonicalTopology topology = Assert.IsType<CanonicalTopology>(result.Topology);
        TopologyValidationReport validation = Assert.IsType<TopologyValidationReport>(result.Validation);
        Assert.True(validation.IsValid, Describe(validation));
        Assert.Equal(8, topology.Vertices.Count);
        Assert.Equal(12, topology.Edges.Count);
        Assert.Equal(6, topology.Loops.Count);
        Assert.Equal(6, topology.Faces.Count);
        Assert.Equal(12, topology.Facets.Count);
        Assert.Single(topology.Shells);
        Assert.Single(topology.Solids);
        Assert.Equal(1, validation.ConnectedComponentCount);
        Assert.NotNull(validation.Bounds);
        AssertClose(length, validation.Bounds!.Value.Size.X);
        AssertClose(height, validation.Bounds.Value.Size.Y);
        AssertClose(thickness, validation.Bounds.Value.Size.Z);
        AssertClose(length * height * thickness, validation.SignedVolumeCubicMillimetres, 1e-8);
        Assert.True(validation.SignedVolumeCubicMillimetres > 0);

        Assert.Equal(12, result.SemanticEdges.Length);
        Assert.Equal(12, result.SemanticEdges.Select(edge => edge.SemanticEdgeId).Distinct().Count());
        Assert.All(result.SemanticEdges, edge =>
        {
            Assert.Equal(CanonicalSemanticEdgeCategory.ProfileBoundary, edge.Category);
            Assert.IsType<CanonicalLine3D>(edge.Curve);
            SourceSpan span = Assert.Single(edge.SourceSpans);
            Assert.Equal(10, span.StartLine);
            Assert.Equal(15, span.EndLine);
            Assert.False(string.IsNullOrWhiteSpace(edge.Provenance.SemanticRole));
        });
        Assert.Equal(64, result.Identity.GeometrySha256!.Length);
        Assert.Equal(64, result.Identity.CacheKey.StableKeySha256.Length);
    }

    [Fact]
    public void Build_CreatesUsableFrontTopBottomFrames_AndBehindRemainsExplicitlyUnresolved()
    {
        const double length = 1000;
        const double height = 400;
        const double thickness = 12;
        CanonicalSolidBuildResult result = engine.Build(Parse(CreateSource("B", length, height, thickness, "EN")));

        Assert.True(result.IsExactValidated, Describe(result));
        Assert.Equal(4, result.FaceFrames.Length);
        FaceFrame front = Assert.Single(result.FaceFrames, frame => frame.Face == DstvFace.Front);
        FaceFrame behind = Assert.Single(result.FaceFrames, frame => frame.Face == DstvFace.Behind);
        FaceFrame top = Assert.Single(result.FaceFrames, frame => frame.Face == DstvFace.Top);
        FaceFrame bottom = Assert.Single(result.FaceFrames, frame => frame.Face == DstvFace.Bottom);

        Assert.Equal(
            new SemanticVector3D(-500, -200, 6),
            front.LocalToWorld(new LocalPoint3(0, 0, 0)));
        Assert.Equal(
            new LocalPoint3(250, 100, -3),
            front.WorldToLocal(front.LocalToWorld(new LocalPoint3(250, 100, -3))));
        Assert.True(front.ContainsMaterial(new LocalPoint2(500, 200), 0.05));
        Assert.True(front.TryGetLocalThickness(new LocalPoint2(500, 200), out double frontThickness));
        Assert.Equal(thickness, frontThickness);

        AssertRoundTrip(top, new LocalPoint3(250, 3, -20));
        AssertRoundTrip(bottom, new LocalPoint3(250, 3, -20));
        Assert.True(top.TryGetLocalThickness(new LocalPoint2(250, 3), out double topThickness));
        Assert.Equal(height, topThickness);

        Assert.Equal(CoordinateReferenceKind.Unresolved, behind.CoordinateReferenceRule.Kind);
        Assert.Equal("h-face-view-rule", behind.CoordinateReferenceRule.RawQualifier);
        Assert.Throws<NotSupportedException>(() => behind.SourceToLocal(100, 50));
    }

    [Fact]
    public void Build_AxisAlignedLineAk_IsAppliedExactlyOnceAndOwnsStableEdges()
    {
        DstvParseResult parsed = Parse(CreateSource(
            "B",
            1000,
            400,
            10,
            "AK",
            "v 100 50 0",
            "900 50 0",
            "900 350 0",
            "100 350 0",
            "100 50 0",
            "EN"));

        CanonicalSolidBuildResult result = engine.Build(parsed);

        Assert.True(result.IsExactValidated, Describe(result));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(5, result.OperationAccounting.Length);
        Assert.All(result.OperationAccounting, record =>
        {
            Assert.Equal(OperationAccountingStatus.Applied, record.Status);
            Assert.False(record.BlocksCertification);
            Assert.NotEmpty(record.GeometryResultIds);
        });
        Assert.Equal(5, result.OperationAccounting.Select(record => record.SourceFeatureId).Distinct().Count());
        OperationAccountingRecord closure = result.OperationAccounting[^1];
        Assert.Contains("loop:B.outer.front", closure.GeometryResultIds);
        Assert.Contains("loop:B.outer.behind", closure.GeometryResultIds);

        TopologyValidationReport validation = result.Validation!;
        Assert.True(validation.IsValid, Describe(validation));
        AssertClose(800, validation.Bounds!.Value.Size.X);
        AssertClose(300, validation.Bounds.Value.Size.Y);
        AssertClose(10, validation.Bounds.Value.Size.Z);
        AssertClose(800 * 300 * 10, validation.SignedVolumeCubicMillimetres);

        CanonicalSemanticEdge[] owned = result.SemanticEdges
            .Where(edge => edge.FeatureId.StartsWith("AK-L", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(8, owned.Length);
        Assert.All(owned, edge =>
        {
            Assert.Single(edge.SourceSpans);
            Assert.Equal("outer-contour-boundary", edge.Provenance.SemanticRole);
            Assert.Equal(edge.FeatureId, edge.Provenance.SourceFeatureId);
        });
        Assert.All(result.Topology!.Edges, edge =>
            Assert.False(string.IsNullOrWhiteSpace(edge.Provenance.SourceFeatureId)));
        TopologyFacet[] ownedSideFacets = result.Topology.Facets
            .Where(facet => facet.Provenance.SemanticRole == "outer-contour-side-face")
            .ToArray();
        Assert.Equal(8, ownedSideFacets.Length);
        Assert.All(ownedSideFacets, facet =>
            Assert.StartsWith("AK-L", facet.Provenance.SourceFeatureId));
    }

    [Fact]
    public void Build_DisplayTessellationOptionChangesCacheIdentity_NotBaseDimensionsOrSemanticEdges()
    {
        DstvParseResult parsed = Parse(CreateSource("B", 1000, 400, 10, "EN"));
        var coarseTolerance = new GeometryToleranceContext(displayChordToleranceMillimetres: 1.0);
        var fineTolerance = new GeometryToleranceContext(displayChordToleranceMillimetres: 0.05);

        CanonicalSolidBuildResult coarse = engine.Build(parsed, new CanonicalBuildOptions(coarseTolerance, 12));
        CanonicalSolidBuildResult fine = engine.Build(parsed, new CanonicalBuildOptions(fineTolerance, 96));

        Assert.True(coarse.IsExactValidated, Describe(coarse));
        Assert.True(fine.IsExactValidated, Describe(fine));
        Assert.NotEqual(coarse.Identity.CacheKey.OptionsFingerprint, fine.Identity.CacheKey.OptionsFingerprint);
        Assert.NotEqual(coarse.Identity.CacheKey.StableKeySha256, fine.Identity.CacheKey.StableKeySha256);
        Assert.Equal(coarse.Identity.GeometrySha256, fine.Identity.GeometrySha256);
        Assert.Equal(
            coarse.SemanticEdges.Select(DescribeEdge),
            fine.SemanticEdges.Select(DescribeEdge));
        Assert.Equal(coarse.Validation!.Bounds, fine.Validation!.Bounds);
        Assert.Equal(coarse.Validation.SignedVolumeCubicMillimetres, fine.Validation.SignedVolumeCubicMillimetres);
    }

    [Fact]
    public void Build_SourceOrDimensionChangeChangesCacheAndGeometryIdentityDeterministically()
    {
        DstvParseResult firstParse = Parse(CreateSource("B", 1000, 400, 10, "EN"));
        DstvParseResult secondParse = Parse(CreateSource("B", 1001, 400, 10, "EN"));

        CanonicalSolidBuildResult first = engine.Build(firstParse);
        CanonicalSolidBuildResult firstRepeat = engine.Build(firstParse);
        CanonicalSolidBuildResult second = engine.Build(secondParse);

        Assert.Equal(first.Identity, firstRepeat.Identity);
        Assert.NotEqual(first.Identity.CacheKey.SourceSha256, second.Identity.CacheKey.SourceSha256);
        Assert.NotEqual(first.Identity.CacheKey.StableKeySha256, second.Identity.CacheKey.StableKeySha256);
        Assert.NotEqual(first.Identity.GeometrySha256, second.Identity.GeometrySha256);
    }

    [Theory]
    [MemberData(nameof(UnsupportedOperationCases))]
    public void Build_UnsupportedOperation_RemainsSourceLinkedBlocked(string[] body, string expectedParserCode)
    {
        DstvParseResult parsed = Parse(CreateSource("B", 1000, 400, 10, [.. body, "EN"]));

        CanonicalSolidBuildResult result = engine.Build(parsed);

        Assert.False(result.IsExactValidated);
        Assert.Equal(GeometryFidelity.Unsupported, result.Fidelity);
        Assert.False(result.ExportEligibility.IsEligible);
        Assert.NotNull(result.Topology);
        Assert.True(result.Validation!.IsValid, Describe(result.Validation));
        Assert.NotEmpty(result.OperationAccounting);
        Assert.All(result.OperationAccounting, record =>
        {
            Assert.Equal(OperationAccountingStatus.Blocked, record.Status);
            Assert.True(record.Diagnostic!.IsBlocking);
            Assert.NotNull(record.Diagnostic.SourceSpan);
        });
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == expectedParserCode ||
            diagnostic.Code == "DSTV-CANONICAL-B-OPERATION-UNSUPPORTED" ||
            diagnostic.Code == "DSTV-CANONICAL-B-AK-UNSUPPORTED");
    }

    public static IEnumerable<object[]> UnsupportedOperationCases()
    {
        yield return new object[] { new[] { "BO", "v 500 200 20 0" }, "DSTV-FACE-FRAME-NOT-YET-IMPLEMENTED" };
        yield return new object[] { new[] { "BO", "v 500 200 30 5s 0 0 90", "v 500 200 20 0" }, "DSTV-FACE-FRAME-NOT-YET-IMPLEMENTED" };
        yield return new object[] { new[] { "IK", "v 400 150 0", "600 150 0", "600 250 0", "400 250 0" }, "DSTV-CONTOUR-TOPOLOGY-NOT-YET-IMPLEMENTED" };
        yield return new object[] { new[] { "SC", "0 0 0 1 0 0" }, "DSTV-SC-NOT-YET-IMPLEMENTED" };
        yield return new object[] { new[] { "SI", "v 10 20 0 8 MARK" }, "DSTV-MARKING-NOT-YET-IMPLEMENTED" };
        yield return new object[] { new[] { "AK", "v 0 0 0 45 5", "1000 0 0", "1000 400 0", "0 400 0" }, "DSTV-CONTOUR-PREPARATION-NOT-YET-IMPLEMENTED" };
    }

    [Fact]
    public void Build_StaleSemanticHashFailsWithoutTopology()
    {
        DstvParseResult parsed = Parse(CreateSource("B", 1000, 400, 10, "EN"));
        DstvParseResult stale = parsed with
        {
            SemanticPart = parsed.SemanticPart with { SourceSha256 = new string('a', 64) }
        };

        CanonicalSolidBuildResult result = engine.Build(stale);

        Assert.Equal(GeometryFidelity.Failed, result.Fidelity);
        Assert.Null(result.Topology);
        Assert.Null(result.Validation);
        Assert.Null(result.Identity.GeometrySha256);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DSTV-CANONICAL-SOURCE-STALE");
        Assert.False(result.ExportEligibility.IsEligible);
    }

    [Fact]
    public void Build_NonBOrNonPositiveDimensionsNeverProducesCertifiedFallback()
    {
        CanonicalSolidBuildResult wrongProfile = engine.Build(Parse(CreateSource("I", 1000, 400, 10, "EN")));
        CanonicalSolidBuildResult badDimensions = engine.Build(Parse(CreateSource("B", 1000, 400, 0, "EN")));

        Assert.Equal(GeometryFidelity.Unsupported, wrongProfile.Fidelity);
        Assert.Null(wrongProfile.Topology);
        Assert.Contains(wrongProfile.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-CANONICAL-PROFILE-UNSUPPORTED");
        Assert.Equal(GeometryFidelity.Failed, badDimensions.Fidelity);
        Assert.Null(badDimensions.Topology);
        Assert.Contains(badDimensions.Diagnostics, diagnostic =>
            diagnostic.Code == "DSTV-CANONICAL-B-DIMENSION-NONPOSITIVE");
    }

    private static DstvParseResult Parse(SourceSnapshot snapshot) =>
        DstvPartParser.Parse(snapshot, new DstvParserOptions { Mode = ParserMode.Strict });

    private static SourceSnapshot CreateSource(
        string profileCode,
        double length,
        double height,
        double thickness,
        params string[] body)
    {
        string R(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        string[] header =
        [
            "ST",
            "canonical B synthetic",
            "ORDER-CANONICAL",
            "DRAWING-CANONICAL",
            "PHASE-1",
            "PIECE-1",
            "S355",
            "1",
            profileCode == "B" ? $"PL{R(thickness)}X{R(height)}" : "SYNTHETIC",
            profileCode,
            R(length),
            R(height),
            "0",
            "0",
            R(thickness),
            "0",
            "0",
            "0",
            "0",
            "0",
            "0",
            "0",
            "",
            "",
            "",
            ""
        ];
        string text = string.Join("\r\n", header.Concat(body));
        return SourceSnapshot.FromBytes("canonical-b.nc1", Encoding.UTF8.GetBytes(text));
    }

    private static void AssertRoundTrip(FaceFrame frame, LocalPoint3 point)
    {
        Assert.Equal(point, frame.WorldToLocal(frame.LocalToWorld(point)));
    }

    private static void AssertClose(double expected, double actual, double relativeTolerance = 1e-10)
    {
        double tolerance = Math.Max(1e-9, Math.Abs(expected) * relativeTolerance);
        Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }

    private static string DescribeEdge(CanonicalSemanticEdge edge)
    {
        CanonicalLine3D line = Assert.IsType<CanonicalLine3D>(edge.Curve);
        return $"{edge.SemanticEdgeId}|{edge.FeatureId}|{line.Start}|{line.End}|{edge.Provenance.SemanticRole}";
    }

    private static string Describe(CanonicalSolidBuildResult result) =>
        string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));

    private static string Describe(TopologyValidationReport report) =>
        string.Join(Environment.NewLine, report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"));
}
