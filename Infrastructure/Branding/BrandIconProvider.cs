using DSTVER.Infrastructure.Settings;

namespace DSTVER.Infrastructure.Branding
{
    public static class BrandIconProvider
    {
        private static readonly Dictionary<string, Bitmap> RibbonIconCache =
            new(StringComparer.OrdinalIgnoreCase);
        private static Icon? appIcon;

        public static Image? GetRibbonIcon(string iconId, ThemePalette palette)
        {
            if (string.IsNullOrWhiteSpace(iconId))
            {
                return null;
            }

            string themeFolder = palette.Mode == ThemeMode.Dark ? "dark" : "light";
            string cacheKey = $"{themeFolder}:{iconId}";
            if (RibbonIconCache.TryGetValue(cacheKey, out Bitmap? cached))
            {
                return cached;
            }

            string path = Path.Combine(
                AppContext.BaseDirectory,
                "Resources",
                "BrandIcons",
                themeFolder,
                $"{iconId}.png");
            if (!File.Exists(path))
            {
                return null;
            }

            using FileStream stream = File.OpenRead(path);
            using Image source = Image.FromStream(stream);
            var bitmap = new Bitmap(source);
            RibbonIconCache[cacheKey] = bitmap;
            return bitmap;
        }

        public static void ApplyWindowIcon(Form form)
        {
            ArgumentNullException.ThrowIfNull(form);

            appIcon ??= ExtractExecutableIcon();
            if (appIcon == null)
            {
                return;
            }

            form.Icon = (Icon)appIcon.Clone();
        }

        private static Icon? ExtractExecutableIcon()
        {
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                return null;
            }
        }
    }
}
