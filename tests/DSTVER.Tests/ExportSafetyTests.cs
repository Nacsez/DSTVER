using System.Security.Cryptography;
using System.Text;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry.Topology;

namespace DSTVER.Tests;

public sealed class ExportSafetyTests
{
    private const string SourceHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string OtherSourceHash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string GeometryHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";
    private const string OtherGeometryHash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
    private const string AlgorithmVersion = "canonical-v1";
    private const string OptionsFingerprint = "profile=B;dimensionalToleranceMm=0.05";

    [Fact]
    public void Evaluate_ExactValidatedCurrentSnapshot_IsEligible()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        ExportRequest request = CreateRequest();
        ExportEvaluationContext context = CreateContext(snapshot);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(request, snapshot, context);

        Assert.True(result.IsEligible);
        Assert.Empty(result.BlockingReasons);
        Assert.Equal(ExportUnits.Millimetres, request.Units);
    }

    [Fact]
    public void Evaluate_StaleSourceAndGeometryHashes_AreBlocked()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        ExportEvaluationContext context = CreateContext(
            snapshot,
            activeSourceSha256: OtherSourceHash,
            activeGeometrySha256: OtherGeometryHash,
            lifecycle: CreateLifecycle(OtherSourceHash));

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(CreateRequest(), snapshot, context);

        AssertReason(result, ExportBlockCodes.SourceSnapshotStale);
        AssertReason(result, ExportBlockCodes.GeometrySnapshotStale);
        Assert.DoesNotContain(
            result.BlockingReasons,
            reason => reason.Code == ExportBlockCodes.LifecycleSourceMismatch);
    }

    [Fact]
    public void Evaluate_LifecycleForDifferentSource_IsBlocked()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        ExportEvaluationContext context = CreateContext(
            snapshot,
            lifecycle: CreateLifecycle(OtherSourceHash));

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(CreateRequest(), snapshot, context);

        AssertReason(result, ExportBlockCodes.LifecycleSourceMismatch);
    }

    [Theory]
    [InlineData(GeometryFidelity.ApproximatePreview, ExportBlockCodes.GeometryApproximate)]
    [InlineData(GeometryFidelity.Unsupported, ExportBlockCodes.GeometryUnsupported)]
    [InlineData(GeometryFidelity.Failed, ExportBlockCodes.GeometryFailed)]
    public void Evaluate_NonExactGeometry_IsBlocked(
        GeometryFidelity fidelity,
        string expectedCode)
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        PartLifecycleStatus lifecycle = CreateLifecycle(SourceHash, fidelity: fidelity, eligible: false);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot, lifecycle: lifecycle));

        AssertReason(result, expectedCode);
        AssertReason(result, ExportBlockCodes.LifecycleBlocked);
    }

    [Theory]
    [InlineData(SemanticCompleteness.Incomplete, ExportBlockCodes.SemanticIncomplete)]
    [InlineData(SemanticCompleteness.Invalid, ExportBlockCodes.SemanticInvalid)]
    public void Evaluate_IncompleteOrInvalidSemantics_AreBlocked(
        SemanticCompleteness completeness,
        string expectedCode)
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        PartLifecycleStatus lifecycle = CreateLifecycle(
            SourceHash,
            completeness,
            GeometryFidelity.ExactValidated,
            eligible: false);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot, lifecycle: lifecycle));

        AssertReason(result, expectedCode);
    }

    [Fact]
    public void Evaluate_EmptyTopology_IsBlockedAsEmptyAndInvalid()
    {
        var empty = new CanonicalTopology(
            Array.Empty<TopologyVertex>(),
            Array.Empty<TopologyEdge>(),
            Array.Empty<TopologyLoop>(),
            Array.Empty<TopologyFace>(),
            Array.Empty<TopologyFacet>(),
            Array.Empty<TopologyShell>(),
            Array.Empty<TopologySolid>());
        ExportSnapshot snapshot = CreateSnapshot(empty);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot));

        AssertReason(result, ExportBlockCodes.EmptyGeometry);
        AssertReason(result, ExportBlockCodes.InvalidTopology);
    }

    [Fact]
    public void Evaluate_NonEmptyInvalidTopology_IsBlockedWithValidatorEvidence()
    {
        CanonicalTopology valid = CreateTetrahedron();
        List<TopologyFacet> facets = valid.Facets.ToList();
        TopologyFacet facet = facets[0];
        facets.Add(new TopologyFacet(
            new FacetId(100),
            facet.OwnerFaceId,
            facet.A,
            facet.C,
            facet.B,
            new TopologyProvenance("ak-10", "profile", 10)));
        var invalid = new CanonicalTopology(
            valid.Vertices,
            valid.Edges,
            valid.Loops,
            valid.Faces,
            facets,
            valid.Shells,
            valid.Solids);
        ExportSnapshot snapshot = CreateSnapshot(invalid);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot));

        ExportBlockReason reason = Assert.Single(result.BlockingReasons.Where(
            candidate => candidate.Code == ExportBlockCodes.InvalidTopology &&
                         candidate.FeatureId == "ak-10"));
        Assert.Equal(SourceSpan.AtLine(10), reason.SourceSpan);
        Assert.Contains("TOP007", reason.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_InvalidTopologyPairedWithStaleValidReport_IsStillBlocked()
    {
        CanonicalTopology valid = CreateTetrahedron();
        TopologyValidationReport staleValidReport = TopologyValidator.Validate(valid);
        List<TopologyFacet> facets = valid.Facets.ToList();
        TopologyFacet facet = facets[0];
        facets.Add(new TopologyFacet(
            new FacetId(100),
            facet.OwnerFaceId,
            facet.A,
            facet.C,
            facet.B,
            new TopologyProvenance("ak-stale-report", "profile", 11)));
        var invalid = new CanonicalTopology(
            valid.Vertices,
            valid.Edges,
            valid.Loops,
            valid.Faces,
            facets,
            valid.Shells,
            valid.Solids);
        var snapshot = new ExportSnapshot(
            invalid,
            staleValidReport,
            SourceHash,
            GeometryHash,
            AlgorithmVersion,
            OptionsFingerprint);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot));

        AssertReason(result, ExportBlockCodes.InvalidTopology);
    }

    [Fact]
    public void Evaluate_UnaccountedOperation_IsBlockedAndSourceLinked()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        var operation = new OperationAccountingRecord(
            "bo-47",
            [SourceSpan.AtLine(47)],
            "ThroughHole",
            geometryResultIds: [],
            status: OperationAccountingStatus.Unaccounted);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot, operationAccounting: [operation]));

        ExportBlockReason reason = Assert.Single(result.BlockingReasons.Where(
            candidate => candidate.Code == ExportBlockCodes.OperationUnaccounted));
        Assert.Equal("bo-47", reason.FeatureId);
        Assert.Equal(SourceSpan.AtLine(47), reason.SourceSpan);
    }

    [Fact]
    public void Evaluate_DuplicateFeatureAccounting_IsBlocked()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        OperationAccountingRecord first = OperationAccountingRecord.Applied(
            "bo-47",
            [SourceSpan.AtLine(47)],
            "ThroughHole",
            ["face:hole-wall-1"]);
        OperationAccountingRecord second = OperationAccountingRecord.Applied(
            "bo-47",
            [SourceSpan.AtLine(47)],
            "ThroughHole",
            ["face:hole-wall-2"]);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(),
            snapshot,
            CreateContext(snapshot, operationAccounting: [first, second]));

        AssertReason(result, ExportBlockCodes.OperationDuplicate);
    }

    [Fact]
    public void Evaluate_CertifiedStepIsBlocked_ButExactDeveloperReferenceIsEligible()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        ExportEvaluationContext context = CreateContext(snapshot);

        ExportEligibility certified = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(ExportFormat.StepDeveloperExperimental, ExportMode.CertifiedProduction),
            snapshot,
            context);
        ExportEligibility reference = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(ExportFormat.StepDeveloperExperimental, ExportMode.DeveloperReference),
            snapshot,
            context);

        AssertReason(certified, ExportBlockCodes.CertifiedStepForbidden);
        Assert.True(reference.IsEligible);
    }

    [Fact]
    public void Evaluate_ValidationToleranceMismatch_IsBlocked()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        var differentTolerances = new GeometryToleranceContext(
            dimensionalToleranceMillimetres: 0.01,
            displayChordToleranceMillimetres: 0.25);

        ExportEligibility result = ExportEligibilityEvaluator.Evaluate(
            CreateRequest(tolerances: differentTolerances),
            snapshot,
            CreateContext(snapshot));

        AssertReason(result, ExportBlockCodes.ToleranceMismatch);
    }

    [Fact]
    public void ExportReport_CopiesStagesAndBindsSuccessfulOutputIdentity()
    {
        ExportSnapshot snapshot = CreateSnapshot(CreateTetrahedron());
        ExportRequest request = CreateRequest();
        ExportEligibility eligibility = ExportEligibilityEvaluator.Evaluate(
            request,
            snapshot,
            CreateContext(snapshot));
        DateTimeOffset start = new(2026, 7, 9, 20, 0, 0, TimeSpan.Zero);
        var stages = new List<ExportStageResult>
        {
            new(
                ExportStage.Eligibility,
                ExportStageStatus.Succeeded,
                start,
                start.AddMilliseconds(3),
                "Preflight passed.")
        };

        var report = new ExportReport(
            ExportOutcome.Succeeded,
            request,
            snapshot,
            eligibility,
            stages,
            start,
            start.AddMilliseconds(10),
            outputByteCount: 42,
            outputSha256: OtherGeometryHash);
        stages.Clear();

        Assert.Single(report.Stages);
        Assert.True(report.IsCertifiedOutput);
        Assert.True(report.OutputByteCount.HasValue);
        Assert.Equal(42L, report.OutputByteCount.GetValueOrDefault());
        Assert.Equal(OtherGeometryHash, report.OutputSha256);
    }

    [Fact]
    public async Task AtomicDestination_SuccessfullyReplacesAndHashesOutput()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        byte[] replacement = Encoding.UTF8.GetBytes("new-output");
        await File.WriteAllTextAsync(destination, "old-output");

        try
        {
            AtomicDestinationResult result = await AtomicExportDestination.WriteAsync(
                destination,
                async (stream, cancellationToken) =>
                    await stream.WriteAsync(replacement, cancellationToken));

            Assert.Equal("new-output", await File.ReadAllTextAsync(destination));
            Assert.Equal(replacement.Length, result.ByteCount);
            Assert.Equal(
                Convert.ToHexString(SHA256.HashData(replacement)).ToLowerInvariant(),
                result.Sha256);
            Assert.Equal(Path.GetFullPath(destination), result.DestinationPath);
            AssertNoTemporaryFiles(directory, destination);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AtomicDestination_WriterFailurePreservesPriorDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");

        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => AtomicExportDestination.WriteAsync(
                destination,
                async (stream, cancellationToken) =>
                {
                    await stream.WriteAsync("partial"u8.ToArray(), cancellationToken);
                    throw new InvalidOperationException("Synthetic writer failure.");
                }));

            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AtomicDestination_CancellationPreservesPriorDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");
        using var cancellation = new CancellationTokenSource();

        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AtomicExportDestination.WriteAsync(
                destination,
                async (stream, cancellationToken) =>
                {
                    await stream.WriteAsync("partial"u8.ToArray(), cancellationToken);
                    cancellation.Cancel();
                    cancellationToken.ThrowIfCancellationRequested();
                },
                cancellation.Token));

            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AtomicDestination_CommitFailurePreservesPriorDestination()
    {
        string directory = CreateTemporaryDirectory();
        string destination = Path.Combine(directory, "part.stl");
        await File.WriteAllTextAsync(destination, "trusted-prior-output");

        try
        {
            await using (var destinationLock = new FileStream(
                             destination,
                             FileMode.Open,
                             FileAccess.Read,
                             FileShare.Read))
            {
                await Assert.ThrowsAnyAsync<IOException>(() => AtomicExportDestination.WriteAsync(
                    destination,
                    async (stream, cancellationToken) =>
                        await stream.WriteAsync("replacement"u8.ToArray(), cancellationToken)));
            }

            Assert.Equal("trusted-prior-output", await File.ReadAllTextAsync(destination));
            AssertNoTemporaryFiles(directory, destination);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static ExportRequest CreateRequest(
        ExportFormat format = ExportFormat.StlBinary,
        ExportMode mode = ExportMode.CertifiedProduction,
        GeometryToleranceContext? tolerances = null) =>
        new(
            format,
            Path.Combine(Path.GetTempPath(), "dstver-preflight-contract.stl"),
            mode,
            tolerances);

    private static ExportSnapshot CreateSnapshot(CanonicalTopology topology)
    {
        TopologyValidationReport validation = TopologyValidator.Validate(topology);
        return new ExportSnapshot(
            topology,
            validation,
            SourceHash,
            GeometryHash,
            AlgorithmVersion,
            OptionsFingerprint);
    }

    private static ExportEvaluationContext CreateContext(
        ExportSnapshot snapshot,
        string? activeSourceSha256 = null,
        string? activeGeometrySha256 = null,
        PartLifecycleStatus? lifecycle = null,
        IEnumerable<OperationAccountingRecord>? operationAccounting = null) =>
        new(
            activeSourceSha256 ?? snapshot.SourceSha256,
            activeGeometrySha256 ?? snapshot.GeometrySha256,
            snapshot.GeometryAlgorithmVersion,
            snapshot.GeometryOptionsFingerprint,
            lifecycle ?? CreateLifecycle(snapshot.SourceSha256),
            operationAccounting ?? Array.Empty<OperationAccountingRecord>());

    private static PartLifecycleStatus CreateLifecycle(
        string sourceSha256,
        SemanticCompleteness completeness = SemanticCompleteness.Complete,
        GeometryFidelity fidelity = GeometryFidelity.ExactValidated,
        bool eligible = true)
    {
        ExportEligibility exportEligibility = eligible
            ? ExportEligibility.Eligible()
            : ExportEligibility.Blocked(new ExportBlockReason(
                "TEST-LIFECYCLE-BLOCK",
                "Synthetic lifecycle block."));
        return new PartLifecycleStatus(sourceSha256, completeness, fidelity, exportEligibility);
    }

    private static CanonicalTopology CreateTetrahedron()
    {
        TopologyProvenance provenance = new("synthetic-tetrahedron", "profile");
        TopologyVertex[] vertices =
        {
            new(new VertexId(0), new Point3D(0.0, 0.0, 0.0), provenance),
            new(new VertexId(1), new Point3D(1.0, 0.0, 0.0), provenance),
            new(new VertexId(2), new Point3D(0.0, 1.0, 0.0), provenance),
            new(new VertexId(3), new Point3D(0.0, 0.0, 1.0), provenance)
        };
        TopologyEdge[] edges =
        {
            new(new EdgeId(0), new VertexId(0), new VertexId(1), provenance),
            new(new EdgeId(1), new VertexId(1), new VertexId(2), provenance),
            new(new EdgeId(2), new VertexId(2), new VertexId(0), provenance),
            new(new EdgeId(3), new VertexId(0), new VertexId(3), provenance),
            new(new EdgeId(4), new VertexId(1), new VertexId(3), provenance),
            new(new EdgeId(5), new VertexId(2), new VertexId(3), provenance)
        };
        TopologyLoop[] loops =
        {
            new(new LoopId(0), [new(new EdgeId(2), true), new(new EdgeId(1), true), new(new EdgeId(0), true)], provenance),
            new(new LoopId(1), [new(new EdgeId(0)), new(new EdgeId(4)), new(new EdgeId(3), true)], provenance),
            new(new LoopId(2), [new(new EdgeId(3)), new(new EdgeId(5), true), new(new EdgeId(2))], provenance),
            new(new LoopId(3), [new(new EdgeId(1)), new(new EdgeId(5)), new(new EdgeId(4), true)], provenance)
        };
        TopologyFace[] faces = Enumerable.Range(0, 4)
            .Select(index => new TopologyFace(
                new FaceId(index),
                new LoopId(index),
                provenance: provenance))
            .ToArray();
        TopologyFacet[] facets =
        {
            new(new FacetId(0), new FaceId(0), new VertexId(0), new VertexId(2), new VertexId(1), provenance),
            new(new FacetId(1), new FaceId(1), new VertexId(0), new VertexId(1), new VertexId(3), provenance),
            new(new FacetId(2), new FaceId(2), new VertexId(0), new VertexId(3), new VertexId(2), provenance),
            new(new FacetId(3), new FaceId(3), new VertexId(1), new VertexId(2), new VertexId(3), provenance)
        };
        var shell = new TopologyShell(
            new ShellId(0),
            faces.Select(face => face.Id),
            provenance);
        var solid = new TopologySolid(new SolidId(0), [shell.Id], provenance);
        return new CanonicalTopology(vertices, edges, loops, faces, facets, [shell], [solid]);
    }

    private static void AssertReason(ExportEligibility eligibility, string expectedCode)
    {
        Assert.False(eligibility.IsEligible);
        Assert.Contains(eligibility.BlockingReasons, reason => reason.Code == expectedCode);
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dstver-export-safety-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void AssertNoTemporaryFiles(string directory, string destination)
    {
        string pattern = $".{Path.GetFileName(destination)}.dstver-*.tmp";
        Assert.Empty(Directory.GetFiles(directory, pattern));
    }
}
