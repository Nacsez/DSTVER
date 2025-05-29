using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using IniParser;
using IniParser.Model;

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