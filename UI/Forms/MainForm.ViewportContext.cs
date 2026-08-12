using DSTVER.Core.Rendering.Camera;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    internal static class ViewportContextInteraction
    {
        internal static bool HasExceededDragThreshold(
            Point pressLocation,
            Point currentLocation,
            Size dragSize)
        {
            int width = Math.Max(1, dragSize.Width);
            int height = Math.Max(1, dragSize.Height);
            Rectangle clickBounds = new(
                pressLocation.X - (width / 2),
                pressLocation.Y - (height / 2),
                width,
                height);
            return !clickBounds.Contains(currentLocation);
        }

        internal static bool ShouldPan(
            Point? pressLocation,
            Point currentLocation,
            bool dragObserved,
            Size dragSize) =>
            !pressLocation.HasValue ||
            dragObserved ||
            HasExceededDragThreshold(
                pressLocation.Value,
                currentLocation,
                dragSize);

        internal static bool ShouldShowContextMenu(
            Point? pressLocation,
            Point releaseLocation,
            bool dragObserved,
            Size dragSize) =>
            pressLocation.HasValue &&
            !dragObserved &&
            !HasExceededDragThreshold(
                pressLocation.Value,
                releaseLocation,
                dragSize);

        internal static IEnumerable<(string Label, CanonicalCameraView View)>
            GetFaceNavigationTargets()
        {
            yield return ("Top", CanonicalCameraView.Top);
            yield return ("Bottom", CanonicalCameraView.Bottom);
            yield return ("Left", CanonicalCameraView.Left);
            yield return ("Right", CanonicalCameraView.Right);
            yield return ("Front", CanonicalCameraView.Front);
            yield return ("Back", CanonicalCameraView.Back);
        }
    }

    public partial class MainForm
    {
        private ContextMenuStrip? viewportContextMenu;
        private ToolStripMenuItem? removeViewportPartMenuItem;
        private ToolStripMenuItem? viewportFacesMenuItem;
        private ToolStripMenuItem? resetViewportMenuItem;
        private Point? viewportRightPointerPress;
        private bool viewportRightPointerDragged;

        private void InitializeViewportContextMenu()
        {
            viewportContextMenu = new ContextMenuStrip(components)
            {
                ShowImageMargin = false
            };
            removeViewportPartMenuItem =
                ProjectExplorerSessionActions.CreateRemoveMenuItem(
                    () => ExecuteCommand(ProjectExplorerSessionActions.RemoveCommandId));
            removeViewportPartMenuItem.Enabled = false;

            viewportFacesMenuItem = new ToolStripMenuItem("Faces")
            {
                ToolTipText = "Look directly at a major face without changing the current target or zoom."
            };
            foreach ((string label, CanonicalCameraView view) in
                     ViewportContextInteraction.GetFaceNavigationTargets())
            {
                var faceMenuItem = new ToolStripMenuItem(label)
                {
                    ToolTipText =
                        $"Look directly at the {label.ToLowerInvariant()} face without changing the current target or zoom."
                };
                faceMenuItem.Click += (_, _) => ExecuteFaceNavigationCommand(view);
                viewportFacesMenuItem.DropDownItems.Add(faceMenuItem);
            }

            resetViewportMenuItem = new ToolStripMenuItem("Reset View")
            {
                ShortcutKeyDisplayString = "Ctrl+R",
                ToolTipText = "Restore the fitted home camera without changing the part or rendering state."
            };
            resetViewportMenuItem.Click += (_, _) => ExecuteCommand("reset-view");
            viewportContextMenu.Items.Add(removeViewportPartMenuItem);
            viewportContextMenu.Items.Add(new ToolStripSeparator());
            viewportContextMenu.Items.Add(viewportFacesMenuItem);
            viewportContextMenu.Items.Add(resetViewportMenuItem);
            viewportContextMenu.Opening += (_, _) => PrepareViewportContextMenu();
            AttachViewportContextMenu(viewportHostPanel);
        }

        private void SnapViewportToFace(CanonicalCameraView view) =>
            ApplyCameraUpdate(cameraNavigation.SnapCanonical(cameraState, view));

        private void AttachViewportContextMenu(Control control)
        {
            if (viewportContextMenu is null || ReferenceEquals(control, glControl))
            {
                return;
            }

            control.MouseDown -= viewportOverlay_MouseDown;
            control.MouseMove -= viewportOverlay_MouseMove;
            control.MouseUp -= viewportOverlay_MouseUp;
            control.MouseDown += viewportOverlay_MouseDown;
            control.MouseMove += viewportOverlay_MouseMove;
            control.MouseUp += viewportOverlay_MouseUp;
            foreach (Control child in control.Controls)
            {
                AttachViewportContextMenu(child);
            }
        }

        private void viewportOverlay_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && sender is Control sourceControl)
            {
                BeginViewportRightPointer(ToViewportPoint(sourceControl, e.Location));
            }
        }

        private void viewportOverlay_MouseMove(object? sender, MouseEventArgs e)
        {
            if ((e.Button & MouseButtons.Right) != MouseButtons.None &&
                sender is Control sourceControl)
            {
                ContinueViewportRightPointer(
                    ToViewportPoint(sourceControl, e.Location));
            }
        }

        private void viewportOverlay_MouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right &&
                sender is Control sourceControl)
            {
                CompleteViewportRightPointer(
                    ToViewportPoint(sourceControl, e.Location));
            }
        }

        private Point ToViewportPoint(Control sourceControl, Point location) =>
            glControl.PointToClient(sourceControl.PointToScreen(location));

        private void BeginViewportRightPointer(Point location)
        {
            viewportRightPointerPress = location;
            viewportRightPointerDragged = false;
            lastPointerPosition = location;
        }

        private bool TrackViewportRightPointer(Point location)
        {
            bool shouldPan = ViewportContextInteraction.ShouldPan(
                viewportRightPointerPress,
                location,
                viewportRightPointerDragged,
                SystemInformation.DragSize);
            if (viewportRightPointerPress.HasValue)
            {
                viewportRightPointerDragged = shouldPan;
            }

            return shouldPan;
        }

        private void ContinueViewportRightPointer(Point location)
        {
            if (TrackViewportRightPointer(location))
            {
                PanViewportFromPointer(location);
            }
        }

        private void CompleteViewportRightPointer(Point location)
        {
            bool showMenu = ViewportContextInteraction.ShouldShowContextMenu(
                viewportRightPointerPress,
                location,
                viewportRightPointerDragged,
                SystemInformation.DragSize);
            viewportRightPointerPress = null;
            viewportRightPointerDragged = false;
            if (!showMenu || viewportContextMenu is null)
            {
                return;
            }

            viewportContextMenu.Show(glControl, location);
        }

        private void PrepareViewportContextMenu()
        {
            if (viewportContextMenu is null)
            {
                return;
            }

            if (removeViewportPartMenuItem is not null)
            {
                removeViewportPartMenuItem.Enabled = HasSelectedPart();
            }

            ThemeContext theme = ThemeManager.GetContext(appSettings);
            viewportContextMenu.Font = Font;
            UiStyler.ApplyToolStripTheme(
                viewportContextMenu,
                theme.Palette,
                theme.Compact);
        }
    }
}
