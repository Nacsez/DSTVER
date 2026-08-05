using System.Text.RegularExpressions;

namespace DSTVER.Tests;

/// <summary>
/// Locks the offline Help experience to the article/tree knowledge-base shell
/// restored from the pre-integration checkpoint. These tests intentionally
/// inspect shipped assets because the embedded browser loads them at runtime.
/// </summary>
public sealed class HelpKnowledgeBaseShellTests
{
    private static readonly string HelpDirectory = Path.Combine(
        TestPaths.RepoRoot,
        "Resources",
        "Help");

    [Fact]
    public void InstalledPages_UseTreeNavigationAndArticlePresentation()
    {
        string[] forbiddenDashboardClasses =
        [
            "class=\"kb-card",
            "class=\"kb-stat",
            "class=\"kb-panel",
            "class=\"kb-note\""
        ];

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string content = File.ReadAllText(path);
            Assert.Contains("href=\"kb.css\"", content, StringComparison.Ordinal);
            Assert.Contains("class=\"kb-sidebar\"", content, StringComparison.Ordinal);
            Assert.Contains("role=\"navigation\"", content, StringComparison.Ordinal);
            Assert.Contains("class=\"kb-nav-title\"", content, StringComparison.Ordinal);
            Assert.Contains("class=\"kb-search\"", content, StringComparison.Ordinal);
            Assert.Contains("class=\"kb-tree\"", content, StringComparison.Ordinal);
            Assert.Contains("class=\"kb-content\"", content, StringComparison.Ordinal);
            Assert.Single(
                Regex.Matches(
                        content,
                        "aria-current=\"page\"",
                        RegexOptions.CultureInvariant)
                    .Cast<Match>());

            foreach (string forbiddenClass in forbiddenDashboardClasses)
            {
                Assert.DoesNotContain(forbiddenClass, content, StringComparison.Ordinal);
            }
        }

        string css = File.ReadAllText(Path.Combine(HelpDirectory, "kb.css"));
        Assert.Contains("position: fixed;", css, StringComparison.Ordinal);
        Assert.Contains(".kb-article-list", css, StringComparison.Ordinal);
        Assert.Contains(".kb-facts", css, StringComparison.Ordinal);
        Assert.Contains(".kb-search-input", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-card", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-stat", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-panel", css, StringComparison.Ordinal);
    }

    [Fact]
    public void LiveThemeCallback_ReappliesTheLoadedArticlePalette()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "HelpForm.cs"));
        int applyThemeStart = source.IndexOf(
            "private void ApplyTheme()",
            StringComparison.Ordinal);
        int loadContentStart = source.IndexOf(
            "private void LoadHelpContent()",
            StringComparison.Ordinal);

        Assert.True(applyThemeStart >= 0);
        Assert.True(loadContentStart > applyThemeStart);
        string applyThemeBody = source[applyThemeStart..loadContentStart];
        Assert.Contains("ApplyDocumentTheme();", applyThemeBody, StringComparison.Ordinal);
    }

    [Fact]
    public void LocalHelpLinksFormsAndScripts_ResolveInsideBundledDirectory()
    {
        var localTargetPattern = new Regex(
            "(?:href|src|action)=\"(?<target>[^\"]+)\"",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        string helpRoot = Path.GetFullPath(HelpDirectory) + Path.DirectorySeparatorChar;

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string content = File.ReadAllText(path);
            foreach (Match match in localTargetPattern.Matches(content))
            {
                string target = match.Groups["target"].Value;
                if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith('#'))
                {
                    continue;
                }

                string relativeTarget = target.Split(['#', '?'], 2)[0];
                string resolved = Path.GetFullPath(Path.Combine(HelpDirectory, relativeTarget));
                Assert.StartsWith(helpRoot, resolved, StringComparison.OrdinalIgnoreCase);
                Assert.True(
                    File.Exists(resolved),
                    $"Broken bundled Help target '{target}' in '{Path.GetFileName(path)}'.");
            }
        }
    }

    [Fact]
    public void OfflineSearchIndex_CoversEveryArticleExactlyOnce()
    {
        string searchPage = File.ReadAllText(Path.Combine(HelpDirectory, "search.html"));
        string searchScript = File.ReadAllText(Path.Combine(HelpDirectory, "kb-search.js"));
        Assert.Contains("src=\"kb-search.js\"", searchPage, StringComparison.Ordinal);
        Assert.Contains("Fully Offline", searchPage, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", searchScript, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", searchScript, StringComparison.OrdinalIgnoreCase);

        string[] indexedFiles = Regex.Matches(
                searchScript,
                "href:\\s*\"(?<target>[^\"]+\\.html)\"",
                RegexOptions.CultureInvariant)
            .Cast<Match>()
            .Select(match => match.Groups["target"].Value)
            .ToArray();

        string[] articleFiles = Directory
            .EnumerateFiles(HelpDirectory, "*.html")
            .Select(Path.GetFileName)
            .Where(fileName =>
                fileName is not null &&
                !string.Equals(fileName, "search.html", StringComparison.OrdinalIgnoreCase))
            .Select(fileName => fileName!)
            .ToArray();

        Assert.Equal(articleFiles.Length, indexedFiles.Length);
        Assert.Equal(
            articleFiles.OrderBy(value => value, StringComparer.Ordinal),
            indexedFiles.OrderBy(value => value, StringComparer.Ordinal));
        Assert.Equal(indexedFiles.Length, indexedFiles.Distinct(StringComparer.Ordinal).Count());
        foreach (string fileName in indexedFiles)
        {
            Assert.True(File.Exists(Path.Combine(HelpDirectory, fileName)));
        }
    }

    [Theory]
    [InlineData("icon size")]
    [InlineData("blue background")]
    [InlineData("processing error")]
    [InlineData("wireframe")]
    [InlineData("directional arrows")]
    [InlineData("orientation widget")]
    [InlineData("face indicator")]
    [InlineData("export folder")]
    [InlineData("remove from workspace")]
    [InlineData("best fit")]
    public void OfflineSearchIndex_AdvertisedAndCommonQueriesMatchAnArticle(string query)
    {
        string searchScript = File.ReadAllText(Path.Combine(HelpDirectory, "kb-search.js"));
        string[] queryWords = query.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Match[] articles = Regex.Matches(
                searchScript,
                "title:\\s*\"(?<title>[^\"]+)\"[\\s\\S]*?" +
                "summary:\\s*\"(?<summary>[^\"]+)\"[\\s\\S]*?" +
                "keywords:\\s*\"(?<keywords>[^\"]+)\"",
                RegexOptions.CultureInvariant)
            .Cast<Match>()
            .ToArray();

        Assert.NotEmpty(articles);
        Assert.Contains(
            articles,
            article =>
            {
                string haystack = string.Join(
                    " ",
                    article.Groups["title"].Value,
                    article.Groups["summary"].Value,
                    article.Groups["keywords"].Value);
                return queryWords.All(word =>
                    haystack.Contains(word, StringComparison.OrdinalIgnoreCase));
            });
    }

    [Fact]
    public void CurrentSettingsAndProcessingGuidance_RemainsDocumented()
    {
        string settings = File.ReadAllText(Path.Combine(HelpDirectory, "settings-and-workspace.html"));
        foreach (string value in new[]
                 {
                     "System", "Light", "Dark", "Black", "White", "Light Gray", "Dark Gray",
                     "Light Blue", "Dark Blue", "None", "Small", "Large"
                 })
        {
            Assert.Contains(value, settings, StringComparison.Ordinal);
        }

        Assert.Contains("Pre-render all imported parts", settings, StringComparison.Ordinal);
        Assert.Contains("without driving the tree selection", settings, StringComparison.Ordinal);
        Assert.Contains("completed/total progress", settings, StringComparison.Ordinal);

        string gettingStarted = File.ReadAllText(Path.Combine(HelpDirectory, "getting-started.html"));
        foreach (string state in new[]
                 {
                     "NOT PROCESSED", "PROCESSING", "PROCESSED", "PROCESSING ERROR"
                 })
        {
            Assert.Contains(
                $"<strong>{state}</strong>",
                gettingStarted,
                StringComparison.Ordinal);
        }
        Assert.Contains("batch never changes your selection", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Remove from workspace", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("does not modify files on disk", gettingStarted, StringComparison.Ordinal);

        Assert.Contains("Directional Arrows", settings, StringComparison.Ordinal);
        Assert.Contains("Classic", settings, StringComparison.Ordinal);
        Assert.Contains("STL Export Path", settings, StringComparison.Ordinal);
        Assert.Contains("STEP Export Path", settings, StringComparison.Ordinal);

        string viewer = File.ReadAllText(Path.Combine(HelpDirectory, "viewer-and-inspector.html"));
        Assert.Contains("Classic orientation cube", viewer, StringComparison.Ordinal);
        Assert.Contains("optional face indicator", viewer, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Right-click without dragging", viewer, StringComparison.Ordinal);

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            Assert.DoesNotContain(
                "approx",
                File.ReadAllText(path),
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
