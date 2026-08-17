using System.Reflection;
using System.Text;
using System.Windows.Forms;
using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class WorkspacePartViewIntegrationTests
{
    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void WorkspacePartHeaderIconsFollowTheActiveTheme(string themeMode) =>
        RunOnStaThread(() =>
    {
        using var form = new MainForm();
        AppSettings settings = GetField<AppSettings>(form, "appSettings");
        WorkspacePartsHeader header = GetField<WorkspacePartsHeader>(form, "workspacePartsHeader");
        settings.ThemeMode = themeMode;

        GetMethod(form, "ApplyAppTheme").Invoke(form, null);

        ThemePalette expected = ThemeManager.GetContext(settings).Palette;
        string expectedStroke =
            $"#{expected.TextPrimary.R:X2}{expected.TextPrimary.G:X2}{expected.TextPrimary.B:X2}";
        Assert.Equal(expected.Card, header.GroupByButton.DefaultBack);
        Assert.Equal(expected.SoftBorder, header.GroupByButton.DefaultBorderColor);
        Assert.Contains(expectedStroke, header.GroupByButton.IconSvg, StringComparison.Ordinal);
        Assert.Contains(expectedStroke, header.SortByButton.IconSvg, StringComparison.Ordinal);
        Assert.Contains(expectedStroke, header.SortDirectionButton.IconSvg, StringComparison.Ordinal);
    });

    [Fact]
    public void MainWorkspaceGroupsSortsClearsAndRetainsSelectionAndStatusIcons() =>
        RunOnStaThread(() =>
    {
        using var form = new MainForm();
        ProjectExplorerTree tree = GetField<ProjectExplorerTree>(form, "projectTreeView");
        WorkspacePartsHeader header = GetField<WorkspacePartsHeader>(form, "workspacePartsHeader");
        ContextMenuStrip groupMenu = GetField<ContextMenuStrip>(form, "workspacePartGroupMenu");
        ContextMenuStrip sortMenu = GetField<ContextMenuStrip>(form, "workspacePartSortMenu");
        using var headerHost = new Form { ShowInTaskbar = false, Opacity = 0 };
        headerHost.Controls.Add(header);
        headerHost.Show();
        Application.DoEvents();
        Assert.True(groupMenu.ShowCheckMargin);
        Assert.True(sortMenu.ShowCheckMargin);
        MethodInfo createNode = GetMethod(form, "CreateWorkspacePartNode");
        MethodInfo applyView = GetMethod(form, "ApplyWorkspacePartView");
        MethodInfo setGroup = GetMethod(form, "SetWorkspacePartGrouping");
        MethodInfo setSort = GetMethod(form, "SetWorkspacePartSort");
        MethodInfo captureLayout = GetMethod(form, "CaptureWorkspaceLayout");

        AntdUI.TreeItem alpha = AddPart(
            form,
            tree,
            createNode,
            CreateSnapshot("alpha.nc1", codeProfile: "B", length: "10"));
        AntdUI.TreeItem zulu = AddPart(
            form,
            tree,
            createNode,
            CreateSnapshot("zulu.nc1", codeProfile: "B", length: "2"));
        AntdUI.TreeItem mike = AddPart(
            form,
            tree,
            createNode,
            CreateSnapshot("mike.nc1", codeProfile: "M", length: "30"));
        applyView.Invoke(form, [false]);

        Assert.Equal([zulu, mike, alpha], tree.PartItems);
        Assert.All(tree.PartItems, item => Assert.False(string.IsNullOrWhiteSpace(item.IconSvg)));
        tree.SelectPartItem(alpha);
        tree.SynchronizeSingleSelectionFromDisplayChange();
        tree.ApplyModifierSelection(zulu, Keys.Control, fromDrag: false);

        setGroup.Invoke(form, [WorkspacePartField.CodeProfile]);

        AntdUI.TreeItem[] groups = tree.Items.Cast<AntdUI.TreeItem>().ToArray();
        Assert.Equal(["Code Profile: B", "Code Profile: M"], groups.Select(group => group.Text));
        Assert.All(groups, group => Assert.False(group.Expand));
        Assert.Same(alpha, tree.SelectItem);
        Assert.Equal([zulu, alpha], tree.ActionSelection);
        Assert.True(header.GroupByButton.Toggle);
        Assert.True(header.ClearGroupingButton.Visible);
        Assert.Equal("Group By: Code Profile", header.GroupByButton.AccessibleName);

        groups[0].Expand = true;
        setSort.Invoke(form, [WorkspacePartField.Length]);
        header.SortDirectionButton.PerformClick();

        groups = tree.Items.Cast<AntdUI.TreeItem>().ToArray();
        Assert.True(groups[0].Expand);
        Assert.Equal([zulu, alpha], groups[0].Sub.Cast<AntdUI.TreeItem>());
        Assert.Equal("Sort By: Length", header.SortByButton.AccessibleName);
        Assert.Equal("Sort direction: Ascending", header.SortDirectionButton.AccessibleName);

        header.ClearGroupingButton.PerformClick();

        Assert.All(tree.Items.Cast<AntdUI.TreeItem>(), item => Assert.IsType<FileNode>(item.Tag));
        Assert.Equal([zulu, alpha, mike], tree.PartItems);
        Assert.False(header.GroupByButton.Toggle);
        Assert.False(header.ClearGroupingButton.Visible);
        Assert.Same(alpha, tree.SelectItem);
        Assert.Equal([zulu, alpha], tree.ActionSelection);

        WorkspaceLayoutState layout = Assert.IsType<WorkspaceLayoutState>(captureLayout.Invoke(form, null));
        Assert.Equal(string.Empty, layout.WorkspacePartGroupBy);
        Assert.Equal("Length", layout.WorkspacePartSortBy);
        Assert.False(layout.WorkspacePartSortDescending);
    });

    [Fact]
    public void SortGroupByFieldsOptionControlsOnlyGroupHeaderDirection() =>
        RunOnStaThread(() =>
    {
        using var form = new MainForm();
        ProjectExplorerTree tree = GetField<ProjectExplorerTree>(form, "projectTreeView");
        MethodInfo createNode = GetMethod(form, "CreateWorkspacePartNode");
        MethodInfo setGroup = GetMethod(form, "SetWorkspacePartGrouping");
        MethodInfo captureLayout = GetMethod(form, "CaptureWorkspaceLayout");
        MethodInfo restorePreferences = GetMethod(form, "RestoreWorkspacePartViewPreferences");
        AppSettings settings = GetField<AppSettings>(form, "appSettings");

        AddPart(form, tree, createNode, CreateSnapshot("alpha.nc1", codeProfile: "B", length: "1"));
        AddPart(form, tree, createNode, CreateSnapshot("zulu.nc1", codeProfile: "M", length: "2"));
        setGroup.Invoke(form, [WorkspacePartField.CodeProfile]);

        Assert.Equal(
            ["Code Profile: B", "Code Profile: M"],
            tree.Items.Cast<AntdUI.TreeItem>().Select(group => group.Text));
        tree.Items[0].Expand = true;

        settings.SortGroupByFields = true;
        WorkspaceLayoutState layout = Assert.IsType<WorkspaceLayoutState>(
            captureLayout.Invoke(form, null));
        restorePreferences.Invoke(form, [layout]);

        Assert.Equal(
            ["Code Profile: M", "Code Profile: B"],
            tree.Items.Cast<AntdUI.TreeItem>().Select(group => group.Text));
        Assert.False(tree.Items[0].Expand);
        Assert.True(tree.Items[1].Expand);
    });

    [Fact]
    public void ReapplyingWorkspaceViewReusesImmutableSnapshotMetadata() =>
        RunOnStaThread(() =>
    {
        using var form = new MainForm();
        ProjectExplorerTree tree = GetField<ProjectExplorerTree>(form, "projectTreeView");
        MethodInfo createNode = GetMethod(form, "CreateWorkspacePartNode");
        MethodInfo applyView = GetMethod(form, "ApplyWorkspacePartView");
        var fileNode = new FileNode(
            CreateSnapshot("cached.nc1", codeProfile: "I", length: "1234"));
        AntdUI.TreeItem item = Assert.IsType<AntdUI.TreeItem>(
            createNode.Invoke(form, [fileNode]));
        tree.AddPartItem(item);

        applyView.Invoke(form, [false]);
        Dictionary<FileNode, WorkspacePartMetadata> metadata =
            GetField<Dictionary<FileNode, WorkspacePartMetadata>>(
                form,
                "workspacePartMetadata");
        WorkspacePartMetadata first = metadata[fileNode];

        applyView.Invoke(form, [false]);

        Assert.Same(first, metadata[fileNode]);
        Assert.Equal("I", metadata[fileNode].CodeProfile);
        Assert.Equal("1234", metadata[fileNode].Length);
    });

    [Fact]
    public void FinalizedGroupedImportBatchRebuildsOnceIntoGroupsAndPreservesSelection() =>
        RunOnStaThread(() =>
    {
        using var form = new MainForm();
        ProjectExplorerTree tree = GetField<ProjectExplorerTree>(form, "projectTreeView");
        MethodInfo createNode = GetMethod(form, "CreateWorkspacePartNode");
        MethodInfo setGroup = GetMethod(form, "SetWorkspacePartGrouping");
        MethodInfo finalizeBatch = GetMethod(form, "FinalizeWorkspacePartImportBatch");
        AntdUI.TreeItem alpha = AddPart(
            form,
            tree,
            createNode,
            CreateSnapshot("alpha.nc1", codeProfile: "B", length: "10"));
        setGroup.Invoke(form, [WorkspacePartField.CodeProfile]);
        tree.Items[0].Expand = true;
        tree.SelectPartItem(alpha);

        AntdUI.TreeItem zulu = AddPart(
            form,
            tree,
            createNode,
            CreateSnapshot("zulu.nc1", codeProfile: "M", length: "20"));
        AntdUI.TreeItem beta = AddPart(
            form,
            tree,
            createNode,
            CreateSnapshot("beta.nc1", codeProfile: "B", length: "30"));
        Assert.Contains(tree.Items.Cast<AntdUI.TreeItem>(), item => ReferenceEquals(item, zulu));
        Assert.Contains(tree.Items.Cast<AntdUI.TreeItem>(), item => ReferenceEquals(item, beta));

        finalizeBatch.Invoke(form, [new AntdUI.TreeItem[] { zulu, beta }]);

        AntdUI.TreeItem[] groups = tree.Items.Cast<AntdUI.TreeItem>().ToArray();
        Assert.Equal(["Code Profile: B", "Code Profile: M"], groups.Select(group => group.Text));
        Assert.All(groups, group => Assert.IsNotType<FileNode>(group.Tag));
        Assert.Equal([beta, alpha], groups[0].Sub.Cast<AntdUI.TreeItem>());
        Assert.Equal([zulu], groups[1].Sub.Cast<AntdUI.TreeItem>());
        Assert.True(groups[0].Expand);
        Assert.False(groups[1].Expand);
        Assert.Same(alpha, tree.SelectItem);
        Assert.Equal([beta, alpha, zulu], tree.PartItems);
    });

    private static AntdUI.TreeItem AddPart(
        MainForm form,
        ProjectExplorerTree tree,
        MethodInfo createNode,
        SourceSnapshot snapshot)
    {
        var fileNode = new FileNode(snapshot);
        AntdUI.TreeItem item = Assert.IsType<AntdUI.TreeItem>(
            createNode.Invoke(form, [fileNode]));
        tree.AddPartItem(item);
        return item;
    }

    private static SourceSnapshot CreateSnapshot(
        string filename,
        string codeProfile,
        string length)
    {
        string[] lines = Enumerable.Repeat(string.Empty, 26).ToArray();
        lines[0] = "ST";
        lines[9] = codeProfile;
        lines[10] = length;
        return SourceSnapshot.FromBytes(
            Path.Combine(Path.GetTempPath(), "dstver-workspace-view", filename),
            Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
    }

    private static T GetField<T>(object target, string name) where T : class =>
        Assert.IsType<T>(target.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target));

    private static MethodInfo GetMethod(object target, string name) =>
        Assert.IsAssignableFrom<MethodInfo>(target.GetType().GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic));

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER Workspace Parts view integration test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        if (failure is not null)
        {
            throw new AggregateException(failure);
        }
    }
}
