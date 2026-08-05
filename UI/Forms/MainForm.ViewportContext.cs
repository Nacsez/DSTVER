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
                ShortcutKeyDisplayString = "Ctrl+R"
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

            control.MouseUp -= viewportOverlay_MouseUp;
            control.MouseUp += viewportOverlay_MouseUp;
            foreach (Control child in control.Controls)
            {
                AttachViewportContextMenu(child);
            }
        }

        private void viewportOverlay_MouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right &&
                sender is Control sourceControl &&
                viewportContextMenu is not null)
            {
                viewportContextMenu.Show(sourceControl, e.Location);
            }
        }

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
            bool showMenu = viewportRightPointerPress.HasValue &&
                !viewportRightPointerDragged;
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
