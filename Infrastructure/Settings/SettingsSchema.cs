using System.Collections.Immutable;
using System.Globalization;

namespace DSTVER.Infrastructure.Settings;

public enum SettingsSchemaStatus
{
    Current,
    LegacyMigrated,
    Invalid,
    FutureUnsupported,
    ReadFailure
}

public enum SettingsDiagnosticSeverity
{
    Information,
    Warning,
    Error
}

public sealed record SettingsDiagnostic(
    string Code,
    SettingsDiagnosticSeverity Severity,
    string Message);

public sealed class SettingsSaveResult
{
    internal SettingsSaveResult(bool succeeded, IEnumerable<SettingsDiagnostic> diagnostics)
    {
        Succeeded = succeeded;
        Diagnostics = diagnostics.ToImmutableArray();
    }

    public bool Succeeded { get; }

    public ImmutableArray<SettingsDiagnostic> Diagnostics { get; }
}

public sealed class SettingsLoadResult
{
    internal SettingsLoadResult(
        AppSettings settings,
        SettingsSchemaStatus schemaStatus,
        bool migrationPersisted,
        IEnumerable<SettingsDiagnostic> diagnostics)
    {
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        SchemaStatus = schemaStatus;
        MigrationPersisted = migrationPersisted;
        Diagnostics = diagnostics.ToImmutableArray();
    }

    public AppSettings Settings { get; }

    public SettingsSchemaStatus SchemaStatus { get; }

    public bool MigrationPersisted { get; }

    public ImmutableArray<SettingsDiagnostic> Diagnostics { get; }

    public bool IsUsable =>
        SchemaStatus is SettingsSchemaStatus.Current or SettingsSchemaStatus.LegacyMigrated;
}

internal enum SettingsSchemaDisposition
{
    Current,
    LegacyUnversioned,
    OlderSupported,
    Invalid,
    FutureUnsupported
}

internal readonly record struct SettingsSchemaInspection(
    SettingsSchemaDisposition Disposition,
    int? Version,
    SettingsDiagnostic? Diagnostic);

internal static class SettingsSchema
{
    public const int CurrentVersion = 1;
    public const string MetadataSection = "Metadata";
    public const string VersionKey = "SchemaVersion";

    public static SettingsSchemaInspection Inspect(IniStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!store.TryGetValue(MetadataSection, VersionKey, out string rawVersion))
        {
            return new SettingsSchemaInspection(
                SettingsSchemaDisposition.LegacyUnversioned,
                null,
                new SettingsDiagnostic(
                    "DSTVER-SETTINGS-SCHEMA-LEGACY",
                    SettingsDiagnosticSeverity.Information,
                    "The settings file has no schema version and will be migrated to version 1."));
        }

        if (!int.TryParse(rawVersion, NumberStyles.None, CultureInfo.InvariantCulture, out int version) ||
            version < 1)
        {
            return new SettingsSchemaInspection(
                SettingsSchemaDisposition.Invalid,
                null,
                new SettingsDiagnostic(
                    "DSTVER-SETTINGS-SCHEMA-INVALID",
                    SettingsDiagnosticSeverity.Error,
                    $"Settings schema version '{rawVersion}' is invalid; defaults were used and the file was not changed."));
        }

        if (version > CurrentVersion)
        {
            return new SettingsSchemaInspection(
                SettingsSchemaDisposition.FutureUnsupported,
                version,
                new SettingsDiagnostic(
                    "DSTVER-SETTINGS-SCHEMA-FUTURE",
                    SettingsDiagnosticSeverity.Error,
                    $"Settings schema version {version} is newer than supported version {CurrentVersion}; defaults were used and the file was not changed."));
        }

        return new SettingsSchemaInspection(
            version == CurrentVersion
                ? SettingsSchemaDisposition.Current
                : SettingsSchemaDisposition.OlderSupported,
            version,
            null);
    }

    public static void StampCurrent(IniStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.SetValue(
            MetadataSection,
            VersionKey,
            CurrentVersion.ToString(CultureInfo.InvariantCulture));
    }
}
