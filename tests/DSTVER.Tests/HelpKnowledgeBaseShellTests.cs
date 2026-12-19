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
        Assert.Contains(".kb-page-nav", css, StringComparison.Ordinal);
        Assert.Contains(".kb-skip-link", css, StringComparison.Ordinal);
        Assert.Contains(".kb-search-input", css, StringComparison.Ordinal);
        Assert.Contains("@media (forced-colors: active)", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-card", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-stat", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-panel", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-facts", css, StringComparison.Ordinal);
        Assert.DoesNotContain(".kb-chip", css, StringComparison.Ordinal);
    }

    [Fact]
    public void InstalledPages_ExposeConsistentAccessibleArticleStructure()
    {
        string[] articleFiles = Directory
            .EnumerateFiles(HelpDirectory, "*.html")
            .Select(Path.GetFileName)
            .Where(fileName =>
                fileName is not null &&
                !string.Equals(fileName, "search.html", StringComparison.OrdinalIgnoreCase))
            .Select(fileName => fileName!)
            .OrderBy(fileName => fileName, StringComparer.Ordinal)
            .ToArray();

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string fileName = Path.GetFileName(path) ?? throw new InvalidOperationException(
                $"Help path has no file name: {path}");
            string content = File.ReadAllText(path);
            Assert.Contains("<html lang=\"en\">", content, StringComparison.Ordinal);
            Assert.Matches(
                "<a class=\"kb-skip-link\" href=\"#main-content\">[^<]+</a>",
                content);
            Assert.Single(Regex.Matches(
                content,
                "<main id=\"main-content\" class=\"kb-content\" tabindex=\"-1\">",
                RegexOptions.CultureInvariant));

            string[] ids = Regex.Matches(
                    content,
                    "\\bid=\"(?<id>[^\"]+)\"",
                    RegexOptions.CultureInvariant)
                .Cast<Match>()
                .Select(match => match.Groups["id"].Value)
                .ToArray();
            Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());

            Match currentPage = Assert.Single(Regex.Matches(
                    content,
                    "<a class=\"active\" aria-current=\"page\" href=\"(?<target>[^\"]+)\"",
                    RegexOptions.CultureInvariant)
                .Cast<Match>());
            Assert.Equal(fileName, currentPage.Groups["target"].Value);

            int treeStart = content.IndexOf("<ul class=\"kb-tree\">", StringComparison.Ordinal);
            int treeEnd = content.IndexOf("<div class=\"kb-sidebar-note\">", StringComparison.Ordinal);
            Assert.True(treeStart >= 0 && treeEnd > treeStart);
            string tree = content[treeStart..treeEnd];
            foreach (string articleFile in articleFiles)
            {
                Assert.Single(Regex.Matches(
                        tree,
                        $"href=\"{Regex.Escape(articleFile)}\"",
                        RegexOptions.CultureInvariant)
                    .Cast<Match>());
            }

            foreach (Match tableMatch in Regex.Matches(
                         content,
                         "<table\\b[\\s\\S]*?</table>",
                         RegexOptions.CultureInvariant | RegexOptions.IgnoreCase))
            {
                string table = tableMatch.Value;
                Assert.Contains("<caption>", table, StringComparison.OrdinalIgnoreCase);
                foreach (Match header in Regex.Matches(
                             table,
                             "<th\\b(?<attributes>[^>]*)>",
                             RegexOptions.CultureInvariant | RegexOptions.IgnoreCase))
                {
                    Assert.Contains(
                        "scope=\"",
                        header.Groups["attributes"].Value,
                        StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        string css = File.ReadAllText(Path.Combine(HelpDirectory, "kb.css"));
        Assert.Matches("h1\\s*\\{[\\s\\S]*?font-size:\\s*2em;", css);
        Assert.Matches("h2\\s*\\{[\\s\\S]*?font-size:\\s*1\\.45em;", css);
        Assert.Matches("h3\\s*\\{[\\s\\S]*?font-size:\\s*1\\.12em;", css);
        Assert.Matches("\\.kb-content\\s*\\{[\\s\\S]*?display:\\s*block;", css);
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

        Assert.Contains(".kb-table caption,", source, StringComparison.Ordinal);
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

                int fragmentIndex = target.IndexOf('#');
                if (fragmentIndex >= 0 && fragmentIndex < target.Length - 1)
                {
                    string fragment = Uri.UnescapeDataString(target[(fragmentIndex + 1)..].Split('?', 2)[0]);
                    string targetContent = File.ReadAllText(resolved);
                    Assert.Contains(
                        $"id=\"{fragment}\"",
                        targetContent,
                        StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void OfflineSearchIndex_CoversEveryArticleExactlyOnce()
    {
        string searchPage = File.ReadAllText(Path.Combine(HelpDirectory, "search.html"));
        string searchScript = File.ReadAllText(Path.Combine(HelpDirectory, "kb-search.js"));
        Assert.Contains("src=\"kb-search.js\"", searchPage, StringComparison.Ordinal);
        Assert.Contains("Search scope", searchPage, StringComparison.Ordinal);
        Assert.Contains("does not use a network connection", searchPage, StringComparison.Ordinal);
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
    [InlineData("remove part")]
    [InlineData("best fit")]
    [InlineData("open nc1")]
    [InlineData("rotate model")]
    [InlineData("delete part")]
    [InlineData("save image")]
    [InlineData("blank screen")]
    [InlineData("text backwards")]
    [InlineData("cannot export")]
    [InlineData("icons too big")]
    [InlineData("why is processing slow")]
    [InlineData("clear all confirmation")]
    [InlineData("jump to face")]
    [InlineData("orientation widget size")]
    [InlineData("screenshot file type")]
    [InlineData("header naming mask")]
    [InlineData("filename mask")]
    [InlineData("view blockers")]
    [InlineData("group select")]
    [InlineData("warning triangle")]
    [InlineData("batch export")]
    [InlineData("highlight a hole")]
    [InlineData("include highlighted feature in picture")]
    [InlineData("numbered plane")]
    [InlineData("frame feature")]
    public void OfflineSearchIndex_AdvertisedAndCommonQueriesMatchAnArticle(string query)
    {
        string searchScript = File.ReadAllText(Path.Combine(HelpDirectory, "kb-search.js"));
        HashSet<string> ignoredWords =
        [
            "a", "an", "and", "do", "for", "how", "i", "is", "my", "of", "the", "to",
            "what", "why"
        ];
        string[] queryWords = query.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(word => !ignoredWords.Contains(word))
            .ToArray();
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
        Assert.Contains("small information icon", settings, StringComparison.Ordinal);
        Assert.Contains("Resize or snap the window", settings, StringComparison.Ordinal);
        Assert.Contains("automatically fits smaller displays", settings, StringComparison.Ordinal);
        Assert.Contains("remains resizable", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("fixed-size", settings, StringComparison.Ordinal);
        Assert.Contains("Export Tab", settings, StringComparison.Ordinal);
        Assert.Contains("PNG, JPEG, BMP", settings, StringComparison.Ordinal);
        Assert.Contains("editable filename pattern", settings, StringComparison.Ordinal);
        Assert.Contains("CompanyName_{FILENAME}_{DATE}", settings, StringComparison.Ordinal);
        Assert.Contains("{FILENAME}", settings, StringComparison.Ordinal);
        Assert.Contains("{DATE}", settings, StringComparison.Ordinal);
        Assert.Contains("{TIME}", settings, StringComparison.Ordinal);
        Assert.Contains("{ORDER}", settings, StringComparison.Ordinal);
        Assert.Contains("{PROFILE}", settings, StringComparison.Ordinal);
        Assert.Contains("{TEXT_4}", settings, StringComparison.Ordinal);
        Assert.Contains("Blank fields become", settings, StringComparison.Ordinal);
        Assert.Contains("Options Tab", settings, StringComparison.Ordinal);
        Assert.Contains("Show legend in viewport", settings, StringComparison.Ordinal);
        Assert.Contains("Hovering a dropdown does not change its value", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("Interaction Tab", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("Workspace Tab", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("Use compact command-bar layout", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("Show status hints in status bar", settings, StringComparison.Ordinal);
        Assert.DoesNotContain("Reset workspace layout on save", settings, StringComparison.Ordinal);

        string gettingStarted = File.ReadAllText(Path.Combine(HelpDirectory, "getting-started.html"));
        foreach (string state in new[]
                 {
                     "NOT PROCESSED", "PROCESSING", "PROCESSED", "DISPLAY ISSUE"
                 })
        {
            Assert.Contains(
                $"<strong>{state}</strong>",
                gettingStarted,
                StringComparison.Ordinal);
        }
        Assert.Contains("batch never changes your selection", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Remove Part", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("does not modify files on disk", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("themed confirmation", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("repaints the list empty immediately", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Workspace Parts", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Grey outlined square", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Yellow circle", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Green square", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Orange warning triangle", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Ctrl-click", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Shift-click", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Ctrl-drag", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("View Blockers", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("no usable display geometry", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("absent from or duplicated in the final presentation", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("do not make a normally displayed part orange", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("document-lifecycle states", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("separate orange", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("left-pointing pane arrow beside Help", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("right-pointing pane arrow", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("remain visible even when normal command icons are set to None", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("own taskbar window", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("restores it maximized", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Settings still has priority", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Use Alias", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("alias dropdown", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("does not replace the default Parts Path", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("never removes the folder or any source files", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Parts List loading bar", gettingStarted, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>+ Alias</strong>", gettingStarted, StringComparison.Ordinal);
        Assert.DoesNotContain("When an alias is active, select the white X", gettingStarted, StringComparison.Ordinal);
        Assert.DoesNotContain("Import Queue", gettingStarted, StringComparison.Ordinal);

        string partsList = File.ReadAllText(Path.Combine(HelpDirectory, "parts-list.html"));
        Assert.Contains("own taskbar window", partsList, StringComparison.Ordinal);
        Assert.Contains("Settings still has priority", partsList, StringComparison.Ordinal);
        Assert.Contains("Use Alias", partsList, StringComparison.Ordinal);
        Assert.Contains("Alias dropdown", partsList, StringComparison.Ordinal);
        Assert.Contains("Choosing a dropdown entry by itself only selects the alias", partsList, StringComparison.Ordinal);
        Assert.Contains("does not replace the default Parts Path", partsList, StringComparison.Ordinal);
        Assert.Contains("Yes</strong> or <strong>No", partsList, StringComparison.Ordinal);
        Assert.Contains("never deletes its folder or any source files", partsList, StringComparison.Ordinal);
        Assert.Contains("Parts List loading bar", partsList, StringComparison.Ordinal);
        Assert.DoesNotContain("+ Alias", partsList, StringComparison.Ordinal);
        Assert.DoesNotContain("white X in the red box", partsList, StringComparison.Ordinal);
        Assert.Contains("keeping the Parts List open", partsList, StringComparison.Ordinal);
        Assert.DoesNotContain("closes the Parts List window", partsList, StringComparison.Ordinal);

        string helpSearch = File.ReadAllText(Path.Combine(HelpDirectory, "kb-search.js"));
        Assert.Contains("folder alias", helpSearch, StringComparison.Ordinal);
        Assert.Contains("use alias checkbox dropdown", helpSearch, StringComparison.Ordinal);
        Assert.Contains("loading progress bar", helpSearch, StringComparison.Ordinal);
        Assert.Contains("independent taskbar", helpSearch, StringComparison.Ordinal);

        Assert.Contains("Directional Arrows", settings, StringComparison.Ordinal);
        Assert.Contains("Classic", settings, StringComparison.Ordinal);
        Assert.Contains("positive and negative X, Y, and Z", settings, StringComparison.Ordinal);
        Assert.Contains("level 3 is the original size", settings, StringComparison.Ordinal);
        Assert.Contains("STL Export Path", settings, StringComparison.Ordinal);
        Assert.Contains("STEP Export Path", settings, StringComparison.Ordinal);

        string viewer = File.ReadAllText(Path.Combine(HelpDirectory, "viewer-and-inspector.html"));
        Assert.Contains("Classic orientation cube", viewer, StringComparison.Ordinal);
        Assert.Contains("optional face indicator", viewer, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Right-click without dragging", viewer, StringComparison.Ordinal);
        Assert.Contains("Top, Bottom, Left, Right, Front, Back", viewer, StringComparison.Ordinal);
        Assert.Contains("+Z", viewer, StringComparison.Ordinal);
        Assert.Contains("dedicated <strong>Nearest face</strong> line", viewer, StringComparison.Ordinal);
        Assert.Contains("A right-button drag remains pan", viewer, StringComparison.Ordinal);
        Assert.DoesNotContain("<h3>Export</h3>", viewer, StringComparison.Ordinal);

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            Assert.DoesNotContain(
                "approx",
                File.ReadAllText(path),
                StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void WorkspacePartsHelp_SeparatesDisplaySelectionFromBatchActionsAndBlockers()
    {
        string gettingStarted = File.ReadAllText(Path.Combine(HelpDirectory, "getting-started.html"));
        string commands = File.ReadAllText(Path.Combine(HelpDirectory, "commands-and-shortcuts.html"));
        string exporting = File.ReadAllText(Path.Combine(HelpDirectory, "exporting.html"));

        Assert.Contains("ordinary click changes the one part shown", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("action group", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Right-click inside the current action group", commands, StringComparison.Ordinal);
        Assert.Contains("Menu key", commands, StringComparison.Ordinal);
        Assert.Contains("Shift+F10", commands, StringComparison.Ordinal);
        Assert.Contains("View Blockers", commands, StringComparison.Ordinal);
        Assert.Contains("only for one targeted row", commands, StringComparison.Ordinal);
        Assert.Contains("genuine display issue", commands, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no usable display geometry", commands, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("absent or duplicated in the final presentation", commands, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("at least one target has retained eligible geometry", commands, StringComparison.Ordinal);
        Assert.Contains("one folder", exporting, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("skipped, blocked, or failed target", exporting, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("displayed part does not change", exporting, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("arrow remains visible in None, Small, and Large", commands, StringComparison.Ordinal);
        Assert.Contains("Group By", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Sort By", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Filename descending", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Quantity and measurement fields sort numerically", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Sort Group By Fields", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("never displayed parts or action targets", gettingStarted, StringComparison.Ordinal);

        foreach (string path in Directory.EnumerateFiles(HelpDirectory, "*.html"))
        {
            string content = File.ReadAllText(path);
            Assert.DoesNotMatch(
                new Regex(
                    @"\[(?:NOT PROCESSED|PROCESSING|PROCESSED|PROCESSING ERROR|CACHED)\]",
                    RegexOptions.CultureInvariant | RegexOptions.IgnoreCase),
                content);
        }
    }
}
