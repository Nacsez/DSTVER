using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Controls
{
    public sealed class ModernCommandBar : UserControl
    {
        private readonly TableLayoutPanel rootLayout;
        private readonly FlowLayoutPanel commandFlow;
        private readonly FlowLayoutPanel utilityFlow;
        private readonly AntdUI.Button moreButton;
        private readonly ContextMenuStrip overflowMenu;
        private readonly ToolTip toolTip;
        private readonly Dictionary<string, AntdUI.Button> buttons = new(StringComparer.Ordinal);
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
                AutoSizeMode = AntdUI.TAutoSize.Auto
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
        }

        public void Render(
            IEnumerable<UiCommand> commands,
            Func<UiCommand, string> commandTooltipProvider,
            Action<string> executeCommand,
            Func<string, bool> checkedState,
            ThemeContext themeContext,
            IconDisplayMode commandIconDisplay)
        {
            renderedCommands.Clear();
            renderedCommands.AddRange(commands.Where(command => command.ShowInCommandBar));
            tooltipProvider = commandTooltipProvider;
            execute = executeCommand;
            toggleState = checkedState;
            theme = themeContext;
            iconDisplayMode = commandIconDisplay;

            SuspendLayout();
            commandFlow.SuspendLayout();
            utilityFlow.SuspendLayout();
            commandFlow.Controls.Clear();
            while (utilityFlow.Controls.Count > 1)
            {
                utilityFlow.Controls.RemoveAt(0);
            }
            buttons.Clear();

            string? previousGroup = null;
            foreach (UiCommand command in renderedCommands)
            {
                if (command.Group == "Help")
                {
                    AntdUI.Button helpButton = CreateButton(command, themeContext);
                    utilityFlow.Controls.Add(helpButton);
                    utilityFlow.Controls.SetChildIndex(helpButton, 0);
                    continue;
                }

                if (previousGroup is not null && !string.Equals(previousGroup, command.Group, StringComparison.Ordinal))
                {
                    commandFlow.Controls.Add(CreateSeparator(themeContext.Palette));
                }

                commandFlow.Controls.Add(CreateButton(command, themeContext));
                previousGroup = command.Group;
            }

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
                    toolTip.SetToolTip(button, tooltipProvider(command));
                }
                button.Invalidate();
            }

            foreach (ToolStripItem item in overflowMenu.Items)
            {
                if (item.Tag is string commandId && renderedCommands.FirstOrDefault(command => command.Id == commandId) is UiCommand command)
                {
                    item.Enabled = command.IsEnabled;
                    item.ToolTipText = tooltipProvider?.Invoke(command) ?? command.Text;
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
            RefreshStates();
            CenterRibbonContent();
        }

        private AntdUI.Button CreateButton(UiCommand command, ThemeContext context)
        {
            var button = new AntdUI.Button
            {
                Tag = command.Id,
                Text = command.Text,
                IconPosition = AntdUI.TAlignMini.Top,
                // AntdUI's true mode centers the text alone and then places a top icon above it,
                // which biases the combined icon/text block toward the top edge. The false mode
                // centers the complete content block with equal top and bottom space.
                TextCenterHasIcon = false,
                Radius = 6,
                BorderWidth = 1F,
                WaveSize = 0,
                AutoEllipsis = false,
                Enabled = command.IsEnabled,
                Toggle = toggleState?.Invoke(command.Id) == true,
                Margin = new Padding(3, 0, 3, 0)
            };
            button.Click += (_, _) => execute?.Invoke(command.Id);
            buttons[command.Id] = button;
            toolTip.SetToolTip(button, tooltipProvider?.Invoke(command) ?? command.Text);
            bool hasIcon = ApplyCommandIcon(button, command, context);
            StyleButton(button, command, context, hasIcon);
            return button;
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
            bool hasIcon = BrandIconProvider.ApplyCommandIcon(
                button,
                command.Id,
                context.Palette,
                iconDisplayMode,
                textHeight);
            button.IconPosition = AntdUI.TAlignMini.Top;
            button.TextCenterHasIcon = false;
            button.IconRatio = hasIcon && textHeight > 0
                ? (float)button.IconSize.Height / textHeight
                : 0.7f;
            button.IconGap = hasIcon ? 0.3f : 0f;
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
            Size measuredText = TextRenderer.MeasureText(
                command.Text,
                button.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int textHeight = MeasureTextHeight(button.Font);
            int iconSlotPixels = IconDisplaySettings.CalculatePixelSize(iconDisplayMode, textHeight);
            int renderedIconWidth = hasIcon ? button.IconSize.Width : 0;
            int iconGap = iconSlotPixels > 0
                ? Math.Max(3, (int)Math.Ceiling(textHeight * 0.25f))
                : 0;
            int baseHeight = context.Compact ? 54 : 64;
            int height = Math.Max(
                baseHeight,
                textHeight + iconSlotPixels + iconGap + (context.Compact ? 16 : 20));
            int baseWidth = primary ? (context.Compact ? 84 : 96) : (context.Compact ? 80 : 88);
            int width = Math.Max(baseWidth, Math.Max(measuredText.Width, renderedIconWidth) + 32);
            Size targetSize = new(width, height);
            button.MinimumSize = Size.Empty;
            button.Size = targetSize;
            button.MinimumSize = targetSize;
            button.BackColor = primary ? palette.Card : palette.Chrome;
            button.BackHover = palette.Hover;
            button.BackActive = palette.Pressed;
            button.ForeColor = button.Enabled ? palette.TextPrimary : palette.DisabledText;
            button.ForeHover = palette.TextPrimary;
            button.ForeActive = palette.TextPrimary;
            button.DefaultBorderColor = primary ? palette.SoftBorder : palette.Separator;
            button.ToggleBack = palette.Selection;
            button.ToggleFore = palette.TextPrimary;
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
                    renderedCommands,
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
                ToolTipText = tooltipProvider?.Invoke(command) ?? command.Text
            };
            if (theme is not null)
            {
                ApplyOverflowIcon(item, command, theme);
            }
            item.Click += (_, _) => execute?.Invoke(command.Id);
            overflowMenu.Items.Add(item);
        }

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
