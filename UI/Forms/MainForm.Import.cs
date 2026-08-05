using System.Diagnostics;
using DSTVER.Core.Domain;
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
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in files)
            {
                if (filePath.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase) || filePath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    AntdUI.TreeItem? imported = ImportFile(filePath, selectAfterImport: false);
                    if (imported is not null) importedNodes.Add(imported);
                }
            }

            await FinalizeImportedNodesAsync(importedNodes);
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
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in importFileDialog.FileNames)
            {
                AntdUI.TreeItem? imported = ImportFile(filePath, selectAfterImport: false);
                if (imported is not null) importedNodes.Add(imported);
            }

            await FinalizeImportedNodesAsync(importedNodes);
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
            projectTreeView.Items.Remove(selectedNode);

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
            projectTreeView.Items.Clear();
            importQueueListBox.Items.Clear();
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
        /// The single UI route for approximate display-model output. Certified export
        /// remains governed by DocumentStatusResult.Commands.CanExport; this separate
        /// route carries its own topology gate and approximation disclosure.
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
                $"{PreviewExportRequest.DisplayApproximationStatement}\n\n" +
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
            string defaultFileName = string.IsNullOrWhiteSpace(sourceName)
                ? (isStep ? "DSTVER.faceted-beta.step" : "DSTVER.validated-beta.stl")
                : sourceName + (isStep ? ".faceted-beta.step" : ".validated-beta.stl");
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
                FileName = Path.Combine(initialDirectory, defaultFileName)
            };
            if (saveDialog.ShowDialog(this) != DialogResult.OK)
            {
                SetStatus($"{formatName} cancelled; no file was written.");
                return;
            }

            var request = new PreviewExportRequest(
                format,
                saveDialog.FileName,
                snapshot.Sha256,
                currentGeometryResult.Fidelity,
                loadedPart.SemanticCompleteness,
                accounting,
                sourceName);

            previewExportInProgress = true;
            UseWaitCursor = true;
            RefreshCommandStates();
            SetStatus($"Writing {formatName}: {saveDialog.FileName}");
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
                    SetStatus($"{formatName} display model written: {saveDialog.FileName}");
                    ThemedDialog.Success(
                        this,
                        $"{formatName} Complete",
                        $"{formatName} written successfully.\n\n" +
                        $"{PreviewExportRequest.DisplayApproximationStatement}\n" +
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
                        saveDialog.FileName);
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

        private AntdUI.TreeItem? ImportFile(string filePath, bool selectAfterImport = true)
        {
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
                snapshot = SourceSnapshot.Load(filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ThemedDialog.Error(this, "Import Error", $"Could not capture an immutable source snapshot:\n{filePath}\n\n{ex.Message}");
                SetStatus($"Import blocked: unable to snapshot {Path.GetFileName(filePath)}");
                return null;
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

            SetStatus($"Imported: {fileNode.FileName}");
            RefreshCommandStates();
            return node;
        }

        private void LoadFileData(
            FileNode fileNode,
            bool preserveCamera = false,
            bool forceGeometryRebuild = false)
        {
            // Cancel before replacing any document references. A superseded worker may
            // still be unwinding cooperatively, so parsed model objects remain immutable.
            CancelGeometryProcessing();
            if (projectTreeView.SelectItem is AntdUI.TreeItem selectedNode && ReferenceEquals(selectedNode.Tag, fileNode))
            {
                selectedNode.Text = $"{fileNode.FileName} [PROCESSING]";
            }

            currentDocumentStatus = null;
            statusBar.SetLifecycle("PROCESSING");
            hudStatusLabel.Text = "State: PROCESSING";
            selectedFilePath = fileNode.FilePath;
            string[] lines = GetSourceLines(fileNode);
            dstvFileReader.SetLines(lines);

            try
            {
                SourceSnapshot snapshot = fileNode.SourceSnapshot ?? SourceSnapshot.Load(fileNode.FilePath);
                if (fileNode.SourceSnapshot is null)
                {
                    fileNode.AttachSourceSnapshot(snapshot);
                }

                var parser = new TextParser();
                currentParseResult = parser.ParsePart(
                    snapshot,
                    new DstvParserOptions { Mode = ParserMode.CompatibleKnownDialects });
                loadedPart = currentParseResult.Part;
                headerizer = loadedPart.Header;
                hasValidPartData = true;
                currentCanonicalResult = null;
                currentGeometryResult = null;

                int warningCount = loadedPart.Warnings.Count;
                SetStatus(warningCount > 0
                    ? $"Loaded: {fileNode.FileName} ({warningCount} parse warning(s))"
                    : $"Loaded: {fileNode.FileName}");
            }
            catch (Exception ex)
            {
                currentParseResult = null;
                loadedPart = null;
                currentCanonicalResult = null;
                currentGeometryResult = null;
                hasValidPartData = false;
                currentDocumentStatus = null;
                ResetHeaderizer();
                SetStatus($"Unable to parse header for {fileNode.FileName}: {ex.Message}");
                if (projectTreeView.SelectItem is AntdUI.TreeItem failedNode && ReferenceEquals(failedNode.Tag, fileNode))
                {
                    failedNode.Text = $"{fileNode.FileName} [INVALID]";
                }
            }

            PopulateHeaderInspector(lines);
            InvalidateGeometryCache(fitCameraOnNextBuild: !preserveCamera);
            UpdateHud();
            if (hasValidPartData)
            {
                statusBar.SetLifecycle("PROCESSING");
                hudStatusLabel.Text = "State: PROCESSING";
                QueueGeometryProcessing(forceGeometryRebuild);
            }
            else
            {
                statusBar.SetLifecycle("INVALID", Core.Status.DocumentStatusBadge.Invalid);
                hudStatusLabel.Text = "State: INVALID";
            }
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
            currentParseResult = null;
            loadedPart = null;
            currentCanonicalResult = null;
            currentGeometryResult = null;
            currentDocumentStatus = null;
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
            var importedNodes = new List<AntdUI.TreeItem>();
            foreach (string filePath in filePaths)
            {
                AntdUI.TreeItem? imported = ImportFile(filePath, selectAfterImport: false);
                if (imported is not null) importedNodes.Add(imported);
            }

            await FinalizeImportedNodesAsync(importedNodes);
        }

        private async Task FinalizeImportedNodesAsync(IReadOnlyList<AntdUI.TreeItem> importedNodes)
        {
            IReadOnlyList<AntdUI.TreeItem> processingOrder = ImportProcessingPlanner.CreateProcessingOrder(
                importedNodes,
                appSettings.ProcessAllPartsOnImport);
            if (processingOrder.Count == 0) return;

            importBatchProcessingCancellation?.Cancel();
            var batchCancellation = new CancellationTokenSource();
            importBatchProcessingCancellation = batchCancellation;
            try
            {
                for (int index = 0; index < processingOrder.Count; index++)
                {
                    batchCancellation.Token.ThrowIfCancellationRequested();
                    AntdUI.TreeItem node = processingOrder[index];
                    if (!projectTreeView.Items.Contains(node)) continue;

                    projectTreeView.SelectItem = node;
                    await WaitForImportedPartProcessingAsync(node, batchCancellation.Token);
                }

                if (appSettings.ProcessAllPartsOnImport && processingOrder.Count > 1)
                {
                    SetStatus($"Finished import processing for {processingOrder.Count:N0} parts.");
                }
            }
            catch (OperationCanceledException)
            {
                // A newer import batch or application shutdown superseded this batch.
            }
            finally
            {
                if (ReferenceEquals(importBatchProcessingCancellation, batchCancellation))
                    importBatchProcessingCancellation = null;
                batchCancellation.Dispose();
            }
        }

        internal static string ResolveExportDirectory(string? configuredPath)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath) && Directory.Exists(configuredPath))
            {
                return Path.GetFullPath(configuredPath);
            }

            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Directory.Exists(documents)
                ? documents
                : Environment.CurrentDirectory;
        }

        private async Task WaitForImportedPartProcessingAsync(
            AntdUI.TreeItem node,
            CancellationToken cancellationToken)
        {
            await Task.Yield();
            while (!mainFormClosing &&
                   ReferenceEquals(projectTreeView.SelectItem, node) &&
                   geometryBuildInProgress)
            {
                await Task.Delay(50, cancellationToken);
            }
        }

        private void ReloadAndReprocessSelected()
        {
            if (projectTreeView.SelectItem?.Tag is not FileNode fileNode)
            {
                SetStatus("No part selected.", true);
                return;
            }

            try
            {
                SourceSnapshot refreshed = SourceSnapshot.Load(fileNode.FilePath);
                bool contentChanged = !string.Equals(
                    refreshed.Sha256,
                    fileNode.SourceSnapshot?.Sha256,
                    StringComparison.Ordinal);
                fileNode.AttachSourceSnapshot(refreshed);
                fileNode.FileData["lines"] = refreshed.Text;
                LoadFileData(
                    fileNode,
                    preserveCamera: true,
                    forceGeometryRebuild: true);
                SetStatus(contentChanged
                    ? $"Reloaded changed source and queued reprocessing: {fileNode.FileName}"
                    : $"Source unchanged; forced reprocessing queued: {fileNode.FileName}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                SetStatus($"Reload failed; previous snapshot preserved: {ex.Message}");
                ThemedDialog.Error(this, "Reprocess Failed", $"Unable to reload the selected source. The previous immutable snapshot was preserved.\n\n{ex.Message}");
            }
        }
    }
}
