namespace DSTVER
{
    partial class DSTVFileReader
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(DSTVFileReader));
            tableLayoutPanel1 = new TableLayoutPanel();
            listBox = new ListBox();
            label1 = new Label();
            fileTreeView = new TreeView();
            nodeImageList = new ImageList(components);
            itemDescriptionListBox = new ListBox();
            tableLayoutPanel1.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.ColumnCount = 1;
            tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle());
            tableLayoutPanel1.Controls.Add(listBox, 0, 2);
            tableLayoutPanel1.Controls.Add(label1, 0, 1);
            tableLayoutPanel1.Controls.Add(fileTreeView, 0, 0);
            tableLayoutPanel1.Controls.Add(itemDescriptionListBox, 0, 3);
            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Location = new Point(0, 0);
            tableLayoutPanel1.Margin = new Padding(0);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.RowCount = 4;
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 5F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 65F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 10F));
            tableLayoutPanel1.Size = new Size(587, 657);
            tableLayoutPanel1.TabIndex = 0;
            // 
            // listBox
            // 
            listBox.Dock = DockStyle.Fill;
            listBox.FormattingEnabled = true;
            listBox.ItemHeight = 15;
            listBox.Location = new Point(0, 166);
            listBox.Margin = new Padding(0, 3, 3, 0);
            listBox.Name = "listBox";
            listBox.Size = new Size(590, 424);
            listBox.TabIndex = 0;
            // 
            // label1
            // 
            label1.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            label1.AutoSize = true;
            label1.BorderStyle = BorderStyle.Fixed3D;
            label1.Location = new Point(3, 146);
            label1.Name = "label1";
            label1.Size = new Size(96, 17);
            label1.TabIndex = 1;
            label1.Text = "DSTV File Reader";
            // 
            // fileTreeView
            // 
            fileTreeView.BackColor = SystemColors.Info;
            fileTreeView.Dock = DockStyle.Fill;
            fileTreeView.ImageIndex = 0;
            fileTreeView.ImageList = nodeImageList;
            fileTreeView.ImeMode = ImeMode.NoControl;
            fileTreeView.Indent = 19;
            fileTreeView.Location = new Point(0, 3);
            fileTreeView.Margin = new Padding(0, 3, 3, 0);
            fileTreeView.Name = "fileTreeView";
            fileTreeView.RightToLeft = RightToLeft.No;
            fileTreeView.SelectedImageIndex = 0;
            fileTreeView.Size = new Size(590, 128);
            fileTreeView.TabIndex = 2;
            fileTreeView.AfterSelect += fileTreeView_AfterSelect;
            // 
            // nodeImageList
            // 
            nodeImageList.ColorDepth = ColorDepth.Depth32Bit;
            nodeImageList.ImageStream = (ImageListStreamer)resources.GetObject("nodeImageList.ImageStream");
            nodeImageList.TransparentColor = Color.Transparent;
            nodeImageList.Images.SetKeyName(0, "page.png");
            // 
            // itemDescriptionListBox
            // 
            itemDescriptionListBox.BackColor = SystemColors.Window;
            itemDescriptionListBox.Dock = DockStyle.Fill;
            itemDescriptionListBox.FormattingEnabled = true;
            itemDescriptionListBox.ItemHeight = 15;
            itemDescriptionListBox.Items.AddRange(new object[] { "DISPLAYS INFOMATION ABOUT THE SELECTED LINE IN THE DSTV FILE READER", "COMING SOON!" });
            itemDescriptionListBox.Location = new Point(0, 593);
            itemDescriptionListBox.Margin = new Padding(0, 3, 3, 0);
            itemDescriptionListBox.Name = "itemDescriptionListBox";
            itemDescriptionListBox.Size = new Size(590, 64);
            itemDescriptionListBox.TabIndex = 3;
            // 
            // DSTVFileReader
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tableLayoutPanel1);
            Margin = new Padding(0);
            Name = "DSTVFileReader";
            Size = new Size(587, 657);
            tableLayoutPanel1.ResumeLayout(false);
            tableLayoutPanel1.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel tableLayoutPanel1;
        private ListBox listBox;
        private Label label1;
        private TreeView fileTreeView;
        private ListBox itemDescriptionListBox;
        private ImageList nodeImageList;
    }
}
