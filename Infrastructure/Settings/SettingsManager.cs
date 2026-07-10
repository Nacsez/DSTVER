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
            var data = File.Exists(savePath) ? IniStore.Load(savePath) : new IniStore();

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

            data.Save(savePath);
        }

        public static AppSettings LoadSettings(string loadPath)
        {
            var settings = new AppSettings();

            if (!File.Exists(loadPath))
            {
                Debug.WriteLine("INI file not found. Creating a new one with default values.");
                SaveSettings(settings, loadPath);
                return settings;
            }

            IniStore data = IniStore.Load(loadPath);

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
            IniStore data = File.Exists(iniPath) ? IniStore.Load(iniPath) : new IniStore();

            EnsureSection(data, dialogName);
            foreach ((string key, bool value) in settings)
            {
                data.SetValue(dialogName, key, value.ToString());
            }

            data.Save(iniPath);
        }

        public static void SaveDialogIntSettings(string dialogName, Dictionary<string, int> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            IniStore data = File.Exists(iniPath) ? IniStore.Load(iniPath) : new IniStore();

            EnsureSection(data, dialogName);
            foreach ((string key, int value) in settings)
            {
                data.SetValue(dialogName, key, value.ToString(CultureInfo.InvariantCulture));
            }

            data.Save(iniPath);
        }

        public static void SaveDialogStringSettings(string dialogName, Dictionary<string, string> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            IniStore data = File.Exists(iniPath) ? IniStore.Load(iniPath) : new IniStore();

            EnsureSection(data, dialogName);
            foreach ((string key, string value) in settings)
            {
                data.SetValue(dialogName, key, value);
            }

            data.Save(iniPath);
        }

        public static Dictionary<string, bool> LoadDialogSettings(string dialogName)
        {
            var settings = new Dictionary<string, bool>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            IniStore data = IniStore.Load(iniPath);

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

            IniStore data = IniStore.Load(iniPath);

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

            IniStore data = IniStore.Load(iniPath);

            foreach ((string key, string valueText) in data.GetSectionEntries(dialogName))
            {
                settings[key] = valueText;
            }

            return settings;
        }

        public static void SaveDialogColumnSettings(string dialogName, Dictionary<string, (int DisplayIndex, int Width)> settings)
        {
            string iniPath = GetIniFilePath("dlgs.ini");
            IniStore data = File.Exists(iniPath) ? IniStore.Load(iniPath) : new IniStore();

            EnsureSection(data, dialogName);
            foreach ((string key, (int DisplayIndex, int Width) value) in settings)
            {
                data.SetValue(dialogName, $"{key}:DisplayIndex", value.DisplayIndex.ToString(CultureInfo.InvariantCulture));
                data.SetValue(dialogName, $"{key}:Width", value.Width.ToString(CultureInfo.InvariantCulture));
            }

            data.Save(iniPath);
        }

        public static Dictionary<string, (int DisplayIndex, int Width)> LoadDialogColumnSettings(string dialogName)
        {
            var settings = new Dictionary<string, (int DisplayIndex, int Width)>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            IniStore data = IniStore.Load(iniPath);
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
