using System.Collections.Immutable;
using System.Numerics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

/// <summary>
/// Guards the distinction between a BO contour drawn by the overlay pass and a BO
/// feature physically subtracted from the shaded non-plate mesh.
/// </summary>
public sealed class NonPlateThroughHoleRegressionTests
{
    [Fact]
    public void GeneratedChannelFrontFaceHoles_AreOpenInSolidAndRetainBothOverlayRings()
    {
        DstvPartModel part = CreateGeneratedChannelPart();

        AssertPhysicalSideFaceThroughHoles(part);
    }

    [Fact]
    public void GeneratedChannelBehindFaceHoles_AreOpenInSolidAndRetainBothOverlayRings()
    {
        DstvPartModel part = CreateGeneratedChannelPart(DstvFace.Behind);

        AssertPhysicalSideFaceThroughHoles(part);
    }

    [Fact]
    public void MixedISectionBoRecovery_AppliesOnlyTheUnambiguousThroughHole()
    {
        DstvPartModel part = CreateMixedISectionPart();
        GeometryBuildResult result = BuildValidatedSolid(part);
        Mesh stock = Assert.IsType<Mesh>(result.ProfileBoundarySourceMesh);

        Assert.True(
            PrintableMeshTopologyValidator.Validate(result.SolidMesh).IsPrintable);
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-PARTIAL");
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "BO-SOLID-RECOVERY-OMITTED" &&
                warning.Message.Contains("BO line 32", StringComparison.Ordinal));
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "BO-SOLID-RECOVERY-OMITTED" &&
                warning.Message.Contains("BO line 33", StringComparison.Ordinal) &&
                warning.Message.Contains("negative", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "BO-SOLID-RECOVERY-OMITTED" &&
                warning.Message.Contains("BO line 34", StringComparison.Ordinal) &&
                warning.Message.Contains("overlaps", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");

        OperationAccountingRecord throughAccounting = Assert.Single(
            result.OperationAccounting,
            operation => operation.SourceSpans.Any(span => span.StartLine == 31));
        Assert.Equal(
            OperationAccountingStatus.PreviewApplied,
            throughAccounting.Status);
        foreach (int unappliedLine in new[] { 32, 33, 34 })
        {
            OperationAccountingRecord unappliedAccounting = Assert.Single(
                result.OperationAccounting,
                operation => operation.SourceSpans.Any(span =>
                    span.StartLine == unappliedLine));
            Assert.Equal(
                OperationAccountingStatus.Blocked,
                unappliedAccounting.Status);
            Assert.Empty(unappliedAccounting.GeometryResultIds);
        }

        OperationAccountingRecord[] innerContourAccounting = result.OperationAccounting
            .Where(operation => string.Equals(
                operation.SemanticKind,
                "IK",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.NotEmpty(innerContourAccounting);
        Assert.All(
            innerContourAccounting,
            operation =>
            {
                Assert.Equal(OperationAccountingStatus.Blocked, operation.Status);
                Assert.Equal(
                    "DSTV-PREVIEW-OPERATION-NOT-APPLIED",
                    operation.Diagnostic?.Code);
                Assert.Empty(operation.GeometryResultIds);
            });

        SideWallProbe throughProbe = CreateSideWallProbe(
            part.Header,
            stock,
            part.Holes.Single(hole => hole.LineNumber == 31));
        Assert.Empty(FindIntersections(
            result.SolidMesh,
            throughProbe.AxisRayOrigin,
            throughProbe.InwardDirection,
            throughProbe.AxisRayLength));
        foreach (int uncutLine in new[] { 32, 33 })
        {
            SideWallProbe uncutProbe = CreateSideWallProbe(
                part.Header,
                stock,
                part.Holes.Single(hole => hole.LineNumber == uncutLine));
            Assert.True(
                FindIntersections(
                    result.SolidMesh,
                    uncutProbe.AxisRayOrigin,
                    uncutProbe.InwardDirection,
                    uncutProbe.AxisRayLength).Length >= 2,
                $"Unsupported BO line {uncutLine} must not be guessed into the recovered solid.");
        }

        // Physical overlays must stay in lockstep with operation accounting. The one
        // recovered BO contributes entry/exit rings; blocked BO rows contribute none.
        int appliedBoCount = result.OperationAccounting.Count(operation =>
            string.Equals(operation.SemanticKind, "BO", StringComparison.OrdinalIgnoreCase) &&
            operation.Status == OperationAccountingStatus.PreviewApplied);
        Assert.Equal(1, appliedBoCount);
        Assert.Equal(appliedBoCount * 2, result.ContourOverlays.Count);
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "UNAPPLIED-BO-OVERLAY-SUPPRESSED" &&
                warning.Message.Contains("3 BO", StringComparison.Ordinal));

        double[] stockCrossings = FindIntersections(
            stock,
            throughProbe.AxisRayOrigin,
            throughProbe.InwardDirection,
            throughProbe.AxisRayLength);
        Assert.True(stockCrossings.Length >= 2);
        AssertOverlayRingsPreserved(
            result.ContourOverlays,
            throughProbe,
            throughProbe.AxisRayOrigin.X +
                throughProbe.InwardDirection.X * (float)stockCrossings[0],
            throughProbe.AxisRayOrigin.X +
                throughProbe.InwardDirection.X * (float)stockCrossings[1],
            throughAccounting.SourceSpans[0].StartLine);
    }

    [Fact]
    public void GeneratedRectangularTubeTopAndBottomHoles_RemainPhysicalWithoutOverlayRendering()
    {
        DstvPartModel part = CreateGeneratedRectangularTubePart();
        GeometryBuildResult result = BuildValidatedSolid(part);
        Mesh stock = Assert.IsType<Mesh>(result.ProfileBoundarySourceMesh);
        PrintableMeshTopologyReport stockReport =
            PrintableMeshTopologyValidator.Validate(stock);
        PrintableMeshTopologyReport solidReport =
            PrintableMeshTopologyValidator.Validate(result.SolidMesh);

        Assert.True(stockReport.IsPrintable, stockReport.ToDiagnosticText());
        Assert.True(solidReport.IsPrintable, solidReport.ToDiagnosticText());
        Assert.Equal(1, solidReport.ConnectedComponentCount);
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");
        AssertAllBoOperationsApplied(part, result);

        // The centerline and nearby-material probes inspect SolidMesh only. They
        // therefore prove the shaded model remains cut when contour rendering is off.
        double minimumExpectedRemovedVolume = 0d;
        foreach (DstvHoleOperation hole in part.Holes)
        {
            TubeWallProbe probe = CreateTubeWallProbe(part.Header, stock, hole);
            double[] stockAxisCrossings = FindIntersections(
                stock,
                probe.AxisRayOrigin,
                probe.InwardDirection,
                probe.AxisRayLength);
            Assert.True(
                stockAxisCrossings.Length >= 2,
                $"BO line {hole.LineNumber} did not begin on bounded tube stock. " +
                $"Crossings={FormatCrossings(stockAxisCrossings)}");

            double entryDistance = stockAxisCrossings[0];
            double exitDistance = stockAxisCrossings[1];
            Assert.True(
                exitDistance - entryDistance > 0.05d,
                $"BO line {hole.LineNumber} resolved a degenerate tube wall.");
            Assert.Empty(FindIntersections(
                result.SolidMesh,
                probe.AxisRayOrigin,
                probe.InwardDirection,
                exitDistance + 0.25d));

            Vector3 nearbyMaterialRayOrigin = probe.AxisRayOrigin +
                Vector3.UnitX * (probe.Radius + 2f);
            double[] nearbyMaterialCrossings = FindIntersections(
                result.SolidMesh,
                nearbyMaterialRayOrigin,
                probe.InwardDirection,
                exitDistance + 0.25d);
            Assert.True(
                nearbyMaterialCrossings.Length >= 2,
                $"BO line {hole.LineNumber} removed nearby tube stock. " +
                $"Crossings={FormatCrossings(nearbyMaterialCrossings)}");

            Vector3 holeCenterInWall = probe.AxisRayOrigin +
                probe.InwardDirection *
                (float)((entryDistance + exitDistance) * 0.5d);
            double holeWallDistance = Assert.Single(FindIntersections(
                result.SolidMesh,
                holeCenterInWall,
                Vector3.UnitX,
                probe.Radius + 1d));
            Assert.InRange(
                holeWallDistance,
                probe.Radius - 0.35d,
                probe.Radius + 0.35d);

            AssertTubeOverlayRingsPreserved(
                result.ContourOverlays,
                probe,
                probe.AxisRayOrigin.Y +
                    probe.InwardDirection.Y * (float)entryDistance,
                probe.AxisRayOrigin.Y +
                    probe.InwardDirection.Y * (float)exitDistance,
                hole.LineNumber);

            minimumExpectedRemovedVolume +=
                Math.PI * probe.Radius * probe.Radius *
                (exitDistance - entryDistance) * 0.65d;
        }

        Assert.Equal(part.Holes.Count * 2, result.ContourOverlays.Count);
        double removedVolume =
            stockReport.AbsoluteVolumeCubicMillimetres -
            solidReport.AbsoluteVolumeCubicMillimetres;
        Assert.True(
            removedVolume >= minimumExpectedRemovedVolume,
            $"The rectangular-tube solid removed only {removedVolume:R} mm^3; " +
            $"at least {minimumExpectedRemovedVolume:R} mm^3 was expected.");
    }

    [Theory]
    [Trait("FixtureSource", "Local")]
    [InlineData("0008-SE0004__DNA__U_MCP-200__L322p25.nc1")]
    [InlineData("0008-SE0008__DNA__I_S12X31-8__L943p7.nc1")]
    public void ScreenshotFixtures_FrontFaceHoles_AreOpenInSolidAndRetainBothOverlayRings(
        string fixtureName)
    {
        DstvPartModel part = DstvPartParser.Parse(TestPaths.Sample(fixtureName));

        Assert.NotEmpty(part.Holes);
        Assert.All(part.Holes, hole => Assert.Equal(DstvFace.Front, hole.Face));
        AssertPhysicalSideFaceThroughHoles(part);
    }

    [Theory]
    [Trait("FixtureSource", "Local")]
    [InlineData("Frame_34__DNA__L_L50-50-7-8__L4301p89.nc1")]
    [InlineData("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1")]
    public void AngleFixtures_FrontFaceBoRingsCorrespondToPhysicalThroughHoles(
        string fixtureName)
    {
        DstvPartModel part = DstvPartParser.Parse(TestPaths.Sample(fixtureName));

        Assert.Equal("L", part.Header.StCodeProfile);
        Assert.NotEmpty(part.Holes);
        Assert.All(part.Holes, hole => Assert.Equal(DstvFace.Front, hole.Face));
        AssertPhysicalSideFaceThroughHoles(part);
    }

    [Fact]
    public void GeneratedAngleBottomFaceRecovery_AppliesPhysicalOpeningAwayFromHeel()
    {
        DstvPartModel part = CreateGeneratedAngleBottomRecoveryPart();
        DstvHoleOperation hole = Assert.Single(part.Holes);
        GeometryBuildResult result = BuildValidatedSolid(part);
        Mesh stock = Assert.IsType<Mesh>(result.ProfileBoundarySourceMesh);

        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-PARTIAL");
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "VALIDATED-SOLID-RECOVERY-DETAIL" &&
                warning.Message.Contains("angle horizontal leg", StringComparison.Ordinal));
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");
        AssertAllBoOperationsApplied(part, result);
        Assert.Equal(2, result.ContourOverlays.Count);

        TubeWallProbe probe = CreateTubeWallProbe(part.Header, stock, hole);
        double[] stockAxisCrossings = FindIntersections(
            stock,
            probe.AxisRayOrigin,
            probe.InwardDirection,
            probe.AxisRayLength);
        Assert.Equal(2, stockAxisCrossings.Length);
        double entryDistance = stockAxisCrossings[0];
        double exitDistance = stockAxisCrossings[1];

        Assert.Empty(FindIntersections(
            result.SolidMesh,
            probe.AxisRayOrigin,
            probe.InwardDirection,
            exitDistance + 0.25d));
        Assert.True(
            FindIntersections(
                result.SolidMesh,
                probe.AxisRayOrigin + Vector3.UnitX * (probe.Radius + 2f),
                probe.InwardDirection,
                exitDistance + 0.25d).Length >= 2,
            "Bottom-face recovery removed nearby horizontal-leg material.");

        Vector3 holeCenterInWall = probe.AxisRayOrigin +
            probe.InwardDirection *
            (float)((entryDistance + exitDistance) * 0.5d);
        double holeWallDistance = Assert.Single(FindIntersections(
            result.SolidMesh,
            holeCenterInWall,
            Vector3.UnitX,
            probe.Radius + 1d));
        Assert.InRange(
            holeWallDistance,
            probe.Radius - 0.35d,
            probe.Radius + 0.35d);
        AssertTubeOverlayRingsPreserved(
            result.ContourOverlays,
            probe,
            probe.AxisRayOrigin.Y +
                probe.InwardDirection.Y * (float)entryDistance,
            probe.AxisRayOrigin.Y +
                probe.InwardDirection.Y * (float)exitDistance,
            hole.LineNumber);
    }

    private static void AssertPhysicalSideFaceThroughHoles(DstvPartModel part)
    {
        GeometryBuildResult result = BuildValidatedSolid(part);

        Mesh stock = Assert.IsType<Mesh>(result.ProfileBoundarySourceMesh);
        PrintableMeshTopologyReport stockReport =
            PrintableMeshTopologyValidator.Validate(stock);
        PrintableMeshTopologyReport solidReport =
            PrintableMeshTopologyValidator.Validate(result.SolidMesh);

        Assert.True(stockReport.IsPrintable, stockReport.ToDiagnosticText());
        Assert.True(solidReport.IsPrintable, solidReport.ToDiagnosticText());
        Assert.Equal(1, solidReport.ConnectedComponentCount);
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");

        AssertAllBoOperationsApplied(part, result);

        bool hasBlockedNonBoOperation = result.OperationAccounting.Any(operation =>
            !string.Equals(operation.SemanticKind, "BO", StringComparison.OrdinalIgnoreCase) &&
            operation.Status == OperationAccountingStatus.Blocked);
        if (hasBlockedNonBoOperation)
        {
            Assert.Contains(
                result.BuildWarnings,
                warning => warning.Code == "VALIDATED-SOLID-PREVIEW-PARTIAL");
        }

        Assert.Equal(part.Holes.Count * 2, result.ContourOverlays.Count);

        double minimumExpectedRemovedVolume = 0d;
        foreach (DstvHoleOperation hole in part.Holes)
        {
            Assert.True(
                hole.Face is DstvFace.Front or DstvFace.Behind,
                $"BO line {hole.LineNumber} is not on a supported side wall.");
            Assert.True(
                hole.Depth <= 0.05d,
                $"BO line {hole.LineNumber} is not an unambiguous through hole.");

            SideWallProbe probe = CreateSideWallProbe(part.Header, stock, hole);
            double[] stockAxisCrossings = FindIntersections(
                stock,
                probe.AxisRayOrigin,
                probe.InwardDirection,
                probe.AxisRayLength);
            Assert.True(
                stockAxisCrossings.Length >= 2,
                $"BO line {hole.LineNumber} did not begin on bounded stock. " +
                $"Crossings={FormatCrossings(stockAxisCrossings)}");

            double entryDistance = stockAxisCrossings[0];
            double exitDistance = stockAxisCrossings[1];
            Assert.True(
                exitDistance - entryDistance > 0.05d,
                $"BO line {hole.LineNumber} resolved a degenerate material wall.");

            // This ray passes through the BO center along the drilling direction. A
            // contour-only implementation still intersects the original entry/exit
            // triangles; a physical subtraction leaves no intersection in that wall.
            double[] solidAxisCrossings = FindIntersections(
                result.SolidMesh,
                probe.AxisRayOrigin,
                probe.InwardDirection,
                exitDistance + 0.25d);
            Assert.Empty(solidAxisCrossings);

            Vector3 nearbyMaterialRayOrigin = probe.AxisRayOrigin +
                Vector3.UnitY * (probe.Radius + 2f);
            double[] nearbyMaterialCrossings = FindIntersections(
                result.SolidMesh,
                nearbyMaterialRayOrigin,
                probe.InwardDirection,
                exitDistance + 0.25d);
            Assert.True(
                nearbyMaterialCrossings.Length >= 2,
                $"BO line {hole.LineNumber} removed nearby stock instead of only the hole footprint. " +
                $"Crossings={FormatCrossings(nearbyMaterialCrossings)}");

            Vector3 holeCenterInWall = probe.AxisRayOrigin +
                probe.InwardDirection *
                (float)((entryDistance + exitDistance) * 0.5d);
            double holeWallDistance = Assert.Single(FindIntersections(
                result.SolidMesh,
                holeCenterInWall,
                Vector3.UnitY,
                probe.Radius + 1d));
            Assert.InRange(
                holeWallDistance,
                probe.Radius - 0.35d,
                probe.Radius + 0.35d);

            AssertOverlayRingsPreserved(
                result.ContourOverlays,
                probe,
                probe.AxisRayOrigin.X +
                    probe.InwardDirection.X * (float)entryDistance,
                probe.AxisRayOrigin.X +
                    probe.InwardDirection.X * (float)exitDistance,
                hole.LineNumber);

            minimumExpectedRemovedVolume +=
                Math.PI * probe.Radius * probe.Radius *
                (exitDistance - entryDistance) * 0.65d;
        }

        double removedVolume =
            stockReport.AbsoluteVolumeCubicMillimetres -
            solidReport.AbsoluteVolumeCubicMillimetres;
        Assert.True(
            removedVolume >= minimumExpectedRemovedVolume,
            $"The solid removed only {removedVolume:R} mm^3; at least " +
            $"{minimumExpectedRemovedVolume:R} mm^3 is required for the " +
            "through-hole centerlines exercised by this regression.");
    }

    private static GeometryBuildResult BuildValidatedSolid(DstvPartModel part) =>
        DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 32,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });

    private static void AssertAllBoOperationsApplied(
        DstvPartModel part,
        GeometryBuildResult result)
    {
        OperationAccountingRecord[] boAccounting = result.OperationAccounting
            .Where(operation => string.Equals(
                operation.SemanticKind,
                "BO",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Equal(part.Holes.Count, boAccounting.Length);
        Assert.All(
            boAccounting,
            operation => Assert.Equal(
                OperationAccountingStatus.PreviewApplied,
                operation.Status));
    }

    private static void AssertTubeOverlayRingsPreserved(
        IReadOnlyList<Polyline3> overlays,
        TubeWallProbe probe,
        float expectedEntryPlane,
        float expectedExitPlane,
        int lineNumber)
    {
        Polyline3[] holeRings = overlays
            .Where(overlay =>
                overlay.Closed &&
                overlay.Points.Count >= 16 &&
                overlay.Points.All(point =>
                {
                    float dx = point.X - probe.CenterX;
                    float dz = point.Z - probe.CenterZ;
                    float radialDistance = MathF.Sqrt(dx * dx + dz * dz);
                    return Math.Abs(radialDistance - probe.Radius) <= 0.45f;
                }))
            .ToArray();

        Assert.True(
            holeRings.Length >= 2,
            $"BO line {lineNumber} lost a tube-wall entry or exit overlay ring.");
        float[] ringPlanes = holeRings
            .Select(ring => ring.Points.Average(point => point.Y))
            .ToArray();
        Assert.Contains(
            ringPlanes,
            plane => Math.Abs(plane - expectedEntryPlane) <= 0.35f);
        Assert.Contains(
            ringPlanes,
            plane => Math.Abs(plane - expectedExitPlane) <= 0.35f);
    }

    private static void AssertOverlayRingsPreserved(
        IReadOnlyList<Polyline3> overlays,
        SideWallProbe probe,
        float expectedEntryPlane,
        float expectedExitPlane,
        int lineNumber)
    {
        Polyline3[] holeRings = overlays
            .Where(overlay =>
                overlay.Closed &&
                overlay.Points.Count >= 16 &&
                overlay.Points.All(point =>
                {
                    float dy = point.Y - probe.CenterY;
                    float dz = point.Z - probe.CenterZ;
                    float radialDistance = MathF.Sqrt(dy * dy + dz * dz);
                    return Math.Abs(radialDistance - probe.Radius) <= 0.45f;
                }))
            .ToArray();

        Assert.True(
            holeRings.Length >= 2,
            $"BO line {lineNumber} lost an entry or exit overlay ring.");
        float[] ringPlanes = holeRings
            .Select(ring => ring.Points.Average(point => point.X))
            .ToArray();
        Assert.Contains(
            ringPlanes,
            plane => Math.Abs(plane - expectedEntryPlane) <= 0.35f);
        Assert.Contains(
            ringPlanes,
            plane => Math.Abs(plane - expectedExitPlane) <= 0.35f);
    }

    private static SideWallProbe CreateSideWallProbe(
        Headerizer header,
        Mesh stock,
        DstvHoleOperation hole)
    {
        float maximumX = stock.Vertices.Max(point => point.X);
        float minimumX = stock.Vertices.Min(point => point.X);
        float centerY = (float)hole.Y - header.NbProfileHeight * 0.5f;
        float centerZ = (float)hole.X - header.NbLength * 0.5f;
        return hole.Face switch
        {
            DstvFace.Front => new SideWallProbe(
                new Vector3(maximumX + 1f, centerY, centerZ),
                -Vector3.UnitX,
                maximumX - minimumX + 2f,
                centerY,
                centerZ,
                (float)hole.Diameter * 0.5f),
            DstvFace.Behind => new SideWallProbe(
                new Vector3(minimumX - 1f, centerY, centerZ),
                Vector3.UnitX,
                maximumX - minimumX + 2f,
                centerY,
                centerZ,
                (float)hole.Diameter * 0.5f),
            _ => throw new InvalidDataException(
                $"BO line {hole.LineNumber} is not a front/behind wall feature.")
        };
    }

    private static TubeWallProbe CreateTubeWallProbe(
        Headerizer header,
        Mesh stock,
        DstvHoleOperation hole)
    {
        float maximumY = stock.Vertices.Max(point => point.Y);
        float minimumY = stock.Vertices.Min(point => point.Y);
        float centerX = (float)hole.Y - header.NbFlangeWidth * 0.5f;
        float centerZ = (float)hole.X - header.NbLength * 0.5f;
        float rayLength = maximumY - minimumY + 2f;

        return hole.Face switch
        {
            DstvFace.Top => new TubeWallProbe(
                new Vector3(centerX, maximumY + 1f, centerZ),
                -Vector3.UnitY,
                rayLength,
                centerX,
                centerZ,
                (float)hole.Diameter * 0.5f),
            DstvFace.Bottom => new TubeWallProbe(
                new Vector3(centerX, minimumY - 1f, centerZ),
                Vector3.UnitY,
                rayLength,
                centerX,
                centerZ,
                (float)hole.Diameter * 0.5f),
            _ => throw new InvalidDataException(
                $"BO line {hole.LineNumber} is not a top/bottom tube-wall feature.")
        };
    }

    private static DstvPartModel CreateGeneratedChannelPart(
        DstvFace face = DstvFace.Front)
    {
        var header = new Headerizer
        {
            StCodeProfile = "U",
            NbLength = 322.25f,
            NbProfileHeight = 203.2f,
            NbFlangeWidth = 76.962f,
            NbWebThickness = 12.7f,
            NbFlangeThickness = 10.16f,
            NbRadius = 14.835f
        };

        DstvHoleOperation[] holes =
        [
            ThroughHole(31, face, 38.1d, 76.2d, 22d),
            ThroughHole(32, face, 38.1d, 127d, 22d)
        ];

        return new DstvPartModel
        {
            Header = header,
            Holes = holes.ToList(),
            OperationAccounting = holes
                .Select(hole => new OperationAccountingRecord(
                    $"BO-L{hole.LineNumber}",
                    [SourceSpan.AtLine(hole.LineNumber)],
                    "BO",
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted))
                .ToImmutableArray()
        };

        static DstvHoleOperation ThroughHole(
            int lineNumber,
            DstvFace face,
            double x,
            double y,
            double diameter) =>
            new()
            {
                LineNumber = lineNumber,
                Face = face,
                X = x,
                Y = y,
                Diameter = diameter,
                Depth = 0d
            };
    }

    private static DstvPartModel CreateGeneratedAngleBottomRecoveryPart()
    {
        var hole = new DstvHoleOperation
        {
            LineNumber = 31,
            Face = DstvFace.Bottom,
            X = 250d,
            // A source transverse coordinate of 15 mm maps to X=-15 mm on a
            // 60 mm leg, well clear of the heel at X=+22..+30 mm.
            Y = 15d,
            Diameter = 12d,
            Depth = 0d
        };
        var unsupportedInnerContour = new DstvContourBlock
        {
            Code = "IK",
            StartLine = 40,
            Points =
            [
                new DstvContourPoint { LineNumber = 41, Face = DstvFace.Front, X = 100d, Y = 20d },
                new DstvContourPoint { LineNumber = 42, Face = DstvFace.Front, X = 120d, Y = 20d },
                new DstvContourPoint { LineNumber = 43, Face = DstvFace.Front, X = 120d, Y = 40d },
                new DstvContourPoint { LineNumber = 44, Face = DstvFace.Front, X = 100d, Y = 40d },
                new DstvContourPoint { LineNumber = 45, Face = DstvFace.Front, X = 100d, Y = 20d }
            ]
        };

        return new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "L",
                NbLength = 500f,
                NbProfileHeight = 80f,
                NbFlangeWidth = 60f,
                NbWebThickness = 8f,
                NbFlangeThickness = 8f
            },
            Holes = [hole],
            InnerBorders = [unsupportedInnerContour],
            OperationAccounting =
            [
                new OperationAccountingRecord(
                    "BO-L31",
                    [SourceSpan.AtLine(31)],
                    "BO",
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted),
                new OperationAccountingRecord(
                    "IK-L40",
                    [SourceSpan.AtLine(40)],
                    "IK",
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted)
            ]
        };
    }

    private static DstvPartModel CreateMixedISectionPart()
    {
        var header = new Headerizer
        {
            StCodeProfile = "I",
            NbLength = 1_000f,
            NbProfileHeight = 300f,
            NbFlangeWidth = 200f,
            NbWebThickness = 12f,
            NbFlangeThickness = 20f,
            NbRadius = 12f
        };
        DstvHoleOperation[] holes =
        [
            new()
            {
                LineNumber = 31,
                Face = DstvFace.Front,
                X = 300d,
                Y = 150d,
                Diameter = 20d,
                Depth = 0d
            },
            new()
            {
                LineNumber = 34,
                Face = DstvFace.Front,
                X = 307d,
                Y = 150d,
                Diameter = 20d,
                Depth = 0d
            },
            new()
            {
                LineNumber = 32,
                Face = DstvFace.Front,
                X = 700d,
                Y = 150d,
                Diameter = 20d,
                Depth = 5d
            },
            new()
            {
                LineNumber = 33,
                Face = DstvFace.Front,
                X = 500d,
                Y = 150d,
                Diameter = 20d,
                Depth = -1d
            }
        ];
        var innerContour = new DstvContourBlock
        {
            Code = "IK",
            StartLine = 40,
            Points =
            [
                new DstvContourPoint { LineNumber = 41, Face = DstvFace.Front, X = 450d, Y = 135d },
                new DstvContourPoint { LineNumber = 42, Face = DstvFace.Front, X = 550d, Y = 135d },
                new DstvContourPoint { LineNumber = 43, Face = DstvFace.Front, X = 550d, Y = 165d },
                new DstvContourPoint { LineNumber = 44, Face = DstvFace.Front, X = 450d, Y = 165d },
                new DstvContourPoint { LineNumber = 45, Face = DstvFace.Front, X = 450d, Y = 135d }
            ]
        };
        OperationAccountingRecord[] accounting = holes
            .Select(hole => new OperationAccountingRecord(
                $"BO-L{hole.LineNumber}",
                [SourceSpan.AtLine(hole.LineNumber)],
                "BO",
                geometryResultIds: null,
                OperationAccountingStatus.Unaccounted))
            .Concat(innerContour.Points.Select(point => new OperationAccountingRecord(
                $"IK-L{point.LineNumber}",
                [SourceSpan.AtLine(point.LineNumber)],
                "IK",
                geometryResultIds: null,
                OperationAccountingStatus.Unaccounted)))
            .ToArray();

        return new DstvPartModel
        {
            Header = header,
            Holes = holes.ToList(),
            InnerBorders = [innerContour],
            OperationAccounting = accounting.ToImmutableArray()
        };
    }

    private static DstvPartModel CreateGeneratedRectangularTubePart()
    {
        var header = new Headerizer
        {
            StCodeProfile = "M",
            NbLength = 1_200f,
            NbProfileHeight = 152.4f,
            NbFlangeWidth = 152.4f,
            NbFlangeThickness = 9.525f,
            NbWebThickness = 9.525f
        };
        DstvHoleOperation[] holes =
        [
            ThroughHole(41, DstvFace.Top, 350d, 76.2d, 26d),
            ThroughHole(42, DstvFace.Bottom, 850d, 76.2d, 22d)
        ];

        return new DstvPartModel
        {
            Header = header,
            Holes = holes.ToList(),
            OperationAccounting = holes
                .Select(hole => new OperationAccountingRecord(
                    $"BO-L{hole.LineNumber}",
                    [SourceSpan.AtLine(hole.LineNumber)],
                    "BO",
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted))
                .ToImmutableArray()
        };

        static DstvHoleOperation ThroughHole(
            int lineNumber,
            DstvFace face,
            double x,
            double y,
            double diameter) =>
            new()
            {
                LineNumber = lineNumber,
                Face = face,
                X = x,
                Y = y,
                Diameter = diameter,
                Depth = 0d
            };
    }

    private static double[] FindIntersections(
        Mesh mesh,
        Vector3 origin,
        Vector3 direction,
        double maximumDistance)
    {
        direction = Vector3.Normalize(direction);
        var distances = new List<double>();
        IReadOnlyList<int> indices = mesh.Triangles.Count > 0
            ? mesh.Triangles
            : mesh.Indices;
        for (int offset = 0; offset + 2 < indices.Count; offset += 3)
        {
            Vector3 a = mesh.Vertices[indices[offset]];
            Vector3 b = mesh.Vertices[indices[offset + 1]];
            Vector3 c = mesh.Vertices[indices[offset + 2]];
            Vector3 edge1 = b - a;
            Vector3 edge2 = c - a;
            Vector3 determinantVector = Vector3.Cross(direction, edge2);
            double determinant = Vector3.Dot(edge1, determinantVector);
            if (Math.Abs(determinant) <= 1e-9d)
            {
                continue;
            }

            double inverse = 1d / determinant;
            Vector3 fromA = origin - a;
            double u = Vector3.Dot(fromA, determinantVector) * inverse;
            if (u < -1e-6d || u > 1d + 1e-6d)
            {
                continue;
            }

            Vector3 q = Vector3.Cross(fromA, edge1);
            double v = Vector3.Dot(direction, q) * inverse;
            if (v < -1e-6d || u + v > 1d + 1e-6d)
            {
                continue;
            }

            double distance = Vector3.Dot(edge2, q) * inverse;
            if (distance <= 1e-5d || distance > maximumDistance + 1e-5d)
            {
                continue;
            }

            if (distances.All(existing => Math.Abs(existing - distance) > 1e-3d))
            {
                distances.Add(distance);
            }
        }

        return distances.Order().ToArray();
    }

    private static string FormatCrossings(IEnumerable<double> crossings) =>
        string.Join(", ", crossings.Select(value => value.ToString("R")));

    private sealed record SideWallProbe(
        Vector3 AxisRayOrigin,
        Vector3 InwardDirection,
        double AxisRayLength,
        float CenterY,
        float CenterZ,
        float Radius);

    private sealed record TubeWallProbe(
        Vector3 AxisRayOrigin,
        Vector3 InwardDirection,
        double AxisRayLength,
        float CenterX,
        float CenterZ,
        float Radius);
}
