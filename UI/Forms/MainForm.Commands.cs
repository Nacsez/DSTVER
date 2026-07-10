using System.Drawing;
using DSTVER.Core.Domain;
using DSTVER.Core.Status;
using DSTVER.Infrastructure.Branding;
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
                IconKey = "openFileButton.Image",
                Group = "File",
                Shortcut = Keys.Control | Keys.O,
                Execute = () => openFileButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "parts-list",
                Text = "Parts List",
                IconKey = "openPartsListFormButton.Image",
                Group = "File",
                Shortcut = Keys.Control | Keys.L,
                Execute = () => openPartsListFormButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "settings",
                Text = "Settings",
                IconKey = "openSettingsFormButton.Image",
                Group = "File",
                Shortcut = Keys.Control | Keys.Oemcomma,
                Execute = () => openSettingsFormButton_Click(this, EventArgs.Empty)
            });

            AddCommand(new UiCommand
            {
                Id = "remove-part",
                Text = "Remove Part",
                IconKey = "clearPartButton.Image",
                Group = "Inspect",
                Shortcut = Keys.Delete,
                CanExecute = HasSelectedPart,
                Execute = () => clearPartButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "clear-all",
                Text = "Clear All",
                IconKey = "clearAllPartsButton.Image",
                Group = "Inspect",
                Shortcut = Keys.Control | Keys.Delete,
                CanExecute = () => projectTreeView.Nodes.Count > 0,
                Execute = () => clearAllPartsButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "reload-reprocess",
                Text = "Reload & Reprocess",
                Group = "Inspect",
                Shortcut = Keys.Control | Keys.Shift | Keys.R,
                CanExecute = HasSelectedPart,
                Execute = ReloadAndReprocessSelected
            });

            AddCommand(new UiCommand
            {
                Id = "reset-view",
                Text = "Reset View",
                IconKey = "redrawButton.Image",
                Group = "View",
                Shortcut = Keys.Control | Keys.R,
                Execute = () => redrawButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "cycle-render-mode",
                Text = "Render Mode",
                Group = "View",
                Shortcut = Keys.Control | Keys.M,
                Execute = CycleRenderMode
            });
            AddCommand(new UiCommand
            {
                Id = "render-shaded",
                Text = "Shaded",
                Group = "View",
                Shortcut = Keys.Control | Keys.D1,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Shaded)
            });
            AddCommand(new UiCommand
            {
                Id = "render-flat",
                Text = "Flat",
                Group = "View",
                Shortcut = Keys.Control | Keys.D2,
                ShowInCommandBar = false,
                Execute = () => SetRenderMode(RenderViewMode.Flat)
            });
            AddCommand(new UiCommand
            {
                Id = "render-colorful",
                Text = "Colorful",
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
                Id = "render-xray",
                Text = "X-Ray",
                Group = "View",
                Shortcut = Keys.Control | Keys.D5,
                ShowInCommandBar = true,
                Execute = () => SetRenderMode(RenderViewMode.XRay)
            });
            AddCommand(new UiCommand
            {
                Id = "render-studio",
                Text = "Studio",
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
                Text = "Preview STL",
                IconKey = "exportSTLButton.Image",
                Group = "Export",
                Shortcut = Keys.Control | Keys.Shift | Keys.S,
                CanExecute = CanPreviewExportCurrentPart,
                Execute = () => exportSTLButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "export-step",
                Text = "Experimental Wire STEP",
                IconKey = "exportSTEPButton.Image",
                Group = "Export",
                Shortcut = Keys.Control | Keys.Shift | Keys.E,
                CanExecute = CanPreviewExportCurrentPart,
                Execute = () => exportSTEPButton_Click(this, EventArgs.Empty)
            });
            AddCommand(new UiCommand
            {
                Id = "screenshot",
                Text = "Screenshot",
                IconKey = "printScreenButton.Image",
                Group = "Export",
                Shortcut = Keys.F12,
                Execute = () => printScreenButton_Click(this, EventArgs.Empty)
            });

            AddCommand(new UiCommand
            {
                Id = "help",
                Text = "Help",
                IconKey = "openHelpFormButton.Image",
                Group = "Help",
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
            commandStrip.SuspendLayout();
            commandStrip.Items.Clear();

            string[] groups = ["File", "Inspect", "View", "Export", "Help"];
            bool compact = appSettings?.UseCompactCommandBar ?? false;
            var groupedCommands = groups
                .Select(group => new
                {
                    Group = group,
                    Commands = commandOrder
                        .Select(id => commands[id])
                        .Where(c => c.Group == group && c.ShowInCommandBar)
                        .ToList()
                })
                .Where(x => x.Commands.Count > 0)
                .ToList();

            commandStrip.AutoSize = false;
            float fontScale = Math.Clamp(commandStrip.Font.SizeInPoints / 10f, 0.9f, 1.7f);
            Size buttonSize = GetCommandButtonSize(compact, fontScale);
            int workspaceTopGap = compact
                ? Math.Max(6, (int)Math.Round(6 * fontScale))
                : Math.Max(10, (int)Math.Round(10 * fontScale));
            commandStrip.Height = buttonSize.Height + (compact
                ? Math.Max(14, (int)Math.Round(14 * fontScale))
                : Math.Max(18, (int)Math.Round(18 * fontScale)));
            commandStrip.MinimumSize = new Size(0, commandStrip.Height);
            commandStrip.Margin = Padding.Empty;
            commandStrip.LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            int iconSize = compact
                ? Math.Max(18, (int)Math.Round(20 * fontScale))
                : Math.Max(24, (int)Math.Round(28 * fontScale));
            commandStrip.ImageScalingSize = new Size(iconSize, iconSize);

            if (mainLayout.RowStyles.Count > 0)
            {
                mainLayout.RowStyles[0].SizeType = SizeType.Absolute;
                mainLayout.RowStyles[0].Height = commandStrip.Height;
            }

            splitWorkspace.Margin = new Padding(0, workspaceTopGap, 0, 0);

            for (int g = 0; g < groupedCommands.Count; g++)
            {
                if (g > 0)
                {
                    commandStrip.Items.Add(new ToolStripSeparator
                    {
                        Tag = "group-separator",
                        AutoSize = false,
                        Size = new Size(
                            compact ? Math.Max(14, (int)Math.Round(16 * fontScale)) : Math.Max(18, (int)Math.Round(20 * fontScale)),
                            Math.Max(40, buttonSize.Height - (compact ? 10 : 12))),
                        Margin = new Padding(
                            compact ? 4 : 6,
                            compact ? 6 : 8,
                            compact ? 4 : 6,
                            compact ? 6 : 8)
                    });
                }

                foreach (UiCommand command in groupedCommands[g].Commands)
                {
                    Image? image = GetCommandImage(command);
                    var button = new ToolStripButton()
                    {
                        Tag = command.Id,
                        Image = image,
                        DisplayStyle = image == null
                            ? ToolStripItemDisplayStyle.Text
                            : ToolStripItemDisplayStyle.ImageAndText,
                        TextImageRelation = TextImageRelation.ImageAboveText,
                        TextAlign = ContentAlignment.MiddleCenter,
                        ImageAlign = ContentAlignment.MiddleCenter,
                        ImageScaling = ToolStripItemImageScaling.SizeToFit,
                        ToolTipText = command.Shortcut == Keys.None ? command.Text : $"{command.Text} ({new KeysConverter().ConvertToString(command.Shortcut)})",
                        Text = command.Text,
                        Font = commandStrip.Font,
                        Enabled = command.IsEnabled,
                        AutoSize = false,
                        Size = image == null
                            ? new Size(Math.Max(88, buttonSize.Width - 6), buttonSize.Height)
                            : buttonSize
                    };

                    button.Click += CommandButton_Click;
                    commandStrip.Items.Add(button);
                }
            }

            commandStrip.ResumeLayout();
        }

        private void CommandButton_Click(object? sender, EventArgs e)
        {
            if (sender is ToolStripButton button && button.Tag is string commandId) ExecuteCommand(commandId);
        }

        private void ExecuteCommand(string commandId)
        {
            if (!commands.TryGetValue(commandId, out UiCommand? command) || !command.IsEnabled) return;
            command.Execute();
            RefreshCommandStates();
        }

        private void RefreshCommandStates()
        {
            foreach (ToolStripItem item in commandStrip.Items)
            {
                if (item is ToolStripButton button && button.Tag is string commandId && commands.TryGetValue(commandId, out UiCommand? command))
                    button.Enabled = command.IsEnabled;
            }

            exportSTLInlineButton.Enabled = CanPreviewExportCurrentPart();
            exportSTEPInlineButton.Enabled = CanPreviewExportCurrentPart();
            exportSTLInlineButton.Text = exportSTLInlineButton.Enabled
                ? "Export Preview STL (mm assumed)"
                : "Preview STL (no usable geometry)";
            exportSTEPInlineButton.Text = exportSTEPInlineButton.Enabled
                ? "Export Experimental Wire STEP"
                : "Experimental Wire STEP (no usable geometry)";
        }

        private void ShowCommandSearch()
        {
            using var paletteForm = new CommandPaletteForm(commands.Values.Where(c => c.IsEnabled));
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
                RenderViewMode.XRay,
                RenderViewMode.Studio
            ];

            int index = Array.IndexOf(modes, renderViewMode);
            int next = (index + 1) % modes.Length;
            SetRenderMode(modes[next]);
        }

        private void SetRenderMode(RenderViewMode mode, bool announce = true)
        {
            if (renderViewMode == mode && announce)
            {
                SetStatus($"Render mode: {GetRenderModeDisplayName(mode)}");
                return;
            }

            renderViewMode = mode;
            appSettings.ViewRenderMode = mode.ToString();
            UpdateHud();
            glControl.Invalidate();

            if (announce)
            {
                SetStatus($"Render mode: {GetRenderModeDisplayName(mode)}");
            }
        }

        private void ToggleOverlayLines()
        {
            showOverlayLines = !showOverlayLines;
            glControl.Invalidate();
            SetStatus(showOverlayLines ? "Overlays: on" : "Overlays: off");
        }

        private void SyncRenderModeFromSettings()
        {
            if (!Enum.TryParse(appSettings.ViewRenderMode, true, out RenderViewMode parsedMode))
            {
                parsedMode = RenderViewMode.XRay;
            }

            SetRenderMode(parsedMode, announce: false);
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
                RenderViewMode.Shaded => "Shaded",
                RenderViewMode.Flat => "Flat",
                RenderViewMode.Colorful => "Colorful",
                RenderViewMode.Wireframe => "Wireframe",
                RenderViewMode.XRay => "X-Ray",
                RenderViewMode.Studio => "Studio",
                _ => "Shaded"
            };
        }

        private bool HasSelectedPart() => projectTreeView.SelectedNode?.Tag is FileNode;
        private bool CanPreviewExportCurrentPart() =>
            !previewExportInProgress &&
            HasSelectedPart() &&
            hasValidPartData &&
            loadedPart?.SemanticCompleteness != SemanticCompleteness.Invalid &&
            currentDocumentStatus?.Badge is
                DocumentStatusBadge.Approximate or DocumentStatusBadge.Validated &&
            currentGeometryResult is
            {
                Fidelity: not GeometryFidelity.Unsupported and not GeometryFidelity.Failed,
                SolidMesh.Vertices.Count: > 0
            } &&
            (currentGeometryResult.SolidMesh.Triangles.Count > 0 ||
             currentGeometryResult.SolidMesh.Indices.Count > 0);

        private static Size GetCommandButtonSize(bool compact, float fontScale)
        {
            int width = compact
                ? Math.Max(80, (int)Math.Round(84 * fontScale))
                : Math.Max(94, (int)Math.Round(98 * fontScale));
            int height = compact
                ? Math.Max(50, (int)Math.Round(54 * fontScale))
                : Math.Max(66, (int)Math.Round(70 * fontScale));
            return new Size(width, height);
        }

        private Image? GetCommandImage(UiCommand command)
        {
            return BrandIconProvider.GetRibbonIcon(command.Id, palette);
        }
    }
}
