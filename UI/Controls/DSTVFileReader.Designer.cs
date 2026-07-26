namespace DSTVER.UI.Controls
{
    partial class DSTVFileReader
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Component Designer generated code

        private void InitializeComponent()
        {
            layoutRoot = new TableLayoutPanel();
            searchPanel = new TableLayoutPanel();
            lineSearchLabel = new Label();
            lineSearchTextBox = new TextBox();
            lineCountLabel = new Label();
            linesListView = new ListView();
            lineNoColumn = new ColumnHeader();
            lineTextColumn = new ColumnHeader();
            detailHeaderLabel = new Label();
            lineDetailTextBox = new TextBox();
            layoutRoot.SuspendLayout();
            searchPanel.SuspendLayout();
            SuspendLayout();
            // 
            // layoutRoot
            // 
            layoutRoot.ColumnCount = 1;
            layoutRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layoutRoot.Controls.Add(searchPanel, 0, 0);
            layoutRoot.Controls.Add(linesListView, 0, 1);
            layoutRoot.Controls.Add(detailHeaderLabel, 0, 2);
            layoutRoot.Controls.Add(lineDetailTextBox, 0, 3);
            layoutRoot.Dock = DockStyle.Fill;
            layoutRoot.Location = new Point(0, 0);
            layoutRoot.Margin = new Padding(0);
            layoutRoot.Name = "layoutRoot";
            layoutRoot.RowCount = 4;
            layoutRoot.RowStyles.Add(new RowStyle());
            layoutRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layoutRoot.RowStyles.Add(new RowStyle());
            layoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 120F));
            layoutRoot.Size = new Size(544, 520);
            layoutRoot.TabIndex = 0;
            // 
            // searchPanel
            // 
            searchPanel.AutoSize = true;
            searchPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            searchPanel.ColumnCount = 2;
            searchPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            searchPanel.ColumnStyles.Add(new ColumnStyle());
            searchPanel.Controls.Add(lineSearchLabel, 0, 0);
            searchPanel.Controls.Add(lineCountLabel, 1, 0);
            searchPanel.Controls.Add(lineSearchTextBox, 0, 1);
            searchPanel.SetColumnSpan(lineSearchTextBox, 2);
            searchPanel.Dock = DockStyle.Fill;
            searchPanel.Location = new Point(0, 0);
            searchPanel.Margin = new Padding(0);
            searchPanel.Name = "searchPanel";
            searchPanel.Padding = new Padding(8);
            searchPanel.RowCount = 2;
            searchPanel.RowStyles.Add(new RowStyle());
            searchPanel.RowStyles.Add(new RowStyle());
            searchPanel.Size = new Size(544, 69);
            searchPanel.TabIndex = 0;
            // 
            // lineSearchLabel
            // 
            lineSearchLabel.AutoSize = true;
            lineSearchLabel.Anchor = AnchorStyles.Left;
            lineSearchLabel.Location = new Point(8, 8);
            lineSearchLabel.Margin = new Padding(0, 0, 8, 4);
            lineSearchLabel.Name = "lineSearchLabel";
            lineSearchLabel.Size = new Size(42, 15);
            lineSearchLabel.TabIndex = 0;
            lineSearchLabel.Text = "Search";
            // 
            // lineSearchTextBox
            // 
            lineSearchTextBox.Dock = DockStyle.Fill;
            lineSearchTextBox.Location = new Point(8, 31);
            lineSearchTextBox.Margin = new Padding(0, 4, 0, 0);
            lineSearchTextBox.MinimumSize = new Size(80, 0);
            lineSearchTextBox.Name = "lineSearchTextBox";
            lineSearchTextBox.PlaceholderText = "Filter DSTV lines";
            lineSearchTextBox.Size = new Size(528, 23);
            lineSearchTextBox.TabIndex = 1;
            lineSearchTextBox.TextChanged += lineSearchTextBox_TextChanged;
            // 
            // lineCountLabel
            // 
            lineCountLabel.Anchor = AnchorStyles.Right;
            lineCountLabel.AutoSize = true;
            lineCountLabel.Location = new Point(499, 8);
            lineCountLabel.Margin = new Padding(8, 0, 0, 4);
            lineCountLabel.Name = "lineCountLabel";
            lineCountLabel.Size = new Size(37, 15);
            lineCountLabel.TabIndex = 2;
            lineCountLabel.Text = "0 lines";
            lineCountLabel.TextAlign = ContentAlignment.MiddleRight;
            // 
            // linesListView
            // 
            linesListView.Columns.AddRange(new ColumnHeader[] { lineNoColumn, lineTextColumn });
            linesListView.Dock = DockStyle.Fill;
            linesListView.FullRowSelect = true;
            linesListView.GridLines = true;
            linesListView.HideSelection = false;
            linesListView.Location = new Point(8, 77);
            linesListView.Margin = new Padding(8, 8, 8, 8);
            linesListView.MultiSelect = false;
            linesListView.Name = "linesListView";
            linesListView.Size = new Size(528, 306);
            linesListView.TabIndex = 1;
            linesListView.UseCompatibleStateImageBehavior = false;
            linesListView.View = View.Details;
            linesListView.SelectedIndexChanged += linesListView_SelectedIndexChanged;
            // 
            // lineNoColumn
            // 
            lineNoColumn.Text = "#";
            lineNoColumn.Width = 55;
            // 
            // lineTextColumn
            // 
            lineTextColumn.Text = "Line";
            lineTextColumn.Width = 450;
            // 
            // detailHeaderLabel
            // 
            detailHeaderLabel.AutoSize = true;
            detailHeaderLabel.Location = new Point(8, 391);
            detailHeaderLabel.Margin = new Padding(8, 0, 8, 0);
            detailHeaderLabel.Name = "detailHeaderLabel";
            detailHeaderLabel.Size = new Size(96, 15);
            detailHeaderLabel.TabIndex = 2;
            detailHeaderLabel.Text = "Line information";
            // 
            // lineDetailTextBox
            // 
            lineDetailTextBox.Dock = DockStyle.Fill;
            lineDetailTextBox.Location = new Point(8, 409);
            lineDetailTextBox.Margin = new Padding(8, 3, 8, 8);
            lineDetailTextBox.Multiline = true;
            lineDetailTextBox.Name = "lineDetailTextBox";
            lineDetailTextBox.ReadOnly = true;
            lineDetailTextBox.ScrollBars = ScrollBars.Vertical;
            lineDetailTextBox.Size = new Size(528, 103);
            lineDetailTextBox.TabIndex = 3;
            // 
            // DSTVFileReader
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(layoutRoot);
            Margin = new Padding(0);
            Name = "DSTVFileReader";
            Size = new Size(544, 520);
            layoutRoot.ResumeLayout(false);
            layoutRoot.PerformLayout();
            searchPanel.ResumeLayout(false);
            searchPanel.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel layoutRoot;
        private TableLayoutPanel searchPanel;
        private Label lineSearchLabel;
        private TextBox lineSearchTextBox;
        private Label lineCountLabel;
        private ListView linesListView;
        private ColumnHeader lineNoColumn;
        private ColumnHeader lineTextColumn;
        private Label detailHeaderLabel;
        private TextBox lineDetailTextBox;
    }
}
