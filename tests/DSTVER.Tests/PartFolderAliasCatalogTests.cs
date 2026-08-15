using System.Text;
using System.Text.Json;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class PartFolderAliasCatalogTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[]")]
    [InlineData("null")]
    public void DefaultsAndLegacyEmptyValuesProduceAnEmptyCatalog(string? serialized)
    {
        Assert.Empty(new AppSettings().PartFolderAliases);

        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Parse(serialized);

        Assert.Empty(catalog.Aliases);
        Assert.Equal("[]", catalog.Serialize());
    }

    [Fact]
    public void EmptyReturnsAFreshCatalogInsteadOfSharedMutableState()
    {
        using TempDirectory temp = TempDirectory.Create();
        string directory = Directory.CreateDirectory(Path.Combine(temp.Path, "Parts")).FullName;
        PartFolderAliasCatalog first = PartFolderAliasCatalog.Empty;
        PartFolderAliasCatalog second = PartFolderAliasCatalog.Empty;

        Assert.True(first.TryAdd("First", directory, out _, out _));

        Assert.Single(first.Aliases);
        Assert.Empty(second.Aliases);
    }

    [Fact]
    public void CreationOrderAndNormalizedValuesRoundTripDeterministically()
    {
        using TempDirectory temp = TempDirectory.Create();
        string firstDirectory = Directory.CreateDirectory(
            Path.Combine(temp.Path, "First Parts")).FullName;
        string secondDirectory = Directory.CreateDirectory(
            Path.Combine(temp.Path, "Second Parts")).FullName;
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;

        Assert.True(catalog.TryAdd(
            "  First shop  ",
            firstDirectory + Path.DirectorySeparatorChar,
            out PartFolderAlias? first,
            out string firstError));
        Assert.True(catalog.TryAdd(
            "Second shop",
            secondDirectory,
            out PartFolderAlias? second,
            out string secondError));

        Assert.Equal(string.Empty, firstError);
        Assert.Equal(string.Empty, secondError);
        Assert.Equal("First shop", first!.Name);
        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetFullPath(firstDirectory)), first.Path);
        Assert.Equal("Second shop", second!.Name);
        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetFullPath(secondDirectory)), second.Path);
        string expected =
            $"[{{\"Name\":\"First shop\",\"Path\":{JsonSerializer.Serialize(first.Path)}}}," +
            $"{{\"Name\":\"Second shop\",\"Path\":{JsonSerializer.Serialize(second.Path)}}}]";

        string serialized = catalog.Serialize();
        PartFolderAliasCatalog restored = PartFolderAliasCatalog.Parse(serialized);

        Assert.Equal(expected, serialized);
        Assert.Equal(serialized, restored.Serialize());
        Assert.Equal(["First shop", "Second shop"], restored.Aliases.Select(alias => alias.Name));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("\"aliases\"")]
    [InlineData("[1,null,true]")]
    public void MalformedOrUnsupportedJsonSafelyProducesAnEmptyCatalog(string serialized)
    {
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Parse(serialized);

        Assert.Empty(catalog.Aliases);
        Assert.Equal("[]", catalog.Serialize());
    }

    [Fact]
    public void RecoverySkipsBadEntriesAndCaseInsensitiveDuplicateNames()
    {
        string firstPath = Path.GetFullPath(Path.Combine("recovered", "first"));
        string duplicatePath = Path.GetFullPath(Path.Combine("recovered", "duplicate"));
        string secondPath = Path.GetFullPath(Path.Combine("recovered", "second"));
        string serialized =
            $"[{{\"Name\":\"  Shop  \" ,\"Path\":{JsonSerializer.Serialize(firstPath)}}}," +
            $"{{\"name\":\"shop\",\"path\":{JsonSerializer.Serialize(duplicatePath)}}}," +
            "{\"Name\":\"\",\"Path\":\"ignored\"}," +
            "{\"Name\":\"Missing path\"}," +
            $"{{\"Name\":\"Second\",\"Path\":{JsonSerializer.Serialize(secondPath)}}}]";

        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Parse(serialized);

        Assert.Equal(["Shop", "Second"], catalog.Aliases.Select(alias => alias.Name));
        Assert.Equal(firstPath, catalog.Aliases[0].Path);
        Assert.Equal(secondPath, catalog.Aliases[1].Path);
    }

    [Fact]
    public void CreationRejectsBlankAndDuplicateNamesWithoutMutation()
    {
        using TempDirectory temp = TempDirectory.Create();
        string directory = Directory.CreateDirectory(Path.Combine(temp.Path, "Parts")).FullName;
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;

        Assert.False(catalog.TryAdd("  ", directory, out _, out string blankError));
        Assert.Contains("name", blankError, StringComparison.OrdinalIgnoreCase);
        Assert.True(catalog.TryAdd("Shop", directory, out _, out _));
        Assert.False(catalog.TryAdd("  sHoP  ", directory, out _, out string duplicateError));

        Assert.Contains("already exists", duplicateError, StringComparison.OrdinalIgnoreCase);
        Assert.Single(catalog.Aliases);
        Assert.Equal("Shop", catalog.Aliases[0].Name);
    }

    [Fact]
    public void CreationNormalizesTheFullPathAndRequiresAnExistingDirectory()
    {
        using TempDirectory temp = TempDirectory.Create();
        string directory = Directory.CreateDirectory(Path.Combine(temp.Path, "Parts")).FullName;
        string pathWithSegments = Path.Combine(directory, "child", "..") +
            Path.DirectorySeparatorChar;
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;

        Assert.True(catalog.TryAdd("Normalized", pathWithSegments, out PartFolderAlias? alias, out _));
        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)), alias!.Path);
        Assert.False(catalog.TryAdd(
            "Missing",
            Path.Combine(temp.Path, "does-not-exist"),
            out _,
            out string missingError));

        Assert.Contains("existing", missingError, StringComparison.OrdinalIgnoreCase);
        Assert.Single(catalog.Aliases);
    }

    [Fact]
    public void RemovalMatchesTrimmedNameCaseInsensitivelyAndPreservesOrder()
    {
        using TempDirectory temp = TempDirectory.Create();
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;
        string firstDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "First")).FullName;
        string middleDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "Middle")).FullName;
        string lastDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "Last")).FullName;
        Assert.True(catalog.TryAdd("First", firstDirectory, out _, out _));
        Assert.True(catalog.TryAdd("Middle", middleDirectory, out _, out _));
        Assert.True(catalog.TryAdd("Last", lastDirectory, out _, out _));

        bool removed = catalog.TryRemove("  mIdDlE  ", out PartFolderAlias? removedAlias);

        Assert.True(removed);
        Assert.Equal("Middle", removedAlias!.Name);
        Assert.Equal(middleDirectory, removedAlias.Path);
        Assert.Equal(["First", "Last"], catalog.Aliases.Select(alias => alias.Name));
        PartFolderAliasCatalog restored = PartFolderAliasCatalog.Parse(catalog.Serialize());
        Assert.Equal(["First", "Last"], restored.Aliases.Select(alias => alias.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Missing")]
    public void MissingOrBlankRemovalDoesNotMutateTheCatalog(string? requestedName)
    {
        using TempDirectory temp = TempDirectory.Create();
        string directory = Directory.CreateDirectory(Path.Combine(temp.Path, "Parts")).FullName;
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;
        Assert.True(catalog.TryAdd("Shop", directory, out _, out _));
        string before = catalog.Serialize();

        bool removed = catalog.TryRemove(requestedName, out PartFolderAlias? removedAlias);

        Assert.False(removed);
        Assert.Null(removedAlias);
        Assert.Equal(before, catalog.Serialize());
        Assert.Equal("Shop", Assert.Single(catalog.Aliases).Name);
    }

    [Fact]
    public void RemovedAliasRemainsAbsentAfterSettingsRoundTrip()
    {
        using TempDirectory temp = TempDirectory.Create();
        string firstDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "First")).FullName;
        string secondDirectory = Directory.CreateDirectory(Path.Combine(temp.Path, "Second")).FullName;
        string settingsPath = Path.Combine(temp.Path, "appConfig.ini");
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;
        Assert.True(catalog.TryAdd("First", firstDirectory, out _, out _));
        Assert.True(catalog.TryAdd("Second", secondDirectory, out _, out _));
        Assert.True(catalog.TryRemove("FIRST", out _));
        var settings = new AppSettings { PartFolderAliases = catalog.Serialize() };

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, settingsPath);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(settingsPath);
        PartFolderAliasCatalog restored = PartFolderAliasCatalog.Parse(
            loadResult.Settings.PartFolderAliases);

        Assert.True(saveResult.Succeeded);
        PartFolderAlias remaining = Assert.Single(restored.Aliases);
        Assert.Equal("Second", remaining.Name);
        Assert.Equal(secondDirectory, remaining.Path);
    }

    [Fact]
    public void RelativePathsAreRejectedWhenCreatedOrRecovered()
    {
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;
        string serialized = "[{\"Name\":\"Relative\",\"Path\":\"parts\"}]";

        Assert.False(catalog.TryAdd(
            "Relative",
            "parts",
            out _,
            out string validationMessage));
        Assert.Contains("existing", validationMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(catalog.Aliases);
        Assert.Empty(PartFolderAliasCatalog.Parse(serialized).Aliases);
    }

    [Fact]
    public void PersistedAliasesDoNotDisappearWhenAFolderIsTemporarilyUnavailable()
    {
        string missingPath = Path.GetFullPath(Path.Combine("temporarily", "offline"));
        string serialized =
            $"[{{\"Name\":\"Offline shop\",\"Path\":{JsonSerializer.Serialize(missingPath)}}}]";

        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Parse(serialized);

        PartFolderAlias alias = Assert.Single(catalog.Aliases);
        Assert.Equal("Offline shop", alias.Name);
        Assert.Equal(missingPath, alias.Path);
    }

    [Fact]
    public void AliasJsonRoundTripsExactlyUnderPathsWithoutASchemaMigration()
    {
        using TempDirectory temp = TempDirectory.Create();
        string settingsPath = Path.Combine(temp.Path, "appConfig.ini");
        string aliases = "[{\"Name\":\"Primary\",\"Path\":\"C:\\\\Parts\"}]";
        var settings = new AppSettings { PartFolderAliases = aliases };

        SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(settings, settingsPath);
        SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(settingsPath);

        Assert.True(saveResult.Succeeded);
        Assert.Empty(saveResult.Diagnostics);
        Assert.Equal(SettingsSchemaStatus.Current, loadResult.SchemaStatus);
        Assert.Empty(loadResult.Diagnostics);
        Assert.Equal(aliases, loadResult.Settings.PartFolderAliases);
        string saved = File.ReadAllText(settingsPath);
        Assert.Contains("[Paths]", saved, StringComparison.Ordinal);
        Assert.Contains($"PartFolderAliases={aliases}", saved, StringComparison.Ordinal);
        Assert.Contains(
            $"SchemaVersion={SettingsSchema.CurrentVersion}",
            saved,
            StringComparison.Ordinal);
    }

    [Fact]
    public void CurrentSettingsWithoutTheAliasKeyUseTheEmptyDefault()
    {
        using TempDirectory temp = TempDirectory.Create();
        string settingsPath = Path.Combine(temp.Path, "appConfig.ini");
        File.WriteAllText(
            settingsPath,
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion}\r\n\r\n" +
            "[Paths]\r\nPartsPath=C:\\Parts\r\n",
            new UTF8Encoding(false));

        SettingsLoadResult result = SettingsManager.LoadSettingsWithDiagnostics(settingsPath);

        Assert.Equal(SettingsSchemaStatus.Current, result.SchemaStatus);
        Assert.True(result.MigrationPersisted);
        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.Settings.PartFolderAliases);
    }

    [Fact]
    public void CandidateAndFailedAtomicSaveLeaveTheOwningSnapshotAndFileUnchanged()
    {
        using TempDirectory temp = TempDirectory.Create();
        string settingsPath = Path.Combine(temp.Path, "future.ini");
        byte[] originalBytes = Encoding.UTF8.GetBytes(
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion + 1}\r\n\r\n" +
            "[Paths]\r\nPartFolderAliases=owner\r\n");
        File.WriteAllBytes(settingsPath, originalBytes);
        var owner = new AppSettings { PartFolderAliases = "owner" };
        AppSettings candidate = owner.CreateSnapshot();
        candidate.PartFolderAliases = "candidate";

        SettingsSaveResult result = SettingsManager.TrySaveSettings(candidate, settingsPath);

        Assert.False(result.Succeeded);
        Assert.Equal("owner", owner.PartFolderAliases);
        Assert.Equal("candidate", candidate.PartFolderAliases);
        Assert.Equal(originalBytes, File.ReadAllBytes(settingsPath));
    }

    private sealed class TempDirectory : IDisposable
    {
        private TempDirectory(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public static TempDirectory Create()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "dstver-part-folder-aliases",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return new TempDirectory(path);
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
