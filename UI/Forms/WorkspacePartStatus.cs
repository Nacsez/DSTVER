using System.Collections.Immutable;
using System.Diagnostics;
using DSTVER.Core.Domain;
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
            WorkspacePartVisualState.BlockingIssue => "Processing error",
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

                string noun = Blockers.Length == 1 ? "blocker" : "blockers";
                return $"{StateText}: {Blockers.Length} {noun}. Right-click this part and choose View Blockers.";
            }
        }
    }

    /// <summary>
    /// Converts retained parser/geometry evidence into a compact Workspace Parts status.
    /// It does not run parsing or geometry and therefore cannot change processing state.
    /// </summary>
    internal static class WorkspacePartStatusFactory
    {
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

            OperationAccountingRecord[] operationAccounting =
                parseResult.Part.OperationAccounting
                    .Concat(geometry.OperationAccounting)
                    .Concat(canonicalResult?.OperationAccounting ?? [])
                    .ToArray();
            IEnumerable<Diagnostic> operationDiagnostics = operationAccounting
                    .Select(record => record.Diagnostic)
                    .OfType<Diagnostic>();

            return FromDiagnostics(
                snapshot,
                parseResult.Diagnostics
                    .Concat(parseResult.Part.Diagnostics)
                    .Concat(geometry.Diagnostics)
                    .Concat(canonicalResult?.Diagnostics ?? [])
                    .Concat(operationDiagnostics),
                hasUsableGeometry,
                operationAccounting);
        }

        internal static WorkspacePartStatus FromDiagnostics(
            SourceSnapshot snapshot,
            IEnumerable<Diagnostic> diagnostics,
            bool hasUsableGeometry,
            IEnumerable<OperationAccountingRecord>? operationAccounting = null)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            ArgumentNullException.ThrowIfNull(diagnostics);
            ImmutableArray<WorkspacePartIssue> blockers = BuildIssues(
                snapshot,
                diagnostics);
            if (operationAccounting is not null)
            {
                blockers = blockers.AddRange(BuildAccountingIssues(
                    snapshot,
                    operationAccounting));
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
                    ? BuildIssues(snapshot, retainedDiagnostics)
                    : ImmutableArray<WorkspacePartIssue>.Empty;
            var failureIssue = new WorkspacePartIssue(
                "DSTVER-PROCESSING-FAILED",
                "Geometry",
                message,
                "The nominal preview may remain visible, but the processed model is unavailable.",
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

        private static ImmutableArray<WorkspacePartIssue> BuildIssues(
            SourceSnapshot snapshot,
            IEnumerable<Diagnostic> diagnostics)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = ImmutableArray.CreateBuilder<WorkspacePartIssue>();
            foreach (Diagnostic diagnostic in diagnostics.Where(item => item.IsBlocking))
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
                    diagnostic.Stage.ToString(),
                    diagnostic.Message,
                    diagnostic.Consequence,
                    diagnostic.Remediation,
                    diagnostic.SourceSpan,
                    ResolveSourceText(snapshot, diagnostic),
                    diagnostic.FeatureId));
            }

            return result.ToImmutable();
        }

        private static ImmutableArray<WorkspacePartIssue> BuildAccountingIssues(
            SourceSnapshot snapshot,
            IEnumerable<OperationAccountingRecord> operationAccounting)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = ImmutableArray.CreateBuilder<WorkspacePartIssue>();
            foreach (OperationAccountingRecord record in operationAccounting.Where(record =>
                         (record.Status is OperationAccountingStatus.Unaccounted or
                             OperationAccountingStatus.DuplicateApplication) &&
                         record.Diagnostic?.IsBlocking != true))
            {
                SourceSpan sourceSpan = record.SourceSpans[0];
                string code;
                string message;
                string consequence;
                string remediation;
                if (record.Status == OperationAccountingStatus.DuplicateApplication)
                {
                    code = DocumentStatusDiagnosticCodes.OperationDuplicate;
                    message = $"The {record.SemanticKind} source operation was applied more than once.";
                    consequence =
                        "The detailed model may contain duplicated material removal or geometry and cannot be treated as reliable.";
                    remediation =
                        "Review the source operation and processing log, then reprocess. If it repeats, report the feature code and source line to the developer.";
                }
                else
                {
                    code = DocumentStatusDiagnosticCodes.OperationUnaccounted;
                    message =
                        $"The {record.SemanticKind} source operation has no applied geometry or explanatory diagnostic.";
                    consequence =
                        "The detailed model may be missing this source operation and cannot be treated as complete.";
                    remediation =
                        "Review the source operation and processing log, then reprocess. If it remains unaccounted, report the feature code and source line to the developer.";
                }

                string identity = string.Join(
                    "|",
                    code,
                    record.SourceFeatureId,
                    sourceSpan.StartLine,
                    sourceSpan.StartColumn);
                if (!seen.Add(identity))
                {
                    continue;
                }

                result.Add(new WorkspacePartIssue(
                    code,
                    "Operation accounting",
                    message,
                    consequence,
                    remediation,
                    sourceSpan,
                    ResolveSourceText(
                        snapshot,
                        sourceSpan,
                        record.Diagnostic?.RawValue,
                        code),
                    record.SourceFeatureId));
            }

            return result.ToImmutable();
        }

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
