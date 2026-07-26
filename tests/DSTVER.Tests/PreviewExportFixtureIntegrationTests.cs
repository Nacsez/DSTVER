using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using System.Text.Json;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class PreviewExportFixtureIntegrationTests
{
    private const string TopPlateExportDirectoryEnvironmentVariable =
        "DSTVER_TOPPLATE_EXPORT_VALIDATION_DIR";

    public static TheoryData<string> RepresentativeFixtures => new()
    {
        "3__D1__I_HEB400__L2000.nc1",
        "Frame_26__DNA__B_FB361-27-0-10__L415p46.nc1",
        "6-B1__D6__M_HSS12X6X3-8__L8674p1.nc1"
    };

    [Theory]
    [MemberData(nameof(RepresentativeFixtures))]
    public async Task PreviewStl_WritesRepresentativeProcessedFixtureGeometry(string fixtureName)
    {
        (SourceSnapshot snapshot, DstvPartModel part, GeometryBuildResult geometry) =
            BuildFixture(fixtureName);
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.preview.stl");

        try
        {
            var request = new PreviewExportRequest(
                PreviewExportFormat.StlAsciiPreview,
                destination,
                snapshot.Sha256,
                geometry.Fidelity,
                part.SemanticCompleteness,
                SelectAccounting(part, geometry),
                Path.GetFileNameWithoutExtension(fixtureName));

            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                request,
                geometry.SolidMesh);

            Assert.True(
                report.Succeeded,
                string.Join(Environment.NewLine, report.Issues.Select(issue => $"[{issue.Code}] {issue.Message}")));
            Assert.True(File.Exists(destination));
            Assert.True(report.OutputByteCount > 0);
            Assert.Equal(64, report.OutputSha256?.Length);
            string header = File.ReadLines(destination).First();
            Assert.Contains("DSTVER_DISPLAY_MODEL_APPROXIMATE", header, StringComparison.Ordinal);
            Assert.DoesNotContain("NOT_FOR_MANUFACTURING", header, StringComparison.Ordinal);
            Assert.Contains("millimetres-assumed", header, StringComparison.Ordinal);
            Assert.Contains("overlays-excluded", header, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExperimentalWireStep_WritesRepresentativeProcessedFixtureGeometry()
    {
        const string fixtureName = "3__D1__I_HEB400__L2000.nc1";
        (SourceSnapshot snapshot, DstvPartModel part, GeometryBuildResult geometry) =
            BuildFixture(fixtureName);
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.experimental-wire.step");

        try
        {
            var request = new PreviewExportRequest(
                PreviewExportFormat.StepWireExperimental,
                destination,
                snapshot.Sha256,
                geometry.Fidelity,
                part.SemanticCompleteness,
                SelectAccounting(part, geometry),
                "HEB400 preview");

            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                request,
                geometry.SolidMesh);

            Assert.True(
                report.Succeeded,
                string.Join(Environment.NewLine, report.Issues.Select(issue => $"[{issue.Code}] {issue.Message}")));
            string contents = await File.ReadAllTextAsync(destination);
            Assert.StartsWith("ISO-10303-21;", contents, StringComparison.Ordinal);
            Assert.Contains("WIRE ONLY", contents, StringComparison.Ordinal);
            Assert.Contains(
                PreviewExportRequest.DisplayApproximationStatement,
                contents,
                StringComparison.Ordinal);
            Assert.DoesNotContain("NOT FOR MANUFACTURING", contents, StringComparison.Ordinal);
            Assert.Contains("GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION", contents, StringComparison.Ordinal);
            Assert.EndsWith("END-ISO-10303-21;\n", contents, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ValidatedBetaExports_TopPlateCountersink_PassRealFixtureClosedManifoldGate()
    {
        const string fixtureName =
            "TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1";
        SourceSnapshot snapshot = SourceSnapshot.Load(TestPaths.Sample(fixtureName));
        DstvPartModel part = new TextParser().ParsePart(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects }).Part;
        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 36,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });
        DstvHoleOperation countersink = Assert.Single(
            part.Holes,
            hole => hole.IsCountersink);
        DstvHoleOperation throughCore = Assert.Single(
            part.Holes,
            hole =>
                !hole.IsCountersink &&
                hole.Face == countersink.Face &&
                Math.Abs(hole.X - countersink.X) <= 0.01 &&
                Math.Abs(hole.Y - countersink.Y) <= 0.01);
        Assert.Equal(114.30, countersink.Diameter, precision: 2);
        Assert.Equal(6.35, countersink.Depth, precision: 2);
        Assert.Equal(
            90.00,
            Assert.IsType<double>(countersink.CountersinkAngleDeg),
            precision: 2);
        Assert.Equal(101.60, throughCore.Diameter, precision: 2);
        Assert.Equal(0.00, throughCore.Depth, precision: 2);

        string? requestedDirectory = Environment.GetEnvironmentVariable(
            TopPlateExportDirectoryEnvironmentVariable);
        bool preserveArtifacts = !string.IsNullOrWhiteSpace(requestedDirectory);
        string directory = preserveArtifacts
            ? Path.GetFullPath(requestedDirectory!)
            : CreateTemporaryDirectory();
        Directory.CreateDirectory(directory);
        string stlPath = Path.Combine(
            directory,
            "top-plate-countersink.validated-beta.stl");
        string stepPath = Path.Combine(
            directory,
            "top-plate-countersink.faceted-beta.step");
        string manifestPath = Path.Combine(
            directory,
            "top-plate-countersink.export-manifest.json");

        try
        {
            IEnumerable<OperationAccountingRecord> accounting =
                SelectAccounting(part, geometry);
            var service = new PreviewExportService();
            PreviewExportReport stl = await service.ExportAsync(
                new PreviewExportRequest(
                    PreviewExportFormat.StlValidatedBeta,
                    stlPath,
                    snapshot.Sha256,
                    geometry.Fidelity,
                    part.SemanticCompleteness,
                    accounting,
                    "Top plate countersink"),
                geometry.SolidMesh);
            PreviewExportReport step = await service.ExportAsync(
                new PreviewExportRequest(
                    PreviewExportFormat.StepFacetedBeta,
                    stepPath,
                    snapshot.Sha256,
                    geometry.Fidelity,
                    part.SemanticCompleteness,
                    accounting,
                    "Top plate countersink"),
                geometry.SolidMesh);

            Assert.True(stl.Succeeded, FormatIssues(stl));
            Assert.True(step.Succeeded, FormatIssues(step));
            Assert.Equal(stl.GeometrySha256, step.GeometrySha256);
            Assert.Equal(64, stl.GeometrySha256?.Length);
            Assert.Equal(64, stl.OutputSha256?.Length);
            Assert.Equal(64, step.OutputSha256?.Length);

            PrintableMeshTopologyReport stlTopology =
                Assert.IsType<PrintableMeshTopologyReport>(stl.TopologyValidation);
            PrintableMeshTopologyReport stepTopology =
                Assert.IsType<PrintableMeshTopologyReport>(step.TopologyValidation);
            Assert.True(
                stlTopology.PassesClosedManifoldGate,
                stlTopology.ToDiagnosticText());
            Assert.True(
                stepTopology.PassesClosedManifoldGate,
                stepTopology.ToDiagnosticText());
            Assert.Equal(0, stlTopology.BoundaryEdgeCount);
            Assert.Equal(0, stlTopology.NonManifoldEdgeCount);
            Assert.Equal(0, stlTopology.WindingConflictCount);
            Assert.Equal(1, stlTopology.ConnectedComponentCount);
            Assert.Equal(stlTopology.InputVertexCount, stepTopology.InputVertexCount);
            Assert.Equal(stlTopology.WeldedVertexCount, stepTopology.WeldedVertexCount);
            Assert.Equal(stlTopology.AcceptedTriangleCount, stepTopology.AcceptedTriangleCount);
            Assert.Equal(stlTopology.BoundaryEdgeCount, stepTopology.BoundaryEdgeCount);
            Assert.Equal(stlTopology.NonManifoldEdgeCount, stepTopology.NonManifoldEdgeCount);
            Assert.Equal(stlTopology.WindingConflictCount, stepTopology.WindingConflictCount);
            Assert.Equal(stlTopology.ConnectedComponentCount, stepTopology.ConnectedComponentCount);

            var manifest = new
            {
                fixture = fixtureName,
                sourceSha256 = snapshot.Sha256,
                geometrySha256 = stl.GeometrySha256,
                countersink = new
                {
                    face = countersink.Face.ToString(),
                    xMm = countersink.X,
                    yMm = countersink.Y,
                    entryDiameterMm = countersink.Diameter,
                    taperDepthMm = countersink.Depth,
                    includedAngleDegrees = countersink.CountersinkAngleDeg,
                    throughCoreDiameterMm = throughCore.Diameter
                },
                topology = new
                {
                    passesClosedManifoldGate =
                        stlTopology.PassesClosedManifoldGate,
                    inputVertices = stlTopology.InputVertexCount,
                    weldedVertices = stlTopology.WeldedVertexCount,
                    triangles = stlTopology.AcceptedTriangleCount,
                    degenerateTriangles = stlTopology.DegenerateTriangleCount,
                    duplicateFaces = stlTopology.DuplicateFaceCount,
                    boundaryEdges = stlTopology.BoundaryEdgeCount,
                    nonManifoldEdges = stlTopology.NonManifoldEdgeCount,
                    windingConflicts = stlTopology.WindingConflictCount,
                    components = stlTopology.ConnectedComponentCount,
                    signedVolumeMm3 = stlTopology.SignedVolumeCubicMillimetres,
                    weldToleranceMm = stlTopology.WeldToleranceMillimetres
                },
                stl = new
                {
                    file = Path.GetFileName(stlPath),
                    bytes = stl.OutputByteCount,
                    outputSha256 = stl.OutputSha256
                },
                step = new
                {
                    file = Path.GetFileName(stepPath),
                    bytes = step.OutputByteCount,
                    outputSha256 = step.OutputSha256
                }
            };
            string manifestText = JsonSerializer.Serialize(
                manifest,
                new JsonSerializerOptions { WriteIndented = true }) + "\n";
            await File.WriteAllTextAsync(manifestPath, manifestText);

            Assert.True(File.Exists(stlPath));
            Assert.True(File.Exists(stepPath));
            Assert.True(File.Exists(manifestPath));
            Assert.Equal(manifestText, await File.ReadAllTextAsync(manifestPath));
        }
        finally
        {
            if (!preserveArtifacts)
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static (SourceSnapshot Snapshot, DstvPartModel Part, GeometryBuildResult Geometry)
        BuildFixture(string fixtureName)
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(TestPaths.Sample(fixtureName));
        DstvPartModel part = new TextParser().ParsePart(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects }).Part;
        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            });
        return (snapshot, part, geometry);
    }

    private static IEnumerable<OperationAccountingRecord> SelectAccounting(
        DstvPartModel part,
        GeometryBuildResult geometry) =>
        geometry.OperationAccounting.IsEmpty
            ? part.OperationAccounting
            : geometry.OperationAccounting;

    private static string FormatIssues(PreviewExportReport report) =>
        string.Join(
            Environment.NewLine,
            report.Issues.Select(issue => $"[{issue.Code}] {issue.Message}"));

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-preview-fixture-export-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
