using System.Drawing;
using System.Reflection;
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

    [Theory]
    [InlineData(2, 5, 6, new[] { 2, 3, 4, 5 })]
    [InlineData(5, 2, 6, new[] { 2, 3, 4, 5 })]
    [InlineData(3, 3, 6, new[] { 3 })]
    public void MouseDragBuildsAContiguousOneBasedRowSelection(
        int anchorRow,
        int currentRow,
        int rowCount,
        int[] expected)
    {
        Assert.Equal(
            expected,
            PartsListViewLogic.BuildOneBasedDragRange(anchorRow, currentRow, rowCount));
    }

    [Theory]
    [InlineData(0, 2, 5)]
    [InlineData(2, 0, 5)]
    [InlineData(2, 6, 5)]
    [InlineData(2, 3, 0)]
    public void MouseDragRejectsRowsOutsideTheVisibleTable(int anchorRow, int currentRow, int rowCount)
    {
        Assert.Empty(PartsListViewLogic.BuildOneBasedDragRange(anchorRow, currentRow, rowCount));
    }

    [Fact]
    public void DragHitTestAfterVerticalScrollConvertsPointerToContentCoordinates()
    {
        const int headerHeight = 32;
        const int rowHeight = 24;
        const int verticalScroll = rowHeight * 9;
        const int targetRow = 15;
        Rectangle GetContentRectangle(int oneBasedRow)
        {
            int top = headerHeight + ((oneBasedRow - 1) * rowHeight);
            return new Rectangle(0, top, 400, rowHeight);
        }
        Rectangle target = GetContentRectangle(targetRow);

        int hit = PartsListViewLogic.HitTestVerticallyScrolledRow(
            target.Top - verticalScroll + (target.Height / 2),
            verticalScroll,
            rowCount: 40,
            GetContentRectangle);

        Assert.True(verticalScroll > 0);
        Assert.Equal(targetRow, hit);
    }

    [Fact]
    public void FixedHeaderRejectsDragHitBeforeScrolledContentConversion()
    {
        var header = new Rectangle(0, 0, 400, 34);

        Assert.True(PartsListViewLogic.IsWithinFixedHeader(0, header));
        Assert.True(PartsListViewLogic.IsWithinFixedHeader(33, header));
        Assert.False(PartsListViewLogic.IsWithinFixedHeader(34, header));
        Assert.False(PartsListViewLogic.IsWithinFixedHeader(120, header));
    }

    [Fact]
    public void ActiveDragTracksStationaryPointerWhenViewportScrollsBothDirections()
    {
        const int headerHeight = 32;
        const int rowHeight = 24;
        const int rowCount = 50;
        const int anchorRow = 12;
        const int pointerY = headerHeight + (3 * rowHeight) + (rowHeight / 2);
        Rectangle GetContentRectangle(int oneBasedRow) => new(
            0,
            headerHeight + ((oneBasedRow - 1) * rowHeight),
            400,
            rowHeight);

        int initialScroll = rowHeight * 8;
        int initialRow = PartsListViewLogic.HitTestVerticallyScrolledRow(
            pointerY,
            initialScroll,
            rowCount,
            GetContentRectangle);

        int downwardScroll = rowHeight * 14;
        int downwardRow = PartsListViewLogic.HitTestVerticallyScrolledRow(
            pointerY,
            downwardScroll,
            rowCount,
            GetContentRectangle);
        int[] downwardRange = PartsListViewLogic.BuildOneBasedDragRange(
            anchorRow,
            downwardRow,
            rowCount);

        int upwardScroll = rowHeight * 4;
        int upwardRow = PartsListViewLogic.HitTestVerticallyScrolledRow(
            pointerY,
            upwardScroll,
            rowCount,
            GetContentRectangle);
        int[] upwardRange = PartsListViewLogic.BuildOneBasedDragRange(
            anchorRow,
            upwardRow,
            rowCount);

        Assert.Equal(anchorRow, initialRow);
        Assert.Equal(18, downwardRow);
        Assert.Equal(Enumerable.Range(12, 7), downwardRange);
        Assert.Equal(8, upwardRow);
        Assert.Equal(Enumerable.Range(8, 5), upwardRange);
    }

    [Fact]
    public void MouseUpSnapshotsCommittedDragRangeBeforeNativeClickHandling()
    {
        int[] selected = [4, 5, 6, 7];

        int[]? committed = PartsListViewLogic.CaptureCommittedDragRange(
            leftButtonReleased: true,
            rangeSelectionActive: true,
            rangeSelectionCommitted: true,
            selected);
        selected[0] = 99;

        Assert.NotNull(committed);
        Assert.Equal([4, 5, 6, 7], committed);
        Assert.Null(PartsListViewLogic.CaptureCommittedDragRange(
            leftButtonReleased: false,
            rangeSelectionActive: true,
            rangeSelectionCommitted: true,
            [4, 5]));
        Assert.Null(PartsListViewLogic.CaptureCommittedDragRange(
            leftButtonReleased: true,
            rangeSelectionActive: true,
            rangeSelectionCommitted: false,
            [4, 5]));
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
        FieldInfo cacheField = Assert.IsAssignableFrom<FieldInfo>(typeof(AntdUI.Table).GetField(
            "tmpcol_width",
            BindingFlags.Instance | BindingFlags.NonPublic));
        var cachedWidths = Assert.IsAssignableFrom<IDictionary<int, int>>(
            cacheField.GetValue(table));
        cachedWidths[0] = 420;
        cachedWidths[1] = 275;
        var diagnostics = new List<string>();

        bool reset = PartsListViewLogic.ResetCachedColumnWidths(
            table,
            diagnostics.Add);

        Assert.True(reset);
        Assert.Empty(cachedWidths);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void BestFitResetFailsOpenWithStableDiagnosticWhenAntdUiContractChanges()
    {
        using var table = new AntdUI.Table();
        var diagnostics = new List<string>();

        bool reset = PartsListViewLogic.ResetCachedColumnWidthsCore(
            table,
            cachedColumnWidthsField: null,
            diagnostics.Add);

        Assert.False(reset);
        string diagnostic = Assert.Single(diagnostics);
        Assert.Contains(
            "[DSTVER-PARTS-BEST-FIT-CACHE-RESET-SKIPPED]",
            diagnostic,
            StringComparison.Ordinal);
        Assert.Contains("Field=tmpcol_width", diagnostic, StringComparison.Ordinal);
        Assert.Contains("Reason=field-not-found", diagnostic, StringComparison.Ordinal);
        Assert.Contains("public layout path", diagnostic, StringComparison.Ordinal);
    }

    [Fact]
    public void BestFitResetStillFailsOpenWhenTheDiagnosticSinkThrows()
    {
        using var table = new AntdUI.Table();

        bool reset = PartsListViewLogic.ResetCachedColumnWidthsCore(
            table,
            cachedColumnWidthsField: null,
            _ => throw new InvalidOperationException("diagnostic sink failed"));

        Assert.False(reset);
    }

    [Fact]
    public void BestFitCommandResetsManualOverridesBeforeReloadingLayout()
    {
        string source = File.ReadAllText(Path.Combine(
            TestPaths.RepoRoot,
            "UI",
            "Forms",
            "PartsListForm.cs"));
        int reset = source.IndexOf(
            "PartsListViewLogic.ResetCachedColumnWidths(",
            StringComparison.Ordinal);
        int reload = source.IndexOf(
            "partsGridView.LoadLayout();",
            reset,
            StringComparison.Ordinal);

        Assert.True(reset >= 0, "Best Fit must clear AntdUI's manual-width cache.");
        Assert.True(reload > reset, "The cache reset must happen before LoadLayout().");
    }
}
