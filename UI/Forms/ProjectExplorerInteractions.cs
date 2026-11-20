using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    internal static class ProjectExplorerSessionActions
    {
        internal const string RemoveCommandId = "remove-part";
        internal const string ReprocessCommandId = "reload-reprocess";
        internal const string ExportStlCommandId = "export-stl";
        internal const string ExportStepCommandId = "export-step";
        internal const string RemovePartText = "Remove Part";
        internal const string ViewBlockersText = "View Blockers";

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
            if (tree is ProjectExplorerTree projectExplorer)
            {
                projectExplorer.SetContextTarget(item);
                return true;
            }

            if (!ReferenceEquals(tree.SelectItem, item))
            {
                tree.Select(item);
            }

            return true;
        }

        internal static ToolStripMenuItem CreateCommandMenuItem(
            string text,
            string? shortcutDisplay,
            string tooltip,
            Action execute)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
            ArgumentNullException.ThrowIfNull(execute);
            var item = new ToolStripMenuItem(text)
            {
                ShortcutKeyDisplayString = shortcutDisplay ?? string.Empty,
                ToolTipText = tooltip
            };
            item.Click += (_, _) => execute();
            return item;
        }

        internal static ToolStripMenuItem CreateRemoveMenuItem(Action executeRemove)
        {
            ArgumentNullException.ThrowIfNull(executeRemove);
            var item = new ToolStripMenuItem(RemovePartText)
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
        private ToolStripMenuItem? reprocessProjectPartMenuItem;
        private ToolStripMenuItem? exportStlProjectPartMenuItem;
        private ToolStripMenuItem? exportStepProjectPartMenuItem;
        private ToolStripMenuItem? viewProjectPartBlockersMenuItem;
        private ToolStripSeparator? projectPartBlockersSeparator;

        private void InitializeProjectExplorerInteractions()
        {
            projectTreeView.TabStop = true;
            projectTreeView.AccessibleDescription =
                "Loaded parts in the current workspace. Use Up and Down to navigate; " +
                "use Ctrl or Shift to select an action group; right-click, press the Menu key, " +
                "or press Shift+F10 for actions. Ctrl+Enter opens issues for the displayed part.";
            projectTreeView.KeyDown += (_, args) =>
            {
                if (args.KeyData != (Keys.Control | Keys.Enter) || projectTreeView.SelectItem?.Tag is not FileNode file || !HasBlockersFor(file)) return;
                args.SuppressKeyPress = true;
                ShowBlockersFor(file);
            };
            projectTreeView.NodeMouseUp += ProjectTreeView_NodeMouseUp;
            projectTreeView.KeyboardContextMenuRequested += (_, _) =>
                ShowProjectExplorerContextMenuFromKeyboard();
            projectTreeView.ActionSelectionChanged += (_, _) =>
            {
                Debug.WriteLine(
                    $"[DSTV-PART-SELECTION] ActionCount={GetProjectPartActionItems().Count}; " +
                    $"Display={((projectTreeView.SelectItem?.Tag as FileNode)?.FileName ?? "none")}");
                RefreshCommandStates();
            };
            projectTreeView.DisplayItemRequested += (_, e) =>
            {
                if (e.Item.Tag is FileNode fileNode)
                {
                    LoadFileData(fileNode);
                }
                RefreshCommandStates();
            };

            projectExplorerContextMenu = new ContextMenuStrip(components)
            {
                ShowImageMargin = false
            };
            removeProjectPartMenuItem =
                ProjectExplorerSessionActions.CreateRemoveMenuItem(
                    () => ExecuteCommand(ProjectExplorerSessionActions.RemoveCommandId));
            reprocessProjectPartMenuItem =
                ProjectExplorerSessionActions.CreateCommandMenuItem(
                    "Reprocess",
                    "Ctrl+Shift+R",
                    "Reload the selected source file(s) and rebuild their retained geometry.",
                    () => ExecuteCommand(ProjectExplorerSessionActions.ReprocessCommandId));
            exportStlProjectPartMenuItem =
                ProjectExplorerSessionActions.CreateCommandMenuItem(
                    "Export STL",
                    "Ctrl+Shift+S",
                    "Export the selected processed display model(s) as validated-beta STL.",
                    () => ExecuteCommand(ProjectExplorerSessionActions.ExportStlCommandId));
            exportStepProjectPartMenuItem =
                ProjectExplorerSessionActions.CreateCommandMenuItem(
                    "Export STEP",
                    "Ctrl+Shift+E",
                    "Export the selected processed display model(s) as faceted-beta STEP.",
                    () => ExecuteCommand(ProjectExplorerSessionActions.ExportStepCommandId));
            viewProjectPartBlockersMenuItem =
                ProjectExplorerSessionActions.CreateCommandMenuItem(
                    ProjectExplorerSessionActions.ViewBlockersText,
                    null,
                    "Show display issues for this part.",
                    ShowBlockersForContextSelection);
            projectPartBlockersSeparator = new ToolStripSeparator();
            projectExplorerContextMenu.Items.AddRange(
            [
                removeProjectPartMenuItem,
                reprocessProjectPartMenuItem,
                new ToolStripSeparator(),
                exportStlProjectPartMenuItem,
                exportStepProjectPartMenuItem,
                projectPartBlockersSeparator,
                viewProjectPartBlockersMenuItem
            ]);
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

            IReadOnlyList<AntdUI.TreeItem> actionItems = GetProjectPartActionItems();
            removeProjectPartMenuItem.Enabled = CanRemoveSelectedParts();
            if (reprocessProjectPartMenuItem is not null)
            {
                reprocessProjectPartMenuItem.Enabled = CanReloadAndReprocessSelected();
            }
            if (exportStlProjectPartMenuItem is not null)
            {
                exportStlProjectPartMenuItem.Enabled = CanPreviewExportSelection();
            }
            if (exportStepProjectPartMenuItem is not null)
            {
                exportStepProjectPartMenuItem.Enabled = CanPreviewExportSelection();
            }
            if (viewProjectPartBlockersMenuItem is not null)
            {
                FileNode? singlePart = actionItems.Count == 1
                    ? actionItems[0].Tag as FileNode
                    : null;
                bool hasSinglePartBlockers =
                    singlePart is not null && HasBlockersFor(singlePart);
                viewProjectPartBlockersMenuItem.Visible = hasSinglePartBlockers;
                viewProjectPartBlockersMenuItem.Enabled = hasSinglePartBlockers;
                if (projectPartBlockersSeparator is not null)
                {
                    projectPartBlockersSeparator.Visible = hasSinglePartBlockers;
                }
            }
            projectExplorerContextMenu.Font = projectTreeView.Font;
            foreach (ToolStripItem item in projectExplorerContextMenu.Items)
            {
                item.Font = projectTreeView.Font;
            }
            UiStyler.ApplyToolStripTheme(
                projectExplorerContextMenu,
                palette,
                UiStyler.IsCompact(appSettings));
            projectExplorerContextMenu.Show(projectTreeView, location);
        }

        private void ShowProjectExplorerContextMenuFromKeyboard()
        {
            if (GetProjectPartActionItems().Count == 0)
            {
                return;
            }

            // AntdUI does not expose a stable public row rectangle. Center the keyboard menu
            // in the focused tree so it remains visible regardless of scrolling or DPI.
            var location = new Point(
                Math.Max(8, projectTreeView.ClientSize.Width / 2),
                Math.Max(8, projectTreeView.ClientSize.Height / 2));
            ShowProjectExplorerContextMenu(location);
        }

        private IReadOnlyList<AntdUI.TreeItem> GetProjectPartActionItems()
        {
            AntdUI.TreeItem[] selected = projectTreeView.ActionSelection
                .Where(item => item.Tag is FileNode)
                .ToArray();
            if (selected.Length > 0)
            {
                return selected;
            }

            AntdUI.TreeItem? displayed = projectTreeView.SelectItem;
            return displayed?.Tag is FileNode
                ? new[] { displayed }
                : Array.Empty<AntdUI.TreeItem>();
        }

        private void ShowBlockersForContextSelection()
        {
            IReadOnlyList<AntdUI.TreeItem> selected = GetProjectPartActionItems();
            if (selected.Count == 1 && selected[0].Tag is FileNode fileNode)
            {
                ShowBlockersFor(fileNode);
            }
        }
    }
}
