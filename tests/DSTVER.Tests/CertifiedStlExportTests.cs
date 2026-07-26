using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Tests;

public sealed class CertifiedStlExportTests
{
    private const string SourceHash = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string GeometryHash = "2222222222222222222222222222222222222222222222222222222222222222";
    private const string AlgorithmVersion = "canonical-stl-tests-v1";
    private const string OptionsFingerprint = "profile=B;dimensionalToleranceMm=0.05";

    [Fact]
    public async Task AsciiExport_IsLocaleInvariantAndDeterministic()
    {
        string directory = CreateTemporaryDirectory();
        string firstPath = Path.Combine(directory, "first.stl");
        string secondPath = Path.Combine(directory, "second.stl");
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            var service = new CertifiedStlExportService();

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            CertifiedStlExportReport first = await service.ExportAsync(
                CreateRequest(firstPath, ExportFormat.StlAscii),
                snapshot,
                CreateContext(snapshot));

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar-SA");
            CertifiedStlExportReport second = await service.ExportAsync(
                CreateRequest(secondPath, ExportFormat.StlAscii),
                snapshot,
                CreateContext(snapshot));

            Assert.Equal(ExportOutcome.Succeeded, first.Outcome);
            Assert.Equal(ExportOutcome.Succeeded, second.Outcome);
            Assert.Equal(first.PipelineReport.OutputSha256, second.PipelineReport.OutputSha256);
            Assert.Equal(await File.ReadAllBytesAsync(firstPath), await File.ReadAllBytesAsync(secondPath));
            string text = await File.ReadAllTextAsync(firstPath);
            Assert.Contains("vertex 100.125 -20.25 5.5", text, StringComparison.Ordinal);
            Assert.DoesNotContain("100,125", text, StringComparison.Ordinal);
            Assert.Contains("millimetres_assumed", text, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task BinaryExport_IsDeterministicAcrossFacetCollectionOrder()
    {
        string directory = CreateTemporaryDirectory();
        string firstPath = Path.Combine(directory, "first.stl");
        string secondPath = Path.Combine(directory, "second.stl");

        try
        {
            ExportSnapshot firstSnapshot = CreateSnapshot(CreateTetrahedron(reverseFacetCollection: false));
            ExportSnapshot secondSnapshot = CreateSnapshot(CreateTetrahedron(reverseFacetCollection: true));
            var service = new CertifiedStlExportService();

            CertifiedStlExportReport first = await service.ExportAsync(
                CreateRequest(firstPath, ExportFormat.StlBinary),
                firstSnapshot,
                CreateContext(firstSnapshot));
            CertifiedStlExportReport second = await service.ExportAsync(
                CreateRequest(secondPath, ExportFormat.StlBinary),
                secondSnapshot,
                CreateContext(secondSnapshot));

            Assert.Equal(ExportOutcome.Succeeded, first.Outcome);
            Assert.Equal(ExportOutcome.Succeeded, second.Outcome);
            Assert.Equal(first.PipelineReport.OutputSha256, second.PipelineReport.OutputSha256);
            byte[] bytes = await File.ReadAllBytesAsync(firstPath);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(secondPath));
            Assert.Equal(
                Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
                first.PipelineReport.OutputSha256);
            Assert.Equal(284L, new FileInfo(firstPath).Length);
            Assert.Equal(4U, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(80, 4)));
            float firstVertexX = BitConverter.Int32BitsToSingle(
                BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(96, 4)));
            Assert.Equal(100.125f, firstVertexX);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AsciiAndBinary_ReadBackMetricsHaveParity()
    {
        string directory = CreateTemporaryDirectory();
        string asciiPath = Path.Combine(directory, "part-ascii.stl");
        string binaryPath = Path.Combine(directory, "part-binary.stl");

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            var service = new CertifiedStlExportService();
            CertifiedStlExportReport ascii = await service.ExportAsync(
                CreateRequest(asciiPath, ExportFormat.StlAscii),
                snapshot,
                CreateContext(snapshot));
            CertifiedStlExportReport binary = await service.ExportAsync(
                CreateRequest(binaryPath, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot));

            StlReadBackValidationReport asciiReadBack = Assert.IsType<StlReadBackValidationReport>(ascii.ReadBackValidation);
            StlReadBackValidationReport binaryReadBack = Assert.IsType<StlReadBackValidationReport>(binary.ReadBackValidation);
            Assert.True(asciiReadBack.IsValid);
            Assert.True(binaryReadBack.IsValid);
            Assert.Equal(asciiReadBack.Actual.TriangleCount, binaryReadBack.Actual.TriangleCount);
            Assert.Equal(asciiReadBack.Actual.Bounds, binaryReadBack.Actual.Bounds);
            Assert.Equal(
                asciiReadBack.Actual.SignedVolumeCubicMillimetres,
                binaryReadBack.Actual.SignedVolumeCubicMillimetres,
                precision: 12);
            Assert.Equal(
                asciiReadBack.Actual.AbsoluteVolumeCubicMillimetres,
                binaryReadBack.Actual.AbsoluteVolumeCubicMillimetres,
                precision: 12);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task SuccessfulRoundTrip_RecordsBoundsVolumeUnitsAndPendingReleaseGates()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot));

            Assert.Equal(ExportOutcome.Succeeded, report.Outcome);
            Assert.True(report.IsInternallyValidated);
            Assert.False(report.IsThirdPartyValidationComplete);
            Assert.False(report.IsReleaseCertified);
            Assert.False(report.CertificationGatePassed);
            Assert.Equal(ThirdPartyStlValidationStatus.PendingUnavailableOffline, report.ThirdPartyValidation);
            Assert.Equal("millimetres assumed", report.Metadata["units"]);
            Assert.Contains("unavailable", report.Metadata["thirdPartyValidationMessage"], StringComparison.OrdinalIgnoreCase);
            Assert.Contains("individual manufacturing-feature dimensions", report.Metadata["featureDimensionValidation"], StringComparison.Ordinal);
            Assert.StartsWith("blocked", report.Metadata["releaseCertification"], StringComparison.Ordinal);

            StlReadBackValidationReport readBack = Assert.IsType<StlReadBackValidationReport>(report.ReadBackValidation);
            Assert.Equal(4, readBack.Actual.TriangleCount);
            Assert.Equal(
                new AxisAlignedBounds3D(
                    new Point3D(100.125, -20.25, 5.5),
                    new Point3D(102.375, -16.75, 10.25)),
                readBack.Actual.Bounds);
            Assert.Equal(6.234375, readBack.Expected.SignedVolumeCubicMillimetres, precision: 12);
            Assert.Equal(readBack.Expected.SignedVolumeCubicMillimetres, readBack.Actual.SignedVolumeCubicMillimetres, precision: 12);
            Assert.Equal(0.05, readBack.BoundsToleranceMillimetres, precision: 12);
            Assert.True(readBack.VolumeToleranceCubicMillimetres > 0.0);
            Assert.All(
                report.PipelineReport.Stages,
                stage => Assert.Contains("millimetres assumed", stage.Message, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task PreflightRejection_DoesNotOverwriteExistingDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            PartLifecycleStatus lifecycle = CreateLifecycle(
                GeometryFidelity.ApproximatePreview,
                eligible: false);
            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot, lifecycle));

            Assert.Equal(ExportOutcome.Blocked, report.Outcome);
            Assert.Contains(
                report.PipelineReport.Eligibility.BlockingReasons,
                reason => reason.Code == ExportBlockCodes.GeometryApproximate);
            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task InvalidTopology_DoesNotOverwriteExistingDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");

        try
        {
            CanonicalTopology valid = CreateTetrahedron();
            List<TopologyFacet> facets = valid.Facets.ToList();
            TopologyFacet first = facets[0];
            facets.Add(new TopologyFacet(
                new FacetId(100),
                first.OwnerFaceId,
                first.A,
                first.B,
                first.C,
                first.Provenance));
            var invalid = new CanonicalTopology(
                valid.Vertices,
                valid.Edges,
                valid.Loops,
                valid.Faces,
                facets,
                valid.Shells,
                valid.Solids);
            ExportSnapshot snapshot = CreateSnapshot(invalid);

            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot));

            Assert.Equal(ExportOutcome.Blocked, report.Outcome);
            Assert.Contains(
                report.PipelineReport.Eligibility.BlockingReasons,
                reason => reason.Code == ExportBlockCodes.InvalidTopology);
            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CancellationDuringSerialization_PreservesExistingDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");
        using var cancellation = new CancellationTokenSource();
        var progress = new InlineProgress<CertifiedStlExportProgress>(update =>
        {
            if (update.Stage == CertifiedStlProgressStage.Serialization && update.CompletedTriangles >= 256)
            {
                cancellation.Cancel();
            }
        });

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateManyTetrahedra(80));
            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot),
                progress,
                cancellation.Token);

            Assert.Equal(ExportOutcome.Cancelled, report.Outcome);
            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
            Assert.Contains(
                report.PipelineReport.Stages,
                stage => stage.Status == ExportStageStatus.Cancelled);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ReadBackCorruptionBeforeCommit_PreservesExistingDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");
        bool corrupted = false;
        var progress = new InlineProgress<CertifiedStlExportProgress>(update =>
        {
            if (corrupted || update.Stage != CertifiedStlProgressStage.ReadBackValidation)
            {
                return;
            }

            string pattern = $".{Path.GetFileName(destination)}.dstver-*.tmp";
            string temporary = Assert.Single(Directory.GetFiles(directory, pattern));
            File.WriteAllText(temporary, "corrupt temporary STL");
            corrupted = true;
        });

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot),
                progress);

            Assert.True(corrupted);
            Assert.Equal(ExportOutcome.Failed, report.Outcome);
            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
            Assert.Contains(
                report.PipelineReport.Stages,
                stage => stage.Code == CertifiedStlExportCodes.ReadBackFailed);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task UnsupportedStepRequest_IsBlockedBeforeFileAccess()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.step");

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StepDeveloperExperimental),
                snapshot,
                CreateContext(snapshot));

            Assert.Equal(ExportOutcome.Blocked, report.Outcome);
            Assert.False(File.Exists(destination));
            Assert.Contains(
                report.PipelineReport.Eligibility.BlockingReasons,
                reason => reason.Code == CertifiedStlExportCodes.StlFormatRequired);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ProgressReportsAllPipelineStages()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        var updates = new List<CertifiedStlExportProgress>();
        var progress = new InlineProgress<CertifiedStlExportProgress>(updates.Add);

        try
        {
            ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
            CertifiedStlExportReport report = await new CertifiedStlExportService().ExportAsync(
                CreateRequest(destination, ExportFormat.StlBinary),
                snapshot,
                CreateContext(snapshot),
                progress);

            Assert.Equal(ExportOutcome.Succeeded, report.Outcome);
            Assert.Contains(updates, update => update.Stage == CertifiedStlProgressStage.Preflight);
            Assert.Contains(updates, update => update.Stage == CertifiedStlProgressStage.Serialization);
            Assert.Contains(updates, update => update.Stage == CertifiedStlProgressStage.ReadBackValidation);
            Assert.Contains(updates, update => update.Stage == CertifiedStlProgressStage.AtomicCommit);
            Assert.Contains(updates, update => update.Stage == CertifiedStlProgressStage.Completed);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task IndependentReader_ReportsMalformedStlWithoutClaimingSuccess()
    {
        string directory = CreateTemporaryDirectory();
        string filePath = Path.Combine(directory, "malformed.stl");
        await File.WriteAllTextAsync(filePath, "not an STL");

        try
        {
            StlReadBackValidationReport report = await StlReadBackValidator.ValidateAsync(
                filePath,
                ExportFormat.StlAscii,
                CreateTetrahedron(),
                GeometryToleranceContext.ManufacturingDefault);

            Assert.False(report.IsValid);
            Assert.Contains(report.Issues, issue => issue.Code == CertifiedStlExportCodes.InvalidStl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static ExportRequest CreateRequest(string destination, ExportFormat format) =>
        new(
            format,
            destination,
            ExportMode.CertifiedProduction,
            GeometryToleranceContext.ManufacturingDefault);

    private static ExportSnapshot CreateSnapshot(CanonicalTopology topology) =>
        new(
            topology,
            TopologyValidator.Validate(topology),
            SourceHash,
            GeometryHash,
            AlgorithmVersion,
            OptionsFingerprint);

    private static ExportEvaluationContext CreateContext(
        ExportSnapshot snapshot,
        PartLifecycleStatus? lifecycle = null) =>
        new(
            snapshot.SourceSha256,
            snapshot.GeometrySha256,
            snapshot.GeometryAlgorithmVersion,
            snapshot.GeometryOptionsFingerprint,
            lifecycle ?? CreateLifecycle(GeometryFidelity.ExactValidated, eligible: true),
            Array.Empty<OperationAccountingRecord>());

    private static PartLifecycleStatus CreateLifecycle(GeometryFidelity fidelity, bool eligible)
    {
        ExportEligibility exportEligibility = eligible
            ? ExportEligibility.Eligible()
            : ExportEligibility.Blocked(new ExportBlockReason(
                "TEST-EXPORT-BLOCKED",
                "Synthetic blocked lifecycle."));
        return new PartLifecycleStatus(
            SourceHash,
            SemanticCompleteness.Complete,
            fidelity,
            exportEligibility);
    }

    private static CanonicalTopology CreateTetrahedron(bool reverseFacetCollection = false)
    {
        TopologyParts parts = CreateTetrahedronParts(
            idOffset: 0,
            offset: new Point3D(100.125, -20.25, 5.5));
        if (reverseFacetCollection)
        {
            parts.Facets.Reverse();
        }

        return parts.ToTopology();
    }

    private static CanonicalTopology CreateManyTetrahedra(int count)
    {
        var combined = new TopologyParts();
        for (int index = 0; index < count; index++)
        {
            TopologyParts part = CreateTetrahedronParts(
                idOffset: index * 10,
                offset: new Point3D(index * 20.0, 0.0, 0.0));
            combined.Add(part);
        }

        return combined.ToTopology();
    }

    private static TopologyParts CreateTetrahedronParts(int idOffset, Point3D offset)
    {
        var provenance = new TopologyProvenance($"synthetic-tetrahedron-{idOffset}", "profile");
        TopologyVertex[] vertices =
        {
            new(new VertexId(idOffset), offset, provenance),
            new(new VertexId(idOffset + 1), offset + new Vector3D(2.25, 0.0, 0.0), provenance),
            new(new VertexId(idOffset + 2), offset + new Vector3D(0.0, 3.5, 0.0), provenance),
            new(new VertexId(idOffset + 3), offset + new Vector3D(0.0, 0.0, 4.75), provenance)
        };
        TopologyEdge[] edges =
        {
            new(new EdgeId(idOffset), new VertexId(idOffset), new VertexId(idOffset + 1), provenance),
            new(new EdgeId(idOffset + 1), new VertexId(idOffset + 1), new VertexId(idOffset + 2), provenance),
            new(new EdgeId(idOffset + 2), new VertexId(idOffset + 2), new VertexId(idOffset), provenance),
            new(new EdgeId(idOffset + 3), new VertexId(idOffset), new VertexId(idOffset + 3), provenance),
            new(new EdgeId(idOffset + 4), new VertexId(idOffset + 1), new VertexId(idOffset + 3), provenance),
            new(new EdgeId(idOffset + 5), new VertexId(idOffset + 2), new VertexId(idOffset + 3), provenance)
        };
        TopologyLoop[] loops =
        {
            new(new LoopId(idOffset), [new(new EdgeId(idOffset + 2), true), new(new EdgeId(idOffset + 1), true), new(new EdgeId(idOffset), true)], provenance),
            new(new LoopId(idOffset + 1), [new(new EdgeId(idOffset)), new(new EdgeId(idOffset + 4)), new(new EdgeId(idOffset + 3), true)], provenance),
            new(new LoopId(idOffset + 2), [new(new EdgeId(idOffset + 3)), new(new EdgeId(idOffset + 5), true), new(new EdgeId(idOffset + 2))], provenance),
            new(new LoopId(idOffset + 3), [new(new EdgeId(idOffset + 1)), new(new EdgeId(idOffset + 5)), new(new EdgeId(idOffset + 4), true)], provenance)
        };
        TopologyFace[] faces = Enumerable.Range(0, 4)
            .Select(index => new TopologyFace(
                new FaceId(idOffset + index),
                new LoopId(idOffset + index),
                provenance: provenance))
            .ToArray();
        TopologyFacet[] facets =
        {
            new(new FacetId(idOffset), new FaceId(idOffset), new VertexId(idOffset), new VertexId(idOffset + 2), new VertexId(idOffset + 1), provenance),
            new(new FacetId(idOffset + 1), new FaceId(idOffset + 1), new VertexId(idOffset), new VertexId(idOffset + 1), new VertexId(idOffset + 3), provenance),
            new(new FacetId(idOffset + 2), new FaceId(idOffset + 2), new VertexId(idOffset), new VertexId(idOffset + 3), new VertexId(idOffset + 2), provenance),
            new(new FacetId(idOffset + 3), new FaceId(idOffset + 3), new VertexId(idOffset + 1), new VertexId(idOffset + 2), new VertexId(idOffset + 3), provenance)
        };
        var shell = new TopologyShell(new ShellId(idOffset), faces.Select(face => face.Id), provenance);
        var solid = new TopologySolid(new SolidId(idOffset), [shell.Id], provenance);
        return new TopologyParts(vertices, edges, loops, faces, facets, [shell], [solid]);
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-certified-stl-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void AssertNoTemporaryFiles(string directory, string destination)
    {
        string pattern = $".{Path.GetFileName(destination)}.dstver-*.tmp";
        Assert.Empty(Directory.GetFiles(directory, pattern));
    }

    private sealed class InlineProgress<T>(Action<T> callback) : IProgress<T>
    {
        public void Report(T value) => callback(value);
    }

    private sealed class TopologyParts
    {
        public TopologyParts()
        {
        }

        public TopologyParts(
            IEnumerable<TopologyVertex> vertices,
            IEnumerable<TopologyEdge> edges,
            IEnumerable<TopologyLoop> loops,
            IEnumerable<TopologyFace> faces,
            IEnumerable<TopologyFacet> facets,
            IEnumerable<TopologyShell> shells,
            IEnumerable<TopologySolid> solids)
        {
            Vertices.AddRange(vertices);
            Edges.AddRange(edges);
            Loops.AddRange(loops);
            Faces.AddRange(faces);
            Facets.AddRange(facets);
            Shells.AddRange(shells);
            Solids.AddRange(solids);
        }

        public List<TopologyVertex> Vertices { get; } = new();
        public List<TopologyEdge> Edges { get; } = new();
        public List<TopologyLoop> Loops { get; } = new();
        public List<TopologyFace> Faces { get; } = new();
        public List<TopologyFacet> Facets { get; } = new();
        public List<TopologyShell> Shells { get; } = new();
        public List<TopologySolid> Solids { get; } = new();

        public void Add(TopologyParts other)
        {
            Vertices.AddRange(other.Vertices);
            Edges.AddRange(other.Edges);
            Loops.AddRange(other.Loops);
            Faces.AddRange(other.Faces);
            Facets.AddRange(other.Facets);
            Shells.AddRange(other.Shells);
            Solids.AddRange(other.Solids);
        }

        public CanonicalTopology ToTopology() => new(
            Vertices,
            Edges,
            Loops,
            Faces,
            Facets,
            Shells,
            Solids);
    }
}
