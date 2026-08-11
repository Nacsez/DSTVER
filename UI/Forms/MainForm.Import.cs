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
                if (filePath.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase) || filePath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    AntdUI.TreeItem? imported = await ImportFileAsync(
                        filePath,
                        workspaceGeneration,
                        selectAfterImport: false);
                    if (imported is not null) importedNodes.Add(imported);
                }
            }

            await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);
        }

        private void glControl_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) != true) { e.Effect = DragDropEffects.None; return; }
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            bool ok = files.Any(f => f.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
            e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void projectTreeView_AfterSelect()
        {
            if (projectTreeView.SelectItem?.Tag is FileNode fileNode) LoadFileData(fileNode);
            RefreshCommandStates();
        }

        private async void openFileButton_Click(object? sender, EventArgs e)
        {
            if (importFileDialog.ShowDialog() != DialogResult.OK) return;
            long workspaceGeneration = importWorkspaceGeneration.Capture();
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in importFileDialog.FileNames)
            {
                if (!CanContinueImport(workspaceGeneration)) break;
                AntdUI.TreeItem? imported = await ImportFileAsync(
                    filePath,
                    workspaceGeneration,
                    selectAfterImport: false);
                if (imported is not null) importedNodes.Add(imported);
            }

            await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);
        }

        private void openPartsListFormButton_Click(object? sender, EventArgs e)
        {
            using var partsList = new PartsListForm(appSettings, appConfigPath);
            partsList.FilesImported += HandleFilesImport;
            partsList.ShowDialog(this);
        }

        private void clearPartButton_Click(object? sender, EventArgs e)
        {
            AntdUI.TreeItem? selectedNode = projectTreeView.SelectItem;
            if (selectedNode == null) { SetStatus("No part selected.", true); return; }

            int removedIndex = selectedNode.Index;
            if (selectedNode.Tag is FileNode removedFile)
            {
                RemovePartProcessing(removedFile);
            }
            if (projectTreeView.Items.Count == 1)
            {
                projectTreeView.ClearItemsAndInvalidate();
            }
            else
            {
                projectTreeView.Items.Remove(selectedNode);
            }

            if (projectTreeView.Items.Count > 0)
            {
                projectTreeView.SelectItem = projectTreeView.Items[Math.Min(removedIndex, projectTreeView.Items.Count - 1)];
            }
            else
            {
                ClearLoadedData();
            }

            SetStatus("Selected part removed.");
            RefreshCommandStates();
        }

        private void clearAllPartsButton_Click(object? sender, EventArgs e)
        {
            int loadedPartCount = projectTreeView.Items
                .Cast<AntdUI.TreeItem>()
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
                "This clears the Project Explorer and Import Queue, and cancels retained processing.\n\n" +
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
            foreach (FileNode fileNode in projectTreeView.Items
                         .Cast<AntdUI.TreeItem>()
                         .Select(item => item.Tag)
                         .OfType<FileNode>()
                         .ToArray())
            {
                RemovePartProcessing(fileNode);
            }
            projectTreeView.ClearItemsAndInvalidate();
            importQueueListBox.USelect();
            importQueueListBox.Items.Clear();
            importQueueListBox.Invalidate();
            ClearLoadedData();
            SetStatus("All parts removed.");
            RefreshCommandStates();
        }

        private async void exportSTLButton_Click(object? sender, EventArgs e)
        {
            await ExecutePreviewExportRouteAsync(PreviewExportFormat.StlValidatedBeta);
        }

        private async void exportSTEPButton_Click(object? sender, EventArgs e)
        {
            await ExecutePreviewExportRouteAsync(PreviewExportFormat.StepFacetedBeta);
        }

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
            SourceSnapshot? snapshot = loadedPart?.SourceSnapshot ??
                (projectTreeView.SelectItem?.Tag as FileNode)?.SourceSnapshot;
            if (!CanPreviewExportCurrentPart() || loadedPart is null ||
                currentGeometryResult is null || snapshot is null)
            {
                const string reason =
                    "No usable, processed display geometry is available. Select a part and wait for processing/rendering to finish.";
                SetStatus($"{formatName} blocked: {reason}");
                ThemedDialog.Warning(this, $"{formatName} Unavailable", $"{formatName} is unavailable.\n\n{reason}\n\nNo file was written.");
                return;
            }

            IEnumerable<OperationAccountingRecord> accounting =
                currentGeometryResult.OperationAccounting.IsEmpty
                    ? loadedPart.OperationAccounting
                    : currentGeometryResult.OperationAccounting;
            int omittedOperationCount = accounting.Count(operation => operation.BlocksCertification);
            string formatDetails = isStep
                ? "This writes a shading-capable AP203 FACETED_BREP/CLOSED_SHELL from the validated display mesh. Curves are represented by polygonal facets."
                : "This writes the validated closed display mesh as deterministic ASCII STL. Millimetres are assumed.";
            bool acknowledged = ThemedDialog.Confirm(
                this,
                $"Confirm {formatName}",
                $"{PreviewExportRequest.DisplayModelReviewStatement}\n\n" +
                $"{formatDetails}\n\n" +
                "Display line overlays, markings, and unresolved/unapplied DSTV operations are excluded.\n" +
                $"Operations not represented in this display model: {omittedOperationCount}.\n\n" +
                "Continue and choose an output file?",
                "Choose output file");
            if (!acknowledged)
            {
                SetStatus($"{formatName} cancelled before choosing a destination.");
                return;
            }

            string sourceName = Path.GetFileNameWithoutExtension(selectedFilePath);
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
                    selectedFilePath,
                    DateTime.Now,
                    loadedPart.Header)
                : ExportFileNaming.BuildValidatedStlFileName(
                    namingMask,
                    selectedFilePath,
                    DateTime.Now,
                    loadedPart.Header);
            string initialDirectory = ResolveExportDirectory(
                isStep ? appSettings.StepPath : appSettings.StlPath);
            using var saveDialog = new SaveFileDialog
            {
                Title = $"Export {formatName} Display Model",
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

            var request = new PreviewExportRequest(
                format,
                destinationPath,
                snapshot.Sha256,
                currentGeometryResult.Fidelity,
                loadedPart.SemanticCompleteness,
                accounting,
                sourceName);

            previewExportInProgress = true;
            UseWaitCursor = true;
            RefreshCommandStates();
            SetStatus($"Writing {formatName}: {destinationPath}");
            Debug.WriteLine(
                $"[DSTV-PREVIEW-EXPORT-START] Format={format}; Fidelity={request.Fidelity}; " +
                $"SourceSHA256={request.SourceSha256}; " +
                $"AppliedOperations={request.AppliedOperations.Length}; " +
                $"PreviewAppliedOperations={request.PreviewAppliedOperations.Length}; " +
                $"OmittedOperations={request.OmittedOperations.Length}; " +
                $"OperationAccountingTotal={request.OperationAccountingCount}; " +
                $"Destination={request.DestinationPath}");
            try
            {
                Mesh exportMesh = currentGeometryResult.SolidMesh;
                PreviewExportReport report = await Task.Run(
                    () => previewExportService.ExportAsync(request, exportMesh));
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
                    ThemedDialog.Success(
                        this,
                        $"{formatName} Complete",
                        $"{formatName} written successfully.\n\n" +
                        $"{PreviewExportRequest.DisplayModelReviewStatement}\n" +
                        $"{PreviewExportRequest.UnitsStatement}\n" +
                        $"Overlays excluded: yes\n" +
                        $"Canonically applied operations: {report.AppliedOperations.Length}\n" +
                        $"Preview-applied or partial operations: {report.PreviewAppliedOperations.Length}\n" +
                        $"Unapplied or unresolved operations: {report.OmittedOperations.Length}\n" +
                        $"Total source operations: {report.OperationAccountingCount}\n" +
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
            catch (Exception ex)
            {
                Debug.WriteLine($"[DSTV-PREVIEW-EXPORT-UI-FAILED] {ex}");
                SetStatus($"{formatName} failed; no destination was intentionally replaced.");
                ThemedDialog.Error(
                    this,
                    $"{formatName} Failed",
                    $"{formatName} failed.\n\n{ex.Message}\n\n" +
                    "The export did not complete. If an older destination existed, the atomic writer preserves it.");
            }
            finally
            {
                previewExportInProgress = false;
                UseWaitCursor = false;
                RefreshCommandStates();
            }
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
            bool selectAfterImport = true)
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

            var existingNode = projectTreeView.Items.Cast<AntdUI.TreeItem>()
                .FirstOrDefault(n => n.Tag is FileNode fn && string.Equals(fn.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (existingNode != null)
            {
                if (selectAfterImport)
                {
                    projectTreeView.SelectItem = existingNode;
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
            existingNode = projectTreeView.Items.Cast<AntdUI.TreeItem>()
                .FirstOrDefault(n => n.Tag is FileNode fn && string.Equals(
                    fn.FilePath,
                    filePath,
                    StringComparison.OrdinalIgnoreCase));
            if (existingNode is not null)
            {
                if (selectAfterImport)
                {
                    projectTreeView.SelectItem = existingNode;
                }

                SetStatus($"File already loaded: {Path.GetFileName(filePath)}. Use Reprocess to recapture disk changes.", true);
                return existingNode;
            }

            var fileNode = new FileNode(snapshot);
            // Retain the legacy cache only as a compatibility view. SourceSnapshot is the
            // authoritative content and preserves the exact original bytes/newlines.
            fileNode.FileData["lines"] = snapshot.Text;

            var node = new AntdUI.TreeItem($"{fileNode.FileName} [NOT PROCESSED]") { Tag = fileNode };
            projectTreeView.Items.Add(node);
            if (selectAfterImport)
            {
                projectTreeView.SelectItem = node;
            }

            importQueueListBox.Items.Insert(0, new AntdUI.TreeItem($"{DateTime.Now:HH:mm:ss}  {fileNode.FileName}"));
            if (importQueueListBox.Items.Count > 200) importQueueListBox.Items.RemoveAt(importQueueListBox.Items.Count - 1);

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
            string[] lines = GetSourceLines(fileNode);
            dstvFileReader.SetLines(lines);
            PopulateHeaderInspector(lines);
            ResetHeaderizer();
            InvalidateGeometryCache(fitCameraOnNextBuild: !preserveCamera);
            currentDocumentStatus = null;

            SourceSnapshot snapshot = fileNode.SourceSnapshot ??
                throw new InvalidOperationException("Imported files require an immutable source snapshot.");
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
                        completedPayload));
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
            hasValidPartData = false;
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
                    selectAfterImport: false);
                if (imported is not null) importedNodes.Add(imported);
            }

            await FinalizeImportedNodesAsync(importedNodes, workspaceGeneration);
        }

        private async Task FinalizeImportedNodesAsync(
            IReadOnlyList<AntdUI.TreeItem> importedNodes,
            long workspaceGeneration)
        {
            if (!CanContinueImport(workspaceGeneration)) return;
            IReadOnlyList<AntdUI.TreeItem> processingOrder = ImportProcessingPlanner.CreateProcessingOrder(
                importedNodes,
                appSettings.ProcessAllPartsOnImport);
            if (processingOrder.Count == 0) return;

            var tickets = new List<KeyedBackgroundWorkTicket<FileNode, GeometryWorkPayload>>(
                processingOrder.Count);
            foreach (AntdUI.TreeItem node in processingOrder)
            {
                if (!CanContinueImport(workspaceGeneration)) return;
                if (!projectTreeView.Items.Contains(node) || node.Tag is not FileNode fileNode)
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
                projectTreeView.SelectItem = processingOrder[^1];
            }

            await TrackImportBatchAsync(
                tickets,
                stage: "Processing imported parts",
                message: "Background processing",
                completion: "Import processing");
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
            WriteGeometryDiagnostic(
                "[DSTV-PART-BATCH-COMPLETED] " +
                $"Batch={progress.Generation}; Total={total}; Summary={failureText}");
        }

        private async Task HandleFeatureArcSegmentsChangedAsync(
            int previousSegments,
            int currentSegments)
        {
            AntdUI.TreeItem[] loadedNodes = projectTreeView.Items
                .Cast<AntdUI.TreeItem>()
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
            if (projectTreeView.SelectItem?.Tag is not FileNode fileNode)
            {
                SetStatus("No part selected.", true);
                return;
            }

            if (!sourceReloadRequests.TryBegin(fileNode, out long reloadGeneration))
            {
                WriteGeometryDiagnostic(
                    "[DSTV-SOURCE-RELOAD-DEDUPLICATED] " +
                    $"File={fileNode.FileName}; A source refresh is already active for this node.");
                SetStatus($"Source refresh already in progress: {fileNode.FileName}", true);
                RefreshCommandStates();
                return;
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
                    return;
                }

                bool contentChanged = !string.Equals(
                    refreshed.Sha256,
                    fileNode.SourceSnapshot?.Sha256,
                    StringComparison.Ordinal);
                RemovePartProcessing(fileNode, invalidateSourceReload: false);
                fileNode.AttachSourceSnapshot(refreshed);
                fileNode.FileData["lines"] = refreshed.Text;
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
                    return;
                }

                SetStatus($"Reload failed; previous snapshot preserved: {ex.Message}");
                ThemedDialog.Error(this, "Reprocess Failed", $"Unable to reload the selected source. The previous immutable snapshot was preserved.\n\n{ex.Message}");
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
        }

        private bool CanPublishSourceReload(FileNode fileNode, long generation) =>
            !mainFormClosing &&
            sourceReloadRequests.IsCurrent(fileNode, generation) &&
            projectTreeView.Items.Cast<AntdUI.TreeItem>()
                .Any(item => ReferenceEquals(item.Tag, fileNode));
    }
}
