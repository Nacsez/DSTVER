using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    public partial class MainForm
    {
        private ContextMenuStrip? projectExplorerContextMenu;
        private ToolStripMenuItem? deleteProjectPartMenuItem;

        private void InitializeProjectExplorerInteractions()
        {
            projectTreeView.TabStop = true;
            projectTreeView.NodeMouseUp += ProjectTreeView_NodeMouseUp;

            projectExplorerContextMenu = new ContextMenuStrip(components)
            {
                ShowImageMargin = false
            };
            deleteProjectPartMenuItem = new ToolStripMenuItem("Delete Part")
            {
                ShortcutKeyDisplayString = "Del"
            };
            deleteProjectPartMenuItem.Click += (_, _) => ExecuteCommand("remove-part");
            projectExplorerContextMenu.Items.Add(deleteProjectPartMenuItem);
        }

        private void ProjectTreeView_NodeMouseUp(object sender, AntdUI.TreeSelectEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.Item.Tag is not FileNode)
            {
                return;
            }

            projectTreeView.Focus();
            if (!ReferenceEquals(projectTreeView.SelectItem, e.Item))
            {
                projectTreeView.Select(e.Item);
            }

            ShowProjectExplorerContextMenu(e.Location);
        }

        private void ShowProjectExplorerContextMenu(Point location)
        {
            if (projectExplorerContextMenu is null || deleteProjectPartMenuItem is null)
            {
                return;
            }

            deleteProjectPartMenuItem.Enabled = HasSelectedPart();
            projectExplorerContextMenu.Font = projectTreeView.Font;
            deleteProjectPartMenuItem.Font = projectTreeView.Font;
            UiStyler.ApplyToolStripTheme(
                projectExplorerContextMenu,
                palette,
                UiStyler.IsCompact(appSettings));
            projectExplorerContextMenu.Show(projectTreeView, location);
        }

    }
}
