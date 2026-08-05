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
            commandStrip = new ModernCommandBar();
            mainLayout = new TableLayoutPanel();
            splitWorkspace = new AntdUI.Splitter();
            leftPaneLayout = new TableLayoutPanel();
            projectLabel = new Label();
            projectTreeView = new ProjectExplorerTree();
            queueLabel = new Label();
            importQueueListBox = new AntdUI.Tree();
            splitCenterRight = new AntdUI.Splitter();
            viewportHostPanel = new Panel();
            glControl = new OpenTK.GLControl.GLControl();
            orientationFaceLabel = new Label();
            viewportHudPanel = new Panel();
            hudViewLabel = new Label();
            hudZoomLabel = new Label();
            hudSelectionLabel = new Label();
            hudStatusLabel = new Label();
            inspectorTabControl = new AntdUI.Tabs();
            headerTabPage = new AntdUI.TabPage();
            propertiesGrid = new AntdUI.Table();
            linesTabPage = new AntdUI.TabPage();
            dstvFileReader = new DSTVFileReader();
            exportTabPage = new AntdUI.TabPage();
            exportButtonsFlow = new FlowLayoutPanel();
            exportSTLInlineButton = new AntdUI.Button();
            exportSTLDescriptionLabel = new Label();
            exportSTEPInlineButton = new AntdUI.Button();
            exportSTEPDescriptionLabel = new Label();
            captureInlineButton = new AntdUI.Button();
            captureDescriptionLabel = new Label();
            statusBar = new ModernStatusBar();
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
            SuspendLayout();
            //
            // commandStrip
            // 
            commandStrip.AutoSize = false;
            commandStrip.Dock = DockStyle.Fill;
            commandStrip.Location = new Point(0, 0);
            commandStrip.Name = "commandStrip";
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
            mainLayout.Controls.Add(statusBar, 0, 2);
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
            projectTreeView.BlockNode = true;
            projectTreeView.EmptyText = "Open or drop NC1 files";
            projectTreeView.Location = new Point(8, 31);
            projectTreeView.Margin = new Padding(8, 4, 8, 8);
            projectTreeView.Name = "projectTreeView";
            projectTreeView.Size = new Size(244, 531);
            projectTreeView.TabIndex = 1;
            projectTreeView.SelectChanged += (_, _) => projectTreeView_AfterSelect();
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
            importQueueListBox.BlockNode = true;
            importQueueListBox.EmptyText = "Imported files appear here";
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
            viewportHostPanel.Controls.Add(orientationFaceLabel);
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
            // orientationFaceLabel
            //
            orientationFaceLabel.AutoEllipsis = true;
            orientationFaceLabel.AutoSize = false;
            orientationFaceLabel.Location = new Point(676, 188);
            orientationFaceLabel.Name = "orientationFaceLabel";
            orientationFaceLabel.Padding = new Padding(6, 3, 6, 3);
            orientationFaceLabel.Size = new Size(132, 28);
            orientationFaceLabel.TabIndex = 2;
            orientationFaceLabel.Text = "Viewing: Front";
            orientationFaceLabel.TextAlign = ContentAlignment.MiddleCenter;
            orientationFaceLabel.Visible = false;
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
            inspectorTabControl.Pages.Add(headerTabPage);
            inspectorTabControl.Pages.Add(linesTabPage);
            inspectorTabControl.Pages.Add(exportTabPage);
            inspectorTabControl.Dock = DockStyle.Fill;
            inspectorTabControl.Location = new Point(0, 0);
            inspectorTabControl.Margin = new Padding(0);
            inspectorTabControl.Name = "inspectorTabControl";
            inspectorTabControl.SelectedIndex = 0;
            inspectorTabControl.Size = new Size(344, 853);
            inspectorTabControl.TabIndex = 0;
            inspectorTabControl.SelectedIndexChanged += (sender, _) => inspectorTabControl_SelectedIndexChanged(sender, EventArgs.Empty);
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
            // 
            // propertiesGrid
            // 
            propertiesGrid.Columns.Add(new AntdUI.Column("Field", "Field") { Width = "40%" });
            propertiesGrid.Columns.Add(new AntdUI.Column("Value", "Value") { Width = "60%" });
            propertiesGrid.Dock = DockStyle.Fill;
            propertiesGrid.EmptyText = "No part selected";
            propertiesGrid.FixedHeader = true;
            propertiesGrid.Location = new Point(8, 8);
            propertiesGrid.Name = "propertiesGrid";
            propertiesGrid.Size = new Size(320, 809);
            propertiesGrid.TabIndex = 0;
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
            // 
            // exportButtonsFlow
            // 
            exportButtonsFlow.Controls.Add(exportSTLInlineButton);
            exportButtonsFlow.Controls.Add(exportSTLDescriptionLabel);
            exportButtonsFlow.Controls.Add(exportSTEPInlineButton);
            exportButtonsFlow.Controls.Add(exportSTEPDescriptionLabel);
            exportButtonsFlow.Controls.Add(captureInlineButton);
            exportButtonsFlow.Controls.Add(captureDescriptionLabel);
            exportButtonsFlow.AutoScroll = false;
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
            exportSTLInlineButton.Text = "Export STL";
            exportSTLInlineButton.Click += exportSTLButton_Click;
            //
            // exportSTLDescriptionLabel
            //
            exportSTLDescriptionLabel.AutoSize = true;
            exportSTLDescriptionLabel.Margin = new Padding(4, 0, 4, 14);
            exportSTLDescriptionLabel.Text = "Topology-validated display mesh · millimetres";
            // 
            // exportSTEPInlineButton
            // 
            exportSTEPInlineButton.Location = new Point(3, 65);
            exportSTEPInlineButton.Margin = new Padding(3, 3, 3, 12);
            exportSTEPInlineButton.MinimumSize = new Size(140, 48);
            exportSTEPInlineButton.Name = "exportSTEPInlineButton";
            exportSTEPInlineButton.Size = new Size(304, 50);
            exportSTEPInlineButton.TabIndex = 1;
            exportSTEPInlineButton.Text = "Export STEP";
            exportSTEPInlineButton.Click += exportSTEPButton_Click;
            //
            // exportSTEPDescriptionLabel
            //
            exportSTEPDescriptionLabel.AutoSize = true;
            exportSTEPDescriptionLabel.Margin = new Padding(4, 0, 4, 14);
            exportSTEPDescriptionLabel.Text = "Faceted AP203 solid · polygonal curves";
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
            captureInlineButton.Click += printScreenButton_Click;
            //
            // captureDescriptionLabel
            //
            captureDescriptionLabel.AutoSize = true;
            captureDescriptionLabel.Margin = new Padding(4, 0, 4, 14);
            captureDescriptionLabel.Text = "Capture the current viewport";
            //
            // statusBar
            //
            statusBar.Location = new Point(0, 868);
            statusBar.Name = "statusBar";
            statusBar.Size = new Size(1440, 32);
            statusBar.TabIndex = 2;
            // 
            // importFileDialog
            // 
            importFileDialog.Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*";
            importFileDialog.Multiselect = true;
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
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
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private ModernCommandBar commandStrip;
        private TableLayoutPanel mainLayout;
        private AntdUI.Splitter splitWorkspace;
        private TableLayoutPanel leftPaneLayout;
        private Label projectLabel;
        private ProjectExplorerTree projectTreeView;
        private Label queueLabel;
        private AntdUI.Tree importQueueListBox;
        private AntdUI.Splitter splitCenterRight;
        private Panel viewportHostPanel;
        private OpenTK.GLControl.GLControl glControl;
        private Label orientationFaceLabel;
        private Panel viewportHudPanel;
        private Label hudViewLabel;
        private Label hudZoomLabel;
        private Label hudSelectionLabel;
        private Label hudStatusLabel;
        private AntdUI.Tabs inspectorTabControl;
        private AntdUI.TabPage headerTabPage;
        private AntdUI.Table propertiesGrid;
        private AntdUI.TabPage linesTabPage;
        private DSTVFileReader dstvFileReader;
        private AntdUI.TabPage exportTabPage;
        private FlowLayoutPanel exportButtonsFlow;
        private AntdUI.Button exportSTLInlineButton;
        private Label exportSTLDescriptionLabel;
        private AntdUI.Button exportSTEPInlineButton;
        private Label exportSTEPDescriptionLabel;
        private AntdUI.Button captureInlineButton;
        private Label captureDescriptionLabel;
        private ModernStatusBar statusBar;
        private OpenFileDialog importFileDialog;
        private ToolTip inlineToolTip;
    }
}

