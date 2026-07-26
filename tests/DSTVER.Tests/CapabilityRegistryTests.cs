using System.Text.Json;
using DSTVER.Core.Domain;
using DSTVER.Core.Status;

namespace DSTVER.Tests;

public sealed class CapabilityRegistryTests
{
    [Fact]
    public void InitialPolicy_HasNoCertifiedCellsAndKeepsTargetProfilesNotImplemented()
    {
        CapabilityRegistry registry = CapabilityRegistry.CreateInitialBetaPolicy();

        Assert.Equal(9 * 4 * 8 * 4, registry.Cells.Length);
        Assert.DoesNotContain(registry.Cells, cell => cell.IsCertified);
        Assert.All(
            registry.Cells.Where(cell => cell.Key.ProfileCode is "B" or "I" or "L"),
            cell =>
            {
                Assert.Equal(CapabilityState.NotYetImplemented, cell.State);
                Assert.Equal(CapabilityDiagnosticCodes.NotYetImplemented, cell.DiagnosticCode);
            });
    }

    [Theory]
    [InlineData("U")]
    [InlineData("M")]
    [InlineData("T")]
    [InlineData("RU")]
    [InlineData("RO")]
    public void InitialPolicy_OtherKnownProfilesArePreviewOnly(string profileCode)
    {
        CapabilityRegistry registry = CapabilityRegistry.InitialBetaPolicy;

        CapabilityLookupResult lookup = registry.Lookup(
            profileCode,
            DstvFace.Front,
            CapabilityFeature.ProfileGeometry,
            CapabilityConsumer.Display);

        Assert.Equal(ProfileCodeResolutionKind.ExactKnown, lookup.ProfileResolution.Kind);
        Assert.Equal(CapabilityState.PreviewOnly, lookup.Cell.State);
        Assert.Equal(
            profileCode is "RU" or "RO"
                ? CapabilityDiagnosticCodes.RoundMappingUnresolved
                : CapabilityDiagnosticCodes.PreviewOnly,
            lookup.Cell.DiagnosticCode);
        Assert.False(lookup.Cell.IsCertified);
    }

    [Fact]
    public void InitialPolicy_GenericRoundIsNotImplementedAndRuRoAmbiguityIsVisible()
    {
        CapabilityRegistry registry = CapabilityRegistry.InitialBetaPolicy;

        CapabilityLookupResult genericRound = registry.Lookup(
            "R",
            DstvFace.Front,
            CapabilityFeature.ProfileGeometry,
            CapabilityConsumer.Display);
        CapabilityLookupResult roundBarOrTube = registry.Lookup(
            "RU",
            DstvFace.Front,
            CapabilityFeature.ProfileGeometry,
            CapabilityConsumer.Display);

        Assert.Equal(CapabilityState.NotYetImplemented, genericRound.Cell.State);
        Assert.Equal(CapabilityDiagnosticCodes.NotYetImplemented, genericRound.Cell.DiagnosticCode);
        Assert.Equal(CapabilityState.PreviewOnly, roundBarOrTube.Cell.State);
        Assert.Equal(CapabilityDiagnosticCodes.RoundMappingUnresolved, roundBarOrTube.Cell.DiagnosticCode);
        Assert.Contains("mapping remains unresolved", roundBarOrTube.Cell.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("i", "I")]
    [InlineData(" b ", "B")]
    [InlineData("ru", "RU")]
    public void ResolveProfileCode_LowercaseOrWhitespaceReturnsVisibleNormalization(
        string sourceCode,
        string expectedCanonicalCode)
    {
        CapabilityRegistry registry = CapabilityRegistry.InitialBetaPolicy;

        CapabilityLookupResult lookup = registry.Lookup(
            sourceCode,
            DstvFace.Top,
            CapabilityFeature.Hole,
            CapabilityConsumer.Display);

        Assert.True(lookup.ProfileResolution.IsSupported);
        Assert.True(lookup.ProfileResolution.WasNormalized);
        Assert.Equal(expectedCanonicalCode, lookup.ProfileResolution.CanonicalCode);
        Assert.Equal(CapabilityDiagnosticCodes.NormalizedProfile, lookup.ProfileResolution.DiagnosticCode);
        Assert.Equal(expectedCanonicalCode, lookup.Cell.Key.ProfileCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("X")]
    [InlineData("PLATE")]
    public void Lookup_UnknownProfileReturnsExplicitUnsupportedCell(string? profileCode)
    {
        CapabilityLookupResult lookup = CapabilityRegistry.InitialBetaPolicy.Lookup(
            profileCode,
            DstvFace.Front,
            CapabilityFeature.ProfileGeometry,
            CapabilityConsumer.Display);

        Assert.Equal(ProfileCodeResolutionKind.Unsupported, lookup.ProfileResolution.Kind);
        Assert.False(lookup.ProfileResolution.IsSupported);
        Assert.Equal(CapabilityState.UnsupportedByStandard, lookup.Cell.State);
        Assert.Equal(CapabilityDiagnosticCodes.UnsupportedProfile, lookup.Cell.DiagnosticCode);
    }

    [Fact]
    public void Lookup_UnknownFaceOrDimensionFailsClosedWithStableCode()
    {
        CapabilityRegistry registry = CapabilityRegistry.InitialBetaPolicy;

        CapabilityLookupResult unknownFace = registry.Lookup(
            "I",
            DstvFace.Unknown,
            CapabilityFeature.Hole,
            CapabilityConsumer.Display);
        CapabilityLookupResult unknownFeature = registry.Lookup(
            "I",
            DstvFace.Front,
            (CapabilityFeature)999,
            CapabilityConsumer.Display);

        Assert.Equal(CapabilityState.UnsupportedByStandard, unknownFace.Cell.State);
        Assert.Equal(CapabilityDiagnosticCodes.UnsupportedFace, unknownFace.Cell.DiagnosticCode);
        Assert.Equal(CapabilityState.UnsupportedByStandard, unknownFeature.Cell.State);
        Assert.Equal(CapabilityDiagnosticCodes.UnsupportedDimension, unknownFeature.Cell.DiagnosticCode);
    }

    [Fact]
    public void DtoProjection_IsDeterministicAndUsesStringDimensions()
    {
        CapabilityRegistry registry = CapabilityRegistry.InitialBetaPolicy;
        CapabilityRegistryDto dto = registry.ToDto();

        string first = JsonSerializer.Serialize(dto);
        string second = JsonSerializer.Serialize(registry.ToDto());

        Assert.Equal(first, second);
        Assert.Equal(StatusDtoProjection.SchemaVersion, dto.SchemaVersion);
        Assert.Equal(registry.Cells.Length, dto.Cells.Count);
        Assert.Contains("\"State\":\"NotYetImplemented\"", first, StringComparison.Ordinal);
        Assert.Contains("\"Consumer\":\"StlExport\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain("\"State\":0", first, StringComparison.Ordinal);
    }

    [Fact]
    public void LookupDto_PreservesNormalizationAndCellDiagnosticsSeparately()
    {
        CapabilityLookupDto dto = CapabilityRegistry.InitialBetaPolicy.Lookup(
            "l",
            DstvFace.Bottom,
            CapabilityFeature.EdgePreparation,
            CapabilityConsumer.Measurement).ToDto();

        Assert.Equal("L", dto.ProfileResolution.CanonicalCode);
        Assert.Equal("NormalizedKnown", dto.ProfileResolution.Kind);
        Assert.Equal(CapabilityDiagnosticCodes.NormalizedProfile, dto.ProfileResolution.DiagnosticCode);
        Assert.Equal(CapabilityDiagnosticCodes.NotYetImplemented, dto.Cell.DiagnosticCode);
    }
}
