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
            "Use STEP when the recipient expects",
            "Requests certified STL export",
            "STEP remains disabled in normal builds",
            "STEP is also disabled in normal builds",
            "do not treat the preview as completed manufacturing geometry or export it"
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
        Assert.Contains("Current audit state: certified manufacturing export is blocked", exporting, StringComparison.Ordinal);
        Assert.Contains("PROCESSED &middot; APPROXIMATE is a completed result", exporting, StringComparison.Ordinal);
        Assert.Contains("Reprocessing unchanged source is not an upgrade", exporting, StringComparison.Ordinal);
        Assert.Contains("Preview STL", exporting, StringComparison.Ordinal);
        Assert.Contains("millimetres assumed", exporting, StringComparison.Ordinal);
        Assert.Contains("display line overlays and unapplied operations are excluded", exporting, StringComparison.Ordinal);
        Assert.Contains("Experimental Wire STEP", exporting, StringComparison.Ordinal);
        Assert.Contains("triangle-wire only", exporting, StringComparison.Ordinal);
        Assert.Contains("NOT FOR MANUFACTURING", exporting, StringComparison.Ordinal);
        Assert.Contains("usable processed preview geometry", exporting, StringComparison.Ordinal);
        Assert.DoesNotContain("Production STEP is available", exporting, StringComparison.OrdinalIgnoreCase);

        string gettingStarted = File.ReadAllText(Path.Combine(HelpDirectory, "getting-started.html"));
        Assert.Contains("PROCESSED &middot; APPROXIMATE", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Reference export versus certified export", gettingStarted, StringComparison.Ordinal);

        string commands = File.ReadAllText(Path.Combine(HelpDirectory, "commands-and-shortcuts.html"));
        Assert.Contains("Preview STL", commands, StringComparison.Ordinal);
        Assert.Contains("Experimental Wire STEP", commands, StringComparison.Ordinal);
        Assert.Contains("triangle-wire only", commands, StringComparison.Ordinal);

        string troubleshooting = File.ReadAllText(Path.Combine(HelpDirectory, "troubleshooting.html"));
        Assert.Contains("Processing completed with a usable preview", troubleshooting, StringComparison.Ordinal);
        Assert.Contains("does not upgrade the document", troubleshooting, StringComparison.Ordinal);

        string support = File.ReadAllText(Path.Combine(HelpDirectory, "dstv-content-support.html"));
        Assert.Contains("id=\"dstver-capability-matrix\"", support, StringComparison.Ordinal);
        Assert.Contains("UNSUPPORTED</strong> is reserved for documents without usable geometry", support, StringComparison.Ordinal);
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
