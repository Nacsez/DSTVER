using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using IniParser;
using IniParser.Model;
using System.Collections.Generic;
using System.Linq;

namespace DSTVER
{
    public static class SettingsManager
    {
        public static void SaveSettings(AppSettings settings, string savePath)
        {
            var parser = new FileIniDataParser();
            IniData data = new IniData();

            data["Paths"]["ImportPath"] = settings.ImportPath;
            data["Paths"]["PartsPath"] = settings.PartsPath;
            data["System Options"]["ReverseScrollWheel"] = settings.ReverseScrollWheel.ToString();
            data["Appearance"]["BackgroundColor"] = settings.BackgroundColor;
            data["Appearance"]["WindowColor"] = settings.WindowColor;
            data["Appearance"]["FontSize"] = settings.FontSize.ToString();

            parser.WriteFile(savePath, data);
        }

        public static AppSettings LoadSettings(string loadPath)
        {
            var parser = new FileIniDataParser();
            AppSettings settings = new AppSettings();

            if (!File.Exists(loadPath))
            {
                Debug.WriteLine("INI file not found. Creating a new one with default values.");
                SaveSettings(settings, loadPath);
                return settings;
            }

            IniData data = parser.ReadFile(loadPath);

            settings.ImportPath = data["Paths"].ContainsKey("ImportPath")
                ? data["Paths"]["ImportPath"]
                : settings.ImportPath;

            settings.PartsPath = data["Paths"].ContainsKey("PartsPath")
                ? data["Paths"]["PartsPath"]
                : settings.PartsPath;

            settings.ReverseScrollWheel = data["System Options"].ContainsKey("ReverseScrollWheel")
                ? bool.Parse(data["System Options"]["ReverseScrollWheel"])
                : settings.ReverseScrollWheel;

            settings.BackgroundColor = data["Appearance"].ContainsKey("BackgroundColor")
                ? data["Appearance"]["BackgroundColor"]
                : settings.BackgroundColor;

            settings.WindowColor = data["Appearance"].ContainsKey("WindowColor")
                ? data["Appearance"]["WindowColor"]
                : settings.WindowColor;
            
            settings.FontSize = data["Appearance"].ContainsKey("FontSize")
                ? int.Parse(data["Appearance"]["FontSize"])
                : settings.FontSize;

            return settings;
        }

        public static string GetIniFilePath(string fileName)
        {
            string iniFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IniFiles");

            if (!Directory.Exists(iniFolder))
                Directory.CreateDirectory(iniFolder);

            return Path.Combine(iniFolder, fileName);
        }

        public static void SaveDialogSettings(string dialogName, Dictionary<string, bool> settings)
        {
            var parser = new FileIniDataParser();
            string iniPath = GetIniFilePath("dlgs.ini");
            IniData data;

            if (File.Exists(iniPath))
            {
                data = parser.ReadFile(iniPath);
            }
            else
            {
                data = new IniData();
            }

            // Create section for this dialog if it doesn't exist
            if (!data.Sections.ContainsSection(dialogName))
            {
                data.Sections.AddSection(dialogName);
            }

            // Save each setting
            foreach (var setting in settings)
            {
                data[dialogName][setting.Key] = setting.Value.ToString();
            }

            parser.WriteFile(iniPath, data);
        }

        public static void SaveDialogIntSettings(string dialogName, Dictionary<string, int> settings)
        {
            var parser = new FileIniDataParser();
            string iniPath = GetIniFilePath("dlgs.ini");
            IniData data;

            if (File.Exists(iniPath))
            {
                data = parser.ReadFile(iniPath);
            }
            else
            {
                data = new IniData();
            }

            // Create section for this dialog if it doesn't exist
            if (!data.Sections.ContainsSection(dialogName))
            {
                data.Sections.AddSection(dialogName);
            }

            // Save each setting
            foreach (var setting in settings)
            {
                data[dialogName][setting.Key] = setting.Value.ToString();
            }

            parser.WriteFile(iniPath, data);
        }

        public static Dictionary<string, bool> LoadDialogSettings(string dialogName)
        {
            var settings = new Dictionary<string, bool>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            var parser = new FileIniDataParser();
            IniData data = parser.ReadFile(iniPath);

            if (data.Sections.ContainsSection(dialogName))
            {
                foreach (var key in data[dialogName])
                {
                    if (bool.TryParse(key.Value, out bool value))
                    {
                        settings[key.KeyName] = value;
                    }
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

            var parser = new FileIniDataParser();
            IniData data = parser.ReadFile(iniPath);

            if (data.Sections.ContainsSection(dialogName))
            {
                foreach (var key in data[dialogName])
                {
                    if (int.TryParse(key.Value, out int value))
                    {
                        settings[key.KeyName] = value;
                    }
                }
            }

            return settings;
        }

        public static void SaveDialogColumnSettings(string dialogName, Dictionary<string, (int DisplayIndex, int Width)> settings)
        {
            var parser = new FileIniDataParser();
            string iniPath = GetIniFilePath("dlgs.ini");
            IniData data;

            if (File.Exists(iniPath))
            {
                data = parser.ReadFile(iniPath);
            }
            else
            {
                data = new IniData();
            }

            // Create section for this dialog if it doesn't exist
            if (!data.Sections.ContainsSection(dialogName))
            {
                data.Sections.AddSection(dialogName);
            }

            // Save each setting
            foreach (var setting in settings)
            {
                data[dialogName][$"{setting.Key}:DisplayIndex"] = setting.Value.DisplayIndex.ToString();
                data[dialogName][$"{setting.Key}:Width"] = setting.Value.Width.ToString();
            }

            parser.WriteFile(iniPath, data);
        }

        public static Dictionary<string, (int DisplayIndex, int Width)> LoadDialogColumnSettings(string dialogName)
        {
            var settings = new Dictionary<string, (int DisplayIndex, int Width)>();
            string iniPath = GetIniFilePath("dlgs.ini");

            if (!File.Exists(iniPath))
            {
                return settings;
            }

            var parser = new FileIniDataParser();
            IniData data = parser.ReadFile(iniPath);

            if (data.Sections.ContainsSection(dialogName))
            {
                // Get unique column names from the keys
                var columnNames = data[dialogName]
                    .Select(k => k.KeyName.Split(':')[0])
                    .Distinct()
                    .ToList();

                foreach (var columnName in columnNames)
                {
                    string displayIndexKey = $"{columnName}:DisplayIndex";
                    string widthKey = $"{columnName}:Width";

                    if (data[dialogName].ContainsKey(displayIndexKey) && 
                        data[dialogName].ContainsKey(widthKey) &&
                        int.TryParse(data[dialogName][displayIndexKey], out int displayIndex) &&
                        int.TryParse(data[dialogName][widthKey], out int width))
                    {
                        settings[columnName] = (displayIndex, width);
                    }
                }
            }

            return settings;
        }
    }

    public static class ThemeManager
    {
        public static Color GetBackgroundColor(string colorName)
        {
            return colorName switch
            {
                "Black" => Color.Black,
                "White" => Color.White,
                "LightGray" => Color.LightGray,
                "DarkGray" => Color.DarkGray,
                "LightBlue" => Color.LightBlue,
                _ => Color.LightGray
            };
        }
    }

    public static class FontManager
    {
        public static void ApplyGlobalFont(Control parent, Font font)
        {
            parent.Font = font;

            foreach (Control c in parent.Controls)
                ApplyGlobalFont(c, font);

            if (parent is ToolStrip ts)
                ApplyToToolStrip(ts, font);

            if (parent.ContextMenuStrip != null)
                ApplyToToolStrip(parent.ContextMenuStrip, font);
        }

        private static void ApplyToToolStrip(ToolStrip strip, Font font)
        {
            strip.Font = font;
            foreach (ToolStripItem item in strip.Items)
                ApplyToItemAndChildren(item, font);
        }

        private static void ApplyToItemAndChildren(ToolStripItem item, Font font)
        {
            item.Font = font;
            if (item is ToolStripDropDownItem dd)
            {
                foreach (ToolStripItem child in dd.DropDownItems)
                    ApplyToItemAndChildren(child, font);
            }
        }
    }
} 