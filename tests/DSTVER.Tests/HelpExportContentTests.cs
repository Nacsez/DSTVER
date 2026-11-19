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
            "A later analytic representation",
            "STEP remains disabled in normal builds",
            "STEP is also disabled in normal builds",
            "do not treat the preview as completed manufacturing geometry or export it",
            "NOT FOR MANUFACTURING",
            "VERIFY BEFORE MANUFACTURING"
        ];

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string content = File.ReadAllText(path);
            Assert.DoesNotContain("approximat", content, StringComparison.OrdinalIgnoreCase);
            foreach (string claim in forbiddenClaims)
            {
                Assert.DoesNotContain(claim, content, StringComparison.OrdinalIgnoreCase);
            }
        }

        string exporting = File.ReadAllText(Path.Combine(HelpDirectory, "exporting.html"));
        Assert.Contains("Public-beta exchange model", exporting, StringComparison.Ordinal);
        Assert.Contains("PROCESSED is a completed result", exporting, StringComparison.Ordinal);
        Assert.Contains("Reprocessing unchanged source should produce the same shape", exporting, StringComparison.Ordinal);
        Assert.Contains("Validated STL (Beta)", exporting, StringComparison.Ordinal);
        Assert.Contains("millimetres assumed", exporting, StringComparison.Ordinal);
        Assert.Contains("display line overlays and unapplied operations are excluded", exporting, StringComparison.Ordinal);
        Assert.Contains("Faceted STEP (Beta)", exporting, StringComparison.Ordinal);
        Assert.Contains("FACETED_BREP", exporting, StringComparison.Ordinal);
        Assert.Contains("CLOSED_SHELL", exporting, StringComparison.Ordinal);
        Assert.Contains("one connected component", exporting, StringComparison.Ordinal);
        Assert.Contains("faceted display models for review and visualization", exporting, StringComparison.Ordinal);
        Assert.Contains("closed-manifold exchange gate", exporting, StringComparison.Ordinal);
        Assert.Contains("20% in a slicer should preserve", exporting, StringComparison.Ordinal);
        Assert.Contains("Faceted versus analytic STEP", exporting, StringComparison.Ordinal);
        Assert.Contains("PNG, JPEG, or BMP", exporting, StringComparison.Ordinal);
        Assert.Contains("true dropdown", exporting, StringComparison.Ordinal);
        Assert.Contains("current viewport dimensions", exporting, StringComparison.Ordinal);
        Assert.Contains("{FILENAME}", exporting, StringComparison.Ordinal);
        Assert.Contains("{DATE}", exporting, StringComparison.Ordinal);
        Assert.Contains("{TIME}", exporting, StringComparison.Ordinal);
        Assert.Contains("{ORDER}", exporting, StringComparison.Ordinal);
        Assert.Contains("{PROFILE}", exporting, StringComparison.Ordinal);
        Assert.Contains("{TEXT_4}", exporting, StringComparison.Ordinal);
        Assert.Contains("blank header value becomes", exporting, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("validated-beta.stl", exporting, StringComparison.Ordinal);
        Assert.Contains("faceted-beta", exporting, StringComparison.Ordinal);

        string gettingStarted = File.ReadAllText(Path.Combine(HelpDirectory, "getting-started.html"));
        Assert.Contains("DISPLAY ISSUE", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("PROCESSED", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Display and visualization exports", gettingStarted, StringComparison.Ordinal);

        string commands = File.ReadAllText(Path.Combine(HelpDirectory, "commands-and-shortcuts.html"));
        Assert.Contains("Validated STL (Beta)", commands, StringComparison.Ordinal);
        Assert.Contains("Faceted STEP (Beta)", commands, StringComparison.Ordinal);
        Assert.Contains("shading-capable polygonal B-rep", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("triangle-wire only", commands, StringComparison.Ordinal);
        Assert.Contains("while preserving the camera", commands, StringComparison.Ordinal);
        Assert.Contains("controls contour and feature highlights only", commands, StringComparison.Ordinal);
        Assert.Contains("independent from all four surface modes", commands, StringComparison.Ordinal);
        Assert.Contains("default file type and editable safe naming mask", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("default size and safe naming preset", commands, StringComparison.Ordinal);
        Assert.DoesNotContain("Compact Bar", commands, StringComparison.Ordinal);

        string settings = File.ReadAllText(Path.Combine(HelpDirectory, "settings-and-workspace.html"));
        Assert.Contains("representative presets include", settings, StringComparison.Ordinal);
        Assert.Contains("Additional presets use individual NC1 header fields", settings, StringComparison.Ordinal);
        Assert.Contains("same complete set of model-name presets", settings, StringComparison.Ordinal);
        Assert.Contains("CompanyName_{FILENAME}_{DATE}", settings, StringComparison.Ordinal);
        Assert.Contains("click in the field and type your own", settings, StringComparison.Ordinal);
        Assert.Contains("A mask or a manual edit in the Save dialog cannot remove", settings, StringComparison.Ordinal);
        Assert.Contains("asks before replacing it", settings, StringComparison.Ordinal);

        Assert.Contains("including after a manual Save-dialog edit", exporting, StringComparison.Ordinal);
        Assert.Contains("after expanding the mask or applying a manual Save-dialog edit", exporting, StringComparison.Ordinal);
        Assert.Contains("asks before replacing it", exporting, StringComparison.Ordinal);

        string troubleshooting = File.ReadAllText(Path.Combine(HelpDirectory, "troubleshooting.html"));
        Assert.Contains("A row has a green processed square", troubleshooting, StringComparison.Ordinal);
        Assert.Contains("A row has an orange warning triangle", troubleshooting, StringComparison.Ordinal);
        Assert.Contains("View Blockers", troubleshooting, StringComparison.Ordinal);
        Assert.Contains("Processing completed with usable display geometry", troubleshooting, StringComparison.Ordinal);

        string support = File.ReadAllText(Path.Combine(HelpDirectory, "dstv-content-support.html"));
        Assert.Contains("id=\"dstver-capability-matrix\"", support, StringComparison.Ordinal);
        Assert.Contains("the UI reports <strong>PROCESSED</strong>", support, StringComparison.Ordinal);

        string viewer = File.ReadAllText(Path.Combine(HelpDirectory, "viewer-and-inspector.html"));
        Assert.Contains("checked <strong>Overlays</strong> command", viewer, StringComparison.Ordinal);
        Assert.Contains("It never changes the selected surface render mode", viewer, StringComparison.Ordinal);
        Assert.Contains("Geometry and text markings remain available", viewer, StringComparison.Ordinal);
        Assert.Contains("Translucent Blue", viewer, StringComparison.Ordinal);
        Assert.Contains("Light Grey", viewer, StringComparison.Ordinal);
        Assert.Contains("Colored Faces", viewer, StringComparison.Ordinal);
        Assert.Contains("Metal Material", viewer, StringComparison.Ordinal);
        Assert.Contains("without discarding the current displayed document", viewer, StringComparison.Ordinal);
        Assert.Contains("review angle, or zoom", viewer, StringComparison.Ordinal);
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
