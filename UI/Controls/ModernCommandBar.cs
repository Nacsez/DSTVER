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
        private string buttonIconMode = "Simplified";
        private bool updatingOverflow;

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
            Resize += (_, _) => UpdateOverflow();
            HandleCreated += (_, _) => BeginInvoke(UpdateOverflow);
        }

        public void Render(
            IEnumerable<UiCommand> commands,
            Func<UiCommand, string> commandTooltipProvider,
            Action<string> executeCommand,
            Func<string, bool> checkedState,
            ThemeContext themeContext,
            string iconMode = "Simplified")
        {
            renderedCommands.Clear();
            renderedCommands.AddRange(commands.Where(command => command.ShowInCommandBar));
            tooltipProvider = commandTooltipProvider;
            execute = executeCommand;
            toggleState = checkedState;
            theme = themeContext;
            buttonIconMode = iconMode;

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
                    StyleButton(button, command, theme);
                    ApplyCommandIcon(
                        button,
                        command.Id,
                        command.IsEnabled ? theme.Palette.TextPrimary : theme.Palette.DisabledText,
                        theme.Palette);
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
                    if (item is ToolStripMenuItem menuItem)
                    {
                        menuItem.Checked = toggleState?.Invoke(commandId) == true;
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
                    StyleButton(pair.Value, command, themeContext);
                    ApplyCommandIcon(
                        pair.Value,
                        command.Id,
                        themeContext.Palette.TextPrimary,
                        themeContext.Palette);
                }
            }

            StyleButton(moreButton, new UiCommand
            {
                Id = "more",
                Text = "More",
                Group = "Utility",
                Presentation = CommandPresentation.Utility,
                Execute = () => { }
            }, themeContext);
            UiStyler.ApplyToolStripTheme(overflowMenu, palette, themeContext.Compact);
            RefreshStates();
        }

        private AntdUI.Button CreateButton(UiCommand command, ThemeContext context)
        {
            var button = new AntdUI.Button
            {
                Tag = command.Id,
                Text = command.Text,
                IconPosition = AntdUI.TAlignMini.Top,
                TextCenterHasIcon = true,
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
            ApplyCommandIcon(button, command.Id, context.Palette.TextPrimary, context.Palette);
            StyleButton(button, command, context);
            return button;
        }

        private void ApplyCommandIcon(
            AntdUI.Button button,
            string commandId,
            Color simplifiedColor,
            ThemePalette palette)
        {
            bool full = string.Equals(
                buttonIconMode,
                "Full",
                StringComparison.OrdinalIgnoreCase);
            Image? fullIcon = full
                ? BrandIconProvider.GetRibbonIcon(commandId, palette)
                : null;
            button.Icon = fullIcon;
            button.IconSvg = full && fullIcon is not null
                ? null
                : FluentIconCatalog.Get(commandId, simplifiedColor);
        }

        private static Panel CreateSeparator(ThemePalette palette) => new()
        {
            BackColor = palette.Separator,
            Margin = new Padding(7, 9, 7, 9),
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

        private static void StyleButton(AntdUI.Button button, UiCommand command, ThemeContext context)
        {
            ThemePalette palette = context.Palette;
            bool primary = command.Presentation == CommandPresentation.Primary;
            Size measuredText = TextRenderer.MeasureText(
                command.Text,
                button.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int baseHeight = context.Compact ? 54 : 64;
            int height = Math.Max(baseHeight, measuredText.Height + 32);
            int baseWidth = primary ? (context.Compact ? 84 : 96) : (context.Compact ? 80 : 88);
            int width = Math.Max(baseWidth, measuredText.Width + 32);
            int iconSize = context.Compact ? 22 : 28;
            button.IconSize = new Size(iconSize, iconSize);
            Size targetSize = new(width, height);
            // Lower the previous minimum before assigning Size so switching back
            // from a larger font can actually shrink the ribbon button again.
            button.MinimumSize = targetSize;
            button.Size = targetSize;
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
                ToolTipText = tooltipProvider?.Invoke(command) ?? command.Text,
                Image = string.Equals(buttonIconMode, "Full", StringComparison.OrdinalIgnoreCase) && theme is not null
                    ? BrandIconProvider.GetRibbonIcon(command.Id, theme.Palette)
                    : null
            };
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
