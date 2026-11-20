using System.Collections;
using System.Reflection;
using System.Windows.Forms;
using DSTVER.Infrastructure.Localization;
using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class DstvInspectorSurfaceTests
{
    [Fact]
    public void Reader_PreservesTheResponsiveSourceTableAndAccessibleInspectionActions()
    {
        using var reader = new DSTVFileReader();
        reader.SetLines(["ST", "  sample.nc1", "BO  v  25.0  30.0"]);

        TableLayoutPanel layout = GetField<TableLayoutPanel>(reader, "layoutRoot");
        AntdUI.Table table = GetField<AntdUI.Table>(reader, "linesListView");

        Assert.Equal(2, layout.RowCount);
        Assert.Equal(2, layout.Controls.Count);
        Assert.Contains(EnumerateDescendants(reader), control => control.Name == "frameFeature" && !control.Enabled);
        Assert.Contains(EnumerateDescendants(reader), control => control.Name == "inspectionStatus" && control.AccessibleRole == AccessibleRole.StatusBar);
        Assert.Same(table, layout.Controls[0]);
        Assert.Equal(DockStyle.Fill, table.Dock);
        Assert.Equal("No DSTV lines", table.EmptyText);
        Assert.Equal(2, table.Columns.Count);
        Assert.Equal(3, Assert.IsAssignableFrom<ICollection>(table.DataSource).Count);
        Assert.Empty(EnumerateDescendants(reader).OfType<AntdUI.Input>());
    }

    [Fact]
    public void Reader_PreservesTheOptionalLineNumberColumn()
    {
        using var reader = new DSTVFileReader();
        reader.SetLines(["ST", "BO  v  25.0  30.0"]);
        AntdUI.Table table = GetField<AntdUI.Table>(reader, "linesListView");

        reader.SetLineNumbersVisible(false);
        Assert.False(table.Columns[0].Visible);
        Assert.Equal("0", table.Columns[0].Width);
        Assert.Equal(2, Assert.IsAssignableFrom<ICollection>(table.DataSource).Count);

        reader.SetLineNumbersVisible(true);
        Assert.True(table.Columns[0].Visible);
        Assert.NotEqual("0", table.Columns[0].Width);
        Assert.Equal(2, Assert.IsAssignableFrom<ICollection>(table.DataSource).Count);
    }

    [Fact]
    public void Startup_SelectsEnglishBeforeCreatingTheMainWindow()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "App",
            "Program.cs"));

        int language = source.IndexOf("AntdUiEnglishLocalizer.Configure();", StringComparison.Ordinal);
        int theme = source.IndexOf("ThemeManager.ConfigureAntdUi", StringComparison.Ordinal);
        int run = source.IndexOf("Application.Run(new MainForm())", StringComparison.Ordinal);

        Assert.True(language >= 0, "AntdUI must have an English provider before forms are created.");
        Assert.True(language < theme);
        Assert.True(theme < run);
    }

    [Theory]
    [InlineData("Undo", "Undo")]
    [InlineData("Redo", "Redo")]
    [InlineData("Cut", "Cut")]
    [InlineData("Copy", "Copy")]
    [InlineData("Paste", "Paste")]
    [InlineData("Delete", "Delete")]
    [InlineData("SelectAll", "Select All")]
    public void EnglishProvider_TranslatesEveryBuiltInEditMenuCommand(string key, string expected)
    {
        Assert.Equal(expected, AntdUiEnglishLocalizer.Instance.GetLocalizedString(key));
    }

    private static IEnumerable<Control> EnumerateDescendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control descendant in EnumerateDescendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static T GetField<T>(object owner, string name) where T : class
    {
        FieldInfo field = owner.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing field '{name}'.");
        return Assert.IsAssignableFrom<T>(field.GetValue(owner));
    }
}
