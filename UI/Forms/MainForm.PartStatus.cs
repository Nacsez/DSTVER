using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Execution;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public partial class MainForm
    {
        private readonly Dictionary<FileNode, WorkspacePartStatus> workspacePartStatuses = new();
        private ToolTip? workspacePartStatusToolTip;
        private AntdUI.TreeItem? workspacePartToolTipItem;

        private void InitializeWorkspacePartStatusPresentation()
        {
            workspacePartStatusToolTip = new ToolTip(components)
            {
                ShowAlways = true,
                InitialDelay = 350,
                ReshowDelay = 100,
                AutoPopDelay = 12_000
            };
            projectTreeView.IconRatio = 0.72F;
            projectTreeView.NodeMouseMove += (_, e) => UpdateWorkspacePartStatusToolTip(e.Item);
            projectTreeView.MouseLeave += (_, _) => ClearWorkspacePartStatusToolTip();
            string existingDescription = projectTreeView.AccessibleDescription?.Trim() ?? string.Empty;
            projectTreeView.AccessibleDescription =
                (string.IsNullOrEmpty(existingDescription) ? string.Empty : existingDescription + " ") +
                "Status icons are: grey outline for not processed, " +
                "yellow circle for processing, green square for processed, and orange warning triangle for a display issue. " +
                "Hover a part for its state; right-click a part with a display issue to view details.";
        }

        private AntdUI.TreeItem CreateWorkspacePartNode(FileNode fileNode)
        {
            ArgumentNullException.ThrowIfNull(fileNode);
            var node = new AntdUI.TreeItem(fileNode.FileName) { Tag = fileNode };
            SetWorkspacePartStatus(node, fileNode, WorkspacePartStatus.NotProcessed);
            return node;
        }

        private WorkspacePartStatus ResolveWorkspacePartStatus(
            FileNode fileNode,
            KeyedBackgroundWorkState state,
            GeometryWorkPayload? payload,
            Exception? exception,
            IEnumerable<Diagnostic>? retainedDiagnostics)
        {
            if (payload is not null && fileNode.SourceSnapshot is SourceSnapshot snapshot)
            {
                return WorkspacePartStatusFactory.FromCompleted(
                    snapshot,
                    payload.ParseResult,
                    payload.Presentation.Geometry,
                    payload.Presentation.CanonicalResult,
                    HasUsableProcessedGeometry(payload.Presentation.Geometry));
            }

            if (state == KeyedBackgroundWorkState.Failed)
            {
                return WorkspacePartStatusFactory.FromFailure(
                    fileNode.SourceSnapshot,
                    exception,
                    retainedDiagnostics);
            }

            return WorkspacePartStatusFactory.FromQueueState(state);
        }

        private void SetWorkspacePartStatus(
            AntdUI.TreeItem node,
            FileNode fileNode,
            WorkspacePartStatus status)
        {
            workspacePartStatuses[fileNode] = status;
            WorkspacePartStatusVisuals.Apply(node, fileNode, status);
            if (ReferenceEquals(workspacePartToolTipItem, node))
            {
                workspacePartStatusToolTip?.SetToolTip(
                    projectTreeView,
                    status.ToolTipText);
            }

            string blockerCodes = status.HasBlockers
                ? string.Join(",", status.Blockers.Select(blocker => blocker.Code))
                : "none";
            WriteGeometryDiagnostic(
                "[DSTVER-WORKSPACE-PART-STATUS] " +
                $"File={fileNode.FileName}; State={status.State}; " +
                $"Blockers={status.Blockers.Length}; Codes={blockerCodes}");
            projectTreeView.Invalidate();
        }

        private void ForgetWorkspacePartStatus(FileNode fileNode)
        {
            workspacePartStatuses.Remove(fileNode);
        }

        private bool HasBlockersFor(FileNode fileNode) =>
            workspacePartStatuses.TryGetValue(fileNode, out WorkspacePartStatus? status) &&
            status.HasBlockers;

        private void ShowBlockersFor(FileNode fileNode)
        {
            ArgumentNullException.ThrowIfNull(fileNode);
            if (!workspacePartStatuses.TryGetValue(fileNode, out WorkspacePartStatus? status) ||
                !status.HasBlockers)
            {
                Debug.WriteLine(
                    "[DSTVER-PART-BLOCKERS-NONE] " +
                    $"File={fileNode.FileName}; The retained status has no user-visible display issues.");
                ThemedDialog.Info(
                    this,
                    "No Display Issues",
                    $"{fileNode.FileName} has no retained issues that affect its displayed model.");
                return;
            }

            WriteGeometryDiagnostic(
                "[DSTVER-PART-BLOCKERS-OPENED] " +
                $"File={fileNode.FileName}; Count={status.Blockers.Length}; " +
                $"Codes={string.Join(",", status.Blockers.Select(blocker => blocker.Code))}");
            using var dialog = new PartBlockersDialog(fileNode, status, appSettings);
            dialog.ShowDialog(this);
        }

        private void UpdateWorkspacePartStatusToolTip(AntdUI.TreeItem item)
        {
            if (ReferenceEquals(workspacePartToolTipItem, item))
            {
                return;
            }

            workspacePartToolTipItem = item;
            string text = item.Tag is FileNode fileNode &&
                          workspacePartStatuses.TryGetValue(
                              fileNode,
                              out WorkspacePartStatus? status)
                ? status.ToolTipText
                : string.Empty;
            workspacePartStatusToolTip?.SetToolTip(projectTreeView, text);
        }

        private void ClearWorkspacePartStatusToolTip()
        {
            workspacePartToolTipItem = null;
            workspacePartStatusToolTip?.SetToolTip(projectTreeView, string.Empty);
        }
    }
}
