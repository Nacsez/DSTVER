using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
using System.Numerics;
using System.Reflection;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class GeometryTests
{
    [Fact]
    public void ValidatedDisplayGeometry_HasExplicitCacheInvalidationVersion()
    {
        Assert.Equal(
            "validated-solid-preview-2026.07.25.2",
            DstvGeometryBuilder.AlgorithmVersion);
    }

    [Fact]
    public void Build_ForBProfile_ReturnsMeshAndStableWarnings()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("Sample1__D1__B_PL16X348__L503p16.nc1"));
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        Assert.NotNull(result.SolidMesh);
        Assert.True(result.SolidMesh.Triangles.Count > 0);
        Assert.Equal(part.Warnings.Count, result.BuildWarnings.Count);
    }

    [Fact]
    public void Build_ForBProfile_AppliesAkWeldPrepBevelFromSecondaryPair()
    {
        var beveledPart = DstvPartParser.Parse(TestPaths.Sample("BasePlate__DNA__B_FB254-0-12-7__L762.nc1"));
        var flatPart = DstvPartParser.Parse(TestPaths.Sample("BasePlate__DNA__B_FB254-0-12-7__L762.nc1"));

        DstvContourBlock flatOuter = Assert.Single(flatPart.OuterBorders);
        List<DstvContourPoint> flattenedPoints = flatOuter.Points
            .Select(point => new DstvContourPoint
            {
                Face = point.Face,
                X = point.X,
                Y = point.Y,
                Radius = point.Radius,
                Bevel = 0.0,
                BevelPrimaryAngleDeg = 0.0,
                BevelPrimaryDepth = 0.0,
                BevelSecondaryAngleDeg = 0.0,
                BevelSecondaryDepth = 0.0,
                LineNumber = point.LineNumber,
                ExtraValues = new List<double>(point.ExtraValues)
            })
            .ToList();
        flatOuter.Points.Clear();
        flatOuter.Points.AddRange(flattenedPoints);

        var options = new GeometryBuildOptions { ArcSegments = 24 };
        GeometryBuildResult beveledResult = DstvGeometryBuilder.Build(beveledPart, options);
        GeometryBuildResult flatResult = DstvGeometryBuilder.Build(flatPart, options);

        Assert.DoesNotContain(
            beveledResult.BuildWarnings,
            warning => warning.Message.Contains("parsed but currently visualized as straight segments", StringComparison.OrdinalIgnoreCase));

        static float SpanX(IEnumerable<Vector3> vertices) => vertices.Max(v => v.X) - vertices.Min(v => v.X);

        List<Vector3> beveledVertices = beveledResult.SolidMesh.Vertices;
        float beveledTopZ = beveledVertices.Max(v => v.Z);
        float beveledBottomZ = beveledVertices.Min(v => v.Z);
        float beveledTopSpanX = SpanX(beveledVertices.Where(v => Math.Abs(v.Z - beveledTopZ) <= 1e-3f));
        float beveledBottomSpanX = SpanX(beveledVertices.Where(v => Math.Abs(v.Z - beveledBottomZ) <= 1e-3f));
        Assert.True(
            Math.Abs(beveledTopSpanX - beveledBottomSpanX) > 0.5f,
            $"Expected bevel-driven top/bottom X-span difference (top={beveledTopSpanX:F2}, bottom={beveledBottomSpanX:F2}).");

        List<Vector3> flatVertices = flatResult.SolidMesh.Vertices;
        float flatTopZ = flatVertices.Max(v => v.Z);
        float flatBottomZ = flatVertices.Min(v => v.Z);
        float flatTopSpanX = SpanX(flatVertices.Where(v => Math.Abs(v.Z - flatTopZ) <= 1e-3f));
        float flatBottomSpanX = SpanX(flatVertices.Where(v => Math.Abs(v.Z - flatBottomZ) <= 1e-3f));
        Assert.InRange(Math.Abs(flatTopSpanX - flatBottomSpanX), 0f, 0.05f);
        Assert.True(
            Math.Abs(beveledBottomSpanX - flatBottomSpanX) > 0.5f,
            $"Expected beveled bottom contour span to diverge from flat baseline (beveled={beveledBottomSpanX:F2}, flat={flatBottomSpanX:F2}).");
    }

    [Fact]
    public void Build_ForBProfile_ComplexBevelContour_KeepsReasonableTopBottomPairing()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("1__Dp39__B_PL1__L478p47.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        Assert.True(result.SolidMesh.Triangles.Count > 0);
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Message.Contains("invalid contour pairing", StringComparison.OrdinalIgnoreCase));

        float maxCrossPlanePlanar = ComputeMaxCrossPlanePlanarEdgeDelta(result.SolidMesh);
        Assert.InRange(maxCrossPlanePlanar, 0f, 40f);
    }

    [Fact]
    public void Build_ForBProfile_CircularBevelContour_AvoidsCrossLinkedSurfaceEdges()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("1-EM1__D1__B_PL1-2X18__L457p2.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        Assert.True(result.SolidMesh.Triangles.Count > 0);
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Message.Contains("invalid contour pairing", StringComparison.OrdinalIgnoreCase));

        float maxCrossPlanePlanar = ComputeMaxCrossPlanePlanarEdgeDelta(result.SolidMesh);
        Assert.InRange(maxCrossPlanePlanar, 0f, 35f);
    }

    [Fact]
    public void Build_ForBProfile_TopPlateBevels_DoNotWarpBottomContour()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        Assert.True(result.SolidMesh.Triangles.Count > 0);
        float maxCrossPlanePlanar = ComputeMaxCrossPlanePlanarEdgeDelta(result.SolidMesh);
        Assert.InRange(maxCrossPlanePlanar, 0f, 35f);
    }

    [Fact]
    public void Build_ForBProfile_TopPlateCountersink_SuppressesBlindHoleFallbackWarning()
    {
        var countersinkPart = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));
        var cylindricalPart = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));

        List<DstvHoleOperation> flattenedHoles = cylindricalPart.Holes
            .Select(hole => new DstvHoleOperation
            {
                LineNumber = hole.LineNumber,
                Face = hole.Face,
                X = hole.X,
                Y = hole.Y,
                Diameter = hole.Diameter,
                Depth = hole.Depth,
                SlotLength = hole.SlotLength,
                SlotWidth = hole.SlotWidth,
                Angle = hole.Angle,
                IsCountersink = false,
                CountersinkAngleDeg = null
            })
            .ToList();
        cylindricalPart.Holes.Clear();
        cylindricalPart.Holes.AddRange(flattenedHoles);

        var options = new GeometryBuildOptions { ArcSegments = 36 };
        GeometryBuildResult countersinkResult = DstvGeometryBuilder.Build(countersinkPart, options);
        GeometryBuildResult cylindricalResult = DstvGeometryBuilder.Build(cylindricalPart, options);

        Assert.True(countersinkResult.SolidMesh.Triangles.Count > 0);
        Assert.True(cylindricalResult.SolidMesh.Triangles.Count > 0);
        Assert.DoesNotContain(
            countersinkResult.BuildWarnings,
            warning => warning.Code == "BO" &&
                       warning.LineNumber == 54 &&
                       warning.Message.Contains("Blind holes are rendered with directional BO cuts", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            cylindricalResult.BuildWarnings,
            warning => warning.Code == "BO" &&
                       warning.LineNumber == 54 &&
                       warning.Message.Contains("Blind holes are rendered with directional BO cuts", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_ForBProfile_TopPlateCountersink_ContourOverlaysIncludeShoulderPlane()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });

        DstvHoleOperation countersink = Assert.Single(part.Holes, h => h.IsCountersink);
        DstvHoleOperation coreHole = Assert.Single(part.Holes, h =>
            !h.IsCountersink &&
            h.Face == countersink.Face &&
            Math.Abs(h.X - countersink.X) <= 0.01 &&
            Math.Abs(h.Y - countersink.Y) <= 0.01);

        List<Vector3> points = result.ContourOverlays.SelectMany(overlay => overlay.Points).ToList();
        Assert.NotEmpty(points);

        float halfLength = part.Header.NbLength * 0.5f;
        float halfHeight = part.Header.NbProfileHeight * 0.5f;
        float centerX = (float)countersink.X - halfLength;
        float centerY = (float)countersink.Y - halfHeight;
        float entryRadius = (float)countersink.Diameter * 0.5f;
        float shoulderRadius = (float)coreHole.Diameter * 0.5f;
        float entryPlane = (float)countersink.Depth;

        List<Vector3> entryRingPoints = points
            .Where(point =>
            {
                if (Math.Abs(point.Z - entryPlane) > 1.1f)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dy = point.Y - centerY;
                float radial = MathF.Sqrt(dx * dx + dy * dy);
                return Math.Abs(radial - entryRadius) <= 2.6f;
            })
            .ToList();

        List<Vector3> shoulderRingPoints = points
            .Where(point =>
            {
                if (Math.Abs(point.Z) > 1.1f)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dy = point.Y - centerY;
                float radial = MathF.Sqrt(dx * dx + dy * dy);
                return Math.Abs(radial - shoulderRadius) <= 2.6f;
            })
            .ToList();
        List<Vector3> falseCoreEntryRingPoints = points
            .Where(point =>
            {
                if (Math.Abs(point.Z - entryPlane) > 1.1f)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dy = point.Y - centerY;
                float radial = MathF.Sqrt(dx * dx + dy * dy);
                return Math.Abs(radial - shoulderRadius) <= 1.5f;
            })
            .ToList();

        Assert.True(entryRingPoints.Count >= 16, $"Missing entry-plane countersink contour samples (count={entryRingPoints.Count}).");
        Assert.True(shoulderRingPoints.Count >= 16, $"Missing shoulder-plane countersink contour samples (count={shoulderRingPoints.Count}).");
        Assert.Empty(falseCoreEntryRingPoints);
    }

    [Fact]
    public void Build_ForBProfile_RejectedCountersinkStage_RetainsIntegratedCoreEntryOverlay()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "B",
                NbLength = 200f,
                NbProfileHeight = 100f,
                NbWebThickness = 10f
            },
            Holes =
            [
                new DstvHoleOperation
                {
                    LineNumber = 201,
                    Face = DstvFace.Front,
                    X = 7.5,
                    Y = 50,
                    Diameter = 20,
                    Depth = 3,
                    IsCountersink = true,
                    CountersinkAngleDeg = 90
                },
                new DstvHoleOperation
                {
                    LineNumber = 202,
                    Face = DstvFace.Front,
                    X = 7.5,
                    Y = 50,
                    Diameter = 14,
                    Depth = 0
                }
            ]
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 32 });

        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Message.Contains(
                "Coaxial countersink/core stages were not integrated",
                StringComparison.Ordinal));
        float centerX = 7.5f - part.Header.NbLength * 0.5f;
        float centerY = 50f - part.Header.NbProfileHeight * 0.5f;
        List<Vector3> coreEntryPoints = result.ContourOverlays
            .SelectMany(overlay => overlay.Points)
            .Where(point =>
            {
                if (Math.Abs(point.Z - 5f) > 0.75f)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dy = point.Y - centerY;
                return Math.Abs(MathF.Sqrt(dx * dx + dy * dy) - 7f) <= 0.8f;
            })
            .ToList();

        Assert.True(
            coreEntryPoints.Count >= 16,
            $"The physically integrated through core lost its entry overlay (count={coreEntryPoints.Count}).");
    }

    [Fact]
    public void Build_ForBProfile_TopPlateCountersink_AddsConicalWallSurfaceAtAppArcSegments()
    {
        var countersinkPart = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));
        var cylindricalPart = DstvPartParser.Parse(TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));

        List<DstvHoleOperation> flattenedHoles = cylindricalPart.Holes
            .Select(hole => new DstvHoleOperation
            {
                LineNumber = hole.LineNumber,
                Face = hole.Face,
                X = hole.X,
                Y = hole.Y,
                Diameter = hole.Diameter,
                Depth = hole.Depth,
                SlotLength = hole.SlotLength,
                SlotWidth = hole.SlotWidth,
                Angle = hole.Angle,
                IsCountersink = false,
                CountersinkAngleDeg = null
            })
            .ToList();
        cylindricalPart.Holes.Clear();
        cylindricalPart.Holes.AddRange(flattenedHoles);

        GeometryBuildResult countersinkResult = DstvGeometryBuilder.Build(countersinkPart, new GeometryBuildOptions { ArcSegments = 24 });
        GeometryBuildResult cylindricalResult = DstvGeometryBuilder.Build(cylindricalPart, new GeometryBuildOptions { ArcSegments = 24 });

        DstvHoleOperation countersink = Assert.Single(countersinkPart.Holes, h => h.IsCountersink);
        DstvHoleOperation coreHole = Assert.Single(countersinkPart.Holes, h =>
            !h.IsCountersink &&
            h.Face == countersink.Face &&
            Math.Abs(h.X - countersink.X) <= 0.01 &&
            Math.Abs(h.Y - countersink.Y) <= 0.01);

        float halfLength = countersinkPart.Header.NbLength * 0.5f;
        float halfHeight = countersinkPart.Header.NbProfileHeight * 0.5f;
        float centerX = (float)countersink.X - halfLength;
        float centerY = (float)countersink.Y - halfHeight;
        float midPlaneZ = (float)countersink.Depth * 0.5f;
        float conicalMidRadius = ((float)countersink.Diameter * 0.5f + (float)coreHole.Diameter * 0.5f) * 0.5f;
        float cylindricalRadius = (float)countersink.Diameter * 0.5f;

        int conicalMidBand = CountTrianglesNearZRadialBand(
            countersinkResult.SolidMesh,
            midPlaneZ,
            1.3f,
            centerX,
            centerY,
            conicalMidRadius,
            2.1f);
        int cylindricalMidBand = CountTrianglesNearZRadialBand(
            cylindricalResult.SolidMesh,
            midPlaneZ,
            1.3f,
            centerX,
            centerY,
            conicalMidRadius,
            2.1f);
        int conicalOuterBand = CountTrianglesNearZRadialBand(
            countersinkResult.SolidMesh,
            midPlaneZ,
            1.3f,
            centerX,
            centerY,
            cylindricalRadius,
            1.8f);
        int cylindricalOuterBand = CountTrianglesNearZRadialBand(
            cylindricalResult.SolidMesh,
            midPlaneZ,
            1.3f,
            centerX,
            centerY,
            cylindricalRadius,
            1.8f);

        Assert.True(
            conicalMidBand >= 12,
            $"Expected conical wall triangles near the countersink mid-depth radius (count={conicalMidBand}).");
        Assert.True(
            conicalMidBand > cylindricalMidBand + 6,
            $"Countersink wall should populate the conical mid-depth band more than a cylindrical cut (conical={conicalMidBand}, cylindrical={cylindricalMidBand}).");
        Assert.True(
            conicalOuterBand < cylindricalOuterBand,
            $"Countersink wall should taper inward before mid-depth (conicalOuter={conicalOuterBand}, cylindricalOuter={cylindricalOuterBand}).");
    }

    [Fact]
    public void Build_ForBProfile_TopPlateCountersink_RemovesStaleEntryAnnulusFromSolidSurface()
    {
        var part = DstvPartParser.Parse(
            TestPaths.Sample("TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 36 });

        DstvHoleOperation countersink = Assert.Single(
            part.Holes,
            hole => hole.IsCountersink);
        DstvHoleOperation core = Assert.Single(
            part.Holes,
            hole =>
                !hole.IsCountersink &&
                hole.Face == countersink.Face &&
                Math.Abs(hole.X - countersink.X) <= 0.01 &&
                Math.Abs(hole.Y - countersink.Y) <= 0.01);

        float centerX = (float)countersink.X - part.Header.NbLength * 0.5f;
        float centerY = (float)countersink.Y - part.Header.NbProfileHeight * 0.5f;
        float probeRadius =
            ((float)countersink.Diameter + (float)core.Diameter) * 0.25f;
        float entryPlane = (float)ResolveTestPlateThickness(part.Header) * 0.5f;
        List<Vector2> annulusProbes = Enumerable
            .Range(0, 16)
            .Select(index =>
            {
                float angle = index * MathF.Tau / 16f;
                return new Vector2(
                    centerX + MathF.Cos(angle) * probeRadius,
                    centerY + MathF.Sin(angle) * probeRadius);
            })
            .ToList();

        int coveredProbeCount = CountCoveredCoplanarProbes(
            result.SolidMesh,
            entryPlane,
            annulusProbes);

        Assert.Equal(0, coveredProbeCount);
        Assert.All(
            new[] { countersink.LineNumber, core.LineNumber },
            line => Assert.Contains(
                result.OperationAccounting,
                operation =>
                    operation.Status == OperationAccountingStatus.PreviewApplied &&
                    operation.SourceSpans.Any(span =>
                        span.StartLine <= line &&
                        span.EndLine >= line)));
    }

    [Theory]
    [InlineData(DstvFace.Front)]
    [InlineData(DstvFace.Behind)]
    public void Build_ForBProfile_CoaxialCountersinkAndThroughCore_IsOneClosedStagedSurface(
        DstvFace entryFace)
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "B",
                NbLength = 200f,
                NbProfileHeight = 100f,
                NbWebThickness = 10f
            },
            Holes =
            [
                new DstvHoleOperation
                {
                    LineNumber = 101,
                    Face = entryFace,
                    X = 100,
                    Y = 50,
                    Diameter = 20,
                    Depth = 3,
                    IsCountersink = true,
                    CountersinkAngleDeg = 90
                },
                new DstvHoleOperation
                {
                    LineNumber = 102,
                    Face = entryFace,
                    X = 100,
                    Y = 50,
                    Diameter = 14,
                    Depth = 0
                }
            ]
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions { ArcSegments = 32 });
        PrintableMeshTopologyReport topology =
            PrintableMeshTopologyValidator.Validate(result.SolidMesh);

        Assert.True(topology.PassesClosedManifoldGate, topology.ToDiagnosticText());
        Assert.Equal(0, topology.BoundaryEdgeCount);
        Assert.Equal(0, topology.NonManifoldEdgeCount);
        Assert.Equal(0, topology.WindingConflictCount);

        float entryPlane = entryFace == DstvFace.Front ? 5f : -5f;
        int coveredProbeCount = CountCoveredCoplanarProbes(
            result.SolidMesh,
            entryPlane,
            [new Vector2(8.5f, 0f)]);
        Assert.Equal(0, coveredProbeCount);
    }

    [Fact]
    public void Build_CountersinkRadiusInterpolation_UsesDepthTaperForConicalCuts()
    {
        MethodInfo? radiusAtDepthMethod = typeof(DstvGeometryBuilder).GetMethod(
            "ResolveHoleRadiusAtDepth",
            BindingFlags.NonPublic | BindingFlags.Static);
        Type? descriptorType = typeof(DstvGeometryBuilder).GetNestedType("HoleCutDescriptor", BindingFlags.NonPublic);
        Type? coordinateModeType = typeof(DstvGeometryBuilder).GetNestedType("HoleCoordinateMode", BindingFlags.NonPublic);
        Type? axisType = typeof(DstvGeometryBuilder).GetNestedType("HoleAxis", BindingFlags.NonPublic);

        Assert.NotNull(radiusAtDepthMethod);
        Assert.NotNull(descriptorType);
        Assert.NotNull(coordinateModeType);
        Assert.NotNull(axisType);

        object coordinateMode = Enum.Parse(coordinateModeType!, "BProfile");
        object axis = Enum.Parse(axisType!, "Z");
        var countersinkHole = new DstvHoleOperation
        {
            Face = DstvFace.Front,
            Diameter = 114.30,
            Depth = 6.35,
            IsCountersink = true,
            CountersinkAngleDeg = 90.0
        };

        object conicalDescriptor = Activator.CreateInstance(
            descriptorType!,
            countersinkHole,
            coordinateMode,
            axis,
            1,
            0f,
            0f,
            57.15f,
            false,
            0f,
            57.15f,
            0f,
            6.35f,
            6.35f,
            true,
            50.80f)!;

        float entryRadius = (float)radiusAtDepthMethod!.Invoke(null, new[] { conicalDescriptor, (object)0f })!;
        float midRadius = (float)radiusAtDepthMethod.Invoke(null, new[] { conicalDescriptor, (object)3.175f })!;
        float exitRadius = (float)radiusAtDepthMethod.Invoke(null, new[] { conicalDescriptor, (object)6.35f })!;

        Assert.InRange(Math.Abs(entryRadius - 57.15f), 0f, 1e-3f);
        Assert.InRange(Math.Abs(midRadius - 53.975f), 0f, 1e-3f);
        Assert.InRange(Math.Abs(exitRadius - 50.80f), 0f, 1e-3f);

        object cylindricalDescriptor = Activator.CreateInstance(
            descriptorType,
            countersinkHole,
            coordinateMode,
            axis,
            1,
            0f,
            0f,
            57.15f,
            false,
            0f,
            57.15f,
            0f,
            6.35f,
            6.35f,
            false,
            57.15f)!;

        float cylindricalMidRadius = (float)radiusAtDepthMethod.Invoke(null, new[] { cylindricalDescriptor, (object)3.175f })!;
        Assert.InRange(Math.Abs(cylindricalMidRadius - 57.15f), 0f, 1e-3f);
        Assert.True(midRadius < cylindricalMidRadius - 1f);
    }

    [Fact]
    public void Build_ForNonBProfile_AddsFallbackWarningAndReturnsMesh()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1"));
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        Assert.NotNull(result.SolidMesh);
        Assert.True(result.SolidMesh.Triangles.Count > 0);
        Assert.Equal(part.Warnings.Count + 1, result.BuildWarnings.Count);
    }

    [Theory]
    [InlineData(DstvFace.Front)]
    [InlineData(DstvFace.Top)]
    [InlineData(DstvFace.Bottom)]
    [InlineData(DstvFace.Behind)]
    public void Build_ForNonBProfile_AppliesDirectionalHoleForEachFace(DstvFace face)
    {
        const string sample = "Frame_3__DNA__I_UC206-4-204-12-5__L3500.nc1";

        var basePart = DstvPartParser.Parse(TestPaths.Sample(sample));
        basePart.Holes.Clear();

        var cutPart = DstvPartParser.Parse(TestPaths.Sample(sample));
        cutPart.Holes.Clear();
        cutPart.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 1,
            Face = face,
            X = 1750.0,
            Y = 100.0,
            Diameter = 1400.0,
            Depth = 50.0
        });

        var options = new GeometryBuildOptions { ArcSegments = 48 };
        var baseResult = DstvGeometryBuilder.Build(basePart, options);
        var cutResult = DstvGeometryBuilder.Build(cutPart, options);
        Assert.True(cutResult.SolidMesh.Triangles.Count > 0);
        Assert.NotEqual(baseResult.SolidMesh.Triangles.Count, cutResult.SolidMesh.Triangles.Count);
    }

    [Theory]
    [InlineData(DstvFace.Top)]
    [InlineData(DstvFace.Bottom)]
    public void Build_ForBProfile_AppliesDirectionalEdgeHoles(DstvFace face)
    {
        const string sample = "Sample1__D1__B_PL16X348__L503p16.nc1";

        var basePart = DstvPartParser.Parse(TestPaths.Sample(sample));
        basePart.Holes.Clear();

        var cutPart = DstvPartParser.Parse(TestPaths.Sample(sample));
        cutPart.Holes.Clear();
        cutPart.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 1,
            Face = face,
            X = 188.0,
            Y = 8.0,
            Diameter = 180.0
        });

        var options = new GeometryBuildOptions { ArcSegments = 24 };
        var baseResult = DstvGeometryBuilder.Build(basePart, options);
        var cutResult = DstvGeometryBuilder.Build(cutPart, options);

        Assert.True(cutResult.SolidMesh.Triangles.Count > 0);
        Assert.NotEqual(baseResult.SolidMesh.Triangles.Count, cutResult.SolidMesh.Triangles.Count);
        Assert.DoesNotContain(
            cutResult.BuildWarnings,
            warning => warning.Message.Contains("face mapping is unsupported", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_ForNonBProfile_ParsesAndAppliesSampleTopBottomHoles()
    {
        const string sample = "3__D1__I_HEB400__L2000.nc1";

        var partWithHoles = DstvPartParser.Parse(TestPaths.Sample(sample));
        Assert.Contains(partWithHoles.Holes, hole => hole.Face == DstvFace.Top);
        Assert.Contains(partWithHoles.Holes, hole => hole.Face == DstvFace.Bottom);

        var partWithoutHoles = DstvPartParser.Parse(TestPaths.Sample(sample));
        partWithoutHoles.Holes.Clear();

        var options = new GeometryBuildOptions { ArcSegments = 48 };
        var baseResult = DstvGeometryBuilder.Build(partWithoutHoles, options);
        var cutResult = DstvGeometryBuilder.Build(partWithHoles, options);

        Assert.True(cutResult.SolidMesh.Triangles.Count > 0);
        Assert.NotEqual(baseResult.SolidMesh.Triangles.Count, cutResult.SolidMesh.Triangles.Count);
        Assert.DoesNotContain(
            cutResult.BuildWarnings,
            warning => warning.Message.Contains("face mapping is unsupported", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_SiMarking_RendersStrokeTextInMappedPlane()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-PL0001__DNA__B_196-451x12-7-PL__L282p824.nc1"));
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });
        var siMarking = Assert.Single(part.Markings);

        Assert.True(result.MarkingOverlays.Count > 1);
        Assert.All(result.MarkingOverlays, overlay => Assert.Equal(2, overlay.Points.Count));
        Assert.All(
            result.MarkingOverlays,
            overlay => Assert.Equal(
                PolylineDisplayLayer.TextMarking,
                overlay.DisplayLayer));

        List<System.Numerics.Vector3> points = result.MarkingOverlays
            .SelectMany(overlay => overlay.Points)
            .ToList();

        Assert.NotEmpty(points);

        float length = part.Header.NbLength > 0 ? part.Header.NbLength : 1f;
        float height = part.Header.NbProfileHeight > 0 ? part.Header.NbProfileHeight : 1f;
        float thickness = part.Header.NbWebThickness > 0
            ? part.Header.NbWebThickness
            : part.Header.NbFlangeThickness > 0
                ? part.Header.NbFlangeThickness
                : part.Header.NbFlangeWidth > 0
                    ? part.Header.NbFlangeWidth
                    : 1f;

        float expectedMinX = (float)siMarking.X - length * 0.5f;
        float expectedMinY = (float)siMarking.Y - height * 0.5f;
        float expectedMaxY = expectedMinY + (float)Math.Abs(siMarking.LetterHeight);
        float expectedZ = thickness * 0.5f + 0.2f;

        float minX = points.Min(point => point.X);
        float minY = points.Min(point => point.Y);
        float maxY = points.Max(point => point.Y);
        Assert.InRange(Math.Abs(minX - expectedMinX), 0f, 0.15f);
        Assert.InRange(Math.Abs(minY - expectedMinY), 0f, 0.15f);
        Assert.InRange(Math.Abs(maxY - expectedMaxY), 0f, 0.15f);

        List<float> zValues = points.Select(point => point.Z).ToList();
        float minZ = zValues.Min();
        float maxZ = zValues.Max();
        Assert.InRange(maxZ - minZ, 0f, 1e-3f);
        Assert.InRange(Math.Abs(minZ - expectedZ), 0f, 0.05f);
    }

    [Fact]
    public void Build_KoContourMarking_RendersClosedOverlayOnLegacyProfile()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("2-C2__D2__M_HSS6X6X1-2__L2787p65.nc1"));
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        List<Polyline3> contourMarks = result.MarkingOverlays
            .Where(overlay => overlay.Closed)
            .ToList();

        Assert.True(contourMarks.Count >= 1);
        Assert.All(contourMarks, overlay => Assert.True(overlay.Points.Count >= 4));
        Assert.Contains(result.MarkingOverlays, overlay => !overlay.Closed && overlay.Points.Count == 2);

        List<Vector3> points = contourMarks
            .SelectMany(overlay => overlay.Points)
            .ToList();
        float xSpan = points.Max(point => point.X) - points.Min(point => point.X);
        Assert.InRange(xSpan, 0f, 0.4f);
    }

    [Fact]
    public void Build_FrontKoContourMarking_UsesSamePositiveFaceYBasisAsHoleMapping()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("5-C2__D5__M_HSS6X6X3-8__L3381p38.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });

        Polyline3 rectangle = Assert.Single(
            result.MarkingOverlays,
            overlay => overlay.Closed && overlay.Points.Count >= 4);
        float minimumY = rectangle.Points.Min(point => point.Y);
        float maximumY = rectangle.Points.Max(point => point.Y);
        float xSpan = rectangle.Points.Max(point => point.X) - rectangle.Points.Min(point => point.X);

        Assert.InRange(Math.Abs(minimumY - (-76.2f)), 0f, 0.05f);
        Assert.InRange(Math.Abs(maximumY - 76.2f), 0f, 0.05f);
        Assert.InRange(xSpan, 0f, 0.01f);
    }

    [Fact]
    public void Build_PlaneScopedMarkings_RenderOnReferencedPlaneForBProfile()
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
            var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

            Polyline3 contour = Assert.Single(result.MarkingOverlays, overlay => overlay.Closed);
            Assert.True(contour.Points.Count >= 4);

            float minZ = contour.Points.Min(point => point.Z);
            float maxZ = contour.Points.Max(point => point.Z);
            float expectedZ = 19.05f * 0.5f + 0.2f;

            Assert.InRange(maxZ - minZ, 0f, 1e-3f);
            Assert.InRange(Math.Abs(minZ - expectedZ), 0f, 0.05f);
            Assert.Contains(result.MarkingOverlays, overlay => !overlay.Closed && overlay.Points.Count == 2);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void Build_SlotRing_UsesOverallMajorAndMinorDimensions()
    {
        MethodInfo? buildSlotRing = typeof(DstvGeometryBuilder).GetMethod("BuildSlotRing", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(buildSlotRing);

        var explicitWidth = (List<Vector2>)buildSlotRing!.Invoke(null, new object[] { 0f, 0f, 24f, 100f, 60f, 0f, 48 })!;
        float explicitMajor = explicitWidth.Max(p => p.X) - explicitWidth.Min(p => p.X);
        float explicitMinor = explicitWidth.Max(p => p.Y) - explicitWidth.Min(p => p.Y);

        Assert.InRange(Math.Abs(explicitMajor - 100f), 0f, 0.6f);
        Assert.InRange(Math.Abs(explicitMinor - 60f), 0f, 0.6f);

        var diameterFallback = (List<Vector2>)buildSlotRing.Invoke(null, new object[] { 0f, 0f, 24f, 70f, 0f, 0f, 48 })!;
        float fallbackMajor = diameterFallback.Max(p => p.X) - diameterFallback.Min(p => p.X);
        float fallbackMinor = diameterFallback.Max(p => p.Y) - diameterFallback.Min(p => p.Y);

        Assert.InRange(Math.Abs(fallbackMajor - 70f), 0f, 0.6f);
        Assert.InRange(Math.Abs(fallbackMinor - 24f), 0f, 0.6f);
    }

    [Fact]
    public void Build_ForBProfile_BlindFrontHole_UsesDirectionalCutPath()
    {
        const string sample = "Sample1__D1__B_PL16X348__L503p16.nc1";
        const double holeX = 250.0;
        const double holeY = 174.0;
        const double holeDiameter = 80.0;

        var seed = DstvPartParser.Parse(TestPaths.Sample(sample));
        float thickness = seed.Header.NbWebThickness > 0
            ? seed.Header.NbWebThickness
            : seed.Header.NbFlangeThickness > 0
                ? seed.Header.NbFlangeThickness
                : seed.Header.NbFlangeWidth > 0
                    ? seed.Header.NbFlangeWidth
                    : 1f;

        var throughPart = DstvPartParser.Parse(TestPaths.Sample(sample));
        throughPart.Holes.Clear();
        throughPart.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 1,
            Face = DstvFace.Front,
            X = holeX,
            Y = holeY,
            Diameter = holeDiameter,
            Depth = 0.0
        });

        var blindPart = DstvPartParser.Parse(TestPaths.Sample(sample));
        blindPart.Holes.Clear();
        blindPart.Holes.Add(new DstvHoleOperation
        {
            LineNumber = 1,
            Face = DstvFace.Front,
            X = holeX,
            Y = holeY,
            Diameter = holeDiameter,
            Depth = thickness * 0.5f
        });

        var options = new GeometryBuildOptions { ArcSegments = 24 };
        var throughResult = DstvGeometryBuilder.Build(throughPart, options);
        var blindResult = DstvGeometryBuilder.Build(blindPart, options);

        Assert.NotEqual(throughResult.SolidMesh.Triangles.Count, blindResult.SolidMesh.Triangles.Count);
        Assert.Contains(
            blindResult.BuildWarnings,
            warning => warning.Message.Contains("Blind holes are rendered with directional BO cuts", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            blindResult.BuildWarnings,
            warning => warning.Message.Contains("approximated as through-holes", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Build_ForLegacyProfile_MarkingIsMappedToFacePlaneAndLengthAxis()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-SE0009__DNA__M_HSS4X4X1_4__L1000.nc1"));
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });
        var marking = Assert.Single(part.Markings);

        List<Vector3> points = result.MarkingOverlays
            .SelectMany(overlay => overlay.Points)
            .ToList();

        Assert.NotEmpty(points);

        float xSpan = points.Max(p => p.X) - points.Min(p => p.X);
        float ySpan = points.Max(p => p.Y) - points.Min(p => p.Y);
        float zSpan = points.Max(p => p.Z) - points.Min(p => p.Z);
        float expectedZ = (float)marking.X - part.Header.NbLength * 0.5f;

        // Legacy profile markings on face "v" should lie on a near-constant X face plane,
        // while extending primarily in the face-local Y/Z directions.
        Assert.InRange(xSpan, 0f, 0.3f);
        Assert.True(zSpan > 1.0f);
        Assert.True(ySpan > 1.0f);
        // Legacy markings keep DSTV +X mapped to +length-axis direction while preserving
        // right-handed face orientation to avoid mirrored text.
        Assert.InRange(Math.Abs(points.Min(p => p.Z) - expectedZ), 0f, 1.0f);
    }

    [Fact]
    public void Build_ForLegacyProfile_SmallHoles_RefinesDirectionalCutMesh()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-SE0009__DNA__M_HSS4X4X1_4__L1000.nc1"));
        var result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        // Long non-plate members require dense legacy refinement so BO holes are not rendered as coarse trenches.
        Assert.True(result.SolidMesh.Triangles.Count > 15000);
    }

    [Fact]
    public void Build_ForLegacyIBeam_WebHoleContourStaysOnWebThicknessAndBothSides()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000f,
                NbProfileHeight = 300f,
                NbFlangeWidth = 220f,
                NbFlangeThickness = 18f,
                NbWebThickness = 10f
            },
            Holes = new List<DstvHoleOperation>
            {
                new()
                {
                    LineNumber = 1,
                    Face = DstvFace.Front,
                    X = 500.0,
                    Y = 150.0,
                    Diameter = 50.0,
                    Depth = 10.0
                }
            }
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 32 });
        Assert.NotEmpty(result.ContourOverlays);

        List<Vector3> points = result.ContourOverlays
            .SelectMany(overlay => overlay.Points)
            .ToList();

        Assert.NotEmpty(points);
        Assert.Contains(points, point => point.X > 0.1f);
        Assert.Contains(points, point => point.X < -0.1f);
        Assert.True(points.Max(p => Math.Abs(p.X)) < 20f);
    }

    [Fact]
    public void Build_ForLegacyUChannel_EdgeHoleContourIsClippedToProfileBounds()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "U",
                NbLength = 600f,
                NbProfileHeight = 200f,
                NbFlangeWidth = 140f,
                NbWebThickness = 10f,
                NbFlangeThickness = 10f
            },
            Holes = new List<DstvHoleOperation>
            {
                new()
                {
                    LineNumber = 1,
                    Face = DstvFace.Front,
                    X = 300.0,
                    Y = 192.0,
                    Diameter = 40.0,
                    Depth = 10.0
                }
            }
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 32 });
        Assert.NotEmpty(result.ContourOverlays);

        float halfHeight = part.Header.NbProfileHeight * 0.5f;
        List<Vector3> points = result.ContourOverlays
            .SelectMany(overlay => overlay.Points)
            .ToList();

        Assert.NotEmpty(points);
        Assert.All(points, point => Assert.InRange(point.Y, -halfHeight - 0.8f, halfHeight + 0.8f));
    }

    [Fact]
    public void RenderProfile_Angle_UsesDeclaredLengthForDepth()
    {
        const float expectedLength = 900f;
        (float[] vertices, int vertexCount) = ProfileRender.CalculateVerticesCount.RenderProfile(
            "L",
            expectedLength,
            10f,
            120f,
            120f,
            10f);

        Assert.True(vertexCount > 0);
        Assert.True(vertices.Length >= 6);

        var zValues = new List<float>(vertexCount);
        for (int i = 2; i < vertices.Length; i += 6)
        {
            zValues.Add(vertices[i]);
        }

        float depth = zValues.Max() - zValues.Min();
        Assert.InRange(Math.Abs(depth - expectedLength), 0f, 0.5f);
    }

    [Fact]
    public void Build_ForLegacyUChannel_SampleFrontHolesProduceContourOverlays()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-SE0004__DNA__U_MCP-200__L322p25.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 32 });

        Assert.NotEmpty(part.Holes);
        Assert.NotEmpty(result.ContourOverlays);

        float length = part.Header.NbLength > 0 ? part.Header.NbLength : 1f;
        float height = part.Header.NbProfileHeight > 0 ? part.Header.NbProfileHeight : 1f;
        List<Vector3> points = result.ContourOverlays.SelectMany(overlay => overlay.Points).ToList();

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face == DstvFace.Front))
        {
            float centerZ = (float)hole.X - length * 0.5f;
            float centerY = (float)hole.Y - height * 0.5f;
            float radius = (float)hole.Diameter * 0.5f;

            bool captured = points.Any(point =>
            {
                float dy = point.Y - centerY;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dy * dy + dz * dz);
                return Math.Abs(radial - radius) <= 2.5f;
            });

            Assert.True(captured, $"Missing contour overlay near U-channel hole at X={hole.X:F2}, Y={hole.Y:F2}.");
        }
    }

    [Fact]
    public void Build_ForLegacyAngle_FrontHoleOverlaysCoverBothWallSurfaces()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });

        Assert.NotEmpty(part.Holes);
        Assert.NotEmpty(result.ContourOverlays);

        float length = part.Header.NbLength > 0 ? part.Header.NbLength : 1f;
        float height = part.Header.NbProfileHeight > 0 ? part.Header.NbProfileHeight : 1f;
        List<Vector3> points = result.ContourOverlays.SelectMany(overlay => overlay.Points).ToList();

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face == DstvFace.Front))
        {
            float centerZ = (float)hole.X - length * 0.5f;
            float centerY = (float)hole.Y - height * 0.5f;
            float radius = (float)hole.Diameter * 0.5f;
            List<Vector3> ringPoints = points
                .Where(point =>
                {
                    float dy = point.Y - centerY;
                    float dz = point.Z - centerZ;
                    float radial = MathF.Sqrt(dy * dy + dz * dz);
                    return Math.Abs(radial - radius) <= 2.4f;
                })
                .ToList();

            Assert.True(ringPoints.Count > 10, $"Missing contour ring points for angle hole line {hole.LineNumber}.");

            float wallSpan = ringPoints.Max(point => point.X) - ringPoints.Min(point => point.X);
            Assert.True(
                wallSpan > 0.6f,
                $"Expected inner and outer wall overlays for angle hole line {hole.LineNumber}, wallSpan={wallSpan:F2}.");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyAngle_FeatureEdgesSuppressOuterHoleArtifacts()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });

        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);

        float length = part.Header.NbLength > 0 ? part.Header.NbLength : 1f;
        float height = part.Header.NbProfileHeight > 0 ? part.Header.NbProfileHeight : 1f;
        float outerX = result.SolidMesh.Vertices.Max(vertex => vertex.X);

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face == DstvFace.Front))
        {
            float centerZ = (float)hole.X - length * 0.5f;
            float centerY = (float)hole.Y - height * 0.5f;
            float radius = (float)hole.Diameter * 0.5f;
            float window = radius * 1.5f + 2f;

            List<Vector3> localPoints = points
                .Where(point =>
                    Math.Abs(point.X - outerX) <= 1.6f &&
                    Math.Abs(point.Y - centerY) <= window &&
                    Math.Abs(point.Z - centerZ) <= window)
                .ToList();

            if (localPoints.Count == 0)
            {
                continue;
            }

            float maxRadial = localPoints.Max(point =>
            {
                float dy = point.Y - centerY;
                float dz = point.Z - centerZ;
                return MathF.Sqrt(dy * dy + dz * dz);
            });

            Assert.True(
                maxRadial <= radius + 2.8f,
                $"Detected outer-surface feature-edge artifact near angle hole line {hole.LineNumber} (maxRadial={maxRadial:F2}, radius={radius:F2}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyAngle_FeatureEdgesSuppressOuterHoleArtifacts_AppArcSegments()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });

        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);

        float length = part.Header.NbLength > 0 ? part.Header.NbLength : 1f;
        float height = part.Header.NbProfileHeight > 0 ? part.Header.NbProfileHeight : 1f;
        float outerX = result.SolidMesh.Vertices.Max(vertex => vertex.X);

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face == DstvFace.Front))
        {
            float centerZ = (float)hole.X - length * 0.5f;
            float centerY = (float)hole.Y - height * 0.5f;
            float radius = (float)hole.Diameter * 0.5f;
            float window = radius * 1.5f + 2f;

            List<Vector3> localPoints = points
                .Where(point =>
                    Math.Abs(point.X - outerX) <= 1.6f &&
                    Math.Abs(point.Y - centerY) <= window &&
                    Math.Abs(point.Z - centerZ) <= window)
                .ToList();

            if (localPoints.Count == 0)
            {
                continue;
            }

            float maxRadial = localPoints.Max(point =>
            {
                float dy = point.Y - centerY;
                float dz = point.Z - centerZ;
                return MathF.Sqrt(dy * dy + dz * dz);
            });

            Assert.True(
                maxRadial <= radius + 2.8f,
                $"Detected outer-surface feature-edge artifact near angle hole line {hole.LineNumber} at app arc settings (maxRadial={maxRadial:F2}, radius={radius:F2}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyAngle_FeatureEdgesKeepOuterTipLines()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });

        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float xMax = result.SolidMesh.Vertices.Max(vertex => vertex.X);
        float yMax = result.SolidMesh.Vertices.Max(vertex => vertex.Y);
        float xMin = result.SolidMesh.Vertices.Min(vertex => vertex.X);
        float yMin = result.SolidMesh.Vertices.Min(vertex => vertex.Y);

        bool hasTopOuterTip = points.Any(point => Math.Abs(point.X - xMax) <= 0.9f && Math.Abs(point.Y - yMax) <= 0.9f);
        bool hasBottomOuterTip = points.Any(point => Math.Abs(point.X - xMin) <= 0.9f && Math.Abs(point.Y - yMin) <= 0.9f);

        Assert.True(hasTopOuterTip, "Missing feature-edge line near the top outer leg tip on the angle profile.");
        Assert.True(hasBottomOuterTip, "Missing feature-edge line near the bottom outer leg tip on the angle profile.");
    }

    [Fact]
    public void RenderMesh_ForLegacyAngle_FeatureEdgesIncludeLegTipClosureSegments()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfHeight = part.Header.NbProfileHeight * 0.5f;
        float thickness = part.Header.NbFlangeThickness > 0 ? part.Header.NbFlangeThickness : 1f;
        float halfLength = part.Header.NbLength * 0.5f;

        Vector3 topTipAFront = new(halfWidth - thickness, halfHeight, halfLength);
        Vector3 topTipBFront = new(halfWidth, halfHeight, halfLength);
        Vector3 topTipABack = new(halfWidth - thickness, halfHeight, -halfLength);
        Vector3 topTipBBack = new(halfWidth, halfHeight, -halfLength);

        Vector3 sideTipAFront = new(-halfWidth, -halfHeight + thickness, halfLength);
        Vector3 sideTipBFront = new(-halfWidth, -halfHeight, halfLength);
        Vector3 sideTipABack = new(-halfWidth, -halfHeight + thickness, -halfLength);
        Vector3 sideTipBBack = new(-halfWidth, -halfHeight, -halfLength);

        Assert.True(
            HasLinePointsNearSegment(points, topTipAFront, topTipBFront, 0.9f, minPoints: 2),
            "Missing top leg closure segment on front end of angle profile.");
        Assert.True(
            HasLinePointsNearSegment(points, topTipABack, topTipBBack, 0.9f, minPoints: 2),
            "Missing top leg closure segment on back end of angle profile.");
        Assert.True(
            HasLinePointsNearSegment(points, sideTipAFront, sideTipBFront, 0.9f, minPoints: 2),
            "Missing side leg closure segment on front end of angle profile.");
        Assert.True(
            HasLinePointsNearSegment(points, sideTipABack, sideTipBBack, 0.9f, minPoints: 2),
            "Missing side leg closure segment on back end of angle profile.");
    }

    [Fact]
    public void RenderMesh_ForLegacyAngle_FeatureEdgesDoNotShowHoleBarrelSeamLines()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);

        float outerX = result.SolidMesh.Vertices.Max(vertex => vertex.X);
        float thickness = part.Header.NbFlangeThickness > 0 ? part.Header.NbFlangeThickness : 1f;
        float innerX = outerX - thickness;
        float seamMinX = innerX + 0.35f;
        float seamMaxX = outerX - 0.35f;
        const float outerPlaneTolerance = 0.35f;

        float length = part.Header.NbLength > 0 ? part.Header.NbLength : 1f;
        float height = part.Header.NbProfileHeight > 0 ? part.Header.NbProfileHeight : 1f;

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face == DstvFace.Front))
        {
            float centerZ = (float)hole.X - length * 0.5f;
            float centerY = (float)hole.Y - height * 0.5f;
            float radius = (float)hole.Diameter * 0.5f;
            float radialTolerance = 2.2f;
            float artifactBand = radius + 7.5f;

            int seamPoints = points.Count(point =>
            {
                if (point.X <= seamMinX || point.X >= seamMaxX)
                {
                    return false;
                }

                float dy = point.Y - centerY;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dy * dy + dz * dz);
                return Math.Abs(radial - radius) <= radialTolerance;
            });

            Assert.True(
                seamPoints == 0,
                $"Detected hole-barrel seam overlay remnants near angle hole line {hole.LineNumber} (seamPoints={seamPoints}).");

            int outerFaceArtifactPoints = points.Count(point =>
            {
                if (Math.Abs(point.X - outerX) > outerPlaneTolerance)
                {
                    return false;
                }

                float dy = point.Y - centerY;
                float dz = point.Z - centerZ;
                if (Math.Abs(dy) > artifactBand || Math.Abs(dz) > artifactBand)
                {
                    return false;
                }

                float radial = MathF.Sqrt(dy * dy + dz * dz);
                // Feature-edge overlay should not contribute hole contour or near-hole fragments on the entry face.
                return Math.Abs(radial - radius) > 1.2f;
            });

            Assert.True(
                outerFaceArtifactPoints == 0,
                $"Detected outer-face hole artifact edges near angle hole line {hole.LineNumber} (artifactPoints={outerFaceArtifactPoints}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyRectTube_FeatureEdgesDoNotShowNearHoleArtifacts()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-SE0009__DNA__M_HSS4X4X1_4__L1000.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfLength = part.Header.NbLength * 0.5f;
        float outerTopY = result.SolidMesh.Vertices.Max(vertex => vertex.Y);
        float outerBottomY = result.SolidMesh.Vertices.Min(vertex => vertex.Y);
        float thickness = part.Header.NbFlangeThickness > 0
            ? part.Header.NbFlangeThickness
            : part.Header.NbWebThickness > 0
                ? part.Header.NbWebThickness
                : 1f;
        float innerTopY = outerTopY - thickness;
        float innerBottomY = outerBottomY + thickness;

        const float outerPlaneTolerance = 0.45f;
        const float seamPlaneMargin = 0.4f;
        const float radialTolerance = 2.4f;

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face is DstvFace.Top or DstvFace.Bottom))
        {
            bool isTopHole = hole.Face == DstvFace.Top;
            float centerX = (float)hole.Y - halfWidth;
            float centerZ = (float)hole.X - halfLength;
            float radius = (float)hole.Diameter * 0.5f;
            float artifactBand = radius + 8.0f;

            float seamMinY = isTopHole ? innerTopY + seamPlaneMargin : outerBottomY + seamPlaneMargin;
            float seamMaxY = isTopHole ? outerTopY - seamPlaneMargin : innerBottomY - seamPlaneMargin;
            float seamLow = Math.Min(seamMinY, seamMaxY);
            float seamHigh = Math.Max(seamMinY, seamMaxY);

            int seamPoints = points.Count(point =>
            {
                if (point.Y <= seamLow || point.Y >= seamHigh)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) <= radialTolerance;
            });

            Assert.True(
                seamPoints == 0,
                $"Detected hole-barrel seam overlay remnants near tube hole line {hole.LineNumber} (seamPoints={seamPoints}).");

            float outerPlane = isTopHole ? outerTopY : outerBottomY;
            int outerFaceArtifactPoints = points.Count(point =>
            {
                if (Math.Abs(point.Y - outerPlane) > outerPlaneTolerance)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                if (Math.Abs(dx) > artifactBand || Math.Abs(dz) > artifactBand)
                {
                    return false;
                }

                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) > 1.3f;
            });

            Assert.True(
                outerFaceArtifactPoints == 0,
                $"Detected outer-face hole artifact edges near tube hole line {hole.LineNumber} (artifactPoints={outerFaceArtifactPoints}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyRectTubeHss6x6_FeatureEdgesDoNotShowNearHoleArtifacts()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("2-C2__D2__M_HSS6X6X1-2__L2787p65.nc1"));
        Assert.Contains(part.Holes, h => h.Face is DstvFace.Top or DstvFace.Bottom);

        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfLength = part.Header.NbLength * 0.5f;
        float outerTopY = result.SolidMesh.Vertices.Max(vertex => vertex.Y);
        float outerBottomY = result.SolidMesh.Vertices.Min(vertex => vertex.Y);
        float thickness = part.Header.NbFlangeThickness > 0
            ? part.Header.NbFlangeThickness
            : part.Header.NbWebThickness > 0
                ? part.Header.NbWebThickness
                : 1f;
        float innerTopY = outerTopY - thickness;
        float innerBottomY = outerBottomY + thickness;

        const float outerPlaneTolerance = 0.45f;
        const float seamPlaneMargin = 0.4f;
        const float radialTolerance = 2.4f;

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face is DstvFace.Top or DstvFace.Bottom))
        {
            bool isTopHole = hole.Face == DstvFace.Top;
            float centerX = (float)hole.Y - halfWidth;
            float centerZ = (float)hole.X - halfLength;
            float radius = (float)hole.Diameter * 0.5f;
            float artifactBand = radius + 10.0f;

            float seamMinY = isTopHole ? innerTopY + seamPlaneMargin : outerBottomY + seamPlaneMargin;
            float seamMaxY = isTopHole ? outerTopY - seamPlaneMargin : innerBottomY - seamPlaneMargin;
            float seamLow = Math.Min(seamMinY, seamMaxY);
            float seamHigh = Math.Max(seamMinY, seamMaxY);

            int seamPoints = points.Count(point =>
            {
                if (point.Y <= seamLow || point.Y >= seamHigh)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) <= radialTolerance;
            });

            Assert.True(
                seamPoints == 0,
                $"Detected hole-barrel seam overlay remnants near HSS6x6 hole line {hole.LineNumber} (seamPoints={seamPoints}).");

            float outerPlane = isTopHole ? outerTopY : outerBottomY;
            int outerFaceArtifactPoints = points.Count(point =>
            {
                if (Math.Abs(point.Y - outerPlane) > outerPlaneTolerance)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                if (Math.Abs(dx) > artifactBand || Math.Abs(dz) > artifactBand)
                {
                    return false;
                }

                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) > 1.35f;
            });

            Assert.True(
                outerFaceArtifactPoints == 0,
                $"Detected outer-face hole artifact edges near HSS6x6 hole line {hole.LineNumber} (artifactPoints={outerFaceArtifactPoints}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyRectTubeHss6x6_FeatureEdgesDoNotShowNearHoleArtifacts_AppArcSegments()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("2-C2__D2__M_HSS6X6X1-2__L2787p65.nc1"));
        Assert.Contains(part.Holes, h => h.Face is DstvFace.Top or DstvFace.Bottom);

        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfLength = part.Header.NbLength * 0.5f;
        float outerTopY = result.SolidMesh.Vertices.Max(vertex => vertex.Y);
        float outerBottomY = result.SolidMesh.Vertices.Min(vertex => vertex.Y);
        float thickness = part.Header.NbFlangeThickness > 0
            ? part.Header.NbFlangeThickness
            : part.Header.NbWebThickness > 0
                ? part.Header.NbWebThickness
                : 1f;
        float innerTopY = outerTopY - thickness;
        float innerBottomY = outerBottomY + thickness;

        const float outerPlaneTolerance = 0.45f;
        const float seamPlaneMargin = 0.4f;
        const float radialTolerance = 2.4f;

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face is DstvFace.Top or DstvFace.Bottom))
        {
            bool isTopHole = hole.Face == DstvFace.Top;
            float centerX = (float)hole.Y - halfWidth;
            float centerZ = (float)hole.X - halfLength;
            float radius = (float)hole.Diameter * 0.5f;
            float artifactBand = radius + 10.0f;

            float seamMinY = isTopHole ? innerTopY + seamPlaneMargin : outerBottomY + seamPlaneMargin;
            float seamMaxY = isTopHole ? outerTopY - seamPlaneMargin : innerBottomY - seamPlaneMargin;
            float seamLow = Math.Min(seamMinY, seamMaxY);
            float seamHigh = Math.Max(seamMinY, seamMaxY);

            int seamPoints = points.Count(point =>
            {
                if (point.Y <= seamLow || point.Y >= seamHigh)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) <= radialTolerance;
            });

            Assert.True(
                seamPoints == 0,
                $"Detected hole-barrel seam overlay remnants near HSS6x6 hole line {hole.LineNumber} at app arc settings (seamPoints={seamPoints}).");

            float outerPlane = isTopHole ? outerTopY : outerBottomY;
            int outerFaceArtifactPoints = points.Count(point =>
            {
                if (Math.Abs(point.Y - outerPlane) > outerPlaneTolerance)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                if (Math.Abs(dx) > artifactBand || Math.Abs(dz) > artifactBand)
                {
                    return false;
                }

                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) > 1.35f;
            });

            Assert.True(
                outerFaceArtifactPoints == 0,
                $"Detected outer-face hole artifact edges near HSS6x6 hole line {hole.LineNumber} at app arc settings (artifactPoints={outerFaceArtifactPoints}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyRectTube_FeatureEdgesKeepInnerTopContourLines()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-SE0009__DNA__M_HSS4X4X1_4__L1000.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfLength = part.Header.NbLength * 0.5f;
        float thickness = part.Header.NbFlangeThickness > 0
            ? part.Header.NbFlangeThickness
            : part.Header.NbWebThickness > 0
                ? part.Header.NbWebThickness
                : 1f;

        float innerTopY = result.SolidMesh.Vertices.Max(vertex => vertex.Y) - thickness;
        float innerHalfWidth = Math.Max(1f, halfWidth - thickness);

        Vector3 leftStart = new(-innerHalfWidth, innerTopY, -halfLength);
        Vector3 leftEnd = new(-innerHalfWidth, innerTopY, halfLength);
        Vector3 rightStart = new(innerHalfWidth, innerTopY, -halfLength);
        Vector3 rightEnd = new(innerHalfWidth, innerTopY, halfLength);

        Assert.True(
            HasLinePointsNearSegment(points, leftStart, leftEnd, 1.4f, minPoints: 10),
            "Missing left inner-top longitudinal contour line on rectangular tube.");
        Assert.True(
            HasLinePointsNearSegment(points, rightStart, rightEnd, 1.4f, minPoints: 10),
            "Missing right inner-top longitudinal contour line on rectangular tube.");
    }

    [Fact]
    public void Build_ForLegacyRectTube_TopBottomHoleOverlaysCoverOuterAndInnerWallSurfaces()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("0008-SE0009__DNA__M_HSS4X4X1_4__L1000.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        Assert.NotEmpty(result.ContourOverlays);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfLength = part.Header.NbLength * 0.5f;
        List<Vector3> points = result.ContourOverlays.SelectMany(overlay => overlay.Points).ToList();
        Assert.NotEmpty(points);

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face is DstvFace.Top or DstvFace.Bottom))
        {
            float centerX = (float)hole.Y - halfWidth;
            float centerZ = (float)hole.X - halfLength;
            float radius = (float)hole.Diameter * 0.5f;
            bool topHole = hole.Face == DstvFace.Top;

            List<float> localPlaneSamples = points
                .Where(point =>
                {
                    if (topHole ? point.Y <= 0f : point.Y >= 0f)
                    {
                        return false;
                    }

                    float dx = point.X - centerX;
                    float dz = point.Z - centerZ;
                    float radial = MathF.Sqrt(dx * dx + dz * dz);
                    return Math.Abs(radial - radius) <= 2.8f;
                })
                .Select(point => point.Y)
                .ToList();

            Assert.True(localPlaneSamples.Count > 0, $"Missing contour ring samples for tube hole line {hole.LineNumber}.");
            float planeSpan = localPlaneSamples.Max() - localPlaneSamples.Min();
            Assert.True(
                planeSpan > 2.6f,
                $"Expected both outer and inner wall contours for tube hole line {hole.LineNumber} (span={planeSpan:F2}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyIBeam_FeatureEdgesKeepFlangeContoursAndSuppressHoleArtifacts()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfLength = part.Header.NbLength * 0.5f;
        float halfHeight = part.Header.NbProfileHeight * 0.5f;
        float flangeWidth = part.Header.NbFlangeWidth > 0 ? part.Header.NbFlangeWidth : 1f;
        float flangeThickness = part.Header.NbFlangeThickness > 0 ? part.Header.NbFlangeThickness : 1f;

        float topInnerY = halfHeight - flangeThickness;
        float bottomInnerY = -halfHeight + flangeThickness;

        int topOuterBandPoints = points.Count(point =>
            Math.Abs(point.Y - halfHeight) <= 1.2f &&
            Math.Abs(point.Z) <= halfLength - 12f);
        int bottomOuterBandPoints = points.Count(point =>
            Math.Abs(point.Y + halfHeight) <= 1.2f &&
            Math.Abs(point.Z) <= halfLength - 12f);

        Assert.True(topOuterBandPoints >= 20, $"Top outer flange contour band became sparse (points={topOuterBandPoints}).");
        Assert.True(bottomOuterBandPoints >= 20, $"Bottom outer flange contour band became sparse (points={bottomOuterBandPoints}).");

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face is DstvFace.Top or DstvFace.Bottom))
        {
            bool top = hole.Face == DstvFace.Top;
            float outerPlaneY = top ? halfHeight : -halfHeight;
            float innerPlaneY = top ? topInnerY : bottomInnerY;
            float centerX = (float)hole.Y - flangeWidth * 0.5f;
            float centerZ = (float)hole.X - halfLength;
            float radius = (float)hole.Diameter * 0.5f;
            float artifactBand = radius + 8f;

            int outerArtifacts = points.Count(point =>
            {
                if (Math.Abs(point.Y - outerPlaneY) > 0.55f)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                if (Math.Abs(dx) > artifactBand || Math.Abs(dz) > artifactBand)
                {
                    return false;
                }

                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) > 1.4f;
            });

            Assert.True(
                outerArtifacts == 0,
                $"Detected outer-flange hole artifact edges near I-beam hole line {hole.LineNumber} (artifactPoints={outerArtifacts}).");

            float seamLow = Math.Min(innerPlaneY, outerPlaneY) + 0.35f;
            float seamHigh = Math.Max(innerPlaneY, outerPlaneY) - 0.35f;
            int seamArtifacts = points.Count(point =>
            {
                if (point.Y <= seamLow || point.Y >= seamHigh)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) <= 2.5f;
            });

            Assert.True(
                seamArtifacts == 0,
                $"Detected flange-thickness seam artifacts near I-beam hole line {hole.LineNumber} (seamPoints={seamArtifacts}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyIBeam_FeatureEdgesKeepFlangeContoursAndSuppressHoleArtifacts_AppArcSegments()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 24 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfLength = part.Header.NbLength * 0.5f;
        float halfHeight = part.Header.NbProfileHeight * 0.5f;
        float flangeWidth = part.Header.NbFlangeWidth > 0 ? part.Header.NbFlangeWidth : 1f;
        float flangeThickness = part.Header.NbFlangeThickness > 0 ? part.Header.NbFlangeThickness : 1f;

        float topInnerY = halfHeight - flangeThickness;
        float bottomInnerY = -halfHeight + flangeThickness;

        int topOuterBandPoints = points.Count(point =>
            Math.Abs(point.Y - halfHeight) <= 1.2f &&
            Math.Abs(point.Z) <= halfLength - 12f);
        int bottomOuterBandPoints = points.Count(point =>
            Math.Abs(point.Y + halfHeight) <= 1.2f &&
            Math.Abs(point.Z) <= halfLength - 12f);

        Assert.True(topOuterBandPoints >= 20, $"Top outer flange contour band became sparse at app arc settings (points={topOuterBandPoints}).");
        Assert.True(bottomOuterBandPoints >= 20, $"Bottom outer flange contour band became sparse at app arc settings (points={bottomOuterBandPoints}).");

        foreach (DstvHoleOperation hole in part.Holes.Where(h => h.Face is DstvFace.Top or DstvFace.Bottom))
        {
            bool top = hole.Face == DstvFace.Top;
            float outerPlaneY = top ? halfHeight : -halfHeight;
            float innerPlaneY = top ? topInnerY : bottomInnerY;
            float centerX = (float)hole.Y - flangeWidth * 0.5f;
            float centerZ = (float)hole.X - halfLength;
            float radius = (float)hole.Diameter * 0.5f;
            float artifactBand = radius + 8f;

            int outerArtifacts = points.Count(point =>
            {
                if (Math.Abs(point.Y - outerPlaneY) > 0.55f)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                if (Math.Abs(dx) > artifactBand || Math.Abs(dz) > artifactBand)
                {
                    return false;
                }

                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) > 1.4f;
            });

            Assert.True(
                outerArtifacts == 0,
                $"Detected outer-flange hole artifact edges near I-beam hole line {hole.LineNumber} at app arc settings (artifactPoints={outerArtifacts}).");

            float seamLow = Math.Min(innerPlaneY, outerPlaneY) + 0.35f;
            float seamHigh = Math.Max(innerPlaneY, outerPlaneY) - 0.35f;
            int seamArtifacts = points.Count(point =>
            {
                if (point.Y <= seamLow || point.Y >= seamHigh)
                {
                    return false;
                }

                float dx = point.X - centerX;
                float dz = point.Z - centerZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - radius) <= 2.5f;
            });

            Assert.True(
                seamArtifacts == 0,
                $"Detected flange-thickness seam artifacts near I-beam hole line {hole.LineNumber} at app arc settings (seamPoints={seamArtifacts}).");
        }
    }

    [Fact]
    public void RenderMesh_ForLegacyUChannel_FeatureEdgesIncludeTopTipClosureSegments()
    {
        var part = DstvPartParser.Parse(TestPaths.Sample("DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1"));
        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        float[] featureBuffer = BuildFeatureEdgeOverlayBufferForTests(result.SolidMesh, result.ContourOverlays);
        List<Vector3> points = ExtractLinePoints(featureBuffer);
        Assert.NotEmpty(points);

        float halfWidth = part.Header.NbFlangeWidth * 0.5f;
        float halfHeight = part.Header.NbProfileHeight * 0.5f;
        float thickness = part.Header.NbWebThickness > 0 ? part.Header.NbWebThickness : 1f;
        float halfLength = part.Header.NbLength * 0.5f;

        Vector3 leftTipAFront = new(-halfWidth, halfHeight, halfLength);
        Vector3 leftTipBFront = new(-halfWidth + thickness, halfHeight, halfLength);
        Vector3 leftTipABack = new(-halfWidth, halfHeight, -halfLength);
        Vector3 leftTipBBack = new(-halfWidth + thickness, halfHeight, -halfLength);

        Vector3 rightTipAFront = new(halfWidth - thickness, halfHeight, halfLength);
        Vector3 rightTipBFront = new(halfWidth, halfHeight, halfLength);
        Vector3 rightTipABack = new(halfWidth - thickness, halfHeight, -halfLength);
        Vector3 rightTipBBack = new(halfWidth, halfHeight, -halfLength);

        Assert.True(
            HasLinePointsNearSegment(points, leftTipAFront, leftTipBFront, 0.9f, minPoints: 2),
            "Missing left top tip closure segment on front end of U-channel.");
        Assert.True(
            HasLinePointsNearSegment(points, leftTipABack, leftTipBBack, 0.9f, minPoints: 2),
            "Missing left top tip closure segment on back end of U-channel.");
        Assert.True(
            HasLinePointsNearSegment(points, rightTipAFront, rightTipBFront, 0.9f, minPoints: 2),
            "Missing right top tip closure segment on front end of U-channel.");
        Assert.True(
            HasLinePointsNearSegment(points, rightTipABack, rightTipBBack, 0.9f, minPoints: 2),
            "Missing right top tip closure segment on back end of U-channel.");
    }

    [Fact]
    public void Build_ForLegacyRectTube_TopHoleCutsRequestedWall()
    {
        var topHolePart = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "M",
                NbLength = 1000f,
                NbProfileHeight = 101.6f,
                NbFlangeWidth = 101.6f,
                NbFlangeThickness = 6.35f,
                NbWebThickness = 6.35f
            },
            Holes = new List<DstvHoleOperation>
            {
                new()
                {
                    LineNumber = 1,
                    Face = DstvFace.Top,
                    X = 300.0,
                    Y = 50.8,
                    Diameter = 30.0,
                    Depth = 6.35
                }
            }
        };

        var bottomHolePart = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "M",
                NbLength = 1000f,
                NbProfileHeight = 101.6f,
                NbFlangeWidth = 101.6f,
                NbFlangeThickness = 6.35f,
                NbWebThickness = 6.35f
            },
            Holes = new List<DstvHoleOperation>
            {
                new()
                {
                    LineNumber = 1,
                    Face = DstvFace.Bottom,
                    X = 300.0,
                    Y = 50.8,
                    Diameter = 30.0,
                    Depth = 6.35
                }
            }
        };

        GeometryBuildResult topResult = DstvGeometryBuilder.Build(topHolePart, new GeometryBuildOptions { ArcSegments = 36 });
        GeometryBuildResult bottomResult = DstvGeometryBuilder.Build(bottomHolePart, new GeometryBuildOptions { ArcSegments = 36 });

        float halfHeight = topHolePart.Header.NbProfileHeight * 0.5f;
        float centerX = (float)topHolePart.Holes[0].Y - topHolePart.Header.NbFlangeWidth * 0.5f;
        float centerZ = (float)topHolePart.Holes[0].X - topHolePart.Header.NbLength * 0.5f;
        float radius = (float)topHolePart.Holes[0].Diameter * 0.5f;
        float coreRadius = Math.Max(2f, radius * 0.35f);

        int topCoreForTopHole = CountTrianglesNearSurfacePatch(topResult.SolidMesh, halfHeight, 1.6f, centerX, centerZ, coreRadius);
        int topCoreForBottomHole = CountTrianglesNearSurfacePatch(bottomResult.SolidMesh, halfHeight, 1.6f, centerX, centerZ, coreRadius);
        int bottomCoreForTopHole = CountTrianglesNearSurfacePatch(topResult.SolidMesh, -halfHeight, 1.6f, centerX, centerZ, coreRadius);
        int bottomCoreForBottomHole = CountTrianglesNearSurfacePatch(bottomResult.SolidMesh, -halfHeight, 1.6f, centerX, centerZ, coreRadius);

        Assert.True(
            topCoreForTopHole < topCoreForBottomHole,
            $"Top-face hole should clear top-wall core occupancy (topHole={topCoreForTopHole}, bottomHole={topCoreForBottomHole}).");
        Assert.True(
            bottomCoreForBottomHole < bottomCoreForTopHole,
            $"Bottom-face hole should clear bottom-wall core occupancy (bottomHole={bottomCoreForBottomHole}, topHole={bottomCoreForTopHole}).");
    }

    [Fact]
    public void Build_ForLegacyIBeam_FlangeHoleOverlaysStayOnRequestedFlange()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1200f,
                NbProfileHeight = 320f,
                NbFlangeWidth = 220f,
                NbFlangeThickness = 20f,
                NbWebThickness = 12f
            },
            Holes = new List<DstvHoleOperation>
            {
                new()
                {
                    LineNumber = 1,
                    Face = DstvFace.Top,
                    X = 350.0,
                    Y = 170.0,
                    Diameter = 36.0,
                    Depth = 20.0
                },
                new()
                {
                    LineNumber = 2,
                    Face = DstvFace.Bottom,
                    X = 850.0,
                    Y = 70.0,
                    Diameter = 30.0,
                    Depth = 20.0
                }
            }
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(part, new GeometryBuildOptions { ArcSegments = 36 });
        Assert.NotEmpty(result.ContourOverlays);

        List<Vector3> points = result.ContourOverlays.SelectMany(overlay => overlay.Points).ToList();
        Assert.NotEmpty(points);

        float topCenterX = (float)part.Holes[0].Y - part.Header.NbFlangeWidth * 0.5f;
        float topCenterZ = (float)part.Holes[0].X - part.Header.NbLength * 0.5f;
        float topRadius = (float)part.Holes[0].Diameter * 0.5f;
        int topPositive = CountOverlayPointsNearRing(points, topCenterX, topCenterZ, topRadius, y => y > 0f, 3f);
        int topNegative = CountOverlayPointsNearRing(points, topCenterX, topCenterZ, topRadius, y => y < 0f, 3f);
        List<float> topRingPlaneY = points
            .Where(point =>
            {
                if (point.Y <= 0f)
                {
                    return false;
                }

                float dx = point.X - topCenterX;
                float dz = point.Z - topCenterZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - topRadius) <= 3f;
            })
            .Select(point => point.Y)
            .ToList();

        float bottomCenterX = (float)part.Holes[1].Y - part.Header.NbFlangeWidth * 0.5f;
        float bottomCenterZ = (float)part.Holes[1].X - part.Header.NbLength * 0.5f;
        float bottomRadius = (float)part.Holes[1].Diameter * 0.5f;
        int bottomNegative = CountOverlayPointsNearRing(points, bottomCenterX, bottomCenterZ, bottomRadius, y => y < 0f, 3f);
        int bottomPositive = CountOverlayPointsNearRing(points, bottomCenterX, bottomCenterZ, bottomRadius, y => y > 0f, 3f);
        List<float> bottomRingPlaneY = points
            .Where(point =>
            {
                if (point.Y >= 0f)
                {
                    return false;
                }

                float dx = point.X - bottomCenterX;
                float dz = point.Z - bottomCenterZ;
                float radial = MathF.Sqrt(dx * dx + dz * dz);
                return Math.Abs(radial - bottomRadius) <= 3f;
            })
            .Select(point => point.Y)
            .ToList();

        Assert.True(topPositive > 0, "Missing top-flange overlay for top-face hole.");
        Assert.Equal(0, topNegative);
        Assert.True(topRingPlaneY.Count > 0, "No ring samples found for top-face hole.");
        float expectedFlangeSpan = part.Header.NbFlangeThickness;
        float topSpan = topRingPlaneY.Max() - topRingPlaneY.Min();
        Assert.True(
            topSpan >= expectedFlangeSpan * 0.75f &&
            topSpan <= expectedFlangeSpan * 1.35f,
            $"Top-face hole should include outer/inner flange surfaces at the physical thickness (span={topSpan:F2}, expected={expectedFlangeSpan:F2}).");
        Assert.True(bottomNegative > 0, "Missing bottom-flange overlay for bottom-face hole.");
        Assert.Equal(0, bottomPositive);
        Assert.True(bottomRingPlaneY.Count > 0, "No ring samples found for bottom-face hole.");
        float bottomSpan = bottomRingPlaneY.Max() - bottomRingPlaneY.Min();
        Assert.True(
            bottomSpan >= expectedFlangeSpan * 0.75f &&
            bottomSpan <= expectedFlangeSpan * 1.35f,
            $"Bottom-face hole should include outer/inner flange surfaces at the physical thickness (span={bottomSpan:F2}, expected={expectedFlangeSpan:F2}).");
    }

    private static int CountTrianglesNearSurfacePatch(
        Mesh mesh,
        float targetY,
        float yTolerance,
        float centerX,
        float centerZ,
        float radius)
    {
        List<int> indices = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
        float radiusSq = radius * radius;
        int count = 0;

        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            int ia = indices[i];
            int ib = indices[i + 1];
            int ic = indices[i + 2];
            if (ia < 0 || ib < 0 || ic < 0 ||
                ia >= mesh.Vertices.Count || ib >= mesh.Vertices.Count || ic >= mesh.Vertices.Count)
            {
                continue;
            }

            Vector3 centroid = (mesh.Vertices[ia] + mesh.Vertices[ib] + mesh.Vertices[ic]) / 3f;
            if (Math.Abs(centroid.Y - targetY) > yTolerance)
            {
                continue;
            }

            float dx = centroid.X - centerX;
            float dz = centroid.Z - centerZ;
            if (dx * dx + dz * dz <= radiusSq)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountTrianglesNearZRadialBand(
        Mesh mesh,
        float targetZ,
        float zTolerance,
        float centerX,
        float centerY,
        float targetRadius,
        float radiusTolerance)
    {
        List<int> indices = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
        int count = 0;

        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            int ia = indices[i];
            int ib = indices[i + 1];
            int ic = indices[i + 2];
            if (ia < 0 || ib < 0 || ic < 0 ||
                ia >= mesh.Vertices.Count || ib >= mesh.Vertices.Count || ic >= mesh.Vertices.Count)
            {
                continue;
            }

            Vector3 centroid = (mesh.Vertices[ia] + mesh.Vertices[ib] + mesh.Vertices[ic]) / 3f;
            if (Math.Abs(centroid.Z - targetZ) > zTolerance)
            {
                continue;
            }

            float dx = centroid.X - centerX;
            float dy = centroid.Y - centerY;
            float radial = MathF.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(radial - targetRadius) <= radiusTolerance)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountCoveredCoplanarProbes(
        Mesh mesh,
        float targetZ,
        IReadOnlyList<Vector2> probes)
    {
        const float planeTolerance = 1e-4f;
        List<int> indices = mesh.Triangles.Count > 0
            ? mesh.Triangles
            : mesh.Indices;
        int covered = 0;
        foreach (Vector2 probe in probes)
        {
            bool isCovered = false;
            for (int offset = 0; offset + 2 < indices.Count; offset += 3)
            {
                int ia = indices[offset];
                int ib = indices[offset + 1];
                int ic = indices[offset + 2];
                if (ia < 0 || ib < 0 || ic < 0 ||
                    ia >= mesh.Vertices.Count ||
                    ib >= mesh.Vertices.Count ||
                    ic >= mesh.Vertices.Count)
                {
                    continue;
                }

                Vector3 a = mesh.Vertices[ia];
                Vector3 b = mesh.Vertices[ib];
                Vector3 c = mesh.Vertices[ic];
                if (Math.Abs(a.Z - targetZ) > planeTolerance ||
                    Math.Abs(b.Z - targetZ) > planeTolerance ||
                    Math.Abs(c.Z - targetZ) > planeTolerance)
                {
                    continue;
                }

                if (IsPointInTriangle(
                        probe,
                        new Vector2(a.X, a.Y),
                        new Vector2(b.X, b.Y),
                        new Vector2(c.X, c.Y)))
                {
                    isCovered = true;
                    break;
                }
            }

            if (isCovered)
            {
                covered++;
            }
        }

        return covered;
    }

    private static bool IsPointInTriangle(
        Vector2 point,
        Vector2 a,
        Vector2 b,
        Vector2 c)
    {
        const float tolerance = 1e-4f;
        static float Cross2(Vector2 left, Vector2 right) =>
            left.X * right.Y - left.Y * right.X;

        float ab = Cross2(b - a, point - a);
        float bc = Cross2(c - b, point - b);
        float ca = Cross2(a - c, point - c);
        bool hasNegative =
            ab < -tolerance ||
            bc < -tolerance ||
            ca < -tolerance;
        bool hasPositive =
            ab > tolerance ||
            bc > tolerance ||
            ca > tolerance;
        return !(hasNegative && hasPositive);
    }

    private static double ResolveTestPlateThickness(Headerizer header)
    {
        if (header.NbWebThickness > 0)
        {
            return header.NbWebThickness;
        }

        if (header.NbFlangeThickness > 0)
        {
            return header.NbFlangeThickness;
        }

        return header.NbFlangeWidth;
    }

    private static int CountOverlayPointsNearRing(
        IReadOnlyList<Vector3> points,
        float centerX,
        float centerZ,
        float radius,
        Func<float, bool> yPredicate,
        float ringTolerance)
    {
        int count = 0;
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 point = points[i];
            if (!yPredicate(point.Y))
            {
                continue;
            }

            float dx = point.X - centerX;
            float dz = point.Z - centerZ;
            float radial = MathF.Sqrt(dx * dx + dz * dz);
            if (Math.Abs(radial - radius) <= ringTolerance)
            {
                count++;
            }
        }

        return count;
    }

    private static float[] BuildFeatureEdgeOverlayBufferForTests(
        Mesh mesh,
        IReadOnlyList<Polyline3> contourOverlays)
    {
        MethodInfo? method = typeof(RenderMesh).GetMethod(
            "BuildFeatureEdgeOverlayBuffer",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);

        IReadOnlyList<int> sourceIndices = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
        object? result = method!.Invoke(
            null,
            new object?[]
            {
                mesh,
                sourceIndices,
                contourOverlays,
                null,
                CancellationToken.None
            });
        Assert.IsType<float[]>(result);
        return (float[])result!;
    }

    private static List<Vector3> ExtractLinePoints(float[] lineBuffer)
    {
        var points = new List<Vector3>(lineBuffer.Length / 6);
        for (int i = 0; i + 5 < lineBuffer.Length; i += 6)
        {
            points.Add(new Vector3(lineBuffer[i], lineBuffer[i + 1], lineBuffer[i + 2]));
        }

        return points;
    }

    private static bool HasLinePointsNearSegment(
        IReadOnlyList<Vector3> points,
        Vector3 segmentStart,
        Vector3 segmentEnd,
        float tolerance,
        int minPoints)
    {
        int matches = 0;
        float toleranceSq = tolerance * tolerance;
        for (int i = 0; i < points.Count; i++)
        {
            float distanceSq = DistanceSquaredPointToSegment(points[i], segmentStart, segmentEnd);
            if (distanceSq <= toleranceSq)
            {
                matches++;
                if (matches >= minPoints)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static float DistanceSquaredPointToSegment(Vector3 point, Vector3 segmentStart, Vector3 segmentEnd)
    {
        Vector3 segment = segmentEnd - segmentStart;
        float lengthSq = segment.LengthSquared();
        if (lengthSq <= 1e-6f)
        {
            return Vector3.DistanceSquared(point, segmentStart);
        }

        float t = Vector3.Dot(point - segmentStart, segment) / lengthSq;
        t = Math.Clamp(t, 0f, 1f);
        Vector3 projection = segmentStart + segment * t;
        return Vector3.DistanceSquared(point, projection);
    }

    private static float ComputeMaxCrossPlanePlanarEdgeDelta(Mesh mesh)
    {
        List<int> indices = mesh.Triangles.Count > 0 ? mesh.Triangles : mesh.Indices;
        if (indices.Count < 3 || mesh.Vertices.Count == 0)
        {
            return 0f;
        }

        float minZ = mesh.Vertices.Min(vertex => vertex.Z);
        float maxZ = mesh.Vertices.Max(vertex => vertex.Z);
        const float zTolerance = 1e-3f;
        var minPerVertex = new Dictionary<int, float>();

        static bool IsOnPlane(Vector3 vertex, float minZ, float maxZ, float tolerance, out bool onTopPlane)
        {
            if (Math.Abs(vertex.Z - maxZ) <= tolerance)
            {
                onTopPlane = true;
                return true;
            }

            if (Math.Abs(vertex.Z - minZ) <= tolerance)
            {
                onTopPlane = false;
                return true;
            }

            onTopPlane = false;
            return false;
        }

        static void RecordEdge(
            Dictionary<int, float> minPerVertex,
            IReadOnlyList<Vector3> vertices,
            int first,
            int second,
            float minZ,
            float maxZ,
            float zTolerance)
        {
            if (first < 0 || second < 0 || first >= vertices.Count || second >= vertices.Count)
            {
                return;
            }

            Vector3 a = vertices[first];
            Vector3 b = vertices[second];
            if (!IsOnPlane(a, minZ, maxZ, zTolerance, out bool aOnTop) ||
                !IsOnPlane(b, minZ, maxZ, zTolerance, out bool bOnTop) ||
                aOnTop == bOnTop)
            {
                return;
            }

            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float planar = MathF.Sqrt(dx * dx + dy * dy);

            if (!minPerVertex.TryGetValue(first, out float firstCurrent) || planar < firstCurrent)
            {
                minPerVertex[first] = planar;
            }

            if (!minPerVertex.TryGetValue(second, out float secondCurrent) || planar < secondCurrent)
            {
                minPerVertex[second] = planar;
            }
        }

        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            int ia = indices[i];
            int ib = indices[i + 1];
            int ic = indices[i + 2];
            RecordEdge(minPerVertex, mesh.Vertices, ia, ib, minZ, maxZ, zTolerance);
            RecordEdge(minPerVertex, mesh.Vertices, ib, ic, minZ, maxZ, zTolerance);
            RecordEdge(minPerVertex, mesh.Vertices, ic, ia, minZ, maxZ, zTolerance);
        }

        return minPerVertex.Count == 0 ? 0f : minPerVertex.Values.Max();
    }

    private static string CreateTempNc1FromHeader(string sampleHeaderSource, params string[] bodyLines)
    {
        string[] header = File.ReadAllLines(TestPaths.Sample(sampleHeaderSource))
            .Take(26)
            .ToArray();

        string filePath = Path.Combine(Path.GetTempPath(), $"dstver-geometry-{Guid.NewGuid():N}.nc1");
        File.WriteAllLines(filePath, header.Concat(bodyLines));
        return filePath;
    }
}
