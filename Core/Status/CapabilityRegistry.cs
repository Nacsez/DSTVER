using System.Collections.Immutable;
using DSTVER.Core.Domain;

namespace DSTVER.Core.Status;

public enum CapabilityState
{
    Certified,
    PreviewOnly,
    UnsupportedByStandard,
    NotYetImplemented
}

public enum CapabilityFeature
{
    ProfileGeometry,
    OuterContour,
    InnerContour,
    Hole,
    Cut,
    Marking,
    ContourMarking,
    EdgePreparation
}

public enum CapabilityConsumer
{
    Display,
    Measurement,
    StlExport,
    StepExport
}

public enum ProfileCodeResolutionKind
{
    ExactKnown,
    NormalizedKnown,
    Unsupported
}

public static class CapabilityDiagnosticCodes
{
    public const string Certified = "DSTV-CAP-CERTIFIED";
    public const string PreviewOnly = "DSTV-CAP-PREVIEW-ONLY";
    public const string UnsupportedProfile = "DSTV-CAP-PROFILE-UNSUPPORTED";
    public const string NormalizedProfile = "DSTV-CAP-PROFILE-NORMALIZED";
    public const string UnsupportedFace = "DSTV-CAP-FACE-UNSUPPORTED";
    public const string UnsupportedDimension = "DSTV-CAP-DIMENSION-UNSUPPORTED";
    public const string NotYetImplemented = "DSTV-CAP-NOT-YET-IMPLEMENTED";
    public const string RoundMappingUnresolved = "DSTV-CAP-ROUND-MAPPING-UNRESOLVED";
}

public readonly record struct CapabilityKey(
    string ProfileCode,
    DstvFace Face,
    CapabilityFeature Feature,
    CapabilityConsumer Consumer);

public sealed record CapabilityCell
{
    public CapabilityCell(
        CapabilityKey key,
        CapabilityState state,
        string diagnosticCode,
        string message)
    {
        if (string.IsNullOrWhiteSpace(key.ProfileCode))
        {
            throw new ArgumentException("A capability profile code is required.", nameof(key));
        }

        if (string.IsNullOrWhiteSpace(diagnosticCode))
        {
            throw new ArgumentException("A stable capability diagnostic code is required.", nameof(diagnosticCode));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A capability message is required.", nameof(message));
        }

        Key = key with { ProfileCode = key.ProfileCode.Trim() };
        State = state;
        DiagnosticCode = diagnosticCode.Trim();
        Message = message.Trim();
    }

    public CapabilityKey Key { get; }

    public CapabilityState State { get; }

    public string DiagnosticCode { get; }

    public string Message { get; }

    public bool IsCertified => State == CapabilityState.Certified;
}

public sealed record ProfileCodeResolution
{
    public ProfileCodeResolution(
        string originalCode,
        string? canonicalCode,
        ProfileCodeResolutionKind kind,
        string? diagnosticCode,
        string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A profile-code resolution message is required.", nameof(message));
        }

        OriginalCode = originalCode;
        CanonicalCode = string.IsNullOrWhiteSpace(canonicalCode) ? null : canonicalCode.Trim();
        Kind = kind;
        DiagnosticCode = string.IsNullOrWhiteSpace(diagnosticCode) ? null : diagnosticCode.Trim();
        Message = message.Trim();
    }

    public string OriginalCode { get; }

    public string? CanonicalCode { get; }

    public ProfileCodeResolutionKind Kind { get; }

    public string? DiagnosticCode { get; }

    public string Message { get; }

    public bool IsSupported => Kind != ProfileCodeResolutionKind.Unsupported;

    public bool WasNormalized => Kind == ProfileCodeResolutionKind.NormalizedKnown;
}

public sealed record CapabilityLookupResult(
    ProfileCodeResolution ProfileResolution,
    CapabilityCell Cell);

/// <summary>
/// Immutable profile x face x feature x consumer policy. The initial registry is
/// deliberately conservative: it contains no certified cell until canonical
/// geometry and consumer validation are integrated.
/// </summary>
public sealed class CapabilityRegistry
{
    private static readonly ImmutableArray<string> InitialKnownProfiles =
        ["B", "I", "L", "U", "M", "T", "R", "RU", "RO"];

    private static readonly ImmutableHashSet<string> InitialNotImplementedProfiles =
        ImmutableHashSet.Create(StringComparer.Ordinal, "B", "I", "L", "R");

    private readonly ImmutableArray<string> knownProfileCodes;
    private readonly ImmutableHashSet<string> knownProfileSet;
    private readonly ImmutableDictionary<CapabilityKey, CapabilityCell> cells;

    private CapabilityRegistry(
        ImmutableArray<string> knownProfileCodes,
        ImmutableDictionary<CapabilityKey, CapabilityCell> cells)
    {
        this.knownProfileCodes = knownProfileCodes;
        knownProfileSet = knownProfileCodes.ToImmutableHashSet(StringComparer.Ordinal);
        this.cells = cells;
    }

    public static CapabilityRegistry InitialBetaPolicy { get; } = CreateInitialBetaPolicy();

    public ImmutableArray<string> KnownProfileCodes => knownProfileCodes;

    public ImmutableArray<CapabilityCell> Cells => cells.Values
        .OrderBy(cell => ProfileOrder(cell.Key.ProfileCode))
        .ThenBy(cell => cell.Key.Face)
        .ThenBy(cell => cell.Key.Feature)
        .ThenBy(cell => cell.Key.Consumer)
        .ToImmutableArray();

    public static CapabilityRegistry CreateInitialBetaPolicy()
    {
        var builder = ImmutableDictionary.CreateBuilder<CapabilityKey, CapabilityCell>();
        DstvFace[] faces = [DstvFace.Front, DstvFace.Top, DstvFace.Bottom, DstvFace.Behind];

        foreach (string profileCode in InitialKnownProfiles)
        {
            CapabilityState state = InitialNotImplementedProfiles.Contains(profileCode)
                ? CapabilityState.NotYetImplemented
                : CapabilityState.PreviewOnly;
            string diagnosticCode = DiagnosticCodeFor(state);
            string message = state == CapabilityState.NotYetImplemented
                ? $"Canonical {profileCode} capability is not yet implemented and cannot be certified."
                : $"Profile {profileCode} is available only through preview geometry and cannot be certified.";
            if (profileCode is "RU" or "RO")
            {
                diagnosticCode = CapabilityDiagnosticCodes.RoundMappingUnresolved;
                message = $"Profile {profileCode} is preview-only while the normative RU/RO round bar versus round tube mapping remains unresolved.";
            }

            foreach (DstvFace face in faces)
            foreach (CapabilityFeature feature in Enum.GetValues<CapabilityFeature>())
            foreach (CapabilityConsumer consumer in Enum.GetValues<CapabilityConsumer>())
            {
                var key = new CapabilityKey(profileCode, face, feature, consumer);
                builder.Add(key, new CapabilityCell(key, state, diagnosticCode, message));
            }
        }

        return new CapabilityRegistry(InitialKnownProfiles, builder.ToImmutable());
    }

    public ProfileCodeResolution ResolveProfileCode(string? profileCode)
    {
        string original = profileCode ?? string.Empty;
        string trimmed = original.Trim();
        string canonical = trimmed.ToUpperInvariant();

        if (!knownProfileSet.Contains(canonical))
        {
            string display = string.IsNullOrEmpty(trimmed) ? "(empty)" : trimmed;
            return new ProfileCodeResolution(
                original,
                null,
                ProfileCodeResolutionKind.Unsupported,
                CapabilityDiagnosticCodes.UnsupportedProfile,
                $"Profile code '{display}' is not in the supported DSTV profile registry.");
        }

        if (!string.Equals(original, canonical, StringComparison.Ordinal))
        {
            return new ProfileCodeResolution(
                original,
                canonical,
                ProfileCodeResolutionKind.NormalizedKnown,
                CapabilityDiagnosticCodes.NormalizedProfile,
                $"Profile code '{original}' was normalized to canonical code '{canonical}'.");
        }

        return new ProfileCodeResolution(
            original,
            canonical,
            ProfileCodeResolutionKind.ExactKnown,
            null,
            $"Profile code '{canonical}' is canonical and recognized.");
    }

    public CapabilityLookupResult Lookup(
        string? profileCode,
        DstvFace face,
        CapabilityFeature feature,
        CapabilityConsumer consumer)
    {
        ProfileCodeResolution resolution = ResolveProfileCode(profileCode);
        string resolvedCode = resolution.CanonicalCode ?? NormalizeUnsupportedCode(profileCode);
        var key = new CapabilityKey(resolvedCode, face, feature, consumer);

        if (!resolution.IsSupported)
        {
            return new CapabilityLookupResult(
                resolution,
                UnsupportedCell(
                    key,
                    CapabilityDiagnosticCodes.UnsupportedProfile,
                    resolution.Message));
        }

        if (face == DstvFace.Unknown || !Enum.IsDefined(face))
        {
            return new CapabilityLookupResult(
                resolution,
                UnsupportedCell(
                    key,
                    CapabilityDiagnosticCodes.UnsupportedFace,
                    $"Face '{face}' is not a supported DSTV manufacturing face."));
        }

        if (!Enum.IsDefined(feature) || !Enum.IsDefined(consumer))
        {
            return new CapabilityLookupResult(
                resolution,
                UnsupportedCell(
                    key,
                    CapabilityDiagnosticCodes.UnsupportedDimension,
                    "The requested capability feature or consumer is not registered."));
        }

        if (!cells.TryGetValue(key, out CapabilityCell? cell))
        {
            return new CapabilityLookupResult(
                resolution,
                UnsupportedCell(
                    key,
                    CapabilityDiagnosticCodes.UnsupportedDimension,
                    "The requested capability cell is absent from the registry."));
        }

        return new CapabilityLookupResult(resolution, cell);
    }

    private static CapabilityCell UnsupportedCell(
        CapabilityKey key,
        string diagnosticCode,
        string message) =>
        new(key, CapabilityState.UnsupportedByStandard, diagnosticCode, message);

    private static string NormalizeUnsupportedCode(string? profileCode)
    {
        string normalized = profileCode?.Trim().ToUpperInvariant() ?? string.Empty;
        return string.IsNullOrEmpty(normalized) ? "UNKNOWN" : normalized;
    }

    private static string DiagnosticCodeFor(CapabilityState state) => state switch
    {
        CapabilityState.Certified => CapabilityDiagnosticCodes.Certified,
        CapabilityState.PreviewOnly => CapabilityDiagnosticCodes.PreviewOnly,
        CapabilityState.UnsupportedByStandard => CapabilityDiagnosticCodes.UnsupportedDimension,
        CapabilityState.NotYetImplemented => CapabilityDiagnosticCodes.NotYetImplemented,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown capability state.")
    };

    private static int ProfileOrder(string profileCode)
    {
        int index = InitialKnownProfiles.IndexOf(profileCode);
        return index >= 0 ? index : int.MaxValue;
    }
}
