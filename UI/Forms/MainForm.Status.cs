using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Rendering.Camera;
using DSTVER.Core.Status;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private void splitWorkspace_SplitterMoved(object sender, SplitterEventArgs e)
        {
            if (!changingWorkspacePanelState && !IsLeftWorkspacePaneCollapsed())
            {
                lastExpandedLeftPaneWidth = ClampLeftPaneWidth(splitWorkspace.SplitterDistance);
            }
            SetStatus($"Workspace Parts width: {splitWorkspace.SplitterDistance}px", true);
        }

        private void splitCenterRight_SplitterMoved(object sender, SplitterEventArgs e)
        {
            if (!changingWorkspacePanelState && !IsRightInspectorPaneCollapsed())
            {
                lastExpandedRightPaneWidth = GetCurrentRightPaneWidth();
            }
            SetStatus($"Inspector pane width: {splitCenterRight.Panel2.Width}px", true);
        }
        private void inspectorTabControl_SelectedIndexChanged(object sender, EventArgs e) => SetStatus($"Inspector: {inspectorTabControl.SelectedTab?.Text}", true);

        private void openHelpFormButton_Click(object? sender, EventArgs e)
        {
            using var helpForm = new HelpForm(appSettings);
            helpForm.ShowDialog(this);
        }

        private void SetStatus(string message, bool hint = false)
        {
            Debug.WriteLine(
                $"[DSTVER-STATUS] Kind={(hint ? "Hint" : "Status")}; Message={message}");
            statusBar.Message = message;
        }

        private void UpdateHud()
        {
            string nearestFace = appSettings.ShowFace
                ? $"{Environment.NewLine}Nearest face: " +
                  OrientationFaceResolver.GetNearestFace(cameraState.Orientation)
                : string.Empty;
            hudViewLabel.Text =
                $"View: {GetViewName()} | Mode: {GetRenderModeDisplayName(renderViewMode)} | " +
                $"Ovl: {(showOverlayLines ? "On" : "Off")}{nearestFace}";
            hudZoomLabel.Text = $"Distance: {cameraState.Distance:0.##} mm";
            string selectionName = Path.GetFileName(selectedFilePath);
            hudSelectionLabel.Text = string.IsNullOrWhiteSpace(selectionName) ? "Selection: none" : $"Selection: {selectionName}";
            string state = documentProcessingStateOverride ??
                currentDocumentStatus?.ProcessingStateText ??
                "NO DOCUMENT";
            hudStatusLabel.Text = $"State: {state}";
            UpdateViewportHudLayout();
        }

        private void RefreshDocumentStatus()
        {
            // Export commands may request a refresh while geometry is still building or after
            // the worker failed. Without a completed geometry result there is no evidence for a
            // processed state, so preserve the explicit PROCESSING / PROCESSING ERROR state.
            if (currentGeometryResult is null && documentProcessingStateOverride is not null)
            {
                UpdateHud();
                RefreshCommandStates();
                return;
            }

            SourceSnapshot? snapshot = loadedPart?.SourceSnapshot ??
                (projectTreeView.SelectItem?.Tag as FileNode)?.SourceSnapshot;
            if (loadedPart is null || snapshot is null)
            {
                currentDocumentStatus = null;
                documentProcessingStateOverride = null;
                ApplyDocumentStatusPresentation();
                return;
            }

            if (currentCanonicalResult is not null)
            {
                PartLifecycleStatus canonicalLifecycle = currentCanonicalResult.LifecycleStatus;
                ExportEligibility consumerEligibility = canonicalLifecycle.ExportEligibility.IsEligible
                    ? ExportEligibility.Blocked(
                        new ExportBlockReason(
                            "DSTV-STL-EXTERNAL-VALIDATION-PENDING",
                            "Canonical geometry is validated, but the separately pinned STL reader gate is incomplete."),
                        new ExportBlockReason(
                            "DSTV-STL-FEATURE-DIMENSIONS-PENDING",
                            "Independent per-feature STL dimension validation is not implemented."))
                    : canonicalLifecycle.ExportEligibility;
                bool isCanonicalDisplay = currentCanonicalResult.IsExactValidated &&
                                          currentGeometryResult?.Fidelity == GeometryFidelity.ExactValidated;
                GeometryFidelity presentedFidelity = isCanonicalDisplay
                    ? canonicalLifecycle.GeometryFidelity
                    : currentGeometryResult?.Fidelity ?? canonicalLifecycle.GeometryFidelity;
                var lifecycle = new PartLifecycleStatus(
                    canonicalLifecycle.SourceSha256,
                    canonicalLifecycle.SemanticCompleteness,
                    presentedFidelity,
                    consumerEligibility);
                DocumentValidationEvidence validation = !isCanonicalDisplay || currentCanonicalResult.Validation is null
                    ? DocumentValidationEvidence.NotPerformed()
                    : DocumentValidationEvidence.FromTopologyReport(currentCanonicalResult.Validation);
                currentDocumentStatus = documentStatusEvaluator.Evaluate(
                    snapshot,
                    lifecycle,
                    currentCanonicalResult.OperationAccounting,
                    validation);
            }
            else
            {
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
            }
            documentProcessingStateOverride = null;
            ApplyDocumentStatusPresentation();
        }

        private void ApplyDocumentStatusPresentation()
        {
            string badge = currentDocumentStatus?.ProcessingStateText ?? "NO DOCUMENT";
            string lifecycleDescription = currentDocumentStatus?.Badge switch
            {
                DocumentStatusBadge.Approximate =>
                    "Processing completed with usable display geometry. Review source-linked feature disclosures before sharing or exporting. Reprocess refreshes source data; it does not change feature support.",
                DocumentStatusBadge.Validated =>
                    "Processing and the currently claimed canonical validation gates completed.",
                DocumentStatusBadge.Unsupported =>
                    "Processing completed, but no usable geometry path supports this document.",
                DocumentStatusBadge.Invalid =>
                    "Processing completed and found blocking source or geometry errors.",
                _ => string.Empty
            };
            DocumentStatusBadge? presentationBadge = currentDocumentStatus?.Badge switch
            {
                DocumentStatusBadge.Approximate => DocumentStatusBadge.Validated,
                { } value => value,
                null => null
            };
            statusBar.SetLifecycle(badge, presentationBadge, lifecycleDescription);
            hudStatusLabel.Text = $"State: {badge}";

            if (projectTreeView.SelectItem is AntdUI.TreeItem selectedNode && selectedNode.Tag is FileNode fileNode)
            {
                selectedNode.Text = $"{fileNode.FileName} [{badge}]";
            }

            UpdateHud();
            RefreshCommandStates();
        }

        private string GetViewName()
        {
            const double canonicalToleranceRadians = Math.PI / 360d;
            return cameraState.Orientation.TryGetCanonicalView(
                canonicalToleranceRadians,
                out CanonicalCameraView view)
                ? view.ToString()
                : "Custom";
        }
    }
}
