using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;

namespace DSTVER.Tests;

public sealed class PreviewExportServiceTests
{
    private const string SourceHash =
        "1234567890abcdef1234567890abcdef1234567890abcdef1234567890abcdef";

    [Fact]
    public async Task StlPreview_IsInvariantDeterministicAndIdentifiesDisplayApproximation()
    {
        string directory = CreateTemporaryDirectory();
        string firstPath = Path.Combine(directory, "first.preview.stl");
        string secondPath = Path.Combine(directory, "second.preview.stl");
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            Mesh mesh = CreateTriangle();
            OperationAccountingRecord omitted = CreateBlockedOperation("BO-L28", 28, "ThroughHole");
            var service = new PreviewExportService();

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            PreviewExportReport first = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StlAsciiPreview, firstPath, [omitted]),
                mesh);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar-SA");
            PreviewExportReport second = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StlAsciiPreview, secondPath, [omitted]),
                mesh);

            Assert.True(first.Succeeded);
            Assert.True(second.Succeeded);
            Assert.Equal(first.GeometrySha256, second.GeometrySha256);
            Assert.Equal(first.OutputSha256, second.OutputSha256);
            Assert.Equal(await File.ReadAllBytesAsync(firstPath), await File.ReadAllBytesAsync(secondPath));
            Assert.Equal(3, first.VertexCount);
            Assert.Equal(1, first.TriangleCount);
            Assert.True(first.IsDisplayApproximation);
            Assert.Equal(
                PreviewExportRequest.DisplayApproximationStatement,
                first.DisplayStatement);
            Assert.True(first.ExcludesDisplayOverlays);
            Assert.False(first.IsWireOnly);
            PreviewOmittedOperation omittedReport = Assert.Single(first.OmittedOperations);
            Assert.Equal("BO-L28", omittedReport.SourceFeatureId);
            Assert.Equal("DSTV-TEST-OPERATION-BLOCKED", omittedReport.DiagnosticCode);

            string text = await File.ReadAllTextAsync(firstPath);
            Assert.Contains("DSTVER_DISPLAY_MODEL_APPROXIMATE", text, StringComparison.Ordinal);
            Assert.DoesNotContain("NOT_FOR_MANUFACTURING", text, StringComparison.Ordinal);
            Assert.Contains("fidelity-ApproximatePreview", text, StringComparison.Ordinal);
            Assert.Contains("omitted-operations-1", text, StringComparison.Ordinal);
            Assert.Contains("millimetres-assumed", text, StringComparison.Ordinal);
            Assert.Contains("overlays-excluded", text, StringComparison.Ordinal);
            Assert.Contains($"source-{SourceHash}", text, StringComparison.Ordinal);
            Assert.Contains($"geometry-{first.GeometrySha256}", text, StringComparison.Ordinal);
            Assert.Contains("vertex 1.25 -2.5 3.75", text, StringComparison.Ordinal);
            Assert.DoesNotContain("1,25", text, StringComparison.Ordinal);
            Assert.Single(Regex.Matches(text, @"(?m)^  facet normal "));
            Assert.Equal(3, Regex.Matches(text, @"(?m)^      vertex ").Count);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AppliedPreviewAppliedAndOmittedOperations_ReconcileToSourceLedger()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "preview-applied.stl");
        var diagnostic = new Diagnostic(
            "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The source feature is physically present only in approximate preview geometry.",
            "Certified manufacturing geometry remains unavailable.",
            "Use a certified feature implementation.",
            SourceSpan.AtLine(28),
            "BO-L28");
        OperationAccountingRecord previewApplied = OperationAccountingRecord.PreviewApplied(
            "BO-L28",
            [SourceSpan.AtLine(28)],
            "BO",
            ["preview-solid:BO-L28"],
            diagnostic);
        OperationAccountingRecord applied = OperationAccountingRecord.Applied(
            "AK-L27",
            [SourceSpan.AtLine(27)],
            "AK",
            ["canonical-solid:AK-L27"]);
        OperationAccountingRecord omitted = CreateBlockedOperation("SC-L29", 29, "SC");

        try
        {
            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                CreateRequest(
                    PreviewExportFormat.StlAsciiPreview,
                    destination,
                    [previewApplied, omitted, applied]),
                CreateTriangle());

            Assert.True(report.Succeeded);
            CanonicalAppliedOperation canonicalReport = Assert.Single(report.AppliedOperations);
            Assert.Equal("AK-L27", canonicalReport.SourceFeatureId);
            Assert.Equal(
                "canonical-solid:AK-L27",
                Assert.Single(canonicalReport.GeometryResultIds));
            PreviewAppliedOperation previewReport = Assert.Single(report.PreviewAppliedOperations);
            Assert.Equal("BO-L28", previewReport.SourceFeatureId);
            Assert.Equal("preview-solid:BO-L28", Assert.Single(previewReport.GeometryResultIds));
            Assert.Equal("SC-L29", Assert.Single(report.OmittedOperations).SourceFeatureId);
            Assert.Equal(3, report.OperationAccountingCount);
            Assert.Equal(2, report.RepresentedOperationCount);
            Assert.Equal(
                report.OperationAccountingCount,
                report.AppliedOperations.Length +
                report.PreviewAppliedOperations.Length +
                report.OmittedOperations.Length);
            string text = await File.ReadAllTextAsync(destination);
            Assert.Contains("applied-operations-1", text, StringComparison.Ordinal);
            Assert.Contains("preview-applied-operations-1", text, StringComparison.Ordinal);
            Assert.Contains("omitted-operations-1", text, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("empty", PreviewExportCodes.EmptyMesh)]
    [InlineData("incomplete", PreviewExportCodes.IncompleteTriangle)]
    [InlineData("nonfinite", PreviewExportCodes.NonFiniteVertex)]
    [InlineData("invalid-index", PreviewExportCodes.InvalidIndex)]
    [InlineData("negative-index", PreviewExportCodes.InvalidIndex)]
    [InlineData("degenerate", PreviewExportCodes.DegenerateTriangle)]
    [InlineData("unsupported", PreviewExportCodes.FidelityUnavailable)]
    public async Task InvalidDisplayMesh_IsBlockedBeforeDestinationWrite(
        string scenario,
        string expectedCode)
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "blocked.preview.stl");

        try
        {
            Mesh mesh = CreateInvalidMesh(scenario);
            GeometryFidelity fidelity = scenario == "unsupported"
                ? GeometryFidelity.Unsupported
                : GeometryFidelity.ApproximatePreview;
            PreviewExportRequest request = CreateRequest(
                PreviewExportFormat.StlAsciiPreview,
                destination,
                fidelity: fidelity);

            PreviewExportReport report = await new PreviewExportService().ExportAsync(request, mesh);

            Assert.Equal(PreviewExportOutcome.Blocked, report.Outcome);
            Assert.Contains(report.Issues, issue => issue.Code == expectedCode);
            Assert.Null(report.OutputSha256);
            Assert.False(File.Exists(destination));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InvalidSemantics_IsBlockedEvenWhenDisplayMeshIsUsable()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "invalid-semantics.preview.stl");

        try
        {
            PreviewExportRequest request = CreateRequest(
                PreviewExportFormat.StlAsciiPreview,
                destination,
                semanticCompleteness: SemanticCompleteness.Invalid);

            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                request,
                CreateTriangle());

            Assert.Equal(PreviewExportOutcome.Blocked, report.Outcome);
            Assert.Contains(
                report.Issues,
                issue => issue.Code == PreviewExportCodes.SemanticsInvalid);
            Assert.False(File.Exists(destination));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SerializationFailure_PreservesPriorDestinationAndRemovesTemporaryFile()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "preserved.preview.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");
        var service = new PreviewExportService(async (stream, _, _, cancellationToken) =>
        {
            await stream.WriteAsync("partial replacement"u8.ToArray(), cancellationToken);
            throw new IOException("Injected writer failure.");
        });

        try
        {
            PreviewExportReport report = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StlAsciiPreview, destination),
                CreateTriangle());

            Assert.Equal(PreviewExportOutcome.Failed, report.Outcome);
            Assert.Contains(report.Issues, issue => issue.Code == PreviewExportCodes.WriteFailed);
            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            Assert.DoesNotContain(
                Directory.EnumerateFiles(directory),
                path => Path.GetFileName(path).Contains(".dstver-", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExperimentalStep_IsDeterministicProductRootedMillimetreWireOnlyPart21()
    {
        string directory = CreateTemporaryDirectory();
        string firstPath = Path.Combine(directory, "first.experimental-wire.step");
        string secondPath = Path.Combine(directory, "second.experimental-wire.step");
        OperationAccountingRecord omitted = CreateBlockedOperation("IK-L41", 41, "InnerContour");
        OperationAccountingRecord applied = OperationAccountingRecord.Applied(
            "AK-L40",
            [SourceSpan.AtLine(40)],
            "OuterContour",
            ["canonical-solid:AK-L40"]);

        try
        {
            var service = new PreviewExportService();
            PreviewExportReport first = await service.ExportAsync(
                CreateRequest(
                    PreviewExportFormat.StepWireExperimental,
                    firstPath,
                    [applied, omitted],
                    modelName: "Plate d'angle"),
                CreateTriangle());
            PreviewExportReport second = await service.ExportAsync(
                CreateRequest(
                    PreviewExportFormat.StepWireExperimental,
                    secondPath,
                    [applied, omitted],
                    modelName: "Plate d'angle"),
                CreateTriangle());

            Assert.True(first.Succeeded);
            Assert.True(second.Succeeded);
            Assert.True(first.IsWireOnly);
            Assert.Equal(first.OutputSha256, second.OutputSha256);
            byte[] firstBytes = await File.ReadAllBytesAsync(firstPath);
            Assert.Equal(firstBytes, await File.ReadAllBytesAsync(secondPath));
            Assert.All(firstBytes, value => Assert.InRange(value, (byte)0, (byte)127));

            string text = Encoding.ASCII.GetString(firstBytes);
            Assert.StartsWith("ISO-10303-21;\nHEADER;\n", text, StringComparison.Ordinal);
            Assert.EndsWith("ENDSEC;\nEND-ISO-10303-21;\n", text, StringComparison.Ordinal);
            Assert.Contains("FILE_NAME('Plate d''angle.experimental-wire.step'", text, StringComparison.Ordinal);
            Assert.Contains("'1970-01-01T00:00:00'", text, StringComparison.Ordinal);
            Assert.Contains("FILE_SCHEMA(('CONFIG_CONTROL_DESIGN'));", text, StringComparison.Ordinal);
            Assert.Contains(
                PreviewExportRequest.DisplayApproximationStatement,
                text,
                StringComparison.Ordinal);
            Assert.DoesNotContain("NOT FOR MANUFACTURING", text, StringComparison.Ordinal);
            Assert.Contains("WIRE ONLY", text, StringComparison.Ordinal);
            Assert.Contains("Fidelity=ApproximatePreview", text, StringComparison.Ordinal);
            Assert.Contains("AppliedOperations=1", text, StringComparison.Ordinal);
            Assert.Contains("OmittedOperations=1", text, StringComparison.Ordinal);
            Assert.Contains("OverlaysExcluded=true", text, StringComparison.Ordinal);
            Assert.Contains("SI_UNIT(.MILLI.,.METRE.)", text, StringComparison.Ordinal);
            Assert.Contains("GEOMETRIC_REPRESENTATION_CONTEXT(3)", text, StringComparison.Ordinal);
            Assert.Contains("GEOMETRIC_CURVE_SET(", text, StringComparison.Ordinal);
            Assert.Contains("GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION(", text, StringComparison.Ordinal);
            Assert.Contains("PRODUCT_DEFINITION_SHAPE(", text, StringComparison.Ordinal);
            Assert.Contains("SHAPE_DEFINITION_REPRESENTATION(", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MANIFOLD_SOLID_BREP", text, StringComparison.Ordinal);
            Assert.DoesNotContain("ADVANCED_BREP_SHAPE_REPRESENTATION", text, StringComparison.Ordinal);

            string[] entityLines = text.Split('\n')
                .Where(line => line.StartsWith('#'))
                .ToArray();
            Assert.NotEmpty(entityLines);
            Assert.All(entityLines, line => Assert.EndsWith(";", line, StringComparison.Ordinal));
            AssertPart21ReferencesResolve(entityLines);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static PreviewExportRequest CreateRequest(
        PreviewExportFormat format,
        string destination,
        IEnumerable<OperationAccountingRecord>? accounting = null,
        GeometryFidelity fidelity = GeometryFidelity.ApproximatePreview,
        SemanticCompleteness semanticCompleteness = SemanticCompleteness.Incomplete,
        string? modelName = null)
    {
        return new PreviewExportRequest(
            format,
            destination,
            SourceHash,
            fidelity,
            semanticCompleteness,
            accounting,
            modelName);
    }

    private static Mesh CreateTriangle()
    {
        return BuildMesh.CompileFromData(
            [
                new Vector3(1.25f, -2.5f, 3.75f),
                new Vector3(5.5f, -2.5f, 3.75f),
                new Vector3(1.25f, 4.25f, 3.75f)
            ],
            [0, 1, 2]);
    }

    private static Mesh CreateInvalidMesh(string scenario)
    {
        return scenario switch
        {
            "empty" => new Mesh(),
            "incomplete" => BuildMesh.CompileFromData(
                [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
                [0, 1]),
            "nonfinite" => BuildMesh.CompileFromData(
                [new Vector3(float.NaN, 0, 0), Vector3.UnitX, Vector3.UnitY],
                [0, 1, 2]),
            "invalid-index" => BuildMesh.CompileFromData(
                [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
                [0, 1, 3]),
            "negative-index" => BuildMesh.CompileFromData(
                [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
                [-1, 1, 2]),
            "degenerate" => BuildMesh.CompileFromData(
                [Vector3.Zero, Vector3.UnitX, new Vector3(2, 0, 0)],
                [0, 1, 2]),
            "unsupported" => CreateTriangle(),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown test scenario.")
        };
    }

    private static OperationAccountingRecord CreateBlockedOperation(
        string featureId,
        int line,
        string semanticKind)
    {
        var diagnostic = new Diagnostic(
            "DSTV-TEST-OPERATION-BLOCKED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Export,
            "Synthetic operation is intentionally omitted from preview output.",
            "The preview file is not manufacturing geometry.",
            "Use a validated canonical implementation.",
            SourceSpan.AtLine(line),
            featureId);
        return OperationAccountingRecord.Blocked(
            featureId,
            [SourceSpan.AtLine(line)],
            semanticKind,
            diagnostic);
    }

    private static void AssertPart21ReferencesResolve(IEnumerable<string> entityLines)
    {
        string[] lines = entityLines.ToArray();
        HashSet<int> definitions = lines
            .Select(line => Regex.Match(line, @"^#(?<id>\d+)="))
            .Where(match => match.Success)
            .Select(match => int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture))
            .ToHashSet();
        int[] references = lines
            .SelectMany(line => Regex.Matches(line[(line.IndexOf('=') + 1)..], @"#(?<id>\d+)")
                .Select(match => int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture)))
            .ToArray();

        Assert.Equal(lines.Length, definitions.Count);
        Assert.All(references, reference => Assert.Contains(reference, definitions));
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-preview-export-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
