using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class PartsListTableIntegrationTests
{
    [Fact]
    public void AntdTableCellRectanglesRemainInContentCoordinatesAndHitTestTracksScroll() =>
        RunOnStaThread(() =>
    {
        using var host = new Form { ClientSize = new Size(640, 320), ShowInTaskbar = false };
        using var table = new AntdUI.Table
        {
            Dock = DockStyle.Fill,
            FixedHeader = true,
            RowHeight = 28,
            RowHeightHeader = 34,
            DataSource = Enumerable.Range(1, 100)
                .Select(index => new DiagnosticRow($"Part {index:000}"))
                .ToArray()
        };
        table.Columns.Add(new AntdUI.Column(nameof(DiagnosticRow.Name), "Name") { Width = "400" });
        host.Controls.Add(table);
        host.Opacity = 0;
        host.Show();
        Application.DoEvents();
        host.PerformLayout();
        table.LoadLayout();
        Application.DoEvents();

        Rectangle beforeRow1 = table.CellRectangle(1, 0);
        Rectangle beforeRow15 = table.CellRectangle(15, 0);
        Rectangle fixedHeader = table.CellRectangle(0, 0);
        int maximum = table.ScrollBar.MaxY;
        table.ScrollBar.ValueY = Math.Min(maximum, table.RowHeight.GetValueOrDefault(28) * 9);
        table.Refresh();
        Rectangle afterRow1 = table.CellRectangle(1, 0);
        Rectangle afterRow15 = table.CellRectangle(15, 0);
        int targetClientY = afterRow15.Top - table.ScrollBar.ValueY + (afterRow15.Height / 2);
        int hit = PartsListViewLogic.HitTestVerticallyScrolledRow(
            targetClientY,
            table.ScrollBar.ValueY,
            rowCount: 100,
            row => table.CellRectangle(row, 0));
        int headerClientY = fixedHeader.Top + (fixedHeader.Height / 2);
        host.Hide();

        Assert.True(maximum > 0,
            $"Expected scrolling. before1={beforeRow1}; before15={beforeRow15}; max={maximum}");
        Assert.Equal(beforeRow1, afterRow1);
        Assert.Equal(beforeRow15, afterRow15);
        Assert.Equal(15, hit);
        Assert.True(PartsListViewLogic.IsWithinFixedHeader(headerClientY, fixedHeader));
    });

    [Fact]
    public void PartsListImportRequiresSelectionAndOtherAccessibleCommandsDispatch()
    {
        string testRoot = Path.Combine(Path.GetTempPath(), $"dstver-parts-actions-{Guid.NewGuid():N}");
        Directory.CreateDirectory(testRoot);
        using var iniScope = SettingsManager.UseIniDirectoryForTests(testRoot);
        string configPath = Path.Combine(testRoot, "settings.ini");
        string missingPartsPath = Path.Combine(testRoot, "missing-parts-folder");
        try
        {
            using var form = new PartsListForm(
                new AppSettings { PartsPath = missingPartsPath },
                configPath);
            AntdUI.Button import = GetField<AntdUI.Button>(form, "importButton");
            AntdUI.Button columns = GetField<AntdUI.Button>(form, "columnsButton");
            AntdUI.Button bestFit = GetField<AntdUI.Button>(form, "bestFitButton");
            AntdUI.Button clearFilters = GetField<AntdUI.Button>(form, "clearFiltersButton");
            AntdUI.Button browse = GetField<AntdUI.Button>(form, "browsePartsPathButton");
            AntdUI.Button refresh = GetField<AntdUI.Button>(form, "refreshButton");
            AntdUI.Input pathInput = GetField<AntdUI.Input>(form, "partsPathInput");
            Label banner = GetField<Label>(form, "bannerLabel");

            foreach (AntdUI.Button button in new[] { import, columns, bestFit, clearFilters, browse, refresh })
            {
                Assert.Equal(!ReferenceEquals(button, import), button.Enabled);
                Assert.Equal(AccessibleRole.PushButton, button.AccessibleRole);
                Assert.False(string.IsNullOrWhiteSpace(button.AccessibleName));
            }

            RaiseClick(import);
            Assert.Contains("Select one or more rows", banner.Text, StringComparison.Ordinal);

            pathInput.Text = missingPartsPath;
            RaiseClick(refresh);
            Assert.Contains("does not exist", banner.Text, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(testRoot, recursive: true);
        }
    }

    [Fact]
    public void DisposingPartsListStopsItsOwnedUiTimers()
    {
        string testRoot = Path.Combine(Path.GetTempPath(), $"dstver-parts-timers-{Guid.NewGuid():N}");
        Directory.CreateDirectory(testRoot);
        using var iniScope = SettingsManager.UseIniDirectoryForTests(testRoot);
        try
        {
            string missingPartsPath = Path.Combine(testRoot, "missing-parts-folder");
            var form = new PartsListForm(
                new AppSettings { PartsPath = missingPartsPath },
                Path.Combine(testRoot, "settings.ini"));
            System.Windows.Forms.Timer banner = GetField<System.Windows.Forms.Timer>(form, "bannerTimer");
            System.Windows.Forms.Timer filterLayout = GetField<System.Windows.Forms.Timer>(form, "filterLayoutTimer");
            banner.Start();
            filterLayout.Start();

            form.Dispose();

            Assert.False(banner.Enabled);
            Assert.False(filterLayout.Enabled);
        }
        finally
        {
            Directory.Delete(testRoot, recursive: true);
        }
    }

    private static T GetField<T>(object instance, string name) where T : class =>
        Assert.IsType<T>(instance.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(instance));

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
            Name = "DSTVER Parts List AntdUI integration test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "STA UI test did not complete within 15 seconds.");
        if (failure is not null)
        {
            throw new AggregateException("STA UI test failed.", failure);
        }
    }

    private static void RaiseClick(Control control) => control.GetType()
        .GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(control, [EventArgs.Empty]);

    private sealed record DiagnosticRow(string Name);
}
