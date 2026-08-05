using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Controls
{
    public partial class DSTVFileReader : UserControl
    {
        private readonly List<(int Number, string Text)> allLines = new();
        private List<LineRow> visibleLines = new();
        private bool showLineNumbers = true;
        private bool compactDensity;

        public event EventHandler<int>? LineSelected;

        public DSTVFileReader()
        {
            InitializeComponent();
            linesListView.Resize += (_, _) => UpdateColumnWidths();
            FontChanged += (_, _) => UpdateResponsiveMetrics();
            DpiChangedAfterParent += (_, _) => UpdateResponsiveMetrics();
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
            UpdateColumnWidths();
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
            compactDensity = compact;
            UiStyler.ApplyTheme(this, palette, compact);
            BackColor = palette.Surface;
            UiStyler.ApplySectionChrome(searchPanel, palette, compact);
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
            int panelPadding = ScaleLogical(compactDensity ? 6 : 8);
            int labelGap = ScaleLogical(compactDensity ? 3 : 4);
            int inputHeight = UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                ScaleLogical(compactDensity ? 5 : 7),
                ScaleLogical(compactDensity ? 34 : 38));
            searchPanel.Padding = new Padding(panelPadding);
            searchPanel.Margin = new Padding(panelPadding, panelPadding, panelPadding, 0);
            lineSearchLabel.Margin = new Padding(0, 0, ScaleLogical(8), labelGap);
            lineCountLabel.Margin = new Padding(ScaleLogical(8), 0, 0, labelGap);
            lineSearchTextBox.Margin = new Padding(0, labelGap, 0, 0);
            lineSearchTextBox.MinimumSize = new Size(ScaleLogical(80), inputHeight);
            searchPanel.RowStyles[1].SizeType = SizeType.Absolute;
            searchPanel.RowStyles[1].Height = inputHeight + lineSearchTextBox.Margin.Vertical;

            int detailContentPadding = ScaleLogical(compactDensity ? 12 : 16);
            detailHeaderLabel.Margin = new Padding(panelPadding, 0, panelPadding, 0);
            lineDetailTextBox.Margin = new Padding(
                panelPadding,
                labelGap,
                panelPadding,
                panelPadding);
            linesListView.Margin = new Padding(panelPadding);
            int detailMargin = lineDetailTextBox.Margin.Vertical;
            layoutRoot.RowStyles[3].SizeType = SizeType.Absolute;
            layoutRoot.RowStyles[3].Height = Math.Max(
                ScaleLogical(120),
                UiLayoutMetrics.CalculateOccupiedTextControlHeight(
                    textHeight * 5,
                    contentPaddingVertical: detailContentPadding,
                    externalMarginVertical: detailMargin,
                    borderHeight: ScaleLogical(2),
                    minimumHeight: ScaleLogical(120)));
            UpdateColumnWidths();
        }

        private void UpdateColumnWidths()
        {
            AntdUI.Column numberColumn = linesListView.Columns[0];
            numberColumn.Visible = showLineNumbers;
            if (!showLineNumbers)
            {
                numberColumn.Width = "0";
                return;
            }

            string widestNumber = Math.Max(1, allLines.Count)
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
            int measuredTextWidth = Math.Max(
                TextRenderer.MeasureText(
                    widestNumber,
                    Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width,
                TextRenderer.MeasureText(
                    "#",
                    Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width);
            int width = CalculateLineNumberColumnWidth(
                measuredTextWidth,
                compactDensity,
                DeviceDpi);
            numberColumn.Width = width.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        internal static int CalculateLineNumberColumnWidth(
            int measuredTextWidth,
            bool compact,
            int deviceDpi)
        {
            int dpi = Math.Max(96, deviceDpi);
            int padding = ScaleLogicalForDpi(compact ? 18 : 24, dpi);
            int minimumWidth = ScaleLogicalForDpi(compact ? 56 : 64, dpi);
            return UiLayoutMetrics.CalculateTextControlWidth(
                measuredTextWidth,
                padding,
                chromeWidth: 0,
                minimumWidth);
        }

        private int ScaleLogical(int logicalPixels) =>
            ScaleLogicalForDpi(logicalPixels, DeviceDpi);

        private static int ScaleLogicalForDpi(int logicalPixels, int deviceDpi) =>
            Math.Max(
                1,
                (int)Math.Ceiling(
                    Math.Max(0, logicalPixels) * Math.Max(96, deviceDpi) / 96d));

        private sealed record LineRow(string Number, string Text, int SourceNumber);
    }
}
