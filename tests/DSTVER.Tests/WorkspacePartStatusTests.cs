using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Xml.Linq;
using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class WorkspacePartStatusTests
{
    [Theory]
    [InlineData((int)WorkspacePartVisualState.NotProcessed, "rect")]
    [InlineData((int)WorkspacePartVisualState.Processing, "circle")]
    [InlineData((int)WorkspacePartVisualState.Processed, "rect")]
    [InlineData((int)WorkspacePartVisualState.BlockingIssue, "path")]
    public void StatusGlyphs_AreValidScalableSvgWithExpectedPrimaryShape(
        int stateValue,
        string expectedShape)
    {
        var state = (WorkspacePartVisualState)stateValue;
        string svg = WorkspacePartStatusVisuals.GetSvg(state);
        XDocument document = XDocument.Parse(svg);

        Assert.Equal("svg", document.Root?.Name.LocalName);
        Assert.Equal("0 0 24 24", document.Root?.Attribute("viewBox")?.Value);
        Assert.Contains(
            document.Descendants(),
            element => element.Name.LocalName == expectedShape);
    }

    [Fact]
    public void ApplyingStatus_LeavesOnlyFilenameVisibleAndKeepsSpokenState()
    {
        var fileNode = new FileNode("status-part.nc1");
        var item = new AntdUI.TreeItem("old [PROCESSED]");

        WorkspacePartStatusVisuals.Apply(
            item,
            fileNode,
            WorkspacePartStatus.Processed);

        Assert.Equal("status-part.nc1", item.Text);
        Assert.DoesNotContain("[PROCESSED]", item.Text, StringComparison.Ordinal);
        Assert.Contains("Processed", item.Name, StringComparison.Ordinal);
        Assert.Equal(WorkspacePartStatusVisuals.ProcessedSvg, item.IconSvg);
        Assert.False(string.IsNullOrWhiteSpace(item.IconSvg));
    }

    [Fact]
    public void BlockingDiagnostics_ReplaceProcessedStateAndRetainSourceExplanation()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "blocked-part.nc1",
            Encoding.UTF8.GetBytes("ST\r\nBAD FEATURE\r\nEN"));
        var blocker = new Diagnostic(
            "DSTV-TEST-BLOCKER",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.SemanticNormalization,
            "The feature cannot be interpreted.",
            "The feature is not represented in the processed model.",
            "Correct the source feature and reprocess the part.",
            new SourceSpan(2, 1, 2, 4),
            "feature-2");

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [blocker, blocker],
            hasUsableGeometry: true);

        WorkspacePartIssue issue = Assert.Single(status.Blockers);
        Assert.Equal(WorkspacePartVisualState.BlockingIssue, status.State);
        Assert.Equal("DSTV-TEST-BLOCKER", issue.Code);
        Assert.Equal("BAD FEATURE", issue.SourceText);
        Assert.Equal("Line 2, column 1", issue.LocationText);
        Assert.Contains("View Blockers", status.ToolTipText, StringComparison.Ordinal);
    }

    [Fact]
    public void NonBlockingDiagnostics_KeepSuccessfulPartProcessed()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "warning-part.nc1",
            "ST\r\nEN"u8);
        var warning = new Diagnostic(
            "DSTV-TEST-WARNING",
            DiagnosticSeverity.Warning,
            DiagnosticStage.Parsing,
            "A compatible source dialect was recognized.",
            "No display geometry is omitted.",
            "No action is required.");

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [warning],
            hasUsableGeometry: true);

        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.False(status.HasBlockers);
    }

    [Fact]
    public void MissingAccountingDiagnostics_StillProduceSourceLinkedBlockers()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "accounting-part.nc1",
            Encoding.UTF8.GetBytes("ST\r\nHOLE OPERATION\r\nCUT OPERATION\r\nEN"));
        OperationAccountingRecord[] accounting =
        [
            new OperationAccountingRecord(
                "hole-2",
                [new SourceSpan(2, 1, 2, 4)],
                "Hole",
                [],
                OperationAccountingStatus.Unaccounted),
            new OperationAccountingRecord(
                "cut-3",
                [new SourceSpan(3, 1, 3, 3)],
                "Cut",
                ["cut-result-a", "cut-result-b"],
                OperationAccountingStatus.DuplicateApplication)
        ];

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [],
            hasUsableGeometry: true,
            accounting);

        Assert.Equal(WorkspacePartVisualState.BlockingIssue, status.State);
        Assert.Collection(
            status.Blockers.OrderBy(issue => issue.Code, StringComparer.Ordinal),
            issue =>
            {
                Assert.Equal("DSTV-STATUS-OPERATION-DUPLICATE", issue.Code);
                Assert.Equal("CUT OPERATION", issue.SourceText);
                Assert.Equal("cut-3", issue.FeatureId);
            },
            issue =>
            {
                Assert.Equal("DSTV-STATUS-OPERATION-UNACCOUNTED", issue.Code);
                Assert.Equal("HOLE OPERATION", issue.SourceText);
                Assert.Equal("hole-2", issue.FeatureId);
            });
    }

    [Fact]
    public void FailedAndEmptyGeometryStates_AlwaysExplainTheBlocker()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "failed-part.nc1",
            "ST\r\nEN"u8);

        WorkspacePartStatus failed = WorkspacePartStatusFactory.FromFailure(
            snapshot,
            new InvalidDataException("Boolean operation failed."),
            [
                new Diagnostic(
                    "DSTV-RETAINED-PARSE-BLOCKER",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Parsing,
                    "A source row could not be interpreted.",
                    "The affected operation is missing.",
                    "Correct the source row and reprocess.",
                    new SourceSpan(2, 1, 2, 2))
            ]);
        WorkspacePartStatus empty = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [],
            hasUsableGeometry: false);

        Assert.Contains(
            failed.Blockers,
            issue => issue.Code == "DSTVER-PROCESSING-FAILED" &&
                     issue.Message == "Boolean operation failed.");
        Assert.Contains(
            failed.Blockers,
            issue => issue.Code == "DSTV-RETAINED-PARSE-BLOCKER");
        Assert.Equal(
            "DSTVER-PROCESSING-NO-USABLE-GEOMETRY",
            Assert.Single(empty.Blockers).Code);
        Assert.All(
            failed.Blockers.Concat(empty.Blockers),
            issue =>
            {
                Assert.False(string.IsNullOrWhiteSpace(issue.Consequence));
                Assert.False(string.IsNullOrWhiteSpace(issue.Remediation));
            });
    }

    [Fact]
    public void SucceededQueueStateWithoutRetainedEvidence_FailsClosed()
    {
        WorkspacePartStatus status = WorkspacePartStatusFactory.FromQueueState(
            Core.Execution.KeyedBackgroundWorkState.Succeeded);

        Assert.Equal(WorkspacePartVisualState.BlockingIssue, status.State);
        Assert.Contains(
            "retained result was unavailable",
            Assert.Single(status.Blockers).Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BlockerDetails_IncludeSourceContextConsequenceAndNextStep()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "dialog-part.nc1",
            Encoding.UTF8.GetBytes("ST\r\nBAD FEATURE\r\nEN"));
        var node = new FileNode(snapshot);
        var status = new WorkspacePartStatus(
            WorkspacePartVisualState.BlockingIssue,
            [
                new WorkspacePartIssue(
                    "DSTV-TEST-BLOCKER",
                    "Geometry",
                    "Feature could not be built.",
                    "The feature is missing from the model.",
                    "Correct line 2 and reprocess.",
                    new SourceSpan(2, 1, 2, 4),
                    "BAD FEATURE",
                    "feature-2")
            ]);

        string details = PartBlockersDialog.BuildDetails(node, status);

        Assert.Contains("dialog-part.nc1", details, StringComparison.Ordinal);
        Assert.Contains("Line 2, column 1", details, StringComparison.Ordinal);
        Assert.Contains("Source context: BAD FEATURE", details, StringComparison.Ordinal);
        Assert.Contains("Effect: The feature is missing", details, StringComparison.Ordinal);
        Assert.Contains("Next step: Correct line 2", details, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "1 processing blocker requires attention.")]
    [InlineData(2, "2 processing blockers require attention.")]
    public void BlockerSummary_UsesClearSingularAndPluralGrammar(
        int blockerCount,
        string expected) =>
        Assert.Equal(expected, PartBlockersDialog.BuildSummary(blockerCount));

    [Fact]
    public void BlockerDialog_CloseButtonMeasuresForLargestSupportedFont() =>
        RunOnStaThread(() =>
        {
            SourceSnapshot snapshot = SourceSnapshot.FromBytes(
                "dialog-sizing.nc1",
                "ST\r\nEN"u8);
            var node = new FileNode(snapshot);
            WorkspacePartStatus status = WorkspacePartStatusFactory.FromFailure(
                snapshot,
                new InvalidDataException("Test failure"));
            var settings = new AppSettings
            {
                FontSize = AppSettings.MaximumSupportedFontSize,
                UiDensity = "Comfortable"
            };

            using var dialog = new PartBlockersDialog(node, status, settings);
            Button close = Assert.Single(Descendants(dialog).OfType<Button>());
            Size caption = TextRenderer.MeasureText(
                close.Text,
                close.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            Assert.True(close.AutoSize);
            Assert.True(close.MinimumSize.Width >= caption.Width);
            Assert.True(close.MinimumSize.Height > caption.Height);
            Assert.True(dialog.MinimumSize.Width <= dialog.Width);
            Assert.True(dialog.MinimumSize.Height <= dialog.Height);
        });

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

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
            Name = "DSTVER workspace-part status test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(
            thread.Join(TimeSpan.FromSeconds(15)),
            "STA workspace-part status test did not complete within 15 seconds.");
        if (failure is not null)
        {
            throw new AggregateException(
                "STA workspace-part status test failed.",
                failure);
        }
    }
}
