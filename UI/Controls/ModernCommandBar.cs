using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Controls
{
    public sealed class ModernCommandBar : UserControl
    {
        internal const string DropDownCaret = "\u25BE";

        private readonly TableLayoutPanel rootLayout;
        private readonly FlowLayoutPanel commandFlow;
        private readonly FlowLayoutPanel utilityFlow;
        private readonly AntdUI.Button moreButton;
        private readonly ContextMenuStrip overflowMenu;
        private readonly ToolTip toolTip;
        private readonly Dictionary<string, AntdUI.Button> buttons = new(StringComparer.Ordinal);
        private readonly Dictionary<string, UiCommand> availableCommands = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ContextMenuStrip> dropDownMenus = new(StringComparer.Ordinal);
        private readonly List<UiCommand> renderedCommands = new();
        private Func<UiCommand, string>? tooltipProvider;
        private Action<string>? execute;
        private Func<string, bool>? toggleState;
        private ThemeContext? theme;
        private IconDisplayMode iconDisplayMode = IconDisplaySettings.DefaultMode;
        private bool updatingOverflow;
        private bool centeringContent;

        public ModernCommandBar()
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;
            Margin = Padding.Empty;

            rootLayout = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            commandFlow = CreateFlowPanel();
            utilityFlow = CreateFlowPanel();
            utilityFlow.AutoSize = true;

            overflowMenu = new ContextMenuStrip { ShowImageMargin = true };
            moreButton = new AntdUI.Button
            {
                Text = "More",
                Radius = 6,
                BorderWidth = 1F,
                Visible = false,
                AutoSizeMode = AntdUI.TAutoSize.None
            };
            moreButton.Click += (_, _) =>
            {
                if (overflowMenu.Items.Count > 0)
                {
                    overflowMenu.Show(moreButton, new Point(0, moreButton.Height));
                }
            };
            utilityFlow.Controls.Add(moreButton);

            toolTip = new ToolTip { AutoPopDelay = 10000, InitialDelay = 350, ReshowDelay = 100 };

            rootLayout.Controls.Add(commandFlow, 0, 0);
            rootLayout.Controls.Add(utilityFlow, 1, 0);
            Controls.Add(rootLayout);
            commandFlow.Resize += (_, _) => CenterRibbonContent();
            utilityFlow.Resize += (_, _) => CenterRibbonContent();
            Resize += (_, _) =>
            {
                CenterRibbonContent();
                UpdateOverflow();
            };
            HandleCreated += (_, _) => BeginInvoke(UpdateOverflow);
            Disposed += (_, _) => ClearDropDownMenus();
        }

        public void Render(
            IEnumerable<UiCommand> commands,
            Func<UiCommand, string> commandTooltipProvider,
            Action<string> executeCommand,
            Func<string, bool> checkedState,
            ThemeContext themeContext,
            IconDisplayMode commandIconDisplay)
        {
            UiCommand[] commandSnapshot = commands.ToArray();
            availableCommands.Clear();
            foreach (UiCommand command in commandSnapshot)
            {
                availableCommands[command.Id] = command;
            }

            renderedCommands.Clear();
            renderedCommands.AddRange(commandSnapshot.Where(command => command.ShowInCommandBar));
            tooltipProvider = commandTooltipProvider;
            execute = executeCommand;
            toggleState = checkedState;
            theme = themeContext;
            iconDisplayMode = commandIconDisplay;

            moreButton.Visible = false;
            overflowMenu.Items.Clear();
            SuspendLayout();
            commandFlow.SuspendLayout();
            utilityFlow.SuspendLayout();
            DisposeRenderedControls();
            commandFlow.Controls.Clear();
            buttons.Clear();
            ClearDropDownMenus();

            string? previousGroup = null;
            foreach (UiCommand command in renderedCommands)
            {
                if (IsUtilityCommand(command))
                {
                    continue;
                }

                if (previousGroup is not null && !string.Equals(previousGroup, command.Group, StringComparison.Ordinal))
                {
                    commandFlow.Controls.Add(CreateSeparator(themeContext.Palette));
                }

                commandFlow.Controls.Add(CreateButton(command, themeContext));
                previousGroup = command.Group;
            }

            foreach (UiCommand command in renderedCommands.Where(IsWorkspaceUtilityCommand))
            {
                utilityFlow.Controls.Add(CreateButton(command, themeContext));
            }
            foreach (UiCommand command in renderedCommands.Where(IsHelpCommand))
            {
                utilityFlow.Controls.Add(CreateButton(command, themeContext));
            }

            BuildDropDownMenus(themeContext);

            ApplyTheme(themeContext);
            commandFlow.ResumeLayout();
            utilityFlow.ResumeLayout();
            ResumeLayout();
            CenterRibbonContent();
            if (IsHandleCreated)
            {
                BeginInvoke(UpdateOverflow);
            }
        }

        public bool ShowDropDown(string commandId)
        {
            if (!buttons.TryGetValue(commandId, out AntdUI.Button? button) ||
                !button.Visible ||
                !button.Enabled ||
                !dropDownMenus.TryGetValue(commandId, out ContextMenuStrip? menu) ||
                menu.Items.Count == 0)
            {
                return false;
            }

            RefreshDropDownMenu(menu);
            menu.Show(button, new Point(0, button.Height));
            return true;
        }

        public void RefreshStates()
        {
            foreach (UiCommand command in renderedCommands)
            {
                if (!buttons.TryGetValue(command.Id, out AntdUI.Button? button))
                {
                    continue;
                }

                button.Enabled = command.IsEnabled;
                button.Toggle = toggleState?.Invoke(command.Id) == true;
                if (theme is not null)
                {
                    bool hasIcon = ApplyCommandIcon(button, command, theme);
                    StyleButton(button, command, theme, hasIcon);
                }
                if (tooltipProvider is not null)
                {
                    string tooltip = ResolveTooltip(command);
                    toolTip.SetToolTip(button, tooltip);
                    button.AccessibleDescription = tooltip;
                }
                button.Invalidate();
            }

            foreach (ToolStripItem item in overflowMenu.Items)
            {
                if (item.Tag is string commandId && renderedCommands.FirstOrDefault(command => command.Id == commandId) is UiCommand command)
                {
                    item.Enabled = command.IsEnabled;
                    item.ToolTipText = ResolveTooltip(command);
                    item.AccessibleName = command.AccessibleName ?? command.Text;
                    item.AccessibleDescription = item.ToolTipText;
                    if (item is ToolStripMenuItem menuItem)
                    {
                        menuItem.Checked = toggleState?.Invoke(commandId) == true;
                        if (theme is not null)
                        {
                            ApplyOverflowIcon(menuItem, command, theme);
                        }
                    }
                }
            }

            foreach (ContextMenuStrip menu in dropDownMenus.Values)
            {
                RefreshDropDownMenu(menu);
            }
        }

        public void ApplyTheme(ThemeContext themeContext)
        {
            theme = themeContext;
            ThemePalette palette = themeContext.Palette;
            BackColor = palette.Chrome;
            ForeColor = palette.TextPrimary;
            rootLayout.BackColor = palette.Chrome;
            commandFlow.BackColor = palette.Chrome;
            utilityFlow.BackColor = palette.Chrome;
            Padding = new Padding(themeContext.Compact ? 8 : 12, themeContext.Compact ? 5 : 7, 8, themeContext.Compact ? 5 : 7);

            foreach (KeyValuePair<string, AntdUI.Button> pair in buttons)
            {
                UiCommand? command = renderedCommands.FirstOrDefault(candidate => candidate.Id == pair.Key);
                if (command is not null)
                {
                    bool hasIcon = ApplyCommandIcon(pair.Value, command, themeContext);
                    StyleButton(pair.Value, command, themeContext, hasIcon);
                }
            }

            StyleButton(moreButton, new UiCommand
            {
                Id = "more",
                Text = "More",
                Group = "Utility",
                Presentation = CommandPresentation.Utility,
                Execute = () => { }
            }, themeContext, hasIcon: false);
            UiStyler.ApplyToolStripTheme(overflowMenu, palette, themeContext.Compact);
            overflowMenu.ShowImageMargin = iconDisplayMode != IconDisplayMode.None;
            foreach (ContextMenuStrip menu in dropDownMenus.Values)
            {
                menu.Font = Font;
                UiStyler.ApplyToolStripTheme(menu, palette, themeContext.Compact);
            }
            RefreshStates();
            CenterRibbonContent();
        }

        private AntdUI.Button CreateButton(UiCommand command, ThemeContext context)
        {
            var button = new AntdUI.Button
            {
                Tag = command.Id,
                // AntdUI's built-in ShowArrow glyph is painted beside the text after
                // the caption has been measured. At large fonts (and especially when
                // command artwork is disabled) that unreserved glyph can overlap the
                // final letters. Keep the dropdown affordance in the measured caption
                // instead: the small down-pointing triangle remains centered with the
                // label and participates in every responsive width calculation.
                Text = GetRibbonButtonText(command),
                IconPosition = AntdUI.TAlignMini.Top,
                // AntdUI's true mode centers the text alone and then places a top icon above it,
                // which biases the combined icon/text block toward the top edge. The false mode
                // centers the complete content block with equal top and bottom space.
                TextCenterHasIcon = false,
                Radius = 6,
                BorderWidth = 1F,
                WaveSize = 0,
                AutoEllipsis = false,
                AutoSizeMode = AntdUI.TAutoSize.None,
                Enabled = command.IsEnabled,
                Toggle = toggleState?.Invoke(command.Id) == true,
                Margin = new Padding(3, 0, 3, 0),
                ShowArrow = false,
                AccessibleName = command.AccessibleName ?? command.Text
            };
            button.Click += (_, _) => execute?.Invoke(command.Id);
            buttons[command.Id] = button;
            string tooltip = ResolveTooltip(command);
            toolTip.SetToolTip(button, tooltip);
            button.AccessibleDescription = tooltip;
            bool hasIcon = ApplyCommandIcon(button, command, context);
            StyleButton(button, command, context, hasIcon);
            return button;
        }

        internal static string GetRibbonButtonText(UiCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            return command.HasDropDown
                ? $"{command.Text} {DropDownCaret}"
                : command.Text;
        }

        private static Panel CreateSeparator(ThemePalette palette) => new()
        {
            BackColor = palette.Separator,
            Margin = new Padding(7, 0, 7, 0),
            Size = new Size(1, 42)
        };

        private static FlowLayoutPanel CreateFlowPanel() => new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoScroll = false
        };

        private bool ApplyCommandIcon(
            AntdUI.Button button,
            UiCommand command,
            ThemeContext context)
        {
            int textHeight = MeasureTextHeight(button.Font);
            bool isWorkspaceUtility = IsWorkspaceUtilityCommand(command);
            IconDisplayMode effectiveIconMode =
                isWorkspaceUtility && iconDisplayMode == IconDisplayMode.None
                    ? IconDisplayMode.Small
                    : iconDisplayMode;
            bool hasIcon = BrandIconProvider.ApplyCommandIcon(
                button,
                command.Id,
                context.Palette,
                effectiveIconMode,
                textHeight);
            if (isWorkspaceUtility)
            {
                // Pane visibility must remain visually directional even when normal command
                // artwork is disabled. These two utilities therefore keep their reviewed
                // Small-mode arrows while the command model retains L/R for search surfaces.
                button.Text = string.Empty;
            }
            button.IconPosition = AntdUI.TAlignMini.Top;
            button.TextCenterHasIcon = false;
            button.IconRatio = hasIcon && textHeight > 0
                ? (float)button.IconSize.Height / textHeight
                : 0.7f;
            button.IconGap = hasIcon && !string.IsNullOrEmpty(button.Text) ? 0.3f : 0f;
            return hasIcon;
        }

        private void ApplyOverflowIcon(
            ToolStripMenuItem item,
            UiCommand command,
            ThemeContext context)
        {
            item.Image = null;
            int pixelSize = IconDisplaySettings.CalculatePixelSize(
                iconDisplayMode,
                MeasureTextHeight(item.Font));
            if (pixelSize == 0)
            {
                return;
            }

            Image? icon = BrandIconProvider.GetCommandIcon(command.Id, context.Palette);
            if (icon is null)
            {
                return;
            }

            overflowMenu.ImageScalingSize = new Size(pixelSize, pixelSize);
            item.Image = icon;
        }

        private static int MeasureTextHeight(Font font) => TextRenderer.MeasureText(
            "Ag",
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        private void StyleButton(
            AntdUI.Button button,
            UiCommand command,
            ThemeContext context,
            bool hasIcon)
        {
            ThemePalette palette = context.Palette;
            bool primary = command.Presentation == CommandPresentation.Primary;
            int dpi = Math.Max(96, DeviceDpi);
            int Scale(int logicalPixels) => Math.Max(
                1,
                (int)Math.Ceiling(logicalPixels * dpi / 96d));
            Size measuredText = TextRenderer.MeasureText(
                button.Text,
                button.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int textHeight = MeasureTextHeight(button.Font);
            if (IsWorkspaceUtilityCommand(command))
            {
                int utilityIconHeight = hasIcon ? button.IconSize.Height : 0;
                bool hasVisibleUtilityCaption = !string.IsNullOrEmpty(button.Text);
                int utilityIconGap = hasIcon && hasVisibleUtilityCaption
                    ? Math.Max(3, (int)Math.Ceiling(textHeight * 0.2f))
                    : 0;
                int utilityTextHeight = hasVisibleUtilityCaption ? textHeight : 0;
                int contentHeight = utilityTextHeight + utilityIconHeight + utilityIconGap;
                int baseSide = Scale(context.Compact ? 38 : 44);
                int side = Math.Max(
                    baseSide,
                    Math.Max(
                        measuredText.Width + Scale(context.Compact ? 14 : 18),
                        contentHeight + Scale(context.Compact ? 12 : 16)));
                Size utilitySize = new(side, side);
                button.MinimumSize = Size.Empty;
                button.Size = utilitySize;
                button.MinimumSize = utilitySize;
                UiStyler.ApplyAntdButtonStateColors(
                    button,
                    palette.Card,
                    palette.TextPrimary,
                    palette.Hover,
                    palette.Pressed,
                    palette.SoftBorder,
                    palette.DisabledText);
                button.ToggleBack = palette.Selection;
                button.ToggleFore = UiStyler.EnsureTextContrast(
                    palette.TextPrimary,
                    palette.Selection);
                return;
            }

            int iconSlotPixels = IconDisplaySettings.CalculatePixelSize(iconDisplayMode, textHeight);
            int renderedIconWidth = hasIcon ? button.IconSize.Width : 0;
            int iconGap = iconSlotPixels > 0
                ? Math.Max(3, (int)Math.Ceiling(textHeight * 0.25f))
                : 0;
            int baseHeight = Scale(context.Compact ? 54 : 64);
            int height = Math.Max(
                baseHeight,
                textHeight + iconSlotPixels + iconGap + Scale(context.Compact ? 16 : 20));
            int baseWidth = Scale(
                primary ? (context.Compact ? 84 : 96) : (context.Compact ? 80 : 88));
            int width = Math.Max(
                baseWidth,
                Math.Max(measuredText.Width, renderedIconWidth) + Scale(32));
            Size targetSize = new(width, height);
            button.MinimumSize = Size.Empty;
            button.Size = targetSize;
            button.MinimumSize = targetSize;
            UiStyler.ApplyAntdButtonStateColors(
                button,
                primary ? palette.Card : palette.Chrome,
                palette.TextPrimary,
                palette.Hover,
                palette.Pressed,
                primary ? palette.SoftBorder : palette.Separator,
                palette.DisabledText);
            button.ToggleBack = palette.Selection;
            button.ToggleFore = UiStyler.EnsureTextContrast(
                palette.TextPrimary,
                palette.Selection);
        }

        private void CenterRibbonContent()
        {
            if (centeringContent) return;

            centeringContent = true;
            try
            {
                CenterFlowContent(commandFlow);
                CenterFlowContent(utilityFlow);
            }
            finally
            {
                centeringContent = false;
            }
        }

        private static void CenterFlowContent(FlowLayoutPanel flow)
        {
            int availableHeight = flow.ClientSize.Height - flow.Padding.Vertical;
            if (availableHeight <= 0) return;

            AntdUI.Button[] buttons = flow.Controls.OfType<AntdUI.Button>().ToArray();
            int tallestButton = buttons.Length == 0 ? 0 : buttons.Max(button => button.Height);
            foreach (AntdUI.Button button in buttons)
            {
                VerticalCenterInsets insets = UiLayoutMetrics.CalculateVerticalCenterInsets(
                    availableHeight,
                    button.Height);
                button.Margin = new Padding(
                    button.Margin.Left,
                    insets.Top,
                    button.Margin.Right,
                    insets.Bottom);
            }

            foreach (Panel separator in flow.Controls.OfType<Panel>())
            {
                int separatorHeight = Math.Max(20, tallestButton - 16);
                separator.Height = Math.Min(availableHeight, separatorHeight);
                VerticalCenterInsets insets = UiLayoutMetrics.CalculateVerticalCenterInsets(
                    availableHeight,
                    separator.Height);
                separator.Margin = new Padding(
                    separator.Margin.Left,
                    insets.Top,
                    separator.Margin.Right,
                    insets.Bottom);
            }
        }

        private void UpdateOverflow()
        {
            if (updatingOverflow || !IsHandleCreated || Width <= 0)
            {
                return;
            }

            updatingOverflow = true;
            try
            {
                foreach (AntdUI.Button button in buttons.Values)
                {
                    button.Visible = true;
                }
                foreach (Panel separator in commandFlow.Controls.OfType<Panel>()) separator.Visible = true;

                moreButton.Visible = false;
                overflowMenu.Items.Clear();
                PerformLayout();

                int available = Math.Max(0, ClientSize.Width - utilityFlow.PreferredSize.Width - Padding.Horizontal - 8);
                int occupied = commandFlow.Controls.Cast<Control>()
                    .Where(control => control.Visible)
                    .Sum(control => control.Width + control.Margin.Horizontal);

                Dictionary<string, int> widths = buttons.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.Width + pair.Value.Margin.Horizontal,
                    StringComparer.Ordinal);
                IReadOnlyList<string> overflowedIds = CommandOverflowPlanner.GetOverflowedCommandIds(
                    renderedCommands.Where(command => !IsUtilityCommand(command)),
                    widths,
                    occupied,
                    available,
                    moreButton.Width + moreButton.Margin.Horizontal + 6);

                foreach (string commandId in overflowedIds)
                {
                    UiCommand command = renderedCommands.First(candidate => candidate.Id == commandId);
                    AntdUI.Button button = buttons[commandId];
                    button.Visible = false;
                    AddOverflowItem(command);
                }

                UpdateSeparatorVisibility();
                moreButton.Visible = overflowMenu.Items.Count > 0;
                RefreshStates();
                CenterRibbonContent();
            }
            finally
            {
                updatingOverflow = false;
            }
        }

        private void AddOverflowItem(UiCommand command)
        {
            var item = new ToolStripMenuItem(command.Text)
            {
                Tag = command.Id,
                Enabled = command.IsEnabled,
                Checked = toggleState?.Invoke(command.Id) == true,
                ToolTipText = ResolveTooltip(command),
                AccessibleName = command.AccessibleName ?? command.Text,
                AccessibleDescription = ResolveTooltip(command)
            };
            if (theme is not null)
            {
                ApplyOverflowIcon(item, command, theme);
            }
            item.Click += (_, _) => execute?.Invoke(command.Id);
            overflowMenu.Items.Add(item);
        }

        private void BuildDropDownMenus(ThemeContext themeContext)
        {
            foreach (UiCommand parentCommand in renderedCommands.Where(command => command.HasDropDown))
            {
                var menu = new ContextMenuStrip
                {
                    ShowImageMargin = false,
                    Font = Font,
                    AccessibleName = parentCommand.AccessibleName ?? parentCommand.Text
                };
                foreach (string childCommandId in parentCommand.DropDownCommandIds)
                {
                    if (!availableCommands.TryGetValue(childCommandId, out UiCommand? childCommand))
                    {
                        menu.Dispose();
                        throw new InvalidOperationException(
                            $"Dropdown command '{parentCommand.Id}' references unknown command '{childCommandId}'.");
                    }

                    string tooltip = ResolveTooltip(childCommand);
                    var item = new ToolStripMenuItem(childCommand.Text)
                    {
                        Tag = childCommand.Id,
                        Enabled = childCommand.IsEnabled,
                        ToolTipText = tooltip,
                        AccessibleName = childCommand.AccessibleName ?? childCommand.Text,
                        AccessibleDescription = tooltip
                    };
                    if (childCommand.Shortcut != Keys.None)
                    {
                        item.ShortcutKeyDisplayString =
                            new KeysConverter().ConvertToString(childCommand.Shortcut) ?? string.Empty;
                    }
                    item.Click += (_, _) => execute?.Invoke(childCommandId);
                    menu.Items.Add(item);
                }

                UiStyler.ApplyToolStripTheme(
                    menu,
                    themeContext.Palette,
                    themeContext.Compact);
                dropDownMenus[parentCommand.Id] = menu;
            }
        }

        private void RefreshDropDownMenu(ContextMenuStrip menu)
        {
            foreach (ToolStripItem item in menu.Items)
            {
                if (item.Tag is not string commandId ||
                    !availableCommands.TryGetValue(commandId, out UiCommand? command))
                {
                    continue;
                }

                item.Enabled = command.IsEnabled;
                string tooltip = ResolveTooltip(command);
                item.ToolTipText = tooltip;
                item.AccessibleName = command.AccessibleName ?? command.Text;
                item.AccessibleDescription = tooltip;
                if (item is ToolStripMenuItem menuItem)
                {
                    menuItem.Checked = toggleState?.Invoke(commandId) == true;
                }
            }
        }

        private void ClearDropDownMenus()
        {
            foreach (ContextMenuStrip menu in dropDownMenus.Values)
            {
                menu.Dispose();
            }
            dropDownMenus.Clear();
        }

        private void DisposeRenderedControls()
        {
            Control[] removedControls = commandFlow.Controls
                .Cast<Control>()
                .Concat(utilityFlow.Controls
                    .Cast<Control>()
                    .Where(control => !ReferenceEquals(control, moreButton)))
                .ToArray();

            foreach (Control control in removedControls)
            {
                toolTip.SetToolTip(control, string.Empty);
                control.Dispose();
            }
        }

        private string ResolveTooltip(UiCommand command)
        {
            string provided = tooltipProvider?.Invoke(command) ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(command.Description) &&
                (string.IsNullOrWhiteSpace(provided) ||
                 string.Equals(provided, command.Text, StringComparison.Ordinal)))
            {
                return command.Description;
            }

            return string.IsNullOrWhiteSpace(provided)
                ? command.Description ?? command.Text
                : provided;
        }

        private static bool IsUtilityCommand(UiCommand command) =>
            IsWorkspaceUtilityCommand(command) || IsHelpCommand(command);

        private static bool IsWorkspaceUtilityCommand(UiCommand command) =>
            string.Equals(command.Group, "WorkspaceUtility", StringComparison.Ordinal);

        private static bool IsHelpCommand(UiCommand command) =>
            string.Equals(command.Group, "Help", StringComparison.Ordinal);

        private void UpdateSeparatorVisibility()
        {
            Control[] controls = commandFlow.Controls.Cast<Control>().ToArray();
            for (int index = 0; index < controls.Length; index++)
            {
                if (controls[index] is not Panel separator) continue;

                bool hasVisibleBefore = false;
                for (int previous = index - 1; previous >= 0 && controls[previous] is not Panel; previous--)
                {
                    hasVisibleBefore |= controls[previous].Visible;
                }

                bool hasVisibleAfter = false;
                for (int next = index + 1; next < controls.Length && controls[next] is not Panel; next++)
                {
                    hasVisibleAfter |= controls[next].Visible;
                }

                separator.Visible = hasVisibleBefore && hasVisibleAfter;
            }
        }
    }
}
