using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                mainFormClosing = true;
                geometryWorkCoordinator.Dispose();
                geometryBuildCache.Dispose();
                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            commandStrip = new ToolStrip();
            mainLayout = new TableLayoutPanel();
            splitWorkspace = new SplitContainer();
            leftPaneLayout = new TableLayoutPanel();
            projectLabel = new Label();
            projectTreeView = new TreeView();
            queueLabel = new Label();
            importQueueListBox = new ListBox();
            splitCenterRight = new SplitContainer();
            viewportHostPanel = new Panel();
            glControl = new OpenTK.GLControl.GLControl();
            viewportHudPanel = new Panel();
            hudViewLabel = new Label();
            hudZoomLabel = new Label();
            hudSelectionLabel = new Label();
            hudStatusLabel = new Label();
            inspectorTabControl = new TabControl();
            headerTabPage = new TabPage();
            propertiesGrid = new PropertyGrid();
            linesTabPage = new TabPage();
            dstvFileReader = new DSTVFileReader();
            exportTabPage = new TabPage();
            exportButtonsFlow = new FlowLayoutPanel();
            exportSTLInlineButton = new Button();
            exportSTEPInlineButton = new Button();
            captureInlineButton = new Button();
            statusStrip = new StatusStrip();
            statusLabel = new ToolStripStatusLabel();
            geometryProgressStatusLabel = new ToolStripStatusLabel();
            geometryProgressBar = new ToolStripProgressBar();
            statusLifecycleLabel = new ToolStripStatusLabel();
            importFileDialog = new OpenFileDialog();
            inlineToolTip = new ToolTip(components);
            mainLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitWorkspace).BeginInit();
            splitWorkspace.Panel1.SuspendLayout();
            splitWorkspace.Panel2.SuspendLayout();
            splitWorkspace.SuspendLayout();
            leftPaneLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitCenterRight).BeginInit();
            splitCenterRight.Panel1.SuspendLayout();
            splitCenterRight.Panel2.SuspendLayout();
            splitCenterRight.SuspendLayout();
            viewportHostPanel.SuspendLayout();
            viewportHudPanel.SuspendLayout();
            inspectorTabControl.SuspendLayout();
            headerTabPage.SuspendLayout();
            linesTabPage.SuspendLayout();
            exportTabPage.SuspendLayout();
            exportButtonsFlow.SuspendLayout();
            statusStrip.SuspendLayout();
            SuspendLayout();
            // 
            // commandStrip
            // 
            commandStrip.AutoSize = false;
            commandStrip.ImageScalingSize = new Size(20, 20);
            commandStrip.Location = new Point(0, 0);
            commandStrip.Name = "commandStrip";
            commandStrip.GripStyle = ToolStripGripStyle.Hidden;
            commandStrip.ShowItemToolTips = true;
            commandStrip.Size = new Size(1440, 66);
            commandStrip.TabIndex = 0;
            commandStrip.Text = "commandStrip";
            // 
            // mainLayout
            // 
            mainLayout.ColumnCount = 1;
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainLayout.Controls.Add(commandStrip, 0, 0);
            mainLayout.Controls.Add(splitWorkspace, 0, 1);
            mainLayout.Controls.Add(statusStrip, 0, 2);
            mainLayout.Dock = DockStyle.Fill;
            mainLayout.Location = new Point(0, 0);
            mainLayout.Margin = new Padding(0);
            mainLayout.Name = "mainLayout";
            mainLayout.RowCount = 3;
            mainLayout.RowStyles.Add(new RowStyle());
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle());
            mainLayout.Size = new Size(1440, 900);
            mainLayout.TabIndex = 0;
            // 
            // splitWorkspace
            // 
            splitWorkspace.Dock = DockStyle.Fill;
            splitWorkspace.FixedPanel = FixedPanel.Panel1;
            splitWorkspace.Location = new Point(0, 25);
            splitWorkspace.Margin = new Padding(0);
            splitWorkspace.Name = "splitWorkspace";
            // 
            // splitWorkspace.Panel1
            // 
            splitWorkspace.Panel1.Controls.Add(leftPaneLayout);
            // 
            // splitWorkspace.Panel2
            // 
            splitWorkspace.Panel2.Controls.Add(splitCenterRight);
            splitWorkspace.Size = new Size(1440, 853);
            splitWorkspace.SplitterDistance = 260;
            splitWorkspace.SplitterWidth = 8;
            splitWorkspace.TabIndex = 1;
            splitWorkspace.SplitterMoved += splitWorkspace_SplitterMoved;
            // 
            // leftPaneLayout
            // 
            leftPaneLayout.ColumnCount = 1;
            leftPaneLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            leftPaneLayout.Controls.Add(projectLabel, 0, 0);
            leftPaneLayout.Controls.Add(projectTreeView, 0, 1);
            leftPaneLayout.Controls.Add(queueLabel, 0, 2);
            leftPaneLayout.Controls.Add(importQueueListBox, 0, 3);
            leftPaneLayout.Dock = DockStyle.Fill;
            leftPaneLayout.Location = new Point(0, 0);
            leftPaneLayout.Margin = new Padding(0);
            leftPaneLayout.Name = "leftPaneLayout";
            leftPaneLayout.RowCount = 4;
            leftPaneLayout.RowStyles.Add(new RowStyle());
            leftPaneLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 65F));
            leftPaneLayout.RowStyles.Add(new RowStyle());
            leftPaneLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 35F));
            leftPaneLayout.Size = new Size(260, 853);
            leftPaneLayout.TabIndex = 0;
            // 
            // projectLabel
            // 
            projectLabel.AutoSize = true;
            projectLabel.Location = new Point(8, 8);
            projectLabel.Margin = new Padding(8, 8, 8, 4);
            projectLabel.Name = "projectLabel";
            projectLabel.Size = new Size(85, 15);
            projectLabel.TabIndex = 0;
            projectLabel.Text = "Project Explorer";
            // 
            // projectTreeView
            // 
            projectTreeView.Dock = DockStyle.Fill;
            projectTreeView.HideSelection = false;
            projectTreeView.Location = new Point(8, 31);
            projectTreeView.Margin = new Padding(8, 4, 8, 8);
            projectTreeView.Name = "projectTreeView";
            projectTreeView.Size = new Size(244, 531);
            projectTreeView.TabIndex = 1;
            projectTreeView.AfterSelect += projectTreeView_AfterSelect;
            // 
            // queueLabel
            // 
            queueLabel.AutoSize = true;
            queueLabel.Location = new Point(8, 574);
            queueLabel.Margin = new Padding(8, 4, 8, 4);
            queueLabel.Name = "queueLabel";
            queueLabel.Size = new Size(73, 15);
            queueLabel.TabIndex = 2;
            queueLabel.Text = "Import Queue";
            // 
            // importQueueListBox
            // 
            importQueueListBox.Dock = DockStyle.Fill;
            importQueueListBox.FormattingEnabled = true;
            importQueueListBox.ItemHeight = 15;
            importQueueListBox.Location = new Point(8, 597);
            importQueueListBox.Margin = new Padding(8, 4, 8, 8);
            importQueueListBox.Name = "importQueueListBox";
            importQueueListBox.Size = new Size(244, 248);
            importQueueListBox.TabIndex = 3;
            // 
            // splitCenterRight
            // 
            splitCenterRight.Dock = DockStyle.Fill;
            splitCenterRight.Location = new Point(0, 0);
            splitCenterRight.Margin = new Padding(0);
            splitCenterRight.Name = "splitCenterRight";
            // 
            // splitCenterRight.Panel1
            // 
            splitCenterRight.Panel1.Controls.Add(viewportHostPanel);
            // 
            // splitCenterRight.Panel2
            // 
            splitCenterRight.Panel2.Controls.Add(inspectorTabControl);
            splitCenterRight.Size = new Size(1172, 853);
            splitCenterRight.SplitterDistance = 820;
            splitCenterRight.SplitterWidth = 8;
            splitCenterRight.TabIndex = 0;
            splitCenterRight.SplitterMoved += splitCenterRight_SplitterMoved;
            // 
            // viewportHostPanel
            // 
            viewportHostPanel.Controls.Add(viewportHudPanel);
            viewportHostPanel.Controls.Add(glControl);
            viewportHostPanel.Dock = DockStyle.Fill;
            viewportHostPanel.Location = new Point(0, 0);
            viewportHostPanel.Margin = new Padding(0);
            viewportHostPanel.Name = "viewportHostPanel";
            viewportHostPanel.Size = new Size(820, 853);
            viewportHostPanel.TabIndex = 0;
            viewportHostPanel.Resize += viewportHostPanel_Resize;
            // 
            // glControl
            // 
            glControl.AllowDrop = true;
            glControl.API = OpenTK.Windowing.Common.ContextAPI.OpenGL;
            glControl.APIVersion = new Version(3, 3, 0, 0);
            glControl.Dock = DockStyle.Fill;
            glControl.Flags = OpenTK.Windowing.Common.ContextFlags.Default;
            glControl.IsEventDriven = true;
            glControl.Location = new Point(0, 0);
            glControl.Margin = new Padding(0);
            glControl.Name = "glControl";
            glControl.Profile = OpenTK.Windowing.Common.ContextProfile.Core;
            glControl.SharedContext = null;
            glControl.Size = new Size(820, 853);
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
            // viewportHudPanel
            // 
            viewportHudPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            viewportHudPanel.Controls.Add(hudViewLabel);
            viewportHudPanel.Controls.Add(hudZoomLabel);
            viewportHudPanel.Controls.Add(hudSelectionLabel);
            viewportHudPanel.Controls.Add(hudStatusLabel);
            viewportHudPanel.Location = new Point(12, 12);
            viewportHudPanel.Name = "viewportHudPanel";
            viewportHudPanel.Size = new Size(330, 108);
            viewportHudPanel.TabIndex = 1;
            // 
            // hudViewLabel
            // 
            hudViewLabel.AutoSize = true;
            hudViewLabel.Location = new Point(10, 10);
            hudViewLabel.Name = "hudViewLabel";
            hudViewLabel.Size = new Size(69, 15);
            hudViewLabel.TabIndex = 0;
            hudViewLabel.Text = "View: ISO +";
            // 
            // hudZoomLabel
            // 
            hudZoomLabel.AutoSize = true;
            hudZoomLabel.Location = new Point(10, 33);
            hudZoomLabel.Name = "hudZoomLabel";
            hudZoomLabel.Size = new Size(67, 15);
            hudZoomLabel.TabIndex = 1;
            hudZoomLabel.Text = "Zoom: 500";
            // 
            // hudSelectionLabel
            // 
            hudSelectionLabel.AutoSize = true;
            hudSelectionLabel.Location = new Point(10, 56);
            hudSelectionLabel.Name = "hudSelectionLabel";
            hudSelectionLabel.Size = new Size(95, 15);
            hudSelectionLabel.TabIndex = 2;
            hudSelectionLabel.Text = "Selection: none";
            //
            // hudStatusLabel
            //
            hudStatusLabel.AutoSize = true;
            hudStatusLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            hudStatusLabel.Location = new Point(10, 79);
            hudStatusLabel.Name = "hudStatusLabel";
            hudStatusLabel.Size = new Size(121, 15);
            hudStatusLabel.TabIndex = 3;
            hudStatusLabel.Text = "State: NO DOCUMENT";
            // 
            // inspectorTabControl
            // 
            inspectorTabControl.Controls.Add(headerTabPage);
            inspectorTabControl.Controls.Add(linesTabPage);
            inspectorTabControl.Controls.Add(exportTabPage);
            inspectorTabControl.Dock = DockStyle.Fill;
            inspectorTabControl.Location = new Point(0, 0);
            inspectorTabControl.Margin = new Padding(0);
            inspectorTabControl.Name = "inspectorTabControl";
            inspectorTabControl.SelectedIndex = 0;
            inspectorTabControl.Size = new Size(344, 853);
            inspectorTabControl.TabIndex = 0;
            inspectorTabControl.SelectedIndexChanged += inspectorTabControl_SelectedIndexChanged;
            // 
            // headerTabPage
            // 
            headerTabPage.Controls.Add(propertiesGrid);
            headerTabPage.Location = new Point(4, 24);
            headerTabPage.Name = "headerTabPage";
            headerTabPage.Padding = new Padding(8);
            headerTabPage.Size = new Size(336, 825);
            headerTabPage.TabIndex = 0;
            headerTabPage.Text = "Header Info";
            headerTabPage.UseVisualStyleBackColor = true;
            // 
            // propertiesGrid
            // 
            propertiesGrid.CommandsVisibleIfAvailable = false;
            propertiesGrid.Dock = DockStyle.Fill;
            propertiesGrid.HelpVisible = false;
            propertiesGrid.Location = new Point(8, 8);
            propertiesGrid.Name = "propertiesGrid";
            propertiesGrid.PropertySort = PropertySort.NoSort;
            propertiesGrid.Size = new Size(320, 809);
            propertiesGrid.TabIndex = 0;
            propertiesGrid.ToolbarVisible = false;
            // 
            // linesTabPage
            // 
            linesTabPage.Controls.Add(dstvFileReader);
            linesTabPage.Location = new Point(4, 24);
            linesTabPage.Name = "linesTabPage";
            linesTabPage.Padding = new Padding(0);
            linesTabPage.Size = new Size(336, 825);
            linesTabPage.TabIndex = 1;
            linesTabPage.Text = "DSTV";
            linesTabPage.UseVisualStyleBackColor = true;
            // 
            // dstvFileReader
            // 
            dstvFileReader.Dock = DockStyle.Fill;
            dstvFileReader.Location = new Point(0, 0);
            dstvFileReader.Margin = new Padding(0);
            dstvFileReader.Name = "dstvFileReader";
            dstvFileReader.Size = new Size(336, 825);
            dstvFileReader.TabIndex = 0;
            // 
            // exportTabPage
            // 
            exportTabPage.Controls.Add(exportButtonsFlow);
            exportTabPage.Location = new Point(4, 24);
            exportTabPage.Name = "exportTabPage";
            exportTabPage.Padding = new Padding(8);
            exportTabPage.Size = new Size(336, 825);
            exportTabPage.TabIndex = 2;
            exportTabPage.Text = "Export";
            exportTabPage.UseVisualStyleBackColor = true;
            // 
            // exportButtonsFlow
            // 
            exportButtonsFlow.Controls.Add(exportSTLInlineButton);
            exportButtonsFlow.Controls.Add(exportSTEPInlineButton);
            exportButtonsFlow.Controls.Add(captureInlineButton);
            exportButtonsFlow.AutoScroll = true;
            exportButtonsFlow.Dock = DockStyle.Fill;
            exportButtonsFlow.FlowDirection = FlowDirection.TopDown;
            exportButtonsFlow.Location = new Point(8, 8);
            exportButtonsFlow.Margin = new Padding(0);
            exportButtonsFlow.Name = "exportButtonsFlow";
            exportButtonsFlow.Size = new Size(320, 809);
            exportButtonsFlow.TabIndex = 0;
            exportButtonsFlow.WrapContents = false;
            exportButtonsFlow.Resize += exportButtonsFlow_Resize;
            // 
            // exportSTLInlineButton
            // 
            exportSTLInlineButton.Location = new Point(3, 3);
            exportSTLInlineButton.Margin = new Padding(3, 3, 3, 12);
            exportSTLInlineButton.MinimumSize = new Size(140, 48);
            exportSTLInlineButton.Name = "exportSTLInlineButton";
            exportSTLInlineButton.Size = new Size(304, 50);
            exportSTLInlineButton.TabIndex = 0;
            exportSTLInlineButton.Text = "Validated STL (Beta)";
            exportSTLInlineButton.UseVisualStyleBackColor = true;
            exportSTLInlineButton.Click += exportSTLButton_Click;
            // 
            // exportSTEPInlineButton
            // 
            exportSTEPInlineButton.Location = new Point(3, 65);
            exportSTEPInlineButton.Margin = new Padding(3, 3, 3, 12);
            exportSTEPInlineButton.MinimumSize = new Size(140, 48);
            exportSTEPInlineButton.Name = "exportSTEPInlineButton";
            exportSTEPInlineButton.Size = new Size(304, 50);
            exportSTEPInlineButton.TabIndex = 1;
            exportSTEPInlineButton.Text = "Faceted STEP (Beta)";
            exportSTEPInlineButton.UseVisualStyleBackColor = true;
            exportSTEPInlineButton.Click += exportSTEPButton_Click;
            // 
            // captureInlineButton
            // 
            captureInlineButton.Location = new Point(3, 127);
            captureInlineButton.Margin = new Padding(3, 3, 3, 12);
            captureInlineButton.MinimumSize = new Size(140, 48);
            captureInlineButton.Name = "captureInlineButton";
            captureInlineButton.Size = new Size(304, 50);
            captureInlineButton.TabIndex = 2;
            captureInlineButton.Text = "Screenshot";
            captureInlineButton.UseVisualStyleBackColor = true;
            captureInlineButton.Click += printScreenButton_Click;
            // 
            // statusStrip
            // 
            statusStrip.Items.AddRange(new ToolStripItem[]
            {
                statusLabel,
                geometryProgressStatusLabel,
                geometryProgressBar,
                statusLifecycleLabel
            });
            statusStrip.Location = new Point(0, 878);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(1440, 22);
            statusStrip.TabIndex = 2;
            // 
            // statusLabel
            // 
            statusLabel.Name = "statusLabel";
            statusLabel.Spring = true;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.Size = new Size(219, 17);
            statusLabel.Text = "Ready. Press Ctrl+K for command search.";
            //
            // geometryProgressStatusLabel
            //
            geometryProgressStatusLabel.Name = "geometryProgressStatusLabel";
            geometryProgressStatusLabel.Size = new Size(108, 17);
            geometryProgressStatusLabel.Text = "Building geometry";
            geometryProgressStatusLabel.Visible = false;
            //
            // geometryProgressBar
            //
            geometryProgressBar.MarqueeAnimationSpeed = 24;
            geometryProgressBar.Name = "geometryProgressBar";
            geometryProgressBar.Size = new Size(160, 16);
            geometryProgressBar.Style = ProgressBarStyle.Marquee;
            geometryProgressBar.Visible = false;
            //
            // statusLifecycleLabel
            //
            statusLifecycleLabel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            statusLifecycleLabel.Name = "statusLifecycleLabel";
            statusLifecycleLabel.Size = new Size(127, 17);
            statusLifecycleLabel.Text = "STATE: NO DOCUMENT";
            // 
            // importFileDialog
            // 
            importFileDialog.Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*";
            importFileDialog.Multiselect = true;
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1440, 900);
            Controls.Add(mainLayout);
            KeyPreview = true;
            MinimumSize = new Size(1180, 700);
            Name = "MainForm";
            Text = "DSTVER";
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            KeyDown += MainForm_KeyDown;
            mainLayout.ResumeLayout(false);
            mainLayout.PerformLayout();
            splitWorkspace.Panel1.ResumeLayout(false);
            splitWorkspace.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitWorkspace).EndInit();
            splitWorkspace.ResumeLayout(false);
            leftPaneLayout.ResumeLayout(false);
            leftPaneLayout.PerformLayout();
            splitCenterRight.Panel1.ResumeLayout(false);
            splitCenterRight.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitCenterRight).EndInit();
            splitCenterRight.ResumeLayout(false);
            viewportHostPanel.ResumeLayout(false);
            viewportHudPanel.ResumeLayout(false);
            viewportHudPanel.PerformLayout();
            inspectorTabControl.ResumeLayout(false);
            headerTabPage.ResumeLayout(false);
            linesTabPage.ResumeLayout(false);
            exportTabPage.ResumeLayout(false);
            exportButtonsFlow.ResumeLayout(false);
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private ToolStrip commandStrip;
        private TableLayoutPanel mainLayout;
        private SplitContainer splitWorkspace;
        private TableLayoutPanel leftPaneLayout;
        private Label projectLabel;
        private TreeView projectTreeView;
        private Label queueLabel;
        private ListBox importQueueListBox;
        private SplitContainer splitCenterRight;
        private Panel viewportHostPanel;
        private OpenTK.GLControl.GLControl glControl;
        private Panel viewportHudPanel;
        private Label hudViewLabel;
        private Label hudZoomLabel;
        private Label hudSelectionLabel;
        private Label hudStatusLabel;
        private TabControl inspectorTabControl;
        private TabPage headerTabPage;
        private PropertyGrid propertiesGrid;
        private TabPage linesTabPage;
        private DSTVFileReader dstvFileReader;
        private TabPage exportTabPage;
        private FlowLayoutPanel exportButtonsFlow;
        private Button exportSTLInlineButton;
        private Button exportSTEPInlineButton;
        private Button captureInlineButton;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private ToolStripStatusLabel geometryProgressStatusLabel;
        private ToolStripProgressBar geometryProgressBar;
        private ToolStripStatusLabel statusLifecycleLabel;
        private OpenFileDialog importFileDialog;
        private ToolTip inlineToolTip;
    }
}

