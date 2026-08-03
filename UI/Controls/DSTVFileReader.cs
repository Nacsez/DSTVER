using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Controls
{
    public partial class DSTVFileReader : UserControl
    {
        private readonly List<(int Number, string Text)> allLines = new();
        private List<LineRow> visibleLines = new();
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
            visibleLines.Clear();
            linesListView.DataSource = null;
            lineDetailTextBox.Text = string.Empty;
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
                int rowIndex = linesListView.SelectedIndex - 1;
                if (rowIndex < 0 || rowIndex >= visibleLines.Count)
                {
                    return null;
                }

                return visibleLines[rowIndex].Text;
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
            lineSearchTextBox.ForeColor = palette.TextPrimary;
            lineSearchTextBox.BorderColor = palette.Border;
            lineSearchTextBox.BorderHover = palette.Hover;
            lineSearchTextBox.BorderActive = palette.Focus;
            lineSearchTextBox.Radius = compact ? 4 : 6;
            lineDetailTextBox.BackColor = palette.Card;
            lineDetailTextBox.ForeColor = palette.TextPrimary;
            lineDetailTextBox.BorderColor = palette.SoftBorder;
            lineDetailTextBox.BorderHover = palette.SoftBorder;
            lineDetailTextBox.BorderActive = palette.Focus;
            lineDetailTextBox.Radius = compact ? 4 : 6;
            linesListView.BackColor = palette.Card;
            linesListView.ForeColor = palette.TextPrimary;
            linesListView.ColumnBack = palette.Chrome;
            linesListView.ColumnFore = palette.TextPrimary;
            linesListView.BorderColor = palette.SoftBorder;
            linesListView.RowHoverBg = palette.Hover;
            linesListView.RowSelectedBg = palette.Selection;
            linesListView.RowSelectedFore = palette.TextPrimary;
            linesListView.CellFocusedBg = palette.Selection;
            linesListView.CellFocusedBorder = palette.Focus;
            int rowHeight = Math.Max(
                compact ? palette.CompactRowHeight : palette.RowHeight,
                TextRenderer.MeasureText("Ag", Font).Height + (compact ? 6 : 10));
            linesListView.RowHeight = rowHeight;
            linesListView.RowHeightHeader = rowHeight + (compact ? 4 : 6);
            UpdateResponsiveMetrics();
        }

        private void lineSearchTextBox_TextChanged(object sender, EventArgs e)
        {
            ApplyFilter();
        }

        private void linesListView_SelectedIndexChanged(object sender, EventArgs e)
        {
            int rowIndex = linesListView.SelectedIndex - 1;
            if (rowIndex < 0 || rowIndex >= visibleLines.Count)
            {
                lineDetailTextBox.Text = string.Empty;
                return;
            }

            LineRow item = visibleLines[rowIndex];
            int lineNumber = item.SourceNumber;
            string lineText = item.Text;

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

            visibleLines = filtered
                .Select(line => new LineRow(showLineNumbers ? line.Number.ToString() : string.Empty, line.Text, line.Number))
                .ToList();
            linesListView.DataSource = visibleLines;
            lineCountLabel.Text = $"{visibleLines.Count} lines";
            UpdateColumnWidths();

            if (visibleLines.Count == 0)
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
            AntdUI.Column numberColumn = linesListView.Columns[0];
            numberColumn.Visible = showLineNumbers;
            numberColumn.Width = showLineNumbers ? "64" : "0";
        }

        private sealed record LineRow(string Number, string Text, int SourceNumber);
    }
}
