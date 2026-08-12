using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Infrastructure.Branding
{
    public static class BrandIconProvider
    {
        private static readonly Dictionary<string, Bitmap> CommandIconCache =
            new(StringComparer.OrdinalIgnoreCase);
        private static readonly IReadOnlyDictionary<string, string> CommandIconAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Reprocessing refreshes the selected document and therefore uses the reviewed
                // reset/refresh artwork until a dedicated project-owned PNG pair is approved.
                ["reload-reprocess"] = "reset-view",
                // Face navigation uses the reviewed cube artwork. Its dropdown supplies the
                // directional meaning, so a second near-duplicate asset is not introduced.
                ["view-faces"] = "cycle-render-mode"
            };
        private static readonly object CommandIconCacheLock = new();
        private static Icon? appIcon;

        public static Image? GetCommandIcon(string iconId, ThemePalette palette)
        {
            if (string.IsNullOrWhiteSpace(iconId))
            {
                return null;
            }

            string resolvedIconId = CommandIconAliases.TryGetValue(iconId, out string? alias)
                ? alias
                : iconId;
            string themeFolder = palette.Mode == ThemeMode.Dark ? "dark" : "light";
            string cacheKey = $"{themeFolder}:{resolvedIconId}";
            lock (CommandIconCacheLock)
            {
                if (CommandIconCache.TryGetValue(cacheKey, out Bitmap? cached))
                {
                    return cached;
                }

                string path = Path.Combine(
                    AppContext.BaseDirectory,
                    "Resources",
                    "BrandIcons",
                    themeFolder,
                    $"{resolvedIconId}.png");
                if (!File.Exists(path))
                {
                    return null;
                }

                using FileStream stream = File.OpenRead(path);
                using Image source = Image.FromStream(stream);
                Bitmap bitmap = NormalizeTransparentCanvas(source);
                CommandIconCache[cacheKey] = bitmap;
                return bitmap;
            }
        }

        public static bool ApplyCommandIcon(
            AntdUI.Button button,
            string iconId,
            ThemePalette palette,
            IconDisplayMode mode,
            int textHeight)
        {
            ArgumentNullException.ThrowIfNull(button);

            button.IconSvg = null;
            button.IconHoverSvg = null;
            button.ToggleIconSvg = null;
            button.ToggleIconHoverSvg = null;
            button.Icon = null;
            button.IconHover = null;
            button.ToggleIcon = null;
            button.ToggleIconHover = null;
            button.IconSize = Size.Empty;

            int pixelSize = IconDisplaySettings.CalculatePixelSize(mode, textHeight);
            if (pixelSize == 0)
            {
                return false;
            }

            Image? icon = GetCommandIcon(iconId, palette);
            if (icon is null)
            {
                return false;
            }

            button.Icon = icon;
            // AntdUI renders normal, hover, and toggled buttons from independent image slots.
            // Bind the same approved PNG to every slot so interaction state changes styling but
            // never remove or substitute the command symbol.
            button.IconHover = icon;
            button.ToggleIcon = icon;
            button.ToggleIconHover = icon;
            button.IconHoverAnimation = 0;
            button.IconToggleAnimation = 0;
            button.IconSize = new Size(pixelSize, pixelSize);
            return true;
        }

        private static Bitmap NormalizeTransparentCanvas(Image source)
        {
            using var sourceBitmap = new Bitmap(source);
            Rectangle visibleBounds = FindVisibleBounds(sourceBitmap);
            if (visibleBounds.IsEmpty)
            {
                return new Bitmap(sourceBitmap);
            }

            int sideLength = Math.Max(visibleBounds.Width, visibleBounds.Height);
            var normalized = new Bitmap(sideLength, sideLength, PixelFormat.Format32bppArgb);
            int destinationX = (sideLength - visibleBounds.Width) / 2;
            int destinationY = (sideLength - visibleBounds.Height) / 2;
            using Graphics graphics = Graphics.FromImage(normalized);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.DrawImageUnscaled(
                sourceBitmap,
                destinationX - visibleBounds.X,
                destinationY - visibleBounds.Y);
            return normalized;
        }

        private static Rectangle FindVisibleBounds(Bitmap bitmap)
        {
            int left = bitmap.Width;
            int top = bitmap.Height;
            int right = -1;
            int bottom = -1;
            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    if (bitmap.GetPixel(x, y).A == 0)
                    {
                        continue;
                    }

                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }

            return right < left || bottom < top
                ? Rectangle.Empty
                : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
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
