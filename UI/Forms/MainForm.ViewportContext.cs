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
    }

    public partial class MainForm
    {
        private ContextMenuStrip? viewportContextMenu;
        private ToolStripMenuItem? resetViewportMenuItem;
        private Point? viewportRightPointerPress;
        private bool viewportRightPointerDragged;

        private void InitializeViewportContextMenu()
        {
            viewportContextMenu = new ContextMenuStrip(components)
            {
                ShowImageMargin = false
            };
            resetViewportMenuItem = new ToolStripMenuItem("Reset View")
            {
                ShortcutKeyDisplayString = "Ctrl+R",
                ToolTipText = "Restore the fitted home camera without changing the part or rendering state."
            };
            resetViewportMenuItem.Click += (_, _) => ExecuteCommand("reset-view");
            viewportContextMenu.Items.Add(resetViewportMenuItem);
            viewportContextMenu.Opening += (_, _) => ApplyViewportContextMenuTheme();
            AttachViewportContextMenu(viewportHostPanel);
        }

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
                TrackViewportRightPointer(ToViewportPoint(sourceControl, e.Location));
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
        }

        private bool TrackViewportRightPointer(Point location)
        {
            if (!viewportRightPointerPress.HasValue)
            {
                return true;
            }

            if (!viewportRightPointerDragged)
            {
                viewportRightPointerDragged =
                    ViewportContextInteraction.HasExceededDragThreshold(
                        viewportRightPointerPress.Value,
                        location,
                        SystemInformation.DragSize);
            }

            return viewportRightPointerDragged;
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

        private void ApplyViewportContextMenuTheme()
        {
            if (viewportContextMenu is null)
            {
                return;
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
