using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    public sealed class CommandPaletteForm : Form
    {
        private readonly List<UiCommand> commands;
        private readonly AppSettings appSettings;
        private readonly TableLayoutPanel rootLayout;
        private readonly AntdUI.Input searchBox;
        private readonly AntdUI.Table resultsList;
        private readonly Label hintLabel;
        private readonly AntdUI.Column groupColumn;
        private readonly AntdUI.Column commandColumn;
        private readonly AntdUI.Column shortcutColumn;
        private List<CommandDisplay> filteredCommands = new();

        public string? SelectedCommandId { get; private set; }

        public CommandPaletteForm(IEnumerable<UiCommand> availableCommands, AppSettings settings)
        {
            commands = availableCommands
                .OrderBy(GetDisplayGroup, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(GetDisplayText, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            appSettings = settings;
            Text = "Command Search";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 440);
            MinimumSize = new Size(500, 320);

            rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            searchBox = new AntdUI.Input
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 10),
                PlaceholderText = "Type a command, group, or shortcut…",
                AllowClear = true,
                Radius = 7
            };
            searchBox.TextChanged += (_, _) => RefreshResults();
            searchBox.KeyDown += SearchBox_KeyDown;

            resultsList = new AntdUI.Table
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                FixedHeader = false,
                VisibleHeader = false,
                EnableFocusNavigation = true,
                FocusNavigationAutoSelectRow = true,
                EmptyText = "No matching commands"
            };
            groupColumn = new AntdUI.Column(nameof(CommandDisplay.Group), "Group") { Width = "110" };
            commandColumn = new AntdUI.Column(nameof(CommandDisplay.CommandText), "Command")
            {
                Width = "auto"
            };
            shortcutColumn = new AntdUI.Column(nameof(CommandDisplay.Shortcut), "Shortcut")
            {
                Width = "130",
                Align = AntdUI.ColumnAlign.Right
            };
            resultsList.Columns.Add(groupColumn);
            resultsList.Columns.Add(commandColumn);
            resultsList.Columns.Add(shortcutColumn);
            resultsList.DoubleClick += (_, _) => AcceptSelection();
            resultsList.KeyDown += ResultsList_KeyDown;

            hintLabel = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Text = "↑↓  navigate    Enter  run    Esc  close",
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 9, 0, 0)
            };
            rootLayout.Controls.Add(searchBox, 0, 0);
            rootLayout.Controls.Add(resultsList, 0, 1);
            rootLayout.Controls.Add(hintLabel, 0, 2);
            Controls.Add(rootLayout);

            ApplyTheme();
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyTheme);
            RefreshResults();
            Resize += (_, _) => UpdateResponsiveMetrics(ThemeManager.GetContext(appSettings));
            DpiChanged += (_, _) => ApplyTheme();
        }

        private void ApplyTheme()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            ThemePalette palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            FontManager.ApplyGlobalFont(this, theme.CreateFont());
            UiStyler.ApplyTheme(this, palette, theme.Compact);
            searchBox.BackColor = palette.InputSurface;
            searchBox.ForeColor = palette.TextPrimary;
            searchBox.BorderColor = palette.Border;
            searchBox.BorderHover = palette.Hover;
            searchBox.BorderActive = palette.Focus;
            resultsList.BackColor = palette.Card;
            resultsList.ForeColor = palette.TextPrimary;
            resultsList.RowHoverBg = palette.Hover;
            resultsList.RowSelectedBg = palette.Selection;
            resultsList.RowSelectedFore = palette.TextPrimary;
            resultsList.CellFocusedBg = palette.Selection;
            resultsList.CellFocusedBorder = palette.Focus;
            resultsList.RowHeight = Math.Max(
                theme.Compact ? palette.CompactRowHeight + 6 : palette.RowHeight + 10,
                TextRenderer.MeasureText("Ag", Font).Height + (theme.Compact ? 8 : 12));
            hintLabel.ForeColor = palette.TextMuted;
            UpdateResponsiveMetrics(theme);
            Invalidate(true);
        }

        private void UpdateResponsiveMetrics(ThemeContext theme)
        {
            int padding = ScaleLogical(theme.Compact ? 10 : 12);
            rootLayout.Padding = new Padding(padding);
            int textHeight = TextRenderer.MeasureText(
                "Ag",
                searchBox.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int controlHeight = UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                ScaleLogical(theme.Compact ? 5 : 7),
                ScaleLogical(theme.Compact ? 36 : 40));
            searchBox.Margin = new Padding(
                0,
                0,
                0,
                ScaleLogical(theme.Compact ? 6 : 10));
            int searchRowHeight = CalculateSearchRowHeight(controlHeight, searchBox.Margin.Vertical);
            rootLayout.RowStyles[0].SizeType = SizeType.Absolute;
            rootLayout.RowStyles[0].Height = searchRowHeight;
            searchBox.MinimumSize = new Size(ScaleLogical(80), controlHeight);

            int groupTextWidth = commands.Count == 0
                ? 0
                : commands.Max(command => MeasureSingleLine(GetDisplayGroup(command), resultsList.Font).Width);
            int shortcutTextWidth = commands
                .Select(GetShortcut)
                .Append("Ctrl+Shift+O")
                .Max(shortcut => MeasureSingleLine(shortcut, resultsList.Font).Width);
            int commandTextWidth = commands.Count == 0
                ? 0
                : commands.Max(command => MeasureSingleLine(GetDisplayText(command), resultsList.Font).Width);
            int groupWidth = CalculateCommandColumnWidth(
                groupTextWidth,
                ScaleLogical(24),
                ScaleLogical(110));
            int commandWidth = CalculateCommandColumnWidth(
                commandTextWidth,
                ScaleLogical(28),
                ScaleLogical(180));
            int shortcutWidth = CalculateCommandColumnWidth(
                shortcutTextWidth,
                ScaleLogical(28),
                ScaleLogical(130));
            groupColumn.Width = groupWidth.ToString(System.Globalization.CultureInfo.InvariantCulture);
            commandColumn.Width = commandWidth.ToString(System.Globalization.CultureInfo.InvariantCulture);
            shortcutColumn.Width = shortcutWidth.ToString(System.Globalization.CultureInfo.InvariantCulture);

            int requiredClientWidth = groupWidth + commandWidth + shortcutWidth +
                                      rootLayout.Padding.Horizontal + ScaleLogical(36);
            Rectangle workArea = Screen.FromControl(this).WorkingArea;
            int nonClientWidth = Math.Max(ScaleLogical(16), Width - ClientSize.Width);
            int maximumWindowWidth = Math.Max(
                ScaleLogical(500),
                workArea.Width - ScaleLogical(24));
            MinimumSize = new Size(
                Math.Min(maximumWindowWidth, requiredClientWidth + nonClientWidth),
                ScaleLogical(320));

            int hintWidth = Math.Max(
                ScaleLogical(180),
                ClientSize.Width - rootLayout.Padding.Horizontal);
            hintLabel.MaximumSize = new Size(hintWidth, 0);
            hintLabel.Padding = new Padding(0, ScaleLogical(theme.Compact ? 6 : 9), 0, 0);
            rootLayout.PerformLayout();
        }

        internal static int CalculateSearchRowHeight(int controlHeight, int marginVertical) =>
            Math.Max(1, controlHeight) + Math.Max(0, marginVertical);

        internal static int CalculateCommandColumnWidth(
            int measuredTextWidth,
            int horizontalPadding,
            int minimumWidth) =>
            UiLayoutMetrics.CalculateTextControlWidth(
                measuredTextWidth,
                horizontalPadding,
                chromeWidth: 0,
                minimumWidth);

        private int ScaleLogical(int logicalPixels) =>
            Math.Max(
                1,
                (int)Math.Ceiling(
                    Math.Max(0, logicalPixels) * Math.Max(96, DeviceDpi) / 96d));

        private static Size MeasureSingleLine(string text, Font font) =>
            TextRenderer.MeasureText(
                text,
                font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            searchBox.Focus();
        }

        private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down && filteredCommands.Count > 0)
                resultsList.SelectedIndex = Math.Min(Math.Max(1, resultsList.SelectedIndex + 1), filteredCommands.Count);
            else if (e.KeyCode == Keys.Up && filteredCommands.Count > 0)
                resultsList.SelectedIndex = Math.Max(resultsList.SelectedIndex - 1, 1);
            else if (e.KeyCode == Keys.Enter) AcceptSelection();
            else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void ResultsList_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) AcceptSelection();
            else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void RefreshResults()
        {
            string query = searchBox.Text.Trim();
            filteredCommands = commands
                .Where(command => string.IsNullOrEmpty(query) ||
                    GetDisplayText(command).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    command.Text.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    GetDisplayGroup(command).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    command.Group.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    command.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (command.Description?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    GetShortcut(command).Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(command => new CommandDisplay(command))
                .ToList();
            hintLabel.Text = filteredCommands.Count == 0 ? "No matching commands. Try a shorter search." : "↑↓  navigate    Enter  run    Esc  close";
            resultsList.DataSource = filteredCommands;
            resultsList.SelectedIndex = filteredCommands.Count > 0 ? 1 : -1;
        }

        private void AcceptSelection()
        {
            int rowIndex = resultsList.SelectedIndex - 1;
            if (rowIndex < 0 || rowIndex >= filteredCommands.Count) return;
            SelectedCommandId = filteredCommands[rowIndex].Command.Id;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static string GetShortcut(UiCommand command) => command.Shortcut == Keys.None
            ? string.Empty
            : new KeysConverter().ConvertToString(command.Shortcut) ?? string.Empty;

        internal static string GetDisplayText(UiCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            return string.IsNullOrWhiteSpace(command.AccessibleName)
                ? command.Text
                : command.AccessibleName;
        }

        internal static string GetDisplayGroup(UiCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            return string.Equals(command.Group, "WorkspaceUtility", StringComparison.Ordinal)
                ? "Workspace"
                : command.Group;
        }

        private sealed class CommandDisplay
        {
            public CommandDisplay(UiCommand command) { Command = command; }
            public UiCommand Command { get; }
            public string Group => GetDisplayGroup(Command);
            public string CommandText => GetDisplayText(Command);
            public string Shortcut => GetShortcut(Command);
        }
    }
}
