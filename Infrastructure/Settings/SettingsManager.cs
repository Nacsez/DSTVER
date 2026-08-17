using System.Diagnostics;
using System.Globalization;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Rendering;

namespace DSTVER.Infrastructure.Settings
{
    public static class SettingsManager
    {
        private delegate bool TryNormalizeStringSetting(
            string? value,
            out string normalized);

        private static readonly object IniMigrationLock = new();
        private static bool iniMigrationChecked;
        private static readonly AsyncLocal<IniDirectoryOverride?> IniDirectoryOverrideContext = new();
        private static readonly IReadOnlyDictionary<string, string> SupportedRenderModes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["TranslucentBlue"] = "TranslucentBlue",
                ["Translucent Blue"] = "TranslucentBlue",
                ["LightGray"] = "LightGray",
                ["LightGrey"] = "LightGray",
                ["Light Gray"] = "LightGray",
                ["Light Grey"] = "LightGray",
                ["ColoredFaces"] = "ColoredFaces",
                ["Colored Faces"] = "ColoredFaces",
                ["Metal"] = "Metal",
                ["Metal Material"] = "Metal",

                // Beta.4 and earlier names. They remain accepted so an existing local
                // configuration moves into the four-mode model without user action.
                ["XRay"] = "TranslucentBlue",
                ["Flat"] = "LightGray",
                ["Shaded"] = "Metal",
                ["Wireframe"] = "LightGray",
                ["Colorful"] = "ColoredFaces",
                ["Studio"] = "Metal",

                // Early development builds could serialize the enum's numeric value.
                ["0"] = "Metal",
                ["1"] = "LightGray",
                ["2"] = "ColoredFaces",
                ["3"] = "LightGray",
                ["4"] = "TranslucentBlue",
                ["5"] = "Metal"
            };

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
                IReadOnlyList<SettingsDiagnostic> normalizationDiagnostics =
                    SaveSettingsCore(settings, savePath);
                return new SettingsSaveResult(
                    succeeded: true,
                    normalizationDiagnostics);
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

        private static IReadOnlyList<SettingsDiagnostic> SaveSettingsCore(
            AppSettings settings,
            string savePath)
        {
            IReadOnlyList<SettingsDiagnostic> normalizationDiagnostics = [];
            SettingsFileSynchronization.Execute(savePath, canonicalPath =>
            {
                IniStore data = LoadForUpdate(canonicalPath);
                normalizationDiagnostics = WriteAppSettings(data, settings);
                SettingsSchema.StampCurrent(data);
                data.Save(canonicalPath);
            });

            foreach (SettingsDiagnostic diagnostic in normalizationDiagnostics)
            {
                Debug.WriteLine(
                    $"[{diagnostic.Code}] {diagnostic.Message}");
            }

            return normalizationDiagnostics;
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

                var valueDiagnostics = new List<SettingsDiagnostic>();
                AppSettings loaded = ReadAppSettings(data, valueDiagnostics);
                if (inspection.Disposition == SettingsSchemaDisposition.Current)
                {
                    return new SettingsLoadResult(
                        loaded,
                        SettingsSchemaStatus.Current,
                        migrationPersisted: true,
                        valueDiagnostics);
                }

                var migrationDiagnostics = new List<SettingsDiagnostic>();
                if (inspection.Diagnostic is not null)
                {
                    migrationDiagnostics.Add(inspection.Diagnostic);
                }
                migrationDiagnostics.AddRange(valueDiagnostics);

                bool migrationPersisted;
                try
                {
                    // Persist the derived viewport choice while the legacy value is still
                    // available. Otherwise the schema stamp makes the migration look complete,
                    // but a later release cannot distinguish the intentional legacy color from
                    // an absent modern setting.
                    SetValue(
                        data,
                        "Appearance",
                        "ViewportBackground",
                        loaded.ViewportBackground);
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
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            string? overriddenIniFolder = IniDirectoryOverrideContext.Value?.DirectoryPath;

            if (overriddenIniFolder is not null)
            {
                Directory.CreateDirectory(overriddenIniFolder);
                return Path.Combine(overriddenIniFolder, fileName);
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string iniFolder = Path.Combine(localAppData, "DSTVER", "IniFiles");

            EnsureIniDirectoryReady(iniFolder);
            return Path.Combine(iniFolder, fileName);
        }

        /// <summary>
        /// Redirects shared INI files into an isolated directory for an integration-test scope.
        /// The override follows the current execution context so an abandoned STA test cannot
        /// redirect unrelated tests. Callers must still dispose nested scopes in
        /// last-in/first-out order. Production code cannot opt into this path because the hook is
        /// internal to the assembly.
        /// </summary>
        internal static IDisposable UseIniDirectoryForTests(string directoryPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
            string canonicalPath = Path.GetFullPath(directoryPath);
            var scope = new IniDirectoryOverride(
                canonicalPath,
                IniDirectoryOverrideContext.Value);
            IniDirectoryOverrideContext.Value = scope;
            return scope;
        }

        private sealed class IniDirectoryOverride : IDisposable
        {
            private readonly IniDirectoryOverride? previous;
            private bool disposed;

            public IniDirectoryOverride(
                string directoryPath,
                IniDirectoryOverride? previousOverride)
            {
                DirectoryPath = directoryPath;
                previous = previousOverride;
            }

            public string DirectoryPath { get; }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                if (!ReferenceEquals(IniDirectoryOverrideContext.Value, this))
                {
                    throw new InvalidOperationException(
                        "INI directory test scopes must be disposed in last-in/first-out order.");
                }

                IniDirectoryOverrideContext.Value = previous;
                disposed = true;
            }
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

        private static IReadOnlyList<SettingsDiagnostic> WriteAppSettings(
            IniStore data,
            AppSettings settings)
        {
            var normalizationDiagnostics = new List<SettingsDiagnostic>();
            int normalizedFontSize = NormalizeFontSize(
                settings.FontSize,
                out SettingsDiagnostic? fontSizeDiagnostic);
            if (fontSizeDiagnostic is not null)
            {
                normalizationDiagnostics.Add(fontSizeDiagnostic);
            }

            int normalizedFeatureArcSegments = NormalizeFeatureArcSegments(
                settings.FeatureArcSegments,
                out SettingsDiagnostic? featureArcSegmentsDiagnostic);
            if (featureArcSegmentsDiagnostic is not null)
            {
                normalizationDiagnostics.Add(featureArcSegmentsDiagnostic);
            }

            IconDisplayMode normalizedIconDisplay = NormalizeIconDisplayMode(
                settings.CommandIconDisplay,
                out SettingsDiagnostic? iconDisplayDiagnostic);
            if (iconDisplayDiagnostic is not null)
            {
                normalizationDiagnostics.Add(iconDisplayDiagnostic);
            }

            string normalizedViewportBackground = NormalizeViewportBackground(
                settings.ViewportBackground,
                out SettingsDiagnostic? viewportBackgroundDiagnostic);
            if (viewportBackgroundDiagnostic is not null)
            {
                normalizationDiagnostics.Add(viewportBackgroundDiagnostic);
            }

            string normalizedViewRenderMode = NormalizeRenderMode(
                settings.ViewRenderMode,
                fallback: "TranslucentBlue",
                settingName: "view render mode",
                diagnosticCode: "DSTVER-SETTINGS-VIEW-RENDER-MODE-NORMALIZED",
                out SettingsDiagnostic? viewModeDiagnostic);
            if (viewModeDiagnostic is not null)
            {
                normalizationDiagnostics.Add(viewModeDiagnostic);
            }

            string normalizedOrientationWidgetMode = NormalizeOrientationWidgetMode(
                settings.RenderCubeMode,
                out SettingsDiagnostic? orientationWidgetDiagnostic);
            if (orientationWidgetDiagnostic is not null)
            {
                normalizationDiagnostics.Add(orientationWidgetDiagnostic);
            }

            int normalizedOrientationWidgetSize = NormalizeOrientationWidgetSize(
                settings.OrientationWidgetSize,
                out SettingsDiagnostic? orientationWidgetSizeDiagnostic);
            if (orientationWidgetSizeDiagnostic is not null)
            {
                normalizationDiagnostics.Add(orientationWidgetSizeDiagnostic);
            }

            string normalizedScreenshotFormat = NormalizeStringSetting(
                settings.ScreenshotFormat,
                ScreenshotExportSettings.DefaultFormat,
                "screenshot format",
                "DSTVER-SETTINGS-SCREENSHOT-FORMAT-NORMALIZED",
                ScreenshotExportSettings.TryNormalizeFormat,
                out SettingsDiagnostic? screenshotFormatDiagnostic);
            if (screenshotFormatDiagnostic is not null)
            {
                normalizationDiagnostics.Add(screenshotFormatDiagnostic);
            }

            string normalizedStlNamingMask = NormalizeStringSetting(
                settings.StlNamingMask,
                ExportFileNaming.DefaultModelMask,
                "STL naming mask",
                "DSTVER-SETTINGS-STL-NAMING-MASK-NORMALIZED",
                ExportFileNaming.TryNormalizeModelMask,
                out SettingsDiagnostic? stlNamingMaskDiagnostic);
            if (stlNamingMaskDiagnostic is not null)
            {
                normalizationDiagnostics.Add(stlNamingMaskDiagnostic);
            }

            string normalizedStepNamingMask = NormalizeStringSetting(
                settings.StepNamingMask,
                ExportFileNaming.DefaultModelMask,
                "STEP/STP naming mask",
                "DSTVER-SETTINGS-STEP-NAMING-MASK-NORMALIZED",
                ExportFileNaming.TryNormalizeModelMask,
                out SettingsDiagnostic? stepNamingMaskDiagnostic);
            if (stepNamingMaskDiagnostic is not null)
            {
                normalizationDiagnostics.Add(stepNamingMaskDiagnostic);
            }

            string normalizedScreenshotNamingMask = NormalizeStringSetting(
                settings.ScreenshotNamingMask,
                ExportFileNaming.DefaultScreenshotMask,
                "screenshot naming mask",
                "DSTVER-SETTINGS-SCREENSHOT-NAMING-MASK-NORMALIZED",
                ExportFileNaming.TryNormalizeScreenshotMask,
                out SettingsDiagnostic? screenshotNamingMaskDiagnostic);
            if (screenshotNamingMaskDiagnostic is not null)
            {
                normalizationDiagnostics.Add(screenshotNamingMaskDiagnostic);
            }

            SetValue(data, "Paths", "ImportPath", settings.ImportPath);
            SetValue(data, "Paths", "PartsPath", settings.PartsPath);
            SetValue(data, "Paths", "PartFolderAliases", settings.PartFolderAliases ?? string.Empty);
            SetValue(data, "Paths", "StlPath", settings.StlPath);
            SetValue(data, "Paths", "StepPath", settings.StepPath);
            SetValue(data, "Export", "ScreenshotFormat", normalizedScreenshotFormat);
            SetValue(data, "Export", "StlNamingMask", normalizedStlNamingMask);
            SetValue(data, "Export", "StepNamingMask", normalizedStepNamingMask);
            SetValue(data, "Export", "ScreenshotNamingMask", normalizedScreenshotNamingMask);
            SetValue(data, "System Options", "ReverseScrollWheel", settings.ReverseScrollWheel.ToString());
            SetValue(data, "System Options", "ProcessAllPartsOnImport", settings.ProcessAllPartsOnImport.ToString());

            // Legacy keys maintained so older versions do not break when reading the same INI.
            SetValue(data, "Appearance", "BackgroundColor", settings.BackgroundColor);
            SetValue(data, "Appearance", "WindowColor", settings.WindowColor);

            SetValue(data, "Appearance", "ThemeMode", settings.ThemeMode);
            SetValue(data, "Appearance", "AccentColor", settings.AccentColor);
            SetValue(data, "Appearance", "ViewportBackground", normalizedViewportBackground);
            SetValue(data, "Appearance", "UiDensity", settings.UiDensity);
            SetValue(data, "Appearance", "FontSize", normalizedFontSize.ToString(CultureInfo.InvariantCulture));
            SetValue(data, "Appearance", "IconDisplayMode", normalizedIconDisplay.ToString());
            SetValue(data, "Appearance", "UseCompactCommandBar", settings.UseCompactCommandBar.ToString());
            SetValue(
                data,
                "Appearance",
                "FeatureArcSegments",
                normalizedFeatureArcSegments.ToString(CultureInfo.InvariantCulture));
            SetValue(data, "Appearance", "ViewRenderMode", normalizedViewRenderMode);
            SetValue(data, "Appearance", "ShowOverlayLines", settings.ShowOverlayLines.ToString());
            SetValue(data, "Appearance", "RenderCubeMode", normalizedOrientationWidgetMode);
            SetValue(
                data,
                "Appearance",
                "OrientationWidgetSize",
                normalizedOrientationWidgetSize.ToString(CultureInfo.InvariantCulture));
            SetValue(data, "Appearance", "ShowFace", settings.ShowFace.ToString());

            SetValue(data, "Workspace", "ShowLineNumbers", settings.ShowLineNumbers.ToString());
            SetValue(data, "Workspace", "ShowStatusHints", settings.ShowStatusHints.ToString());
            SetValue(data, "Workspace", "ShowViewportLegend", settings.ShowViewportLegend.ToString());
            SetValue(data, "Workspace", "SortGroupByFields", settings.SortGroupByFields.ToString());
            SetValue(data, "Workspace", "LastWorkspaceLayout", settings.LastWorkspaceLayout ?? string.Empty);

            return normalizationDiagnostics;
        }

        private static AppSettings ReadAppSettings(
            IniStore data,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            var settings = new AppSettings();
            settings.ImportPath = GetString(data, "Paths", "ImportPath", settings.ImportPath);
            settings.PartsPath = GetString(data, "Paths", "PartsPath", settings.PartsPath);
            settings.PartFolderAliases = GetString(
                data,
                "Paths",
                "PartFolderAliases",
                settings.PartFolderAliases);
            settings.StlPath = GetString(data, "Paths", "StlPath", settings.StlPath);
            settings.StepPath = GetString(data, "Paths", "StepPath", settings.StepPath);
            settings.ScreenshotFormat = ReadNormalizedStringSetting(
                data,
                "Export",
                "ScreenshotFormat",
                settings.ScreenshotFormat,
                "screenshot format",
                "DSTVER-SETTINGS-SCREENSHOT-FORMAT-NORMALIZED",
                ScreenshotExportSettings.TryNormalizeFormat,
                diagnostics);
            settings.StlNamingMask = ReadNormalizedStringSetting(
                data,
                "Export",
                "StlNamingMask",
                settings.StlNamingMask,
                "STL naming mask",
                "DSTVER-SETTINGS-STL-NAMING-MASK-NORMALIZED",
                ExportFileNaming.TryNormalizeModelMask,
                diagnostics);
            settings.StepNamingMask = ReadNormalizedStringSetting(
                data,
                "Export",
                "StepNamingMask",
                settings.StepNamingMask,
                "STEP/STP naming mask",
                "DSTVER-SETTINGS-STEP-NAMING-MASK-NORMALIZED",
                ExportFileNaming.TryNormalizeModelMask,
                diagnostics);
            settings.ScreenshotNamingMask = ReadNormalizedStringSetting(
                data,
                "Export",
                "ScreenshotNamingMask",
                settings.ScreenshotNamingMask,
                "screenshot naming mask",
                "DSTVER-SETTINGS-SCREENSHOT-NAMING-MASK-NORMALIZED",
                ExportFileNaming.TryNormalizeScreenshotMask,
                diagnostics);
            settings.ReverseScrollWheel = GetBool(data, "System Options", "ReverseScrollWheel", settings.ReverseScrollWheel);
            settings.ProcessAllPartsOnImport = GetBool(
                data,
                "System Options",
                "ProcessAllPartsOnImport",
                settings.ProcessAllPartsOnImport);
            settings.BackgroundColor = GetString(data, "Appearance", "BackgroundColor", settings.BackgroundColor);
            settings.WindowColor = GetString(data, "Appearance", "WindowColor", settings.WindowColor);
            settings.ThemeMode = GetMigratedThemeMode(data, settings.BackgroundColor, settings.WindowColor);
            settings.AccentColor = GetMigratedAccentColor(data, settings.BackgroundColor, settings.AccentColor);
            settings.ViewportBackground = ReadViewportBackground(
                data,
                settings.BackgroundColor,
                diagnostics);
            settings.UiDensity = GetString(data, "Appearance", "UiDensity", settings.UiDensity);
            settings.FontSize = ReadFontSize(data, settings.FontSize, diagnostics);
            settings.CommandIconDisplay = ReadIconDisplayMode(
                data,
                settings.CommandIconDisplay,
                diagnostics);
            settings.UseCompactCommandBar = GetBool(data, "Appearance", "UseCompactCommandBar", settings.UseCompactCommandBar);
            settings.FeatureArcSegments = ReadFeatureArcSegments(
                data,
                settings.FeatureArcSegments,
                diagnostics);
            settings.ViewRenderMode = ReadRenderMode(
                data,
                "ViewRenderMode",
                settings.ViewRenderMode,
                diagnosticCode: "DSTVER-SETTINGS-VIEW-RENDER-MODE-NORMALIZED",
                diagnostics: diagnostics);
            settings.ShowOverlayLines = ReadOverlayLines(data, settings.ShowOverlayLines);
            settings.RenderCubeMode = ReadOrientationWidgetMode(
                data,
                settings.RenderCubeMode,
                diagnostics);
            settings.OrientationWidgetSize = ReadOrientationWidgetSize(
                data,
                settings.OrientationWidgetSize,
                diagnostics);
            settings.ShowFace = GetBool(data, "Appearance", "ShowFace", settings.ShowFace);
            settings.ShowLineNumbers = GetBool(data, "Workspace", "ShowLineNumbers", settings.ShowLineNumbers);
            settings.ShowStatusHints = GetBool(data, "Workspace", "ShowStatusHints", settings.ShowStatusHints);
            settings.ShowViewportLegend = GetBool(
                data,
                "Workspace",
                "ShowViewportLegend",
                settings.ShowViewportLegend);
            settings.SortGroupByFields = GetBool(
                data,
                "Workspace",
                "SortGroupByFields",
                settings.SortGroupByFields);
            settings.LastWorkspaceLayout = GetString(data, "Workspace", "LastWorkspaceLayout", settings.LastWorkspaceLayout);
            return settings;
        }

        private static int ReadFontSize(
            IniStore data,
            int defaultValue,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", "FontSize", out string rawValue))
            {
                return defaultValue;
            }

            if (!int.TryParse(
                    rawValue,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int parsedValue))
            {
                diagnostics.Add(new SettingsDiagnostic(
                    "DSTVER-SETTINGS-FONT-SIZE-NORMALIZED",
                    SettingsDiagnosticSeverity.Warning,
                    $"Configured font size '{rawValue}' is not an integer. " +
                    $"The default size {defaultValue} was used; supported sizes are " +
                    $"{AppSettings.MinimumSupportedFontSize}-{AppSettings.MaximumSupportedFontSize}."));
                return defaultValue;
            }

            int normalizedValue = NormalizeFontSize(
                parsedValue,
                out SettingsDiagnostic? normalizationDiagnostic);
            if (normalizationDiagnostic is not null)
            {
                diagnostics.Add(normalizationDiagnostic);
            }

            return normalizedValue;
        }

        private static int NormalizeFontSize(
            int requestedValue,
            out SettingsDiagnostic? diagnostic)
        {
            int normalizedValue = Math.Clamp(
                requestedValue,
                AppSettings.MinimumSupportedFontSize,
                AppSettings.MaximumSupportedFontSize);
            diagnostic = normalizedValue == requestedValue
                ? null
                : new SettingsDiagnostic(
                    "DSTVER-SETTINGS-FONT-SIZE-NORMALIZED",
                    SettingsDiagnosticSeverity.Warning,
                    $"Configured font size {requestedValue} is outside the supported range " +
                    $"{AppSettings.MinimumSupportedFontSize}-{AppSettings.MaximumSupportedFontSize} " +
                    $"and was clamped to {normalizedValue}.");
            return normalizedValue;
        }

        private static int ReadFeatureArcSegments(
            IniStore data,
            int defaultValue,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", "FeatureArcSegments", out string rawValue))
            {
                return defaultValue;
            }

            if (!int.TryParse(
                    rawValue,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int parsedValue))
            {
                diagnostics.Add(new SettingsDiagnostic(
                    "DSTVER-SETTINGS-FEATURE-ARC-SEGMENTS-NORMALIZED",
                    SettingsDiagnosticSeverity.Warning,
                    $"Configured feature arc segment count '{rawValue}' is not an integer. " +
                    $"The default count {defaultValue} was used; supported counts are " +
                    $"{GeometryTessellationLimits.MinimumSegmentsPerCurve}-" +
                    $"{GeometryTessellationLimits.MaximumSegmentsPerCurve}."));
                return defaultValue;
            }

            int normalizedValue = NormalizeFeatureArcSegments(
                parsedValue,
                out SettingsDiagnostic? normalizationDiagnostic);
            if (normalizationDiagnostic is not null)
            {
                diagnostics.Add(normalizationDiagnostic);
            }

            return normalizedValue;
        }

        private static IconDisplayMode ReadIconDisplayMode(
            IniStore data,
            IconDisplayMode defaultValue,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", "IconDisplayMode", out string rawValue))
            {
                return defaultValue;
            }

            if (IconDisplaySettings.TryParse(rawValue, out IconDisplayMode parsedValue))
            {
                return parsedValue;
            }

            diagnostics.Add(new SettingsDiagnostic(
                "DSTVER-SETTINGS-ICON-DISPLAY-NORMALIZED",
                SettingsDiagnosticSeverity.Warning,
                $"Configured icon display mode '{rawValue}' is unsupported and was " +
                $"normalized to '{IconDisplaySettings.DefaultMode}'. Supported values are " +
                "None, Small, and Large."));
            return IconDisplaySettings.DefaultMode;
        }

        private static IconDisplayMode NormalizeIconDisplayMode(
            IconDisplayMode requestedValue,
            out SettingsDiagnostic? diagnostic)
        {
            if (Enum.IsDefined(requestedValue))
            {
                diagnostic = null;
                return requestedValue;
            }

            diagnostic = new SettingsDiagnostic(
                "DSTVER-SETTINGS-ICON-DISPLAY-NORMALIZED",
                SettingsDiagnosticSeverity.Warning,
                $"Configured icon display mode '{requestedValue}' is unsupported and was " +
                $"normalized to '{IconDisplaySettings.DefaultMode}'. Supported values are " +
                "None, Small, and Large.");
            return IconDisplaySettings.DefaultMode;
        }

        private static string ReadViewportBackground(
            IniStore data,
            string legacyBackgroundColor,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", "ViewportBackground", out string rawValue))
            {
                return ViewportBackgroundSettings.MigrateLegacy(legacyBackgroundColor);
            }

            if (ViewportBackgroundSettings.TryNormalize(rawValue, out string normalized))
            {
                return normalized;
            }

            diagnostics.Add(new SettingsDiagnostic(
                "DSTVER-SETTINGS-VIEWPORT-BACKGROUND-NORMALIZED",
                SettingsDiagnosticSeverity.Warning,
                $"Configured viewport background '{rawValue}' is unsupported and was " +
                $"normalized to '{ViewportBackgroundSettings.Default}'."));
            return ViewportBackgroundSettings.Default;
        }

        private static string NormalizeViewportBackground(
            string? requestedValue,
            out SettingsDiagnostic? diagnostic)
        {
            if (ViewportBackgroundSettings.TryNormalize(requestedValue, out string normalized))
            {
                diagnostic = null;
                return normalized;
            }

            diagnostic = new SettingsDiagnostic(
                "DSTVER-SETTINGS-VIEWPORT-BACKGROUND-NORMALIZED",
                SettingsDiagnosticSeverity.Warning,
                $"Configured viewport background '{requestedValue}' is unsupported and was " +
                $"normalized to '{ViewportBackgroundSettings.Default}'.");
            return ViewportBackgroundSettings.Default;
        }

        private static int NormalizeFeatureArcSegments(
            int requestedValue,
            out SettingsDiagnostic? diagnostic)
        {
            int normalizedValue =
                GeometryTessellationLimits.ClampSegmentsPerCurve(requestedValue);
            diagnostic = normalizedValue == requestedValue
                ? null
                : new SettingsDiagnostic(
                    "DSTVER-SETTINGS-FEATURE-ARC-SEGMENTS-NORMALIZED",
                    SettingsDiagnosticSeverity.Warning,
                    $"Configured feature arc segment count {requestedValue} is outside the " +
                    $"supported range {GeometryTessellationLimits.MinimumSegmentsPerCurve}-" +
                    $"{GeometryTessellationLimits.MaximumSegmentsPerCurve} and was clamped " +
                    $"to {normalizedValue}.");
            return normalizedValue;
        }

        private static string ReadRenderMode(
            IniStore data,
            string key,
            string defaultValue,
            string diagnosticCode,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", key, out string rawValue))
            {
                return defaultValue;
            }

            string normalizedValue = NormalizeRenderMode(
                rawValue,
                defaultValue,
                "view render mode",
                diagnosticCode,
                out SettingsDiagnostic? diagnostic);
            if (diagnostic is not null)
            {
                diagnostics.Add(diagnostic);
            }

            return normalizedValue;
        }

        private static string NormalizeRenderMode(
            string? requestedValue,
            string fallback,
            string settingName,
            string diagnosticCode,
            out SettingsDiagnostic? diagnostic)
        {
            string candidate = requestedValue?.Trim() ?? string.Empty;
            if (SupportedRenderModes.TryGetValue(candidate, out string? canonicalValue))
            {
                diagnostic = null;
                return canonicalValue;
            }

            diagnostic = new SettingsDiagnostic(
                diagnosticCode,
                SettingsDiagnosticSeverity.Warning,
                $"Configured {settingName} '{requestedValue}' is unsupported and was " +
                $"normalized to '{fallback}'.");
            return fallback;
        }

        private static string ReadOrientationWidgetMode(
            IniStore data,
            string defaultValue,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", "RenderCubeMode", out string rawValue))
            {
                return defaultValue;
            }

            string normalizedValue = NormalizeOrientationWidgetMode(
                rawValue,
                out SettingsDiagnostic? diagnostic);
            if (diagnostic is not null)
            {
                diagnostics.Add(diagnostic);
            }

            return normalizedValue;
        }

        private static string NormalizeOrientationWidgetMode(
            string? requestedValue,
            out SettingsDiagnostic? diagnostic)
        {
            if (OrientationWidgetPresentation.TryParse(
                    requestedValue,
                    out OrientationWidgetMode parsedMode))
            {
                diagnostic = null;
                return OrientationWidgetPresentation.ToSettingValue(parsedMode);
            }

            string fallback = OrientationWidgetPresentation.ClassicSettingValue;
            diagnostic = new SettingsDiagnostic(
                "DSTVER-SETTINGS-RENDER-CUBE-MODE-NORMALIZED",
                SettingsDiagnosticSeverity.Warning,
                $"Configured orientation widget mode '{requestedValue}' is unsupported and was " +
                $"normalized to '{fallback}'. Supported values are Classic and Directional Arrows.");
            return fallback;
        }

        private static int ReadOrientationWidgetSize(
            IniStore data,
            int defaultValue,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue("Appearance", "OrientationWidgetSize", out string rawValue))
            {
                return defaultValue;
            }

            if (!int.TryParse(
                    rawValue,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int parsedValue))
            {
                diagnostics.Add(new SettingsDiagnostic(
                    "DSTVER-SETTINGS-ORIENTATION-WIDGET-SIZE-NORMALIZED",
                    SettingsDiagnosticSeverity.Warning,
                    $"Configured orientation widget size '{rawValue}' is not an integer. " +
                    $"The default level {defaultValue} was used; supported levels are " +
                    $"{OrientationWidgetPresentation.MinimumSizeLevel}-" +
                    $"{OrientationWidgetPresentation.MaximumSizeLevel}."));
                return defaultValue;
            }

            int normalizedValue = NormalizeOrientationWidgetSize(
                parsedValue,
                out SettingsDiagnostic? diagnostic);
            if (diagnostic is not null)
            {
                diagnostics.Add(diagnostic);
            }

            return normalizedValue;
        }

        private static int NormalizeOrientationWidgetSize(
            int requestedValue,
            out SettingsDiagnostic? diagnostic)
        {
            int normalizedValue = OrientationWidgetPresentation.NormalizeSizeLevel(
                requestedValue);
            diagnostic = normalizedValue == requestedValue
                ? null
                : new SettingsDiagnostic(
                    "DSTVER-SETTINGS-ORIENTATION-WIDGET-SIZE-NORMALIZED",
                    SettingsDiagnosticSeverity.Warning,
                    $"Configured orientation widget size {requestedValue} is outside the " +
                    $"supported range {OrientationWidgetPresentation.MinimumSizeLevel}-" +
                    $"{OrientationWidgetPresentation.MaximumSizeLevel} and was clamped " +
                    $"to {normalizedValue}.");
            return normalizedValue;
        }

        private static string ReadNormalizedStringSetting(
            IniStore data,
            string section,
            string key,
            string fallback,
            string settingName,
            string diagnosticCode,
            TryNormalizeStringSetting tryNormalize,
            ICollection<SettingsDiagnostic> diagnostics)
        {
            if (!data.TryGetValue(section, key, out string rawValue))
            {
                return fallback;
            }

            string normalized = NormalizeStringSetting(
                rawValue,
                fallback,
                settingName,
                diagnosticCode,
                tryNormalize,
                out SettingsDiagnostic? diagnostic);
            if (diagnostic is not null)
            {
                diagnostics.Add(diagnostic);
            }

            return normalized;
        }

        private static string NormalizeStringSetting(
            string? requestedValue,
            string fallback,
            string settingName,
            string diagnosticCode,
            TryNormalizeStringSetting tryNormalize,
            out SettingsDiagnostic? diagnostic)
        {
            if (tryNormalize(requestedValue, out string normalized))
            {
                diagnostic = null;
                return normalized;
            }

            diagnostic = new SettingsDiagnostic(
                diagnosticCode,
                SettingsDiagnosticSeverity.Warning,
                $"Configured {settingName} '{requestedValue}' is unsupported and was " +
                $"normalized to '{fallback}'.");
            return fallback;
        }

        private static bool ReadOverlayLines(IniStore data, bool defaultValue)
        {
            if (data.TryGetValue("Appearance", "ShowOverlayLines", out _))
            {
                return GetBool(data, "Appearance", "ShowOverlayLines", defaultValue);
            }

            // Beta.4 encoded overlay state by switching the surface mode to XRay.
            // Preserve that state once, while leaving all new surface modes independent.
            if (!data.TryGetValue("Appearance", "ViewRenderMode", out string legacyMode))
            {
                return defaultValue;
            }

            return legacyMode.Trim() switch
            {
                string value when value.Equals("XRay", StringComparison.OrdinalIgnoreCase) => true,
                "4" => true,
                string value when value.Equals("Shaded", StringComparison.OrdinalIgnoreCase) ||
                    value.Equals("Flat", StringComparison.OrdinalIgnoreCase) ||
                    value.Equals("Colorful", StringComparison.OrdinalIgnoreCase) ||
                    value.Equals("Wireframe", StringComparison.OrdinalIgnoreCase) ||
                    value.Equals("Studio", StringComparison.OrdinalIgnoreCase) => false,
                "0" or "1" or "2" or "3" or "5" => false,
                _ => defaultValue
            };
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

        private static string GetMigratedThemeMode(IniStore data, string legacyBackgroundColor, string legacyWindowColor)
        {
            string configuredMode = GetString(data, "Appearance", "ThemeMode", string.Empty);
            if (string.Equals(configuredMode, "System", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(configuredMode, "Light", StringComparison.OrdinalIgnoreCase) ||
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

            bool hasLegacyAppearance =
                data.TryGetValue("Appearance", "BackgroundColor", out _) ||
                data.TryGetValue("Appearance", "WindowColor", out _);
            return hasLegacyAppearance
                ? ThemeMode.Light.ToString()
                : ThemeMode.System.ToString();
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
