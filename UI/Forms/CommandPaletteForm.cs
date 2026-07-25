using DSTVER.Infrastructure.Branding;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    public sealed class CommandPaletteForm : Form
    {
        private readonly List<UiCommand> commands;
        private readonly TextBox searchBox;
        private readonly ListBox resultsList;
        private readonly Label hintLabel;

        public string? SelectedCommandId { get; private set; }

        public CommandPaletteForm(IEnumerable<UiCommand> availableCommands)
        {
            commands = availableCommands.OrderBy(c => c.Group).ThenBy(c => c.Text).ToList();

            Text = "Command Search";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 420);
            MinimumSize = new Size(500, 320);

            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8)
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            searchBox = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = "Type a command or group..."
            };
            searchBox.TextChanged += (_, _) => RefreshResults();
            searchBox.KeyDown += SearchBox_KeyDown;

            resultsList = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false
            };
            resultsList.DoubleClick += (_, _) => AcceptSelection();
            resultsList.KeyDown += ResultsList_KeyDown;

            hintLabel = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            rootLayout.Controls.Add(searchBox, 0, 0);
            rootLayout.Controls.Add(resultsList, 0, 1);
            rootLayout.Controls.Add(hintLabel, 0, 2);
            Controls.Add(rootLayout);

            RefreshResults();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            searchBox.Focus();
        }

        private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down)
            {
                if (resultsList.Items.Count > 0)
                {
                    resultsList.SelectedIndex = Math.Min(resultsList.SelectedIndex + 1, resultsList.Items.Count - 1);
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                if (resultsList.Items.Count > 0)
                {
                    resultsList.SelectedIndex = Math.Max(resultsList.SelectedIndex - 1, 0);
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                AcceptSelection();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.SuppressKeyPress = true;
            }
        }

        private void ResultsList_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                AcceptSelection();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.SuppressKeyPress = true;
            }
        }

        private void RefreshResults()
        {
            string query = searchBox.Text.Trim();

            var filtered = commands
                .Where(c =>
                    string.IsNullOrEmpty(query) ||
                    c.Text.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    c.Group.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    c.Id.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

            resultsList.BeginUpdate();
            resultsList.Items.Clear();

            foreach (var command in filtered)
            {
                resultsList.Items.Add(new CommandDisplay(command));
            }

            resultsList.EndUpdate();

            if (resultsList.Items.Count > 0)
            {
                resultsList.SelectedIndex = 0;
            }

            hintLabel.Text = "Enter: run  |  Esc: close";
        }

        private void AcceptSelection()
        {
            if (resultsList.SelectedItem is not CommandDisplay display)
            {
                return;
            }

            SelectedCommandId = display.Command.Id;
            DialogResult = DialogResult.OK;
            Close();
        }

        private sealed class CommandDisplay
        {
            public UiCommand Command { get; }

            public CommandDisplay(UiCommand command)
            {
                Command = command;
            }

            public override string ToString()
            {
                string shortcut = Command.Shortcut == Keys.None ? string.Empty : $" [{new KeysConverter().ConvertToString(Command.Shortcut)}]";
                return $"{Command.Group}: {Command.Text}{shortcut}";
            }
        }
    }
}
