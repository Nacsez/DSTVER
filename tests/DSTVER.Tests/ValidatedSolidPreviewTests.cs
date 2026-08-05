using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using System.Numerics;
using System.Text.Json;

namespace DSTVER.Tests;

public sealed class ValidatedSolidPreviewTests
{
    private const string HebExportDirectoryEnvironmentVariable =
        "DSTVER_HEB_EXPORT_VALIDATION_DIR";

    [Fact]
    public void ISection_TwoFaceThroughHoles_ArePartOfOnePrintableSolid()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000,
                NbProfileHeight = 400,
                NbFlangeWidth = 300,
                NbWebThickness = 14,
                NbFlangeThickness = 24,
                NbRadius = 18
            },
            OperationAccounting =
            [
                new OperationAccountingRecord(
                    "BO-L31",
                    [SourceSpan.AtLine(31)],
                    "BO",
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted),
                new OperationAccountingRecord(
                    "BO-L32",
                    [SourceSpan.AtLine(32)],
                    "BO",
                    geometryResultIds: null,
                    OperationAccountingStatus.Unaccounted)
            ],
            Holes =
            [
                new DstvHoleOperation
                {
                    LineNumber = 31,
                    Face = DstvFace.Front,
                    X = 350,
                    Y = 200,
                    Diameter = 30
                },
                new DstvHoleOperation
                {
                    LineNumber = 32,
                    Face = DstvFace.Top,
                    X = 650,
                    Y = 150,
                    Diameter = 26
                }
            ]
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        PrintableMeshTopologyReport finalReport =
            PrintableMeshTopologyValidator.Validate(result.SolidMesh);
        PrintableMeshTopologyReport stockReport =
            PrintableMeshTopologyValidator.Validate(result.ProfileBoundarySourceMesh!);

        Assert.True(finalReport.IsPrintable, finalReport.ToDiagnosticText());
        Assert.True(stockReport.IsPrintable, stockReport.ToDiagnosticText());
        Assert.True(
            finalReport.AbsoluteVolumeCubicMillimetres <
            stockReport.AbsoluteVolumeCubicMillimetres,
            $"Final={finalReport.AbsoluteVolumeCubicMillimetres:R}; " +
            $"Stock={stockReport.AbsoluteVolumeCubicMillimetres:R}{Environment.NewLine}" +
            string.Join(Environment.NewLine, result.BuildWarnings));
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW");
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");
        Assert.Equal(2, result.OperationAccounting.Length);
        Assert.All(
            result.OperationAccounting,
            operation =>
            {
                Assert.Equal(OperationAccountingStatus.PreviewApplied, operation.Status);
                Assert.Equal(
                    "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
                    operation.Diagnostic?.Code);
                Assert.Single(operation.GeometryResultIds);
            });
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void Heb400_FaceAkAndBoFeatures_ProducePrintableSolidWithoutFallback()
    {
        DstvPartModel part = DstvPartParser.Parse(
            TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        PrintableMeshTopologyReport report =
            PrintableMeshTopologyValidator.Validate(result.SolidMesh);

        Assert.True(report.IsPrintable, report.ToDiagnosticText());
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "AK-SOLID-PREVIEW");
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "I-ROOT-RADIUS-PREVIEW-APPROXIMATION" &&
                warning.Message.Contains("27", StringComparison.Ordinal));
        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "AK-PREPARATION-PREVIEW-APPROXIMATION");
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "MESH-BOOLEAN-CLEANUP" &&
                warning.Message.Contains("bounded maximum", StringComparison.Ordinal));
        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "VALIDATED-SOLID-PREVIEW" &&
                warning.Message.Contains(
                    $"{part.Holes.Count} BO feature(s)",
                    StringComparison.Ordinal));
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");
        Assert.True(result.SolidMesh.Triangles.Count / 3 < 50_000);
        AssertISectionThroughFeatures(part, result);
    }

    [Fact]
    public void ISection_UnboundFeatureFace_IsRejectedInsteadOfReportedAsApplied()
    {
        var part = new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000,
                NbProfileHeight = 400,
                NbFlangeWidth = 300,
                NbWebThickness = 14,
                NbFlangeThickness = 24,
                NbRadius = 18
            },
            Holes =
            [
                new DstvHoleOperation
                {
                    LineNumber = 31,
                    Face = DstvFace.Unknown,
                    X = 350,
                    Y = 200,
                    Diameter = 30
                }
            ]
        };

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        Assert.Contains(
            result.BuildWarnings,
            warning =>
                warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED" &&
                warning.Message.Contains("cannot be counted as applied", StringComparison.Ordinal));
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW");
        Assert.True(
            PrintableMeshTopologyValidator.Validate(result.SolidMesh).IsPrintable);
    }

    [Fact]
    public void ISection_FallbackDisplaysOnlyBoundedBoIntentEvidence()
    {
        DstvPartModel part = CreateFallbackEvidencePart(
            cutPointX: 500);

        GeometryBuildResult result = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        Assert.Contains(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED");
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "VALIDATED-SOLID-PREVIEW");
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "AK-SOLID-PREVIEW");
        DstvParseWarning suppression = Assert.Single(
            result.BuildWarnings,
            warning => warning.Code == "FALLBACK-SOURCE-OVERLAY-SUPPRESSED");
        Assert.Contains("AK=1, IK=1, SC=1", suppression.Message);
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code == "SOURCE-INTENT-OVERLAY-EVIDENCE");
        Assert.DoesNotContain(
            result.BuildWarnings,
            warning => warning.Code.EndsWith(
                "-OVERLAY-OMITTED",
                StringComparison.Ordinal));
        Assert.Equal(4, result.OperationAccounting.Length);
        Assert.DoesNotContain(
            result.OperationAccounting,
            operation => operation.Status == OperationAccountingStatus.PreviewApplied);
        Assert.All(
            result.OperationAccounting,
            operation =>
            {
                Assert.Equal(OperationAccountingStatus.Blocked, operation.Status);
                Assert.Empty(operation.GeometryResultIds);
                Assert.True(operation.Diagnostic?.IsBlocking);
                Assert.DoesNotContain(
                    "displayed as source intent",
                    operation.Diagnostic!.Message,
                    StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(
                    "overlay is visible",
                    operation.Diagnostic.Consequence,
                    StringComparison.OrdinalIgnoreCase);
                if (operation.Diagnostic.Code == "DSTV-PREVIEW-OPERATION-NOT-APPLIED")
                {
                    Assert.Contains(
                        "source data and operation disclosure",
                        operation.Diagnostic.Message,
                        StringComparison.OrdinalIgnoreCase);
                }
            });
        Assert.Equal(
            3,
            result.OperationAccounting.Count(operation =>
                operation.Diagnostic?.Code == "DSTV-PREVIEW-OPERATION-NOT-APPLIED"));

        Assert.Equal(2, result.ContourOverlays.Count);
        Assert.All(
            result.ContourOverlays,
            overlay =>
            {
                Assert.True(overlay.Closed);
                Assert.True(overlay.Points.Count >= 24);
                Vector3 minimum = overlay.Points.Aggregate(Vector3.Min);
                Vector3 maximum = overlay.Points.Aggregate(Vector3.Max);
                Vector3 span = maximum - minimum;
                Assert.InRange(Math.Max(span.X, Math.Max(span.Y, span.Z)), 19.5f, 20.5f);
            });
    }

    [Fact]
    public void ISection_FallbackSourceLocationDoesNotChangePhysicalOverlay()
    {
        DstvPartModel intersectingCutPart = CreateFallbackEvidencePart(
            cutPointX: 500);
        DstvPartModel remoteCutPart = CreateFallbackEvidencePart(
            cutPointX: 5_000);

        var options = new GeometryBuildOptions
        {
            ArcSegments = 24,
            LegacyPreviewOperationMode =
                LegacyPreviewOperationMode.ValidatedSolidPreview
        };
        GeometryBuildResult intersectingResult = DstvGeometryBuilder.Build(
            intersectingCutPart,
            options);
        GeometryBuildResult remoteResult = DstvGeometryBuilder.Build(
            remoteCutPart,
            options);

        Assert.All(
            new[] { intersectingResult, remoteResult },
            result =>
            {
                Assert.Contains(
                    result.BuildWarnings,
                    warning =>
                        warning.Code == "VALIDATED-SOLID-PREVIEW-BLOCKED" &&
                        warning.Message.Contains(
                            "source data",
                            StringComparison.Ordinal));
                Assert.Contains(
                    result.BuildWarnings,
                    warning =>
                        warning.Code == "FALLBACK-SOURCE-OVERLAY-SUPPRESSED" &&
                        warning.Message.Contains(
                            "SC=1",
                            StringComparison.Ordinal));
                Assert.DoesNotContain(
                    result.BuildWarnings,
                    warning => warning.Code == "SOURCE-INTENT-OVERLAY-EVIDENCE");
                Assert.DoesNotContain(
                    result.BuildWarnings,
                    warning => warning.Code == "SC-OVERLAY-OMITTED");
                Assert.Equal(2, result.ContourOverlays.Count);
            });

        Assert.Equal(
            intersectingResult.ContourOverlays.Count,
            remoteResult.ContourOverlays.Count);
        for (int index = 0; index < intersectingResult.ContourOverlays.Count; index++)
        {
            Polyline3 intersecting = intersectingResult.ContourOverlays[index];
            Polyline3 remote = remoteResult.ContourOverlays[index];
            Assert.Equal(intersecting.Closed, remote.Closed);
            Assert.Equal(intersecting.Points, remote.Points);
        }
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public async Task Heb400_ValidatedBetaExports_CaptureTheFeatureAppliedPrintableSolid()
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(
            TestPaths.Sample("3__D1__I_HEB400__L2000.nc1"));
        DstvPartModel part = new TextParser().ParsePart(
            snapshot,
            new DstvParserOptions
            {
                Mode = ParserMode.CompatibleKnownDialects
            }).Part;
        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        string? requestedDirectory = Environment.GetEnvironmentVariable(
            HebExportDirectoryEnvironmentVariable);
        bool preserveArtifacts = !string.IsNullOrWhiteSpace(requestedDirectory);
        string directory = preserveArtifacts
            ? Path.GetFullPath(requestedDirectory!)
            : Path.Combine(
                Path.GetTempPath(),
                "dstver-heb-validated-export-tests",
                Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string stlPath = Path.Combine(directory, "HEB400.validated-beta.stl");
        string stepPath = Path.Combine(directory, "HEB400.faceted-beta.step");

        try
        {
            IEnumerable<OperationAccountingRecord> accounting =
                geometry.OperationAccounting.IsEmpty
                    ? part.OperationAccounting
                    : geometry.OperationAccounting;
            var service = new PreviewExportService();
            PreviewExportReport stl = await service.ExportAsync(
                new PreviewExportRequest(
                    PreviewExportFormat.StlValidatedBeta,
                    stlPath,
                    snapshot.Sha256,
                    geometry.Fidelity,
                    part.SemanticCompleteness,
                    accounting,
                    "HEB400 feature-applied beta"),
                geometry.SolidMesh);
            PreviewExportReport step = await service.ExportAsync(
                new PreviewExportRequest(
                    PreviewExportFormat.StepFacetedBeta,
                    stepPath,
                    snapshot.Sha256,
                    geometry.Fidelity,
                    part.SemanticCompleteness,
                    accounting,
                    "HEB400 feature-applied beta"),
                geometry.SolidMesh);

            Assert.True(stl.Succeeded, FormatIssues(stl));
            Assert.True(step.Succeeded, FormatIssues(step));
            Assert.Equal(stl.GeometrySha256, step.GeometrySha256);
            Assert.Equal(part.Holes.Count, stl.PreviewAppliedOperations.Count(operation =>
                string.Equals(operation.SemanticKind, "BO", StringComparison.OrdinalIgnoreCase)));
            Assert.DoesNotContain(
                stl.OmittedOperations,
                operation => string.Equals(
                    operation.SemanticKind,
                    "BO",
                    StringComparison.OrdinalIgnoreCase));
            Assert.Equal(
                stl.PreviewAppliedOperations.Select(operation => operation.SourceFeatureId),
                step.PreviewAppliedOperations.Select(operation => operation.SourceFeatureId));
            Assert.True(stl.TopologyValidation!.IsPrintable);
            Assert.True(step.TopologyValidation!.IsPrintable);
            Assert.Equal(0, stl.TopologyValidation.BoundaryEdgeCount);
            Assert.Equal(0, stl.TopologyValidation.NonManifoldEdgeCount);
            Assert.Equal(1, stl.TopologyValidation.ConnectedComponentCount);
            Assert.True(stl.TriangleCount > 100);

            if (preserveArtifacts)
            {
                var manifest = new
                {
                    fixture = Path.GetFileName(part.FilePath),
                    sourceSha256 = snapshot.Sha256,
                    geometrySha256 = stl.GeometrySha256,
                    holes = part.Holes.Count,
                    outerContours = part.OuterBorders.Count,
                    previewAppliedOperations = stl.PreviewAppliedOperations.Length,
                    omittedOperations = stl.OmittedOperations.Length,
                    topology = new
                    {
                        passesClosedManifoldGate =
                            stl.TopologyValidation.PassesClosedManifoldGate,
                        vertices = stl.TopologyValidation.WeldedVertexCount,
                        triangles = stl.TopologyValidation.AcceptedTriangleCount,
                        boundaryEdges = stl.TopologyValidation.BoundaryEdgeCount,
                        nonManifoldEdges = stl.TopologyValidation.NonManifoldEdgeCount,
                        windingConflicts = stl.TopologyValidation.WindingConflictCount,
                        components = stl.TopologyValidation.ConnectedComponentCount,
                        signedVolumeMm3 = stl.TopologyValidation.SignedVolumeCubicMillimetres
                    },
                    stl = new
                    {
                        file = Path.GetFileName(stlPath),
                        bytes = stl.OutputByteCount,
                        sha256 = stl.OutputSha256
                    },
                    step = new
                    {
                        file = Path.GetFileName(stepPath),
                        bytes = step.OutputByteCount,
                        sha256 = step.OutputSha256
                    },
                    buildWarnings = geometry.BuildWarnings.Select(warning =>
                        warning.ToString())
                };
                await File.WriteAllTextAsync(
                    Path.Combine(directory, "HEB400.export-manifest.json"),
                    JsonSerializer.Serialize(
                        manifest,
                        new JsonSerializerOptions { WriteIndented = true }) +
                    Environment.NewLine);
            }
        }
        finally
        {
            if (!preserveArtifacts)
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static string FormatIssues(PreviewExportReport report) =>
        string.Join(
            Environment.NewLine,
            report.Issues.Select(issue => $"[{issue.Code}] {issue.Message}"));

    private static DstvPartModel CreateFallbackEvidencePart(double cutPointX)
    {
        return new DstvPartModel
        {
            Header = new Headerizer
            {
                StCodeProfile = "I",
                NbLength = 1000,
                NbProfileHeight = 400,
                NbFlangeWidth = 300,
                NbWebThickness = 14,
                NbFlangeThickness = 24,
                NbRadius = 18
            },
            OuterBorders =
            [
                new DstvContourBlock
                {
                    Code = "AK",
                    StartLine = 40,
                    Points =
                    [
                        ContourPoint(40, DstvFace.Front, 0, 0),
                        ContourPoint(41, DstvFace.Front, 1000, 0),
                        ContourPoint(42, DstvFace.Front, 1000, 400),
                        ContourPoint(43, DstvFace.Front, 0, 400),
                        ContourPoint(44, DstvFace.Front, 0, 0)
                    ]
                }
            ],
            InnerBorders =
            [
                new DstvContourBlock
                {
                    Code = "IK",
                    StartLine = 50,
                    Points =
                    [
                        ContourPoint(50, DstvFace.Front, 400, 160),
                        ContourPoint(51, DstvFace.Front, 600, 160),
                        ContourPoint(52, DstvFace.Front, 600, 240),
                        ContourPoint(53, DstvFace.Front, 400, 240),
                        ContourPoint(54, DstvFace.Front, 400, 160)
                    ]
                }
            ],
            Holes =
            [
                new DstvHoleOperation
                {
                    LineNumber = 31,
                    Face = DstvFace.Front,
                    X = 300,
                    Y = 100,
                    Diameter = 20,
                    Depth = 5
                }
            ],
            Cuts =
            [
                new DstvCutPlaneOperation
                {
                    LineNumber = 60,
                    PointX = cutPointX,
                    PointY = 150,
                    PointZ = 200,
                    NormalX = 1,
                    NormalY = 0,
                    NormalZ = 0
                }
            ],
            OperationAccounting =
            [
                BlockedOperation("BO-L31", 31, 31, "BO"),
                PendingOperation("AK-L40", 40, 44, "AK"),
                PendingOperation("IK-L50", 50, 54, "IK"),
                PendingOperation("SC-L60", 60, 60, "SC")
            ]
        };

        static DstvContourPoint ContourPoint(
            int line,
            DstvFace face,
            double x,
            double y) =>
            new()
            {
                LineNumber = line,
                Face = face,
                X = x,
                Y = y
            };

        static OperationAccountingRecord BlockedOperation(
            string featureId,
            int startLine,
            int endLine,
            string semanticKind)
        {
            SourceSpan span = new(
                startLine,
                1,
                endLine,
                1);
            var diagnostic = new Diagnostic(
                "DSTV-TEST-PREVIEW-OPERATION-BLOCKED",
                DiagnosticSeverity.BlockingError,
                DiagnosticStage.Geometry,
                "Synthetic operation begins blocked until physical preview application succeeds.",
                "Fallback must preserve the blocked state.",
                "Use validated geometry before changing operation accounting.",
                span,
                featureId);
            return OperationAccountingRecord.Blocked(
                featureId,
                [span],
                semanticKind,
                diagnostic);
        }

        static OperationAccountingRecord PendingOperation(
            string featureId,
            int startLine,
            int endLine,
            string semanticKind)
        {
            SourceSpan span = new(
                startLine,
                1,
                endLine,
                1);
            return new OperationAccountingRecord(
                featureId,
                [span],
                semanticKind,
                geometryResultIds: [],
                status: OperationAccountingStatus.Unaccounted);
        }
    }

    private static bool Near(float actual, float expected) =>
        Math.Abs(actual - expected) <= 0.05f;

    private static void AssertISectionThroughFeatures(
        DstvPartModel part,
        GeometryBuildResult geometry)
    {
        Mesh stock = Assert.IsType<Mesh>(geometry.ProfileBoundarySourceMesh);
        foreach (DstvHoleOperation hole in part.Holes)
        {
            ISectionFeatureFrame frame = CreateISectionFeatureFrame(part.Header, hole);
            float halfThickness = frame.MaterialThickness * 0.5f;
            Vector3 segmentStart =
                frame.Center - frame.Axis * (halfThickness + 0.25f);
            float segmentLength = frame.MaterialThickness + 0.5f;

            double[] stockCrossings = FindIntersections(
                stock,
                segmentStart,
                frame.Axis,
                segmentLength);
            double[] finalCrossings = FindIntersections(
                geometry.SolidMesh,
                segmentStart,
                frame.Axis,
                segmentLength);

            Assert.True(
                stockCrossings.Length >= 2,
                $"BO line {hole.LineNumber} did not begin inside the face-specific AK stock. " +
                $"Crossings={string.Join(',', stockCrossings.Select(value => value.ToString("R")))}");
            Assert.Empty(finalCrossings);

            float angleRadians = (float)((hole.Angle ?? 0d) * Math.PI / 180d);
            Vector3 majorDirection = Vector3.Normalize(
                frame.SourceXDirection * MathF.Cos(angleRadians) +
                frame.SourceYDirection * MathF.Sin(angleRadians));
            Vector3 minorDirection = Vector3.Normalize(
                -frame.SourceXDirection * MathF.Sin(angleRadians) +
                frame.SourceYDirection * MathF.Cos(angleRadians));

            double expectedMinorRadius = hole.SlotLength.HasValue
                ? Math.Max(
                    hole.Diameter,
                    hole.SlotWidth.GetValueOrDefault(hole.Diameter)) * 0.5d
                : hole.Diameter * 0.5d;
            double expectedMajorRadius = hole.SlotLength.HasValue
                ? Math.Max(hole.SlotLength.Value, expectedMinorRadius * 2d) * 0.5d
                : expectedMinorRadius;
            double measuredMajorRadius = FindNearestIntersection(
                geometry.SolidMesh,
                frame.Center,
                majorDirection,
                expectedMajorRadius + 5d);
            double measuredMinorRadius = FindNearestIntersection(
                geometry.SolidMesh,
                frame.Center,
                minorDirection,
                expectedMinorRadius + 5d);

            Assert.InRange(
                measuredMajorRadius,
                expectedMajorRadius - 0.35d,
                expectedMajorRadius + 0.35d);
            Assert.InRange(
                measuredMinorRadius,
                expectedMinorRadius - 0.35d,
                expectedMinorRadius + 0.35d);
        }
    }

    private static ISectionFeatureFrame CreateISectionFeatureFrame(
        Headerizer header,
        DstvHoleOperation hole)
    {
        float longitudinal = (float)(hole.X - header.NbLength * 0.5d);
        return hole.Face switch
        {
            DstvFace.Front or DstvFace.Behind => new ISectionFeatureFrame(
                new Vector3(
                    0f,
                    (float)(hole.Y - header.NbProfileHeight * 0.5d),
                    longitudinal),
                Vector3.UnitX,
                Vector3.UnitZ,
                Vector3.UnitY,
                header.NbWebThickness),
            DstvFace.Top => new ISectionFeatureFrame(
                new Vector3(
                    (float)(hole.Y - header.NbFlangeWidth * 0.5d),
                    header.NbProfileHeight * 0.5f - header.NbFlangeThickness * 0.5f,
                    longitudinal),
                Vector3.UnitY,
                Vector3.UnitZ,
                Vector3.UnitX,
                header.NbFlangeThickness),
            DstvFace.Bottom => new ISectionFeatureFrame(
                new Vector3(
                    (float)(hole.Y - header.NbFlangeWidth * 0.5d),
                    -header.NbProfileHeight * 0.5f + header.NbFlangeThickness * 0.5f,
                    longitudinal),
                Vector3.UnitY,
                Vector3.UnitZ,
                Vector3.UnitX,
                header.NbFlangeThickness),
            _ => throw new InvalidDataException(
                $"BO line {hole.LineNumber} has unsupported face {hole.Face}.")
        };
    }

    private static double FindNearestIntersection(
        Mesh mesh,
        Vector3 origin,
        Vector3 direction,
        double maximumDistance)
    {
        double[] intersections = FindIntersections(
            mesh,
            origin,
            direction,
            maximumDistance);
        Assert.NotEmpty(intersections);
        return intersections[0];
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

    private sealed record ISectionFeatureFrame(
        Vector3 Center,
        Vector3 Axis,
        Vector3 SourceXDirection,
        Vector3 SourceYDirection,
        float MaterialThickness);
}
