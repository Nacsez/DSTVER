using System.Collections.Immutable;
using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Parsing;
using DSTVER.Core.Status;

namespace DSTVER.UI.Forms
{
    internal enum WorkspacePartVisualState
    {
        NotProcessed,
        Processing,
        Processed,
        BlockingIssue
    }

    internal sealed record WorkspacePartIssue(
        string Code,
        string Stage,
        string Message,
        string Consequence,
        string Remediation,
        SourceSpan? SourceSpan,
        string? SourceText,
        string? FeatureId)
    {
        internal string LocationText => SourceSpan is null
            ? "No source line is available."
            : SourceSpan.IsSingleLine
                ? $"Line {SourceSpan.StartLine}, column {SourceSpan.StartColumn}"
                : $"Lines {SourceSpan.StartLine}-{SourceSpan.EndLine}";
    }

    internal sealed record WorkspacePartStatus(
        WorkspacePartVisualState State,
        ImmutableArray<WorkspacePartIssue> Blockers)
    {
        internal static WorkspacePartStatus NotProcessed { get; } =
            new(WorkspacePartVisualState.NotProcessed, ImmutableArray<WorkspacePartIssue>.Empty);

        internal static WorkspacePartStatus Processing { get; } =
            new(WorkspacePartVisualState.Processing, ImmutableArray<WorkspacePartIssue>.Empty);

        internal static WorkspacePartStatus Processed { get; } =
            new(WorkspacePartVisualState.Processed, ImmutableArray<WorkspacePartIssue>.Empty);

        internal bool HasBlockers => !Blockers.IsDefaultOrEmpty;

        internal string StateText => State switch
        {
            WorkspacePartVisualState.NotProcessed => "Not processed",
            WorkspacePartVisualState.Processing => "Processing",
            WorkspacePartVisualState.Processed => "Processed",
            WorkspacePartVisualState.BlockingIssue => "Display issue",
            _ => "Unknown"
        };

        internal string ToolTipText
        {
            get
            {
                if (!HasBlockers)
                {
                    return StateText;
                }

                string noun = Blockers.Length == 1 ? "issue" : "issues";
                return $"{StateText}: {Blockers.Length} display {noun}. " +
                       "Right-click this part and choose View Blockers for details.";
            }
        }
    }

    /// <summary>
    /// Converts retained parser/geometry evidence into a compact Workspace Parts status.
    /// It does not run parsing or geometry and therefore cannot change processing state.
    /// </summary>
    internal static class WorkspacePartStatusFactory
    {
        // These document-level failures prevent a coherent source/display boundary.
        // Broad header and stray-row diagnostics deliberately stay out of this list when
        // usable geometry exists: metadata/trailer defects do not prove a visual omission.
        private static readonly HashSet<string> DocumentVisualIssueCodes = new(
            StringComparer.Ordinal)
        {
            "DSTV-SOURCE-DECODING-ERROR",
            "DSTV-HEADER-INCOMPLETE",
        };

        internal static WorkspacePartStatus FromCompleted(
            SourceSnapshot snapshot,
            DstvParseResult parseResult,
            GeometryBuildResult geometry,
            CanonicalSolidBuildResult? canonicalResult,
            bool hasUsableGeometry)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            ArgumentNullException.ThrowIfNull(parseResult);
            ArgumentNullException.ThrowIfNull(geometry);

            // Geometry is the model actually bound to the viewport. Parser accounting is
            // an intentionally conservative precursor, while a non-presented canonical
            // result describes a separate export/certification path. Merging those ledgers
            // makes one successfully displayed feature look blocked several times over.
            // Project only the final display ledger into the Workspace Parts warning icon.
            WorkspacePartStatus status = FromDiagnostics(
                snapshot,
                parseResult.Diagnostics
                    .Concat(parseResult.Part.Diagnostics)
                    .Concat(geometry.Diagnostics),
                hasUsableGeometry,
                geometry.OperationAccounting,
                geometry.DisplayedOverlaySourceLines,
                ContourDisplayNotice.Read(parseResult.SourceDocument, geometry).ToArray());

            int retainedBlockingDiagnostics = parseResult.Diagnostics
                .Concat(parseResult.Part.Diagnostics)
                .Concat(geometry.Diagnostics)
                .Concat(canonicalResult?.Diagnostics ?? [])
                .Count(diagnostic => diagnostic.IsBlocking);
            int retainedAccountingFindings = parseResult.Part.OperationAccounting
                .Concat(geometry.OperationAccounting)
                .Concat(canonicalResult?.OperationAccounting ?? [])
                .Count(record => record.Status != OperationAccountingStatus.Applied);
            Debug.WriteLine(
                "[DSTVER-PART-DISPLAY-ISSUE-PROJECTION] " +
                $"File={snapshot.CanonicalPath}; " +
                $"RetainedBlockingDiagnostics={retainedBlockingDiagnostics}; " +
                $"RetainedAccountingFindings={retainedAccountingFindings}; " +
                $"VisibleDisplayIssues={status.Blockers.Length}");
            return status;
        }

        internal static WorkspacePartStatus FromDiagnostics(
            SourceSnapshot snapshot,
            IEnumerable<Diagnostic> diagnostics,
            bool hasUsableGeometry,
            IEnumerable<OperationAccountingRecord>? operationAccounting = null,
            IReadOnlySet<int>? displayedOverlaySourceLines = null,
            IReadOnlyList<ContourDisplayNotice>? contourNotices = null)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            ArgumentNullException.ThrowIfNull(diagnostics);
            ImmutableArray<WorkspacePartIssue> blockers = hasUsableGeometry
                ? ImmutableArray<WorkspacePartIssue>.Empty
                : BuildDocumentVisualIssues(snapshot, diagnostics);
            var explainedRows = new HashSet<int>();
            bool stockUnavailable = false;
            foreach (var notice in contourNotices ?? [])
            {
                bool stock = notice.Code == "SECTION-STOCK-UNAVAILABLE";
                stockUnavailable |= stock;
                if (!notice.Partial && notice.Span is { } span)
                    for (int line = span.StartLine; line <= span.EndLine; line++) explainedRows.Add(line);
                string effect = stock ? "The part has no solid to display or export." : notice.Partial
                    ? "The viewport and model exports use the displayed contour approximation."
                    : "The viewport and model exports omit the affected feature.";
                blockers = blockers.Add(new WorkspacePartIssue(notice.Code, "Visual model", notice.Message, effect,
                    "Review the section definition and indicated source geometry, then reprocess the part.",
                    notice.Span, ResolveSourceText(snapshot, notice.Span, null, notice.Code), null));
            }
            if (operationAccounting is not null && !stockUnavailable)
            {
                blockers = blockers.AddRange(BuildDisplayAccountingIssues(
                    snapshot,
                    operationAccounting.Where(record => record.Status != OperationAccountingStatus.Blocked ||
                        !record.SourceSpans.All(span => explainedRows.Contains(span.StartLine) && explainedRows.Contains(span.EndLine))),
                    displayedOverlaySourceLines));
            }

            if (!hasUsableGeometry && blockers.IsEmpty)
            {
                blockers =
                [
                    new WorkspacePartIssue(
                        "DSTVER-PROCESSING-NO-USABLE-GEOMETRY",
                        "Geometry",
                        "Processing did not produce usable display geometry for this part.",
                        "DSTVER cannot display or export a reliable model for this part.",
                        "Review the source profile and operations, then reprocess the part. " +
                        "If the problem remains, capture the diagnostic log for the developer.",
                        null,
                        null,
                        null)
                ];
            }

            return blockers.IsEmpty
                ? WorkspacePartStatus.Processed
                : new WorkspacePartStatus(
                    WorkspacePartVisualState.BlockingIssue,
                    blockers);
        }

        internal static WorkspacePartStatus FromFailure(
            SourceSnapshot? snapshot,
            Exception? exception,
            IEnumerable<Diagnostic>? retainedDiagnostics = null)
        {
            Exception? root = exception?.GetBaseException();
            string message = string.IsNullOrWhiteSpace(root?.Message)
                ? "Detailed geometry processing failed for this part."
                : root.Message.Trim();
            string? sourceText = snapshot is null
                ? null
                : $"Source snapshot: {snapshot.Sha256}";
            ImmutableArray<WorkspacePartIssue> retainedIssues =
                snapshot is not null && retainedDiagnostics is not null
                    ? BuildDocumentVisualIssues(snapshot, retainedDiagnostics)
                    : ImmutableArray<WorkspacePartIssue>.Empty;
            var failureIssue = new WorkspacePartIssue(
                "DSTVER-PROCESSING-FAILED",
                "Geometry",
                message,
                "Detailed geometry is unavailable. The viewport shows only geometry that could be loaded.",
                "Confirm the source file is readable, then use Reprocess. " +
                "If it fails again, capture the diagnostic log for the developer.",
                null,
                sourceText,
                null);
            return new WorkspacePartStatus(
                WorkspacePartVisualState.BlockingIssue,
                retainedIssues.Add(failureIssue));
        }

        internal static WorkspacePartStatus FromQueueState(
            Core.Execution.KeyedBackgroundWorkState state) => state switch
        {
            Core.Execution.KeyedBackgroundWorkState.Queued or
                Core.Execution.KeyedBackgroundWorkState.Running => WorkspacePartStatus.Processing,
            Core.Execution.KeyedBackgroundWorkState.Succeeded => FromFailure(
                null,
                new InvalidDataException(
                    "Processing completed, but its retained result was unavailable for status evaluation.")),
            Core.Execution.KeyedBackgroundWorkState.Failed => FromFailure(null, null),
            _ => WorkspacePartStatus.NotProcessed
        };

        private static ImmutableArray<WorkspacePartIssue> BuildDocumentVisualIssues(
            SourceSnapshot snapshot,
            IEnumerable<Diagnostic> diagnostics)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = ImmutableArray.CreateBuilder<WorkspacePartIssue>();
            foreach (Diagnostic diagnostic in diagnostics.Where(item =>
                         item.IsBlocking && DocumentVisualIssueCodes.Contains(item.Code)))
            {
                string identity = string.Join(
                    "|",
                    diagnostic.Code,
                    diagnostic.Stage,
                    diagnostic.SourceSpan?.StartLine.ToString() ?? string.Empty,
                    diagnostic.SourceSpan?.StartColumn.ToString() ?? string.Empty,
                    diagnostic.FeatureId ?? string.Empty,
                    diagnostic.Message);
                if (!seen.Add(identity))
                {
                    continue;
                }

                result.Add(new WorkspacePartIssue(
                    diagnostic.Code,
                    "Source interpretation",
                    diagnostic.Message,
                    "DSTVER could not reliably interpret this source information, so part " +
                    "of the visual model may be missing or misplaced.",
                    "Review the indicated source row and reprocess the part. If the display " +
                    "still looks incomplete, share the diagnostic log with the developer.",
                    diagnostic.SourceSpan,
                    ResolveSourceText(snapshot, diagnostic),
                    diagnostic.FeatureId));
            }

            return result.ToImmutable();
        }

        private static ImmutableArray<WorkspacePartIssue> BuildDisplayAccountingIssues(
            SourceSnapshot snapshot,
            IEnumerable<OperationAccountingRecord> operationAccounting,
            IReadOnlySet<int>? displayedOverlaySourceLines)
        {
            var result = ImmutableArray.CreateBuilder<WorkspacePartIssue>();
            IEnumerable<IGrouping<(OperationAccountingStatus Status, string Code, string Kind),
                OperationAccountingRecord>> groups = operationAccounting
                .Where(record => IsUserVisibleDisplayOperation(record.SemanticKind) &&
                    !IsRepresentedByDisplayedOverlay(record, displayedOverlaySourceLines) &&
                    record.Status is
                        OperationAccountingStatus.Blocked or
                        OperationAccountingStatus.Unaccounted or
                        OperationAccountingStatus.DuplicateApplication)
                .GroupBy(record => (
                    Status: record.Status,
                    Code: record.Diagnostic?.Code ?? DiagnosticCodeFor(record.Status),
                    Kind: record.SemanticKind),
                    EqualityComparer<(
                        OperationAccountingStatus Status,
                        string Code,
                        string Kind)>.Default)
                .OrderBy(group => group.Min(record => record.SourceSpans[0].StartLine))
                .ThenBy(group => group.Key.Code, StringComparer.Ordinal);

            foreach (IGrouping<(OperationAccountingStatus Status, string Code, string Kind),
                         OperationAccountingRecord> group in groups)
            {
                OperationAccountingRecord[] records = group.ToArray();
                SourceSpan[] spans = records
                    .SelectMany(record => record.SourceSpans)
                    .OrderBy(span => span.StartLine)
                    .ThenBy(span => span.StartColumn)
                    .ToArray();
                SourceSpan first = spans[0];
                SourceSpan last = spans
                    .OrderBy(span => span.EndLine)
                    .ThenBy(span => span.EndColumn)
                    .Last();
                var sourceSpan = new SourceSpan(
                    first.StartLine,
                    first.StartColumn,
                    last.EndLine,
                    last.EndColumn);
                string code = group.Key.Code;
                string message;
                string consequence;
                string remediation;
                string featureNoun = records.Length == 1
                    ? $"{group.Key.Kind} feature"
                    : $"{records.Length:N0} {group.Key.Kind} source rows";
                if (group.Key.Status == OperationAccountingStatus.DuplicateApplication)
                {
                    message = $"DSTVER found more than one display result for the {featureNoun}.";
                    consequence =
                        "The visual model may contain duplicated geometry for the affected source feature.";
                    remediation =
                        "Reprocess the part. If duplicated geometry remains visible, share the source line and diagnostic log with the developer.";
                }
                else if (group.Key.Status == OperationAccountingStatus.Unaccounted)
                {
                    message =
                        $"DSTVER could not confirm a display result for the {featureNoun}.";
                    consequence =
                        "The visual model may be missing the affected source feature.";
                    remediation =
                        "Reprocess the part. If the feature remains missing, share the source line and diagnostic log with the developer.";
                }
                else
                {
                    message = $"DSTVER could not add the {featureNoun} to the displayed model.";
                    consequence = group.Key.Kind is "SI" or "KO" or "PU"
                        ? "The displayed model omits the affected marking."
                        : "This feature is absent from the displayed solid. Review its source row for details.";
                    remediation =
                        "Review the indicated source row and reprocess the part. If the feature remains missing, share the diagnostic log with the developer.";
                }

                result.Add(new WorkspacePartIssue(
                    code,
                    "Visual model",
                    message,
                    consequence,
                    remediation,
                    sourceSpan,
                    ResolveSourceText(
                        snapshot,
                        sourceSpan,
                        records.Length == 1 ? records[0].Diagnostic?.RawValue : null,
                        code),
                    records.Length == 1
                        ? records[0].SourceFeatureId
                        : $"{group.Key.Kind} ({records.Length:N0} source rows)"));
            }

            return result.ToImmutable();
        }

        private static bool IsRepresentedByDisplayedOverlay(
            OperationAccountingRecord record,
            IReadOnlySet<int>? displayedOverlaySourceLines)
        {
            if (displayedOverlaySourceLines is null || displayedOverlaySourceLines.Count == 0)
            {
                return false;
            }

            return record.SemanticKind is "SI" or "KO" or "PU" &&
                   record.SourceSpans.Any(span => displayedOverlaySourceLines.Any(line =>
                       line >= span.StartLine && line <= span.EndLine));
        }

        private static bool IsUserVisibleDisplayOperation(string semanticKind)
        {
            // E1..E9 rows define coordinate frames for plane-scoped content; they are
            // not themselves visible features. A failed dependent S/K/P operation is
            // still reported through its own final display-accounting record.
            return semanticKind.Length != 2 ||
                   char.ToUpperInvariant(semanticKind[0]) != 'E' ||
                   !char.IsDigit(semanticKind[1]);
        }

        private static string DiagnosticCodeFor(OperationAccountingStatus status) => status switch
        {
            OperationAccountingStatus.Unaccounted =>
                DocumentStatusDiagnosticCodes.OperationUnaccounted,
            OperationAccountingStatus.DuplicateApplication =>
                DocumentStatusDiagnosticCodes.OperationDuplicate,
            _ => DocumentStatusDiagnosticCodes.OperationBlocked
        };

        private static string? ResolveSourceText(
            SourceSnapshot snapshot,
            Diagnostic diagnostic) => ResolveSourceText(
                snapshot,
                diagnostic.SourceSpan,
                diagnostic.RawValue,
                diagnostic.Code);

        private static string? ResolveSourceText(
            SourceSnapshot snapshot,
            SourceSpan? sourceSpan,
            string? rawValue,
            string diagnosticCode)
        {
            if (!string.IsNullOrWhiteSpace(rawValue))
            {
                return rawValue.Trim();
            }

            int? line = sourceSpan?.StartLine;
            if (line is null || line < 1 || line > snapshot.LineIndex.Length)
            {
                return null;
            }

            try
            {
                return snapshot.GetLineText(line.Value).Trim();
            }
            catch (Exception ex) when (
                ex is ArgumentOutOfRangeException or InvalidOperationException)
            {
                Debug.WriteLine(
                    "[DSTVER-PART-BLOCKER-SOURCE-CONTEXT-FAILED] " +
                    $"Code={diagnosticCode}; Line={line}; Error={ex.Message}");
                return null;
            }
        }
    }

    internal static class WorkspacePartStatusVisuals
    {
        internal const string NotProcessedSvg =
            "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
            "<rect x='4.5' y='4.5' width='15' height='15' rx='1.5' fill='none' stroke='#7D8590' stroke-width='2.5'/></svg>";

        internal const string ProcessingSvg =
            "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
            "<circle cx='12' cy='12' r='7.5' fill='#F5C542' stroke='#806000' stroke-width='1.75'/></svg>";

        internal const string ProcessedSvg =
            "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
            "<rect x='4.5' y='4.5' width='15' height='15' rx='1.5' fill='#36B37E' stroke='#126649' stroke-width='1.75'/></svg>";

        internal const string BlockingIssueSvg =
            "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
            "<path d='M12 3.3L21 19.2H3L12 3.3Z' fill='#F59E0B' stroke='#7A4500' stroke-width='1.5' stroke-linejoin='round'/>" +
            "<path d='M12 8V13.3' stroke='#3B2500' stroke-width='2.2' stroke-linecap='round'/>" +
            "<circle cx='12' cy='16.6' r='1.2' fill='#3B2500'/></svg>";

        internal static string GetSvg(WorkspacePartVisualState state) => state switch
        {
            WorkspacePartVisualState.NotProcessed => NotProcessedSvg,
            WorkspacePartVisualState.Processing => ProcessingSvg,
            WorkspacePartVisualState.Processed => ProcessedSvg,
            WorkspacePartVisualState.BlockingIssue => BlockingIssueSvg,
            _ => NotProcessedSvg
        };

        internal static void Apply(
            AntdUI.TreeItem item,
            FileNode fileNode,
            WorkspacePartStatus status)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(fileNode);
            ArgumentNullException.ThrowIfNull(status);

            // Text is intentionally only the source filename. The compact vector glyph
            // carries the visible state; Name and the hover tooltip retain spoken detail.
            item.Text = fileNode.FileName;
            item.Name = $"{fileNode.FileName}; {status.StateText}";
            item.Icon = null;
            item.IconSvg = GetSvg(status.State);
        }
    }
}
