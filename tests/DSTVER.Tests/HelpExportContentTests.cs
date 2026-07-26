using System.Text.RegularExpressions;

namespace DSTVER.Tests;

/// <summary>Protects the public-beta export role, terminology, and help navigation.</summary>
public sealed class HelpExportContentTests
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
            "do not treat the preview as completed manufacturing geometry or export it",
            "NOT FOR MANUFACTURING",
            "VERIFY BEFORE MANUFACTURING"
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
        Assert.Contains("Public-beta exchange model", exporting, StringComparison.Ordinal);
        Assert.Contains("PROCESSED &middot; APPROXIMATE is a completed result", exporting, StringComparison.Ordinal);
        Assert.Contains("Reprocessing unchanged source should produce the same shape", exporting, StringComparison.Ordinal);
        Assert.Contains("Validated STL (Beta)", exporting, StringComparison.Ordinal);
        Assert.Contains("millimetres assumed", exporting, StringComparison.Ordinal);
        Assert.Contains("display line overlays and unapplied operations are excluded", exporting, StringComparison.Ordinal);
        Assert.Contains("Faceted STEP (Beta)", exporting, StringComparison.Ordinal);
        Assert.Contains("FACETED_BREP", exporting, StringComparison.Ordinal);
        Assert.Contains("CLOSED_SHELL", exporting, StringComparison.Ordinal);
        Assert.Contains("one connected component", exporting, StringComparison.Ordinal);
        Assert.Contains("REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION", exporting, StringComparison.Ordinal);
        Assert.Contains("DISPLAY_MODEL_APPROX_UNITS_MM", exporting, StringComparison.Ordinal);
        Assert.Contains("closed-manifold exchange gate", exporting, StringComparison.Ordinal);
        Assert.Contains("20% in a slicer should preserve", exporting, StringComparison.Ordinal);
        Assert.Contains("Faceted versus analytic STEP", exporting, StringComparison.Ordinal);

        string gettingStarted = File.ReadAllText(Path.Combine(HelpDirectory, "getting-started.html"));
        Assert.Contains("PROCESSED &middot; APPROXIMATE", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Display and visualization exports", gettingStarted, StringComparison.Ordinal);

        string commands = File.ReadAllText(Path.Combine(HelpDirectory, "commands-and-shortcuts.html"));
        Assert.Contains("Validated STL (Beta)", commands, StringComparison.Ordinal);
        Assert.Contains("Faceted STEP (Beta)", commands, StringComparison.Ordinal);
        Assert.Contains("shading-capable polygonal B-rep", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("triangle-wire only", commands, StringComparison.Ordinal);
        Assert.Contains("while preserving the camera", commands, StringComparison.Ordinal);
        Assert.Contains("only X-ray/overlay control", commands, StringComparison.Ordinal);

        string troubleshooting = File.ReadAllText(Path.Combine(HelpDirectory, "troubleshooting.html"));
        Assert.Contains("Processing completed with usable display geometry", troubleshooting, StringComparison.Ordinal);
        Assert.Contains("source operation remains approximate or overlay-only", troubleshooting, StringComparison.Ordinal);
        Assert.Contains("preserves rather than changes the document status", troubleshooting, StringComparison.Ordinal);

        string support = File.ReadAllText(Path.Combine(HelpDirectory, "dstv-content-support.html"));
        Assert.Contains("id=\"dstver-capability-matrix\"", support, StringComparison.Ordinal);
        Assert.Contains("UNSUPPORTED</strong> is reserved for documents without usable geometry", support, StringComparison.Ordinal);

        string viewer = File.ReadAllText(Path.Combine(HelpDirectory, "viewer-and-inspector.html"));
        Assert.DoesNotContain("visible <strong>X-Ray</strong> command", viewer, StringComparison.Ordinal);
        Assert.Contains("checked <strong>Overlays</strong> command", viewer, StringComparison.Ordinal);
        Assert.Contains("without discarding the current review angle and zoom", viewer, StringComparison.Ordinal);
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
