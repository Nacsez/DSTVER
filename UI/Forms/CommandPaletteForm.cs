using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    public sealed class CommandPaletteForm : Form
    {
        private readonly List<UiCommand> commands;
        private readonly AppSettings appSettings;
        private readonly AntdUI.Input searchBox;
        private readonly AntdUI.Table resultsList;
        private readonly Label hintLabel;
        private List<CommandDisplay> filteredCommands = new();

        public string? SelectedCommandId { get; private set; }

        public CommandPaletteForm(IEnumerable<UiCommand> availableCommands, AppSettings settings)
        {
            commands = availableCommands.OrderBy(command => command.Group).ThenBy(command => command.Text).ToList();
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

            var rootLayout = new TableLayoutPanel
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
            resultsList.Columns.Add(new AntdUI.Column(nameof(CommandDisplay.Group), "Group") { Width = "110" });
            resultsList.Columns.Add(new AntdUI.Column(nameof(CommandDisplay.CommandText), "Command") { Width = "auto" });
            resultsList.Columns.Add(new AntdUI.Column(nameof(CommandDisplay.Shortcut), "Shortcut") { Width = "130", Align = AntdUI.ColumnAlign.Right });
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
            Invalidate(true);
        }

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
                    command.Text.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    command.Group.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    command.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    GetShortcut(command).Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(command => new CommandDisplay(command))
                .ToList();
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

        private sealed class CommandDisplay
        {
            public CommandDisplay(UiCommand command) { Command = command; }
            public UiCommand Command { get; }
            public string Group => Command.Group;
            public string CommandText => Command.Text;
            public string Shortcut => GetShortcut(Command);
        }
    }
}
