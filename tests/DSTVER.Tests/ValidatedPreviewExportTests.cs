using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;

namespace DSTVER.Tests;

public sealed class ValidatedPreviewExportTests
{
    private const string SourceHash =
        "5d31f7b1cf0c28182b17eb25f9fb27d8ea1bfcae642477f1129007a29be7219c";
    private const string ArtifactDirectoryEnvironmentVariable =
        "DSTVER_EXPORT_VALIDATION_DIR";

    [Theory]
    [InlineData(PreviewExportFormat.StlValidatedBeta, "invalid.stl")]
    [InlineData(PreviewExportFormat.StepFacetedBeta, "invalid.step")]
    public async Task ValidatedSolidFormats_BlockOpenMeshBeforeDestinationWrite(
        PreviewExportFormat format,
        string fileName)
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, fileName);

        try
        {
            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                CreateRequest(format, destination),
                CreateOpenTriangle());

            Assert.Equal(PreviewExportOutcome.Blocked, report.Outcome);
            Assert.False(report.Succeeded);
            Assert.True(report.IsValidatedSolidMesh);
            Assert.False(report.IsWireOnly);
            Assert.Contains(
                report.Issues,
                issue => issue.Code == PreviewExportCodes.MeshNotPrintable);
            Assert.Contains(
                report.Issues,
                issue => issue.Code == PrintableMeshTopologyCodes.BoundaryEdge);
            Assert.NotNull(report.TopologyValidation);
            Assert.False(report.TopologyValidation!.IsPrintable);
            Assert.True(report.TopologyValidation.BoundaryEdgeCount > 0);
            Assert.Null(report.OutputByteCount);
            Assert.Null(report.OutputSha256);
            Assert.False(File.Exists(destination));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ValidatedStl_WritesCompactDisplayAndUnitsBearingDeterministicSolidName()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "validated-box.stl");
        string repeatedDestination = Path.Combine(directory, "validated-box-repeat.stl");

        try
        {
            var service = new PreviewExportService();
            PreviewExportReport report = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StlValidatedBeta, destination),
                CreateClosedBox());
            PreviewExportReport repeatedReport = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StlValidatedBeta, repeatedDestination),
                CreateClosedBox());

            Assert.True(report.Succeeded, FormatIssues(report));
            Assert.True(repeatedReport.Succeeded, FormatIssues(repeatedReport));
            Assert.NotNull(report.TopologyValidation);
            Assert.True(report.TopologyValidation!.IsPrintable);
            Assert.Equal(0, report.TopologyValidation.BoundaryEdgeCount);
            Assert.Equal(0, report.TopologyValidation.NonManifoldEdgeCount);
            Assert.Equal(0, report.TopologyValidation.WindingConflictCount);
            Assert.Equal(1, report.TopologyValidation.ConnectedComponentCount);
            Assert.Equal(12, report.TriangleCount);
            Assert.True(report.OutputByteCount > 0);
            Assert.Equal(64, report.OutputSha256?.Length);
            string geometrySha256 = Assert.IsType<string>(report.GeometrySha256);

            string[] lines = await File.ReadAllLinesAsync(destination);
            Match header = Regex.Match(
                lines[0],
                @"^solid (?<name>DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_(?<geometry>[0-9a-f]{12}))$",
                RegexOptions.CultureInvariant);
            Assert.True(header.Success, $"Unexpected ASCII STL header: {lines[0]}");
            Assert.Equal(geometrySha256[..12], header.Groups["geometry"].Value);
            Assert.Contains("DISPLAY_MODEL", header.Groups["name"].Value, StringComparison.Ordinal);
            Assert.Contains("APPROX", header.Groups["name"].Value, StringComparison.Ordinal);
            Assert.DoesNotContain(
                "NOT_FOR_MANUFACTURING",
                header.Groups["name"].Value,
                StringComparison.Ordinal);
            Assert.Contains("UNITS_MM", header.Groups["name"].Value, StringComparison.Ordinal);
            Assert.True(
                Encoding.ASCII.GetByteCount(lines[0]) < 80,
                $"ASCII STL header is unexpectedly long: {lines[0].Length} characters.");
            Assert.Equal($"endsolid {header.Groups["name"].Value}", lines[^1]);
            Assert.True(
                Encoding.ASCII.GetByteCount(lines[^1]) < 80,
                $"ASCII STL footer is unexpectedly long: {lines[^1].Length} characters.");
            Assert.Equal(12, lines.Count(line => line.StartsWith("  facet normal ", StringComparison.Ordinal)));
            Assert.Equal(36, lines.Count(line => line.StartsWith("      vertex ", StringComparison.Ordinal)));
            Assert.DoesNotContain(',', string.Join('\n', lines));
            Assert.Equal(report.GeometrySha256, repeatedReport.GeometrySha256);
            Assert.Equal(report.OutputByteCount, repeatedReport.OutputByteCount);
            Assert.Equal(report.OutputSha256, repeatedReport.OutputSha256);
            Assert.Equal(
                await File.ReadAllBytesAsync(destination),
                await File.ReadAllBytesAsync(repeatedDestination));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task FacetedStep_WritesProductRootedClosedFacetedBrepWithResolvedReferences()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "validated-box.step");

        try
        {
            OperationAccountingRecord applied = OperationAccountingRecord.Applied(
                "BO-L28",
                [SourceSpan.AtLine(28)],
                "BO",
                ["canonical-solid:BO-L28"]);
            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                CreateRequest(
                    PreviewExportFormat.StepFacetedBeta,
                    destination,
                    "Box d'essai",
                    [applied]),
                CreateClosedBox());

            Assert.True(report.Succeeded, FormatIssues(report));
            Assert.NotNull(report.TopologyValidation);
            Assert.True(report.TopologyValidation!.IsPrintable);
            Assert.False(report.IsWireOnly);

            byte[] bytes = await File.ReadAllBytesAsync(destination);
            Assert.All(bytes, value => Assert.InRange(value, (byte)0, (byte)127));
            string text = Encoding.ASCII.GetString(bytes);
            Assert.StartsWith("ISO-10303-21;\nHEADER;\n", text, StringComparison.Ordinal);
            Assert.EndsWith("ENDSEC;\nEND-ISO-10303-21;\n", text, StringComparison.Ordinal);
            Assert.Contains(
                "FILE_NAME('Box d''essai.faceted-beta.step'",
                text,
                StringComparison.Ordinal);
            Assert.Contains("FILE_SCHEMA(('CONFIG_CONTROL_DESIGN'));", text, StringComparison.Ordinal);
            Assert.Contains("FACETED B-REP BETA", text, StringComparison.Ordinal);
            Assert.Contains(
                PreviewExportRequest.DisplayApproximationStatement,
                text,
                StringComparison.Ordinal);
            Assert.DoesNotContain("NOT FOR MANUFACTURING", text, StringComparison.Ordinal);
            Assert.Contains("AppliedOperations=1", text, StringComparison.Ordinal);
            Assert.Contains("SI_UNIT(.MILLI.,.METRE.)", text, StringComparison.Ordinal);
            Assert.Contains("PRODUCT_DEFINITION_SHAPE(", text, StringComparison.Ordinal);
            Assert.Contains("SHAPE_DEFINITION_REPRESENTATION(", text, StringComparison.Ordinal);
            Assert.Contains("SHAPE_REPRESENTATION_RELATIONSHIP(", text, StringComparison.Ordinal);
            Assert.Contains("FACETED_BREP_SHAPE_REPRESENTATION(", text, StringComparison.Ordinal);
            Assert.Contains("CLOSED_SHELL(", text, StringComparison.Ordinal);
            Assert.Contains("FACETED_BREP(", text, StringComparison.Ordinal);
            Assert.Equal(12, Regex.Matches(text, @"(?m)^#\d+=FACE_SURFACE\(").Count);
            Assert.Equal(12, Regex.Matches(text, @"(?m)^#\d+=FACE_OUTER_BOUND\(").Count);
            Assert.Equal(12, Regex.Matches(text, @"(?m)^#\d+=POLY_LOOP\(").Count);
            Assert.DoesNotContain("NaN", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Infinity", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("GEOMETRIC_CURVE_SET(", text, StringComparison.Ordinal);
            Assert.DoesNotContain(
                "GEOMETRICALLY_BOUNDED_WIREFRAME_SHAPE_REPRESENTATION(",
                text,
                StringComparison.Ordinal);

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

    [Fact]
    public async Task FacetedStep_UsesTheSameNeighborhoodWeldAsTopologyPreflight()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "coordinate-welded-box.step");

        try
        {
            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                CreateRequest(PreviewExportFormat.StepFacetedBeta, destination),
                CreateClosedBoxWithSubToleranceSeam());

            Assert.True(report.Succeeded, FormatIssues(report));
            Assert.NotNull(report.TopologyValidation);
            Assert.True(report.TopologyValidation!.IsPrintable);
            Assert.Equal(
                report.TopologyValidation.InputVertexCount,
                report.TopologyValidation.WeldedVertexCount);
            Assert.Equal(report.VertexCount, report.TopologyValidation.WeldedVertexCount);

            string text = await File.ReadAllTextAsync(destination);
            int cartesianPointCount =
                Regex.Matches(text, @"(?m)^#\d+=CARTESIAN_POINT\(").Count;
            Assert.Equal(
                report.TopologyValidation.WeldedVertexCount + 1,
                cartesianPointCount);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ValidatedStl_SerializesTheExactCanonicalMeshAcceptedByPreflight()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "coordinate-welded-box.stl");

        try
        {
            Mesh source = CreateClosedBoxWithSubToleranceSeam();
            PreviewExportReport report = await new PreviewExportService().ExportAsync(
                CreateRequest(PreviewExportFormat.StlValidatedBeta, destination),
                source);

            Assert.True(report.Succeeded, FormatIssues(report));
            Assert.NotNull(report.TopologyValidation);
            Assert.True(report.TopologyValidation!.IsPrintable);
            Assert.True(report.VertexCount < source.Vertices.Count);
            Assert.Equal(
                report.TopologyValidation.InputVertexCount,
                report.TopologyValidation.WeldedVertexCount);
            Assert.Equal(report.VertexCount, report.TopologyValidation.WeldedVertexCount);

            string[] serializedVertices = (await File.ReadAllLinesAsync(destination))
                .Where(line => line.StartsWith("      vertex ", StringComparison.Ordinal))
                .Select(line => line.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(report.VertexCount, serializedVertices.Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ValidatedConsumerArtifacts_AreEmittedFromOnePrintableSnapshot()
    {
        string? requestedDirectory =
            Environment.GetEnvironmentVariable(ArtifactDirectoryEnvironmentVariable);
        bool preserveArtifacts = !string.IsNullOrWhiteSpace(requestedDirectory);
        string directory = preserveArtifacts
            ? Path.GetFullPath(requestedDirectory!)
            : CreateTemporaryDirectory();
        Directory.CreateDirectory(directory);
        string stlPath = Path.Combine(directory, "dstver-validated-box.stl");
        string stepPath = Path.Combine(directory, "dstver-faceted-box.step");

        try
        {
            Mesh box = CreateClosedBox();
            var service = new PreviewExportService();
            PreviewExportReport stl = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StlValidatedBeta, stlPath, "DSTVER validation box"),
                box);
            PreviewExportReport step = await service.ExportAsync(
                CreateRequest(PreviewExportFormat.StepFacetedBeta, stepPath, "DSTVER validation box"),
                box);

            Assert.True(stl.Succeeded, FormatIssues(stl));
            Assert.True(step.Succeeded, FormatIssues(step));
            Assert.Equal(stl.GeometrySha256, step.GeometrySha256);
            Assert.True(stl.TopologyValidation!.IsPrintable);
            Assert.True(step.TopologyValidation!.IsPrintable);

            var manifest = new
            {
                sourceSha256 = SourceHash,
                geometrySha256 = stl.GeometrySha256,
                topology = new
                {
                    passesClosedManifoldGate =
                        stl.TopologyValidation.PassesClosedManifoldGate,
                    inputVertices = stl.TopologyValidation.InputVertexCount,
                    weldedVertices = stl.TopologyValidation.WeldedVertexCount,
                    triangles = stl.TopologyValidation.AcceptedTriangleCount,
                    boundaryEdges = stl.TopologyValidation.BoundaryEdgeCount,
                    nonManifoldEdges = stl.TopologyValidation.NonManifoldEdgeCount,
                    windingConflicts = stl.TopologyValidation.WindingConflictCount,
                    components = stl.TopologyValidation.ConnectedComponentCount,
                    signedVolumeMm3 = stl.TopologyValidation.SignedVolumeCubicMillimetres,
                    weldToleranceMm = stl.TopologyValidation.WeldToleranceMillimetres
                },
                stl = new
                {
                    path = Path.GetFileName(stlPath),
                    bytes = stl.OutputByteCount,
                    sha256 = stl.OutputSha256
                },
                step = new
                {
                    path = Path.GetFileName(stepPath),
                    bytes = step.OutputByteCount,
                    sha256 = step.OutputSha256
                }
            };
            await File.WriteAllTextAsync(
                Path.Combine(directory, "export-manifest.json"),
                JsonSerializer.Serialize(
                    manifest,
                    new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);

            Assert.True(File.Exists(stlPath));
            Assert.True(File.Exists(stepPath));
        }
        finally
        {
            if (!preserveArtifacts)
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static PreviewExportRequest CreateRequest(
        PreviewExportFormat format,
        string destination,
        string modelName = "DSTVER validated box",
        IEnumerable<OperationAccountingRecord>? accounting = null)
    {
        return new PreviewExportRequest(
            format,
            destination,
            SourceHash,
            GeometryFidelity.ApproximatePreview,
            SemanticCompleteness.Incomplete,
            accounting,
            modelName: modelName);
    }

    private static Mesh CreateOpenTriangle()
    {
        return BuildMesh.CompileFromData(
            [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            [0, 1, 2]);
    }

    private static Mesh CreateClosedBox()
    {
        Vector3[] vertices =
        [
            new(-10, -15, -20),
            new(10, -15, -20),
            new(10, 15, -20),
            new(-10, 15, -20),
            new(-10, -15, 20),
            new(10, -15, 20),
            new(10, 15, 20),
            new(-10, 15, 20)
        ];
        int[] triangles =
        [
            0, 2, 1, 0, 3, 2,
            4, 5, 6, 4, 6, 7,
            0, 1, 5, 0, 5, 4,
            1, 2, 6, 1, 6, 5,
            2, 3, 7, 2, 7, 6,
            3, 0, 4, 3, 4, 7
        ];
        return BuildMesh.CompileFromData(vertices, triangles);
    }

    private static Mesh CreateClosedBoxWithSubToleranceSeam()
    {
        Mesh indexed = CreateClosedBox();
        float weldTolerance = (float)PrintableMeshTopologyValidator
            .Validate(indexed)
            .WeldToleranceMillimetres;
        double ratio = indexed.Vertices[0].X / weldTolerance;
        double roundingBoundary = Math.Floor(ratio) + 0.5;
        float firstSeamX = (float)((roundingBoundary - 0.2) * weldTolerance);
        float secondSeamX = (float)((roundingBoundary + 0.2) * weldTolerance);
        var vertices = new List<Vector3>(indexed.Triangles.Count);
        var indices = new List<int>(indexed.Triangles.Count);
        bool wroteExactSeamVertex = false;
        foreach (int sourceIndex in indexed.Triangles)
        {
            Vector3 point = indexed.Vertices[sourceIndex];
            if (sourceIndex == 0)
            {
                point.X = wroteExactSeamVertex ? secondSeamX : firstSeamX;
                wroteExactSeamVertex = true;
            }

            indices.Add(vertices.Count);
            vertices.Add(point);
        }

        return BuildMesh.CompileFromData(vertices, indices);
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

    private static string FormatIssues(PreviewExportReport report) =>
        string.Join(
            Environment.NewLine,
            report.Issues.Select(issue => $"[{issue.Code}] {issue.Message}"));

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-validated-export-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
