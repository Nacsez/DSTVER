namespace DSTVER
{
    partial class MainForm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            mainFormToolStrip = new ToolStrip();
            openFileButton = new ToolStripButton();
            openPartsListFormButton = new ToolStripButton();
            toolStripSeparator1 = new ToolStripSeparator();
            redrawButton = new ToolStripButton();
            clearPartButton = new ToolStripButton();
            clearAllPartsButton = new ToolStripButton();
            toolStripSeparator2 = new ToolStripSeparator();
            exportSTLButton = new ToolStripButton();
            exportSTEPButton = new ToolStripButton();
            printScreenButton = new ToolStripButton();
            openHelpFormButton = new ToolStripButton();
            openSettingsFormButton = new ToolStripButton();
            tableLayoutPanel1 = new TableLayoutPanel();
            splitContainer1 = new SplitContainer();
            glControl = new OpenTK.GLControl.GLControl();
            dstvFileReader = new DSTVFileReader();
            statusStrip1 = new StatusStrip();
            toolStripStatusLabel1 = new ToolStripStatusLabel();
            importFileDialog = new OpenFileDialog();
            mainFormToolStrip.SuspendLayout();
            tableLayoutPanel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            statusStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // mainFormToolStrip
            // 
            mainFormToolStrip.GripStyle = ToolStripGripStyle.Hidden;
            mainFormToolStrip.Items.AddRange(new ToolStripItem[] { openFileButton, openPartsListFormButton, toolStripSeparator1, redrawButton, clearPartButton, clearAllPartsButton, toolStripSeparator2, exportSTLButton, exportSTEPButton, printScreenButton, openHelpFormButton, openSettingsFormButton });
            mainFormToolStrip.LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            mainFormToolStrip.Location = new Point(0, 0);
            mainFormToolStrip.Name = "mainFormToolStrip";
            mainFormToolStrip.Size = new Size(1184, 76);
            mainFormToolStrip.TabIndex = 0;
            mainFormToolStrip.Text = "mainFormToolStrip";
            mainFormToolStrip.ShowItemToolTips = true;
            // 
            // openFileButton
            // 
            openFileButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            openFileButton.Image = (Image)resources.GetObject("openFileButton.Image");
            openFileButton.ImageScaling = ToolStripItemImageScaling.None;
            openFileButton.ImageTransparentColor = Color.Magenta;
            openFileButton.Name = "openFileButton";
            openFileButton.Size = new Size(68, 73);
            openFileButton.Text = "Open File";
            openFileButton.ToolTipText = "Open DSTV files (TXT/NC1)";
            openFileButton.TextAlign = ContentAlignment.BottomCenter;
            openFileButton.TextImageRelation = TextImageRelation.ImageAboveText;
            openFileButton.Click += openFileButton_Click;
            // 
            // openPartsListFormButton
            // 
            openPartsListFormButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            openPartsListFormButton.Image = (Image)resources.GetObject("openPartsListFormButton.Image");
            openPartsListFormButton.ImageScaling = ToolStripItemImageScaling.None;
            openPartsListFormButton.ImageTransparentColor = Color.Magenta;
            openPartsListFormButton.Name = "openPartsListFormButton";
            openPartsListFormButton.Size = new Size(68, 73);
            openPartsListFormButton.Text = "Parts List";
            openPartsListFormButton.ToolTipText = "Open Parts List (import from folder)";
            openPartsListFormButton.Click += openPartsListFormButton_Click;
            // 
            // toolStripSeparator1
            // 
            toolStripSeparator1.Name = "toolStripSeparator1";
            toolStripSeparator1.Size = new Size(6, 76);
            // 
            // redrawButton
            // 
            redrawButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            redrawButton.Image = (Image)resources.GetObject("redrawButton.Image");
            redrawButton.ImageScaling = ToolStripItemImageScaling.None;
            redrawButton.ImageTransparentColor = Color.Magenta;
            redrawButton.Name = "redrawButton";
            redrawButton.Size = new Size(68, 73);
            redrawButton.Text = "Reset View";
            redrawButton.ToolTipText = "Reset camera and view";
            redrawButton.Click += redrawButton_Click;
            // 
            // clearPartButton
            // 
            clearPartButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            clearPartButton.Image = (Image)resources.GetObject("clearPartButton.Image");
            clearPartButton.ImageScaling = ToolStripItemImageScaling.None;
            clearPartButton.ImageTransparentColor = Color.Magenta;
            clearPartButton.Name = "clearPartButton";
            clearPartButton.Size = new Size(68, 73);
            clearPartButton.Text = "Remove Part";
            clearPartButton.ToolTipText = "Remove selected part";
            clearPartButton.Click += clearPartButton_Click;
            // 
            // clearAllPartsButton
            // 
            clearAllPartsButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            clearAllPartsButton.Image = (Image)resources.GetObject("clearAllPartsButton.Image");
            clearAllPartsButton.ImageScaling = ToolStripItemImageScaling.None;
            clearAllPartsButton.ImageTransparentColor = Color.Magenta;
            clearAllPartsButton.Name = "clearAllPartsButton";
            clearAllPartsButton.Size = new Size(68, 73);
            clearAllPartsButton.Text = "Clear All";
            clearAllPartsButton.ToolTipText = "Remove all parts";
            clearAllPartsButton.Click += clearAllPartsButton_Click;
            // 
            // toolStripSeparator2
            // 
            toolStripSeparator2.Name = "toolStripSeparator2";
            toolStripSeparator2.Size = new Size(6, 76);
            // 
            // exportSTLButton
            // 
            exportSTLButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            exportSTLButton.Image = (Image)resources.GetObject("exportSTLButton.Image");
            exportSTLButton.ImageScaling = ToolStripItemImageScaling.None;
            exportSTLButton.ImageTransparentColor = Color.Magenta;
            exportSTLButton.Name = "exportSTLButton";
            exportSTLButton.Size = new Size(68, 73);
            exportSTLButton.Text = "Export STL";
            exportSTLButton.ToolTipText = "Export current part as STL";
            exportSTLButton.Click += exportSTLButton_Click;
            // 
            // exportSTEPButton
            // 
            exportSTEPButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            exportSTEPButton.Image = (Image)resources.GetObject("exportSTEPButton.Image");
            exportSTEPButton.ImageScaling = ToolStripItemImageScaling.None;
            exportSTEPButton.ImageTransparentColor = Color.Magenta;
            exportSTEPButton.Name = "exportSTEPButton";
            exportSTEPButton.Size = new Size(68, 73);
            exportSTEPButton.Text = "Export STEP";
            exportSTEPButton.ToolTipText = "Export current part as STEP";
            exportSTEPButton.Click += exportSTEPButton_Click;
            // 
            // printScreenButton
            // 
            printScreenButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            printScreenButton.Image = (Image)resources.GetObject("printScreenButton.Image");
            printScreenButton.ImageScaling = ToolStripItemImageScaling.None;
            printScreenButton.ImageTransparentColor = Color.Magenta;
            printScreenButton.Name = "printScreenButton";
            printScreenButton.Size = new Size(68, 73);
            printScreenButton.Text = "Screenshot";
            printScreenButton.ToolTipText = "Save screenshot (F12 or Ctrl+Shift+S)";
            printScreenButton.Click += printScreenButton_Click;
            // 
            // openHelpFormButton
            // 
            openHelpFormButton.Alignment = ToolStripItemAlignment.Right;
            openHelpFormButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            openHelpFormButton.Image = (Image)resources.GetObject("openHelpFormButton.Image");
            openHelpFormButton.ImageScaling = ToolStripItemImageScaling.None;
            openHelpFormButton.ImageTransparentColor = Color.Magenta;
            openHelpFormButton.Name = "openHelpFormButton";
            openHelpFormButton.Size = new Size(68, 73);
            openHelpFormButton.Text = "Help";
            openHelpFormButton.ToolTipText = "Open Help";
            openHelpFormButton.Click += openHelpFormButton_Click;
            // 
            // openSettingsFormButton
            // 
            openSettingsFormButton.Alignment = ToolStripItemAlignment.Right;
            openSettingsFormButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
            openSettingsFormButton.Image = (Image)resources.GetObject("openSettingsFormButton.Image");
            openSettingsFormButton.ImageScaling = ToolStripItemImageScaling.None;
            openSettingsFormButton.ImageTransparentColor = Color.Magenta;
            openSettingsFormButton.Name = "openSettingsFormButton";
            openSettingsFormButton.Size = new Size(68, 73);
            openSettingsFormButton.Text = "Settings";
            openSettingsFormButton.ToolTipText = "Open Settings";
            openSettingsFormButton.Click += openSettingsFormButton_Click;
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.ColumnCount = 1;
            tableLayoutPanel1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tableLayoutPanel1.Controls.Add(mainFormToolStrip, 0, 0);
            tableLayoutPanel1.Controls.Add(splitContainer1, 0, 1);
            tableLayoutPanel1.Controls.Add(statusStrip1, 0, 2);
            tableLayoutPanel1.Dock = DockStyle.Fill;
            tableLayoutPanel1.Location = new Point(0, 0);
            tableLayoutPanel1.Margin = new Padding(0);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.RowCount = 3;
            tableLayoutPanel1.RowStyles.Add(new RowStyle());
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tableLayoutPanel1.RowStyles.Add(new RowStyle());
            tableLayoutPanel1.Size = new Size(1184, 761);
            tableLayoutPanel1.TabIndex = 1;
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(0, 76);
            splitContainer1.Margin = new Padding(0);
            splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(glControl);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(dstvFileReader);
            splitContainer1.Size = new Size(1184, 663);
            splitContainer1.SplitterDistance = 589;
            splitContainer1.SplitterWidth = 6;
            splitContainer1.TabIndex = 2;
            // 
            // glControl
            // 
            glControl.AllowDrop = true;
            glControl.API = OpenTK.Windowing.Common.ContextAPI.OpenGL;
            glControl.APIVersion = new Version(3, 3, 0, 0);
            glControl.Cursor = Cursors.Cross;
            glControl.Dock = DockStyle.Fill;
            glControl.Flags = OpenTK.Windowing.Common.ContextFlags.Default;
            glControl.IsEventDriven = true;
            glControl.Location = new Point(0, 0);
            glControl.Margin = new Padding(0);
            glControl.Name = "glControl";
            glControl.Profile = OpenTK.Windowing.Common.ContextProfile.Core;
            glControl.SharedContext = null;
            glControl.Size = new Size(589, 663);
            glControl.TabIndex = 0;
            glControl.Load += glControl_Load;
            glControl.DragDrop += glControl_DragDrop;
            glControl.DragEnter += glControl_DragEnter;
            glControl.Paint += glControl_Paint;
            glControl.MouseDown += glControl_MouseDown;
            glControl.MouseMove += glControl_MouseMove;
            glControl.MouseUp += glControl_MouseUp;
            glControl.MouseWheel += glControl_MouseWheel;
            glControl.Resize += glControl_Resize;
            // 
            // dstvFileReader
            // 
            dstvFileReader.Dock = DockStyle.Fill;
            dstvFileReader.Location = new Point(0, 0);
            dstvFileReader.Margin = new Padding(0);
            dstvFileReader.Name = "dstvFileReader";
            dstvFileReader.Size = new Size(589, 663);
            dstvFileReader.TabIndex = 0;
            // 
            // statusStrip1
            // 
            statusStrip1.Items.AddRange(new ToolStripItem[] { toolStripStatusLabel1 });
            statusStrip1.Location = new Point(0, 739);
            statusStrip1.Name = "statusStrip1";
            statusStrip1.Size = new Size(1184, 22);
            statusStrip1.TabIndex = 1;
            statusStrip1.Text = "statusStrip1";
            // 
            // toolStripStatusLabel1
            // 
            toolStripStatusLabel1.Name = "toolStripStatusLabel1";
            toolStripStatusLabel1.Size = new Size(118, 17);
            toolStripStatusLabel1.Text = "Welcome to DSTVER!";
            // 
            // importFileDialog
            // 
            importFileDialog.FileName = "openFileDialog";
            importFileDialog.Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*";
            importFileDialog.Multiselect = true;
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1184, 761);
            Controls.Add(tableLayoutPanel1);
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 0);
            KeyPreview = true;
            Name = "MainForm";
            Text = "The Official DSTVER";
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            KeyDown += MainForm_KeyDown;
            mainFormToolStrip.ResumeLayout(false);
            mainFormToolStrip.PerformLayout();
            tableLayoutPanel1.ResumeLayout(false);
            tableLayoutPanel1.PerformLayout();
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            statusStrip1.ResumeLayout(false);
            statusStrip1.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private ToolStrip mainFormToolStrip;
        private ToolStripButton openFileButton;
        private ToolStripButton redrawButton;
        private ToolStripButton clearPartButton;
        private ToolStripButton openPartsListFormButton;
        private ToolStripButton exportSTLButton;
        private ToolStripButton exportSTEPButton;
        private ToolStripButton printScreenButton;
        private ToolStripButton openSettingsFormButton;
        private ToolStripButton openHelpFormButton;
        private ToolStripSeparator toolStripSeparator1;
        private ToolStripSeparator toolStripSeparator2;
        private TableLayoutPanel tableLayoutPanel1;
        private StatusStrip statusStrip1;
        private SplitContainer splitContainer1;
        private OpenTK.GLControl.GLControl glControl;
        private ToolStripStatusLabel toolStripStatusLabel1;
        private DSTVFileReader dstvFileReader;
        private OpenFileDialog importFileDialog;
        private ToolStripButton clearAllPartsButton;
    }
}
