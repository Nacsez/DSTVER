namespace DSTVER.Tests;

internal static class TestPaths
{
    private static readonly string repoRoot = ResolveRepoRoot();

    public static string RepoRoot => repoRoot;

    public static string Sample(string fileName)
    {
        return Path.Combine(RepoRoot, "testdata", "dstv-samples", fileName);
    }

    private static string ResolveRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DSTVER.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repo root containing DSTVER.csproj.");
    }
}
