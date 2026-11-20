using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;
using DSTVER.Core.Export;
using DSTVER.Core.Rendering;

namespace DSTVER.UI.Forms
{
    public partial class SettingsForm : Form
    {
        internal static readonly Size DefaultLogicalClientSize = new(1290, 1020);

        private static readonly string[] ThemeChoices = ["System", "Light", "Dark"];
        private static readonly string[] DensityChoices = ["Comfortable", "Compact"];
        private static readonly string[] IconDisplayChoices = ["None", "Small", "Large"];
        private static readonly string[] OrientationWidgetSizeChoices =
            Enumerable.Range(
                    OrientationWidgetPresentation.MinimumSizeLevel,
                    OrientationWidgetPresentation.MaximumSizeLevel -
                    OrientationWidgetPresentation.MinimumSizeLevel + 1)
                .Select(value => value.ToString())
                .ToArray();
        private static readonly string[] OrientationWidgetChoices =
        [
            OrientationWidgetPresentation.ClassicSettingValue,
            OrientationWidgetPresentation.DirectionalArrowsSettingValue
        ];

        private readonly AppSettings appSettings;
        private readonly string iniFilePath;
        private readonly AntdUI.Tabs tabs;
        private readonly AntdUI.Select themeModeCombo;
        private readonly AntdUI.Select viewportBackgroundCombo;
        private readonly AntdUI.Input accentColorTextBox;
        private readonly AntdUI.ColorPicker accentPicker;
        private readonly AntdUI.Select densityCombo;
        private readonly AntdUI.Select fontSizeCombo;
        private readonly AntdUI.Select iconDisplayCombo;
        private readonly AntdUI.Select orientationWidgetCombo;
        private readonly AntdUI.Select orientationWidgetSizeCombo;
        private readonly AntdUI.Checkbox showFaceCheckBox;
        private readonly TableLayoutPanel rootLayout;
        private readonly TableLayoutPanel appearanceLayout;
        private readonly TableLayoutPanel pathsLayout;
        private readonly TableLayoutPanel exportLayout;
        private readonly AntdUI.TabPage appearanceTab;
        private readonly AntdUI.TabPage pathsTab;
        private readonly AntdUI.TabPage exportTab;
        private readonly AntdUI.TabPage optionsTab;
        private readonly FlowLayoutPanel previewLayout;
        private readonly FlowLayoutPanel optionsLayout;
        private readonly Panel footerPanel;
        private readonly FlowLayoutPanel footerFlow;
        private readonly Panel previewPanel;
        private readonly Label previewHeader;
        private readonly Label previewBody;
        private readonly AntdUI.Input previewInput;
        private readonly AntdUI.Checkbox previewCheck;
        private readonly AntdUI.Button previewButton;
        private readonly AntdUI.Input importPathTextBox;
        private readonly AntdUI.Input partsPathTextBox;
        private readonly AntdUI.Input stlPathTextBox;
        private readonly AntdUI.Input stepPathTextBox;
        private readonly AntdUI.Select screenshotFormatCombo;
        private readonly AntdUI.Select screenshotNamingMaskCombo;
        private readonly AntdUI.Select stlNamingMaskCombo;
        private readonly AntdUI.Select stepNamingMaskCombo;
        private readonly Label screenshotExportHeaderLabel;
        private readonly Label modelExportHeaderLabel;
        private readonly TableLayoutPanel exportMaskHelpPanel;
        private readonly Label exportMaskHelpTitleLabel;
        private readonly Label exportMaskDescriptionLabel;
        private readonly AntdUI.Checkbox reverseScrollCheckBox;
        private readonly AntdUI.Checkbox showLineNumbersCheckBox;
        private readonly AntdUI.Checkbox showViewportLegendCheckBox;
        private readonly AntdUI.Checkbox sortGroupByFieldsCheckBox;
        private readonly AntdUI.Checkbox processAllPartsOnImportCheckBox;
        private readonly Label shortcutsLabel;
        private readonly Label preRenderDescriptionLabel;
        private readonly ToolTip settingsToolTip;
        private readonly AntdUI.Button saveButton;
        private readonly AntdUI.Button cancelButton;
        private readonly SettingsMouseWheelRouter settingsMouseWheelRouter;
        private bool wheelRouterRegistered;
        private int wheelDeltaRemainder;
        private AntdUI.TabPage? wheelRemainderPage;

        public SettingsForm(AppSettings settings, string iniPath)
        {
            appSettings = settings;
            iniFilePath = iniPath;
            settingsMouseWheelRouter = new SettingsMouseWheelRouter(this);
            settingsToolTip = new ToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 350,
                ReshowDelay = 100,
                ShowAlways = true
            };

            Text = "Settings";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            SizeGripStyle = SizeGripStyle.Auto;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = DefaultLogicalClientSize;
            MinimumSize = new Size(760, 640);

            rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f));
            Controls.Add(rootLayout);

            tabs = new AntdUI.Tabs
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(8),
                Gap = 8
            };
            appearanceTab = CreateScrollableTabPage("Appearance");
            pathsTab = CreateScrollableTabPage("Paths");
            exportTab = CreateScrollableTabPage("Export");
            optionsTab = CreateScrollableTabPage("Options");
            tabs.Pages.Add(appearanceTab);
            tabs.Pages.Add(pathsTab);
            tabs.Pages.Add(exportTab);
            tabs.Pages.Add(optionsTab);
            rootLayout.Controls.Add(tabs, 0, 0);

            footerPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 62,
                Padding = new Padding(12, 10, 12, 12),
                Margin = Padding.Empty
            };
            footerFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = Padding.Empty
            };
            saveButton = new AntdUI.Button
            {
                Text = "Save",
                Size = new Size(104, 38),
                Type = AntdUI.TTypeMini.Primary,
                DialogResult = DialogResult.OK,
                Radius = 6,
                Margin = Padding.Empty
            };
            cancelButton = new AntdUI.Button
            {
                Text = "Cancel",
                Size = new Size(104, 38),
                DialogResult = DialogResult.Cancel,
                Radius = 6,
                Margin = new Padding(0, 0, 8, 0)
            };
            saveButton.Click += SaveButton_Click;
            footerFlow.Controls.Add(saveButton);
            footerFlow.Controls.Add(cancelButton);
            footerPanel.Controls.Add(footerFlow);
            rootLayout.Controls.Add(footerPanel, 0, 1);
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            appearanceLayout = CreateFormLayout(rowCount: 11, fillLastRow: false);
            appearanceLayout.Dock = DockStyle.Top;
            appearanceTab.Controls.Add(appearanceLayout);
            themeModeCombo = CreateSelect(ThemeChoices);
            viewportBackgroundCombo = CreateSelect(ViewportBackgroundSettings.Choices);
            accentColorTextBox = CreateInput("#007ACC");
            accentPicker = new AntdUI.ColorPicker { Dock = DockStyle.Fill, Margin = new Padding(4), Radius = 6 };
            densityCombo = CreateSelect(DensityChoices);
            fontSizeCombo = CreateSelect(Enumerable.Range(8, 11).Select(value => value.ToString()).ToArray());
            iconDisplayCombo = CreateSelect(IconDisplayChoices);
            orientationWidgetCombo = CreateSelect(OrientationWidgetChoices);
            orientationWidgetSizeCombo = CreateSelect(OrientationWidgetSizeChoices);
            showFaceCheckBox = CreateCheckbox("Show nearest face while orbiting");
            showFaceCheckBox.Anchor = AnchorStyles.Left;
            showFaceCheckBox.Margin = new Padding(4);
            themeModeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            viewportBackgroundCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            densityCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            fontSizeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            iconDisplayCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            orientationWidgetCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            orientationWidgetSizeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            showFaceCheckBox.CheckedChanged += (_, _) => ApplyPreview();
            accentColorTextBox.TextChanged += (_, _) => SyncAccentAndPreview(fromPicker: false);
            accentPicker.ValueChanged += (_, _) => SyncAccentAndPreview(fromPicker: true);

            previewPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(16),
                Margin = new Padding(4, 8, 4, 4)
            };
            previewHeader = new Label { Text = "Component preview", AutoSize = true };
            previewBody = new Label { Text = "Sample controls on the selected viewport background.", AutoSize = true };
            previewInput = CreateInput("Sample part name");
            previewInput.Text = "W12×26 - BEAM-104";
            previewInput.Dock = DockStyle.None;
            previewInput.Size = new Size(320, 36);
            previewCheck = new AntdUI.Checkbox { Text = "Show viewport overlays", Checked = true, AutoSize = true };
            previewButton = new AntdUI.Button { Text = "Preview accent", Type = AntdUI.TTypeMini.Primary, Size = new Size(150, 38), Radius = 6 };
            previewLayout = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                AutoScroll = false,
                Padding = Padding.Empty
            };
            previewHeader.Margin = new Padding(0, 0, 0, 6);
            previewBody.Margin = new Padding(0, 0, 0, 12);
            previewInput.Margin = new Padding(0, 0, 0, 10);
            previewCheck.Margin = new Padding(0, 0, 0, 12);
            previewButton.Click += (_, _) => previewCheck.Checked = !previewCheck.Checked;
            previewButton.AccessibleDescription = "Sample accent button. Toggles the preview checkbox.";
            previewLayout.Controls.Add(previewHeader);
            previewLayout.Controls.Add(previewBody);
            previewLayout.Controls.Add(previewInput);
            previewLayout.Controls.Add(previewCheck);
            previewLayout.Controls.Add(previewButton);
            previewPanel.Controls.Add(previewLayout);

            AddFormRow(appearanceLayout, 0, "Theme mode", themeModeCombo, span: 2);
            AddFormRow(appearanceLayout, 1, "Viewport background", viewportBackgroundCombo, span: 2);
            AddFormRow(appearanceLayout, 2, "Accent color", accentColorTextBox, accentPicker);
            AddFormRow(appearanceLayout, 3, "UI density", densityCombo, span: 2);
            AddFormRow(appearanceLayout, 4, "Font size", fontSizeCombo, span: 2);
            AddFormRow(appearanceLayout, 5, "Command icons", iconDisplayCombo, span: 2);
            AddFormRow(appearanceLayout, 6, "Orientation widget", orientationWidgetCombo, span: 2);
            AddFormRow(appearanceLayout, 7, "Widget size (1-5)", orientationWidgetSizeCombo, span: 2);
            AddFormRow(appearanceLayout, 8, "Face indicator", showFaceCheckBox, span: 2);
            appearanceLayout.Controls.Add(CreateLabel("Live preview"), 0, 9);
            appearanceLayout.Controls.Add(previewPanel, 0, 10);
            appearanceLayout.SetColumnSpan(previewPanel, 3);

            const string orientationWidgetToolTip =
                "Classic keeps the current clickable colored cube. Directional Arrows shows " +
                "display-only model-space X/Y/Z arrows; switch back to Classic to click a face.";
            settingsToolTip.SetToolTip(orientationWidgetCombo, orientationWidgetToolTip);
            orientationWidgetCombo.AccessibleName = "Orientation widget";
            orientationWidgetCombo.AccessibleDescription = orientationWidgetToolTip;
            const string orientationWidgetSizeToolTip =
                "Scales the orientation widget from 1 (smallest) to 5 (largest). Level 3 is the original size.";
            settingsToolTip.SetToolTip(orientationWidgetSizeCombo, orientationWidgetSizeToolTip);
            orientationWidgetSizeCombo.AccessibleName = "Orientation widget size";
            orientationWidgetSizeCombo.AccessibleDescription = orientationWidgetSizeToolTip;
            const string faceIndicatorToolTip =
                "Adds the nearest Front, Back, Left, Right, Top, or Bottom face to the viewport HUD.";
            settingsToolTip.SetToolTip(showFaceCheckBox, faceIndicatorToolTip);
            showFaceCheckBox.AccessibleDescription = faceIndicatorToolTip;

            pathsLayout = CreateFormLayout(rowCount: 4, fillLastRow: false);
            pathsLayout.Dock = DockStyle.Top;
            pathsLayout.AutoSize = true;
            pathsTab.Controls.Add(pathsLayout);
            importPathTextBox = CreateInput("Folder containing NC1 files");
            partsPathTextBox = CreateInput("Parts-list folder");
            stlPathTextBox = CreateInput("Default STL export folder");
            stepPathTextBox = CreateInput("Default STEP export folder");
            var browseImportButton = CreateSecondaryButton("Browse…");
            var browsePartsButton = CreateSecondaryButton("Browse…");
            var browseStlButton = CreateSecondaryButton("Browse…");
            var browseStepButton = CreateSecondaryButton("Browse…");
            browseImportButton.Click += (_, _) => BrowseFolderInto(importPathTextBox, "Select Import Path");
            browsePartsButton.Click += (_, _) => BrowseFolderInto(partsPathTextBox, "Select Parts Path");
            browseStlButton.Click += (_, _) => BrowseFolderInto(stlPathTextBox, "Select Default STL Export Folder");
            browseStepButton.Click += (_, _) => BrowseFolderInto(stepPathTextBox, "Select Default STEP Export Folder");
            AddFormRow(pathsLayout, 0, "Import path", importPathTextBox, browseImportButton);
            AddFormRow(pathsLayout, 1, "Parts path", partsPathTextBox, browsePartsButton);
            AddFormRow(pathsLayout, 2, "STL export path", stlPathTextBox, browseStlButton);
            AddFormRow(pathsLayout, 3, "STEP export path", stepPathTextBox, browseStepButton);

            exportLayout = CreateFormLayout(rowCount: 7, fillLastRow: false);
            exportLayout.Dock = DockStyle.Top;
            exportLayout.AutoSize = true;
            exportTab.Controls.Add(exportLayout);
            screenshotExportHeaderLabel = CreateSectionHeader("Screenshot exports");
            modelExportHeaderLabel = CreateSectionHeader("Display-model exports");
            screenshotFormatCombo = CreateSelect(ScreenshotExportSettings.FormatChoices);
            screenshotNamingMaskCombo = CreateSelect(ExportFileNaming.ScreenshotMaskChoices);
            stlNamingMaskCombo = CreateSelect(ExportFileNaming.ModelMaskChoices);
            stepNamingMaskCombo = CreateSelect(ExportFileNaming.ModelMaskChoices);
            foreach (AntdUI.Select exportSelect in new[]
                     {
                         screenshotFormatCombo,
                         screenshotNamingMaskCombo,
                         stlNamingMaskCombo,
                         stepNamingMaskCombo
                     })
            {
                exportSelect.ReadOnly = false;
                exportSelect.ListAutoWidth = true;
                exportSelect.DropDownArrow = true;
                exportSelect.ClickSwitchDropdown = true;
                exportSelect.MaxCount = 12;
            }
            // AntdUI Select.List is a non-editable dropdown presentation. Naming
            // masks intentionally use the inherited Input editor instead: users
            // can type a custom mask, while AutoText still copies a clicked preset
            // into the editor. The screenshot format remains a finite list.
            screenshotFormatCombo.List = true;
            foreach (AntdUI.Select namingSelect in new[]
                     {
                         screenshotNamingMaskCombo,
                         stlNamingMaskCombo,
                         stepNamingMaskCombo
                     })
            {
                namingSelect.List = false;
                namingSelect.AutoText = true;
            }
            exportMaskHelpPanel = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                Dock = DockStyle.Top,
                Margin = new Padding(4, 12, 4, 8),
                Padding = new Padding(14, 12, 14, 12)
            };
            exportMaskHelpPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            exportMaskHelpPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            exportMaskHelpPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            exportMaskHelpTitleLabel = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8),
                Text = "Naming mask guide"
            };
            exportMaskDescriptionLabel = new Label
            {
                AutoSize = true,
                Margin = Padding.Empty,
                Text =
                    "Enter a naming pattern or choose a preset above. Tokens are replaced from the selected NC1 file when the Save dialog opens.\n\n" +
                    "FILE AND TIME\n" +
                    "{FILENAME} source filename  •  {DATE} yyyyMMdd  •  {TIME} HHmmss\n\n" +
                    "NC1 IDENTITY\n" +
                    "{ORDER} order  •  {DRAWING} drawing  •  {PHASE} phase  •  {PIECE} piece  •  {COMMENT} comment\n\n" +
                    "MATERIAL AND PROFILE\n" +
                    "{STEEL} quality  •  {QUANTITY} count  •  {PROFILE} profile  •  {PROFILE_CODE} profile code\n\n" +
                    "DIMENSIONS AND PROPERTIES\n" +
                    "{LENGTH}  •  {PROFILE_HEIGHT}  •  {FLANGE_WIDTH}  •  {FLANGE_THICKNESS}  •  {WEB_THICKNESS}\n" +
                    "{RADIUS}  •  {WEIGHT_PER_METER}  •  {PAINT_SURFACE_PER_METER}\n" +
                    "{WEB_START_CUT}  •  {WEB_END_CUT}  •  {FLANGE_START_CUT}  •  {FLANGE_END_CUT}\n\n" +
                    "ADDITIONAL HEADER TEXT\n" +
                    "{START}  •  {TEXT_1}  •  {TEXT_2}  •  {TEXT_3}  •  {TEXT_4}\n\n" +
                    "Blank header values become NA. Unsafe filename characters are replaced. " +
                    "DSTVER always adds the required validated-beta STL or faceted-beta STEP/STP suffix and extension."
            };
            exportMaskDescriptionLabel.AccessibleName = "Export naming mask information";
            exportMaskHelpPanel.Controls.Add(exportMaskHelpTitleLabel, 0, 0);
            exportMaskHelpPanel.Controls.Add(exportMaskDescriptionLabel, 0, 1);
            exportLayout.Controls.Add(screenshotExportHeaderLabel, 0, 0);
            exportLayout.SetColumnSpan(screenshotExportHeaderLabel, 3);
            AddFormRow(exportLayout, 1, "Default file type", screenshotFormatCombo, span: 2);
            AddFormRow(exportLayout, 2, "Screenshot naming", screenshotNamingMaskCombo, span: 2);
            exportLayout.Controls.Add(modelExportHeaderLabel, 0, 3);
            exportLayout.SetColumnSpan(modelExportHeaderLabel, 3);
            AddFormRow(exportLayout, 4, "STL naming", stlNamingMaskCombo, span: 2);
            AddFormRow(exportLayout, 5, "STEP / STP naming", stepNamingMaskCombo, span: 2);
            exportLayout.Controls.Add(exportMaskHelpPanel, 0, 6);
            exportLayout.SetColumnSpan(exportMaskHelpPanel, 3);

            const string namingMaskToolTip =
                "Enter a custom filename pattern or choose a preset. Include at least one token " +
                "from the guide; folder separators, line breaks, malformed braces, and unknown " +
                "tokens are rejected.";
            screenshotFormatCombo.AccessibleName = "Default screenshot file type";
            const string screenshotFormatToolTip =
                "Sets the PNG, JPEG, or BMP type proposed by the screenshot save dialog.";
            screenshotFormatCombo.AccessibleDescription = screenshotFormatToolTip;
            settingsToolTip.SetToolTip(screenshotFormatCombo, screenshotFormatToolTip);
            screenshotNamingMaskCombo.AccessibleName = "Screenshot naming pattern";
            stlNamingMaskCombo.AccessibleName = "STL naming pattern";
            stepNamingMaskCombo.AccessibleName = "STEP and STP naming pattern";
            foreach (AntdUI.Select namingSelect in new[]
                     {
                         screenshotNamingMaskCombo,
                         stlNamingMaskCombo,
                         stepNamingMaskCombo
                     })
            {
                settingsToolTip.SetToolTip(namingSelect, namingMaskToolTip);
                namingSelect.AccessibleDescription = namingMaskToolTip;
            }

            optionsLayout = CreateOptionsLayout();
            optionsTab.Controls.Add(optionsLayout);
            reverseScrollCheckBox = CreateCheckbox("Reverse scroll wheel for zoom");
            showLineNumbersCheckBox = CreateCheckbox("Show line numbers in DSTV inspector");
            showViewportLegendCheckBox = CreateCheckbox("Show legend in viewport");
            sortGroupByFieldsCheckBox = CreateCheckbox("Sort Group By Fields");
            optionsLayout.Controls.Add(reverseScrollCheckBox);
            optionsLayout.Controls.Add(showLineNumbersCheckBox);
            optionsLayout.Controls.Add(showViewportLegendCheckBox);
            optionsLayout.Controls.Add(sortGroupByFieldsCheckBox);
            const string viewportLegendToolTip =
                "Shows or hides the upper-left viewport legend containing View, Mode, Overlay, " +
                "Distance, Selection, and State. This does not change the model, contour overlays, " +
                "markings, orientation widget, or footer status.";
            settingsToolTip.SetToolTip(showViewportLegendCheckBox, viewportLegendToolTip);
            showViewportLegendCheckBox.AccessibleDescription = viewportLegendToolTip;
            const string sortGroupByFieldsToolTip =
                "When Workspace Parts is grouped, applies the current ascending or descending " +
                "direction to group headers as well as the parts. Leave this off to keep group " +
                "headers in ascending order.";
            sortGroupByFieldsCheckBox.AccessibleName = "Sort Group By Fields";
            settingsToolTip.SetToolTip(sortGroupByFieldsCheckBox, sortGroupByFieldsToolTip);
            sortGroupByFieldsCheckBox.AccessibleDescription = sortGroupByFieldsToolTip;

            shortcutsLabel = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 14, 0, 0),
                Text = "Shortcuts: Ctrl+O Open Files  ·  Ctrl+K Command Search  ·  F12 Screenshot"
            };
            processAllPartsOnImportCheckBox = CreateCheckbox("Pre-render all imported parts");
            optionsLayout.Controls.Add(processAllPartsOnImportCheckBox);
            preRenderDescriptionLabel = new Label
            {
                AutoSize = true,
                Margin = new Padding(24, 0, 0, 12),
                Text = "ⓘ  Processes each part sequentially in the background without changing your selection. " +
                       "Progress stays visible in the footer, and completed results remain available while the files are loaded."
            };
            preRenderDescriptionLabel.AccessibleName = "Information: Pre-render behavior";
            optionsLayout.Controls.Add(preRenderDescriptionLabel);
            const string preRenderToolTip =
                "Pre-render every part sequentially in the background without changing your selection. " +
                "The footer reports progress, and completed results remain available while the files are loaded. " +
                "Memory use grows with the number and complexity of retained processed parts.";
            settingsToolTip.SetToolTip(processAllPartsOnImportCheckBox, preRenderToolTip);
            processAllPartsOnImportCheckBox.AccessibleDescription = preRenderToolTip;
            optionsLayout.Controls.Add(shortcutsLabel);

            LoadCurrentSettingsIntoControls();
            ApplyThemeFromSettings();
            NativeWindowTheme.TrackSystemTheme(this, BuildPreviewSettings, ApplyPreview);
            ApplyPreview();
            tabs.Resize += (_, _) =>
                UpdateResponsiveLayout(ThemeManager.GetContext(BuildPreviewSettings()));
            Resize += (_, _) =>
                UpdateResponsiveLayout(ThemeManager.GetContext(BuildPreviewSettings()));
            // Clamp the larger default before the first paint so smaller displays do not see
            // an oversized dialog briefly jump into place.
            Load += (_, _) => ConstrainSettingsDialogToWorkingArea();
            DpiChanged += (_, _) =>
            {
                ApplyPreview();
                if (IsHandleCreated && !IsDisposed)
                {
                    BeginInvoke(new Action(ConstrainSettingsDialogToWorkingArea));
                }
            };
            FormClosed += (_, _) =>
            {
                settingsToolTip.Dispose();
                ThemeManager.ConfigureAntdUi(ThemeManager.GetContext(appSettings));
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!wheelRouterRegistered)
            {
                Application.AddMessageFilter(settingsMouseWheelRouter);
                wheelRouterRegistered = true;
            }
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (wheelRouterRegistered)
            {
                Application.RemoveMessageFilter(settingsMouseWheelRouter);
                wheelRouterRegistered = false;
            }

            base.OnHandleDestroyed(e);
        }

        internal bool RouteSettingsMouseWheel(Control? target, int wheelDelta)
        {
            if (!IsSettingsControl(target))
            {
                return false;
            }

            ScrollSelectedSettingsPage(wheelDelta);
            return true;
        }

        private bool IsSettingsControl(Control? target)
        {
            for (Control? current = target; current is not null; current = current.Parent)
            {
                if (ReferenceEquals(current, this))
                {
                    return true;
                }
            }

            return false;
        }

        private void ScrollSelectedSettingsPage(int wheelDelta)
        {
            AntdUI.TabPage? page = tabs.SelectedTab;
            if (page is null || !page.AutoScroll)
            {
                return;
            }

            if (!ReferenceEquals(page, wheelRemainderPage))
            {
                wheelRemainderPage = page;
                wheelDeltaRemainder = 0;
            }

            int completeWheelDelta = ConsumeCompleteWheelDelta(
                wheelDelta,
                ref wheelDeltaRemainder);
            if (completeWheelDelta == 0)
            {
                return;
            }

            page.PerformLayout();
            int currentOffset = Math.Max(0, -page.AutoScrollPosition.Y);
            int contentHeight = Math.Max(
                page.AutoScrollMinSize.Height,
                page.DisplayRectangle.Height);
            int maximumOffset = Math.Max(0, contentHeight - page.ClientSize.Height);
            int nextOffset = CalculateSettingsScrollOffset(
                currentOffset,
                completeWheelDelta,
                maximumOffset,
                SystemInformation.MouseWheelScrollLines,
                Math.Max(1, Font.Height),
                Math.Max(1, page.ClientSize.Height));
            if (nextOffset == currentOffset)
            {
                return;
            }

            page.AutoScrollPosition = new Point(
                Math.Max(0, -page.AutoScrollPosition.X),
                nextOffset);
        }

        internal static int ConsumeCompleteWheelDelta(int wheelDelta, ref int remainder)
        {
            const int wheelDeltaPerNotch = 120;
            long combined = (long)remainder + wheelDelta;
            long completeNotches = combined / wheelDeltaPerNotch;
            remainder = (int)(combined % wheelDeltaPerNotch);
            return (int)(completeNotches * wheelDeltaPerNotch);
        }

        internal static int CalculateSettingsScrollOffset(
            int currentOffset,
            int wheelDelta,
            int maximumOffset,
            int mouseWheelScrollLines,
            int lineHeight,
            int viewportHeight)
        {
            int maximum = Math.Max(0, maximumOffset);
            int current = Math.Clamp(currentOffset, 0, maximum);
            if (wheelDelta == 0 || maximum == 0 || mouseWheelScrollLines == 0)
            {
                return current;
            }

            long notchCount = Math.Max(
                1L,
                (Math.Abs((long)wheelDelta) + 119L) / 120L);
            long distancePerNotch = mouseWheelScrollLines < 0
                ? Math.Max(1, viewportHeight)
                : (long)Math.Max(1, mouseWheelScrollLines) * Math.Max(1, lineHeight);
            long signedDistance = wheelDelta > 0
                ? -distancePerNotch * notchCount
                : distancePerNotch * notchCount;
            return (int)Math.Clamp((long)current + signedDistance, 0L, maximum);
        }

        private void LoadCurrentSettingsIntoControls()
        {
            SelectValue(themeModeCombo, ThemeChoices, appSettings.ThemeMode, fallbackIndex: 0);
            SelectValue(
                viewportBackgroundCombo,
                ViewportBackgroundSettings.Choices,
                appSettings.ViewportBackground,
                fallbackIndex: 0);
            accentColorTextBox.Text = appSettings.AccentColor;
            if (ThemeManager.TryParseHexColor(appSettings.AccentColor, out Color accent)) accentPicker.Value = accent;
            SelectValue(densityCombo, DensityChoices, appSettings.UiDensity, fallbackIndex: 0);
            SelectValue(fontSizeCombo, Enumerable.Range(8, 11).Select(value => value.ToString()).ToArray(), appSettings.FontSize.ToString(), fallbackIndex: 2);
            SelectValue(
                iconDisplayCombo,
                IconDisplayChoices,
                appSettings.CommandIconDisplay.ToString(),
                fallbackIndex: 2);
            SelectValue(
                orientationWidgetCombo,
                OrientationWidgetChoices,
                appSettings.RenderCubeMode,
                fallbackIndex: 0);
            SelectValue(
                orientationWidgetSizeCombo,
                OrientationWidgetSizeChoices,
                appSettings.OrientationWidgetSize.ToString(),
                fallbackIndex: OrientationWidgetPresentation.DefaultSizeLevel -
                    OrientationWidgetPresentation.MinimumSizeLevel);
            showFaceCheckBox.Checked = appSettings.ShowFace;
            importPathTextBox.Text = appSettings.ImportPath;
            partsPathTextBox.Text = appSettings.PartsPath;
            stlPathTextBox.Text = appSettings.StlPath;
            stepPathTextBox.Text = appSettings.StepPath;
            SelectValue(
                screenshotFormatCombo,
                ScreenshotExportSettings.FormatChoices,
                appSettings.ScreenshotFormat,
                fallbackIndex: 0);
            SelectEditableValue(
                screenshotNamingMaskCombo,
                ExportFileNaming.ScreenshotMaskChoices,
                appSettings.ScreenshotNamingMask,
                ExportFileNaming.DefaultScreenshotMask);
            SelectEditableValue(
                stlNamingMaskCombo,
                ExportFileNaming.ModelMaskChoices,
                appSettings.StlNamingMask,
                ExportFileNaming.DefaultModelMask);
            SelectEditableValue(
                stepNamingMaskCombo,
                ExportFileNaming.ModelMaskChoices,
                appSettings.StepNamingMask,
                ExportFileNaming.DefaultModelMask);
            reverseScrollCheckBox.Checked = appSettings.ReverseScrollWheel;
            showLineNumbersCheckBox.Checked = appSettings.ShowLineNumbers;
            showViewportLegendCheckBox.Checked = appSettings.ShowViewportLegend;
            sortGroupByFieldsCheckBox.Checked = appSettings.SortGroupByFields;
            processAllPartsOnImportCheckBox.Checked = appSettings.ProcessAllPartsOnImport;
        }

        private void SyncAccentAndPreview(bool fromPicker)
        {
            if (fromPicker)
            {
                string value = $"#{accentPicker.Value.R:X2}{accentPicker.Value.G:X2}{accentPicker.Value.B:X2}";
                if (!string.Equals(accentColorTextBox.Text, value, StringComparison.OrdinalIgnoreCase)) accentColorTextBox.Text = value;
            }
            else if (ThemeManager.TryParseHexColor(accentColorTextBox.Text, out Color color) && accentPicker.Value != color)
            {
                accentPicker.Value = color;
            }

            ApplyPreview();
        }

        private void BrowseFolderInto(AntdUI.Input box, string description)
        {
            using var folderDialog = new FolderBrowserDialog
            {
                Description = description,
                UseDescriptionForTitle = true
            };
            string requestedPath = box.Text?.Trim() ?? string.Empty;
            if (Directory.Exists(requestedPath))
            {
                folderDialog.SelectedPath = requestedPath;
            }

            if (folderDialog.ShowDialog(this) == DialogResult.OK)
            {
                box.Text = folderDialog.SelectedPath;
            }
        }

        private void ApplyPreview()
        {
            AppSettings previewSettings = BuildPreviewSettings();
            ThemeContext theme = ThemeManager.GetContext(previewSettings);
            ThemePalette palette = theme.Palette;
            bool compact = theme.Compact;
            ApplySettingsTheme(theme);
            UiStyler.ApplyCardStyle(previewPanel, palette, compact);
            previewPanel.BackColor = palette.ViewportBackground;
            previewLayout.BackColor = palette.ViewportBackground;
            Color previewTextColor = ThemeManager.GetReadableTextColor(palette.ViewportBackground);
            int previewPadding = ScaleLogical(theme.Compact ? 10 : 14);
            previewPanel.Padding = new Padding(previewPadding);
            int compactGap = ScaleLogical(theme.Compact ? 4 : 6);
            int comfortableGap = ScaleLogical(theme.Compact ? 7 : 10);
            previewHeader.Margin = new Padding(0, 0, 0, compactGap);
            previewBody.Margin = new Padding(0, 0, 0, comfortableGap);
            previewInput.Margin = new Padding(0, 0, 0, comfortableGap);
            previewCheck.Margin = new Padding(0, 0, 0, comfortableGap);
            previewHeader.BackColor = Color.Transparent;
            previewHeader.ForeColor = previewTextColor;
            previewBody.BackColor = Color.Transparent;
            previewBody.ForeColor = previewTextColor;
            previewHeader.Font = new Font(theme.FontFamilyName, theme.FontSize + 1f, FontStyle.Bold);
            previewBody.Font = theme.CreateFont();
            ApplyInputTheme(previewInput, palette, compact);
            ApplyCheckboxTheme(previewCheck, palette);
            previewCheck.ForeColor = previewTextColor;
            ApplyButtonTheme(previewButton, palette, compact, primary: true);
            int previewTextHeight = TextRenderer.MeasureText(
                "Ag",
                previewButton.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            bool previewHasIcon = BrandIconProvider.ApplyCommandIcon(
                previewButton,
                "settings",
                palette,
                previewSettings.CommandIconDisplay,
                previewTextHeight);
            previewButton.IconPosition = AntdUI.TAlignMini.Left;
            previewButton.IconGap = previewHasIcon ? 0.35f : 0f;
            int previewIconPixels = previewHasIcon
                ? IconDisplaySettings.CalculatePixelSize(
                    previewSettings.CommandIconDisplay,
                    previewTextHeight)
                : 0;
            int previewIconGap = previewHasIcon ? Math.Max(4, previewTextHeight / 3) : 0;
            previewButton.Width = Math.Max(
                ScaleLogical(150),
                TextRenderer.MeasureText(previewButton.Text, previewButton.Font).Width +
                previewIconPixels + previewIconGap + ScaleLogical(28));
            int previewControlHeight = CalculateSettingsControlHeight(
                previewTextHeight,
                theme.Compact,
                DeviceDpi);
            previewButton.Height = Math.Max(
                previewControlHeight,
                previewIconPixels + ScaleLogical(theme.Compact ? 12 : 16));
            UpdateResponsiveLayout(theme);
        }

        private AppSettings BuildPreviewSettings()
        {
            IconDisplayMode iconDisplay = IconDisplaySettings.TryParse(
                SelectedText(iconDisplayCombo, IconDisplaySettings.DefaultMode.ToString()),
                out IconDisplayMode parsedIconDisplay)
                ? parsedIconDisplay
                : IconDisplaySettings.DefaultMode;
            return new AppSettings
            {
                ThemeMode = SelectedText(themeModeCombo, "System"),
                AccentColor = accentColorTextBox.Text,
                ViewportBackground = SelectedText(
                    viewportBackgroundCombo,
                    ViewportBackgroundSettings.Default),
                UiDensity = SelectedText(densityCombo, "Comfortable"),
                FontSize = int.TryParse(SelectedText(fontSizeCombo, "10"), out int fontSize) ? fontSize : 10,
                CommandIconDisplay = iconDisplay,
                RenderCubeMode = SelectedText(
                    orientationWidgetCombo,
                    OrientationWidgetPresentation.ClassicSettingValue),
                OrientationWidgetSize = int.TryParse(
                    SelectedText(
                        orientationWidgetSizeCombo,
                        OrientationWidgetPresentation.DefaultSizeLevel.ToString()),
                    out int orientationWidgetSize)
                        ? OrientationWidgetPresentation.NormalizeSizeLevel(orientationWidgetSize)
                        : OrientationWidgetPresentation.DefaultSizeLevel,
                ShowFace = showFaceCheckBox.Checked,
                ShowViewportLegend = showViewportLegendCheckBox.Checked
            };
        }

        private void ApplyThemeFromSettings()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            ApplySettingsTheme(theme);
        }

        private void ApplySettingsTheme(ThemeContext theme)
        {
            ThemePalette palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            FontManager.ApplyGlobalFont(this, theme.CreateFont());
            UiStyler.ApplyTheme(this, palette, theme.Compact);

            tabs.Fill = palette.Accent;
            tabs.FillActive = palette.Pressed;
            tabs.FillHover = palette.Hover;
            tabs.ForeColor = palette.TextPrimary;
            tabs.Type = AntdUI.TabType.Line;
            foreach (AntdUI.Select select in new[]
                     {
                         themeModeCombo,
                         viewportBackgroundCombo,
                         densityCombo,
                         fontSizeCombo,
                         iconDisplayCombo,
                         orientationWidgetCombo,
                         orientationWidgetSizeCombo,
                         screenshotFormatCombo,
                         screenshotNamingMaskCombo,
                         stlNamingMaskCombo,
                         stepNamingMaskCombo
                     }) ApplyInputTheme(select, palette, theme.Compact);
            foreach (AntdUI.Input input in new[]
                     {
                         accentColorTextBox,
                         importPathTextBox,
                         partsPathTextBox,
                         stlPathTextBox,
                         stepPathTextBox
                     }) ApplyInputTheme(input, palette, theme.Compact);
            foreach (AntdUI.Checkbox checkbox in new[]
                     {
                         showFaceCheckBox,
                         reverseScrollCheckBox,
                         showLineNumbersCheckBox,
                         showViewportLegendCheckBox,
                         sortGroupByFieldsCheckBox,
                         processAllPartsOnImportCheckBox
                     })
            {
                ApplyCheckboxTheme(checkbox, palette);
            }
            screenshotExportHeaderLabel.ForeColor = palette.TextPrimary;
            modelExportHeaderLabel.ForeColor = palette.TextPrimary;
            UiStyler.ApplyCardStyle(exportMaskHelpPanel, palette, theme.Compact);
            exportMaskHelpTitleLabel.ForeColor = palette.TextPrimary;
            exportMaskDescriptionLabel.ForeColor = palette.TextMuted;
            ApplyButtonTheme(saveButton, palette, theme.Compact, primary: true);
            ApplyButtonTheme(cancelButton, palette, theme.Compact, primary: false);

            using Font layoutFont = theme.CreateFont();
            screenshotExportHeaderLabel.Font = new Font(
                layoutFont.FontFamily,
                layoutFont.SizeInPoints + 1f,
                FontStyle.Bold);
            modelExportHeaderLabel.Font = new Font(
                layoutFont.FontFamily,
                layoutFont.SizeInPoints + 1f,
                FontStyle.Bold);
            exportMaskHelpTitleLabel.Font = new Font(
                layoutFont.FontFamily,
                layoutFont.SizeInPoints,
                FontStyle.Bold);
            int textHeight = TextRenderer.MeasureText(
                "Ag",
                layoutFont,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int controlHeight = CalculateSettingsControlHeight(
                textHeight,
                theme.Compact,
                DeviceDpi);
            int fieldRowHeight = controlHeight + ScaleLogical(8);
            appearanceLayout.ColumnStyles[0].Width = Math.Max(
                ScaleLogical(160),
                TextRenderer.MeasureText("Viewport background", layoutFont).Width + ScaleLogical(32));
            for (int row = 0; row < appearanceLayout.RowCount - 1; row++)
            {
                appearanceLayout.RowStyles[row].SizeType = SizeType.Absolute;
                appearanceLayout.RowStyles[row].Height = fieldRowHeight;
            }
            int pathRowHeight = controlHeight + ScaleLogical(8);
            pathsLayout.ColumnStyles[0].Width = Math.Max(
                ScaleLogical(160),
                new[] { "Import path", "Parts path", "STL export path", "STEP export path" }
                    .Max(label => TextRenderer.MeasureText(label, layoutFont).Width) + ScaleLogical(32));
            pathsLayout.ColumnStyles[2].Width = Math.Max(
                ScaleLogical(116),
                TextRenderer.MeasureText("Browse…", layoutFont).Width + ScaleLogical(32));
            foreach (RowStyle rowStyle in pathsLayout.RowStyles)
            {
                rowStyle.SizeType = SizeType.Absolute;
                rowStyle.Height = pathRowHeight;
            }
            pathsLayout.Height = pathRowHeight * pathsLayout.RowCount;
            exportLayout.ColumnStyles[0].Width = Math.Max(
                ScaleLogical(180),
                new[] { "Default file type", "Screenshot naming", "STEP / STP naming" }
                    .Max(label => TextRenderer.MeasureText(label, layoutFont).Width) + ScaleLogical(32));
            for (int row = 0; row < exportLayout.RowCount; row++)
            {
                exportLayout.RowStyles[row].SizeType = SizeType.Absolute;
                exportLayout.RowStyles[row].Height = fieldRowHeight;
            }
            int buttonHeight = controlHeight;
            saveButton.Height = buttonHeight;
            cancelButton.Height = buttonHeight;
            int buttonHorizontalPadding = ScaleLogical(theme.Compact ? 24 : 30);
            saveButton.Width = Math.Max(
                ScaleLogical(96),
                TextRenderer.MeasureText(saveButton.Text, saveButton.Font).Width + buttonHorizontalPadding);
            cancelButton.Width = Math.Max(
                ScaleLogical(96),
                TextRenderer.MeasureText(cancelButton.Text, cancelButton.Font).Width + buttonHorizontalPadding);
            footerPanel.Padding = theme.Compact
                ? new Padding(ScaleLogical(10), ScaleLogical(6), ScaleLogical(10), ScaleLogical(6))
                : new Padding(ScaleLogical(12), ScaleLogical(9), ScaleLogical(12), ScaleLogical(10));
            int footerHeight = CalculateSettingsFooterHeight(buttonHeight, footerPanel.Padding);
            rootLayout.RowStyles[1].SizeType = SizeType.Absolute;
            rootLayout.RowStyles[1].Height = footerHeight;
            footerPanel.Height = footerHeight;
            previewInput.Height = controlHeight;
            previewButton.Height = buttonHeight;
            UpdateResponsiveLayout(theme);
        }

        private void UpdateResponsiveLayout(ThemeContext theme)
        {
            if (IsDisposed)
            {
                return;
            }

            int pagePadding = ScaleLogical(theme.Compact ? 10 : 16);
            foreach (AntdUI.TabPage page in new[]
                     {
                         appearanceTab,
                         pathsTab,
                         exportTab,
                         optionsTab
                     })
            {
                page.Padding = new Padding(pagePadding);
            }

            optionsLayout.Padding = new Padding(ScaleLogical(theme.Compact ? 2 : 4));

            int optionsTextWidth = CalculateWrappedContentWidth(
                GetLivePageWidth(optionsTab),
                optionsTab.Padding.Horizontal,
                optionsLayout.Padding.Horizontal,
                shortcutsLabel.Margin.Horizontal,
                SystemInformation.VerticalScrollBarWidth);
            shortcutsLabel.MaximumSize = new Size(optionsTextWidth, 0);
            preRenderDescriptionLabel.MaximumSize = new Size(
                Math.Max(
                    ScaleLogical(180),
                    optionsTextWidth - preRenderDescriptionLabel.Margin.Horizontal),
                0);

            int exportTextWidth = CalculateWrappedContentWidth(
                GetLivePageWidth(exportTab),
                exportTab.Padding.Horizontal,
                exportLayout.Padding.Horizontal,
                exportMaskHelpPanel.Margin.Horizontal,
                SystemInformation.VerticalScrollBarWidth);
            int exportHelpTextWidth = Math.Max(
                ScaleLogical(180),
                exportTextWidth - exportMaskHelpPanel.Padding.Horizontal);
            exportMaskHelpPanel.Width = exportTextWidth;
            exportMaskHelpTitleLabel.MaximumSize = new Size(exportHelpTextWidth, 0);
            exportMaskDescriptionLabel.MaximumSize = new Size(exportHelpTextWidth, 0);
            screenshotExportHeaderLabel.MaximumSize = new Size(exportTextWidth, 0);
            modelExportHeaderLabel.MaximumSize = new Size(exportTextWidth, 0);
            int exportHelpHeight = exportMaskHelpPanel.Padding.Vertical +
                exportMaskHelpTitleLabel.GetPreferredSize(
                    new Size(exportHelpTextWidth, 0)).Height +
                exportMaskHelpTitleLabel.Margin.Vertical +
                exportMaskDescriptionLabel.GetPreferredSize(
                    new Size(exportHelpTextWidth, 0)).Height +
                exportMaskDescriptionLabel.Margin.Vertical +
                exportMaskHelpPanel.Margin.Vertical;
            exportLayout.RowStyles[6].Height = Math.Max(1, exportHelpHeight);
            exportLayout.Height = (int)Math.Ceiling(
                exportLayout.RowStyles.Cast<RowStyle>().Sum(style => style.Height));

            int appearanceWidth = Math.Max(
                ScaleLogical(220),
                GetLivePageWidth(appearanceTab) - appearanceTab.Padding.Horizontal);
            int previewContentWidth = Math.Max(
                ScaleLogical(160),
                appearanceWidth -
                previewPanel.Margin.Horizontal -
                previewPanel.Padding.Horizontal -
                SystemInformation.VerticalScrollBarWidth);
            previewHeader.MaximumSize = new Size(previewContentWidth, 0);
            previewBody.MaximumSize = new Size(previewContentWidth, 0);
            previewCheck.MaximumSize = new Size(previewContentWidth, 0);
            previewInput.Width = previewContentWidth;

            previewLayout.PerformLayout();
            int previewContentHeight = previewPanel.Padding.Vertical + ScaleLogical(2);
            foreach (Control control in previewLayout.Controls)
            {
                int controlHeight = control is Label label
                    ? label.GetPreferredSize(new Size(previewContentWidth, 0)).Height
                    : Math.Max(control.Height, control.PreferredSize.Height);
                previewContentHeight += Math.Max(1, controlHeight) + control.Margin.Vertical;
            }

            int previewRowHeight = Math.Max(
                ScaleLogical(180),
                previewContentHeight + previewPanel.Margin.Vertical);
            appearanceLayout.RowStyles[^1].SizeType = SizeType.Absolute;
            appearanceLayout.RowStyles[^1].Height = previewRowHeight;
            appearanceLayout.Height = (int)Math.Ceiling(
                appearanceLayout.RowStyles.Cast<RowStyle>().Sum(style => style.Height));

            optionsLayout.PerformLayout();
            appearanceLayout.PerformLayout();
            pathsLayout.PerformLayout();
            exportLayout.PerformLayout();
            UpdateScrollableExtent(appearanceTab, appearanceLayout);
            UpdateScrollableExtent(pathsTab, pathsLayout);
            UpdateScrollableExtent(exportTab, exportLayout);
            UpdateScrollableExtent(optionsTab, optionsLayout);
            UpdateMinimumWindowSize();
        }

        private int GetLivePageWidth(AntdUI.TabPage page)
        {
            int liveWidth = page.ClientSize.Width;
            if (liveWidth <= 0)
            {
                liveWidth = tabs.ClientSize.Width;
            }
            if (liveWidth <= 0)
            {
                liveWidth = ClientSize.Width - tabs.Margin.Horizontal;
            }

            return Math.Max(ScaleLogical(240), liveWidth);
        }

        internal static int CalculateSettingsControlHeight(
            int measuredTextHeight,
            bool compact,
            int deviceDpi)
        {
            int verticalPadding = ScaleLogicalForDpi(compact ? 5 : 7, deviceDpi);
            int minimumHeight = ScaleLogicalForDpi(compact ? 36 : 40, deviceDpi);
            return UiLayoutMetrics.CalculateTextControlHeight(
                measuredTextHeight,
                verticalPadding,
                minimumHeight);
        }

        internal static Size CalculateSettingsMinimumWindowSize(
            Size desiredMinimumSize,
            Rectangle workingArea,
            int requestedMargin)
        {
            if (workingArea.Width <= 0 || workingArea.Height <= 0)
            {
                return new Size(
                    Math.Max(1, desiredMinimumSize.Width),
                    Math.Max(1, desiredMinimumSize.Height));
            }

            int maximumInset = Math.Max(
                0,
                (Math.Min(workingArea.Width, workingArea.Height) - 1) / 2);
            int inset = Math.Clamp(requestedMargin, 0, maximumInset);
            Rectangle safeArea = Rectangle.Inflate(workingArea, -inset, -inset);
            return new Size(
                Math.Min(Math.Max(1, desiredMinimumSize.Width), safeArea.Width),
                Math.Min(Math.Max(1, desiredMinimumSize.Height), safeArea.Height));
        }

        internal static Rectangle CalculateSettingsBoundsWithinWorkingArea(
            Rectangle desiredBounds,
            Rectangle workingArea,
            int requestedMargin)
        {
            if (workingArea.Width <= 0 || workingArea.Height <= 0)
            {
                return desiredBounds;
            }

            int maximumInset = Math.Max(
                0,
                (Math.Min(workingArea.Width, workingArea.Height) - 1) / 2);
            int inset = Math.Clamp(requestedMargin, 0, maximumInset);
            Rectangle safeArea = Rectangle.Inflate(workingArea, -inset, -inset);
            int width = Math.Min(Math.Max(1, desiredBounds.Width), safeArea.Width);
            int height = Math.Min(Math.Max(1, desiredBounds.Height), safeArea.Height);
            int x = Math.Clamp(
                desiredBounds.X,
                safeArea.Left,
                safeArea.Right - width);
            int y = Math.Clamp(
                desiredBounds.Y,
                safeArea.Top,
                safeArea.Bottom - height);
            return new Rectangle(x, y, width, height);
        }

        internal static int CalculateSettingsFooterHeight(int buttonHeight, Padding padding) =>
            Math.Max(1, buttonHeight) + Math.Max(0, padding.Vertical);

        private static void UpdateScrollableExtent(
            ScrollableControl page,
            Control content)
        {
            page.AutoScrollMinSize = new Size(
                0,
                Math.Max(1, content.Height + page.Padding.Vertical));
        }

        internal static int CalculateWrappedContentWidth(
            int clientWidth,
            int pagePaddingHorizontal,
            int layoutPaddingHorizontal,
            int labelMarginHorizontal,
            int scrollBarWidth) =>
            Math.Max(
                1,
                clientWidth -
                Math.Max(0, pagePaddingHorizontal) -
                Math.Max(0, layoutPaddingHorizontal) -
                Math.Max(0, labelMarginHorizontal) -
                Math.Max(0, scrollBarWidth));

        private int ScaleLogical(int logicalPixels) =>
            ScaleLogicalForDpi(logicalPixels, DeviceDpi);

        private void UpdateMinimumWindowSize(Rectangle? workingAreaOverride = null)
        {
            if (IsDisposed)
            {
                return;
            }

            AntdUI.TabPage[] pages =
            [
                appearanceTab,
                pathsTab,
                exportTab,
                optionsTab
            ];
            int tabCaptionWidth = pages.Sum(page =>
                TextRenderer.MeasureText(
                    page.Text ?? string.Empty,
                    tabs.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width +
                ScaleLogical(28));
            int footerContentWidth = footerPanel.Padding.Horizontal +
                                     footerFlow.PreferredSize.Width;
            var desiredMinimum = new Size(
                Math.Max(
                    ScaleLogical(760),
                    Math.Max(
                        tabCaptionWidth + tabs.Margin.Horizontal + ScaleLogical(16),
                        footerContentWidth + ScaleLogical(24))),
                Math.Max(
                    ScaleLogical(640),
                    footerPanel.Height + ScaleLogical(320)));
            Rectangle workingArea = workingAreaOverride ?? Screen.FromControl(this).WorkingArea;
            Size minimum = CalculateSettingsMinimumWindowSize(
                desiredMinimum,
                workingArea,
                ScaleLogical(8));
            if (MinimumSize != minimum)
            {
                MinimumSize = minimum;
            }
        }

        private void ConstrainSettingsDialogToWorkingArea()
        {
            if (IsDisposed)
            {
                return;
            }

            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int margin = ScaleLogical(8);
            UpdateMinimumWindowSize(workingArea);
            Rectangle constrained = CalculateSettingsBoundsWithinWorkingArea(
                Bounds,
                workingArea,
                margin);
            if (Bounds != constrained)
            {
                Bounds = constrained;
            }
        }

        private static int ScaleLogicalForDpi(int logicalPixels, int deviceDpi) =>
            Math.Max(
                1,
                (int)Math.Ceiling(
                    Math.Max(0, logicalPixels) * Math.Max(96, deviceDpi) / 96d));

        private void SaveButton_Click(object? sender, EventArgs e)
        {
            string accent = accentColorTextBox.Text.Trim();
            if (!ThemeManager.TryParseHexColor(accent, out _))
            {
                ThemedDialog.Warning(this, "Invalid Accent", "Accent color must be a valid hex color (example: #007ACC).");
                DialogResult = DialogResult.None;
                return;
            }

            if (!TryReadNamingMasks(
                    out string screenshotNamingMask,
                    out string stlNamingMask,
                    out string stepNamingMask))
            {
                return;
            }

            // Save an isolated candidate. The Settings form never mutates the
            // owner-visible snapshot: a failed write followed by Cancel must
            // leave the running workspace exactly as it was before opening.
            AppSettings candidate = appSettings.CreateSnapshot();
            candidate.ThemeMode = SelectedText(themeModeCombo, "System");
            candidate.AccentColor = accent;
            candidate.ViewportBackground = SelectedText(
                viewportBackgroundCombo,
                ViewportBackgroundSettings.Default);
            candidate.UiDensity = SelectedText(densityCombo, "Comfortable");
            candidate.FontSize = int.TryParse(SelectedText(fontSizeCombo, "10"), out int fontSize) ? fontSize : candidate.FontSize;
            candidate.CommandIconDisplay = IconDisplaySettings.TryParse(
                SelectedText(iconDisplayCombo, IconDisplaySettings.DefaultMode.ToString()),
                out IconDisplayMode iconDisplay)
                ? iconDisplay
                : IconDisplaySettings.DefaultMode;
            candidate.RenderCubeMode = SelectedText(
                orientationWidgetCombo,
                OrientationWidgetPresentation.ClassicSettingValue);
            candidate.OrientationWidgetSize = int.TryParse(
                SelectedText(
                    orientationWidgetSizeCombo,
                    OrientationWidgetPresentation.DefaultSizeLevel.ToString()),
                out int orientationWidgetSize)
                    ? OrientationWidgetPresentation.NormalizeSizeLevel(orientationWidgetSize)
                    : OrientationWidgetPresentation.DefaultSizeLevel;
            candidate.ShowFace = showFaceCheckBox.Checked;
            candidate.ImportPath = importPathTextBox.Text;
            candidate.PartsPath = partsPathTextBox.Text;
            candidate.StlPath = stlPathTextBox.Text;
            candidate.StepPath = stepPathTextBox.Text;
            candidate.ScreenshotFormat = SelectedText(
                screenshotFormatCombo,
                ScreenshotExportSettings.DefaultFormat);
            candidate.ScreenshotNamingMask = screenshotNamingMask;
            candidate.StlNamingMask = stlNamingMask;
            candidate.StepNamingMask = stepNamingMask;
            candidate.ReverseScrollWheel = reverseScrollCheckBox.Checked;
            candidate.ShowLineNumbers = showLineNumbersCheckBox.Checked;
            candidate.ShowViewportLegend = showViewportLegendCheckBox.Checked;
            candidate.SortGroupByFields = sortGroupByFieldsCheckBox.Checked;
            candidate.ProcessAllPartsOnImport = processAllPartsOnImportCheckBox.Checked;

            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(candidate, iniFilePath);
            if (!saveResult.Succeeded)
            {
                string message = string.Join(Environment.NewLine, saveResult.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));
                ThemedDialog.Error(this, "Settings Save Failed", $"Settings were not saved. The previous file was preserved.{Environment.NewLine}{Environment.NewLine}{message}");
                DialogResult = DialogResult.None;
            }
        }

        private bool TryReadNamingMasks(
            out string screenshotNamingMask,
            out string stlNamingMask,
            out string stepNamingMask)
        {
            string screenshotCandidate = EditableSelectText(screenshotNamingMaskCombo);
            if (!ExportFileNaming.TryNormalizeScreenshotMask(
                    screenshotCandidate,
                    out screenshotNamingMask))
            {
                stlNamingMask = string.Empty;
                stepNamingMask = string.Empty;
                ShowInvalidNamingMask("Screenshot naming", screenshotNamingMaskCombo);
                return false;
            }

            string stlCandidate = EditableSelectText(stlNamingMaskCombo);
            if (!ExportFileNaming.TryNormalizeModelMask(stlCandidate, out stlNamingMask))
            {
                stepNamingMask = string.Empty;
                ShowInvalidNamingMask("STL naming", stlNamingMaskCombo);
                return false;
            }

            string stepCandidate = EditableSelectText(stepNamingMaskCombo);
            if (!ExportFileNaming.TryNormalizeModelMask(stepCandidate, out stepNamingMask))
            {
                ShowInvalidNamingMask("STEP / STP naming", stepNamingMaskCombo);
                return false;
            }

            return true;
        }

        private void ShowInvalidNamingMask(string fieldName, AntdUI.Select field)
        {
            tabs.SelectedTab = exportTab;
            field.Focus();
            field.SelectAll();
            ThemedDialog.Warning(
                this,
                "Invalid Export Naming",
                $"{fieldName} is not valid. Use at least one token from the guide; " +
                "folder separators, line breaks, unknown tokens, malformed braces, and masks over " +
                $"{ExportFileNaming.MaximumMaskLength} characters are not supported.");
            DialogResult = DialogResult.None;
        }

        private static TableLayoutPanel CreateFormLayout(int rowCount, bool fillLastRow = true)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = rowCount, Padding = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
            for (int index = 0; index < rowCount; index++)
            {
                bool isFillRow = fillLastRow && index == rowCount - 1;
                layout.RowStyles.Add(isFillRow
                    ? new RowStyle(SizeType.Percent, 100f)
                    : new RowStyle(SizeType.Absolute, 48));
            }
            return layout;
        }

        private static AntdUI.TabPage CreateScrollableTabPage(string text) => new()
        {
            Text = text,
            Padding = new Padding(16),
            AutoScroll = true
        };

        private static FlowLayoutPanel CreateOptionsLayout() => new()
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            AutoScroll = false,
            Padding = new Padding(4)
        };

        private static AntdUI.Select CreateSelect(IEnumerable<string> items)
        {
            var select = new AntdUI.Select
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(4),
                Radius = 6,
                // AntdUI 2.4.3 changes selection in Select.OnMouseWheel when
                // this is enabled. Settings owns wheel navigation at the page
                // level, so hovering or focusing a field never mutates it.
                WheelModifyEnabled = false
            };
            foreach (string item in items) select.Items.Add(item);
            return select;
        }

        private static AntdUI.Input CreateInput(string placeholder) => new()
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            PlaceholderText = placeholder,
            AllowClear = true,
            Radius = 6
        };

        private static AntdUI.Button CreateSecondaryButton(string text) => new()
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            Radius = 6
        };

        private static AntdUI.Checkbox CreateCheckbox(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12)
        };

        private static Label CreateLabel(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(4, 8, 8, 4)
        };

        private static Label CreateSectionHeader(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(4, 10, 4, 4),
            AccessibleRole = AccessibleRole.StaticText
        };

        private static void AddFormRow(TableLayoutPanel layout, int row, string label, Control input, Control? action = null, int span = 1)
        {
            layout.Controls.Add(CreateLabel(label), 0, row);
            layout.Controls.Add(input, 1, row);
            if (action is not null) layout.Controls.Add(action, 2, row);
            else if (span > 1) layout.SetColumnSpan(input, span);
        }

        private static void SelectValue(AntdUI.Select select, IReadOnlyList<string> options, string value, int fallbackIndex)
        {
            int selected = -1;
            for (int index = 0; index < options.Count; index++)
            {
                if (string.Equals(options[index], value, StringComparison.OrdinalIgnoreCase))
                {
                    selected = index;
                    break;
                }
            }
            select.SelectedIndex = selected >= 0 ? selected : Math.Clamp(fallbackIndex, 0, options.Count - 1);
        }

        private static void SelectEditableValue(
            AntdUI.Select select,
            IReadOnlyList<string> presets,
            string? value,
            string fallback)
        {
            string candidate = string.IsNullOrWhiteSpace(value)
                ? fallback
                : value.Trim();
            int selected = -1;
            for (int index = 0; index < presets.Count; index++)
            {
                if (string.Equals(presets[index], candidate, StringComparison.OrdinalIgnoreCase))
                {
                    selected = index;
                    break;
                }
            }

            if (selected >= 0)
            {
                select.SelectedIndex = selected;
                return;
            }

            select.SelectedIndex = -1;
            select.Text = candidate;
        }

        private static string SelectedText(AntdUI.Select select, string fallback) =>
            select.SelectedValue?.ToString() ?? select.Text ?? fallback;

        internal static string EditableSelectText(AntdUI.Select select) =>
            select.Text?.Trim() ?? string.Empty;

        private static void ApplyInputTheme(AntdUI.Input input, ThemePalette palette, bool compact)
        {
            input.BackColor = palette.InputSurface;
            input.ForeColor = palette.TextPrimary;
            input.BorderColor = palette.Border;
            input.BorderHover = palette.Hover;
            input.BorderActive = palette.Focus;
            input.Radius = compact ? 4 : 6;
        }

        private static void ApplyCheckboxTheme(AntdUI.Checkbox checkbox, ThemePalette palette)
        {
            checkbox.BackColor = Color.Transparent;
            checkbox.ForeColor = palette.TextPrimary;
        }

        private static void ApplyButtonTheme(AntdUI.Button button, ThemePalette palette, bool compact, bool primary)
        {
            button.Radius = compact ? 4 : 6;
            button.Type = primary ? AntdUI.TTypeMini.Primary : AntdUI.TTypeMini.Default;
            UiStyler.ApplyAntdButtonTheme(
                button,
                palette,
                primary ? UiButtonEmphasis.Primary : UiButtonEmphasis.Neutral);
            button.BorderWidth = 1f;
        }

        private sealed class SettingsMouseWheelRouter : IMessageFilter
        {
            private const int WmMouseWheel = 0x020A;
            private readonly SettingsForm owner;

            internal SettingsMouseWheelRouter(SettingsForm owner)
            {
                this.owner = owner;
            }

            public bool PreFilterMessage(ref Message message)
            {
                const int wmKeyDown = 0x0100;
                if (message.Msg == wmKeyDown && message.WParam == (IntPtr)Keys.Escape &&
                    owner.Visible && owner.accentPicker.SubForm() is { IsDisposed: false } picker)
                {
                    picker.IClose();
                    owner.accentPicker.Focus();
                    return true;
                }
                if (message.Msg != WmMouseWheel || owner.IsDisposed)
                {
                    return false;
                }

                int wheelDelta = unchecked((short)(message.WParam.ToInt64() >> 16));
                Control? target = Control.FromHandle(message.HWnd);
                if (owner.RouteSettingsMouseWheel(target, wheelDelta))
                {
                    return true;
                }

                // AntdUI dropdowns use a separate popup HWND that can extend
                // outside the form. While Settings owns focus, route that popup
                // wheel input to the selected page regardless of popup bounds.
                // Native dialogs take focus away and therefore retain their own
                // normal wheel behavior.
                if (owner.Visible &&
                    (owner.ContainsFocus || ReferenceEquals(Form.ActiveForm, owner)))
                {
                    return owner.RouteSettingsMouseWheel(owner, wheelDelta);
                }

                return false;
            }
        }
    }
}
