using System.Xml.Linq;

namespace DSTVER.Tests;

public sealed class ReleaseConfigurationTests
{
    [Fact]
    public void ProjectAndInstallerUseApacheLicenseWithNoticeAndLegalPayloadGate()
    {
        string projectPath = Path.Combine(TestPaths.RepoRoot, "DSTVER.csproj");
        XDocument project = XDocument.Load(projectPath);
        Assert.Equal(
            "Apache-2.0",
            project.Descendants("PackageLicenseExpression").Single().Value);

        string license = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "LICENSE"));
        string notice = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "NOTICE"));
        Assert.Contains("Apache License", license, StringComparison.Ordinal);
        Assert.Contains("Version 2.0, January 2004", license, StringComparison.Ordinal);
        Assert.Contains("Grant of Patent License", license, StringComparison.Ordinal);
        Assert.Contains("Robert Choudury and Andrew Kisch", notice, StringComparison.Ordinal);

        string buildScript = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "tools",
            "release",
            "Build-Release.ps1"));
        string layoutScript = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "tools",
            "release",
            "Test-ReleaseLayout.ps1"));
        Assert.Contains("Copy-ThirdPartyLegalFiles.ps1", buildScript, StringComparison.Ordinal);
        Assert.Contains("NOTICE", buildScript, StringComparison.Ordinal);
        Assert.Contains("THIRD_PARTY_LICENSES.sha256", layoutScript, StringComparison.Ordinal);
        Assert.Contains("DotNet-Runtime-THIRD-PARTY-NOTICES.txt", layoutScript, StringComparison.Ordinal);
        Assert.Contains("Resources\\Help\\search.html", layoutScript, StringComparison.Ordinal);
        Assert.Contains("Resources\\Help\\kb-search.js", layoutScript, StringComparison.Ordinal);
        Assert.Contains("Executable product version", layoutScript, StringComparison.Ordinal);
        Assert.Contains("does not match expected", layoutScript, StringComparison.Ordinal);
        Assert.True(Directory.Exists(Path.Combine(TestPaths.RepoRoot, "THIRD_PARTY_LICENSES")));
    }

    [Fact]
    public void VersionDefaultsRemainConsistentAcrossReleaseEntryPoints()
    {
        XDocument project = XDocument.Load(Path.Combine(TestPaths.RepoRoot, "DSTVER.csproj"));
        string version = project.Descendants("VersionPrefix").Single().Value;
        Assert.Equal("1.0.0", version);
        Assert.Empty(project.Descendants("VersionSuffix"));
        Assert.Equal(version + ".0", project.Descendants("FileVersion").Single().Value);

        string[] versionedFiles =
        [
            Path.Combine(TestPaths.RepoRoot, "tools", "release", "Build-Release.ps1"),
            Path.Combine(TestPaths.RepoRoot, "installer", "DSTVER.iss"),
            Path.Combine(TestPaths.RepoRoot, ".github", "workflows", "release-candidate.yml"),
            Path.Combine(TestPaths.RepoRoot, "installer", "README.md"),
            Path.Combine(TestPaths.RepoRoot, "documentation", "RELEASE_PACKAGING.md")
        ];

        foreach (string path in versionedFiles)
        {
            string content = File.ReadAllText(path);
            Assert.Contains(version, content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.1", content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.2", content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.3", content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.4", content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.5", content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.6", content, StringComparison.Ordinal);
            Assert.DoesNotContain("0.1.0-beta.7", content, StringComparison.Ordinal);
        }
    }
}
