using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class PartsListAliasIntegrationTests
{
    [Fact]
    public void AliasToolbarUsesRequestedOrderAndCheckboxActivationWithoutChangingDefaultFolder() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAlias(folders);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);

        Assert.Equal(FormBorderStyle.Sizable, form.FormBorderStyle);
        Assert.True(form.ShowIcon);
        Assert.True(form.MinimizeBox);
        Assert.True(form.MaximizeBox);
        Assert.NotNull(form.Icon);

        TableLayoutPanel commandBar = GetField<TableLayoutPanel>(form, "commandBar");
        FlowLayoutPanel commandStrip = GetField<FlowLayoutPanel>(form, "commandStrip");
        FlowLayoutPanel aliasStrip = GetField<FlowLayoutPanel>(form, "aliasStrip");
        AntdUI.Checkbox useAlias = GetField<AntdUI.Checkbox>(form, "useAliasCheckBox");
        AntdUI.Select aliasSelect = GetField<AntdUI.Select>(form, "aliasSelect");
        AntdUI.Button addAlias = GetField<AntdUI.Button>(form, "addAliasButton");
        AntdUI.Button deleteAlias = GetField<AntdUI.Button>(form, "deleteAliasButton");
        AntdUI.Input pathInput = GetField<AntdUI.Input>(form, "partsPathInput");

        Assert.Equal(0, commandBar.GetPositionFromControl(commandStrip).Column);
        Assert.Equal(1, commandBar.GetPositionFromControl(aliasStrip).Column);
        Assert.Equal(FlowDirection.RightToLeft, aliasStrip.FlowDirection);
        Assert.Equal("Use Alias", useAlias.Text);
        Assert.Equal("+", addAlias.Text);
        Assert.Equal("-", deleteAlias.Text);
        Assert.Equal(0, useAlias.TabIndex);
        Assert.Equal(1, aliasSelect.TabIndex);
        Assert.Equal(2, addAlias.TabIndex);
        Assert.Equal(3, deleteAlias.TabIndex);
        Assert.True(useAlias.Left < aliasSelect.Left);
        Assert.True(aliasSelect.Left < addAlias.Left);
        Assert.True(addAlias.Left < deleteAlias.Left);
        Assert.False(useAlias.Checked);
        Assert.Equal(0, aliasSelect.SelectedIndex);
        Assert.Equal(folders.DefaultFolder, pathInput.Text);

        useAlias.Checked = true;
        WaitForPartsLoad(form);

        Assert.True(useAlias.Checked);
        Assert.Equal(folders.AliasFolder, pathInput.Text);
        Assert.Equal(folders.AliasFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal(folders.DefaultFolder, settings.PartsPath);
        Assert.False(pathInput.Enabled);
        Assert.Equal("alias-part.nc1", GetOnlyLoadedFileName(form));

        useAlias.Checked = false;
        WaitForPartsLoad(form);

        Assert.False(useAlias.Checked);
        Assert.Equal(folders.DefaultFolder, pathInput.Text);
        Assert.Equal(folders.DefaultFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.True(pathInput.Enabled);
        Assert.Equal("default-part.nc1", GetOnlyLoadedFileName(form));
    });

    [Fact]
    public void SelectingDropdownWhileUncheckedDoesNotLoadUntilUseAliasIsChecked() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAliases(folders);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        AntdUI.Select aliasSelect = GetField<AntdUI.Select>(form, "aliasSelect");

        aliasSelect.SelectedIndex = 1;
        Application.DoEvents();

        Assert.Equal(folders.DefaultFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal("default-part.nc1", GetOnlyLoadedFileName(form));

        GetField<AntdUI.Checkbox>(form, "useAliasCheckBox").Checked = true;
        WaitForPartsLoad(form);

        Assert.Equal(folders.SecondAliasFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal("second-alias-part.nc1", GetOnlyLoadedFileName(form));
    });

    [Fact]
    public void ImportFromActiveAliasUsesAliasFolderAndDoubleClickKeepsPartsListOpen() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAlias(folders);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        GetField<AntdUI.Checkbox>(form, "useAliasCheckBox").Checked = true;
        WaitForPartsLoad(form);

        AntdUI.Table table = GetField<AntdUI.Table>(form, "partsGridView");
        table.SelectedIndexs = [1];
        Application.DoEvents();
        IReadOnlyList<string>? imported = null;
        form.FilesImported += paths => imported = paths;

        InvokePrivate(form, "PartsGridView_DoubleClick", table, EventArgs.Empty);
        Application.DoEvents();

        Assert.NotNull(imported);
        Assert.Equal(
            [Path.Combine(folders.AliasFolder, "alias-part.nc1")],
            imported,
            StringComparer.OrdinalIgnoreCase);
        Assert.True(form.Visible);
        Assert.False(form.IsDisposed);
    });

    [Fact]
    public void ImportUsesTheSelectedRecordsAfterTheTableIsSorted() => RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        string[] files = ["alpha.nc1", "middle.nc1", "zulu.nc1"];
        foreach (string file in files)
        {
            File.Copy(Path.Combine(folders.AliasFolder, "alias-part.nc1"), Path.Combine(folders.DefaultFolder, file));
        }
        using PartsListForm form = ShowHiddenForm(CreateSettingsWithAlias(folders), folders.SettingsPath);
        AntdUI.Table table = GetField<AntdUI.Table>(form, "partsGridView");
        object[] sortedRecords = ((IEnumerable)table.DataSource!).Cast<object>()
            .OrderByDescending(row => row.GetType().GetProperty("FileName")!.GetValue(row) as string,
                StringComparer.OrdinalIgnoreCase)
            .ToArray();
        table.SetSortList(sortedRecords);
        table.SelectedIndexs = [1, 4];
        Application.DoEvents();
        IReadOnlyList<string>? imported = null;
        form.FilesImported += paths => imported = paths;

        InvokePrivate(form, "ImportSelectedFile", table, EventArgs.Empty);

        Assert.NotNull(imported);
        Assert.Equal(
            [Path.Combine(folders.DefaultFolder, "zulu.nc1"), Path.Combine(folders.DefaultFolder, "alpha.nc1")],
            imported, StringComparer.OrdinalIgnoreCase);
        Assert.Equal("Selected: 2", GetField<Label>(form, "footerSelectionLabel").Text);
    });

    [Theory]
    [InlineData(8, "Compact")]
    [InlineData(18, "Compact")]
    [InlineData(8, "Comfortable")]
    [InlineData(18, "Comfortable")]
    public void AliasControlsRemainVisibleAndOrderedAtMinimumWindowWidth(
        int fontSize,
        string density) => RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAlias(folders);
        settings.FontSize = fontSize;
        settings.UiDensity = density;
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        form.WindowState = FormWindowState.Normal;
        form.Size = form.MinimumSize;
        Application.DoEvents();

        FlowLayoutPanel aliasStrip = GetField<FlowLayoutPanel>(form, "aliasStrip");
        Control[] controls =
        [
            GetField<AntdUI.Checkbox>(form, "useAliasCheckBox"),
            GetField<AntdUI.Select>(form, "aliasSelect"),
            GetField<AntdUI.Button>(form, "addAliasButton"),
            GetField<AntdUI.Button>(form, "deleteAliasButton")
        ];

        foreach (Control control in controls)
        {
            Assert.True(control.Visible);
            Assert.True(control.Left >= 0, $"{control.AccessibleName} starts at {control.Left}.");
            Assert.True(
                control.Right <= aliasStrip.ClientSize.Width,
                $"{control.AccessibleName} ends at {control.Right}; client width is {aliasStrip.ClientSize.Width}.");
            Assert.True(control.Height >= control.Font.Height);
        }
        Assert.True(controls[0].Left < controls[1].Left);
        Assert.True(controls[1].Left < controls[2].Left);
        Assert.True(controls[2].Left < controls[3].Left);
        Size useAliasCaption = TextRenderer.MeasureText(
            controls[0].Text,
            controls[0].Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        Assert.True(
            controls[0].Width >= useAliasCaption.Width + controls[0].Font.Height,
            $"Use Alias width {controls[0].Width} must fit caption {useAliasCaption.Width} " +
            $"and its checkbox indicator at {fontSize} pt {density} density.");
    });

    [Fact]
    public void CreatingAliasPersistsAcrossRestartWithoutReplacingPersistedDefaultFolder() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        var settings = new AppSettings { PartsPath = folders.DefaultFolder };
        Assert.True(SettingsManager.TrySaveSettings(settings, folders.SettingsPath).Succeeded);

        using (var form = new PartsListForm(settings, folders.SettingsPath))
        {
            Assert.True(form.TryAddAlias("Shop 2", folders.AliasFolder));
        }

        SettingsLoadResult afterCreate = SettingsManager.LoadSettingsWithDiagnostics(
            folders.SettingsPath);
        Assert.Equal(folders.DefaultFolder, afterCreate.Settings.PartsPath);
        PartFolderAlias savedAlias = Assert.Single(
            PartFolderAliasCatalog.Parse(afterCreate.Settings.PartFolderAliases).Aliases);
        Assert.Equal("Shop 2", savedAlias.Name);

        using PartsListForm restored = ShowHiddenForm(afterCreate.Settings, folders.SettingsPath);
        GetField<AntdUI.Checkbox>(restored, "useAliasCheckBox").Checked = true;
        WaitForPartsLoad(restored);
        Assert.Equal(folders.AliasFolder, GetField<string>(restored, "loadedPartsPath"));

        GetField<AntdUI.Checkbox>(restored, "useAliasCheckBox").Checked = false;
        WaitForPartsLoad(restored);
        Assert.Equal(folders.DefaultFolder, GetField<string>(restored, "loadedPartsPath"));
        Assert.Equal(
            folders.DefaultFolder,
            SettingsManager.LoadSettingsWithDiagnostics(folders.SettingsPath).Settings.PartsPath);
    });

    [Fact]
    public void FailedAtomicAliasSaveLeavesLiveDropdownSettingsAndFileUnchanged() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        byte[] original = WriteFutureSchemaSettings(folders.SettingsPath, folders.DefaultFolder);
        var settings = new AppSettings { PartsPath = folders.DefaultFolder };
        using var form = new PartsListForm(settings, folders.SettingsPath);

        bool added = form.TryAddAlias("Shop 2", folders.AliasFolder);

        Assert.False(added);
        Assert.Empty(settings.PartFolderAliases);
        Assert.Equal(original, File.ReadAllBytes(folders.SettingsPath));
        Assert.Empty(GetField<AntdUI.Select>(form, "aliasSelect").Items);
        Assert.False(GetField<AntdUI.Button>(form, "deleteAliasButton").Enabled);
        Assert.Contains(
            "could not be saved",
            GetField<Label>(form, "bannerLabel").Text,
            StringComparison.OrdinalIgnoreCase);
    });

    [Fact]
    public void FailedActiveAliasSwitchRestoresPreviousSelectionRowsAndImportPath() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAliases(folders);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        AntdUI.Select aliasSelect = GetField<AntdUI.Select>(form, "aliasSelect");
        GetField<AntdUI.Checkbox>(form, "useAliasCheckBox").Checked = true;
        WaitForPartsLoad(form);
        Directory.Delete(folders.SecondAliasFolder, recursive: true);

        aliasSelect.SelectedIndex = 1;
        WaitForPartsLoad(form);

        Assert.Equal(0, aliasSelect.SelectedIndex);
        Assert.True(GetField<AntdUI.Checkbox>(form, "useAliasCheckBox").Checked);
        Assert.Equal(folders.AliasFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal("alias-part.nc1", GetOnlyLoadedFileName(form));
        Assert.Equal(folders.DefaultFolder, settings.PartsPath);
    });

    [Fact]
    public void DeletingInactiveAliasPersistsAndNeverTouchesItsFolderOrSourceFiles() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAliases(folders);
        Assert.True(SettingsManager.TrySaveSettings(settings, folders.SettingsPath).Succeeded);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);

        bool deleted = WaitForTask(form.TryDeleteAliasAsync("Second shop"));

        Assert.True(deleted);
        Assert.True(Directory.Exists(folders.SecondAliasFolder));
        Assert.True(File.Exists(Path.Combine(folders.SecondAliasFolder, "second-alias-part.nc1")));
        Assert.Equal(folders.DefaultFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Single(PartFolderAliasCatalog.Parse(settings.PartFolderAliases).Aliases);
        Assert.Single(PartFolderAliasCatalog.Parse(
            SettingsManager.LoadSettingsWithDiagnostics(folders.SettingsPath)
                .Settings.PartFolderAliases).Aliases);
    });

    [Fact]
    public void DeletingActiveAliasTurnsUseAliasOffAndLoadsDefaultFolder() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAlias(folders);
        Assert.True(SettingsManager.TrySaveSettings(settings, folders.SettingsPath).Succeeded);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        GetField<AntdUI.Checkbox>(form, "useAliasCheckBox").Checked = true;
        WaitForPartsLoad(form);

        bool deleted = WaitForTask(form.TryDeleteAliasAsync("Shop 2"));

        Assert.True(deleted);
        Assert.False(GetField<AntdUI.Checkbox>(form, "useAliasCheckBox").Checked);
        Assert.Empty(GetField<AntdUI.Select>(form, "aliasSelect").Items);
        Assert.Equal(folders.DefaultFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal("default-part.nc1", GetOnlyLoadedFileName(form));
        Assert.True(File.Exists(Path.Combine(folders.AliasFolder, "alias-part.nc1")));
    });

    [Fact]
    public void FailedAtomicDeleteLeavesAliasDropdownSettingsAndFileUnchanged() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        AppSettings settings = CreateSettingsWithAlias(folders);
        byte[] original = WriteFutureSchemaSettings(folders.SettingsPath, folders.DefaultFolder);
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);

        bool deleted = WaitForTask(form.TryDeleteAliasAsync("Shop 2"));

        Assert.False(deleted);
        Assert.Single(GetField<AntdUI.Select>(form, "aliasSelect").Items);
        Assert.Single(PartFolderAliasCatalog.Parse(settings.PartFolderAliases).Aliases);
        Assert.Equal(original, File.ReadAllBytes(folders.SettingsPath));
        Assert.Contains(
            "No changes were made",
            GetField<Label>(form, "bannerLabel").Text,
            StringComparison.OrdinalIgnoreCase);
    });

    [Fact]
    public void RefreshShowsMainFormStyleProgressAndRestoresPathControlsAfterCompletion() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        var settings = new AppSettings { PartsPath = folders.DefaultFolder };
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);

        Task<bool> refresh = form.RefreshPartsFromPathAsync();

        Assert.True(GetField<bool>(form, "partsLoadInProgress"));
        Assert.True(GetField<Panel>(form, "partsLoadingPanel").Visible);
        Assert.True(GetField<AntdUI.Progress>(form, "partsLoadingProgress").Loading);
        Assert.False(GetField<AntdUI.Input>(form, "partsPathInput").Enabled);

        Assert.True(WaitForTask(refresh));
        Assert.False(GetField<bool>(form, "partsLoadInProgress"));
        Assert.False(GetField<Panel>(form, "partsLoadingPanel").Visible);
        Assert.True(GetField<AntdUI.Input>(form, "partsPathInput").Enabled);
        Assert.Equal("default-part.nc1", GetOnlyLoadedFileName(form));
    });

    [Fact]
    public void InitialFolderPopulationStartsAfterShownAndUsesLoadingProgress() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        var settings = new AppSettings { PartsPath = folders.DefaultFolder };
        using var form = new PartsListForm(settings, folders.SettingsPath)
        {
            Opacity = 0,
            ShowInTaskbar = false
        };

        Assert.Empty(Assert.IsAssignableFrom<IList>(GetField<object>(form, "allRows")));
        Assert.Equal(string.Empty, GetField<string>(form, "loadedPartsPath"));
        Assert.False(GetField<bool>(form, "partsLoadInProgress"));

        form.Show();

        Assert.True(GetField<bool>(form, "partsLoadInProgress"));
        Assert.True(GetField<Panel>(form, "partsLoadingPanel").Visible);
        Assert.True(GetField<AntdUI.Progress>(form, "partsLoadingProgress").Loading);
        WaitForPartsLoad(form);

        Assert.Equal(folders.DefaultFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal("default-part.nc1", GetOnlyLoadedFileName(form));
        Assert.False(GetField<Panel>(form, "partsLoadingPanel").Visible);
    });

    [Fact]
    public void SettingsPathReloadUsesProgressAndNewestRequestWins() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        var settings = new AppSettings { PartsPath = folders.DefaultFolder };
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        Task<bool> supersededRefresh = form.RefreshPartsFromPathAsync();
        AppSettings replacement = settings.CreateSnapshot();
        replacement.PartsPath = folders.SecondAliasFolder;

        Task settingsReload = form.ApplySettingsAsync(replacement);

        Assert.True(GetField<bool>(form, "partsLoadInProgress"));
        Assert.True(GetField<Panel>(form, "partsLoadingPanel").Visible);
        WaitForTask(settingsReload);
        _ = WaitForTask(supersededRefresh);
        Assert.Equal(folders.SecondAliasFolder, GetField<string>(form, "loadedPartsPath"));
        Assert.Equal("second-alias-part.nc1", GetOnlyLoadedFileName(form));
        Assert.False(GetField<Panel>(form, "partsLoadingPanel").Visible);
    });

    [Fact]
    public void NewerInvalidSettingsPathCancelsOlderScanWithoutStaleCommit() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        var settings = new AppSettings { PartsPath = folders.DefaultFolder };
        using PartsListForm form = ShowHiddenForm(settings, folders.SettingsPath);
        Task<bool> supersededRefresh = form.RefreshPartsFromPathAsync();
        AppSettings invalidReplacement = settings.CreateSnapshot();
        invalidReplacement.PartsPath = Path.Combine(
            folders.DefaultFolder,
            "folder-that-does-not-exist");

        Task invalidSettingsReload = form.ApplySettingsAsync(invalidReplacement);

        WaitForTask(invalidSettingsReload);
        Assert.False(WaitForTask(supersededRefresh));
        Assert.Equal(string.Empty, GetField<string>(form, "loadedPartsPath"));
        Assert.Empty(Assert.IsAssignableFrom<IList>(GetField<object>(form, "allRows")));
        Assert.Contains(
            "does not exist",
            GetField<Label>(form, "bannerLabel").Text,
            StringComparison.OrdinalIgnoreCase);
    });

    [Fact]
    public void ClosingDuringFolderLoadCancelsWithoutLateCommit() =>
        RunOnStaThread(() =>
    {
        using TempPartsFolders folders = TempPartsFolders.Create();
        var form = new PartsListForm(
            new AppSettings { PartsPath = folders.DefaultFolder },
            folders.SettingsPath)
        {
            Opacity = 0,
            ShowInTaskbar = false
        };
        form.Show();
        Task<bool> refresh = form.RefreshPartsFromPathAsync();

        form.Close();
        form.Dispose();

        Assert.False(WaitForTask(refresh));
        Assert.True(form.IsDisposed);
    });

    [Fact]
    public void DeleteButtonUsesExplicitYesNoConfirmationAndSourceSafetyCopy()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "PartsListForm.cs"));

        Assert.Contains("ThemedDialog.Confirm(", source, StringComparison.Ordinal);
        Assert.Contains("\"Yes\"", source, StringComparison.Ordinal);
        Assert.Contains("\"No\"", source, StringComparison.Ordinal);
        Assert.Contains("source files remain on disk", source, StringComparison.Ordinal);
    }

    private static AppSettings CreateSettingsWithAlias(TempPartsFolders folders)
    {
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;
        Assert.True(catalog.TryAdd("Shop 2", folders.AliasFolder, out _, out string error), error);
        return new AppSettings
        {
            PartsPath = folders.DefaultFolder,
            PartFolderAliases = catalog.Serialize()
        };
    }

    private static AppSettings CreateSettingsWithAliases(TempPartsFolders folders)
    {
        PartFolderAliasCatalog catalog = PartFolderAliasCatalog.Empty;
        Assert.True(catalog.TryAdd("Shop 2", folders.AliasFolder, out _, out string firstError), firstError);
        Assert.True(catalog.TryAdd(
            "Second shop",
            folders.SecondAliasFolder,
            out _,
            out string secondError),
            secondError);
        return new AppSettings
        {
            PartsPath = folders.DefaultFolder,
            PartFolderAliases = catalog.Serialize()
        };
    }

    private static byte[] WriteFutureSchemaSettings(string path, string defaultFolder)
    {
        byte[] original = System.Text.Encoding.UTF8.GetBytes(
            $"[Metadata]\r\nSchemaVersion={SettingsSchema.CurrentVersion + 1}\r\n\r\n" +
            $"[Paths]\r\nPartsPath={defaultFolder}\r\n");
        File.WriteAllBytes(path, original);
        return original;
    }

    private static PartsListForm ShowHiddenForm(AppSettings settings, string settingsPath)
    {
        var form = new PartsListForm(settings, settingsPath)
        {
            Opacity = 0,
            ShowInTaskbar = false
        };
        form.Show();
        WaitForPartsLoad(form);
        return form;
    }

    private static void WaitForPartsLoad(PartsListForm form)
    {
        var stopwatch = Stopwatch.StartNew();
        do
        {
            Application.DoEvents();
            if (!GetField<bool>(form, "partsLoadInProgress") &&
                !GetField<bool>(form, "aliasOperationInProgress"))
            {
                Application.DoEvents();
                return;
            }
            Thread.Sleep(1);
        }
        while (stopwatch.Elapsed < TimeSpan.FromSeconds(15));

        throw new TimeoutException("Parts List folder load did not complete within 15 seconds.");
    }

    private static T WaitForTask<T>(Task<T> task)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!task.IsCompleted && stopwatch.Elapsed < TimeSpan.FromSeconds(15))
        {
            Application.DoEvents();
            Thread.Sleep(1);
        }
        Assert.True(task.IsCompleted, "Parts List task did not complete within 15 seconds.");
        Application.DoEvents();
        return task.GetAwaiter().GetResult();
    }

    private static void WaitForTask(Task task)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!task.IsCompleted && stopwatch.Elapsed < TimeSpan.FromSeconds(15))
        {
            Application.DoEvents();
            Thread.Sleep(1);
        }
        Assert.True(task.IsCompleted, "Parts List task did not complete within 15 seconds.");
        Application.DoEvents();
        task.GetAwaiter().GetResult();
    }

    private static string GetOnlyLoadedFileName(PartsListForm form)
    {
        IList rows = Assert.IsAssignableFrom<IList>(GetField<object>(form, "allRows"));
        object row = Assert.Single(rows.Cast<object>());
        return Assert.IsType<string>(row.GetType()
            .GetProperty("FileName", BindingFlags.Instance | BindingFlags.Public)!
            .GetValue(row));
    }

    private static T GetField<T>(object instance, string name)
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing {name} field.");
        return (T)field.GetValue(instance)!;
    }

    private static void InvokePrivate(object instance, string name, params object?[] arguments)
    {
        MethodInfo method = instance.GetType().GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing {name} method.");
        method.Invoke(instance, arguments);
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            string isolatedIniRoot = Path.Combine(
                Path.GetTempPath(),
                $"dstver-parts-alias-ini-{Guid.NewGuid():N}");
            try
            {
                using IDisposable iniScope = SettingsManager.UseIniDirectoryForTests(
                    isolatedIniRoot);
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(isolatedIniRoot))
                    {
                        Directory.Delete(isolatedIniRoot, recursive: true);
                    }
                }
                catch (Exception cleanupException)
                {
                    failure ??= cleanupException;
                }
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER Parts List alias integration test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(
            thread.Join(TimeSpan.FromSeconds(45)),
            "STA Parts List alias integration test did not complete within 45 seconds.");
        if (failure is not null)
        {
            throw new AggregateException("STA alias integration test failed.", failure);
        }
    }

    private sealed class TempPartsFolders : IDisposable
    {
        private TempPartsFolders(
            string root,
            string defaultFolder,
            string aliasFolder,
            string secondAliasFolder)
        {
            Root = root;
            DefaultFolder = defaultFolder;
            AliasFolder = aliasFolder;
            SecondAliasFolder = secondAliasFolder;
            SettingsPath = Path.Combine(root, "settings.ini");
        }

        public string Root { get; }
        public string DefaultFolder { get; }
        public string AliasFolder { get; }
        public string SecondAliasFolder { get; }
        public string SettingsPath { get; }

        public static TempPartsFolders Create()
        {
            string root = Path.Combine(
                Path.GetTempPath(),
                $"dstver-parts-alias-integration-{Guid.NewGuid():N}");
            string defaultFolder = Directory.CreateDirectory(Path.Combine(root, "default")).FullName;
            string aliasFolder = Directory.CreateDirectory(Path.Combine(root, "shop-2")).FullName;
            string secondAliasFolder = Directory.CreateDirectory(Path.Combine(root, "shop-3")).FullName;
            WritePart(Path.Combine(defaultFolder, "default-part.nc1"));
            WritePart(Path.Combine(aliasFolder, "alias-part.nc1"));
            WritePart(Path.Combine(secondAliasFolder, "second-alias-part.nc1"));
            return new TempPartsFolders(root, defaultFolder, aliasFolder, secondAliasFolder);
        }

        private static void WritePart(string path) => File.WriteAllLines(
            path,
            Enumerable.Range(1, 24).Select(index => $"Field {index}"));

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
