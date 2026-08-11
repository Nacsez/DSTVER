using System.Drawing;
using System.Security.Cryptography;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

public sealed class BrandIconAssetTests
{
    [Fact]
    public void PreferredPngSet_MatchesReviewedManifestAndDimensions()
    {
        string iconRoot = Path.Combine(TestPaths.RepoRoot, "Resources", "BrandIcons");
        string manifestPath = Path.Combine(iconRoot, "ASSET_MANIFEST.sha256");
        Dictionary<string, string> manifest = File.ReadAllLines(manifestPath)
            .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith('#'))
            .Select(line => line.Split(" *", 2, StringSplitOptions.None))
            .ToDictionary(
                fields => fields[1].Replace('/', Path.DirectorySeparatorChar),
                fields => fields[0],
                StringComparer.OrdinalIgnoreCase);
        string[] pngFiles = Directory.GetFiles(iconRoot, "*.png", SearchOption.AllDirectories);

        Assert.Equal(32, manifest.Count);
        Assert.Equal(manifest.Count, pngFiles.Length);

        foreach (string pngPath in pngFiles)
        {
            string relativePath = Path.GetRelativePath(iconRoot, pngPath);
            Assert.True(manifest.TryGetValue(relativePath, out string? expectedHash));
            string actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pngPath)))
                .ToLowerInvariant();
            Assert.Equal(expectedHash, actualHash);

            using Image image = Image.FromFile(pngPath);
            string normalized = relativePath.Replace('\\', '/');
            Size expectedSize = normalized.StartsWith("preview/app-preview", StringComparison.Ordinal)
                ? new Size(256, 256)
                : normalized.StartsWith("preview/toolbar-preview", StringComparison.Ordinal)
                    ? new Size(798, 606)
                    : new Size(64, 64);
            Assert.Equal(expectedSize, image.Size);
        }
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void RuntimeProvider_NormalizesTransparentMarginsWithoutChangingSourcePngs(string mode)
    {
        string iconRoot = Path.Combine(TestPaths.RepoRoot, "Resources", "BrandIcons");
        ThemePalette palette = ThemeManager.GetContext(new AppSettings { ThemeMode = mode }).Palette;
        string[] iconIds = Directory.GetFiles(
                Path.Combine(iconRoot, mode.ToLowerInvariant()),
                "*.png",
                SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetFileNameWithoutExtension(path)!)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(14, iconIds.Length);
        foreach (string iconId in iconIds)
        {
            Bitmap bitmap = Assert.IsType<Bitmap>(BrandIconProvider.GetCommandIcon(iconId, palette));
            Rectangle visibleBounds = FindVisibleBounds(bitmap);
            Assert.False(visibleBounds.IsEmpty);
            Assert.Equal(bitmap.Width, bitmap.Height);
            Assert.Equal(bitmap.Width, Math.Max(visibleBounds.Width, visibleBounds.Height));
        }
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void RuntimeProvider_LoadsThemeSafeMirroredPanelArrowPngs(string mode)
    {
        ThemePalette palette = ThemeManager.GetContext(new AppSettings { ThemeMode = mode }).Palette;
        Bitmap left = Assert.IsType<Bitmap>(
            BrandIconProvider.GetCommandIcon("toggle-left-workspace-pane", palette));
        Bitmap right = Assert.IsType<Bitmap>(
            BrandIconProvider.GetCommandIcon("toggle-right-inspector-pane", palette));

        Assert.Equal(left.Size, right.Size);
        Assert.Equal(left.Width, left.Height);
        Assert.NotSame(left, right);
        Assert.Same(
            left,
            BrandIconProvider.GetCommandIcon("toggle-left-workspace-pane", palette));
        Assert.False(FindVisibleBounds(left).IsEmpty);
        Assert.False(FindVisibleBounds(right).IsEmpty);

        for (int y = 0; y < left.Height; y++)
        {
            for (int x = 0; x < left.Width; x++)
            {
                Assert.Equal(left.GetPixel(x, y), right.GetPixel(right.Width - 1 - x, y));
            }
        }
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
}
