using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;

namespace DSTVER.Tests;

[Trait("FixtureSource", "Local")]
public sealed class PreviewExportFixtureIntegrationTests
{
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
            Assert.Contains("APPROXIMATE_PREVIEW_NOT_FOR_MANUFACTURING", header, StringComparison.Ordinal);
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
            Assert.Contains("NOT FOR MANUFACTURING", contents, StringComparison.Ordinal);
            Assert.Contains("GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION", contents, StringComparison.Ordinal);
            Assert.EndsWith("END-ISO-10303-21;\n", contents, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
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
