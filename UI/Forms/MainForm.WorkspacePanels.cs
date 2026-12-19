using System.Diagnostics;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    public partial class MainForm
    {
        internal const string ToggleLeftWorkspacePaneCommandId = "toggle-left-workspace-pane";
        internal const string ToggleRightInspectorPaneCommandId = "toggle-right-inspector-pane";

        private int lastExpandedLeftPaneWidth = 240;
        private int lastExpandedRightPaneWidth = 344;
        private bool changingWorkspacePanelState;
        private bool workspaceWasMinimized;

        protected override void OnResize(EventArgs e)
        {
            bool minimized = WindowState == FormWindowState.Minimized;
            bool restoring = workspaceWasMinimized && !minimized;
            workspaceWasMinimized = minimized;
            base.OnResize(e);

            // The first table layout after a zero-sized client can reserve most of
            // the window for the status row. Remeasure once at the restored width.
            if (restoring && !IsDisposed)
                mainLayout.PerformLayout();
        }

        /// <summary>
        /// Adds the always-visible workspace utilities. ModernCommandBar renders
        /// this command group at the upper-right, immediately before Help.
        /// </summary>
        private void AddWorkspacePanelCommands()
        {
            AddCommand(new UiCommand
            {
                Id = ToggleLeftWorkspacePaneCommandId,
                Text = "L",
                AccessibleName = "Toggle left Workspace Parts panel",
                Description = "Show or hide the left Workspace Parts panel. The last expanded width is restored.",
                Group = "WorkspaceUtility",
                Presentation = CommandPresentation.Utility,
                Execute = ToggleLeftWorkspacePane
            });
            AddCommand(new UiCommand
            {
                Id = ToggleRightInspectorPaneCommandId,
                Text = "R",
                AccessibleName = "Toggle right inspector panel",
                Description = "Show or hide the right Header Info and DSTV inspector. The last expanded width is restored.",
                Group = "WorkspaceUtility",
                Presentation = CommandPresentation.Utility,
                Execute = ToggleRightInspectorPane
            });
        }

        private bool IsCommandChecked(string commandId) => commandId switch
        {
            "toggle-overlays" => showOverlayLines,
            ToggleLeftWorkspacePaneCommandId => !IsLeftWorkspacePaneCollapsed(),
            ToggleRightInspectorPaneCommandId => !IsRightInspectorPaneCollapsed(),
            _ => false
        };

        private void ToggleLeftWorkspacePane()
        {
            changingWorkspacePanelState = true;
            try
            {
                if (IsLeftWorkspacePaneCollapsed())
                {
                    splitWorkspace.Panel1Collapsed = false;
                    splitWorkspace.SplitterDistance = ClampLeftPaneWidth(lastExpandedLeftPaneWidth);
                    AnnounceWorkspacePanelState("Workspace Parts", visible: true);
                }
                else
                {
                    lastExpandedLeftPaneWidth = ClampLeftPaneWidth(splitWorkspace.SplitterDistance);
                    splitWorkspace.Panel1Collapsed = true;
                    AnnounceWorkspacePanelState("Workspace Parts", visible: false);
                }
            }
            finally
            {
                changingWorkspacePanelState = false;
            }

            RefreshWorkspacePanelPresentation();
        }

        private void ToggleRightInspectorPane()
        {
            changingWorkspacePanelState = true;
            try
            {
                if (IsRightInspectorPaneCollapsed())
                {
                    splitCenterRight.Panel2Collapsed = false;
                    splitCenterRight.SplitterDistance = SplitterDistanceForRightPaneWidth(
                        lastExpandedRightPaneWidth);
                    AnnounceWorkspacePanelState("Inspector", visible: true);
                }
                else
                {
                    lastExpandedRightPaneWidth = GetCurrentRightPaneWidth();
                    splitCenterRight.Panel2Collapsed = true;
                    AnnounceWorkspacePanelState("Inspector", visible: false);
                }
            }
            finally
            {
                changingWorkspacePanelState = false;
            }

            RefreshWorkspacePanelPresentation();
        }

        private void RefreshWorkspacePanelPresentation()
        {
            commandStrip.RefreshStates();
            splitWorkspace.PerformLayout();
            splitCenterRight.PerformLayout();
            viewportHostPanel.PerformLayout();
            UpdateViewportHudLayout();
            glControl.Invalidate();
        }

        private void ApplyWorkspacePanelCollapsedState(
            bool leftPaneCollapsed,
            bool rightPaneCollapsed)
        {
            changingWorkspacePanelState = true;
            try
            {
                splitWorkspace.Panel1Collapsed = leftPaneCollapsed;
                splitCenterRight.Panel2Collapsed = rightPaneCollapsed;
            }
            finally
            {
                changingWorkspacePanelState = false;
            }
        }

        private void AnnounceWorkspacePanelState(string panelName, bool visible)
        {
            string state = visible ? "shown" : "hidden";
            Debug.WriteLine(
                $"[DSTVER-WORKSPACE-PANEL] panel={panelName}; state={state}; " +
                $"leftWidth={lastExpandedLeftPaneWidth}; rightWidth={lastExpandedRightPaneWidth}; " +
                $"dpi={Math.Max(96, DeviceDpi)}");
            SetStatus($"{panelName} panel {state}.", true);
        }

        private void RememberWorkspacePanelWidths(int leftPaneWidth, int rightPaneWidth)
        {
            // ApplyWorkspaceLayout already clamps these against the target
            // expanded geometry, which may differ from the currently collapsed
            // control widths. Do not re-clamp against stale pre-restore bounds.
            lastExpandedLeftPaneWidth = Math.Max(0, leftPaneWidth);
            lastExpandedRightPaneWidth = Math.Max(0, rightPaneWidth);
        }

        private bool IsLeftWorkspacePaneCollapsed() => splitWorkspace.Panel1Collapsed;

        private bool IsRightInspectorPaneCollapsed() => splitCenterRight.Panel2Collapsed;

        private int GetPersistedLeftPaneWidth() => IsLeftWorkspacePaneCollapsed()
            ? ClampLeftPaneWidth(lastExpandedLeftPaneWidth)
            : ClampLeftPaneWidth(splitWorkspace.SplitterDistance);

        private int GetPersistedCenterPaneWidth() => IsRightInspectorPaneCollapsed()
            ? SplitterDistanceForRightPaneWidth(lastExpandedRightPaneWidth)
            : ClampCenterPaneWidth(splitCenterRight.SplitterDistance);

        private int GetPersistedRightPaneWidth() => IsRightInspectorPaneCollapsed()
            ? ClampRightPaneWidth(lastExpandedRightPaneWidth)
            : GetCurrentRightPaneWidth();

        private int ClampLeftPaneWidth(int desiredWidth)
        {
            int currentDpi = Math.Max(96, DeviceDpi);
            return UiLayoutMetrics.ClampSplitterDistance(
                desiredWidth,
                splitWorkspace.Width,
                splitWorkspace.SplitterWidth,
                UiLayoutMetrics.ScalePixelsBetweenDpi(180, 96, currentDpi),
                UiLayoutMetrics.ScalePixelsBetweenDpi(500, 96, currentDpi));
        }

        private int ClampCenterPaneWidth(int desiredWidth)
        {
            int currentDpi = Math.Max(96, DeviceDpi);
            return UiLayoutMetrics.ClampSplitterDistance(
                desiredWidth,
                splitCenterRight.Width,
                splitCenterRight.SplitterWidth,
                UiLayoutMetrics.ScalePixelsBetweenDpi(350, 96, currentDpi),
                UiLayoutMetrics.ScalePixelsBetweenDpi(220, 96, currentDpi));
        }

        private int ClampRightPaneWidth(int desiredWidth)
        {
            int splitterDistance = SplitterDistanceForRightPaneWidth(desiredWidth);
            return Math.Max(
                0,
                splitCenterRight.Width - splitCenterRight.SplitterWidth - splitterDistance);
        }

        private int SplitterDistanceForRightPaneWidth(int desiredRightWidth) =>
            ClampCenterPaneWidth(
                splitCenterRight.Width -
                splitCenterRight.SplitterWidth -
                Math.Max(0, desiredRightWidth));

        private int GetCurrentRightPaneWidth() => Math.Max(
            0,
            splitCenterRight.Width -
            splitCenterRight.SplitterWidth -
            ClampCenterPaneWidth(splitCenterRight.SplitterDistance));
    }
}
