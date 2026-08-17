using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class FallbackOverlayRegressionTests
{
    public static TheoryData<string, string, int> FallbackAndRecoveryProfileFixtures => new()
    {
        {
            "Frame_34__DNA__L_L50-50-7-8__L4301p89.nc1",
            "VALIDATED-SOLID-PREVIEW-PARTIAL",
            8
        },
        {
            "DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1",
            "VALIDATED-SOLID-PREVIEW-BLOCKED",
            0
        }
    };

    [Theory]
    [MemberData(nameof(FallbackAndRecoveryProfileFixtures))]
    public void ValidatedFallbackOrRecovery_PublishesOnlyAppliedPhysicalEdges(
        string fixtureName,
        string expectedPreviewWarningCode,
        int expectedBoRingCount)
    {
        DstvPartModel part = DstvPartParser.Parse(TestPaths.Sample(fixtureName));
        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        Assert.Contains(
            geometry.BuildWarnings,
            warning => warning.Code == expectedPreviewWarningCode);
        DstvParseWarning suppression = Assert.Single(
            geometry.BuildWarnings,
            warning => warning.Code == "FALLBACK-SOURCE-OVERLAY-SUPPRESSED");
        Assert.Contains($"AK={part.OuterBorders.Count}", suppression.Message);
        Assert.Contains($"IK={part.InnerBorders.Count}", suppression.Message);
        Assert.Contains($"SC={part.Cuts.Count}", suppression.Message);
        Assert.DoesNotContain(
            geometry.BuildWarnings,
            warning => warning.Code == "SOURCE-INTENT-OVERLAY-EVIDENCE");

        int appliedBoCount = geometry.OperationAccounting.Count(operation =>
            string.Equals(operation.SemanticKind, "BO", StringComparison.OrdinalIgnoreCase) &&
            operation.Status == OperationAccountingStatus.PreviewApplied);
        Assert.Equal(appliedBoCount * 2, geometry.ContourOverlays.Count);
        Assert.Equal(expectedBoRingCount, geometry.ContourOverlays.Count);
        Assert.All(
            geometry.ContourOverlays,
            overlay =>
            {
                Assert.True(overlay.Closed);
                Assert.True(overlay.Points.Count >= 24);
                Assert.All(overlay.Points, AssertFinite);
                Assert.True(
                    IsPlanarAxisAligned(overlay.Points),
                    $"Expected a face-plane BO ring for '{fixtureName}'.");
                Assert.InRange(
                    LongestSegment(overlay),
                    0.001f,
                    4.999f);
            });

        Mesh featureEdgeSource = Assert.IsType<Mesh>(
            geometry.FeatureEdgeSourceMesh);
        PreparedRenderMeshBuffers prepared = RenderMesh.PrepareMeshBuffers(
            geometry.SolidMesh,
            geometry.ContourOverlays,
            geometry.MarkingOverlays,
            part.Header.StCodeProfile,
            deriveFeatureEdges: true,
            featureEdgeSourceMesh: featureEdgeSource);
        Assert.Equal(0, prepared.ContourLineData.Length % 12);
        Assert.All(
            prepared.ContourLineData,
            value => Assert.True(float.IsFinite(value)));
    }

    private static void AssertFinite(Vector3 point)
    {
        Assert.True(float.IsFinite(point.X));
        Assert.True(float.IsFinite(point.Y));
        Assert.True(float.IsFinite(point.Z));
    }

    private static bool IsPlanarAxisAligned(IReadOnlyList<Vector3> points)
    {
        Vector3 minimum = points.Aggregate(Vector3.Min);
        Vector3 maximum = points.Aggregate(Vector3.Max);
        Vector3 span = maximum - minimum;
        return span.X <= 0.01f || span.Y <= 0.01f || span.Z <= 0.01f;
    }

    private static float LongestSegment(Polyline3 overlay)
    {
        float longest = 0f;
        for (int index = 0; index + 1 < overlay.Points.Count; index++)
        {
            longest = MathF.Max(
                longest,
                Vector3.Distance(
                    overlay.Points[index],
                    overlay.Points[index + 1]));
        }

        if (overlay.Closed && overlay.Points.Count > 1)
        {
            longest = MathF.Max(
                longest,
                Vector3.Distance(overlay.Points[^1], overlay.Points[0]));
        }

        return longest;
    }
}
