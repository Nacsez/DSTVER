using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

public sealed class SafePreviewGeometryTests
{
    [Fact]
    public void SemanticOverlayOnly_IProfile_PreservesBoundedEntryAndExitOverlaysWithoutPretendingCutWasApplied()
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
        Assert.Equal(2, result.ContourOverlays.Count);
        Assert.All(result.ContourOverlays, overlay =>
        {
            Assert.True(overlay.Closed);
            Assert.InRange(overlay.Points.Count, 24, 96);
        });
        float[] overlayPlanes = result.ContourOverlays
            .Select(overlay => overlay.Points.Average(point => point.X))
            .OrderBy(value => value)
            .ToArray();
        Assert.Equal(13.5f, overlayPlanes[1] - overlayPlanes[0], precision: 3);
        OperationAccountingRecord blocked = Assert.Single(result.OperationAccounting);
        Assert.Equal(OperationAccountingStatus.Blocked, blocked.Status);
        Assert.Equal("DSTV-PREVIEW-OPERATION-NOT-APPLIED", blocked.Diagnostic?.Code);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "BO-PREVIEW");
    }

    [Fact]
    public void SemanticOverlayOnly_BProfile_AlwaysProvidesBoundedProfileBoundarySource()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "B",
                NbLength = 1000,
                NbProfileHeight = 400,
                NbFlangeThickness = 16
            }
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });

        Assert.NotEmpty(result.SolidMesh.Triangles);
        Assert.NotNull(result.ProfileBoundarySourceMesh);
        Assert.NotEmpty(result.ProfileBoundarySourceMesh!.Triangles);
        Assert.True(result.ProfileBoundarySourceMesh.Triangles.Count <= result.SolidMesh.Triangles.Count);
    }

    [Fact]
    public void SemanticOverlayOnly_MultipleHolesEachReceiveEntryAndExitOverlay()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 2000,
                NbProfileHeight = 400,
                NbFlangeWidth = 300,
                NbFlangeThickness = 24,
                NbWebThickness = 13.5f
            },
            Holes =
            {
                new DstvHoleOperation
                {
                    LineNumber = 28,
                    Face = DstvFace.Front,
                    X = 500,
                    Y = 120,
                    Diameter = 24,
                    Depth = 13.5
                },
                new DstvHoleOperation
                {
                    LineNumber = 29,
                    Face = DstvFace.Front,
                    X = 1500,
                    Y = 280,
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

        Assert.Equal(4, result.ContourOverlays.Count);
        Assert.Equal(
            2,
            result.ContourOverlays
                .Select(overlay => Math.Round(overlay.Points.Average(point => point.Z), 3))
                .Distinct()
                .Count());
    }

    [Fact]
    public void SemanticOverlayOnly_UnknownProfileWithEmptyStockIsUnsupported()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "X",
                NbLength = 1000,
                NbProfileHeight = 100,
                NbFlangeWidth = 100,
                NbFlangeThickness = 10,
                NbWebThickness = 10
            }
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });

        Assert.Equal(GeometryFidelity.Unsupported, result.Fidelity);
        Assert.Empty(result.SolidMesh.Triangles);
        Assert.Null(result.ProfileBoundarySourceMesh);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "PROFILE-PREVIEW-UNSUPPORTED");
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
