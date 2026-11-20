using System.Drawing;
using System.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Rendering;
using DSTVER.Core.Status;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.K)
            {
                e.Handled = true;
                ShowCommandSearch();
                return;
            }

            foreach (UiCommand command in commands.Values)
            {
                if (command.Shortcut != Keys.None && e.KeyData == command.Shortcut)
                {
                    ExecuteCommand(command.Id);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
            }
        }

        private void InitializeCommands()
        {
            AddCommand(new UiCommand
            {
                Id = "open-file",
                Text = "Open Files",
                Group = "File",
                Presentation = CommandPresentation.Primary,
                Shortcut = Keys.Control | Keys.O,
                Execute = () => openFileButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "parts-list",
                Text = "Parts List",
                Group = "File",
                Presentation = CommandPresentation.Primary,
                Shortcut = Keys.Control | Keys.L,
                Execute = () => openPartsListFormButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "settings",
                Text = "Settings",
                Group = "File",
                Presentation = CommandPresentation.Primary,
                Shortcut = Keys.Control | Keys.Oemcomma,
                Execute = () => openSettingsFormButton_Click(this, EventArgs.Empty)
            });

            AddCommand(new UiCommand
            {
                Id = "remove-part",
                Text = "Remove Part",
                Group = "Inspect",
                Presentation = CommandPresentation.Contextual,
                OverflowPriority = 300,
                Shortcut = Keys.Delete,
                CanExecute = CanRemoveSelectedParts,
                Execute = () => clearPartButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "clear-all",
                Text = "Clear All",
                Group = "Inspect",
                Presentation = CommandPresentation.Contextual,
                OverflowPriority = 320,
                Shortcut = Keys.Control | Keys.Delete,
                CanExecute = CanClearAllParts,
                Execute = () => clearAllPartsButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "reload-reprocess",
                Text = "Reprocess",
                Group = "Inspect",
                Presentation = CommandPresentation.Contextual,
                OverflowPriority = 280,
                Shortcut = Keys.Control | Keys.Shift | Keys.R,
                CanExecute = CanReloadAndReprocessSelected,
                Execute = ReloadAndReprocessSelected
            });

            AddCommand(new UiCommand
            {
                Id = "reset-view",
                Text = "Reset View",
                Group = "View",
                Presentation = CommandPresentation.Primary,
                Shortcut = Keys.Control | Keys.R,
                Execute = () => redrawButton_Click(this, EventArgs.Empty)
            });
            AddFaceNavigationCommands();
            AddCommand(new UiCommand
            {
                Id = "cycle-render-mode",
                Text = "Render Mode",
                Group = "View",
                Presentation = CommandPresentation.Primary,
                Shortcut = Keys.Control | Keys.M,
                Execute = CycleRenderMode
            });
            AddCommand(new UiCommand
            {
                Id = "render-translucent-blue",
                Text = "Translucent Blue",
                Group = "View",
                Shortcut = Keys.Control | Keys.D1,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(ViewportRenderMode.TranslucentBlue)
            });
            AddCommand(new UiCommand
            {
                Id = "render-light-gray",
                Text = "Light Grey",
                Group = "View",
                Shortcut = Keys.Control | Keys.D2,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(ViewportRenderMode.LightGray)
            });
            AddCommand(new UiCommand
            {
                Id = "render-colored-faces",
                Text = "Colored Faces",
                Group = "View",
                Shortcut = Keys.Control | Keys.D3,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(ViewportRenderMode.ColoredFaces)
            });
            AddCommand(new UiCommand
            {
                Id = "render-metal",
                Text = "Metal Material",
                Group = "View",
                Shortcut = Keys.Control | Keys.D4,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(ViewportRenderMode.Metal)
            });
            AddCommand(new UiCommand
            {
                Id = "toggle-overlays",
                Text = "Overlays",
                Group = "View",
                Presentation = CommandPresentation.Primary,
                Shortcut = Keys.Control | Keys.H,
                Execute = ToggleOverlayLines
            });
            AddCommand(new UiCommand
            {
                Id = "command-search",
                Text = "Command Search",
                Group = "View",
                Shortcut = Keys.Control | Keys.K,
                ShowInCommandBar = false,
                Execute = ShowCommandSearch
            });

            AddCommand(new UiCommand
            {
                Id = "export-stl",
                Text = "Export STL",
                Group = "Export",
                Presentation = CommandPresentation.Output,
                OverflowPriority = 220,
                Shortcut = Keys.Control | Keys.Shift | Keys.S,
                CanExecute = CanPreviewExportSelection,
                Execute = () => exportSTLButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "export-step",
                Text = "Export STEP",
                Group = "Export",
                Presentation = CommandPresentation.Output,
                OverflowPriority = 230,
                Shortcut = Keys.Control | Keys.Shift | Keys.E,
                CanExecute = CanPreviewExportSelection,
                Execute = () => exportSTEPButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "screenshot",
                Text = "Screenshot",
                Group = "Export",
                Presentation = CommandPresentation.Output,
                OverflowPriority = 200,
                Shortcut = Keys.F12,
                CanExecute = () => loadedPart is not null && displayedMeshRequest == geometryRequestVersion,
                Execute = () => printScreenButton_Click(this, EventArgs.Empty)
            });

            AddWorkspacePanelCommands();
            AddCommand(new UiCommand
            {
                Id = "help",
                Text = "Help",
                Group = "Help",
                Presentation = CommandPresentation.Utility,
                Shortcut = Keys.F1,
                Execute = () => openHelpFormButton_Click(this, EventArgs.Empty)
            });
        }

        private void AddCommand(UiCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            commands[command.Id] = command;
            commandOrder.Add(command.Id);
        }

        private void BuildCommandStrip()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            // Ribbon density follows the single application density setting.
            // The former independent compact-bar toggle was redundant and could
            // leave a legacy configuration stuck in a mode no longer exposed by
            // Settings.
            bool compactRibbon = theme.Compact;
            ThemeContext ribbonTheme = theme with { Compact = compactRibbon };
            int workspaceTopGap = compactRibbon ? 4 : 6;
            int textHeight = TextRenderer.MeasureText(
                "Ag",
                theme.CreateFont(),
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int iconPixels = IconDisplaySettings.CalculatePixelSize(
                appSettings.CommandIconDisplay,
                textHeight);
            int iconGap = iconPixels > 0
                ? Math.Max(3, (int)Math.Ceiling(textHeight * 0.25f))
                : 0;
            int primaryButtonHeight = Math.Max(
                compactRibbon ? 54 : 64,
                textHeight + iconPixels + iconGap + (compactRibbon ? 16 : 20));
            int targetHeight = primaryButtonHeight + (compactRibbon ? 10 : 14);
            // A prior large-font pass may have raised MinimumSize. Lower it before
            // assigning the new target or WinForms silently preserves the stale height.
            commandStrip.MinimumSize = Size.Empty;
            commandStrip.Height = targetHeight;
            commandStrip.MinimumSize = new Size(0, targetHeight);
            commandStrip.Margin = Padding.Empty;

            if (mainLayout.RowStyles.Count > 0)
            {
                mainLayout.RowStyles[0].SizeType = SizeType.Absolute;
                mainLayout.RowStyles[0].Height = commandStrip.Height;
            }

            splitWorkspace.Margin = new Padding(0, workspaceTopGap, 0, 0);
            commandStrip.Render(
                commandOrder.Select(id => commands[id]),
                GetCommandToolTipText,
                ExecuteCommand,
                IsCommandChecked,
                ribbonTheme,
                appSettings.CommandIconDisplay);
        }

        private void ExecuteCommand(string commandId)
        {
            if (!commands.TryGetValue(commandId, out UiCommand? command) || !command.IsEnabled) return;
            command.Execute();
            RefreshCommandStates();
        }

        private void RefreshCommandStates()
        {
            UpdateImportAction();
            commandStrip.RefreshStates();
        }

        private void ShowCommandSearch()
        {
            using var paletteForm = new CommandPaletteForm(commands.Values.Where(c => c.IsEnabled), appSettings);
            UiStyler.ApplyTheme(paletteForm, palette, UiStyler.IsCompact(appSettings));
            FontManager.ApplyGlobalFont(paletteForm, new Font("Segoe UI", appSettings.FontSize));
            if (paletteForm.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(paletteForm.SelectedCommandId)) return;
            ExecuteCommand(paletteForm.SelectedCommandId);
        }

        private void CycleRenderMode()
        {
            IReadOnlyList<ViewportRenderMode> modes =
                ViewportPresentationContract.SupportedModes;
            int index = Enumerable.Range(0, modes.Count)
                .FirstOrDefault(candidate => modes[candidate] == renderViewMode);
            int next = (index + 1) % modes.Count;
            SetRenderMode(modes[next]);
        }

        private void SetRenderMode(ViewportRenderMode mode, bool announce = true)
        {
            bool unchanged = renderViewMode == mode;
            renderViewMode = mode;
            appSettings.ViewRenderMode = mode.ToString();
            Debug.WriteLine(
                $"[DSTVER-RENDER-MODE] mode={mode} overlay={showOverlayLines}");
            UpdateHud();
            glControl.Invalidate();

            if (unchanged && announce)
            {
                SetStatus($"Render mode: {GetRenderModeDisplayName(mode)}");
                return;
            }

            if (announce)
            {
                SetStatus($"Render mode: {GetRenderModeDisplayName(mode)}");
            }
        }

        private void ToggleOverlayLines()
        {
            showOverlayLines = !showOverlayLines;
            appSettings.ShowOverlayLines = showOverlayLines;
            Debug.WriteLine(
                $"[DSTVER-RENDER-OVERLAY] mode={renderViewMode} overlay={showOverlayLines}");
            UpdateHud();
            glControl.Invalidate();
            SetStatus(showOverlayLines ? "Contour overlays: on" : "Contour overlays: off");
        }

        private void SyncRenderModeFromSettings()
        {
            if (!Enum.TryParse(
                    appSettings.ViewRenderMode,
                    true,
                    out ViewportRenderMode parsedMode) ||
                !Enum.IsDefined(parsedMode))
            {
                parsedMode = ViewportRenderMode.TranslucentBlue;
            }

            showOverlayLines = appSettings.ShowOverlayLines;
            SetRenderMode(parsedMode, announce: false);
        }

        private static string GetRenderModeDisplayName(ViewportRenderMode mode) =>
            ViewportPresentationContract.GetDisplayName(mode);

        private string GetCommandToolTipText(UiCommand command)
        {
            string description = command.Id switch
            {
                "reset-view" => "Restore the home orientation and fit the selected part in the viewport.",
                "cycle-render-mode" =>
                    $"Cycle render modes. Current mode: {GetRenderModeDisplayName(renderViewMode)}.",
                "toggle-overlays" =>
                    $"Toggle contour and feature highlights without changing the surface mode. Currently {(showOverlayLines ? "on" : "off")}.",
                ToggleLeftWorkspacePaneCommandId => IsLeftWorkspacePaneCollapsed()
                    ? "Show the left Workspace Parts panel and restore its previous width."
                    : "Hide the left Workspace Parts panel and give its space to the viewport.",
                ToggleRightInspectorPaneCommandId => IsRightInspectorPaneCollapsed()
                    ? "Show the right Header Info and DSTV inspector and restore its previous width."
                    : "Hide the right inspector and give its space to the viewport.",
                _ => command.Text
            };

            string? unavailableReason = GetCommandUnavailableReason(command.Id);
            if (unavailableReason is not null)
            {
                description = $"{description} Unavailable: {unavailableReason}.";
            }

            if (command.Shortcut == Keys.None)
            {
                return description;
            }

            string shortcut = new KeysConverter().ConvertToString(command.Shortcut) ?? string.Empty;
            return string.IsNullOrWhiteSpace(shortcut)
                ? description
                : $"{description} ({shortcut})";
        }

        private bool HasSelectedPart() => GetProjectPartActionItems().Count > 0;

        private bool CanRemoveSelectedParts() =>
            !previewExportInProgress && HasSelectedPart();

        private bool CanClearAllParts() =>
            !previewExportInProgress && projectTreeView.PartCount > 0;

        private bool CanReloadAndReprocessSelected()
        {
            FileNode[] selected = GetProjectPartActionItems()
                .Select(item => item.Tag)
                .OfType<FileNode>()
                .ToArray();
            return !previewExportInProgress &&
                   selected.Length > 0 &&
                   selected.Any(fileNode => !sourceReloadRequests.IsActive(fileNode));
        }

        private bool CanPreviewExportSelection()
        {
            if (projectTreeView.IsDisplaySelectionOnly)
            {
                return CanPreviewExportCurrentPart();
            }

            return !previewExportInProgress &&
                   GetProjectPartActionItems()
                       .Select(item => item.Tag)
                       .OfType<FileNode>()
                       .Any(fileNode => TryCreatePreviewExportCandidate(
                           fileNode,
                           out _,
                           out _));
        }

        private bool CanPreviewExportCurrentPart() => GetPreviewExportUnavailableReason() is null;

        private string? GetCommandUnavailableReason(string commandId) => commandId switch
        {
            "remove-part" or "clear-all" or "reload-reprocess" when previewExportInProgress =>
                "a preview export is using immutable workspace geometry",
            "remove-part" or "reload-reprocess" when !HasSelectedPart() => "select a part in Workspace Parts",
            "reload-reprocess" when !CanReloadAndReprocessSelected() =>
                "all selected parts are already being refreshed",
            "clear-all" when projectTreeView.PartCount == 0 => "the workspace is empty",
            "export-stl" or "export-step" => GetPreviewExportSelectionUnavailableReason(),
            _ => null
        };

        private string? GetPreviewExportSelectionUnavailableReason()
        {
            if (projectTreeView.IsDisplaySelectionOnly)
            {
                return GetPreviewExportUnavailableReason();
            }

            if (previewExportInProgress)
            {
                return "an export is already running";
            }

            return GetProjectPartActionItems()
                .Select(item => item.Tag)
                .OfType<FileNode>()
                .Any(fileNode => TryCreatePreviewExportCandidate(fileNode, out _, out _))
                    ? null
                    : "none of the selected parts has retained exportable geometry";
        }

        private string? GetPreviewExportUnavailableReason()
        {
            if (previewExportInProgress) return "an export is already running";
            if (projectTreeView.SelectItem?.Tag is not FileNode fileNode)
                return "select a part in Workspace Parts";
            return TryCreatePreviewExportCandidate(fileNode, out _, out string unavailableReason)
                ? null
                : unavailableReason;
        }

    }
}
