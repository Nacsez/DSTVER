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
            linesListView = new SourceTable(NavigateSource);
            layoutRoot.SuspendLayout();
            SuspendLayout();
            // 
            // layoutRoot
            // 
            layoutRoot.ColumnCount = 1;
            layoutRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layoutRoot.Controls.Add(linesListView, 0, 0);
            layoutRoot.Dock = DockStyle.Fill;
            layoutRoot.Location = new Point(0, 0);
            layoutRoot.Margin = new Padding(0);
            layoutRoot.Name = "layoutRoot";
            layoutRoot.RowCount = 1;
            layoutRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layoutRoot.Size = new Size(544, 520);
            layoutRoot.TabIndex = 0;
            // 
            // linesListView
            // 
            linesListView.Columns.Add(new AntdUI.Column("Number", "#") { Width = "64" });
            linesListView.Columns.Add(new AntdUI.Column("Text", "Line") { Width = "auto" });
            linesListView.Dock = DockStyle.Fill;
            linesListView.EmptyText = "No DSTV lines";
            linesListView.FixedHeader = true;
            linesListView.Location = new Point(8, 8);
            linesListView.Margin = new Padding(8);
            linesListView.MultipleRows = false;
            linesListView.Name = "linesListView";
            linesListView.Size = new Size(528, 504);
            linesListView.TabIndex = 0;
            linesListView.VirtualMode = true;
            linesListView.SelectIndexChanged += linesListView_SelectedIndexChanged;
            // 
            // DSTVFileReader
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Controls.Add(layoutRoot);
            Margin = new Padding(0);
            Name = "DSTVFileReader";
            Size = new Size(544, 520);
            layoutRoot.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel layoutRoot;
        private AntdUI.Table linesListView;
    }
}
