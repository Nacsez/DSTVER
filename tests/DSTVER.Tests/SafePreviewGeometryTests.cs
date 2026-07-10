using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class SafePreviewGeometryTests
{
    [Fact]
    public void SemanticOverlayOnly_IProfile_DoesNotSubdivideOrPretendHoleWasApplied()
    {
        var span = SourceSpan.AtLine(28);
        var operation = new OperationAccountingRecord(
            "BO-L28",
            [span],
            "BO",
            geometryResultIds: null,
            OperationAccountingStatus.Unaccounted);
        var part = new DstvPartModel
        {
            SemanticCompleteness = SemanticCompleteness.Incomplete,
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 2000,
                NbProfileHeight = 400,
                NbFlangeWidth = 300,
                NbFlangeThickness = 24,
                NbWebThickness = 13.5f
            },
            OperationAccounting = [operation],
            Holes =
            {
                new DstvHoleOperation
                {
                    LineNumber = 28,
                    Face = DstvFace.Front,
                    X = 1000,
                    Y = 200,
                    Diameter = 30,
                    Depth = 13.5
                }
            }
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });

        Assert.Equal(36, result.SolidMesh.Triangles.Count / 3);
        Assert.NotNull(result.ProfileBoundarySourceMesh);
        Assert.Equal(36, result.ProfileBoundarySourceMesh!.Triangles.Count / 3);
        Polyline3 intent = Assert.Single(result.ContourOverlays);
        Assert.True(intent.Closed);
        Assert.True(intent.Points.Count >= 24);
        OperationAccountingRecord blocked = Assert.Single(result.OperationAccounting);
        Assert.Equal(OperationAccountingStatus.Blocked, blocked.Status);
        Assert.Equal("DSTV-PREVIEW-OPERATION-NOT-APPLIED", blocked.Diagnostic?.Code);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "BO-PREVIEW");
    }

    [Fact]
    public void SemanticOverlayOnly_CancellationIsObservedBeforeWork()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000,
                NbProfileHeight = 300,
                NbFlangeWidth = 200,
                NbFlangeThickness = 20,
                NbWebThickness = 10
            }
        };

        Assert.Throws<OperationCanceledException>(() => DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly,
                CancellationToken = cancellation.Token
            }));
    }
}
