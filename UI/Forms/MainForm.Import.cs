using System.ComponentModel;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;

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
            foreach (string filePath in files)
            {
                if (filePath.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase) || filePath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    ImportFile(filePath);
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
            foreach (string filePath in importFileDialog.FileNames) ImportFile(filePath);
        }

        private void openPartsListFormButton_Click(object? sender, EventArgs e)
        {
            using var partsList = new PartsListForm(appSettings, appConfigPath);
            partsList.FileImported += HandleFileImport;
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

        private void exportSTLButton_Click(object? sender, EventArgs e)
        {
            using var dlg = new SaveFileDialog { Filter = "STL files (*.stl)|*.stl" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            Mesh mesh = GetCurrentMeshForExport();
            try { MeshIO.ExportAsStl(mesh, dlg.FileName); SetStatus($"STL exported: {dlg.FileName}"); }
            catch (Exception ex) { MessageBox.Show($"Export failed:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void exportSTEPButton_Click(object? sender, EventArgs e)
        {
            using var dlg = new SaveFileDialog { Filter = "STEP files (*.step;*.stp)|*.step;*.stp" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            Mesh mesh = GetCurrentMeshForExport();
            try { MeshIO.ExportAsStep(mesh, dlg.FileName); SetStatus($"STEP exported: {dlg.FileName}"); }
            catch (Exception ex) { MessageBox.Show($"Export failed:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private Mesh GetCurrentMeshForExport()
        {
            if (currentGeometryResult?.SolidMesh is Mesh builtMesh && builtMesh.Triangles.Count > 0)
            {
                return builtMesh;
            }

            if (loadedPart is not null)
            {
                currentGeometryResult = DstvGeometryBuilder.Build(loadedPart, CreateGeometryBuildOptions());
                return currentGeometryResult.SolidMesh;
            }

            (float[] rawVerts, int vertCount) = ProfileRender.CalculateVerticesCount.RenderProfile(
                headerizer.StCodeProfile,
                headerizer.NbLength,
                headerizer.NbWebThickness,
                headerizer.NbFlangeWidth,
                headerizer.NbProfileHeight,
                headerizer.NbFlangeThickness);

            var positions = new List<System.Numerics.Vector3>(vertCount);
            for (int i = 0; i < vertCount; i++)
            {
                int offset = i * 6;
                positions.Add(new System.Numerics.Vector3(rawVerts[offset], rawVerts[offset + 1], rawVerts[offset + 2]));
            }

            return BuildMesh.CompileFromData(positions, Enumerable.Range(0, vertCount));
        }

        private GeometryBuildOptions CreateGeometryBuildOptions()
        {
            return new GeometryBuildOptions
            {
                ArcSegments = Math.Max(8, appSettings.FeatureArcSegments)
            };
        }

        private void ImportFile(string filePath)
        {
            if (!File.Exists(filePath))
            {
                MessageBox.Show($"Could not find file:\n{filePath}", "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var existingNode = projectTreeView.Nodes.Cast<TreeNode>()
                .FirstOrDefault(n => n.Tag is FileNode fn && string.Equals(fn.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (existingNode != null)
            {
                projectTreeView.SelectedNode = existingNode;
                SetStatus($"File already loaded: {Path.GetFileName(filePath)}", true);
                return;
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
                return;
            }

            var fileNode = new FileNode(snapshot);
            // Retain the legacy cache only as a compatibility view. SourceSnapshot is the
            // authoritative content and preserves the exact original bytes/newlines.
            fileNode.FileData["lines"] = snapshot.Text;

            var node = new TreeNode(fileNode.FileName) { Tag = fileNode };
            projectTreeView.Nodes.Add(node);
            projectTreeView.SelectedNode = node;

            importQueueListBox.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {fileNode.FileName}");
            if (importQueueListBox.Items.Count > 200) importQueueListBox.Items.RemoveAt(importQueueListBox.Items.Count - 1);

            SetStatus($"Imported: {fileNode.FileName}");
            RefreshCommandStates();
        }

        private void LoadFileData(FileNode fileNode)
        {
            selectedFilePath = fileNode.FilePath;
            string[] lines = GetSourceLines(fileNode);
            dstvFileReader.SetLines(lines);

            try
            {
                var parser = new TextParser();
                loadedPart = parser.ParsePart(fileNode.FilePath);
                headerizer = loadedPart.Header;
                hasValidPartData = true;

                int warningCount = loadedPart.Warnings.Count;
                SetStatus(warningCount > 0
                    ? $"Loaded: {fileNode.FileName} ({warningCount} parse warning(s))"
                    : $"Loaded: {fileNode.FileName}");
            }
            catch (Exception ex)
            {
                loadedPart = null;
                currentGeometryResult = null;
                hasValidPartData = false;
                ResetHeaderizer();
                SetStatus($"Unable to parse header for {fileNode.FileName}: {ex.Message}");
            }

            PopulateHeaderInspector(lines);
            InvalidateGeometryCache();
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
            loadedPart = null;
            currentGeometryResult = null;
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
            loadedPart = null;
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

        private void HandleFileImport(string filePath) => ImportFile(filePath);
    }
}
