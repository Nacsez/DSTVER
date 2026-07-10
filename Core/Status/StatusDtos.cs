namespace DSTVER.Core.Status;

public sealed record CapabilityCellDto(
    string ProfileCode,
    string Face,
    string Feature,
    string Consumer,
    string State,
    string DiagnosticCode,
    string Message);

public sealed record CapabilityRegistryDto(
    string SchemaVersion,
    IReadOnlyList<string> KnownProfileCodes,
    IReadOnlyList<CapabilityCellDto> Cells);

public sealed record ProfileCodeResolutionDto(
    string OriginalCode,
    string? CanonicalCode,
    string Kind,
    string? DiagnosticCode,
    string Message);

public sealed record CapabilityLookupDto(
    ProfileCodeResolutionDto ProfileResolution,
    CapabilityCellDto Cell);

public sealed record DocumentStatusReasonDto(
    string Code,
    string Severity,
    string Message,
    string? FeatureId,
    int? StartLine,
    int? StartColumn,
    int? EndLine,
    int? EndColumn,
    string? RelatedDiagnosticCode);

public sealed record DocumentCommandEligibilityDto(
    bool CanInspectSource,
    bool CanDisplayGeometry,
    bool CanMeasure,
    bool CanExport,
    bool CanNavigateDiagnostics);

public sealed record DocumentStatusDto(
    string SchemaVersion,
    string SourceSha256,
    string EvaluatedSourceSha256,
    string Badge,
    IReadOnlyList<DocumentStatusReasonDto> Reasons,
    DocumentCommandEligibilityDto Commands);

/// <summary>
/// Stable string-valued DTO projections for JSON, generated help, and future
/// capability documentation. No timestamps are included, so identical inputs
/// serialize deterministically with the same serializer options.
/// </summary>
public static class StatusDtoProjection
{
    public const string SchemaVersion = "1.0";

    public static CapabilityRegistryDto ToDto(this CapabilityRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return new CapabilityRegistryDto(
            SchemaVersion,
            registry.KnownProfileCodes.ToArray(),
            registry.Cells.Select(ToDto).ToArray());
    }

    public static CapabilityLookupDto ToDto(this CapabilityLookupResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new CapabilityLookupDto(
            new ProfileCodeResolutionDto(
                result.ProfileResolution.OriginalCode,
                result.ProfileResolution.CanonicalCode,
                result.ProfileResolution.Kind.ToString(),
                result.ProfileResolution.DiagnosticCode,
                result.ProfileResolution.Message),
            ToDto(result.Cell));
    }

    public static DocumentStatusDto ToDto(this DocumentStatusResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new DocumentStatusDto(
            SchemaVersion,
            result.SourceSha256,
            result.EvaluatedSourceSha256,
            result.BadgeText,
            result.Reasons.Select(reason => new DocumentStatusReasonDto(
                reason.Code,
                reason.Severity.ToString(),
                reason.Message,
                reason.FeatureId,
                reason.SourceSpan?.StartLine,
                reason.SourceSpan?.StartColumn,
                reason.SourceSpan?.EndLine,
                reason.SourceSpan?.EndColumn,
                reason.RelatedDiagnosticCode)).ToArray(),
            new DocumentCommandEligibilityDto(
                result.Commands.CanInspectSource,
                result.Commands.CanDisplayGeometry,
                result.Commands.CanMeasure,
                result.Commands.CanExport,
                result.Commands.CanNavigateDiagnostics));
    }

    private static CapabilityCellDto ToDto(CapabilityCell cell) =>
        new(
            cell.Key.ProfileCode,
            cell.Key.Face.ToString(),
            cell.Key.Feature.ToString(),
            cell.Key.Consumer.ToString(),
            cell.State.ToString(),
            cell.DiagnosticCode,
            cell.Message);
}
