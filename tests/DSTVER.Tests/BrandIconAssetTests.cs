using System.Drawing;
using System.Drawing.Imaging;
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
            Assert.Equal(32, Image.GetPixelFormatSize(image.PixelFormat));
            string normalized = relativePath.Replace('\\', '/');
            Size expectedSize = normalized.StartsWith("preview/app-preview", StringComparison.Ordinal)
                ? new Size(256, 256)
                : normalized.StartsWith("preview/toolbar-preview", StringComparison.Ordinal)
                    ? new Size(798, 606)
                    : new Size(64, 64);
            Assert.Equal(expectedSize, image.Size);
            if (normalized.StartsWith("preview/", StringComparison.Ordinal))
            {
                using var preview = new Bitmap(pngPath);
                AssertFullyOpaque(preview, normalized);
            }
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

    [Fact]
    public void RuntimePngPairs_RetainMatchingAlphaGeometryAndSourceSafetyEdge()
    {
        string iconRoot = Path.Combine(TestPaths.RepoRoot, "Resources", "BrandIcons");
        string lightRoot = Path.Combine(iconRoot, "light");
        string darkRoot = Path.Combine(iconRoot, "dark");
        string[] lightPaths = Directory.GetFiles(lightRoot, "*.png", SearchOption.TopDirectoryOnly);

        Assert.Equal(14, lightPaths.Length);
        foreach (string lightPath in lightPaths)
        {
            string darkPath = Path.Combine(darkRoot, Path.GetFileName(lightPath));
            Assert.True(File.Exists(darkPath), $"Missing dark counterpart for {Path.GetFileName(lightPath)}.");

            using var light = new Bitmap(lightPath);
            using var dark = new Bitmap(darkPath);
            Assert.Equal(new Size(64, 64), light.Size);
            Assert.Equal(light.Size, dark.Size);
            Assert.Equal(PixelFormat.Format32bppArgb, light.PixelFormat);
            Assert.Equal(PixelFormat.Format32bppArgb, dark.PixelFormat);

            Rectangle lightBounds = FindVisibleBounds(light);
            Rectangle darkBounds = FindVisibleBounds(dark);
            Assert.False(lightBounds.IsEmpty);
            Assert.Equal(lightBounds, darkBounds);
            Assert.True(lightBounds.Left >= 6, $"{Path.GetFileName(lightPath)} crosses the left safety edge.");
            Assert.True(lightBounds.Top >= 6, $"{Path.GetFileName(lightPath)} crosses the top safety edge.");
            Assert.True(light.Width - lightBounds.Right >= 6, $"{Path.GetFileName(lightPath)} crosses the right safety edge.");
            Assert.True(light.Height - lightBounds.Bottom >= 6, $"{Path.GetFileName(lightPath)} crosses the bottom safety edge.");

            for (int y = 0; y < light.Height; y++)
            {
                for (int x = 0; x < light.Width; x++)
                {
                    Assert.Equal(
                        light.GetPixel(x, y).A > 0,
                        dark.GetPixel(x, y).A > 0);
                }
            }
        }
    }

    [Fact]
    public void ApplicationIcon_ContainsRequiredThirtyTwoBitWindowsFrames()
    {
        string path = Path.Combine(TestPaths.RepoRoot, "Resources", "AppIcon.ico");
        using FileStream stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);

        Assert.Equal((ushort)0, reader.ReadUInt16());
        Assert.Equal((ushort)1, reader.ReadUInt16());
        ushort imageCount = reader.ReadUInt16();
        Assert.Equal((ushort)8, imageCount);

        var frames = new List<(int Width, int Height, ushort BitsPerPixel)>();
        for (int index = 0; index < imageCount; index++)
        {
            int widthByte = reader.ReadByte();
            int heightByte = reader.ReadByte();
            _ = reader.ReadByte();
            _ = reader.ReadByte();
            ushort planes = reader.ReadUInt16();
            ushort bitsPerPixel = reader.ReadUInt16();
            uint payloadSize = reader.ReadUInt32();
            uint payloadOffset = reader.ReadUInt32();

            int width = widthByte == 0 ? 256 : widthByte;
            int height = heightByte == 0 ? 256 : heightByte;
            Assert.Equal((ushort)1, planes);
            Assert.Equal((ushort)32, bitsPerPixel);
            Assert.True(payloadSize > 0);
            Assert.True((ulong)payloadOffset + payloadSize <= (ulong)stream.Length);
            frames.Add((width, height, bitsPerPixel));
        }

        Assert.Equal(
            new[] { 16, 20, 24, 32, 48, 64, 128, 256 },
            frames.Select(frame => frame.Width).OrderBy(size => size).ToArray());
        Assert.All(frames, frame => Assert.Equal(frame.Width, frame.Height));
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

    private static void AssertFullyOpaque(Bitmap bitmap, string relativePath)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Assert.True(
                    bitmap.GetPixel(x, y).A == byte.MaxValue,
                    $"Preview '{relativePath}' contains transparency at ({x}, {y}).");
            }
        }
    }
}
