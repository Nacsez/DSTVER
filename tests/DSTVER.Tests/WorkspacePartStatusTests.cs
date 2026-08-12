using System.Collections.Immutable;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Xml.Linq;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Parsing;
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
    public void BroadSourceDiagnostics_DoNotReplaceUsableDisplayState()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "blocked-part.nc1",
            Encoding.UTF8.GetBytes("ST\r\nBAD FEATURE\r\nEN"));
        var blocker = new Diagnostic(
            "DSTV-SOURCE-ROW-OUTSIDE-BLOCK",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Parsing,
            "The feature cannot be interpreted.",
            "The feature is not represented in the processed model.",
            "Correct the source feature and reprocess the part.",
            new SourceSpan(2, 1, 2, 4),
            "feature-2");

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [blocker, blocker],
            hasUsableGeometry: true);

        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.False(status.HasBlockers);
    }

    [Theory]
    [InlineData("DSTV-HEADER-MALFORMED-NUMERIC", 17, "BAD WEIGHT")]
    [InlineData("DSTV-SOURCE-ROW-OUTSIDE-BLOCK", 28, "VENDOR TRAILER")]
    public void NonVisualMetadataAndTrailerDiagnostics_KeepUsablePartsGreen(
        string code,
        int sourceLine,
        string sourceText)
    {
        string[] lines = Enumerable.Range(1, Math.Max(28, sourceLine))
            .Select(line => line == sourceLine ? sourceText : $"ROW {line}")
            .ToArray();
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "metadata-warning.nc1",
            Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
        var diagnostic = new Diagnostic(
            code,
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Parsing,
            "Technical source disclosure.",
            "Export review is required.",
            "Review the source.",
            SourceSpan.AtLine(sourceLine));

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [diagnostic],
            hasUsableGeometry: true);

        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.False(status.HasBlockers);
    }

    [Fact]
    public void CertificationDisclosuresAndPreviewAppliedFeatures_DoNotBecomeDisplayIssues()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "displayed-part.nc1",
            Encoding.UTF8.GetBytes("ST\r\nVISIBLE FEATURE\r\nEN"));
        var previewDisclosure = new Diagnostic(
            "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The feature is visible but has not passed manufacturing certification.",
            "Certified export is blocked.",
            "Validate the manufacturing interpretation.",
            new SourceSpan(2, 1, 2, 8),
            "SI-L2");
        var canonicalDisclosure = new Diagnostic(
            "DSTV-CANONICAL-PROFILE-UNSUPPORTED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "No canonical engine is available.",
            "Certified export is blocked.",
            "Add a canonical engine.");
        OperationAccountingRecord displayed = OperationAccountingRecord.PreviewApplied(
            "SI-L2",
            [new SourceSpan(2, 1, 2, 8)],
            "SI",
            ["marking-overlay:SI-L2"],
            previewDisclosure);

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [previewDisclosure, canonicalDisclosure],
            hasUsableGeometry: true,
            [displayed]);

        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.False(status.HasBlockers);
    }

    [Fact]
    public void DisplayedMarkingCoverage_StaysGreenWithoutChangingExportAccounting()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "visible-marking.nc1",
            Encoding.UTF8.GetBytes("ST\r\nSI VISIBLE\r\nEN"));
        var exportDisclosure = new Diagnostic(
            "DSTV-PREVIEW-OPERATION-NOT-APPLIED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The marking is not part of the solid mesh.",
            "Solid export excludes viewport overlays.",
            "Review the visual model and export disclosure.",
            SourceSpan.AtLine(2),
            "SI-L2");
        OperationAccountingRecord exportAccounting = OperationAccountingRecord.Blocked(
            "SI-L2",
            [SourceSpan.AtLine(2)],
            "SI",
            exportDisclosure);

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [exportDisclosure],
            hasUsableGeometry: true,
            [exportAccounting],
            new HashSet<int> { 2 });

        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.False(status.HasBlockers);
        Assert.Equal(OperationAccountingStatus.Blocked, exportAccounting.Status);
        Assert.Empty(exportAccounting.GeometryResultIds);
    }

    [Fact]
    public void RepeatedOmittedOperations_CollapseIntoOneNeutralDisplayIssue()
    {
        SourceSnapshot snapshot = SourceSnapshot.FromBytes(
            "omitted-contour.nc1",
            Encoding.UTF8.GetBytes("ST\r\nPOINT ONE\r\nPOINT TWO\r\nPOINT THREE\r\nEN"));
        var manufacturingDisclosure = new Diagnostic(
            "DSTV-PREVIEW-OPERATION-NOT-APPLIED",
            DiagnosticSeverity.BlockingError,
            DiagnosticStage.Geometry,
            "The operation was not accepted for a certified manufacturing model.",
            "Exact certified export is blocked.",
            "Implement the normative manufacturing mapping.",
            new SourceSpan(2, 1, 2, 5));
        OperationAccountingRecord[] accounting = Enumerable.Range(2, 3)
            .Select(line => OperationAccountingRecord.Blocked(
                $"IK-L{line}",
                [new SourceSpan(line, 1, line, 5)],
                "IK",
                manufacturingDisclosure))
            .ToArray();

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromDiagnostics(
            snapshot,
            [manufacturingDisclosure],
            hasUsableGeometry: true,
            accounting);

        WorkspacePartIssue issue = Assert.Single(status.Blockers);
        Assert.Equal(WorkspacePartVisualState.BlockingIssue, status.State);
        Assert.Contains("3 IK source rows", issue.Message, StringComparison.Ordinal);
        Assert.Equal("Lines 2-4", issue.LocationText);
        Assert.Equal("IK (3 source rows)", issue.FeatureId);
        string userFacingText = string.Join(
            " ",
            issue.Message,
            issue.Consequence,
            issue.Remediation);
        Assert.DoesNotContain("certif", userFacingText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("manufactur", userFacingText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("approx", userFacingText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void CompletedFixture_UsesDisplayedLedgerInsteadOfParserAndCanonicalPrecursors()
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(
            TestPaths.Sample("0008-SE0008__DNA__I_S12X31-8__L943p7.nc1"));
        DstvParseResult parseResult = DstvPartParser.Parse(snapshot);
        Assert.NotEmpty(parseResult.Part.OperationAccounting);

        OperationAccountingRecord[] displayedAccounting = parseResult.Part.OperationAccounting
            .Select(record =>
            {
                var disclosure = new Diagnostic(
                    "DSTV-PREVIEW-OPERATION-APPLIED-APPROXIMATELY",
                    DiagnosticSeverity.BlockingError,
                    DiagnosticStage.Geometry,
                    "The source feature is present in the visual model.",
                    "Manufacturing certification was not evaluated.",
                    "Use the retained operation disclosure for engineering review.",
                    record.SourceSpans[0],
                    record.SourceFeatureId);
                return OperationAccountingRecord.PreviewApplied(
                    record.SourceFeatureId,
                    record.SourceSpans,
                    record.SemanticKind,
                    [$"display:{record.SourceFeatureId}"],
                    disclosure);
            })
            .ToArray();
        var geometry = new GeometryBuildResult
        {
            Fidelity = GeometryFidelity.ApproximatePreview,
            Diagnostics = displayedAccounting
                .Select(record => record.Diagnostic!)
                .ToImmutableArray(),
            OperationAccounting = displayedAccounting.ToImmutableArray()
        };
        CanonicalSolidBuildResult canonical = new ManagedBCanonicalSolidEngine().Build(parseResult);

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromCompleted(
            snapshot,
            parseResult,
            geometry,
            canonical,
            hasUsableGeometry: true);

        Assert.True(
            parseResult.Diagnostics.Count(diagnostic => diagnostic.IsBlocking) > 0,
            "The regression requires conservative parser disclosures to be present.");
        Assert.True(
            canonical.Diagnostics.Count(diagnostic => diagnostic.IsBlocking) > 0,
            "The regression requires canonical fallback disclosures to be present.");
        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.Empty(status.Blockers);
    }

    [Theory]
    [Trait("FixtureSource", "Local")]
    [InlineData("0008-SE0004__DNA__U_MCP-200__L322p25.nc1", "AK")]
    [InlineData("0008-SE0008__DNA__I_S12X31-8__L943p7.nc1", "AK,IK")]
    public void ReferenceFixtures_CollapseOnlyActuallyOmittedDisplayFeatures(
        string fixtureName,
        string expectedOmittedKindsCsv)
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(TestPaths.Sample(fixtureName));
        DstvParseResult parseResult = DstvPartParser.Parse(snapshot);
        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            parseResult.Part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromCompleted(
            snapshot,
            parseResult,
            geometry,
            canonicalResult: null,
            hasUsableGeometry: geometry.SolidMesh.Vertices.Count > 0);

        OperationAccountingRecord[] omitted = geometry.OperationAccounting
            .Where(record => record.Status is not (
                OperationAccountingStatus.Applied or
                OperationAccountingStatus.PreviewApplied))
            .ToArray();
        string[] expectedOmittedKinds = expectedOmittedKindsCsv.Split(',');
        Assert.NotEmpty(omitted);
        string[] exportOmittedKinds = omitted
            .Select(operation => operation.SemanticKind)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(kind => kind, StringComparer.Ordinal)
            .ToArray();
        Assert.All(expectedOmittedKinds, kind => Assert.Contains(kind, exportOmittedKinds));
        Assert.Contains("SI", exportOmittedKinds);
        Assert.NotEmpty(geometry.DisplayedOverlaySourceLines);
        Assert.All(
            omitted.Where(operation => operation.SemanticKind == "SI"),
            operation => Assert.Contains(
                operation.SourceSpans,
                span => geometry.DisplayedOverlaySourceLines.Any(line =>
                    line >= span.StartLine && line <= span.EndLine)));
        Assert.Equal(expectedOmittedKinds.Length, status.Blockers.Length);
        Assert.Equal(WorkspacePartVisualState.BlockingIssue, status.State);
        Assert.All(status.Blockers, issue =>
        {
            Assert.Contains(
                expectedOmittedKinds,
                kind => issue.Message.Contains(kind, StringComparison.Ordinal));
            Assert.DoesNotContain("certif", issue.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("approx", issue.Message, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    [Trait("FixtureSource", "Local")]
    public void FullyRepresentedPlateFixture_RemainsProcessedWithoutDisplayWarnings()
    {
        SourceSnapshot snapshot = SourceSnapshot.Load(
            TestPaths.Sample("0008-PL0001__DNA__B_196-451x12-7-PL__L282p824.nc1"));
        DstvParseResult parseResult = DstvPartParser.Parse(snapshot);
        GeometryBuildResult geometry = DstvGeometryBuilder.Build(
            parseResult.Part,
            new GeometryBuildOptions
            {
                ArcSegments = 24,
                LegacyPreviewOperationMode =
                    LegacyPreviewOperationMode.ValidatedSolidPreview
            });

        WorkspacePartStatus status = WorkspacePartStatusFactory.FromCompleted(
            snapshot,
            parseResult,
            geometry,
            canonicalResult: null,
            hasUsableGeometry: geometry.SolidMesh.Vertices.Count > 0);

        Assert.Same(WorkspacePartStatus.Processed, status);
        Assert.Empty(status.Blockers);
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
                    "DSTV-SOURCE-ROW-OUTSIDE-BLOCK",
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
        Assert.DoesNotContain(
            failed.Blockers,
            issue => issue.Code == "DSTV-SOURCE-ROW-OUTSIDE-BLOCK");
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
    [InlineData(1, "1 display issue requires attention.")]
    [InlineData(2, "2 display issues require attention.")]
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
