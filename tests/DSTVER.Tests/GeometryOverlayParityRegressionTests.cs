using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

namespace DSTVER.Tests;

/// <summary>
/// Guards the contract that a feature represented by the validated solid is also
/// discoverable by the renderer's physical-edge source. Semantic BO rings alone
/// are not sufficient evidence: IK and AK features do not have a second overlay
/// path and previously disappeared when feature edges were derived from stock.
/// </summary>
public sealed class GeometryOverlayParityRegressionTests
{
    [Fact]
    public void MainForm_PreparesEdgesFromFinalTopologyBeforeFallingBackToStock()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "MainForm.GeometryProcessing.cs"));

        Assert.Contains(
            "geometry.FeatureEdgeSourceMesh ??",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "geometry.ProfileBoundarySourceMesh;",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "featureEdgeSourceMesh: featureEdgeSource",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void ISectionFixture_PhysicalIkBoundaryIsPresentInPreparedFeatureEdges()
    {
        DstvPartModel part = DstvPartParser.Parse(TestPaths.Sample(
            "DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1"));
        DstvContourBlock inner = Assert.Single(part.InnerBorders);
        Assert.All(inner.Points, point => Assert.Equal(DstvFace.Front, point.Face));

        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        Assert.DoesNotContain(
            geometry.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");
        OperationAccountingRecord[] innerAccounting = geometry.OperationAccounting
            .Where(operation => string.Equals(
                operation.SemanticKind,
                "IK",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.NotEmpty(innerAccounting);
        Assert.All(
            innerAccounting,
            operation => Assert.Equal(
                OperationAccountingStatus.PreviewApplied,
                operation.Status));
        Assert.Equal(part.Holes.Count * 2, geometry.ContourOverlays.Count);

        Mesh stock = Assert.IsType<Mesh>(geometry.ProfileBoundarySourceMesh);
        Mesh featureSource = Assert.IsType<Mesh>(geometry.FeatureEdgeSourceMesh);
        PrintableMeshTopologyReport stockReport =
            PrintableMeshTopologyValidator.Validate(stock);
        PrintableMeshTopologyReport featureReport =
            PrintableMeshTopologyValidator.Validate(featureSource);
        Assert.True(stockReport.IsPrintable, stockReport.ToDiagnosticText());
        Assert.True(featureReport.IsPrintable, featureReport.ToDiagnosticText());
        Assert.True(
            featureReport.AbsoluteVolumeCubicMillimetres <
            stockReport.AbsoluteVolumeCubicMillimetres,
            "The feature-edge source must contain the physical IK removal while " +
            "the profile-boundary source remains stable pre-feature stock.");

        PreparedRenderMeshBuffers prepared = RenderMesh.PrepareMeshBuffers(
            geometry.SolidMesh,
            geometry.ContourOverlays,
            geometry.MarkingOverlays,
            part.Header.StCodeProfile,
            deriveFeatureEdges: true,
            featureEdgeSourceMesh: featureSource);

        float webHalfThickness = part.Header.NbWebThickness * 0.5f;
        float lengthHalf = part.Header.NbLength * 0.5f;
        float heightHalf = part.Header.NbProfileHeight * 0.5f;
        float minimumSourceY = (float)inner.Points.Min(point => point.Y);
        float maximumSourceY = (float)inner.Points.Max(point => point.Y);
        float minimumSourceX = (float)inner.Points.Min(point => point.X);
        float maximumSourceX = (float)inner.Points.Max(point => point.X);
        float centerZ = (minimumSourceX + maximumSourceX) * 0.5f - lengthHalf;
        Vector3[] expectedStraightBoundaryMidpoints =
        [
            new(webHalfThickness, minimumSourceY - heightHalf, centerZ),
            new(webHalfThickness, maximumSourceY - heightHalf, centerZ),
            new(-webHalfThickness, minimumSourceY - heightHalf, centerZ),
            new(-webHalfThickness, maximumSourceY - heightHalf, centerZ)
        ];

        foreach (Vector3 expected in expectedStraightBoundaryMidpoints)
        {
            Assert.True(
                ContainsSegmentNear(prepared.ContourLineData, expected, tolerance: 0.55f),
                $"Missing prepared IK boundary segment near {expected}. " +
                $"PreparedLineSegments={prepared.ContourLineData.Length / 12}; " +
                $"StockTriangles={stock.Triangles.Count / 3}; " +
                $"FeatureTriangles={featureSource.Triangles.Count / 3}.");
        }
    }

    private static bool ContainsSegmentNear(
        IReadOnlyList<float> lineData,
        Vector3 expected,
        float tolerance)
    {
        for (int offset = 0; offset + 11 < lineData.Count; offset += 12)
        {
            Vector3 start = new(
                lineData[offset],
                lineData[offset + 1],
                lineData[offset + 2]);
            Vector3 end = new(
                lineData[offset + 6],
                lineData[offset + 7],
                lineData[offset + 8]);
            if (DistanceToSegment(expected, start, end) <= tolerance)
            {
                return true;
            }
        }

        return false;
    }

    private static float DistanceToSegment(
        Vector3 point,
        Vector3 start,
        Vector3 end)
    {
        Vector3 segment = end - start;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared <= 1e-8f)
        {
            return Vector3.Distance(point, start);
        }

        float t = Math.Clamp(
            Vector3.Dot(point - start, segment) / lengthSquared,
            0f,
            1f);
        return Vector3.Distance(point, start + segment * t);
    }
}
