using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;
using DSTVER.Core.Status;

namespace DSTVER.Tests;

/// <summary>
/// Local/provenance-pending fixture characterization. These fixtures are intentionally
/// excluded from redistributed CI, but every file present in a development checkout must
/// still receive an explicit, fail-closed lifecycle state.
/// </summary>
[Trait("FixtureSource", "Local")]
public sealed class LocalFixtureLifecycleTests
{
    [Fact]
    public void EveryLocalNc1Fixture_HasOneSnapshotExplicitAccountingAndBlockedExport()
    {
        string fixtureDirectory = Path.Combine(TestPaths.RepoRoot, "testdata", "dstv-samples");
        Assert.True(Directory.Exists(fixtureDirectory), $"Local fixture directory is missing: {fixtureDirectory}");

        string[] fixturePaths = Directory.GetFiles(fixtureDirectory, "*.nc1", SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Assert.NotEmpty(fixturePaths);

        foreach (string fixturePath in fixturePaths)
        {
            Exception? failure = Record.Exception(() => AssertFixtureIsExplicitlyFailClosed(fixturePath));
            Assert.True(failure is null, $"Fixture '{Path.GetFileName(fixturePath)}' failed lifecycle characterization: {failure}");
        }
    }

    private static void AssertFixtureIsExplicitlyFailClosed(string fixturePath)
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(fixturePath);
        DstvParseResult parsed = DstvPartParser.Parse(
            snapshot,
            new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects });

        Assert.Same(snapshot, parsed.Part.SourceSnapshot);
        Assert.Equal(snapshot.Sha256, parsed.SourceDocument.ContentHash);
        Assert.Equal(snapshot.Sha256, parsed.SemanticPart.SourceSha256);

        int manufacturingRowCount = parsed.SourceDocument.Rows.Count(
            row => row.Kind == DstvSourceRowKind.BlockData);
        Assert.Equal(manufacturingRowCount, parsed.Part.OperationAccounting.Length);
        Assert.Equal(
            manufacturingRowCount,
            parsed.Part.OperationAccounting
                .Select(record => record.SourceFeatureId)
                .Distinct(StringComparer.Ordinal)
                .Count());

        var lifecycle = new PartLifecycleStatus(
            snapshot.Sha256,
            parsed.Part.SemanticCompleteness,
            GeometryFidelity.ApproximatePreview,
            ExportEligibility.Blocked(new ExportBlockReason(
                "DSTV-LOCAL-FIXTURE-NOT-CERTIFIED",
                "Local fixture geometry has not passed a canonical certification gate.")));
        DocumentStatusResult status = new DocumentStatusEvaluator().Evaluate(
            snapshot,
            lifecycle,
            parsed.Part.OperationAccounting,
            DocumentValidationEvidence.NotPerformed());

        Assert.Equal(DocumentStatusBadge.Approximate, status.Badge);
        Assert.True(status.Commands.CanDisplayGeometry);
        Assert.False(status.Commands.CanMeasure);
        Assert.False(status.Commands.CanExport);

        CapabilityLookupResult displayCapability = CapabilityRegistry.InitialBetaPolicy.Lookup(
            parsed.Part.Header.StCodeProfile,
            DstvFace.Front,
            CapabilityFeature.ProfileGeometry,
            CapabilityConsumer.Display);
        Assert.False(displayCapability.Cell.IsCertified);
    }
}
