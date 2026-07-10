using System.Collections.Immutable;

namespace DSTVER.Core.Geometry.Canonical;

/// <summary>
/// Explicit profile-to-canonical-engine routing. Absence means no canonical engine is
/// available; callers may choose a visibly approximate legacy preview but cannot infer
/// certification from that fallback.
/// </summary>
public sealed class CanonicalEngineRegistry
{
    private readonly ImmutableDictionary<string, ICanonicalSolidEngine> engines;

    public CanonicalEngineRegistry(IEnumerable<KeyValuePair<string, ICanonicalSolidEngine>> engines)
    {
        ArgumentNullException.ThrowIfNull(engines);
        var builder = ImmutableDictionary.CreateBuilder<string, ICanonicalSolidEngine>(StringComparer.Ordinal);
        foreach ((string profileCode, ICanonicalSolidEngine engine) in engines)
        {
            if (string.IsNullOrWhiteSpace(profileCode))
            {
                throw new ArgumentException("A canonical engine profile code is required.", nameof(engines));
            }

            ArgumentNullException.ThrowIfNull(engine);
            string canonicalCode = profileCode.Trim().ToUpperInvariant();
            if (!builder.TryAdd(canonicalCode, engine))
            {
                throw new ArgumentException(
                    $"Profile '{canonicalCode}' has more than one canonical engine.",
                    nameof(engines));
            }
        }

        this.engines = builder.ToImmutable();
    }

    public static CanonicalEngineRegistry BetaDefault { get; } = new(
        new Dictionary<string, ICanonicalSolidEngine>(StringComparer.Ordinal)
        {
            ["B"] = new ManagedBCanonicalSolidEngine()
        });

    public ImmutableArray<string> RegisteredProfileCodes => engines.Keys
        .OrderBy(code => code, StringComparer.Ordinal)
        .ToImmutableArray();

    public bool TryResolve(string? profileCode, out ICanonicalSolidEngine engine)
    {
        string canonicalCode = profileCode?.Trim().ToUpperInvariant() ?? string.Empty;
        return engines.TryGetValue(canonicalCode, out engine!);
    }
}
