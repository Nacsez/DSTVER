using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Execution;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Status;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private AntdUI.TreeItem? lastSingleImport;

        private void UpdateImportAction()
        {
            if (lastSingleImport is not null && (!projectTreeView.ContainsPartItem(lastSingleImport) ||
                ReferenceEquals(projectTreeView.SelectItem, lastSingleImport))) lastSingleImport = null;
            statusBar.SetAction(lastSingleImport is null ? null : "Show imported part");
        }

        private void ShowImportedPart(string? path = null)
        {
            var node = path is null ? lastSingleImport : projectTreeView.PartItems.FirstOrDefault(item =>
                item.Tag is FileNode part && string.Equals(part.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (node is null || !projectTreeView.ContainsPartItem(node)) return;
            projectTreeView.SelectPartItem(node);
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            BringToFront(); Activate();
        }

        private static readonly string[] HeaderFieldLabels =
        [
            "Start File",
            "Comment Line",
            "Order Identification",
            "Drawing Identification",
            "Phase Identification",
            "Piece Identification",
            "Steel Quality",
            "Quantity Of Pieces",
            "Profile",
            "Code Profile",
            "Length",
            "Profile Height",
            "Flange Width",
            "Flange Thickness",
            "Web Thickness",
            "Radius",
            "Weight By Meter",
            "Painting Surface By Meter",
            "Web Start Cut",
            "Web End Cut",
            "Flange Start Cut",
            "Flange End Cut",
            "Text Info On Piece 1",
            "Text Info On Piece 2",
            "Text Info On Piece 3",
            "Text Info On Piece 4"
        ];

        private async void glControl_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files) return;
            long workspaceGeneration = importWorkspaceGeneration.Capture();
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in files)
            {
                if (!CanContinueImport(workspaceGeneration)) break;
                if (DstvFileTypes.Supports(filePath))
                {
                    AntdUI.TreeItem? imported = await ImportFileAsync(
                        filePath,
                        workspaceGeneration,
                        selectAfterImport: false,
                        refreshWorkspacePartView: false);
                    if (imported is not null) importedNodes.Add(imported);
                }
            }

            await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);
        }

        private void glControl_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) != true) { e.Effect = DragDropEffects.None; return; }
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            bool ok = files.Any(DstvFileTypes.Supports);
            e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void projectTreeView_AfterSelect()
        {
            if (projectTreeView.SuppressDisplaySelectionChange)
            {
                return;
            }

            projectTreeView.SynchronizeSingleSelectionFromDisplayChange();
            if (projectTreeView.SelectItem?.Tag is FileNode fileNode) LoadFileData(fileNode);
            RefreshCommandStates();
        }

        private async void openFileButton_Click(object? sender, EventArgs e)
        {
            importFileDialog.FileName = string.Empty;
            importFileDialog.InitialDirectory = ResolveExportDirectory(appSettings.ImportPath);
            if (importFileDialog.ShowDialog(this) != DialogResult.OK) return;
            long workspaceGeneration = importWorkspaceGeneration.Capture();
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in importFileDialog.FileNames)
            {
                if (!CanContinueImport(workspaceGeneration)) break;
                AntdUI.TreeItem? imported = await ImportFileAsync(
                    filePath,
                    workspaceGeneration,
                    selectAfterImport: false,
                    refreshWorkspacePartView: false);
                if (imported is not null) importedNodes.Add(imported);
            }

            await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);
        }

        private void clearPartButton_Click(object? sender, EventArgs e)
        {
            if (RejectWorkspaceMutationDuringPreviewExport("Remove Part"))
            {
                return;
            }

            AntdUI.TreeItem[] selectedNodes = GetProjectPartActionItems().ToArray();
            if (selectedNodes.Length == 0)
            {
                SetStatus("No part selected.", true);
                return;
            }

            AntdUI.TreeItem? displayedNode = projectTreeView.SelectItem;
            bool displayedRemoved = displayedNode is not null &&
                                    selectedNodes.Contains(displayedNode);
            int removedIndex = selectedNodes.Min(projectTreeView.IndexOfPartItem);
            FileNode[] removedFiles = selectedNodes
                .Select(node => node.Tag)
                .OfType<FileNode>()
                .Distinct()
                .ToArray();
            AbandonRemovedPartBatchWork(removedFiles);
            foreach (FileNode removedFile in removedFiles)
            {
                RemovePartProcessing(removedFile);
            }

            if (selectedNodes.Length == projectTreeView.PartCount)
            {
                projectTreeView.ClearItemsAndInvalidate();
            }
            else
            {
                projectTreeView.RemovePartItems(selectedNodes);
                ApplyWorkspacePartView(resetGroupExpansion: false);
            }

            if (projectTreeView.PartCount > 0)
            {
                if (displayedRemoved ||
                    displayedNode is null ||
                    !projectTreeView.ContainsPartItem(displayedNode))
                {
                    IReadOnlyList<AntdUI.TreeItem> remainingParts = projectTreeView.PartItems;
                    projectTreeView.SelectPartItem(
                        remainingParts[Math.Min(removedIndex, remainingParts.Count - 1)]);
                }
                else
                {
                    projectTreeView.ResetActionSelectionToDisplayedItem();
                }
            }
            else
            {
                ClearLoadedData();
            }

            string label = selectedNodes.Length == 1 ? "part" : "parts";
            Debug.WriteLine(
                $"[DSTV-PART-BATCH-REMOVE] Count={selectedNodes.Length}; " +
                $"DisplayedRemoved={displayedRemoved}");
            SetStatus($"{selectedNodes.Length:N0} selected {label} removed.");
            RefreshCommandStates();
        }

        private void AbandonRemovedPartBatchWork(IEnumerable<FileNode> removedFiles)
        {
            int abandoned = partBatchProgress.AbandonKeys(
                removedFiles,
                out KeyedBatchProgressSnapshot progress);
            if (abandoned == 0)
            {
                return;
            }

            WriteGeometryDiagnostic(
                "[DSTV-PART-BATCH-ABANDONED] " +
                $"Batch={progress.Generation}; WorkItems={abandoned}; " +
                $"Remaining={progress.Completed}/{progress.Total}; Failures={progress.Failures}");
            UpdateImportBatchProgress(progress);
        }

        private void clearAllPartsButton_Click(object? sender, EventArgs e)
        {
            if (RejectWorkspaceMutationDuringPreviewExport("Clear All"))
            {
                return;
            }

            int loadedPartCount = projectTreeView.PartItems
                .Select(item => item.Tag)
                .OfType<FileNode>()
                .Count();
            if (loadedPartCount == 0)
            {
                return;
            }

            string partLabel = loadedPartCount == 1 ? "part" : "parts";
            bool confirmed = ThemedDialog.Confirm(
                this,
                "Clear All Parts?",
                $"Remove all {loadedPartCount:N0} loaded {partLabel} from this workspace?\n\n" +
                "This clears Workspace Parts and cancels retained processing.\n\n" +
                "Your NC1 source files remain on disk. Nothing is deleted.",
                "Clear all");
            if (!confirmed)
            {
                return;
            }

            importWorkspaceGeneration.Invalidate();
            sourceReloadRequests.InvalidateAll();
            partBatchProgress.Reset();
            statusBar.HideProgress();
            foreach (FileNode fileNode in projectTreeView.PartItems
                         .Select(item => item.Tag)
                         .OfType<FileNode>()
                         .ToArray())
            {
                RemovePartProcessing(fileNode);
            }
            projectTreeView.ClearItemsAndInvalidate();
            ClearWorkspacePartMetadata();
            ClearLoadedData();
            SetStatus("All parts removed.");
            RefreshCommandStates();
        }

        private async void exportSTLButton_Click(object? sender, EventArgs e)
        {
            if (previewExportInProgress)
            {
                SetStatus("Export STL is unavailable while another preview export is running.", true);
                return;
            }

            if (projectTreeView.IsDisplaySelectionOnly)
            {
                await ExecutePreviewExportRouteAsync(PreviewExportFormat.StlValidatedBeta);
                return;
            }

            await ExecuteBatchPreviewExportRouteAsync(PreviewExportFormat.StlValidatedBeta);
        }

        private async void exportSTEPButton_Click(object? sender, EventArgs e)
        {
            if (previewExportInProgress)
            {
                SetStatus("Export STEP is unavailable while another preview export is running.", true);
                return;
            }

            if (projectTreeView.IsDisplaySelectionOnly)
            {
                await ExecutePreviewExportRouteAsync(PreviewExportFormat.StepFacetedBeta);
                return;
            }

            await ExecuteBatchPreviewExportRouteAsync(PreviewExportFormat.StepFacetedBeta);
        }

        private CancellationTokenSource BeginPreviewExportOperation()
        {
            if (mainFormClosing || previewExportInProgress)
            {
                throw new InvalidOperationException(
                    "A preview export cannot begin while the application is closing or another export is active.");
            }

            var cancellation = new CancellationTokenSource();
            previewExportCancellation = cancellation;
            previewExportInProgress = true;
            RefreshCommandStates();
            return cancellation;
        }

        private void CompletePreviewExportOperation(CancellationTokenSource cancellation)
        {
            ArgumentNullException.ThrowIfNull(cancellation);
            if (ReferenceEquals(previewExportCancellation, cancellation))
            {
                previewExportCancellation = null;
                previewExportInProgress = false;
            }

            cancellation.Dispose();
            if (!mainFormClosing && !IsDisposed)
            {
                RefreshCommandStates();
            }
        }

        private void CancelActivePreviewExport(string reason)
        {
            CancellationTokenSource? cancellation = previewExportCancellation;
            if (cancellation is null)
            {
                return;
            }

            Debug.WriteLine(
                $"[DSTV-PREVIEW-EXPORT-CANCEL-REQUESTED] Reason={reason}; " +
                $"Closing={mainFormClosing}");
            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The completing continuation won the race and already released it.
            }
        }

        private bool RejectWorkspaceMutationDuringPreviewExport(string action)
        {
            if (!previewExportInProgress)
            {
                return false;
            }

            Debug.WriteLine(
                $"[DSTV-WORKSPACE-MUTATION-BLOCKED] Action={action}; Reason=PreviewExportActive");
            SetStatus($"{action} is unavailable while a preview export is writing files.", true);
            return true;
        }

        private bool TryCreatePreviewExportCandidate(
            FileNode fileNode,
            out BatchPreviewExportCandidate candidate,
            out string unavailableReason)
        {
            ArgumentNullException.ThrowIfNull(fileNode);
            candidate = null!;
            if (mainFormClosing)
            {
                unavailableReason = "the application is closing";
                return false;
            }

            if (sourceReloadRequests.IsActive(fileNode))
            {
                unavailableReason = "the source snapshot is being refreshed";
                return false;
            }

            if (fileNode.SourceSnapshot is not SourceSnapshot sourceSnapshot)
            {
                unavailableReason = "source snapshot is unavailable";
                return false;
            }

            if (!partProcessingQueue.TryGetCurrentSucceeded(
                    fileNode,
                    out GeometryWorkPayload payload))
            {
                unavailableReason = "processed geometry is not retained yet";
                return false;
            }

            if (payload.Part.SourceSnapshot is not SourceSnapshot payloadSnapshot ||
                !ReferenceEquals(sourceSnapshot, payloadSnapshot))
            {
                unavailableReason = "retained geometry does not match the current source snapshot";
                return false;
            }

            GeometryBuildResult geometry = payload.Presentation.Geometry;
            if (!HasUsableProcessedGeometry(geometry) ||
                geometry.SolidMesh.Vertices.Count == 0 ||
                (geometry.SolidMesh.Triangles.Count == 0 &&
                 geometry.SolidMesh.Indices.Count == 0))
            {
                unavailableReason = "retained solid geometry is unavailable";
                return false;
            }

            DocumentStatusResult status = EvaluateRetainedDocumentStatus(
                sourceSnapshot,
                payload.Part,
                geometry,
                payload.Presentation.CanonicalResult);
            if (status.Badge is not
                (DocumentStatusBadge.Approximate or DocumentStatusBadge.Validated))
            {
                unavailableReason = status.Badge switch
                {
                    DocumentStatusBadge.Unsupported => "retained document status is unsupported",
                    DocumentStatusBadge.Invalid => "retained document status is invalid",
                    _ => "retained document status is not exportable"
                };
                return false;
            }

            candidate = new BatchPreviewExportCandidate(
                fileNode,
                sourceSnapshot,
                sourceSnapshot.CanonicalPath,
                Path.GetFileName(sourceSnapshot.CanonicalPath),
                payload,
                status);
            unavailableReason = string.Empty;
            return true;
        }

        private bool IsPreviewExportCandidateCurrent(
            BatchPreviewExportCandidate candidate,
            out string unavailableReason)
        {
            ArgumentNullException.ThrowIfNull(candidate);
            if (mainFormClosing)
            {
                unavailableReason = "the application is closing";
                return false;
            }

            if (sourceReloadRequests.IsActive(candidate.FileNode))
            {
                unavailableReason = "the source snapshot is being refreshed";
                return false;
            }

            if (!projectTreeView.PartItems
                    .Any(item => ReferenceEquals(item.Tag, candidate.FileNode)))
            {
                unavailableReason = "the part is no longer in the workspace";
                return false;
            }

            if (!ReferenceEquals(
                    candidate.FileNode.SourceSnapshot,
                    candidate.SourceSnapshot))
            {
                unavailableReason = "the source snapshot changed after export was requested";
                return false;
            }

            if (!partProcessingQueue.TryGetCurrentSucceeded(
                    candidate.FileNode,
                    out GeometryWorkPayload retainedPayload) ||
                !ReferenceEquals(retainedPayload, candidate.Payload))
            {
                unavailableReason = "the retained geometry was replaced after export was requested";
                return false;
            }

            if (!ReferenceEquals(
                    candidate.Payload.Part.SourceSnapshot,
                    candidate.SourceSnapshot))
            {
                unavailableReason = "retained geometry provenance no longer matches the source snapshot";
                return false;
            }

            if (candidate.Status.Badge is not
                (DocumentStatusBadge.Approximate or DocumentStatusBadge.Validated))
            {
                unavailableReason = "retained document status is no longer exportable";
                return false;
            }

            unavailableReason = string.Empty;
            return true;
        }

        /// <summary>
        /// Exports a detached or multi-part action selection without changing the
        /// viewport/inspector SelectItem. One folder is chosen, each retained mesh is
        /// independently preflighted, and existing destinations are never overwritten.
        /// </summary>
        private async Task ExecuteBatchPreviewExportRouteAsync(PreviewExportFormat format)
        {
            bool isStep = format == PreviewExportFormat.StepFacetedBeta;
            string formatName = isStep ? "Export STEP" : "Export STL";
            FileNode[] selectedFiles = GetProjectPartActionItems()
                .Select(item => item.Tag)
                .OfType<FileNode>()
                .Distinct()
                .ToArray();
            var candidates = new List<BatchPreviewExportCandidate>(selectedFiles.Length);
            var skipped = new List<string>();
            foreach (FileNode fileNode in selectedFiles)
            {
                if (TryCreatePreviewExportCandidate(
                        fileNode,
                        out BatchPreviewExportCandidate candidate,
                        out string unavailableReason))
                {
                    candidates.Add(candidate);
                }
                else
                {
                    skipped.Add($"{fileNode.FileName}: {unavailableReason}");
                }
            }

            if (candidates.Count == 0)
            {
                string details = skipped.Count == 0
                    ? "No parts are selected."
                    : string.Join("\n", skipped.Take(12));
                SetStatus($"{formatName} blocked: no selected part has retained exportable geometry.");
                ThemedDialog.Warning(
                    this,
                    $"{formatName} Unavailable",
                    "None of the selected parts has retained exportable geometry.\n\n" +
                    details +
                    "\n\nNo file was written.");
                return;
            }

            string disclosure = FormatDisplayAccounting(candidates.SelectMany(candidate =>
                GetBatchExportAccounting(candidate.Payload)));
            string formatDetails = isStep
                ? "Each part is written as a shading-capable AP203 FACETED_BREP/CLOSED_SHELL. Curves are represented by polygonal facets."
                : "Each part is written as a deterministic ASCII STL. Millimetres are assumed.";
            bool acknowledged = ThemedDialog.Confirm(
                this,
                $"Confirm Batch {formatName}",
                $"{PreviewExportRequest.DisplayModelReviewStatement}\n\n" +
                $"{formatDetails}\n\n" +
                $"Selected parts: {selectedFiles.Length:N0}\n" +
                $"Ready for individual mesh preflight: {candidates.Count:N0}\n" +
                $"Not ready and skipped: {skipped.Count:N0}\n" +
                $"{disclosure}\n\n" +
                "Display line overlays, markings, and unresolved/unapplied DSTV operations are excluded. " +
                "Existing files in the chosen folder are preserved; DSTVER chooses a non-colliding name.\n\n" +
                "Continue and choose one output folder?",
                "Choose output folder");
            if (!acknowledged)
            {
                SetStatus($"Batch {formatName} cancelled before choosing a folder.");
                return;
            }

            string initialDirectory = ResolveExportDirectory(
                isStep ? appSettings.StepPath : appSettings.StlPath);
            using var folderDialog = new FolderBrowserDialog
            {
                Description = $"Choose a folder for {candidates.Count:N0} {formatName} files",
                InitialDirectory = initialDirectory,
                ShowNewFolderButton = true,
                UseDescriptionForTitle = true
            };
            if (folderDialog.ShowDialog(this) != DialogResult.OK ||
                string.IsNullOrWhiteSpace(folderDialog.SelectedPath))
            {
                SetStatus($"Batch {formatName} cancelled; no file was written.");
                return;
            }

            string outputDirectory = Path.GetFullPath(folderDialog.SelectedPath);
            string configuredNamingMask = isStep
                ? appSettings.StepNamingMask
                : appSettings.StlNamingMask;
            string namingMask = ExportFileNaming.TryNormalizeModelMask(
                configuredNamingMask,
                out string normalizedNamingMask)
                    ? normalizedNamingMask
                    : ExportFileNaming.DefaultModelMask;
            DateTime batchTimestamp = DateTime.Now;
            var reservedDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var completed = new List<string>();
            var blocked = new List<string>();
            var failed = new List<string>();
            var cancelled = new List<string>();

            if (mainFormClosing || previewExportInProgress)
            {
                return;
            }

            CancellationTokenSource exportCancellation = BeginPreviewExportOperation();
            CancellationToken cancellationToken = exportCancellation.Token;
            statusBar.ShowProgress($"{formatName} 0/{candidates.Count:N0}", 0D);
            Debug.WriteLine(
                $"[DSTV-PREVIEW-EXPORT-BATCH-START] Format={format}; " +
                $"Selected={selectedFiles.Length}; Ready={candidates.Count}; Skipped={skipped.Count}; " +
                $"Display={((projectTreeView.SelectItem?.Tag as FileNode)?.FileName ?? "none")}; " +
                $"Directory={outputDirectory}");
            try
            {
                for (int index = 0; index < candidates.Count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    BatchPreviewExportCandidate candidate = candidates[index];
                    FileNode fileNode = candidate.FileNode;
                    GeometryWorkPayload payload = candidate.Payload;
                    if (!IsPreviewExportCandidateCurrent(
                            candidate,
                            out string staleReason))
                    {
                        skipped.Add($"{candidate.SourceFileName}: {staleReason}");
                        Debug.WriteLine(
                            $"[DSTV-PREVIEW-EXPORT-BATCH-ITEM-STALE] Format={format}; " +
                            $"Index={index + 1}; Total={candidates.Count}; " +
                            $"File={candidate.SourceFileName}; Reason={staleReason}");
                        statusBar.ShowProgress(
                            $"{formatName} {index + 1:N0}/{candidates.Count:N0}",
                            (index + 1) / (double)Math.Max(1, candidates.Count));
                        continue;
                    }

                    string generatedFileName = isStep
                        ? ExportFileNaming.BuildFacetedStepFileName(
                            namingMask,
                            candidate.SourcePath,
                            batchTimestamp,
                            payload.Part.Header)
                        : ExportFileNaming.BuildValidatedStlFileName(
                            namingMask,
                            candidate.SourcePath,
                            batchTimestamp,
                            payload.Part.Header);
                    string destinationPath = ReserveBatchExportDestination(
                        outputDirectory,
                        generatedFileName,
                        format,
                        reservedDestinations);
                    IEnumerable<OperationAccountingRecord> accounting =
                        GetBatchExportAccounting(payload);
                    var request = new PreviewExportRequest(
                        format,
                        destinationPath,
                        candidate.SourceSnapshot.Sha256,
                        payload.Presentation.Geometry.Fidelity,
                        payload.Part.SemanticCompleteness,
                        accounting,
                        Path.GetFileNameWithoutExtension(candidate.SourcePath));

                    statusBar.ShowProgress(
                        $"{formatName} {index + 1:N0}/{candidates.Count:N0}",
                        index / (double)Math.Max(1, candidates.Count));
                    statusBar.Message =
                        $"Writing {fileNode.FileName} without changing the displayed part.";
                    Debug.WriteLine(
                        $"[DSTV-PREVIEW-EXPORT-BATCH-ITEM-START] Format={format}; " +
                        $"Index={index + 1}; Total={candidates.Count}; File={fileNode.FileName}; " +
                        $"Destination={destinationPath}");

                    Mesh exportMesh = payload.Presentation.Geometry.SolidMesh;
                    PreviewExportReport report = await Task.Run(
                        () => previewExportService.ExportAsync(
                            request,
                            exportMesh,
                            cancellationToken));
                    if (mainFormClosing)
                    {
                        return;
                    }

                    string result = $"{candidate.SourceFileName}: {report.Outcome}";
                    if (report.Succeeded)
                    {
                        completed.Add(result);
                    }
                    else if (report.Outcome == PreviewExportOutcome.Blocked)
                    {
                        string issue = report.Issues.FirstOrDefault()?.Message ??
                                       "mesh preflight blocked the export";
                        blocked.Add($"{candidate.SourceFileName}: {issue}");
                    }
                    else if (report.Outcome == PreviewExportOutcome.Cancelled)
                    {
                        string issue = report.Issues.FirstOrDefault()?.Message ??
                                       "export was cancelled";
                        cancelled.Add($"{candidate.SourceFileName}: {issue}");
                    }
                    else
                    {
                        string issue = report.Issues.FirstOrDefault()?.Message ??
                                       "export did not complete";
                        failed.Add($"{candidate.SourceFileName}: {issue}");
                    }

                    Debug.WriteLine(
                        $"[DSTV-PREVIEW-EXPORT-BATCH-ITEM-{report.Outcome.ToString().ToUpperInvariant()}] " +
                        $"Format={format}; File={fileNode.FileName}; Destination={destinationPath}; " +
                        $"Vertices={report.VertexCount}; Triangles={report.TriangleCount}; " +
                        $"Issues={report.Issues.Length}");
                    statusBar.ShowProgress(
                        $"{formatName} {index + 1:N0}/{candidates.Count:N0}",
                        (index + 1) / (double)Math.Max(1, candidates.Count));
                    if (report.Outcome == PreviewExportOutcome.Cancelled)
                    {
                        break;
                    }
                }

                string summary =
                    $"Completed: {completed.Count:N0}\n" +
                    $"Blocked by mesh preflight: {blocked.Count:N0}\n" +
                    $"Failed: {failed.Count:N0}\n" +
                    $"Cancelled: {cancelled.Count:N0}\n" +
                    $"Skipped before preflight: {skipped.Count:N0}\n\n" +
                    $"Source operations in the {candidates.Count:N0} preflight candidate(s):\n{disclosure}\n" +
                    BuildBatchExportIssueSummary(skipped, blocked, failed, cancelled) +
                    $"\nOutput folder:\n{outputDirectory}";
                SetStatus(
                    $"Batch {formatName}: {completed.Count:N0} completed, " +
                    $"{blocked.Count + failed.Count + cancelled.Count + skipped.Count:N0} not written.");
                bool allSelectedPartsWritten =
                    completed.Count == selectedFiles.Length &&
                    blocked.Count == 0 &&
                    failed.Count == 0 &&
                    cancelled.Count == 0 &&
                    skipped.Count == 0;
                if (allSelectedPartsWritten)
                {
                    ThemedDialog.Success(this, $"Batch {formatName} Complete", summary);
                }
                else
                {
                    string title = completed.Count > 0
                        ? $"Batch {formatName} Complete With Issues"
                        : $"Batch {formatName} Did Not Write Files";
                    ThemedDialog.Warning(this, title, summary);
                }
            }
            catch (OperationCanceledException ex)
            {
                Debug.WriteLine($"[DSTV-PREVIEW-EXPORT-BATCH-CANCELLED] {ex.Message}");
                if (!mainFormClosing)
                {
                    SetStatus($"Batch {formatName} cancelled; completed files were preserved.");
                    ThemedDialog.Info(
                        this,
                        $"Batch {formatName} Cancelled",
                        $"Batch {formatName} was cancelled.\n\n" +
                        $"Completed before cancellation: {completed.Count:N0}\n" +
                        "Each completed destination remains valid; no partial destination was committed.");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DSTV-PREVIEW-EXPORT-BATCH-FAILED] {ex}");
                if (!mainFormClosing)
                {
                    SetStatus($"Batch {formatName} failed; prior destinations were preserved.");
                    ThemedDialog.Error(
                        this,
                        $"Batch {formatName} Failed",
                        $"Batch {formatName} failed.\n\n{ex.Message}\n\n" +
                        "Each destination is written atomically; existing files were preserved.");
                }
            }
            finally
            {
                CompletePreviewExportOperation(exportCancellation);
                if (!mainFormClosing)
                {
                    HideGeometryProgressUnlessBatchActive();
                }
            }
        }

        private static IEnumerable<OperationAccountingRecord> GetBatchExportAccounting(
            GeometryWorkPayload payload) =>
            payload.Presentation.Geometry.OperationAccounting.IsEmpty
                ? payload.Part.OperationAccounting
                : payload.Presentation.Geometry.OperationAccounting;

        private static string ReserveBatchExportDestination(
            string directory,
            string generatedFileName,
            PreviewExportFormat format,
            ISet<string> reservedDestinations)
        {
            string requiredSuffix = format == PreviewExportFormat.StepFacetedBeta
                ? ".faceted-beta.step"
                : ".validated-beta.stl";
            string normalizedName;
            if (generatedFileName.EndsWith(
                    requiredSuffix,
                    StringComparison.OrdinalIgnoreCase))
            {
                normalizedName = Path.GetFileName(generatedFileName);
            }
            else
            {
                string unnormalizedPath = Path.Combine(directory, generatedFileName);
                string normalizedPath = format == PreviewExportFormat.StepFacetedBeta
                    ? ExportFileNaming.NormalizeFacetedStepDestination(unnormalizedPath)
                    : ExportFileNaming.NormalizeValidatedStlDestination(unnormalizedPath);
                normalizedName = Path.GetFileName(normalizedPath);
            }
            string stem = normalizedName[..^requiredSuffix.Length];
            int copyIndex = 1;
            while (true)
            {
                string candidateName = copyIndex == 1
                    ? normalizedName
                    : $"{stem}_{copyIndex}{requiredSuffix}";
                string candidatePath = Path.GetFullPath(Path.Combine(directory, candidateName));
                if (!File.Exists(candidatePath) && reservedDestinations.Add(candidatePath))
                {
                    if (copyIndex > 1)
                    {
                        Debug.WriteLine(
                            $"[DSTV-PREVIEW-EXPORT-BATCH-RENAME] " +
                            $"Original={normalizedName}; Reserved={candidateName}");
                    }
                    return candidatePath;
                }
                copyIndex++;
            }
        }

        private static string BuildBatchExportIssueSummary(
            IEnumerable<string> skipped,
            IEnumerable<string> blocked,
            IEnumerable<string> failed,
            IEnumerable<string> cancelled)
        {
            string[] issues = skipped
                .Select(issue => $"Skipped - {issue}")
                .Concat(blocked.Select(issue => $"Blocked - {issue}"))
                .Concat(failed.Select(issue => $"Failed - {issue}"))
                .Concat(cancelled.Select(issue => $"Cancelled - {issue}"))
                .Take(12)
                .ToArray();
            return issues.Length == 0
                ? "All ready parts passed preflight and were written atomically.\n"
                : string.Join("\n", issues) + "\n";
        }

        private sealed record BatchPreviewExportCandidate(
            FileNode FileNode,
            SourceSnapshot SourceSnapshot,
            string SourcePath,
            string SourceFileName,
            GeometryWorkPayload Payload,
            DocumentStatusResult Status);

        /// <summary>
        /// The single UI route for faceted display-model output. Certified export
        /// remains governed by DocumentStatusResult.Commands.CanExport; this separate
        /// route carries its own topology gate and representation disclosure.
        /// </summary>
        private async Task ExecutePreviewExportRouteAsync(PreviewExportFormat format)
        {
            RefreshDocumentStatus();

            bool isStep = format == PreviewExportFormat.StepFacetedBeta;
            string formatName = isStep ? "Export STEP" : "Export STL";
            string unavailableReason = "select a processed part in Workspace Parts";
            if (projectTreeView.SelectItem?.Tag is not FileNode fileNode ||
                !TryCreatePreviewExportCandidate(
                    fileNode,
                    out BatchPreviewExportCandidate candidate,
                    out unavailableReason))
            {
                string reason = string.IsNullOrWhiteSpace(unavailableReason)
                    ? "No usable, processed display geometry is available."
                    : unavailableReason;
                SetStatus($"{formatName} blocked: {reason}");
                ThemedDialog.Warning(
                    this,
                    $"{formatName} Unavailable",
                    $"{formatName} is unavailable.\n\n{reason}\n\nNo file was written.");
                return;
            }

            GeometryWorkPayload payload = candidate.Payload;
            IEnumerable<OperationAccountingRecord> accounting =
                GetBatchExportAccounting(payload);
            string disclosure = FormatDisplayAccounting(accounting);
            string formatDetails = isStep
                ? "This writes a shading-capable AP203 FACETED_BREP/CLOSED_SHELL from the validated display mesh. Curves are represented by polygonal facets."
                : "This writes the validated closed display mesh as deterministic ASCII STL. Millimetres are assumed.";
            bool acknowledged = ThemedDialog.Confirm(
                this,
                $"Confirm {formatName}",
                $"{PreviewExportRequest.DisplayModelReviewStatement}\n\n" +
                $"{formatDetails}\n\n" +
                "Display line overlays, markings, and unresolved/unapplied DSTV operations are excluded.\n" +
                $"{disclosure}\n\n" +
                $"The filename will end in {(isStep ? ".faceted-beta.step" : ".validated-beta.stl")}.\n\nContinue and choose an output file?",
                "Choose output file");
            if (!acknowledged)
            {
                SetStatus($"{formatName} cancelled before choosing a destination.");
                return;
            }

            string sourceName = Path.GetFileNameWithoutExtension(candidate.SourcePath);
            string configuredNamingMask = isStep
                ? appSettings.StepNamingMask
                : appSettings.StlNamingMask;
            string namingMask = ExportFileNaming.TryNormalizeModelMask(
                configuredNamingMask,
                out string normalizedNamingMask)
                    ? normalizedNamingMask
                    : ExportFileNaming.DefaultModelMask;
            string defaultFileName = isStep
                ? ExportFileNaming.BuildFacetedStepFileName(
                    namingMask,
                    candidate.SourcePath,
                    DateTime.Now,
                    payload.Part.Header)
                : ExportFileNaming.BuildValidatedStlFileName(
                    namingMask,
                    candidate.SourcePath,
                    DateTime.Now,
                    payload.Part.Header);
            string initialDirectory = ResolveExportDirectory(
                isStep ? appSettings.StepPath : appSettings.StlPath);
            using var saveDialog = new SaveFileDialog
            {
                Title = $"{formatName} Display Model",
                Filter = isStep
                    ? "Faceted STEP beta (*.faceted-beta.step)|*.faceted-beta.step|STEP files (*.step;*.stp)|*.step;*.stp|All files (*.*)|*.*"
                    : "Validated STL beta (*.validated-beta.stl)|*.validated-beta.stl|STL files (*.stl)|*.stl|All files (*.*)|*.*",
                DefaultExt = isStep ? "step" : "stl",
                AddExtension = true,
                OverwritePrompt = true,
                CheckPathExists = true,
                RestoreDirectory = true,
                InitialDirectory = initialDirectory,
                // Keep FileName as a basename. InitialDirectory owns folder navigation;
                // combining the two makes Windows dialogs display inconsistent paths.
                FileName = defaultFileName
            };
            if (saveDialog.ShowDialog(this) != DialogResult.OK)
            {
                SetStatus($"{formatName} cancelled; no file was written.");
                return;
            }

            string destinationPath = isStep
                ? ExportFileNaming.NormalizeFacetedStepDestination(saveDialog.FileName)
                : ExportFileNaming.NormalizeValidatedStlDestination(saveDialog.FileName);
            bool normalizedDestinationExists = File.Exists(destinationPath);
            if (ExportFileNaming.RequiresNormalizedDestinationOverwriteConfirmation(
                    saveDialog.FileName,
                    destinationPath,
                    normalizedDestinationExists))
            {
                bool replaceConfirmed = ThemedDialog.Confirm(
                    this,
                    $"{formatName} Destination Exists",
                    "DSTVER added the required beta disclosure suffix to the selected name.\n\n" +
                    "The resulting file already exists:\n" +
                    $"{destinationPath}\n\n" +
                    "Replace that existing file?",
                    "Replace file");
                if (!replaceConfirmed)
                {
                    SetStatus($"{formatName} cancelled; existing destination was preserved.");
                    return;
                }
            }

            if (mainFormClosing || previewExportInProgress)
            {
                return;
            }

            CancellationTokenSource exportCancellation = BeginPreviewExportOperation();
            CancellationToken cancellationToken = exportCancellation.Token;
            UseWaitCursor = true;
            try
            {
                if (!IsPreviewExportCandidateCurrent(
                        candidate,
                        out string staleReason))
                {
                    SetStatus($"{formatName} blocked: {staleReason}");
                    ThemedDialog.Warning(
                        this,
                        $"{formatName} Source Changed",
                        $"{formatName} did not start because {staleReason}.\n\n" +
                        "Choose Export again after processing finishes. No file was written.");
                    return;
                }

                var request = new PreviewExportRequest(
                    format,
                    destinationPath,
                    candidate.SourceSnapshot.Sha256,
                    payload.Presentation.Geometry.Fidelity,
                    payload.Part.SemanticCompleteness,
                    accounting,
                    sourceName);
                SetStatus($"Writing {formatName}: {destinationPath}");
                Debug.WriteLine(
                    $"[DSTV-PREVIEW-EXPORT-START] Format={format}; Fidelity={request.Fidelity}; " +
                    $"SourceSHA256={request.SourceSha256}; " +
                    $"AppliedOperations={request.AppliedOperations.Length}; " +
                    $"PreviewAppliedOperations={request.PreviewAppliedOperations.Length}; " +
                    $"OmittedOperations={request.OmittedOperations.Length}; " +
                    $"OperationAccountingTotal={request.OperationAccountingCount}; " +
                    $"Destination={request.DestinationPath}");

                Mesh exportMesh = payload.Presentation.Geometry.SolidMesh;
                PreviewExportReport report = await Task.Run(
                    () => previewExportService.ExportAsync(
                        request,
                        exportMesh,
                        cancellationToken));
                if (mainFormClosing)
                {
                    return;
                }

                string issueSummary = report.Issues.IsEmpty
                    ? "No additional diagnostics."
                    : string.Join(
                        "\n",
                        report.Issues.Take(8).Select(issue => $"[{issue.Code}] {issue.Message}"));

                Debug.WriteLine(
                    $"[DSTV-PREVIEW-EXPORT-{report.Outcome.ToString().ToUpperInvariant()}] " +
                    $"Format={format}; Vertices={report.VertexCount}; Triangles={report.TriangleCount}; " +
                    $"GeometrySHA256={report.GeometrySha256 ?? "n/a"}; " +
                    $"OutputSHA256={report.OutputSha256 ?? "n/a"}; " +
                    $"AppliedOperations={report.AppliedOperations.Length}; " +
                    $"PreviewAppliedOperations={report.PreviewAppliedOperations.Length}; " +
                    $"OmittedOperations={report.OmittedOperations.Length}; " +
                    $"OperationAccountingTotal={report.OperationAccountingCount}; " +
                    $"Issues={report.Issues.Length}");

                if (report.Succeeded)
                {
                    SetStatus($"{formatName} display model written: {destinationPath}");
                    ThemedDialog.ExportReceipt(
                        this,
                        $"{formatName} Complete",
                        $"Saved {Path.GetFileName(destinationPath)}\n{destinationPath}\n\n{disclosure}",
                        $"{formatName} written successfully.\n\n" +
                        $"{PreviewExportRequest.DisplayModelReviewStatement}\n" +
                        $"{PreviewExportRequest.UnitsStatement}\n" +
                        $"Overlays excluded: yes\n" +
                        $"{disclosure}\n" +
                        $"Closed-manifold gate: {(report.TopologyValidation?.PassesClosedManifoldGate == true ? "passed" : "failed")}\n" +
                        $"Boundary edges: {report.TopologyValidation?.BoundaryEdgeCount ?? 0:N0}\n" +
                        $"Non-manifold edges: {report.TopologyValidation?.NonManifoldEdgeCount ?? 0:N0}\n" +
                        $"Vertices: {report.VertexCount:N0}\n" +
                        $"Triangles: {report.TriangleCount:N0}\n" +
                        $"Output bytes: {report.OutputByteCount:N0}\n" +
                        $"SHA-256: {report.OutputSha256}\n\n" +
                        destinationPath);
                    return;
                }

                string outcome = report.Outcome == PreviewExportOutcome.Cancelled
                    ? "cancelled"
                    : report.Outcome == PreviewExportOutcome.Blocked
                        ? "blocked by mesh preflight"
                        : "failed";
                SetStatus($"{formatName} {outcome}; no destination was replaced.");
                string outcomeMessage = $"{formatName} {outcome}.\n\n{issueSummary}\n\nNo destination was created or replaced.";
                if (report.Outcome == PreviewExportOutcome.Cancelled)
                    ThemedDialog.Info(this, $"{formatName} {report.Outcome}", outcomeMessage);
                else
                    ThemedDialog.Error(this, $"{formatName} {report.Outcome}", outcomeMessage);
            }
            catch (OperationCanceledException ex)
            {
                Debug.WriteLine($"[DSTV-PREVIEW-EXPORT-UI-CANCELLED] {ex.Message}");
                if (!mainFormClosing)
                {
                    SetStatus($"{formatName} cancelled; no destination was replaced.");
                    ThemedDialog.Info(
                        this,
                        $"{formatName} Cancelled",
                        $"{formatName} was cancelled. No destination was created or replaced.");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DSTV-PREVIEW-EXPORT-UI-FAILED] {ex}");
                if (!mainFormClosing)
                {
                    SetStatus($"{formatName} failed; no destination was intentionally replaced.");
                    ThemedDialog.Error(
                        this,
                        $"{formatName} Failed",
                        $"{formatName} failed.\n\n{ex.Message}\n\n" +
                        "The export did not complete. If an older destination existed, the atomic writer preserves it.");
                }
            }
            finally
            {
                CompletePreviewExportOperation(exportCancellation);
                if (!mainFormClosing)
                {
                    UseWaitCursor = false;
                }
            }
        }

        internal static string FormatDisplayAccounting(IEnumerable<OperationAccountingRecord> records)
        {
            var counts = records.CountBy(record => record.Status).ToDictionary();
            int full = counts.GetValueOrDefault(OperationAccountingStatus.Applied);
            int preview = counts.GetValueOrDefault(OperationAccountingStatus.PreviewApplied);
            int total = counts.Values.Sum();
            return $"Applied to solid: {full:N0}\nPreview-applied or partial operations: {preview:N0}\n" +
                $"Unapplied or unresolved operations: {total - full - preview:N0}\nTotal source operations: {total:N0}";
        }

        internal static string ResolveExportDirectory(string? configuredPath)
        {
            if (TryResolveExistingExportDirectory(
                    configuredPath,
                    "configured",
                    out string resolvedDirectory))
            {
                return resolvedDirectory;
            }

            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (TryResolveExistingExportDirectory(
                    documents,
                    "Documents fallback",
                    out resolvedDirectory))
            {
                return resolvedDirectory;
            }

            string currentDirectory;
            try
            {
                currentDirectory = Directory.GetCurrentDirectory();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(
                    $"[DSTV-EXPORT-DIRECTORY-CURRENT-FAILED] " +
                    $"Could not read the current directory; using the application directory. {ex}");
                currentDirectory = AppContext.BaseDirectory;
            }

            if (TryResolveExistingExportDirectory(
                    currentDirectory,
                    "current-directory fallback",
                    out resolvedDirectory))
            {
                return resolvedDirectory;
            }

            string applicationDirectory = Path.GetFullPath(AppContext.BaseDirectory);
            Debug.WriteLine(
                $"[DSTV-EXPORT-DIRECTORY-APPLICATION-FALLBACK] " +
                $"Documents and current-directory fallbacks were unavailable; " +
                $"using '{applicationDirectory}'.");
            return applicationDirectory;
        }

        private static bool TryResolveExistingExportDirectory(
            string? candidate,
            string source,
            out string resolvedDirectory)
        {
            resolvedDirectory = string.Empty;
            if (string.IsNullOrWhiteSpace(candidate))
            {
                Debug.WriteLine(
                    $"[DSTV-EXPORT-DIRECTORY-FALLBACK] Source={source}; Reason=blank.");
                return false;
            }

            try
            {
                resolvedDirectory = Path.GetFullPath(
                    Environment.ExpandEnvironmentVariables(candidate.Trim()));
                if (Directory.Exists(resolvedDirectory))
                {
                    return true;
                }

                Debug.WriteLine(
                    $"[DSTV-EXPORT-DIRECTORY-FALLBACK] Source={source}; " +
                    $"Path='{resolvedDirectory}'; Reason=missing-or-inaccessible.");
            }
            catch (Exception ex) when (ex is ArgumentException or
                                           NotSupportedException or
                                           PathTooLongException or
                                           IOException or
                                           UnauthorizedAccessException)
            {
                Debug.WriteLine(
                    $"[DSTV-EXPORT-DIRECTORY-FALLBACK] Source={source}; " +
                    $"Path='{candidate}'; Reason={ex.GetType().Name}; Message={ex.Message}");
            }

            resolvedDirectory = string.Empty;
            return false;
        }

        private static GeometryBuildOptions CreateGeometryBuildOptions(
            int arcSegments,
            CancellationToken cancellationToken = default)
        {
            return new GeometryBuildOptions
            {
                ArcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(arcSegments),
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.ValidatedSolidPreview,
                CancellationToken = cancellationToken
            };
        }

        private async Task<AntdUI.TreeItem?> ImportFileAsync(
            string filePath,
            long workspaceGeneration,
            bool selectAfterImport = true,
            bool refreshWorkspacePartView = true)
        {
            if (!CanContinueImport(workspaceGeneration))
            {
                return null;
            }

            if (!File.Exists(filePath))
            {
                ThemedDialog.Error(this, "Import Error", $"Could not find file:\n{filePath}");
                return null;
            }

            var existingNode = projectTreeView.PartItems
                .FirstOrDefault(n => n.Tag is FileNode fn && string.Equals(fn.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (existingNode != null)
            {
                if (selectAfterImport)
                {
                    projectTreeView.SelectPartItem(existingNode);
                }

                SetStatus($"File already loaded: {Path.GetFileName(filePath)}. Use Reprocess to recapture disk changes.", true);
                return existingNode;
            }

            SourceSnapshot snapshot;
            try
            {
                if (!IsImportBatchProgressActive)
                {
                    SetStatus($"Capturing source snapshot: {Path.GetFileName(filePath)}");
                }
                snapshot = await Task.Run(() => SourceSnapshot.Load(filePath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (!CanContinueImport(workspaceGeneration))
                {
                    return null;
                }
                ThemedDialog.Error(this, "Import Error", $"Could not capture an immutable source snapshot:\n{filePath}\n\n{ex.Message}");
                SetStatus($"Import blocked: unable to snapshot {Path.GetFileName(filePath)}");
                return null;
            }

            if (!CanContinueImport(workspaceGeneration))
            {
                return null;
            }

            // Another import entry point may have completed the same path while this
            // snapshot was being captured. Recheck on the UI thread before adding.
            existingNode = projectTreeView.PartItems
                .FirstOrDefault(n => n.Tag is FileNode fn && string.Equals(
                    fn.FilePath,
                    filePath,
                    StringComparison.OrdinalIgnoreCase));
            if (existingNode is not null)
            {
                if (selectAfterImport)
                {
                    projectTreeView.SelectPartItem(existingNode);
                }

                SetStatus($"File already loaded: {Path.GetFileName(filePath)}. Use Reprocess to recapture disk changes.", true);
                return existingNode;
            }

            var fileNode = new FileNode(snapshot);
            // Retain the legacy cache only as a compatibility view. SourceSnapshot is the
            // authoritative content and preserves the exact original bytes/newlines.
            fileNode.FileData["lines"] = snapshot.Text;

            AntdUI.TreeItem node = CreateWorkspacePartNode(fileNode);
            projectTreeView.AddPartItem(node);
            if (refreshWorkspacePartView)
            {
                ApplyWorkspacePartView(resetGroupExpansion: false);
            }
            if (selectAfterImport)
            {
                projectTreeView.SelectPartItem(node);
            }

            if (!IsImportBatchProgressActive)
            {
                SetStatus($"Imported: {fileNode.FileName}");
            }
            RefreshCommandStates();
            return node;
        }

        private void LoadFileData(
            FileNode fileNode,
            bool preserveCamera = false,
            bool forceGeometryRebuild = false)
        {
            // Selection invalidates only pending viewport publication. The keyed worker for
            // another part continues and may populate its retained session result.
            CancelGeometryProcessing();
            selectedFilePath = fileNode.FilePath;
            SourceSnapshot snapshot = fileNode.SourceSnapshot ??
                throw new InvalidOperationException("Imported files require an immutable source snapshot.");
            string[] lines = GetSourceLines(fileNode);
            BindInspectionSource(fileNode);
            dstvFileReader.SetLines(lines);
            dstvFileReader.FocusSourceRow(inspectionLine, scroll: false);
            PopulateHeaderInspector(DstvInputFields.HeaderValues(snapshot));
            ResetHeaderizer();
            InvalidateGeometryCache(fitCameraOnNextBuild: !preserveCamera);
            currentDocumentStatus = null;

            int arcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                appSettings.FeatureArcSegments);
            string identity = PartProcessingIdentity.Create(snapshot.Sha256, arcSegments);
            selectedProcessingIdentity = identity;

            if (!forceGeometryRebuild &&
                partProcessingQueue.TryGetSnapshot(fileNode, out var completedSnapshot) &&
                string.Equals(completedSnapshot.Identity, identity, StringComparison.Ordinal) &&
                completedSnapshot.State == KeyedBackgroundWorkState.Succeeded &&
                partProcessingQueue.TryGetSucceeded(
                    fileNode,
                    identity,
                    out GeometryWorkPayload completedPayload))
            {
                // The completed per-node result is authoritative. Bind it without first
                // presenting PROCESSING, which removes processed->processing flicker.
                SetPartNodeState(
                    fileNode,
                    ResolvePartProcessingDisplayState(
                        KeyedBackgroundWorkState.Succeeded,
                        completedPayload),
                    completedPayload);
                BindCompletedProcessingResult(
                    fileNode,
                    identity,
                    completedSnapshot.Revision,
                    completedPayload,
                    retainedResult: true);
                UpdateHud();
                glControl.Invalidate();
                return;
            }

            documentProcessingStateOverride = "PROCESSING";
            statusBar.SetLifecycle("PROCESSING");
            hudStatusLabel.Text = "State: PROCESSING";
            geometryBuildInProgress = true;

            KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload> ticket =
                QueuePartProcessing(fileNode, forceGeometryRebuild);
            selectedProcessingIdentity = ticket.Identity;
            // Preview preparation has its own short worker path and does not wait behind
            // the single detailed-geometry lane. Even the last item in a large batch can
            // therefore display a prompt nominal preview when selected.
            StartSelectedGeometryPreview(
                fileNode,
                ticket.Identity,
                ticket.Revision);

            if (geometryPreviews.TryGetValue(fileNode, out GeometryProcessingPreview? preview) &&
                string.Equals(preview.Identity, ticket.Identity, StringComparison.Ordinal) &&
                preview.Revision == ticket.Revision)
            {
                HandleGeometryPreviewReady(fileNode, preview);
            }

            if (partProcessingQueue.TryGetSnapshot(fileNode, out var processingSnapshot))
            {
                ApplyPartProcessingState(processingSnapshot);
            }

            UpdateHud();
            glControl.Invalidate();
            RefreshCommandStates();
        }

        private void PopulateHeaderInspector(string[] lines)
        {
            var rows = new List<(string Field, string Value)>(HeaderFieldLabels.Length);
            int rowCount = Math.Min(HeaderFieldLabels.Length, lines.Length);

            for (int i = 0; i < rowCount; i++)
            {
                rows.Add((HeaderFieldLabels[i], lines[i]));
            }

            for (int i = rowCount; i < HeaderFieldLabels.Length; i++)
            {
                rows.Add((HeaderFieldLabels[i], string.Empty));
            }

            propertiesGrid.DataSource = rows
                .Select(row => new HeaderInspectorRow(row.Field, row.Value))
                .ToList();
        }

        private static string[] GetSourceLines(FileNode fileNode)
        {
            if (fileNode.SourceSnapshot is SourceSnapshot snapshot)
            {
                return Enumerable.Range(1, snapshot.LineIndex.Length)
                    .Select(snapshot.GetLineText)
                    .ToArray();
            }

            if (!fileNode.FileData.TryGetValue("lines", out string? content))
            {
                return [];
            }

            return content.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n')
                .Split('\n');
        }

        private void ClearLoadedData()
        {
            CancelGeometryProcessing();
            selectedFilePath = string.Empty;
            selectedProcessingIdentity = null;
            currentParseResult = null;
            loadedPart = null;
            currentCanonicalResult = null;
            currentGeometryResult = null;
            currentDocumentStatus = null;
            documentProcessingStateOverride = null;
            BindInspectionSource(null);
            dstvFileReader.Clear();
            propertiesGrid.DataSource = null;
            ResetHeaderizer();
            InvalidateGeometryCache();
            UpdateHud();
            glControl.Invalidate();
        }

        private void ResetHeaderizer()
        {
            currentParseResult = null;
            loadedPart = null;
            currentCanonicalResult = null;
            currentGeometryResult = null;
            // Never mutate loadedPart.Header: a cancelled worker can still hold the
            // previous parsed model while it reaches its next cancellation checkpoint.
            headerizer = new Headerizer();
        }

        private sealed record HeaderInspectorRow(string Field, string Value);

        private async void HandleFilesImport(IReadOnlyList<string> filePaths)
        {
            long workspaceGeneration = importWorkspaceGeneration.Capture();
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in filePaths)
            {
                if (!CanContinueImport(workspaceGeneration)) break;
                AntdUI.TreeItem? imported = await ImportFileAsync(
                    filePath,
                    workspaceGeneration,
                    selectAfterImport: false,
                    refreshWorkspacePartView: false);
                if (imported is not null) importedNodes.Add(imported);
            }

            if (CanContinueImport(workspaceGeneration))
                partsListForm?.ReportImport(importedNodes.Count, importedNodes.Count == 1 ? (importedNodes[0].Tag as FileNode)?.FilePath : null);
            await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);
        }

        private async Task FinalizeImportedNodesAsync(
            IReadOnlyList<AntdUI.TreeItem> importedNodes,
            long workspaceGeneration)
        {
            if (!CanContinueImport(workspaceGeneration)) return;
            FinalizeWorkspacePartImportBatch(importedNodes);
            lastSingleImport = importedNodes.Count == 1 ? importedNodes[0] : null;
            UpdateImportAction();

            IReadOnlyList<AntdUI.TreeItem> processingOrder = ImportProcessingPlanner.CreateProcessingOrder(
                importedNodes,
                appSettings.ProcessAllPartsOnImport);
            if (processingOrder.Count == 0) return;

            var tickets = new List<KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload>>(
                processingOrder.Count);
            foreach (AntdUI.TreeItem node in processingOrder)
            {
                if (!CanContinueImport(workspaceGeneration)) return;
                if (!projectTreeView.ContainsPartItem(node) || node.Tag is not FileNode fileNode)
                {
                    continue;
                }

                tickets.Add(QueuePartProcessing(fileNode));
            }

            if (tickets.Count == 0)
            {
                return;
            }

            // Select at most once, and only when the user does not already have a
            // selection. Background processing never drives the tree selection.
            if (projectTreeView.SelectItem is null)
            {
                projectTreeView.SelectPartItem(processingOrder[^1]);
            }

            await TrackImportBatchAsync(
                tickets,
                stage: "Processing imported parts",
                message: "Background processing",
                completion: "Import processing");
        }

        private void FinalizeWorkspacePartImportBatch(
            IReadOnlyList<AntdUI.TreeItem> importedNodes)
        {
            if (importedNodes.Count == 0)
            {
                return;
            }

            // A bulk import can contain hundreds or thousands of parts. Rebuild
            // the grouped/sorted presentation once after capture instead of once
            // per file, which avoids quadratic UI-thread work while preserving the
            // immutable snapshots and geometry-processing order.
            ApplyWorkspacePartView(resetGroupExpansion: false);
            Debug.WriteLine(
                $"[DSTV-WORKSPACE-PARTS-BATCH-VIEW] Imported={importedNodes.Count}; " +
                $"Loaded={projectTreeView.PartCount}; Rebuilds=1");
        }

        private bool CanContinueImport(long workspaceGeneration) =>
            importWorkspaceGeneration.IsCurrent(workspaceGeneration, mainFormClosing);

        private async Task TrackImportBatchAsync(
            IReadOnlyList<KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload>> tickets,
            string stage,
            string message,
            string completion)
        {
            Dictionary<KeyedBatchWorkId<FileNode>, KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload>>
                ticketsById = tickets
                    .GroupBy(ticket => new KeyedBatchWorkId<FileNode>(ticket.Key, ticket.Revision))
                    .ToDictionary(group => group.Key, group => group.First());
            KeyedBatchRegistration<FileNode> registration = partBatchProgress.Register(
                ticketsById.Keys);
            if (registration.StartedNewBatch)
            {
                activePartBatchStage = stage;
                activePartBatchMessage = message;
                activePartBatchCompletion = completion;
            }

            if (registration.Added.Count == 0)
            {
                return;
            }

            UpdateImportBatchProgress(registration.Snapshot);
            Task[] monitors = registration.Added
                .Select(workId => TrackImportBatchTicketAsync(
                    registration.Generation,
                    workId,
                    ticketsById[workId]))
                .ToArray();
            await Task.WhenAll(monitors);
        }

        private async Task TrackImportBatchTicketAsync(
            long batchGeneration,
            KeyedBatchWorkId<FileNode> workId,
            KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload> ticket)
        {
            KeyedBackgroundWorkOutcome<GeometryWorkPayload> outcome = await ticket.Completion;
            if (mainFormClosing)
            {
                return;
            }

            bool failed = !outcome.Succeeded ||
                          outcome.Value is null ||
                          !HasUsableProcessedGeometry(outcome.Value.Presentation.Geometry);
            if (!partBatchProgress.TryComplete(
                    workId,
                    batchGeneration,
                    failed,
                    out KeyedBatchProgressSnapshot progress))
            {
                WriteGeometryDiagnostic(
                    "[DSTV-PART-BATCH-STALE-COMPLETION] " +
                    $"Batch={batchGeneration}; File={ticket.Key.FileName}; " +
                    $"Revision={ticket.Revision}; Outcome={outcome.State}");
                return;
            }

            UpdateImportBatchProgress(progress);
        }

        private void UpdateImportBatchProgress(KeyedBatchProgressSnapshot progress)
        {
            if (mainFormClosing ||
                progress.Generation != partBatchProgress.Capture().Generation)
            {
                return;
            }

            if (progress.Total == 0)
            {
                statusBar.HideProgress();
                WriteGeometryDiagnostic(
                    "[DSTV-PART-BATCH-EMPTY] " +
                    $"Batch={progress.Generation}; No retained work remains in this batch.");
                return;
            }

            int total = Math.Max(1, progress.Total);
            int completed = Math.Clamp(progress.Completed, 0, total);
            if (completed < total)
            {
                double fraction = completed / (double)total;
                statusBar.ShowProgress(
                    $"{activePartBatchStage} {completed:N0}/{total:N0}",
                    fraction);
                statusBar.Message =
                    $"{activePartBatchMessage}: {completed:N0} of {total:N0} parts complete. " +
                    "You can keep navigating while this runs.";
                WriteGeometryDiagnostic(
                    "[DSTV-PART-BATCH-PROGRESS] " +
                    $"Batch={progress.Generation}; Completed={completed}; Total={total}; " +
                    $"IncompleteOrFailed={progress.Failures}");
                return;
            }

            string failureText = progress.Failures == 0
                ? "All parts processed successfully."
                : $"{progress.Failures:N0} part(s) could not be completed.";
            if (geometryBuildInProgress)
            {
                statusBar.ShowProgress("Processing selected part");
                statusBar.Message =
                    $"{activePartBatchCompletion} complete: {total:N0} part(s). {failureText} " +
                    "The selected part is still processing in the background.";
            }
            else
            {
                statusBar.HideProgress();
                statusBar.Message =
                    $"{activePartBatchCompletion} complete: {total:N0} part(s). {failureText}";
            }
            if (geometryFailureReason is not null) PresentGeometryFailure(geometryFailureReason);
            WriteGeometryDiagnostic(
                "[DSTV-PART-BATCH-COMPLETED] " +
                $"Batch={progress.Generation}; Total={total}; Summary={failureText}");
        }

        private async Task HandleFeatureArcSegmentsChangedAsync(
            int previousSegments,
            int currentSegments)
        {
            AntdUI.TreeItem[] loadedNodes = projectTreeView.PartItems
                .Where(item => item.Tag is FileNode)
                .ToArray();
            FileNode? selectedFile = projectTreeView.SelectItem?.Tag as FileNode;

            partBatchProgress.Reset();
            statusBar.HideProgress();

            foreach (AntdUI.TreeItem node in loadedNodes)
            {
                var fileNode = (FileNode)node.Tag!;
                RemovePartProcessing(fileNode);
                SetPartNodeState(fileNode, KeyedBackgroundWorkState.Cancelled);
            }

            // Remove any secondary result orphaned by an earlier identity transition.
            geometryBuildCache.Clear();
            CancelGeometryProcessing();

            if (selectedFile is not null &&
                loadedNodes.Any(node => ReferenceEquals(node.Tag, selectedFile)))
            {
                LoadFileData(
                    selectedFile,
                    preserveCamera: true,
                    forceGeometryRebuild: false);
            }
            else
            {
                ClearLoadedData();
            }

            IReadOnlyList<FileNode> rebuildOrder =
                ImportProcessingPlanner.CreateSettingsRebuildOrder(
                    loadedNodes.Select(node => (FileNode)node.Tag!),
                    selectedFile,
                    appSettings.ProcessAllPartsOnImport);
            if (!appSettings.ProcessAllPartsOnImport)
            {
                int waitingCount = Math.Max(0, loadedNodes.Length - (selectedFile is null ? 0 : 1));
                statusBar.Message = selectedFile is null
                    ? $"Geometry detail changed from {previousSegments} to {currentSegments} segments. " +
                      $"{waitingCount:N0} loaded part(s) are now NOT PROCESSED."
                    : $"Geometry detail changed from {previousSegments} to {currentSegments} segments. " +
                      $"The selected part is rebuilding; {waitingCount:N0} other part(s) are NOT PROCESSED.";
                return;
            }

            var tickets = rebuildOrder
                .Select(fileNode => QueuePartProcessing(fileNode))
                .ToArray();
            if (tickets.Length == 0)
            {
                statusBar.Message =
                    $"Geometry detail changed from {previousSegments} to {currentSegments} segments. " +
                    "No loaded parts required rebuilding.";
                return;
            }

            await TrackImportBatchAsync(
                tickets,
                stage: "Updating loaded parts",
                message: $"Geometry-detail rebuild ({previousSegments} to {currentSegments} segments)",
                completion: "Settings rebuild");
        }

        private async void ReloadAndReprocessSelected()
        {
            if (RejectWorkspaceMutationDuringPreviewExport("Reprocess"))
            {
                return;
            }

            FileNode[] selectedFiles = GetProjectPartActionItems()
                .Select(item => item.Tag)
                .OfType<FileNode>()
                .Distinct()
                .ToArray();
            if (selectedFiles.Length == 0)
            {
                SetStatus("No part selected.", true);
                return;
            }

            int completed = 0;
            int skippedOrFailed = 0;
            bool batch = selectedFiles.Length > 1 || !projectTreeView.IsDisplaySelectionOnly;
            Debug.WriteLine(
                $"[DSTV-SOURCE-RELOAD-BATCH-START] Count={selectedFiles.Length}; " +
                $"Display={((projectTreeView.SelectItem?.Tag as FileNode)?.FileName ?? "none")}");
            foreach (FileNode fileNode in selectedFiles)
            {
                if (mainFormClosing)
                {
                    return;
                }

                try
                {
                    bool succeeded = await ReloadAndReprocessPartAsync(
                        fileNode,
                        showFailureDialog: !batch);
                    if (mainFormClosing)
                    {
                        return;
                    }

                    if (succeeded)
                    {
                        completed++;
                    }
                    else
                    {
                        skippedOrFailed++;
                    }
                }
                catch (Exception ex)
                {
                    skippedOrFailed++;
                    WriteGeometryDiagnostic(
                        "[DSTV-SOURCE-RELOAD-BATCH-ITEM-FAILED] " +
                        $"File={fileNode.FileName}; Error={ex}");
                    if (mainFormClosing || IsDisposed)
                    {
                        return;
                    }

                    SetStatus(
                        $"Reprocess failed for {fileNode.FileName}: {ex.GetBaseException().Message}",
                        true);
                    if (!batch)
                    {
                        ThemedDialog.Error(
                            this,
                            "Reprocess Failed",
                            $"DSTVER could not finish reprocessing {fileNode.FileName}.\n\n" +
                            $"{ex.GetBaseException().Message}\n\n" +
                            "The full exception was written to the diagnostic log.");
                    }
                }
            }

            if (batch && !mainFormClosing && !IsDisposed)
            {
                SetStatus(
                    $"Reprocess queued for {completed:N0} selected part(s); " +
                    $"{skippedOrFailed:N0} skipped or failed.");
                Debug.WriteLine(
                    $"[DSTV-SOURCE-RELOAD-BATCH-FINISHED] Selected={selectedFiles.Length}; " +
                    $"Queued={completed}; SkippedOrFailed={skippedOrFailed}; " +
                    $"Display={((projectTreeView.SelectItem?.Tag as FileNode)?.FileName ?? "none")}");
            }
        }

        private async Task<bool> ReloadAndReprocessPartAsync(
            FileNode fileNode,
            bool showFailureDialog)
        {
            ArgumentNullException.ThrowIfNull(fileNode);

            if (!sourceReloadRequests.TryBegin(fileNode, out long reloadGeneration))
            {
                WriteGeometryDiagnostic(
                    "[DSTV-SOURCE-RELOAD-DEDUPLICATED] " +
                    $"File={fileNode.FileName}; A source refresh is already active for this node.");
                SetStatus($"Source refresh already in progress: {fileNode.FileName}", true);
                RefreshCommandStates();
                return false;
            }

            WriteGeometryDiagnostic(
                "[DSTV-SOURCE-RELOAD-STARTED] " +
                $"File={fileNode.FileName}; Generation={reloadGeneration}");
            RefreshCommandStates();

            try
            {
                if (!IsImportBatchProgressActive)
                {
                    SetStatus($"Refreshing source snapshot: {fileNode.FileName}");
                }
                SourceSnapshot refreshed = await Task.Run(
                    () => SourceSnapshot.Load(fileNode.FilePath));
                if (!CanPublishSourceReload(fileNode, reloadGeneration))
                {
                    WriteGeometryDiagnostic(
                        "[DSTV-SOURCE-RELOAD-STALE] " +
                        $"File={fileNode.FileName}; Generation={reloadGeneration}; " +
                        "The node was removed, the workspace closed, or the request was invalidated.");
                    return false;
                }

                bool contentChanged = !string.Equals(
                    refreshed.Sha256,
                    fileNode.SourceSnapshot?.Sha256,
                    StringComparison.Ordinal);
                RemovePartProcessing(fileNode, invalidateSourceReload: false);
                fileNode.AttachSourceSnapshot(refreshed);
                fileNode.FileData["lines"] = refreshed.Text;
                RefreshWorkspacePartMetadata(fileNode);
                if (projectTreeView.SelectItem?.Tag is FileNode selectedFile &&
                    ReferenceEquals(selectedFile, fileNode))
                {
                    LoadFileData(
                        fileNode,
                        preserveCamera: true,
                        forceGeometryRebuild: true);
                }
                else
                {
                    SetPartNodeState(fileNode, KeyedBackgroundWorkState.Queued);
                    QueuePartProcessing(fileNode, forceRebuild: true);
                }
                if (!IsImportBatchProgressActive)
                {
                    SetStatus(contentChanged
                        ? $"Reloaded changed source and queued reprocessing: {fileNode.FileName}"
                        : $"Source unchanged; forced reprocessing queued: {fileNode.FileName}");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (!CanPublishSourceReload(fileNode, reloadGeneration))
                {
                    WriteGeometryDiagnostic(
                        "[DSTV-SOURCE-RELOAD-STALE-FAILURE] " +
                        $"File={fileNode.FileName}; Generation={reloadGeneration}; Error={ex.Message}");
                    return false;
                }

                SetStatus($"Reload failed; previous snapshot preserved: {ex.Message}");
                if (showFailureDialog)
                {
                    ThemedDialog.Error(
                        this,
                        "Reprocess Failed",
                        $"Unable to reload the selected source. The previous immutable snapshot was preserved.\n\n{ex.Message}");
                }
                return false;
            }
            finally
            {
                bool completedCurrent = sourceReloadRequests.Complete(
                    fileNode,
                    reloadGeneration);
                WriteGeometryDiagnostic(
                    "[DSTV-SOURCE-RELOAD-FINISHED] " +
                    $"File={fileNode.FileName}; Generation={reloadGeneration}; " +
                    $"CompletedCurrent={completedCurrent}");
                if (!mainFormClosing)
                {
                    RefreshCommandStates();
                }
            }

            return true;
        }

        private bool CanPublishSourceReload(FileNode fileNode, long generation) =>
            !mainFormClosing &&
            sourceReloadRequests.IsCurrent(fileNode, generation) &&
            projectTreeView.PartItems
                .Any(item => ReferenceEquals(item.Tag, fileNode));
    }
}
