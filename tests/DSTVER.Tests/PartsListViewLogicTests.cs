using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class PartsListViewLogicTests
{
    [Fact]
    public void FiltersAreCaseInsensitiveAndIgnoreHiddenColumns()
    {
        PartsListFilter[] filters =
        [
            new("Profile", true, " iPe "),
            new("Steel", false, "does-not-match")
        ];
        var values = new Dictionary<string, string>
        {
            ["Profile"] = "IPE 200",
            ["Steel"] = "S355"
        };

        Assert.True(PartsListViewLogic.MatchesFilters(filters, key => values[key]));
        Assert.False(PartsListViewLogic.MatchesFilters(
            [new PartsListFilter("Profile", true, "HEA")],
            key => values[key]));
    }

    [Fact]
    public void SavedColumnOrderIsRestoredAndNewColumnsRemainStable()
    {
        string[] columns = ["FileName", "DateCreated", "Profile", "Length"];
        var saved = new Dictionary<string, (int DisplayIndex, int Width)>
        {
            ["Profile"] = (0, 150),
            ["FileName"] = (1, 180),
            ["DateCreated"] = (2, 150)
        };

        Assert.Equal(
            ["Profile", "FileName", "DateCreated", "Length"],
            PartsListViewLogic.OrderBySavedDisplayIndex(columns, key => key, saved));
    }

    [Fact]
    public void OneBasedRealIndicesMapMultiSelectionAfterTableSorting()
    {
        string[] originalRows = ["A.nc1", "B.nc1", "C.nc1"];

        IReadOnlyList<string> selected = PartsListViewLogic.ResolveSelectedRows(originalRows, [3, 1, 3, 0, 99]);

        Assert.Equal(["C.nc1", "A.nc1"], selected);
    }

    [Fact]
    public void VisibleIndexControlsFilterAndPersistedColumnOrderAfterDrag()
    {
        var columns = new[]
        {
            (Key: "FileName", VisibleIndex: 2),
            (Key: "DateCreated", VisibleIndex: 0),
            (Key: "Profile", VisibleIndex: 1),
            (Key: "Hidden", VisibleIndex: -1)
        };

        IReadOnlyList<(string Key, int VisibleIndex)> ordered = PartsListViewLogic.OrderByVisibleIndex(
            columns,
            column => column.VisibleIndex);

        Assert.Equal(["DateCreated", "Profile", "FileName", "Hidden"], ordered.Select(column => column.Key));
    }

    [Fact]
    public void BestFitWidthAccountsForHeaderAndCellContent()
    {
        int width = PartsListViewLogic.CalculateBestFitWidth(
            "Long column heading",
            ["short", "longer cell value"],
            value => value.Length * 8,
            minimumWidth: 80,
            maximumWidth: 400);

        Assert.Equal(("Long column heading".Length * 8) + 44, width);
    }

    [Fact]
    public void BestFitWidthUsesTheLongestLoadedValue()
    {
        string longest = "THIS-IS-THE-LONGEST-PRODUCTION-FILE-NAME-IN-THE-LIST.nc1";

        int width = PartsListViewLogic.CalculateBestFitWidth(
            "File name",
            ["short.nc1", longest, "medium-file-name.nc1"],
            value => value.Length * 7,
            maximumWidth: 4096);

        Assert.Equal((longest.Length * 7) + 24, width);
    }

    [Fact]
    public void BestFitWidthHonorsMinimumAndMaximumBounds()
    {
        Assert.Equal(96, PartsListViewLogic.CalculateBestFitWidth("A", [], value => value.Length));
        Assert.Equal(200, PartsListViewLogic.CalculateBestFitWidth("A", [new string('x', 500)], value => value.Length, maximumWidth: 200));
    }

    [Fact]
    public void BestFitResetClearsAntdUiHeaderResizeOverrides()
    {
        using var table = new AntdUI.Table();
        System.Reflection.FieldInfo cacheField = typeof(AntdUI.Table).GetField(
            "tmpcol_width",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var cachedWidths = (IDictionary<int, int>)cacheField.GetValue(table)!;
        cachedWidths[0] = 180;
        cachedWidths[1] = 150;

        bool reset = PartsListViewLogic.ResetCachedColumnWidths(table);

        Assert.True(reset);
        Assert.Empty(cachedWidths);
    }
}
