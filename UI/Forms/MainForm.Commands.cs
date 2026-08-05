using System.Drawing;
using DSTVER.Core.Domain;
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
                CanExecute = HasSelectedPart,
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
                CanExecute = () => projectTreeView.Items.Count > 0,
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
                Id = "render-shaded",
                Text = "Inspection Shaded",
                Group = "View",
                Shortcut = Keys.Control | Keys.D1,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Shaded)
            });
            AddCommand(new UiCommand
            {
                Id = "render-flat",
                Text = "Neutral Flat",
                Group = "View",
                Shortcut = Keys.Control | Keys.D2,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Flat)
            });
            AddCommand(new UiCommand
            {
                Id = "render-colorful",
                Text = "Face Orientation",
                Group = "View",
                Shortcut = Keys.Control | Keys.D3,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Colorful)
            });
            AddCommand(new UiCommand
            {
                Id = "render-wireframe",
                Text = "Wireframe",
                Group = "View",
                Shortcut = Keys.Control | Keys.D4,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Wireframe)
            });
            AddCommand(new UiCommand
            {
                Id = "render-studio",
                Text = "Inspection Bands",
                Group = "View",
                Shortcut = Keys.Control | Keys.D6,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Studio)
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
                Id = "toggle-command-mode",
                Text = "Compact Bar",
                Group = "View",
                ShowInCommandBar = false,
                Execute = ToggleCommandBarMode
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
                CanExecute = CanPreviewExportCurrentPart,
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
                CanExecute = CanPreviewExportCurrentPart,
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
                Execute = () => printScreenButton_Click(this, EventArgs.Empty)
            });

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
            bool compactRibbon = theme.Compact || appSettings.UseCompactCommandBar;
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
                commandId => commandId == "toggle-overlays" && showOverlayLines,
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
            commandStrip.RefreshStates();

            string? exportUnavailableReason = GetPreviewExportUnavailableReason();
            bool canExportPreview = exportUnavailableReason is null;
            exportSTLInlineButton.Enabled = canExportPreview;
            exportSTEPInlineButton.Enabled = canExportPreview;
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            ApplyInlineActionTheme(exportSTLInlineButton, theme, "export-stl");
            ApplyInlineActionTheme(exportSTEPInlineButton, theme, "export-step");
            ApplyInlineActionTheme(captureInlineButton, theme, "screenshot");
            exportSTLInlineButton.Text = "Export STL";
            exportSTEPInlineButton.Text = "Export STEP";
            captureInlineButton.Text = "Screenshot";
            exportSTLDescriptionLabel.Text = exportSTLInlineButton.Enabled
                ? "Topology-validated display mesh · millimetres"
                : $"Unavailable: {exportUnavailableReason}";
            exportSTEPDescriptionLabel.Text = exportSTEPInlineButton.Enabled
                ? "Faceted AP203 solid · polygonal curves"
                : $"Unavailable: {exportUnavailableReason}";

            string unavailableSuffix = exportUnavailableReason is null
                ? string.Empty
                : $" Unavailable: {exportUnavailableReason}.";
            inlineToolTip.SetToolTip(
                exportSTLInlineButton,
                "Export topology-validated STL beta (millimetres assumed)." +
                unavailableSuffix);
            inlineToolTip.SetToolTip(
                exportSTEPInlineButton,
                "Export a shaded, topology-validated faceted STEP beta solid." +
                unavailableSuffix);
            inlineToolTip.SetToolTip(captureInlineButton, "Capture a viewport screenshot.");

            exportSTLInlineButton.AccessibleDescription = inlineToolTip.GetToolTip(exportSTLInlineButton);
            exportSTEPInlineButton.AccessibleDescription = inlineToolTip.GetToolTip(exportSTEPInlineButton);
            captureInlineButton.AccessibleDescription = inlineToolTip.GetToolTip(captureInlineButton);
            UpdateExportButtonLayout();
        }

        private void ShowCommandSearch()
        {
            using var paletteForm = new CommandPaletteForm(commands.Values.Where(c => c.IsEnabled), appSettings);
            UiStyler.ApplyTheme(paletteForm, palette, UiStyler.IsCompact(appSettings));
            FontManager.ApplyGlobalFont(paletteForm, new Font("Segoe UI", appSettings.FontSize));
            if (paletteForm.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(paletteForm.SelectedCommandId)) return;
            ExecuteCommand(paletteForm.SelectedCommandId);
        }

        private void ToggleCommandBarMode()
        {
            appSettings.UseCompactCommandBar = !appSettings.UseCompactCommandBar;
            BuildCommandStrip();
            ApplyAppTheme();
            SetStatus(appSettings.UseCompactCommandBar ? "Compact ribbon enabled." : "Large ribbon enabled.");
        }

        private void CycleRenderMode()
        {
            RenderViewMode[] modes =
            [
                RenderViewMode.Shaded,
                RenderViewMode.Flat,
                RenderViewMode.Colorful,
                RenderViewMode.Wireframe,
                RenderViewMode.Studio
            ];

            int index = Array.IndexOf(modes, renderViewMode);
            int next = (index + 1) % modes.Length;
            SetRenderMode(modes[next]);
        }

        private void SetRenderMode(RenderViewMode mode, bool announce = true)
        {
            bool overlayDiagnosticView = mode == RenderViewMode.XRay;
            if (!overlayDiagnosticView)
            {
                lastSolidRenderViewMode = mode;
                appSettings.LastSolidRenderMode = mode.ToString();
            }

            bool unchanged =
                renderViewMode == mode &&
                showOverlayLines == overlayDiagnosticView;
            renderViewMode = mode;
            showOverlayLines = overlayDiagnosticView;
            appSettings.ViewRenderMode = mode.ToString();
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
            bool enableOverlayView = renderViewMode != RenderViewMode.XRay;
            SetRenderMode(
                enableOverlayView
                    ? RenderViewMode.XRay
                    : lastSolidRenderViewMode,
                announce: false);
            SetStatus(
                enableOverlayView
                    ? "Overlay diagnostic view: on"
                    : "Overlay diagnostic view: off");
        }

        private void SyncRenderModeFromSettings()
        {
            if (!TryParseSolidRenderMode(
                    appSettings.LastSolidRenderMode,
                    out lastSolidRenderViewMode))
            {
                lastSolidRenderViewMode = RenderViewMode.Shaded;
                appSettings.LastSolidRenderMode = lastSolidRenderViewMode.ToString();
            }

            if (!Enum.TryParse(
                    appSettings.ViewRenderMode,
                    true,
                    out RenderViewMode parsedMode) ||
                !Enum.IsDefined(parsedMode))
            {
                parsedMode = RenderViewMode.XRay;
            }

            SetRenderMode(parsedMode, announce: false);
        }

        private static bool TryParseSolidRenderMode(
            string? value,
            out RenderViewMode mode)
        {
            return Enum.TryParse(value, true, out mode) &&
                Enum.IsDefined(mode) &&
                mode != RenderViewMode.XRay;
        }

        private static int GetTriangleShaderMode(RenderViewMode mode)
        {
            return mode switch
            {
                RenderViewMode.Shaded => 1,
                RenderViewMode.Colorful => 2,
                RenderViewMode.Studio => 3,
                RenderViewMode.XRay => 4,
                _ => 0
            };
        }

        private static string GetRenderModeDisplayName(RenderViewMode mode)
        {
            return mode switch
            {
                RenderViewMode.Shaded => "Inspection Shaded",
                RenderViewMode.Flat => "Neutral Flat",
                RenderViewMode.Colorful => "Face Orientation",
                RenderViewMode.Wireframe => "Wireframe",
                RenderViewMode.XRay => "Overlay",
                RenderViewMode.Studio => "Inspection Bands",
                _ => "Inspection Shaded"
            };
        }

        private string GetCommandToolTipText(UiCommand command)
        {
            string description = command.Id switch
            {
                "reset-view" => "Restore the home orientation and fit the selected part in the viewport.",
                "cycle-render-mode" =>
                    $"Cycle render modes. Current mode: {GetRenderModeDisplayName(renderViewMode)}.",
                "toggle-overlays" =>
                    $"Toggle the combined translucent X-ray and semantic contour overlay view. Currently {(showOverlayLines ? "on" : "off")}.",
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

        private bool HasSelectedPart() => projectTreeView.SelectItem?.Tag is FileNode;
        private bool CanReloadAndReprocessSelected() =>
            projectTreeView.SelectItem?.Tag is FileNode fileNode &&
            !sourceReloadRequests.IsActive(fileNode);
        private bool CanPreviewExportCurrentPart() => GetPreviewExportUnavailableReason() is null;

        private string? GetCommandUnavailableReason(string commandId) => commandId switch
        {
            "remove-part" or "reload-reprocess" when !HasSelectedPart() => "select a part in Project Explorer",
            "reload-reprocess" when projectTreeView.SelectItem?.Tag is FileNode fileNode &&
                                     sourceReloadRequests.IsActive(fileNode) =>
                "the selected part's source snapshot is already being refreshed",
            "clear-all" when projectTreeView.Items.Count == 0 => "the workspace is empty",
            "export-stl" or "export-step" => GetPreviewExportUnavailableReason(),
            _ => null
        };

        private string? GetPreviewExportUnavailableReason()
        {
            if (previewExportInProgress) return "an export is already running";
            if (geometryBuildInProgress) return "geometry is still processing";
            if (!HasSelectedPart()) return "select a part in Project Explorer";
            if (!hasValidPartData || loadedPart is null) return "the selected part did not parse successfully";
            if (loadedPart.SemanticCompleteness == SemanticCompleteness.Invalid)
                return "the selected part has invalid semantic data";
            if (currentDocumentStatus?.Badge is not
                (DocumentStatusBadge.Approximate or DocumentStatusBadge.Validated))
                return currentDocumentStatus?.Badge switch
                {
                    DocumentStatusBadge.Unsupported => "the selected part uses unsupported geometry",
                    DocumentStatusBadge.Invalid => "the selected part failed validation",
                    _ => "processed geometry is not ready"
                };
            if (currentGeometryResult is null) return "processed geometry is not ready";
            if (currentGeometryResult.Fidelity is GeometryFidelity.Unsupported or GeometryFidelity.Failed)
                return "the selected part has no exportable solid geometry";
            if (currentGeometryResult.SolidMesh.Vertices.Count == 0 ||
                (currentGeometryResult.SolidMesh.Triangles.Count == 0 &&
                 currentGeometryResult.SolidMesh.Indices.Count == 0))
                return "the processed solid mesh is empty";
            return null;
        }

    }
}
