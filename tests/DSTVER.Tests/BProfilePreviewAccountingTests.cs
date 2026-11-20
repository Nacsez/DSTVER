using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using System.Collections.Immutable;

namespace DSTVER.Tests;

public sealed class BProfilePreviewAccountingTests
{
    [Fact]
    public void Build_BProfile_RecordsPhysicallyIntegratedAkIkBoAndScRowsAsPreviewApplied()
    {
        var part = CreatePlatePart();
        part.OuterBorders.Add(Contour(
            "AK",
            (10, DstvFace.Front, 0d, 0d),
            (11, DstvFace.Front, 100d, 0d),
            (12, DstvFace.Front, 100d, 80d),
            (13, DstvFace.Front, 0d, 80d),
            (14, DstvFace.Front, 0d, 0d)));
        part.InnerBorders.Add(Contour(
            "IK",
            (20, DstvFace.Front, 20d, 20d),
            (21, DstvFace.Front, 35d, 20d),
            (22, DstvFace.Front, 35d, 35d),
            (23, DstvFace.Front, 20d, 35d),
            (24, DstvFace.Front, 20d, 20d)));
        part.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 30,
            Face = DstvFace.Front,
            X = 40d, // Inside the retained side of the x=50 end cut.
            Y = 50d,
            Diameter = 10d
        });
        part.Cuts.Add(new DstvCutPlaneOperation
        {
            LineNumber = 40,
            PointX = 50d,
            PointY = 40d,
            PointZ = 5d,
            NormalX = 1d
        });
        part = WithAccounting(part, Enumerable
            .Range(10, 5).Select(line => ("AK", line))
            .Concat(Enumerable.Range(20, 5).Select(line => ("IK", line)))
            .Concat([("BO", 30), ("SC", 40)]));

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 24 });

        Assert.NotEmpty(result.SolidMesh.Triangles);
        Assert.Equal(12, result.OperationAccounting.Length);
        Assert.All(result.OperationAccounting, operation =>
        {
            Assert.Equal(OperationAccountingStatus.PreviewApplied, operation.Status);
            Assert.NotEmpty(operation.GeometryResultIds);
            Assert.Equal(
                "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
                operation.Diagnostic?.Code);
        });
    }

    [Fact]
    public void Build_BProfile_AccountsDirectionalBoOnlyWhenItsDescriptorChangesTheMesh()
    {
        var part = CreatePlatePart();
        part.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 50,
            Face = DstvFace.Top,
            X = 50d,
            Y = 5d,
            Diameter = 70d
        });
        part.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 51,
            Face = DstvFace.Top,
            X = 1000d,
            Y = 5d,
            Diameter = 30d
        });
        part.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 52,
            Face = DstvFace.Unknown,
            X = 50d,
            Y = 40d,
            Diameter = 10d
        });
        part = WithAccounting(
            part,
            [("BO", 50), ("BO", 51), ("BO", 52)]);

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 24 });

        Assert.Equal(
            OperationAccountingStatus.PreviewApplied,
            FindOperation(result, "BO-L50").Status);
        Assert.Equal(
            OperationAccountingStatus.Blocked,
            FindOperation(result, "BO-L51").Status);
        Assert.Equal(
            OperationAccountingStatus.Blocked,
            FindOperation(result, "BO-L52").Status);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.LineNumber == 51 &&
                       warning.Message.Contains(
                           "was not applied",
                           StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.LineNumber == 52 &&
                       warning.Message.Contains(
                           "Only front/back BO operations",
                           StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_BProfile_LeavesSkippedAkIkAndScRowsBlocked()
    {
        var part = CreatePlatePart();
        part.OuterBorders.Add(Contour(
            "AK",
            (60, DstvFace.Front, 0d, 0d),
            (61, DstvFace.Front, 100d, 0d),
            (62, DstvFace.Front, 100d, 80d),
            (63, DstvFace.Front, 0d, 80d),
            (64, DstvFace.Front, 0d, 0d)));
        // The second AK has no closing coordinate. Independent valid geometry stays usable.
        part.OuterBorders.Add(Contour(
            "AK",
            (70, DstvFace.Front, 0d, 0d),
            (71, DstvFace.Front, 90d, 0d),
            (72, DstvFace.Front, 90d, 70d),
            (73, DstvFace.Front, 0d, 70d)));
        part.InnerBorders.Add(Contour(
            "IK",
            (80, DstvFace.Top, 20d, 20d),
            (81, DstvFace.Top, 35d, 20d),
            (82, DstvFace.Top, 20d, 35d)));
        part.InnerBorders.Add(Contour(
            "IK",
            (83, DstvFace.Front, 200d, 20d),
            (84, DstvFace.Front, 215d, 20d),
            (85, DstvFace.Front, 200d, 35d),
            (86, DstvFace.Front, 200d, 20d)));
        part.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 92,
            Face = DstvFace.Front,
            X = 1000d,
            Y = 40d,
            Diameter = 10d
        });
        part.Cuts.Add(new DstvCutPlaneOperation
        {
            LineNumber = 90,
            PointX = 50d,
            PointY = 40d,
            PointZ = 5d
        });
        part.Cuts.Add(new DstvCutPlaneOperation
        {
            LineNumber = 91,
            PointX = 500d,
            PointY = 40d,
            PointZ = 5d,
            NormalX = 1d
        });
        part = WithAccounting(part, Enumerable
            .Range(60, 5).Select(line => ("AK", line))
            .Concat(Enumerable.Range(70, 4).Select(line => ("AK", line)))
            .Concat(Enumerable.Range(80, 3).Select(line => ("IK", line)))
            .Concat(Enumerable.Range(83, 4).Select(line => ("IK", line)))
            .Concat([("SC", 90), ("SC", 91), ("BO", 92)]));

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 24 });

        Assert.All(
            Enumerable.Range(60, 5),
            line => Assert.Equal(
                OperationAccountingStatus.PreviewApplied,
                FindOperation(result, $"AK-L{line}").Status));
        Assert.All(
            Enumerable.Range(70, 4),
            line => Assert.Equal(
                OperationAccountingStatus.Blocked,
                FindOperation(result, $"AK-L{line}").Status));
        Assert.All(
            Enumerable.Range(80, 3),
            line => Assert.Equal(
                OperationAccountingStatus.Blocked,
                FindOperation(result, $"IK-L{line}").Status));
        Assert.All(
            Enumerable.Range(83, 4),
            line => Assert.Equal(
                OperationAccountingStatus.Blocked,
                FindOperation(result, $"IK-L{line}").Status));
        Assert.Equal(
            OperationAccountingStatus.Blocked,
            FindOperation(result, "SC-L90").Status);
        Assert.Equal(
            OperationAccountingStatus.Blocked,
            FindOperation(result, "SC-L91").Status);
        Assert.Equal(
            OperationAccountingStatus.Blocked,
            FindOperation(result, "BO-L92").Status);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.LineNumber == 83 && warning.Code == "CONTOUR-OUTSIDE-MATERIAL");
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.LineNumber == 92 && warning.Code == "CONTOUR-OUTSIDE-MATERIAL");
    }

    [Fact]
    public void Build_VisibleTextAndContourMarkings_AreTrackedWithoutWeakeningExportAccounting()
    {
        var part = CreatePlatePart();
        part.Markings.Add(new DstvMarkingOperation
        {
            Code = "SI",
            LineNumber = 100,
            Face = DstvFace.Front,
            X = 10d,
            Y = 10d,
            LetterHeight = 5d,
            Text = "VISIBLE"
        });
        part.ContourMarkings.Add(Contour(
            "KO",
            (110, DstvFace.Front, 20d, 20d),
            (111, DstvFace.Front, 35d, 20d),
            (112, DstvFace.Front, 35d, 35d),
            (113, DstvFace.Front, 20d, 20d)));
        part = WithAccounting(
            part,
            [("SI", 100), ("KO", 110), ("KO", 111), ("KO", 112), ("KO", 113)]);

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        Assert.Contains(
            result.MarkingOverlays,
            overlay => overlay.DisplayLayer == PolylineDisplayLayer.TextMarking);
        Assert.Contains(
            result.MarkingOverlays,
            overlay => overlay.DisplayLayer == PolylineDisplayLayer.GeometryMarking);
        Assert.All(
            new[] { "SI-L100", "KO-L110", "KO-L111", "KO-L112", "KO-L113" },
            featureId => Assert.Equal(
                OperationAccountingStatus.Blocked,
                FindOperation(result, featureId).Status));
        Assert.Equal(
            new[] { 100, 110, 111, 112, 113 },
            result.DisplayedOverlaySourceLines.OrderBy(line => line));
    }

    [Fact]
    public void Build_RejectedTextMarking_RemainsBlockedInDisplayAccounting()
    {
        var part = CreatePlatePart();
        part.Markings.Add(new DstvMarkingOperation
        {
            Code = "SI",
            LineNumber = 120,
            Face = DstvFace.Front,
            X = 10d,
            Y = 10d,
            LetterHeight = 0d,
            Text = "OMITTED"
        });
        part = WithAccounting(part, [("SI", 120)]);

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        Assert.Equal(
            OperationAccountingStatus.Blocked,
            FindOperation(result, "SI-L120").Status);
        Assert.DoesNotContain(
            result.MarkingOverlays,
            overlay => overlay.DisplayLayer == PolylineDisplayLayer.TextMarking);
    }

    private static DstvPartModel CreatePlatePart() =>
        new()
        {
            Header = new Headerizer
            {
                StCodeProfile = "B",
                NbLength = 100f,
                NbProfileHeight = 80f,
                NbWebThickness = 10f
            }
        };

    private static DstvContourBlock Contour(
        string code,
        params (int Line, DstvFace Face, double X, double Y)[] points) =>
        new()
        {
            Code = code,
            StartLine = points[0].Line,
            Points = points
                .Select(point => new DstvContourPoint
                {
                    LineNumber = point.Line,
                    Face = point.Face,
                    X = point.X,
                    Y = point.Y
                })
                .ToList()
        };

    private static DstvPartModel WithAccounting(
        DstvPartModel source,
        IEnumerable<(string Kind, int Line)> operations) =>
        new()
        {
            Header = source.Header,
            OuterBorders = source.OuterBorders,
            InnerBorders = source.InnerBorders,
            Holes = source.Holes,
            Cuts = source.Cuts,
            Markings = source.Markings,
            ContourMarkings = source.ContourMarkings,
            OperationAccounting = operations
                .Select(operation => new OperationAccountingRecord(
                    $"{operation.Kind}-L{operation.Line}",
                    [SourceSpan.AtLine(operation.Line)],
                    operation.Kind,
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted))
                .ToImmutableArray()
        };

    private static OperationAccountingRecord FindOperation(
        GeometryBuildResult result,
        string featureId) =>
        Assert.Single(
            result.OperationAccounting,
            operation => operation.SourceFeatureId == featureId);
}
