using System.Text;
using System.Text.RegularExpressions;
using DSTVER.Core.Rendering;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.Tests;

/// <summary>
/// Protects the clone-local contributor guidance and its relationship to the
/// compiled user-facing contracts. Dated audit and validation records remain
/// historical evidence and are deliberately excluded from normative-language
/// assertions.
/// </summary>
public sealed class DocumentationGuidanceTests
{
    private static readonly string[] RequiredGuidancePaths =
    [
        "AGENTS.md",
        "CONTRIBUTING.md",
        "README.md",
        ".github/pull_request_template.md",
        "documentation/README.md",
        "documentation/PROJECT_STATUS.md",
        "documentation/DESIGN_CONTRACT.md",
        "documentation/TEAM_DEVELOPMENT_GUIDE.md",
        "documentation/DSTV_SOURCE_POLICY.md",
        "documentation/FOUNDATION.md",
        "documentation/architecture/README.md",
        "documentation/BUILD_VALIDATION.md",
        "documentation/UI_VALIDATION_CHECKLIST.md",
        "documentation/ASSET_PROVENANCE.md",
        "documentation/ICON_ARTIST_HANDOFF.md",
        "documentation/RELEASE_PACKAGING.md",
        "documentation/references/README.md"
    ];

    private static readonly string[] CurrentNormativeGuidancePaths =
    [
        "AGENTS.md",
        "CONTRIBUTING.md",
        "README.md",
        ".github/pull_request_template.md",
        "documentation/README.md",
        "documentation/PROJECT_STATUS.md",
        "documentation/DESIGN_CONTRACT.md",
        "documentation/TEAM_DEVELOPMENT_GUIDE.md",
        "documentation/DSTV_SOURCE_POLICY.md",
        "documentation/FOUNDATION.md",
        "documentation/architecture/README.md",
        "documentation/BUILD_VALIDATION.md",
        "documentation/UI_VALIDATION_CHECKLIST.md",
        "documentation/ASSET_PROVENANCE.md",
        "documentation/ICON_ARTIST_HANDOFF.md",
        "documentation/RELEASE_PACKAGING.md",
        "documentation/references/README.md"
    ];

    private static readonly Regex InlineMarkdownLinkPattern = new(
        @"\[[^\]]+\]\(\s*(?<target><[^>]+>|[^\s)]+)(?:\s+(?:""[^""]*""|'[^']*'|\([^)]*\)))?\s*\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    [Fact]
    public void RequiredContributorGuidance_IsAvailableInsideTheClone()
    {
        foreach (string relativePath in RequiredGuidancePaths)
        {
            string absolutePath = RepoPath(relativePath);
            Assert.True(
                File.Exists(absolutePath),
                $"Required clone-local guidance is missing: {relativePath}");
            Assert.True(
                new FileInfo(absolutePath).Length > 0,
                $"Required clone-local guidance is empty: {relativePath}");
        }

        string ignoreRules = File.ReadAllText(RepoPath(".gitignore"));
        Assert.Contains("documentation/references/*", ignoreRules, StringComparison.Ordinal);
        Assert.Contains("!documentation/references/README.md", ignoreRules, StringComparison.Ordinal);
    }

    [Fact]
    public void IconArtistHandoff_EnumeratesEveryPinnedPngAndExecutableIconFrame()
    {
        string handoff = File.ReadAllText(RepoPath("documentation/ICON_ARTIST_HANDOFF.md"));
        string iconRoot = RepoPath("Resources/BrandIcons");
        string[] pngPaths = Directory.GetFiles(iconRoot, "*.png", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(TestPaths.RepoRoot, path).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(32, pngPaths.Length);
        foreach (string pngPath in pngPaths)
        {
            Assert.Contains($"`{pngPath}`", handoff, StringComparison.Ordinal);
        }

        Assert.Contains("`Resources/AppIcon.ico`", handoff, StringComparison.Ordinal);
        foreach (int size in new[] { 16, 20, 24, 32, 48, 64, 128, 256 })
        {
            Assert.Contains($"{size}x{size} px", handoff, StringComparison.Ordinal);
        }

        Assert.Contains("32-bit RGBA", handoff, StringComparison.Ordinal);
        Assert.Contains("at least 6 pixels", handoff, StringComparison.Ordinal);
        Assert.Contains("same non-transparent alpha footprint", handoff, StringComparison.Ordinal);
        Assert.Contains("no separate wordmark", handoff, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not part of the 33-file drop-in set", handoff, StringComparison.Ordinal);
        Assert.Contains("ASSET_MANIFEST.sha256", handoff, StringComparison.Ordinal);
    }

    [Fact]
    public void RepositoryMarkdownLinks_ResolveWithinTheClone_WithExactPathCasing()
    {
        foreach (string markdownPath in EnumerateRepositoryMarkdownFiles())
        {
            string content = File.ReadAllText(markdownPath);
            foreach (Match match in InlineMarkdownLinkPattern.Matches(content))
            {
                string rawTarget = match.Groups["target"].Value.Trim();
                if (rawTarget.StartsWith('<') && rawTarget.EndsWith('>'))
                {
                    rawTarget = rawTarget[1..^1];
                }

                if (ShouldSkipMarkdownTarget(rawTarget))
                {
                    continue;
                }

                string pathOnly = rawTarget.Split(['#', '?'], 2)[0];
                string decodedTarget;
                try
                {
                    decodedTarget = Uri.UnescapeDataString(pathOnly);
                }
                catch (Exception exception) when (exception is UriFormatException or ArgumentException)
                {
                    Assert.Fail(
                        $"Malformed Markdown target '{rawTarget}' in '{RelativeToRepo(markdownPath)}': {exception.Message}");
                    continue;
                }

                string resolved = Path.GetFullPath(Path.Combine(
                    Path.GetDirectoryName(markdownPath)!,
                    decodedTarget.Replace('/', Path.DirectorySeparatorChar)));
                Assert.True(
                    IsInsideRepository(resolved),
                    $"Markdown target escapes the clone: '{rawTarget}' in '{RelativeToRepo(markdownPath)}'.");
                Assert.True(
                    File.Exists(resolved) || Directory.Exists(resolved),
                    $"Broken Markdown target '{rawTarget}' in '{RelativeToRepo(markdownPath)}'.");
                Assert.True(
                    HasExactRepositoryPathCasing(resolved),
                    $"Markdown target casing does not match the tracked path: '{rawTarget}' in '{RelativeToRepo(markdownPath)}'.");
            }
        }
    }

    [Fact]
    public void AgentEntryPoint_RoutesToCurrentAuthorityAndVerificationDocuments()
    {
        string agentGuidance = File.ReadAllText(RepoPath("AGENTS.md"));
        string[] requiredTargets =
        [
            "documentation/PROJECT_STATUS.md",
            "documentation/DESIGN_CONTRACT.md",
            "documentation/architecture/",
            "documentation/FOUNDATION.md",
            "documentation/DSTV_SOURCE_POLICY.md",
            "documentation/TEAM_DEVELOPMENT_GUIDE.md",
            "documentation/BUILD_VALIDATION.md",
            "documentation/UI_VALIDATION_CHECKLIST.md"
        ];

        foreach (string target in requiredTargets)
        {
            Assert.Contains(
                $"({target})",
                agentGuidance,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CurrentGuidance_DoesNotDependOnOuterWorkbookOrReviveStaleUiLabels()
    {
        string combined = string.Join(
            Environment.NewLine,
            CurrentNormativeGuidancePaths.Select(path => File.ReadAllText(RepoPath(path))));
        string[] forbiddenTokens =
        [
            "AGENTIC_WORKFLOW_INDEX.md",
            "BUILD_PIPELINE_SMOKE_TEST.md",
            "FUNCTION_INVENTORY.md",
            "WORKFLOW_3D_MESH_GEOMETRY.md",
            "WORKFLOW_DEBUGGING_PLAYBOOK.md",
            "WORKFLOW_DSTV_SOURCE_OF_TRUTH.md",
            "WORKFLOW_FEATURE_DELIVERY.md",
            "WORKFLOW_FILE_VARIABLE_HANDLING.md",
            "WORKFLOW_MULTI_INSTANCE_COORDINATION.md",
            "WORKFLOW_TEMPLATES.md",
            "WORKFLOW_TESTING_VALIDATION.md",
            "WORK_SESSION_LEDGER.md",
            "Launch-DSTVER.cmd",
            "DSTVER: Run application",
            "PROCESSED · APPROXIMATE",
            "PROCESSED &middot; APPROXIMATE",
            "Reload & Reprocess",
            "Use compact ribbon layout",
            "6 Render Modes",
            "six render modes",
            "Remove from workspace",
            "live phase-gate ledger",
            "local audit integration work"
        ];

        foreach (string token in forbiddenTokens)
        {
            Assert.DoesNotContain(token, combined, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void CurrentGuidance_DeclaresStabilizationAuthorityAndRejectsWholesaleUiRewrites()
    {
        string agentGuidance = File.ReadAllText(RepoPath("AGENTS.md"));
        string projectStatus = File.ReadAllText(RepoPath("documentation/PROJECT_STATUS.md"));
        string pullRequestTemplate = File.ReadAllText(RepoPath(".github/pull_request_template.md"));

        Assert.Contains("## Stabilization notice", agentGuidance, StringComparison.Ordinal);
        Assert.Contains("stale branches", agentGuidance, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("checked-in design contract", agentGuidance, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("passing regression tests", agentGuidance, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("incrementally", agentGuidance, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("wholesale", agentGuidance, StringComparison.OrdinalIgnoreCase);

        Assert.Contains("## Active stabilization direction", projectStatus, StringComparison.Ordinal);
        Assert.Contains("not a wholesale UI redesign", projectStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Stale branches", projectStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("green regression evidence", projectStatus, StringComparison.OrdinalIgnoreCase);

        Assert.Contains("evidence rather than current direction", pullRequestTemplate, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no protected surface was replaced wholesale", pullRequestTemplate, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CurrentGuidance_ProtectsTheConsolidatedSettingsContract()
    {
        string agentGuidance = File.ReadAllText(RepoPath("AGENTS.md"));
        string designContract = File.ReadAllText(RepoPath("documentation/DESIGN_CONTRACT.md"));

        Assert.Contains("one Options tab", agentGuidance, StringComparison.Ordinal);
        Assert.Contains(
            "The tabs are **Appearance**, **Paths**, **Export**, and **Options**.",
            designContract,
            StringComparison.Ordinal);
        Assert.Contains("editable dropdown", agentGuidance, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "naming controls are editable",
            designContract,
            StringComparison.OrdinalIgnoreCase);
        foreach (string guidance in new[] { agentGuidance, designContract })
        {
            Assert.Contains("viewport legend", guidance, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("wheel", guidance, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("hovered dropdown", guidance, StringComparison.OrdinalIgnoreCase);
        }

        string[] currentHelpPaths = Directory.GetFiles(
            RepoPath("Resources/Help"),
            "*.*",
            SearchOption.TopDirectoryOnly)
            .Where(path => path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string currentHelpAndGuidance = string.Join(
            Environment.NewLine,
            CurrentNormativeGuidancePaths
                .Select(path => File.ReadAllText(RepoPath(path)))
                .Concat(currentHelpPaths.Select(File.ReadAllText)));
        foreach (string removedLabel in new[]
                 {
                     "Use compact command-bar layout",
                     "Compact Bar",
                     "Show status hints in status bar",
                     "Reset workspace layout on save"
                 })
        {
            Assert.DoesNotContain(
                removedLabel,
                currentHelpAndGuidance,
                StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void CurrentGuidance_ProtectsWorkspacePartsStatusAndActionSelection()
    {
        string agentGuidance = File.ReadAllText(RepoPath("AGENTS.md"));
        string designContract = File.ReadAllText(RepoPath("documentation/DESIGN_CONTRACT.md"));
        string teamGuide = File.ReadAllText(RepoPath("documentation/TEAM_DEVELOPMENT_GUIDE.md"));
        string gettingStarted = File.ReadAllText(RepoPath("Resources/Help/getting-started.html"));
        string commands = File.ReadAllText(RepoPath("Resources/Help/commands-and-shortcuts.html"));
        string exporting = File.ReadAllText(RepoPath("Resources/Help/exporting.html"));

        foreach (string guidance in new[] { agentGuidance, designContract, teamGuide })
        {
            Assert.Contains("Ctrl-click", guidance, StringComparison.Ordinal);
            Assert.Contains("Shift-click", guidance, StringComparison.Ordinal);
            Assert.Contains("Ctrl-drag", guidance, StringComparison.Ordinal);
            Assert.Contains("View Blockers", guidance, StringComparison.Ordinal);
        }

        foreach (string symbol in new[]
                 {
                     "Grey outlined square",
                     "Yellow circle",
                     "Green square",
                     "Orange warning triangle"
                 })
        {
            Assert.Contains(symbol, gettingStarted, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("small downward caret", commands, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("one folder", exporting, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("does not change", exporting, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("action group", gettingStarted, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("action group", commands, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Menu key", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Shift+F10", commands, StringComparison.Ordinal);
        Assert.Contains("Group By", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Sort By", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Filename descending", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Sort Group By Fields", designContract, StringComparison.Ordinal);
        Assert.Contains("headers are navigation containers", designContract, StringComparison.Ordinal);
        Assert.Contains("one ownerless, modeless top-level window", designContract, StringComparison.Ordinal);
        Assert.Contains("restores maximized", designContract, StringComparison.Ordinal);
        Assert.Contains("Settings remains the higher-priority modal workflow", designContract, StringComparison.Ordinal);
        Assert.Contains("default `PartsPath`", designContract, StringComparison.Ordinal);
        Assert.Contains("a **Use Alias**", designContract, StringComparison.Ordinal);
        Assert.Contains("entry alone selects it without changing folders", designContract, StringComparison.Ordinal);
        Assert.Contains("Yes/No confirmation", designContract, StringComparison.Ordinal);
        Assert.Contains("never deletes the folder", designContract, StringComparison.Ordinal);
        Assert.Contains("Parts List loading bar", designContract, StringComparison.Ordinal);
        Assert.DoesNotContain("conditional white-X/red-box clear action", designContract, StringComparison.Ordinal);
        Assert.Contains("Use Alias", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("alias dropdown", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("answer <strong>Yes</strong>", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("never removes the folder or any source files", gettingStarted, StringComparison.Ordinal);
        Assert.Contains("Parts List loading bar", gettingStarted, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>+ Alias</strong>", gettingStarted, StringComparison.Ordinal);
        Assert.DoesNotContain("When an alias is active, select the white X", gettingStarted, StringComparison.Ordinal);

        string[] currentHelpPaths = Directory.GetFiles(
            RepoPath("Resources/Help"),
            "*.*",
            SearchOption.TopDirectoryOnly)
            .Where(path => path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        string currentHelpAndGuidance = string.Join(
            Environment.NewLine,
            CurrentNormativeGuidancePaths
                .Select(path => File.ReadAllText(RepoPath(path)))
                .Concat(currentHelpPaths.Select(File.ReadAllText)));
        foreach (string appendedLabel in new[]
                 {
                     "[NOT PROCESSED]",
                     "[PROCESSING]",
                     "[PROCESSED]",
                     "[PROCESSING ERROR]",
                     "[CACHED]"
                 })
        {
            Assert.DoesNotContain(
                appendedLabel,
                currentHelpAndGuidance,
                StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain(
            "None retains L/R",
            currentHelpAndGuidance,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            "None uses the L caption",
            currentHelpAndGuidance,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            "None uses the R caption",
            currentHelpAndGuidance,
            StringComparison.OrdinalIgnoreCase);

        string artistHandoff = File.ReadAllText(RepoPath("documentation/ICON_ARTIST_HANDOFF.md"));
        Assert.Contains("Faces downward caret", artistHandoff, StringComparison.Ordinal);
        Assert.Contains("code-native scalable SVG", artistHandoff, StringComparison.Ordinal);
        Assert.Contains("special case", artistHandoff, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("None, Small, and Large modes all show only the arrow", artistHandoff, StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentGuidance_IsStrictUtf8WithoutCommonMojibakeMarkers()
    {
        var strictUtf8 = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true);
        foreach (string relativePath in CurrentNormativeGuidancePaths)
        {
            string content;
            try
            {
                content = strictUtf8.GetString(File.ReadAllBytes(RepoPath(relativePath)));
            }
            catch (DecoderFallbackException exception)
            {
                Assert.Fail($"Guidance is not valid UTF-8: {relativePath}. {exception.Message}");
                continue;
            }

            foreach (char marker in new[] { '\uFFFD', '\u00C3', '\u00C2', '\u00E2' })
            {
                Assert.DoesNotContain(
                    marker.ToString(),
                    content,
                    StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void DesignContract_MatchesCompiledVisiblePresentationAndSettingsContracts()
    {
        string design = File.ReadAllText(RepoPath("documentation/DESIGN_CONTRACT.md"));

        string[] expectedRenderModes =
        [
            "Translucent Blue",
            "Light Grey",
            "Colored Faces",
            "Metal Material"
        ];
        string[] actualRenderModes = ViewportPresentationContract.SupportedModes
            .Select(ViewportPresentationContract.GetDisplayName)
            .ToArray();
        Assert.Equal(expectedRenderModes, actualRenderModes);
        foreach (string mode in actualRenderModes)
        {
            Assert.Contains(mode, design, StringComparison.Ordinal);
        }

        Assert.Equal(
            ["None", "Small", "Large"],
            Enum.GetNames<IconDisplayMode>());
        foreach (string iconMode in Enum.GetNames<IconDisplayMode>())
        {
            Assert.Contains($"**{iconMode}**", design, StringComparison.Ordinal);
        }

        foreach (string background in ViewportBackgroundSettings.Choices)
        {
            Assert.Contains(background, design, StringComparison.Ordinal);
        }

        Assert.Equal(OrientationWidgetMode.Classic, OrientationWidgetPresentation.DefaultMode);
        Assert.Contains(
            OrientationWidgetPresentation.ClassicSettingValue,
            design,
            StringComparison.Ordinal);
        Assert.Contains(
            OrientationWidgetPresentation.DirectionalArrowsSettingValue,
            design,
            StringComparison.Ordinal);
        Assert.Contains("all six", design, StringComparison.Ordinal);
        foreach (string axis in new[] { "+X", "-X", "+Y", "-Y", "+Z", "-Z" })
        {
            Assert.Contains($"`{axis}`", design, StringComparison.Ordinal);
        }
        Assert.Equal(1, OrientationWidgetPresentation.MinimumSizeLevel);
        Assert.Equal(5, OrientationWidgetPresentation.MaximumSizeLevel);
        Assert.Equal(3, OrientationWidgetPresentation.DefaultSizeLevel);
        Assert.Contains("from 1 through 5", design, StringComparison.Ordinal);
        Assert.Contains("level 3", design, StringComparison.Ordinal);
        Assert.DoesNotContain("four planar", design, StringComparison.OrdinalIgnoreCase);

        foreach (string value in new[]
                 {
                     "PNG", "JPEG", "BMP", "`{FILENAME}`", "`{DATE}`", "`{TIME}`",
                     "`{ORDER}`", "`{PIECE}`", "`{PROFILE}`", "`{TEXT_4}`"
                 })
        {
            Assert.Contains(value, design, StringComparison.Ordinal);
        }
        Assert.Contains("keyboard-accessible dropdown", design, StringComparison.Ordinal);
        Assert.Contains("all 26 NC1 header fields", design, StringComparison.Ordinal);
        Assert.Contains("blank header value expands as `NA`", design, StringComparison.Ordinal);
        Assert.Contains("**Faces** contains Top, Bottom", design, StringComparison.Ordinal);
        Assert.Contains("Left, Right, Front, and Back", design, StringComparison.Ordinal);
        Assert.Contains("**Remove Part**", design, StringComparison.Ordinal);
        Assert.Contains("Cancel performs no mutation", design, StringComparison.Ordinal);

        string uiLifecycleSource = string.Join(
            Environment.NewLine,
            File.ReadAllText(RepoPath("Core/Status/DocumentStatusEvaluator.cs")),
            File.ReadAllText(RepoPath("UI/Forms/MainForm.Import.cs")),
            File.ReadAllText(RepoPath("UI/Forms/MainForm.GeometryProcessing.cs")));
        string[] processingStates =
        [
            "NOT PROCESSED",
            "PROCESSING",
            "PROCESSED",
            "PROCESSING ERROR"
        ];
        foreach (string state in processingStates)
        {
            Assert.Contains(state, uiLifecycleSource, StringComparison.Ordinal);
            Assert.Contains($"`{state}`", design, StringComparison.Ordinal);
        }

        string commandSource = File.ReadAllText(RepoPath("UI/Forms/MainForm.Commands.cs"));
        Assert.Contains("Text = \"Reprocess\"", commandSource, StringComparison.Ordinal);
        Assert.Contains("**Reprocess**", design, StringComparison.Ordinal);
        Assert.DoesNotContain("Reload & Reprocess", design, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateRepositoryMarkdownFiles()
    {
        foreach (string path in Directory.EnumerateFiles(
                     TestPaths.RepoRoot,
                     "*.md",
                     SearchOption.TopDirectoryOnly))
        {
            yield return path;
        }

        string[] documentationRoots =
        [
            "documentation",
            "installer",
            ".github",
            "THIRD_PARTY_LICENSES"
        ];
        foreach (string relativeRoot in documentationRoots)
        {
            string root = RepoPath(relativeRoot);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string path in Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories))
            {
                yield return path;
            }
        }
    }

    private static bool ShouldSkipMarkdownTarget(string target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.StartsWith('#'))
        {
            return true;
        }

        bool hasUriScheme = Regex.IsMatch(
            target,
            @"^[A-Za-z][A-Za-z0-9+.-]*:",
            RegexOptions.CultureInvariant);
        bool isWindowsDrivePath = Regex.IsMatch(
            target,
            @"^[A-Za-z]:[\\/]",
            RegexOptions.CultureInvariant);
        return hasUriScheme && !isWindowsDrivePath;
    }

    private static bool IsInsideRepository(string path)
    {
        string repositoryRoot = Path.GetFullPath(TestPaths.RepoRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string candidate = Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(candidate, repositoryRoot, StringComparison.OrdinalIgnoreCase) ||
               candidate.StartsWith(
                   repositoryRoot + Path.DirectorySeparatorChar,
                   StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasExactRepositoryPathCasing(string path)
    {
        string relative = Path.GetRelativePath(TestPaths.RepoRoot, path);
        string current = Path.GetFullPath(TestPaths.RepoRoot);
        foreach (string segment in relative.Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            string? exactEntry = Directory
                .EnumerateFileSystemEntries(current)
                .FirstOrDefault(entry => string.Equals(
                    Path.GetFileName(entry),
                    segment,
                    StringComparison.Ordinal));
            if (exactEntry is null)
            {
                return false;
            }

            current = exactEntry;
        }

        return true;
    }

    private static string RepoPath(string relativePath) =>
        Path.Combine(
            TestPaths.RepoRoot,
            relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static string RelativeToRepo(string path) =>
        Path.GetRelativePath(TestPaths.RepoRoot, path).Replace('\\', '/');
}
