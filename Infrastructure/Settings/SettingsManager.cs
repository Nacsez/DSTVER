using System.Diagnostics;
using System.Globalization;

namespace DSTVER.Infrastructure.Settings
{
    public static class SettingsManager
    {
        private static readonly object IniMigrationLock = new();
        private static bool iniMigrationChecked;

        public static void SaveSettings(AppSettings settings, string savePath)
        {
            ArgumentNullException.ThrowIfNull(settings);
            try
            {
                SaveSettingsCore(settings, savePath);
            }
            catch (InvalidDataException ex)
            {
                Debug.WriteLine($"[DSTVER-SETTINGS-SAVE-SCHEMA-BLOCKED] {ex.Message}");
            }
        }

        public static SettingsSaveResult TrySaveSettings(AppSettings settings, string savePath)
        {
            ArgumentNullException.ThrowIfNull(settings);
            try
            {
                SaveSettingsCore(settings, savePath);
                return new SettingsSaveResult(succeeded: true, []);
            }
            catch (InvalidDataException ex)
            {
                return new SettingsSaveResult(
                    succeeded: false,
                    [new SettingsDiagnostic(
                        "DSTVER-SETTINGS-SAVE-SCHEMA-BLOCKED",
                        SettingsDiagnosticSeverity.Error,
                        ex.Message)]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new SettingsSaveResult(
                    succeeded: false,
                    [new SettingsDiagnostic(
                        "DSTVER-SETTINGS-SAVE-FAILED",
                        SettingsDiagnosticSeverity.Error,
                        ex.Message)]);
            }
        }

        private static void SaveSettingsCore(AppSettings settings, string savePath)
        {
            SettingsFileSynchronization.Execute(savePath, canonicalPath =>
            {
                IniStore data = LoadForUpdate(canonicalPath);
                WriteAppSettings(data, settings);
                SettingsSchema.StampCurrent(data);
                data.Save(canonicalPath);
            });
        }

        public static AppSettings LoadSettings(string loadPath)
        {
            SettingsLoadResult result = LoadSettingsWithDiagnostics(loadPath);
            foreach (SettingsDiagnostic diagnostic in result.Diagnostics)
            {
                Debug.WriteLine($"[{diagnostic.Code}] {diagnostic.Message}");
            }

            return result.Settings;
        }

        public static SettingsLoadResult LoadSettingsWithDiagnostics(string loadPath)
        {
            return SettingsFileSynchronization.Execute(loadPath, canonicalPath =>
            {
                var defaults = new AppSettings();
                if (!File.Exists(canonicalPath))
                {
                    var diagnostics = new List<SettingsDiagnostic>
                    {
                        new(
                            "DSTVER-SETTINGS-CREATED",
                            SettingsDiagnosticSeverity.Information,
                            "The settings file did not exist and was created with default values.")
                    };

                    try
                    {
                        var created = new IniStore();
                        WriteAppSettings(created, defaults);
                        SettingsSchema.StampCurrent(created);
                        created.Save(canonicalPath);
                        return new SettingsLoadResult(
                            defaults,
                            SettingsSchemaStatus.Current,
                            migrationPersisted: true,
                            diagnostics);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        diagnostics.Add(new SettingsDiagnostic(
                            "DSTVER-SETTINGS-CREATE-FAILED",
                            SettingsDiagnosticSeverity.Error,
                            $"Default settings could not be persisted: {ex.Message}"));
                        return new SettingsLoadResult(
                            defaults,
                            SettingsSchemaStatus.ReadFailure,
                            migrationPersisted: false,
                            diagnostics);
                    }
                }

                IniStore data;
                try
                {
                    data = IniStore.Load(canonicalPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return new SettingsLoadResult(
                        defaults,
                        SettingsSchemaStatus.ReadFailure,
                        migrationPersisted: false,
                        [new SettingsDiagnostic(
                            "DSTVER-SETTINGS-READ-FAILED",
                            SettingsDiagnosticSeverity.Error,
                            $"Settings could not be read: {ex.Message}")]);
                }

                SettingsSchemaInspection inspection = SettingsSchema.Inspect(data);
                if (inspection.Disposition is SettingsSchemaDisposition.Invalid or
                    SettingsSchemaDisposition.FutureUnsupported)
                {
                    return new SettingsLoadResult(
                        defaults,
                        inspection.Disposition == SettingsSchemaDisposition.Invalid
                            ? SettingsSchemaStatus.Invalid
                            : SettingsSchemaStatus.FutureUnsupported,
                        migrationPersisted: false,
                        inspection.Diagnostic is null ? [] : [inspection.Diagnostic]);
                }

                AppSettings loaded = ReadAppSettings(data);
                if (inspection.Disposition == SettingsSchemaDisposition.Current)
                {
                    return new SettingsLoadResult(
                        loaded,
                        SettingsSchemaStatus.Current,
                        migrationPersisted: true,
                        []);
                }

                var migrationDiagnostics = new List<SettingsDiagnostic>();
                if (inspection.Diagnostic is not null)
                {
                    migrationDiagnostics.Add(inspection.Diagnostic);
                }

                bool migrationPersisted;
                try
                {
                    SettingsSchema.StampCurrent(data);
                    data.Save(canonicalPath);
                    migrationPersisted = true;
                    migrationDiagnostics.Add(new SettingsDiagnostic(
                        "DSTVER-SETTINGS-SCHEMA-MIGRATED",
                        SettingsDiagnosticSeverity.Information,
                        $"Settings schema metadata was migrated to version {SettingsSchema.CurrentVersion}."));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    migrationPersisted = false;
                    migrationDiagnostics.Add(new SettingsDiagnostic(
                        "DSTVER-SETTINGS-SCHEMA-MIGRATION-WRITE-FAILED",
                        SettingsDiagnosticSeverity.Warning,
                        $"Legacy values were loaded, but schema metadata could not be persisted: {ex.Message}"));
                }

                return new SettingsLoadResult(
                    loaded,
                    SettingsSchemaStatus.LegacyMigrated,
                    migrationPersisted,
                    migrationDiagnostics);
            });
        }

        public static string GetIniFilePath(string fileName)
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string iniFolder = Path.Combine(localAppData, "DSTVER", "IniFiles");

            EnsureIniDirectoryReady(iniFolder);
            return Path.Combine(iniFolder, fileName);
        }

        public static void SaveDialogSettings(string dialogName, Dictionary<string, bool> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            UpdateDialogIniFile(iniPath, data =>
            {
                EnsureSection(data, dialogName);
                foreach ((string key, bool value) in settings)
                {
                    data.SetValue(dialogName, key, value.ToString());
                }
            });
        }

        public static void SaveDialogIntSettings(string dialogName, Dictionary<string, int> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            UpdateDialogIniFile(iniPath, data =>
            {
                EnsureSection(data, dialogName);
                foreach ((string key, int value) in settings)
                {
                    data.SetValue(dialogName, key, value.ToString(CultureInfo.InvariantCulture));
                }
            });
        }

        public static void SaveDialogStringSettings(string dialogName, Dictionary<string, string> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            UpdateDialogIniFile(iniPath, data =>
            {
                EnsureSection(data, dialogName);
                foreach ((string key, string value) in settings)
                {
                    data.SetValue(dialogName, key, value);
                }
            });
        }

        public static Dictionary<string, bool> LoadDialogSettings(string dialogName)
        {
            var settings = new Dictionary<string, bool>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            IniStore? data = LoadIniFileForRead(iniPath);
            if (data is null)
            {
                return settings;
            }

            foreach ((string key, string valueText) in data.GetSectionEntries(dialogName))
            {
                if (bool.TryParse(valueText, out bool value))
                {
                    settings[key] = value;
                }
            }

            return settings;
        }

        public static Dictionary<string, int> LoadDialogIntSettings(string dialogName)
        {
            var settings = new Dictionary<string, int>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            IniStore? data = LoadIniFileForRead(iniPath);
            if (data is null)
            {
                return settings;
            }

            foreach ((string key, string valueText) in data.GetSectionEntries(dialogName))
            {
                if (int.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                {
                    settings[key] = value;
                }
            }

            return settings;
        }

        public static Dictionary<string, string> LoadDialogStringSettings(string dialogName)
        {
            var settings = new Dictionary<string, string>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            IniStore? data = LoadIniFileForRead(iniPath);
            if (data is null)
            {
                return settings;
            }

            foreach ((string key, string valueText) in data.GetSectionEntries(dialogName))
            {
                settings[key] = valueText;
            }

            return settings;
        }

        public static void SaveDialogColumnSettings(string dialogName, Dictionary<string, (int DisplayIndex, int Width)> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            UpdateDialogIniFile(iniPath, data =>
            {
                EnsureSection(data, dialogName);
                foreach ((string key, (int DisplayIndex, int Width) value) in settings)
                {
                    data.SetValue(dialogName, $"{key}:DisplayIndex", value.DisplayIndex.ToString(CultureInfo.InvariantCulture));
                    data.SetValue(dialogName, $"{key}:Width", value.Width.ToString(CultureInfo.InvariantCulture));
                }
            });
        }

        public static Dictionary<string, (int DisplayIndex, int Width)> LoadDialogColumnSettings(string dialogName)
        {
            var settings = new Dictionary<string, (int DisplayIndex, int Width)>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            IniStore? data = LoadIniFileForRead(iniPath);
            if (data is null)
            {
                return settings;
            }
            var columnNames = data.GetSectionEntries(dialogName)
                .Select(kv => kv.Key.Split(':', 2)[0])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (string columnName in columnNames)
            {
                string displayIndexKey = $"{columnName}:DisplayIndex";
                string widthKey = $"{columnName}:Width";

                if (data.TryGetValue(dialogName, displayIndexKey, out string? displayRaw) &&
                    data.TryGetValue(dialogName, widthKey, out string? widthRaw) &&
                    int.TryParse(displayRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int displayIndex) &&
                    int.TryParse(widthRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int width))
                {
                    settings[columnName] = (displayIndex, width);
                }
            }

            return settings;
        }

        private static void EnsureIniDirectoryReady(string targetIniFolder)
        {
            lock (IniMigrationLock)
            {
                if (!iniMigrationChecked)
                {
                    string legacyIniFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IniFiles");
                    if (!Directory.Exists(targetIniFolder) && Directory.Exists(legacyIniFolder))
                    {
                        Directory.CreateDirectory(targetIniFolder);
                        foreach (string sourceFile in Directory.GetFiles(legacyIniFolder, "*.ini"))
                        {
                            string destinationFile = Path.Combine(targetIniFolder, Path.GetFileName(sourceFile));
                            if (!File.Exists(destinationFile))
                            {
                                File.Copy(sourceFile, destinationFile);
                            }
                        }
                    }

                    iniMigrationChecked = true;
                }
            }

            if (!Directory.Exists(targetIniFolder))
            {
                Directory.CreateDirectory(targetIniFolder);
            }
        }

        private static void EnsureSection(IniStore data, string section)
        {
            data.EnsureSection(section);
        }

        internal static void UpdateIniFile(string filePath, Action<IniStore> update)
        {
            ArgumentNullException.ThrowIfNull(update);
            SettingsFileSynchronization.Execute(filePath, canonicalPath =>
            {
                IniStore data = LoadForUpdate(canonicalPath);
                update(data);
                SettingsSchema.StampCurrent(data);
                data.Save(canonicalPath);
            });
        }

        private static void UpdateDialogIniFile(string filePath, Action<IniStore> update)
        {
            try
            {
                UpdateIniFile(filePath, update);
            }
            catch (InvalidDataException ex)
            {
                Debug.WriteLine($"[DSTVER-SETTINGS-SAVE-SCHEMA-BLOCKED] {ex.Message}");
            }
        }

        private static IniStore LoadForUpdate(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return new IniStore();
            }

            IniStore data = IniStore.Load(filePath);
            SettingsSchemaInspection inspection = SettingsSchema.Inspect(data);
            if (inspection.Disposition is SettingsSchemaDisposition.Invalid or
                SettingsSchemaDisposition.FutureUnsupported)
            {
                throw new InvalidDataException(
                    inspection.Diagnostic?.Message ??
                    "The settings schema is invalid or unsupported and cannot be overwritten safely.");
            }

            return data;
        }

        private static IniStore? LoadIniFileForRead(string filePath)
        {
            return SettingsFileSynchronization.Execute(filePath, canonicalPath =>
            {
                if (!File.Exists(canonicalPath))
                {
                    return null;
                }

                try
                {
                    IniStore data = IniStore.Load(canonicalPath);
                    SettingsSchemaInspection inspection = SettingsSchema.Inspect(data);
                    if (inspection.Disposition is SettingsSchemaDisposition.Invalid or
                        SettingsSchemaDisposition.FutureUnsupported)
                    {
                        if (inspection.Diagnostic is not null)
                        {
                            Debug.WriteLine($"[{inspection.Diagnostic.Code}] {inspection.Diagnostic.Message}");
                        }

                        return null;
                    }

                    if (inspection.Disposition != SettingsSchemaDisposition.Current)
                    {
                        try
                        {
                            SettingsSchema.StampCurrent(data);
                            data.Save(canonicalPath);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            Debug.WriteLine(
                                $"[DSTVER-SETTINGS-SCHEMA-MIGRATION-WRITE-FAILED] " +
                                $"Dialog settings were loaded but schema metadata was not persisted: {ex.Message}");
                        }
                    }

                    return data;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Debug.WriteLine($"[DSTVER-SETTINGS-READ-FAILED] {ex.Message}");
                    return null;
                }
            });
        }

        private static void WriteAppSettings(IniStore data, AppSettings settings)
        {
            SetValue(data, "Paths", "ImportPath", settings.ImportPath);
            SetValue(data, "Paths", "PartsPath", settings.PartsPath);
            SetValue(data, "System Options", "ReverseScrollWheel", settings.ReverseScrollWheel.ToString());

            // Legacy keys maintained so older versions do not break when reading the same INI.
            SetValue(data, "Appearance", "BackgroundColor", settings.BackgroundColor);
            SetValue(data, "Appearance", "WindowColor", settings.WindowColor);

            SetValue(data, "Appearance", "ThemeMode", settings.ThemeMode);
            SetValue(data, "Appearance", "AccentColor", settings.AccentColor);
            SetValue(data, "Appearance", "UiDensity", settings.UiDensity);
            SetValue(data, "Appearance", "FontSize", settings.FontSize.ToString(CultureInfo.InvariantCulture));
            SetValue(data, "Appearance", "UseCompactCommandBar", settings.UseCompactCommandBar.ToString());
            SetValue(data, "Appearance", "FeatureArcSegments", settings.FeatureArcSegments.ToString(CultureInfo.InvariantCulture));
            SetValue(data, "Appearance", "ViewRenderMode", settings.ViewRenderMode);

            SetValue(data, "Workspace", "ShowLineNumbers", settings.ShowLineNumbers.ToString());
            SetValue(data, "Workspace", "ShowStatusHints", settings.ShowStatusHints.ToString());
            SetValue(data, "Workspace", "LastWorkspaceLayout", settings.LastWorkspaceLayout ?? string.Empty);
        }

        private static AppSettings ReadAppSettings(IniStore data)
        {
            var settings = new AppSettings();
            settings.ImportPath = GetString(data, "Paths", "ImportPath", settings.ImportPath);
            settings.PartsPath = GetString(data, "Paths", "PartsPath", settings.PartsPath);
            settings.ReverseScrollWheel = GetBool(data, "System Options", "ReverseScrollWheel", settings.ReverseScrollWheel);
            settings.BackgroundColor = GetString(data, "Appearance", "BackgroundColor", settings.BackgroundColor);
            settings.WindowColor = GetString(data, "Appearance", "WindowColor", settings.WindowColor);
            settings.ThemeMode = GetMigratedThemeMode(data, settings.BackgroundColor, settings.WindowColor);
            settings.AccentColor = GetMigratedAccentColor(data, settings.BackgroundColor, settings.AccentColor);
            settings.UiDensity = GetString(data, "Appearance", "UiDensity", settings.UiDensity);
            settings.FontSize = GetInt(data, "Appearance", "FontSize", settings.FontSize);
            settings.UseCompactCommandBar = GetBool(data, "Appearance", "UseCompactCommandBar", settings.UseCompactCommandBar);
            settings.FeatureArcSegments = Math.Max(8, GetInt(data, "Appearance", "FeatureArcSegments", settings.FeatureArcSegments));
            settings.ViewRenderMode = GetString(data, "Appearance", "ViewRenderMode", settings.ViewRenderMode);
            settings.ShowLineNumbers = GetBool(data, "Workspace", "ShowLineNumbers", settings.ShowLineNumbers);
            settings.ShowStatusHints = GetBool(data, "Workspace", "ShowStatusHints", settings.ShowStatusHints);
            settings.LastWorkspaceLayout = GetString(data, "Workspace", "LastWorkspaceLayout", settings.LastWorkspaceLayout);
            return settings;
        }

        private static void SetValue(IniStore data, string section, string key, string value)
        {
            EnsureSection(data, section);
            data.SetValue(section, key, value);
        }

        private static string GetString(IniStore data, string section, string key, string defaultValue)
        {
            return data.TryGetValue(section, key, out string? value)
                ? value
                : defaultValue;
        }

        private static bool GetBool(IniStore data, string section, string key, bool defaultValue)
        {
            string raw = GetString(data, section, key, defaultValue.ToString());
            return bool.TryParse(raw, out bool parsed) ? parsed : defaultValue;
        }

        private static int GetInt(IniStore data, string section, string key, int defaultValue)
        {
            string raw = GetString(data, section, key, defaultValue.ToString(CultureInfo.InvariantCulture));
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : defaultValue;
        }

        private static string GetMigratedThemeMode(IniStore data, string legacyBackgroundColor, string legacyWindowColor)
        {
            string configuredMode = GetString(data, "Appearance", "ThemeMode", string.Empty);
            if (string.Equals(configuredMode, "Light", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(configuredMode, "Dark", StringComparison.OrdinalIgnoreCase))
            {
                return char.ToUpperInvariant(configuredMode[0]) + configuredMode[1..].ToLowerInvariant();
            }

            string combined = $"{legacyBackgroundColor} {legacyWindowColor}";
            if (combined.Contains("black", StringComparison.OrdinalIgnoreCase) ||
                combined.Contains("dark", StringComparison.OrdinalIgnoreCase))
            {
                return ThemeMode.Dark.ToString();
            }

            return ThemeMode.Light.ToString();
        }

        private static string GetMigratedAccentColor(IniStore data, string legacyBackgroundColor, string defaultAccent)
        {
            string configured = GetString(data, "Appearance", "AccentColor", string.Empty);
            if (ThemeManager.TryParseHexColor(configured, out _))
            {
                return configured;
            }

            if (legacyBackgroundColor.Contains("Blue", StringComparison.OrdinalIgnoreCase))
            {
                return "#0F6CBD";
            }

            return defaultAccent;
        }
    }
}
