using System.ComponentModel;
using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Status;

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

        private void glControl_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files) return;
            TreeNode? lastImported = null;
            foreach (string filePath in files)
            {
                if (filePath.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase) || filePath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    lastImported = ImportFile(filePath, selectAfterImport: false) ?? lastImported;
            }

            if (lastImported is not null)
            {
                projectTreeView.SelectedNode = lastImported;
            }
        }

        private void glControl_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) != true) { e.Effect = DragDropEffects.None; return; }
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            bool ok = files.Any(f => f.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
            e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void projectTreeView_AfterSelect(object sender, TreeViewEventArgs e)
        {
            if (e.Node?.Tag is FileNode fileNode) LoadFileData(fileNode);
            RefreshCommandStates();
        }

        private void openFileButton_Click(object? sender, EventArgs e)
        {
            if (importFileDialog.ShowDialog() != DialogResult.OK) return;
            TreeNode? lastImported = null;
            foreach (string filePath in importFileDialog.FileNames)
            {
                lastImported = ImportFile(filePath, selectAfterImport: false) ?? lastImported;
            }

            if (lastImported is not null)
            {
                projectTreeView.SelectedNode = lastImported;
            }
        }

        private void openPartsListFormButton_Click(object? sender, EventArgs e)
        {
            using var partsList = new PartsListForm(appSettings, appConfigPath);
            partsList.FilesImported += HandleFilesImport;
            partsList.ShowDialog(this);
        }

        private void clearPartButton_Click(object? sender, EventArgs e)
        {
            TreeNode? selectedNode = projectTreeView.SelectedNode;
            if (selectedNode == null) { SetStatus("No part selected.", true); return; }

            TreeNode? nextNode = selectedNode.NextNode ?? selectedNode.PrevNode;
            projectTreeView.Nodes.Remove(selectedNode);

            if (nextNode?.Tag is FileNode)
            {
                projectTreeView.SelectedNode = nextNode;
            }
            else if (projectTreeView.Nodes.Count == 0)
            {
                ClearLoadedData();
            }

            SetStatus("Selected part removed.");
            RefreshCommandStates();
        }

        private void clearAllPartsButton_Click(object? sender, EventArgs e)
        {
            projectTreeView.Nodes.Clear();
            importQueueListBox.Items.Clear();
            ClearLoadedData();
            SetStatus("All parts removed.");
            RefreshCommandStates();
        }

        private async void exportSTLButton_Click(object? sender, EventArgs e)
        {
            await ExecutePreviewExportRouteAsync(PreviewExportFormat.StlAsciiPreview);
        }

        private async void exportSTEPButton_Click(object? sender, EventArgs e)
        {
            await ExecutePreviewExportRouteAsync(PreviewExportFormat.StepWireExperimental);
        }

        /// <summary>
        /// The single UI route for explicitly non-certified reference output. Certified
        /// export remains governed by DocumentStatusResult.Commands.CanExport and is not
        /// weakened by this separate, permanently labelled preview path.
        /// </summary>
        private async Task ExecutePreviewExportRouteAsync(PreviewExportFormat format)
        {
            RefreshDocumentStatus();

            bool isStep = format == PreviewExportFormat.StepWireExperimental;
            string formatName = isStep ? "Experimental Wire STEP" : "Preview STL";
            SourceSnapshot? snapshot = loadedPart?.SourceSnapshot ??
                (projectTreeView.SelectedNode?.Tag as FileNode)?.SourceSnapshot;
            if (!CanPreviewExportCurrentPart() || loadedPart is null ||
                currentGeometryResult is null || snapshot is null)
            {
                const string reason =
                    "No usable, processed display geometry is available. Select a part and wait for processing/rendering to finish.";
                SetStatus($"{formatName} blocked: {reason}");
                MessageBox.Show(
                    $"{formatName} is unavailable.\n\n{reason}\n\nNo file was written.",
                    $"{formatName} Unavailable",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            IEnumerable<OperationAccountingRecord> accounting =
                currentGeometryResult.OperationAccounting.IsEmpty
                    ? loadedPart.OperationAccounting
                    : currentGeometryResult.OperationAccounting;
            int omittedOperationCount = accounting.Count(operation => operation.BlocksCertification);
            string safetyDetails = isStep
                ? "This writes an EXPERIMENTAL TRIANGLE-WIRE STEP reference. It contains no solid, faces, shell, B-rep, or manufacturing claim."
                : "This writes the current DISPLAY TRIANGLES as ASCII STL. Millimetres are assumed.";
            DialogResult acknowledgement = MessageBox.Show(
                $"{PreviewExportRequest.NotForManufacturingStatement}\n\n" +
                $"{safetyDetails}\n\n" +
                "Display line overlays, markings, and unresolved/unapplied DSTV operations are excluded.\n" +
                $"Operations not certified in this preview: {omittedOperationCount}.\n\n" +
                "Continue and choose an output file?",
                $"Confirm {formatName}",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (acknowledgement != DialogResult.OK)
            {
                SetStatus($"{formatName} cancelled before choosing a destination.");
                return;
            }

            string sourceName = Path.GetFileNameWithoutExtension(selectedFilePath);
            using var saveDialog = new SaveFileDialog
            {
                Title = $"Export {formatName} — NOT FOR MANUFACTURING",
                Filter = isStep
                    ? "Experimental wire STEP (*.experimental-wire.step)|*.experimental-wire.step|STEP files (*.step)|*.step|All files (*.*)|*.*"
                    : "Preview STL (*.preview.stl)|*.preview.stl|STL files (*.stl)|*.stl|All files (*.*)|*.*",
                DefaultExt = isStep ? "step" : "stl",
                AddExtension = true,
                OverwritePrompt = true,
                CheckPathExists = true,
                RestoreDirectory = true,
                FileName = string.IsNullOrWhiteSpace(sourceName)
                    ? (isStep ? "DSTVER.experimental-wire.step" : "DSTVER.preview.stl")
                    : sourceName + (isStep ? ".experimental-wire.step" : ".preview.stl")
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
                $"SourceSHA256={request.SourceSha256}; OmittedOperations={request.OmittedOperations.Length}; " +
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
                    $"OutputSHA256={report.OutputSha256 ?? "n/a"}; Issues={report.Issues.Length}");

                if (report.Succeeded)
                {
                    SetStatus($"{formatName} written (NOT FOR MANUFACTURING): {saveDialog.FileName}");
                    MessageBox.Show(
                        $"{formatName} written successfully.\n\n" +
                        $"{PreviewExportRequest.NotForManufacturingStatement}\n" +
                        $"{PreviewExportRequest.UnitsStatement}\n" +
                        $"Overlays excluded: yes\n" +
                        $"Omitted operations: {report.OmittedOperations.Length}\n" +
                        $"Vertices: {report.VertexCount:N0}\n" +
                        $"Triangles: {report.TriangleCount:N0}\n" +
                        $"Output bytes: {report.OutputByteCount:N0}\n" +
                        $"SHA-256: {report.OutputSha256}\n\n" +
                        saveDialog.FileName,
                        $"{formatName} Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                string outcome = report.Outcome == PreviewExportOutcome.Cancelled
                    ? "cancelled"
                    : report.Outcome == PreviewExportOutcome.Blocked
                        ? "blocked by mesh preflight"
                        : "failed";
                SetStatus($"{formatName} {outcome}; no destination was replaced.");
                MessageBox.Show(
                    $"{formatName} {outcome}.\n\n{issueSummary}\n\n" +
                    "No destination was created or replaced.",
                    $"{formatName} {report.Outcome}",
                    MessageBoxButtons.OK,
                    report.Outcome == PreviewExportOutcome.Cancelled
                        ? MessageBoxIcon.Information
                        : MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DSTV-PREVIEW-EXPORT-UI-FAILED] {ex}");
                SetStatus($"{formatName} failed; no destination was intentionally replaced.");
                MessageBox.Show(
                    $"{formatName} failed.\n\n{ex.Message}\n\n" +
                    "The export did not complete. If an older destination existed, the atomic writer preserves it.",
                    $"{formatName} Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                previewExportInProgress = false;
                UseWaitCursor = false;
                RefreshCommandStates();
            }
        }

        private GeometryBuildOptions CreateGeometryBuildOptions()
        {
            return new GeometryBuildOptions
            {
                ArcSegments = Math.Max(8, appSettings.FeatureArcSegments),
                LegacyPreviewOperationMode = LegacyPreviewOperationMode.SemanticOverlayOnly
            };
        }

        private TreeNode? ImportFile(string filePath, bool selectAfterImport = true)
        {
            if (!File.Exists(filePath))
            {
                MessageBox.Show($"Could not find file:\n{filePath}", "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }

            var existingNode = projectTreeView.Nodes.Cast<TreeNode>()
                .FirstOrDefault(n => n.Tag is FileNode fn && string.Equals(fn.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (existingNode != null)
            {
                if (selectAfterImport)
                {
                    projectTreeView.SelectedNode = existingNode;
                }

                SetStatus($"File already loaded: {Path.GetFileName(filePath)}. Use Reload & Reprocess to recapture disk changes.", true);
                return existingNode;
            }

            SourceSnapshot snapshot;
            try
            {
                snapshot = SourceSnapshot.Load(filePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(
                    $"Could not capture an immutable source snapshot:\n{filePath}\n\n{ex.Message}",
                    "Import Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                SetStatus($"Import blocked: unable to snapshot {Path.GetFileName(filePath)}");
                return null;
            }

            var fileNode = new FileNode(snapshot);
            // Retain the legacy cache only as a compatibility view. SourceSnapshot is the
            // authoritative content and preserves the exact original bytes/newlines.
            fileNode.FileData["lines"] = snapshot.Text;

            var node = new TreeNode($"{fileNode.FileName} [NOT PROCESSED]") { Tag = fileNode };
            projectTreeView.Nodes.Add(node);
            if (selectAfterImport)
            {
                projectTreeView.SelectedNode = node;
            }

            importQueueListBox.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {fileNode.FileName}");
            if (importQueueListBox.Items.Count > 200) importQueueListBox.Items.RemoveAt(importQueueListBox.Items.Count - 1);

            SetStatus($"Imported: {fileNode.FileName}");
            RefreshCommandStates();
            return node;
        }

        private void LoadFileData(FileNode fileNode)
        {
            if (projectTreeView.SelectedNode is TreeNode selectedNode && ReferenceEquals(selectedNode.Tag, fileNode))
            {
                selectedNode.Text = $"{fileNode.FileName} [PROCESSING]";
            }

            currentDocumentStatus = null;
            statusLifecycleLabel.Text = "STATE: PROCESSING";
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
                if (projectTreeView.SelectedNode is TreeNode failedNode && ReferenceEquals(failedNode.Tag, fileNode))
                {
                    failedNode.Text = $"{fileNode.FileName} [INVALID]";
                }
            }

            PopulateHeaderInspector(lines);
            InvalidateGeometryCache();
            UpdateHud();
            if (hasValidPartData)
            {
                statusLifecycleLabel.Text = "STATE: PROCESSING";
                hudStatusLabel.Text = "State: PROCESSING";
            }
            else
            {
                statusLifecycleLabel.Text = "STATE: INVALID";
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

            propertiesGrid.SelectedObject = new HeaderInfoPropertyGridModel(rows);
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
            selectedFilePath = string.Empty;
            currentParseResult = null;
            loadedPart = null;
            currentCanonicalResult = null;
            currentGeometryResult = null;
            currentDocumentStatus = null;
            hasValidPartData = false;
            dstvFileReader.Clear();
            propertiesGrid.SelectedObject = null;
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
            headerizer.StCodeProfile = string.Empty;
            headerizer.NbLength = 0;
            headerizer.NbWebThickness = 0;
            headerizer.NbFlangeWidth = 0;
            headerizer.NbProfileHeight = 0;
            headerizer.NbFlangeThickness = 0;
        }

        private sealed class HeaderInfoPropertyGridModel : ICustomTypeDescriptor
        {
            private readonly PropertyDescriptorCollection properties;

            public HeaderInfoPropertyGridModel(IReadOnlyList<(string Field, string Value)> rows)
            {
                var descriptors = new PropertyDescriptor[rows.Count];
                for (int i = 0; i < rows.Count; i++)
                {
                    (string field, string value) = rows[i];
                    descriptors[i] = new HeaderInfoPropertyDescriptor(field, value);
                }

                properties = new PropertyDescriptorCollection(descriptors, true);
            }

            public AttributeCollection GetAttributes() => AttributeCollection.Empty;
            public string? GetClassName() => null;
            public string? GetComponentName() => null;
            public TypeConverter GetConverter() => TypeDescriptor.GetConverter(this, true);
            public EventDescriptor? GetDefaultEvent() => null;
            public PropertyDescriptor? GetDefaultProperty() => null;
            public object? GetEditor(Type editorBaseType) => null;
            public EventDescriptorCollection GetEvents() => EventDescriptorCollection.Empty;
            public EventDescriptorCollection GetEvents(Attribute[]? attributes) => EventDescriptorCollection.Empty;
            public PropertyDescriptorCollection GetProperties() => properties;
            public PropertyDescriptorCollection GetProperties(Attribute[]? attributes) => properties;
            public object GetPropertyOwner(PropertyDescriptor? pd) => this;
        }

        private sealed class HeaderInfoPropertyDescriptor : PropertyDescriptor
        {
            private readonly string value;

            public HeaderInfoPropertyDescriptor(string field, string value)
                : base(field, null)
            {
                this.value = value;
            }

            public override Type ComponentType => typeof(HeaderInfoPropertyGridModel);
            public override bool IsReadOnly => true;
            public override Type PropertyType => typeof(string);
            public override bool CanResetValue(object component) => false;
            public override object GetValue(object? component) => value;
            public override void ResetValue(object component) { }
            public override void SetValue(object? component, object? value) { }
            public override bool ShouldSerializeValue(object component) => false;
        }

        private void HandleFilesImport(IReadOnlyList<string> filePaths)
        {
            TreeNode? lastImported = null;
            foreach (string filePath in filePaths)
            {
                lastImported = ImportFile(filePath, selectAfterImport: false) ?? lastImported;
            }

            if (lastImported is not null)
            {
                projectTreeView.SelectedNode = lastImported;
            }
        }

        private void ReloadAndReprocessSelected()
        {
            if (projectTreeView.SelectedNode?.Tag is not FileNode fileNode)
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
                LoadFileData(fileNode);
                SetStatus(contentChanged
                    ? $"Reloaded changed source and queued reprocessing: {fileNode.FileName}"
                    : $"Source unchanged; forced reprocessing queued: {fileNode.FileName}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                SetStatus($"Reload failed; previous snapshot preserved: {ex.Message}");
                MessageBox.Show(
                    $"Unable to reload the selected source. The previous immutable snapshot was preserved.\n\n{ex.Message}",
                    "Reload & Reprocess Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
