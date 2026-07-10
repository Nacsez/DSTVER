using DSTVER.Core.Domain;
using DSTVER.Core.Status;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private void splitWorkspace_SplitterMoved(object sender, SplitterEventArgs e) => SetStatus($"Workspace left pane width: {splitWorkspace.SplitterDistance}px", true);
        private void splitCenterRight_SplitterMoved(object sender, SplitterEventArgs e) => SetStatus($"Inspector pane width: {splitCenterRight.Panel2.Width}px", true);
        private void inspectorTabControl_SelectedIndexChanged(object sender, EventArgs e) => SetStatus($"Inspector: {inspectorTabControl.SelectedTab?.Text}", true);

        private void openHelpFormButton_Click(object? sender, EventArgs e)
        {
            using var helpForm = new HelpForm(appSettings);
            helpForm.ShowDialog(this);
        }

        private void SetStatus(string message, bool hint = false)
        {
            if (hint && !appSettings.ShowStatusHints) return;
            statusLabel.Text = message;
        }

        private void UpdateHud()
        {
            hudViewLabel.Text = $"View: {GetViewName()} | Mode: {GetRenderModeDisplayName(renderViewMode)} | Ovl: {(showOverlayLines ? "On" : "Off")}";
            hudZoomLabel.Text = $"Zoom: {cameraZoom:0}";
            string selectionName = Path.GetFileName(selectedFilePath);
            hudSelectionLabel.Text = string.IsNullOrWhiteSpace(selectionName) ? "Selection: none" : $"Selection: {selectionName}";
            hudStatusLabel.Text = $"State: {currentDocumentStatus?.BadgeText ?? "NO DOCUMENT"}";
            UpdateViewportHudLayout();
        }

        private void RefreshDocumentStatus()
        {
            SourceSnapshot? snapshot = loadedPart?.SourceSnapshot ??
                (projectTreeView.SelectedNode?.Tag as FileNode)?.SourceSnapshot;
            if (loadedPart is null || snapshot is null)
            {
                currentDocumentStatus = null;
                ApplyDocumentStatusPresentation();
                return;
            }

            GeometryFidelity fidelity = currentGeometryResult?.Fidelity ?? GeometryFidelity.ApproximatePreview;
            var lifecycle = new PartLifecycleStatus(
                snapshot.Sha256,
                loadedPart.SemanticCompleteness,
                fidelity,
                ExportEligibility.Blocked(new ExportBlockReason(
                    "DSTV-EXPORT-CANONICAL-SNAPSHOT-MISSING",
                    "A validated canonical export snapshot is not connected to this document.")));

            IEnumerable<OperationAccountingRecord> accounting =
                currentGeometryResult is { OperationAccounting.IsEmpty: false }
                    ? currentGeometryResult.OperationAccounting
                    : loadedPart.OperationAccounting;

            currentDocumentStatus = documentStatusEvaluator.Evaluate(
                snapshot,
                lifecycle,
                accounting,
                DocumentValidationEvidence.NotPerformed());
            ApplyDocumentStatusPresentation();
        }

        private void ApplyDocumentStatusPresentation()
        {
            string badge = currentDocumentStatus?.BadgeText ?? "NO DOCUMENT";
            statusLifecycleLabel.Text = $"STATE: {badge}";
            hudStatusLabel.Text = $"State: {badge}";

            if (projectTreeView.SelectedNode is TreeNode selectedNode && selectedNode.Tag is FileNode fileNode)
            {
                selectedNode.Text = $"{fileNode.FileName} [{badge}]";
            }

            RefreshCommandStates();
        }

        private string GetViewName()
        {
            if (cameraAngleY > 60f) return "Top";
            if (cameraAngleY < -60f) return "Bottom";
            float x = ((cameraAngleX % 360f) + 360f) % 360f;
            if (x > 315 || x <= 45) return "Front";
            if (x > 45 && x <= 135) return "Right";
            if (x > 135 && x <= 225) return "Back";
            return "Left";
        }
    }
}
