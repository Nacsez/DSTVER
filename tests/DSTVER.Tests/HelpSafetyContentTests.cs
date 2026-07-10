using System.Text.RegularExpressions;

namespace DSTVER.Tests;

public sealed class HelpSafetyContentTests
{
    private static readonly string HelpDirectory = Path.Combine(
        TestPaths.RepoRoot,
        "Resources",
        "Help");

    [Fact]
    public void HelpPages_DoNotAdvertiseRemovedLegacyGeometryExports()
    {
        string[] forbiddenClaims =
        [
            "Exports the active part to ASCII STL",
            "Exports the active part to STEP AP203",
            "Export a triangulated review mesh to STL or STEP",
            "writes a tessellated shell",
            "Use STEP when the recipient expects"
        ];

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string content = File.ReadAllText(path);
            foreach (string claim in forbiddenClaims)
            {
                Assert.DoesNotContain(claim, content, StringComparison.OrdinalIgnoreCase);
            }
        }

        string exporting = File.ReadAllText(Path.Combine(HelpDirectory, "exporting.html"));
        Assert.Contains("Current audit state: geometry export is blocked", exporting, StringComparison.Ordinal);
        Assert.Contains("STEP</strong> is disabled in normal builds", exporting, StringComparison.Ordinal);

        string support = File.ReadAllText(Path.Combine(HelpDirectory, "dstv-content-support.html"));
        Assert.Contains("id=\"dstver-capability-matrix\"", support, StringComparison.Ordinal);
    }

    [Fact]
    public void LocalHelpLinks_ResolveWithinBundledHelpDirectory()
    {
        var hrefPattern = new Regex(
            "href=\\\"(?<target>[^\\\"]+)\\\"",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string content = File.ReadAllText(path);
            foreach (Match match in hrefPattern.Matches(content))
            {
                string target = match.Groups["target"].Value;
                if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith('#'))
                {
                    continue;
                }

                string relativeTarget = target.Split('#', 2)[0];
                string resolved = Path.GetFullPath(Path.Combine(HelpDirectory, relativeTarget));
                Assert.StartsWith(
                    Path.GetFullPath(HelpDirectory) + Path.DirectorySeparatorChar,
                    resolved,
                    StringComparison.OrdinalIgnoreCase);
                Assert.True(File.Exists(resolved), $"Broken help link '{target}' in '{Path.GetFileName(path)}'.");
            }
        }
    }
}
