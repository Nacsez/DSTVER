using DSTVER.Core.Domain;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public partial class MainForm
    {
        private readonly Dictionary<FileNode, WorkspacePartMetadata> workspacePartMetadata = [];
        private WorkspacePartField? workspacePartGroupBy;
        private WorkspacePartField workspacePartSortBy = WorkspacePartField.Filename;
        private bool workspacePartSortDescending = true;
        private ContextMenuStrip? workspacePartGroupMenu;
        private ContextMenuStrip? workspacePartSortMenu;
        private ToolTip? workspacePartViewToolTip;

        private void InitializeWorkspacePartView()
        {
            workspacePartViewToolTip = new ToolTip(components)
            {
                ShowAlways = true,
                InitialDelay = 350,
                ReshowDelay = 100,
                AutoPopDelay = 12_000
            };
            workspacePartGroupMenu = new ContextMenuStrip(components)
            {
                ShowCheckMargin = true,
                ShowImageMargin = false
            };
            foreach (WorkspacePartFieldOption option in WorkspacePartViewLogic.GroupMenuOptions)
            {
                var item = new ToolStripMenuItem(option.DisplayName)
                {
                    Tag = option.Field
                };
                item.Click += (_, _) =>
                {
                    WorkspacePartField? selected = option.Field == WorkspacePartField.None ||
                                                   workspacePartGroupBy == option.Field
                        ? null
                        : option.Field;
                    SetWorkspacePartGrouping(selected);
                };
                workspacePartGroupMenu.Items.Add(item);
            }

            workspacePartSortMenu = new ContextMenuStrip(components)
            {
                ShowCheckMargin = true,
                ShowImageMargin = false
            };
            foreach (WorkspacePartFieldOption option in WorkspacePartViewLogic.SortFields)
            {
                var item = new ToolStripMenuItem(option.DisplayName)
                {
                    Tag = option.Field
                };
                item.Click += (_, _) => SetWorkspacePartSort(option.Field);
                workspacePartSortMenu.Items.Add(item);
            }

            workspacePartsHeader.GroupByButton.Click += (_, _) =>
            {
                RefreshWorkspacePartMenuChecks();
                ShowWorkspacePartMenu(workspacePartGroupMenu, workspacePartsHeader.GroupByButton);
            };
            workspacePartsHeader.SortByButton.Click += (_, _) =>
            {
                RefreshWorkspacePartMenuChecks();
                ShowWorkspacePartMenu(workspacePartSortMenu, workspacePartsHeader.SortByButton);
            };
            workspacePartsHeader.SortDirectionButton.Click += (_, _) =>
            {
                workspacePartSortDescending = !workspacePartSortDescending;
                ApplyWorkspacePartView(resetGroupExpansion: false);
                CaptureWorkspacePartViewPreferenceInMemory();
            };
            workspacePartsHeader.ClearGroupingButton.Click += (_, _) =>
                SetWorkspacePartGrouping(null);

            RefreshWorkspacePartViewControls();
        }

        private void SetWorkspacePartGrouping(WorkspacePartField? field)
        {
            WorkspacePartField? normalized =
                field is WorkspacePartField candidate && WorkspacePartViewLogic.IsGroupField(candidate)
                    ? candidate
                    : null;
            bool changed = workspacePartGroupBy != normalized;
            workspacePartGroupBy = normalized;
            ApplyWorkspacePartView(resetGroupExpansion: changed);
            CaptureWorkspacePartViewPreferenceInMemory();
        }

        private void SetWorkspacePartSort(WorkspacePartField field)
        {
            WorkspacePartField normalized = WorkspacePartViewLogic.IsSortField(field)
                ? field
                : WorkspacePartField.Filename;
            if (workspacePartSortBy == normalized)
            {
                RefreshWorkspacePartViewControls();
                return;
            }

            workspacePartSortBy = normalized;
            ApplyWorkspacePartView(resetGroupExpansion: false);
            CaptureWorkspacePartViewPreferenceInMemory();
        }

        private void ApplyWorkspacePartView(bool resetGroupExpansion)
        {
            AntdUI.TreeItem[] partItems = projectTreeView.PartItems.ToArray();
            foreach (AntdUI.TreeItem item in partItems)
            {
                if (item.Tag is FileNode fileNode)
                {
                    // SourceSnapshot is immutable. Retain its parsed header metadata
                    // until Reload & Reprocess explicitly refreshes this FileNode.
                    if (!workspacePartMetadata.ContainsKey(fileNode))
                    {
                        workspacePartMetadata.Add(
                            fileNode,
                            CreateWorkspacePartMetadata(fileNode));
                    }
                }
            }

            WorkspacePartArrangement<AntdUI.TreeItem> arrangement = WorkspacePartViewLogic.Arrange(
                partItems,
                item => item.Tag is FileNode fileNode
                    ? workspacePartMetadata[fileNode]
                    : CreateFallbackWorkspacePartMetadata(item),
                new WorkspacePartViewOptions
                {
                    GroupBy = workspacePartGroupBy,
                    SortBy = workspacePartSortBy,
                    Descending = workspacePartSortDescending,
                    SortGroupByFields = appSettings.SortGroupByFields
                });

            AntdUI.TreeItem[] orderedParts = arrangement.IsGrouped
                ? arrangement.Groups.SelectMany(group => group.Items).ToArray()
                : arrangement.UngroupedItems.ToArray();
            ProjectExplorerPartGroup[] groups = arrangement.Groups
                .Select(group => new ProjectExplorerPartGroup(
                    group.Key,
                    group.HeaderText,
                    group.Items))
                .ToArray();
            projectTreeView.RebuildPartView(
                orderedParts,
                groups,
                resetGroupExpansion);
            RefreshWorkspacePartViewControls();
            RefreshCommandStates();
        }

        private void RefreshWorkspacePartMetadata(FileNode fileNode)
        {
            ArgumentNullException.ThrowIfNull(fileNode);
            workspacePartMetadata[fileNode] = CreateWorkspacePartMetadata(fileNode);
            ApplyWorkspacePartView(resetGroupExpansion: false);
        }

        private void ForgetWorkspacePartMetadata(FileNode fileNode) =>
            workspacePartMetadata.Remove(fileNode);

        private void ClearWorkspacePartMetadata() => workspacePartMetadata.Clear();

        private static WorkspacePartMetadata CreateWorkspacePartMetadata(FileNode fileNode)
        {
            if (fileNode.SourceSnapshot is SourceSnapshot snapshot)
            {
                return WorkspacePartMetadata.FromSourceSnapshot(snapshot);
            }

            return new WorkspacePartMetadata(
                fileNode.FilePath,
                fileNode.FileName,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty);
        }

        private static WorkspacePartMetadata CreateFallbackWorkspacePartMetadata(
            AntdUI.TreeItem item) => new(
                item.Name ?? item.Text ?? string.Empty,
                item.Text ?? string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty);

        private void RestoreWorkspacePartViewPreferences(WorkspaceLayoutState layout)
        {
            ArgumentNullException.ThrowIfNull(layout);
            WorkspacePartField? restoredGroupBy = WorkspacePartViewLogic.NormalizeGroupField(
                layout.WorkspacePartGroupBy);
            bool groupChanged = workspacePartGroupBy != restoredGroupBy;
            workspacePartGroupBy = restoredGroupBy;
            workspacePartSortBy = WorkspacePartViewLogic.NormalizeSortField(
                layout.WorkspacePartSortBy);
            workspacePartSortDescending = layout.WorkspacePartSortDescending;
            ApplyWorkspacePartView(resetGroupExpansion: groupChanged);
        }

        private void CaptureWorkspacePartViewPreferenceInMemory()
        {
            appSettings.LastWorkspaceLayout = WorkspaceLayoutSerializer.Serialize(
                CaptureWorkspaceLayout());
        }

        private void RefreshWorkspacePartViewControls()
        {
            string groupName = workspacePartGroupBy is WorkspacePartField groupField
                ? WorkspacePartViewLogic.GetDisplayName(groupField)
                : "None";
            string sortName = WorkspacePartViewLogic.GetDisplayName(workspacePartSortBy);
            string direction = workspacePartSortDescending ? "Descending" : "Ascending";
            string nextDirection = workspacePartSortDescending ? "Ascending" : "Descending";

            workspacePartsHeader.GroupByButton.Toggle = workspacePartGroupBy.HasValue;
            workspacePartsHeader.GroupByButton.AccessibleName = $"Group By: {groupName}";
            workspacePartsHeader.GroupByButton.AccessibleDescription =
                $"Group Workspace Parts by one DSTV header property. Current grouping: {groupName}.";
            workspacePartsHeader.SortByButton.AccessibleName = $"Sort By: {sortName}";
            workspacePartsHeader.SortByButton.AccessibleDescription =
                $"Sort Workspace Parts by a filename or DSTV header property. Current sort: {sortName}.";
            workspacePartsHeader.SortDirectionButton.AccessibleName =
                $"Sort direction: {direction}";
            workspacePartsHeader.SortDirectionButton.AccessibleDescription =
                $"Workspace Parts are sorted {direction.ToLowerInvariant()}. Activate to use {nextDirection.ToLowerInvariant()}.";
            workspacePartsHeader.ClearGroupingButton.Visible = workspacePartGroupBy.HasValue;
            workspacePartsHeader.ClearGroupingButton.AccessibleDescription =
                $"Clear the current {groupName} grouping without changing the {sortName} sort.";

            workspacePartViewToolTip?.SetToolTip(
                workspacePartsHeader.GroupByButton,
                $"Group By: {groupName}");
            workspacePartViewToolTip?.SetToolTip(
                workspacePartsHeader.SortByButton,
                $"Sort By: {sortName}");
            workspacePartViewToolTip?.SetToolTip(
                workspacePartsHeader.SortDirectionButton,
                $"{direction} (click for {nextDirection.ToLowerInvariant()})");
            workspacePartViewToolTip?.SetToolTip(
                workspacePartsHeader.ClearGroupingButton,
                $"Clear {groupName} grouping");

            RefreshWorkspacePartMenuChecks();
            ApplyWorkspacePartViewIcons();
            workspacePartsHeader.PerformLayout();
        }

        private void RefreshWorkspacePartMenuChecks()
        {
            if (workspacePartGroupMenu is not null)
            {
                foreach (ToolStripItem rawItem in workspacePartGroupMenu.Items)
                {
                    if (rawItem is not ToolStripMenuItem item ||
                        item.Tag is not WorkspacePartField field)
                    {
                        continue;
                    }

                    item.Checked = field == WorkspacePartField.None
                        ? !workspacePartGroupBy.HasValue
                        : workspacePartGroupBy == field;
                }
            }

            if (workspacePartSortMenu is not null)
            {
                foreach (ToolStripItem rawItem in workspacePartSortMenu.Items)
                {
                    if (rawItem is ToolStripMenuItem item &&
                        item.Tag is WorkspacePartField field)
                    {
                        item.Checked = workspacePartSortBy == field;
                    }
                }
            }
        }

        private void ApplyWorkspacePartViewTheme(ThemeContext theme)
        {
            workspacePartsHeader.ApplyMetrics(theme.Compact, Math.Max(96, DeviceDpi));
            foreach (AntdUI.Button button in new[]
                     {
                         workspacePartsHeader.GroupByButton,
                         workspacePartsHeader.SortByButton,
                         workspacePartsHeader.SortDirectionButton
                     })
            {
                button.Type = AntdUI.TTypeMini.Default;
                UiStyler.ApplyAntdButtonTheme(
                    button,
                    theme.Palette,
                    UiButtonEmphasis.Neutral);
                // The compact header deliberately uses the quieter divider tone while
                // still sharing the complete normal/hover/pressed foreground contract.
                button.DefaultBorderColor = theme.Palette.SoftBorder;
                button.ToggleType = AntdUI.TTypeMini.Primary;
                button.ToggleBack = theme.Palette.Selection;
                button.ToggleFore = UiStyler.EnsureTextContrast(
                    theme.Palette.TextPrimary,
                    theme.Palette.Selection);
            }

            workspacePartsHeader.ClearGroupingButton.Type = AntdUI.TTypeMini.Error;
            UiStyler.ApplyAntdButtonTheme(
                workspacePartsHeader.ClearGroupingButton,
                theme.Palette,
                UiButtonEmphasis.Danger);
            if (workspacePartGroupMenu is not null)
            {
                workspacePartGroupMenu.Font = Font;
                UiStyler.ApplyToolStripTheme(
                    workspacePartGroupMenu,
                    theme.Palette,
                    theme.Compact);
            }
            if (workspacePartSortMenu is not null)
            {
                workspacePartSortMenu.Font = Font;
                UiStyler.ApplyToolStripTheme(
                    workspacePartSortMenu,
                    theme.Palette,
                    theme.Compact);
            }

            ApplyWorkspacePartViewIcons();
        }

        private void ApplyWorkspacePartViewIcons()
        {
            string stroke = ToSvgColor(palette.TextPrimary);
            ApplyButtonSvg(
                workspacePartsHeader.GroupByButton,
                "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
                $"<path d='M5 5h14M7.5 9.5h9M10 14h4M12 14v5' fill='none' stroke='{stroke}' stroke-width='2' stroke-linecap='round'/>" +
                "</svg>");
            ApplyButtonSvg(
                workspacePartsHeader.SortByButton,
                "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
                $"<path d='M5 6h10M5 11h7M5 16h4M17 9v9M14.5 15.5L17 18l2.5-2.5' fill='none' stroke='{stroke}' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'/>" +
                "</svg>");
            string directionPath = workspacePartSortDescending
                ? "M12 4v15M7.5 14.5L12 19l4.5-4.5"
                : "M12 20V5M7.5 9.5L12 5l4.5 4.5";
            ApplyButtonSvg(
                workspacePartsHeader.SortDirectionButton,
                "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
                $"<path d='{directionPath}' fill='none' stroke='{stroke}' stroke-width='2.2' stroke-linecap='round' stroke-linejoin='round'/>" +
                "</svg>");
            ApplyButtonSvg(
                workspacePartsHeader.ClearGroupingButton,
                "<svg viewBox='0 0 24 24' xmlns='http://www.w3.org/2000/svg'>" +
                "<path d='M6 6l12 12M18 6L6 18' fill='none' stroke='#FFFFFF' stroke-width='2.7' stroke-linecap='round'/>" +
                "</svg>");
        }

        private static void ApplyButtonSvg(AntdUI.Button button, string svg)
        {
            button.Icon = null;
            button.IconSvg = svg;
            button.IconHoverSvg = svg;
            button.ToggleIconSvg = svg;
            button.ToggleIconHoverSvg = svg;
        }

        private static string ToSvgColor(Color color) =>
            $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        private void ShowWorkspacePartMenu(ContextMenuStrip? menu, Control owner)
        {
            if (menu is null)
            {
                return;
            }

            menu.Show(owner, new Point(0, owner.Height));
        }
    }
}
