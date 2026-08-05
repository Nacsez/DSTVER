using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    internal static class ProjectExplorerSessionActions
    {
        internal const string RemoveCommandId = "remove-part";
        internal const string RemoveFromWorkspaceText = "Remove from workspace";

        internal static bool IsPartContextRequest(
            MouseButtons button,
            object? itemTag) =>
            button == MouseButtons.Right && itemTag is FileNode;

        internal static bool TrySelectContextPart(
            AntdUI.Tree tree,
            MouseButtons button,
            AntdUI.TreeItem item)
        {
            ArgumentNullException.ThrowIfNull(tree);
            ArgumentNullException.ThrowIfNull(item);
            if (!IsPartContextRequest(button, item.Tag))
            {
                return false;
            }

            tree.Focus();
            if (!ReferenceEquals(tree.SelectItem, item))
            {
                tree.Select(item);
            }

            return true;
        }

        internal static ToolStripMenuItem CreateRemoveMenuItem(Action executeRemove)
        {
            ArgumentNullException.ThrowIfNull(executeRemove);
            var item = new ToolStripMenuItem(RemoveFromWorkspaceText)
            {
                ShortcutKeyDisplayString = "Del",
                ToolTipText =
                    "Remove this part from the current workspace. The source file stays on disk."
            };
            item.Click += (_, _) => executeRemove();
            return item;
        }
    }

    public partial class MainForm
    {
        private ContextMenuStrip? projectExplorerContextMenu;
        private ToolStripMenuItem? removeProjectPartMenuItem;

        private void InitializeProjectExplorerInteractions()
        {
            projectTreeView.TabStop = true;
            projectTreeView.AccessibleDescription =
                "Loaded parts in the current workspace. Use Up and Down to navigate; " +
                "right-click a part for session-only actions.";
            projectTreeView.NodeMouseUp += ProjectTreeView_NodeMouseUp;

            projectExplorerContextMenu = new ContextMenuStrip(components)
            {
                ShowImageMargin = false
            };
            removeProjectPartMenuItem =
                ProjectExplorerSessionActions.CreateRemoveMenuItem(
                    () => ExecuteCommand(ProjectExplorerSessionActions.RemoveCommandId));
            projectExplorerContextMenu.Items.Add(removeProjectPartMenuItem);
        }

        private void ProjectTreeView_NodeMouseUp(
            object sender,
            AntdUI.TreeSelectEventArgs e)
        {
            if (!ProjectExplorerSessionActions.TrySelectContextPart(
                    projectTreeView,
                    e.Button,
                    e.Item))
            {
                return;
            }

            ShowProjectExplorerContextMenu(e.Location);
        }

        private void ShowProjectExplorerContextMenu(Point location)
        {
            if (projectExplorerContextMenu is null ||
                removeProjectPartMenuItem is null)
            {
                return;
            }

            removeProjectPartMenuItem.Enabled = HasSelectedPart();
            projectExplorerContextMenu.Font = projectTreeView.Font;
            removeProjectPartMenuItem.Font = projectTreeView.Font;
            UiStyler.ApplyToolStripTheme(
                projectExplorerContextMenu,
                palette,
                UiStyler.IsCompact(appSettings));
            projectExplorerContextMenu.Show(projectTreeView, location);
        }
    }
}
