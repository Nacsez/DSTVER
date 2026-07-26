using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Controls
{
    public partial class DSTVFileReader : UserControl
    {
        private readonly List<(int Number, string Text)> allLines = new();
        private bool showLineNumbers = true;

        public event EventHandler<int>? LineSelected;

        public DSTVFileReader()
        {
            InitializeComponent();
            linesListView.Resize += (_, _) => UpdateColumnWidths();
            FontChanged += (_, _) => UpdateResponsiveMetrics();
            UpdateResponsiveMetrics();
        }

        public void SetLines(IEnumerable<string> lines)
        {
            allLines.Clear();
            int index = 1;
            foreach (string line in lines)
            {
                allLines.Add((index++, line));
            }

            ApplyFilter();
        }

        public void Clear()
        {
            allLines.Clear();
            linesListView.Items.Clear();
            lineDetailTextBox.Clear();
            lineCountLabel.Text = "0 lines";
        }

        public void SetLineNumbersVisible(bool enabled)
        {
            showLineNumbers = enabled;
            UpdateColumnWidths();
            ApplyFilter();
        }

        public string? SelectedLineText
        {
            get
            {
                if (linesListView.SelectedItems.Count == 0)
                {
                    return null;
                }

                return linesListView.SelectedItems[0].SubItems.Count > 1
                    ? linesListView.SelectedItems[0].SubItems[1].Text
                    : null;
            }
        }

        public void ApplyTheme(ThemePalette palette, bool compact)
        {
            UiStyler.ApplyTheme(this, palette, compact);
            BackColor = palette.Surface;
            UiStyler.ApplySectionChrome(searchPanel, palette, compact);
            searchPanel.Margin = new Padding(8, 8, 8, 0);
            lineSearchLabel.ForeColor = palette.TextMuted;
            lineCountLabel.ForeColor = palette.TextMuted;
            detailHeaderLabel.ForeColor = palette.TextMuted;
            lineSearchTextBox.BackColor = palette.InputSurface;
            lineDetailTextBox.BackColor = palette.Card;
            linesListView.BackColor = palette.Card;
            linesListView.ForeColor = palette.TextPrimary;
            linesListView.BorderStyle = BorderStyle.None;
            linesListView.GridLines = false;
            linesListView.OwnerDraw = false;
            UpdateResponsiveMetrics();
        }

        private void lineSearchTextBox_TextChanged(object sender, EventArgs e)
        {
            ApplyFilter();
        }

        private void linesListView_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (linesListView.SelectedItems.Count == 0)
            {
                lineDetailTextBox.Clear();
                return;
            }

            ListViewItem item = linesListView.SelectedItems[0];
            int lineNumber = (int)item.Tag!;
            string lineText = item.SubItems.Count > 1 ? item.SubItems[1].Text : string.Empty;

            lineDetailTextBox.Text =
                $"Line: {lineNumber}{Environment.NewLine}" +
                $"Length: {lineText.Length}{Environment.NewLine}" +
                $"Tokens: {lineText.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length}{Environment.NewLine}" +
                $"Content:{Environment.NewLine}{lineText}";

            LineSelected?.Invoke(this, lineNumber);
        }

        private void ApplyFilter()
        {
            string query = lineSearchTextBox.Text.Trim();

            IEnumerable<(int Number, string Text)> filtered = allLines;
            if (!string.IsNullOrWhiteSpace(query))
            {
                filtered = filtered.Where(l => l.Text.Contains(query, StringComparison.OrdinalIgnoreCase));
            }

            var filteredList = filtered.ToList();

            linesListView.BeginUpdate();
            linesListView.Items.Clear();

            foreach (var line in filteredList)
            {
                string lineNumberText = showLineNumbers ? line.Number.ToString() : string.Empty;
                var item = new ListViewItem(lineNumberText)
                {
                    Tag = line.Number
                };
                item.SubItems.Add(line.Text);
                linesListView.Items.Add(item);
            }

            linesListView.EndUpdate();
            lineCountLabel.Text = $"{filteredList.Count} lines";
            UpdateColumnWidths();

            if (filteredList.Count == 0)
            {
                lineDetailTextBox.Text = string.Empty;
            }
        }

        private void UpdateResponsiveMetrics()
        {
            int textHeight = TextRenderer.MeasureText(
                "Ag",
                Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            layoutRoot.RowStyles[3].SizeType = SizeType.Absolute;
            layoutRoot.RowStyles[3].Height = Math.Max(
                120,
                UiLayoutMetrics.CalculateTextControlHeight(
                    textHeight * 5,
                    verticalPadding: 10,
                    minimumHeight: 120));
            UpdateColumnWidths();
        }

        private void UpdateColumnWidths()
        {
            int largestLineNumber = Math.Max(1, allLines.Count);
            int lineNumberWidth = showLineNumbers
                ? Math.Max(
                    55,
                    TextRenderer.MeasureText(
                        largestLineNumber.ToString(),
                        linesListView.Font,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 20)
                : 0;
            lineNoColumn.Width = lineNumberWidth;

            int availableWidth =
                linesListView.ClientSize.Width -
                lineNumberWidth -
                SystemInformation.VerticalScrollBarWidth -
                6;
            lineTextColumn.Width = Math.Max(120, availableWidth);
        }
    }
}
