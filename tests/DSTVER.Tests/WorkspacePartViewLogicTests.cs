using System.Text;
using DSTVER.Core.Domain;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class WorkspacePartViewLogicTests
{
    [Fact]
    public void MenusExposeExactlyTheRequestedFields()
    {
        Assert.Equal(
            [
                "Order Identification",
                "Drawing Identification",
                "Phase Identification",
                "Piece Identification",
                "Steel Quality",
                "Profile",
                "Code Profile"
            ],
            WorkspacePartViewLogic.GroupFields.Select(option => option.DisplayName));
        Assert.Equal(
            [
                "None",
                "Order Identification",
                "Drawing Identification",
                "Phase Identification",
                "Piece Identification",
                "Steel Quality",
                "Profile",
                "Code Profile"
            ],
            WorkspacePartViewLogic.GroupMenuOptions.Select(option => option.DisplayName));
        Assert.Equal(
            [
                "Filename",
                "Order Identification",
                "Drawing Identification",
                "Phase Identification",
                "Piece Identification",
                "Steel Quality",
                "Quantity Of Pieces",
                "Profile",
                "Code Profile",
                "Length",
                "Weight By Meter",
                "Painting Surface By Meter"
            ],
            WorkspacePartViewLogic.SortFields.Select(option => option.DisplayName));
    }

    [Fact]
    public void DefaultsAreUngroupedAndFilenameDescending()
    {
        WorkspacePartViewOptions defaults = WorkspacePartViewLogic.NormalizeOptions(null);
        SourceSnapshot alpha = CreateSnapshot("alpha.nc1");
        SourceSnapshot zulu = CreateSnapshot("zulu.nc1");

        WorkspacePartArrangement<SourceSnapshot> arrangement = Arrange([alpha, zulu], defaults);

        Assert.Null(defaults.GroupBy);
        Assert.Equal(WorkspacePartField.Filename, defaults.SortBy);
        Assert.True(defaults.Descending);
        Assert.False(defaults.SortGroupByFields);
        Assert.False(arrangement.IsGrouped);
        Assert.Equal(["zulu.nc1", "alpha.nc1"], FileNames(arrangement.UngroupedItems));
    }

    [Fact]
    public void MetadataComesFromImmutableHeaderLinesAndTrimsValues()
    {
        SourceSnapshot snapshot = CreateSnapshot(
            "source.nc1",
            (3, " ORDER-7 "),
            (4, " DRAW-8 "),
            (5, " PHASE-9 "),
            (6, " PIECE-10 "),
            (7, " S355 "),
            (8, " 12 "),
            (9, " IPE 200 "),
            (10, " B "),
            (11, " 1250.5 "),
            (17, " 42.75 "),
            (18, " 1.25 "));

        WorkspacePartMetadata metadata = WorkspacePartMetadata.FromSourceSnapshot(snapshot);

        Assert.Equal(snapshot.CanonicalPath, metadata.SourcePath);
        Assert.Equal("source.nc1", metadata.Filename);
        Assert.Equal("ORDER-7", metadata.OrderIdentification);
        Assert.Equal("DRAW-8", metadata.DrawingIdentification);
        Assert.Equal("PHASE-9", metadata.PhaseIdentification);
        Assert.Equal("PIECE-10", metadata.PieceIdentification);
        Assert.Equal("S355", metadata.SteelQuality);
        Assert.Equal("12", metadata.QuantityOfPieces);
        Assert.Equal("IPE 200", metadata.Profile);
        Assert.Equal("B", metadata.CodeProfile);
        Assert.Equal("1250.5", metadata.Length);
        Assert.Equal("42.75", metadata.WeightByMeter);
        Assert.Equal("1.25", metadata.PaintingSurfaceByMeter);
    }

    [Fact]
    public void IncompleteHeadersAreToleratedAndDisplayedAsNotSpecified()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "short.nc1",
            Encoding.UTF8.GetBytes("ST\r\ncomment"));

        WorkspacePartMetadata metadata = WorkspacePartMetadata.FromSourceSnapshot(snapshot);

        Assert.Equal(string.Empty, metadata.OrderIdentification);
        Assert.Equal(
            WorkspacePartMetadata.NotSpecifiedDisplayValue,
            metadata.GetDisplayValue(WorkspacePartField.OrderIdentification));
        Assert.False(metadata.TryGetNumericValue(
            WorkspacePartField.Length,
            out _));
    }

    [Fact]
    public void TextSortingIsOrdinalIgnoreCase()
    {
        SourceSnapshot lowerBravo = CreateSnapshot("second.nc1", (3, "bravo"));
        SourceSnapshot upperAlpha = CreateSnapshot("third.nc1", (3, "ALPHA"));
        SourceSnapshot lowerAlpha = CreateSnapshot("first.nc1", (3, "alpha"));

        WorkspacePartArrangement<SourceSnapshot> arrangement = Arrange(
            [lowerBravo, upperAlpha, lowerAlpha],
            new WorkspacePartViewOptions
            {
                SortBy = WorkspacePartField.OrderIdentification,
                Descending = false
            });

        Assert.Equal(
            ["first.nc1", "third.nc1", "second.nc1"],
            FileNames(arrangement.UngroupedItems));
    }

    [Theory]
    [InlineData((int)WorkspacePartField.QuantityOfPieces, 8)]
    [InlineData((int)WorkspacePartField.Length, 11)]
    [InlineData((int)WorkspacePartField.WeightByMeter, 17)]
    [InlineData((int)WorkspacePartField.PaintingSurfaceByMeter, 18)]
    public void NumericFieldsSortByNumberAndKeepMissingOrInvalidLast(
        int fieldValue,
        int headerLine)
    {
        WorkspacePartField field = (WorkspacePartField)fieldValue;
        SourceSnapshot ten = CreateSnapshot("ten.nc1", (headerLine, "10"));
        SourceSnapshot two = CreateSnapshot("two.nc1", (headerLine, "2"));
        SourceSnapshot invalid = CreateSnapshot("invalid.nc1", (headerLine, "not-a-number"));
        SourceSnapshot missing = CreateSnapshot("missing.nc1");

        WorkspacePartArrangement<SourceSnapshot> ascending = Arrange(
            [ten, invalid, missing, two],
            new WorkspacePartViewOptions { SortBy = field, Descending = false });
        WorkspacePartArrangement<SourceSnapshot> descending = Arrange(
            [ten, invalid, missing, two],
            new WorkspacePartViewOptions { SortBy = field, Descending = true });

        Assert.Equal(
            ["two.nc1", "ten.nc1", "invalid.nc1", "missing.nc1"],
            FileNames(ascending.UngroupedItems));
        Assert.Equal(
            ["ten.nc1", "two.nc1", "invalid.nc1", "missing.nc1"],
            FileNames(descending.UngroupedItems));
    }

    [Fact]
    public void EqualPrimaryValuesHaveDeterministicFilenameAndPathTies()
    {
        SourceSnapshot zulu = CreateSnapshot("zulu.nc1", (7, "S355"));
        SourceSnapshot alpha = CreateSnapshot("alpha.nc1", (7, "s355"));

        WorkspacePartViewOptions options = new()
        {
            SortBy = WorkspacePartField.SteelQuality,
            Descending = true
        };

        Assert.Equal(
            ["alpha.nc1", "zulu.nc1"],
            FileNames(Arrange([zulu, alpha], options).UngroupedItems));
        Assert.Equal(
            ["alpha.nc1", "zulu.nc1"],
            FileNames(Arrange([alpha, zulu], options).UngroupedItems));
    }

    [Fact]
    public void GroupingCoalescesCaseAndUsesNotSpecifiedHeader()
    {
        SourceSnapshot bUpper = CreateSnapshot("zulu.nc1", (10, "B"));
        SourceSnapshot bLower = CreateSnapshot("alpha.nc1", (10, "b"));
        SourceSnapshot missing = CreateSnapshot("missing.nc1");
        WorkspacePartViewOptions options = new()
        {
            GroupBy = WorkspacePartField.CodeProfile,
            SortBy = WorkspacePartField.Filename,
            Descending = true
        };

        WorkspacePartArrangement<SourceSnapshot> arrangement = Arrange(
            [bUpper, missing, bLower],
            options);

        Assert.True(arrangement.IsGrouped);
        Assert.Empty(arrangement.UngroupedItems);
        Assert.Equal(
            ["Code Profile: (Not specified)", "Code Profile: B"],
            arrangement.Groups.Select(group => group.HeaderText));
        WorkspacePartGroup<SourceSnapshot> bGroup = arrangement.Groups[1];
        Assert.Equal("CodeProfile:B", bGroup.Key);
        Assert.Equal(["zulu.nc1", "alpha.nc1"], FileNames(bGroup.Items));
    }

    [Fact]
    public void GroupHeadersStayAscendingUnlessGroupFieldSortingIsEnabled()
    {
        SourceSnapshot bravo = CreateSnapshot("bravo.nc1", (5, "Bravo"));
        SourceSnapshot alpha = CreateSnapshot("alpha.nc1", (5, "Alpha"));
        WorkspacePartViewOptions defaultGroupOrder = new()
        {
            GroupBy = WorkspacePartField.PhaseIdentification,
            Descending = true,
            SortGroupByFields = false
        };
        WorkspacePartViewOptions reversedGroupOrder = defaultGroupOrder with
        {
            SortGroupByFields = true
        };

        Assert.Equal(
            ["Alpha", "Bravo"],
            Arrange([bravo, alpha], defaultGroupOrder).Groups.Select(group => group.DisplayValue));
        Assert.Equal(
            ["Bravo", "Alpha"],
            Arrange([bravo, alpha], reversedGroupOrder).Groups.Select(group => group.DisplayValue));
    }

    [Fact]
    public void EmptyArrangementStillReportsAnActiveGroupingChoice()
    {
        WorkspacePartArrangement<SourceSnapshot> arrangement = Arrange(
            [],
            new WorkspacePartViewOptions
            {
                GroupBy = WorkspacePartField.Profile
            });

        Assert.True(arrangement.IsGrouped);
        Assert.Equal(WorkspacePartField.Profile, arrangement.GroupBy);
        Assert.Empty(arrangement.Groups);
        Assert.Empty(arrangement.UngroupedItems);
    }

    [Fact]
    public void MalformedPersistedFieldsNormalizeToDefaults()
    {
        Assert.Null(WorkspacePartViewLogic.NormalizeGroupField("Filename"));
        Assert.Null(WorkspacePartViewLogic.NormalizeGroupField("not-a-field"));
        Assert.Equal(
            WorkspacePartField.DrawingIdentification,
            WorkspacePartViewLogic.NormalizeGroupField(" Drawing Identification "));
        Assert.Equal(
            WorkspacePartField.WeightByMeter,
            WorkspacePartViewLogic.NormalizeSortField("WeightByMeter"));
        Assert.Equal(
            WorkspacePartField.Filename,
            WorkspacePartViewLogic.NormalizeSortField("not-a-field"));

        WorkspacePartViewOptions normalized = WorkspacePartViewLogic.NormalizeOptions(new()
        {
            GroupBy = WorkspacePartField.Filename,
            SortBy = (WorkspacePartField)int.MaxValue,
            Descending = false
        });
        Assert.Null(normalized.GroupBy);
        Assert.Equal(WorkspacePartField.Filename, normalized.SortBy);
        Assert.False(normalized.Descending);
    }

    private static WorkspacePartArrangement<SourceSnapshot> Arrange(
        IEnumerable<SourceSnapshot> snapshots,
        WorkspacePartViewOptions options) =>
        WorkspacePartViewLogic.Arrange(
            snapshots,
            WorkspacePartMetadata.FromSourceSnapshot,
            options);

    private static string[] FileNames(IEnumerable<SourceSnapshot> snapshots) =>
        snapshots.Select(snapshot => snapshot.FileName).ToArray();

    private static SourceSnapshot CreateSnapshot(
        string filename,
        params (int LineNumber, string Value)[] values)
    {
        int lineCount = Math.Max(1, values.Select(value => value.LineNumber).DefaultIfEmpty().Max());
        string[] lines = Enumerable.Repeat(string.Empty, lineCount).ToArray();
        lines[0] = "ST";
        foreach ((int lineNumber, string value) in values)
        {
            lines[lineNumber - 1] = value;
        }

        return SourceSnapshot.FromBytes(
            filename,
            Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
    }
}
