using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public partial class SettingsForm : Form
    {
        private static readonly string[] ThemeChoices = ["System", "Light", "Dark"];
        private static readonly string[] DensityChoices = ["Comfortable", "Compact"];
        private static readonly string[] RenderCubeChoices =
            ["Classic", "Match Render Mode", "Directional Arrows"];
        private static readonly string[] ButtonIconChoices = ["Simplified", "Full"];

        private readonly AppSettings appSettings;
        private readonly string iniFilePath;
        private readonly AntdUI.Tabs tabs;
        private readonly AntdUI.Select themeModeCombo;
        private readonly AntdUI.Input accentColorTextBox;
        private readonly AntdUI.ColorPicker accentPicker;
        private readonly AntdUI.Select densityCombo;
        private readonly AntdUI.Select fontSizeCombo;
        private readonly AntdUI.Select renderCubeModeCombo;
        private readonly AntdUI.Checkbox showFaceCheckBox;
        private readonly AntdUI.Select buttonIconModeCombo;
        private readonly TableLayoutPanel appearanceLayout;
        private readonly TableLayoutPanel pathsLayout;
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
        private readonly AntdUI.Checkbox reverseScrollCheckBox;
        private readonly AntdUI.Checkbox showLineNumbersCheckBox;
        private readonly AntdUI.Checkbox showStatusHintsCheckBox;
        private readonly AntdUI.Checkbox compactCommandBarCheckBox;
        private readonly AntdUI.Checkbox processAllPartsOnImportCheckBox;
        private readonly AntdUI.Checkbox resetLayoutCheckBox;
        private readonly AntdUI.Button saveButton;
        private readonly AntdUI.Button cancelButton;
        private int lastThemeClientHeight = 680;

        public SettingsForm(AppSettings settings, string iniPath)
        {
            appSettings = settings;
            iniFilePath = iniPath;

            Text = "Settings";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(860, 680);
            MinimumSize = new Size(760, 640);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f));
            Controls.Add(root);

            tabs = new AntdUI.Tabs
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(8),
                Gap = 8
            };
            var appearanceTab = new AntdUI.TabPage { Text = "Appearance", Padding = new Padding(16) };
            var pathsTab = new AntdUI.TabPage { Text = "Paths", Padding = new Padding(16) };
            var interactionTab = new AntdUI.TabPage { Text = "Interaction", Padding = new Padding(16) };
            var workspaceTab = new AntdUI.TabPage { Text = "Workspace", Padding = new Padding(16) };
            tabs.Pages.Add(appearanceTab);
            tabs.Pages.Add(pathsTab);
            tabs.Pages.Add(interactionTab);
            tabs.Pages.Add(workspaceTab);
            root.Controls.Add(tabs, 0, 0);

            var footer = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 62,
                Padding = new Padding(12, 10, 12, 12),
                Margin = Padding.Empty
            };
            var footerFlow = new FlowLayoutPanel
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
            footer.Controls.Add(footerFlow);
            root.Controls.Add(footer, 0, 1);
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            appearanceLayout = CreateFormLayout(rowCount: 8);
            appearanceTab.Controls.Add(appearanceLayout);
            themeModeCombo = CreateSelect(ThemeChoices);
            accentColorTextBox = CreateInput("#007ACC");
            accentPicker = new AntdUI.ColorPicker { Dock = DockStyle.Fill, Margin = new Padding(4), Radius = 6 };
            densityCombo = CreateSelect(DensityChoices);
            fontSizeCombo = CreateSelect(Enumerable.Range(8, 11).Select(value => value.ToString()).ToArray());
            renderCubeModeCombo = CreateSelect(RenderCubeChoices);
            showFaceCheckBox = CreateCheckbox("Show face");
            showFaceCheckBox.Anchor = AnchorStyles.Left;
            showFaceCheckBox.Margin = new Padding(8, 0, 4, 0);
            buttonIconModeCombo = CreateSelect(ButtonIconChoices);
            themeModeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            densityCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            fontSizeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            renderCubeModeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            showFaceCheckBox.CheckedChanged += (_, _) => ApplyPreview();
            buttonIconModeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();
            accentColorTextBox.TextChanged += (_, _) => SyncAccentAndPreview(fromPicker: false);
            accentPicker.ValueChanged += (_, _) => SyncAccentAndPreview(fromPicker: true);

            previewPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), Margin = new Padding(4, 8, 4, 4) };
            previewHeader = new Label { Text = "Component preview", AutoSize = true };
            previewBody = new Label { Text = "CAD workspace surfaces use a quiet neutral hierarchy.", AutoSize = true };
            previewInput = CreateInput("Search parts and DSTV lines");
            previewInput.Text = "W12×26 - BEAM-104";
            previewInput.Dock = DockStyle.None;
            previewInput.Size = new Size(320, 36);
            previewCheck = new AntdUI.Checkbox { Text = "Show viewport overlays", Checked = true, AutoSize = true };
            previewButton = new AntdUI.Button { Text = "Primary action", Type = AntdUI.TTypeMini.Primary, Size = new Size(150, 38), Radius = 6 };
            var previewLayout = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false,
                Padding = Padding.Empty
            };
            previewHeader.Margin = new Padding(0, 0, 0, 6);
            previewBody.Margin = new Padding(0, 0, 0, 12);
            previewInput.Margin = new Padding(0, 0, 0, 10);
            previewCheck.Margin = new Padding(0, 0, 0, 12);
            previewLayout.Controls.Add(previewHeader);
            previewLayout.Controls.Add(previewBody);
            previewLayout.Controls.Add(previewInput);
            previewLayout.Controls.Add(previewCheck);
            previewLayout.Controls.Add(previewButton);
            previewPanel.Controls.Add(previewLayout);

            AddFormRow(appearanceLayout, 0, "Theme mode", themeModeCombo, span: 2);
            AddFormRow(appearanceLayout, 1, "Accent color", accentColorTextBox, accentPicker);
            AddFormRow(appearanceLayout, 2, "UI density", densityCombo, span: 2);
            AddFormRow(appearanceLayout, 3, "Font size", fontSizeCombo, span: 2);
            AddFormRow(appearanceLayout, 4, "Render cube", renderCubeModeCombo, showFaceCheckBox);
            AddFormRow(appearanceLayout, 5, "Button icon mode", buttonIconModeCombo);
            appearanceLayout.Controls.Add(CreateLabel("Live preview"), 0, 6);
            appearanceLayout.Controls.Add(previewPanel, 0, 7);
            appearanceLayout.SetColumnSpan(previewPanel, 3);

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
            var browseStlButton = CreateSecondaryButton("Browse...");
            var browseStepButton = CreateSecondaryButton("Browse...");
            browseImportButton.Click += (_, _) => BrowseFolderInto(importPathTextBox, "Select Import Path");
            browsePartsButton.Click += (_, _) => BrowseFolderInto(partsPathTextBox, "Select Parts Path");
            browseStlButton.Click += (_, _) => BrowseFolderInto(stlPathTextBox, "Select Default STL Export Path");
            browseStepButton.Click += (_, _) => BrowseFolderInto(stepPathTextBox, "Select Default STEP Export Path");
            AddFormRow(pathsLayout, 0, "Import path", importPathTextBox, browseImportButton);
            AddFormRow(pathsLayout, 1, "Parts path", partsPathTextBox, browsePartsButton);
            AddFormRow(pathsLayout, 2, "STL path", stlPathTextBox, browseStlButton);
            AddFormRow(pathsLayout, 3, "STEP path", stepPathTextBox, browseStepButton);

            var interactionLayout = CreateOptionsLayout();
            interactionTab.Controls.Add(interactionLayout);
            reverseScrollCheckBox = CreateCheckbox("Reverse scroll wheel for zoom");
            showLineNumbersCheckBox = CreateCheckbox("Show line numbers in DSTV inspector");
            showStatusHintsCheckBox = CreateCheckbox("Show status hints in status bar");
            interactionLayout.Controls.Add(reverseScrollCheckBox);
            interactionLayout.Controls.Add(showLineNumbersCheckBox);
            interactionLayout.Controls.Add(showStatusHintsCheckBox);
            interactionLayout.Controls.Add(new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 14, 0, 0),
                Text = "Shortcuts: Ctrl+O Open Files  ·  Ctrl+K Command Search  ·  F12 Screenshot"
            });

            var workspaceLayout = CreateOptionsLayout();
            workspaceTab.Controls.Add(workspaceLayout);
            compactCommandBarCheckBox = CreateCheckbox("Use compact command-bar layout");
            processAllPartsOnImportCheckBox = CreateCheckbox("Process all parts on import");
            resetLayoutCheckBox = CreateCheckbox("Reset workspace layout on save");
            workspaceLayout.Controls.Add(compactCommandBarCheckBox);
            workspaceLayout.Controls.Add(processAllPartsOnImportCheckBox);
            workspaceLayout.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(680, 0),
                Margin = new Padding(24, 0, 0, 12),
                Text = "Sequentially processes every part in a multi-file import. Large batches may take longer."
            });
            workspaceLayout.Controls.Add(resetLayoutCheckBox);

            LoadCurrentSettingsIntoControls();
            ApplyThemeFromSettings();
            NativeWindowTheme.TrackSystemTheme(this, BuildPreviewSettings, ApplyPreview);
            ApplyPreview();
            FormClosed += (_, _) => ThemeManager.ConfigureAntdUi(ThemeManager.GetContext(appSettings));
        }

        private void LoadCurrentSettingsIntoControls()
        {
            SelectValue(themeModeCombo, ThemeChoices, appSettings.ThemeMode, fallbackIndex: 0);
            accentColorTextBox.Text = appSettings.AccentColor;
            if (ThemeManager.TryParseHexColor(appSettings.AccentColor, out Color accent)) accentPicker.Value = accent;
            SelectValue(densityCombo, DensityChoices, appSettings.UiDensity, fallbackIndex: 0);
            SelectValue(fontSizeCombo, Enumerable.Range(8, 11).Select(value => value.ToString()).ToArray(), appSettings.FontSize.ToString(), fallbackIndex: 2);
            SelectValue(renderCubeModeCombo, RenderCubeChoices, appSettings.RenderCubeMode, fallbackIndex: 0);
            showFaceCheckBox.Checked = appSettings.ShowFace;
            SelectValue(buttonIconModeCombo, ButtonIconChoices, appSettings.ButtonIconMode, fallbackIndex: 0);
            importPathTextBox.Text = appSettings.ImportPath;
            partsPathTextBox.Text = appSettings.PartsPath;
            stlPathTextBox.Text = appSettings.StlPath;
            stepPathTextBox.Text = appSettings.StepPath;
            reverseScrollCheckBox.Checked = appSettings.ReverseScrollWheel;
            showLineNumbersCheckBox.Checked = appSettings.ShowLineNumbers;
            showStatusHintsCheckBox.Checked = appSettings.ShowStatusHints;
            compactCommandBarCheckBox.Checked = appSettings.UseCompactCommandBar;
            processAllPartsOnImportCheckBox.Checked = appSettings.ProcessAllPartsOnImport;
            resetLayoutCheckBox.Checked = false;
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
            using var folderDialog = new FolderBrowserDialog { Description = description };
            if (folderDialog.ShowDialog() == DialogResult.OK) box.Text = folderDialog.SelectedPath;
        }

        private void ApplyPreview()
        {
            AppSettings previewSettings = BuildPreviewSettings();
            ThemeContext theme = ThemeManager.GetContext(previewSettings);
            ThemePalette palette = theme.Palette;
            bool compact = theme.Compact;
            ApplySettingsTheme(theme);
            UiStyler.ApplyCardStyle(previewPanel, palette, compact);
            int previewPadding = theme.FontSize >= 14f ? 10 : 16;
            previewPanel.Padding = new Padding(previewPadding);
            previewHeader.Margin = new Padding(0, 0, 0, theme.FontSize >= 14f ? 4 : 6);
            previewBody.Margin = new Padding(0, 0, 0, theme.FontSize >= 14f ? 8 : 12);
            previewInput.Margin = new Padding(0, 0, 0, theme.FontSize >= 14f ? 6 : 10);
            previewCheck.Margin = new Padding(0, 0, 0, theme.FontSize >= 14f ? 8 : 12);
            previewHeader.BackColor = Color.Transparent;
            previewHeader.ForeColor = palette.TextPrimary;
            previewBody.BackColor = Color.Transparent;
            previewBody.ForeColor = palette.TextMuted;
            previewHeader.Font = new Font(theme.FontFamilyName, theme.FontSize + 1f, FontStyle.Bold);
            previewBody.Font = theme.CreateFont();
            ApplyInputTheme(previewInput, palette, compact);
            ApplyCheckboxTheme(previewCheck, palette);
            ApplyButtonTheme(previewButton, palette, compact, primary: true);
            ApplyPreviewButtonIcon(previewButton, previewSettings.ButtonIconMode, palette);
            previewButton.Width = Math.Max(150, TextRenderer.MeasureText(previewButton.Text, previewButton.Font).Width + 28);
        }

        private AppSettings BuildPreviewSettings() => new()
        {
            ThemeMode = SelectedText(themeModeCombo, "System"),
            AccentColor = accentColorTextBox.Text,
            UiDensity = SelectedText(densityCombo, "Comfortable"),
            RenderCubeMode = SelectedText(renderCubeModeCombo, "Classic"),
            ShowFace = showFaceCheckBox.Checked,
            ButtonIconMode = SelectedText(buttonIconModeCombo, "Simplified"),
            FontSize = int.TryParse(SelectedText(fontSizeCombo, "10"), out int fontSize) ? fontSize : 10
        };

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
            foreach (AntdUI.Select select in new[] { themeModeCombo, densityCombo, fontSizeCombo, renderCubeModeCombo, buttonIconModeCombo }) ApplyInputTheme(select, palette, theme.Compact);
            foreach (AntdUI.Input input in new[] { accentColorTextBox, importPathTextBox, partsPathTextBox, stlPathTextBox, stepPathTextBox }) ApplyInputTheme(input, palette, theme.Compact);
            foreach (AntdUI.Checkbox checkbox in new[] { showFaceCheckBox, reverseScrollCheckBox, showLineNumbersCheckBox, showStatusHintsCheckBox, compactCommandBarCheckBox, processAllPartsOnImportCheckBox, resetLayoutCheckBox }) ApplyCheckboxTheme(checkbox, palette);
            ApplyButtonTheme(saveButton, palette, theme.Compact, primary: true);
            ApplyButtonTheme(cancelButton, palette, theme.Compact, primary: false);

            int textHeight = TextRenderer.MeasureText(
                "Ag",
                theme.CreateFont(),
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int fieldRowHeight = Math.Max(42, textHeight + 16);
            appearanceLayout.ColumnStyles[0].Width = Math.Max(
                160,
                TextRenderer.MeasureText("Button icon mode", theme.CreateFont()).Width + 32);
            appearanceLayout.ColumnStyles[2].Width = Math.Max(
                136,
                TextRenderer.MeasureText("Show face", theme.CreateFont()).Width + 48);
            for (int row = 0; row < appearanceLayout.RowCount - 1; row++)
            {
                appearanceLayout.RowStyles[row].SizeType = SizeType.Absolute;
                appearanceLayout.RowStyles[row].Height = fieldRowHeight;
            }
            int pathRowHeight = Math.Max(48, textHeight + 18);
            pathsLayout.ColumnStyles[0].Width = Math.Max(
                160,
                TextRenderer.MeasureText("Parts path", theme.CreateFont()).Width + 32);
            pathsLayout.ColumnStyles[2].Width = Math.Max(
                116,
                TextRenderer.MeasureText("Browse…", theme.CreateFont()).Width + 32);
            foreach (RowStyle rowStyle in pathsLayout.RowStyles)
            {
                rowStyle.SizeType = SizeType.Absolute;
                rowStyle.Height = pathRowHeight;
            }
            pathsLayout.Height = pathRowHeight * pathsLayout.RowCount;
            int heightExpansion = Math.Max(0, (int)Math.Ceiling((theme.FontSize - 10f) * 14f));
            MinimumSize = new Size(760, 640 + heightExpansion);
            int requiredClientHeight = 680 + heightExpansion;
            bool wasAtThemeHeight = ClientSize.Height <= lastThemeClientHeight;
            lastThemeClientHeight = requiredClientHeight;
            if (wasAtThemeHeight || ClientSize.Height < requiredClientHeight)
            {
                ClientSize = new Size(ClientSize.Width, requiredClientHeight);
            }
            int buttonHeight = Math.Max(38, textHeight + 14);
            saveButton.Height = buttonHeight;
            cancelButton.Height = buttonHeight;
            previewInput.Height = Math.Max(36, textHeight + 14);
            previewButton.Height = buttonHeight;
        }

        private void SaveButton_Click(object? sender, EventArgs e)
        {
            string accent = accentColorTextBox.Text.Trim();
            if (!ThemeManager.TryParseHexColor(accent, out _))
            {
                ThemedDialog.Warning(this, "Invalid Accent", "Accent color must be a valid hex color (example: #007ACC).");
                DialogResult = DialogResult.None;
                return;
            }

            appSettings.ThemeMode = SelectedText(themeModeCombo, "System");
            appSettings.AccentColor = accent;
            appSettings.UiDensity = SelectedText(densityCombo, "Comfortable");
            appSettings.FontSize = int.TryParse(SelectedText(fontSizeCombo, "10"), out int fontSize) ? fontSize : appSettings.FontSize;
            appSettings.RenderCubeMode = SelectedText(renderCubeModeCombo, "Classic");
            appSettings.ShowFace = showFaceCheckBox.Checked;
            appSettings.ButtonIconMode = SelectedText(buttonIconModeCombo, "Simplified");
            appSettings.ImportPath = importPathTextBox.Text;
            appSettings.PartsPath = partsPathTextBox.Text;
            appSettings.StlPath = stlPathTextBox.Text;
            appSettings.StepPath = stepPathTextBox.Text;
            appSettings.ReverseScrollWheel = reverseScrollCheckBox.Checked;
            appSettings.ShowLineNumbers = showLineNumbersCheckBox.Checked;
            appSettings.ShowStatusHints = showStatusHintsCheckBox.Checked;
            appSettings.UseCompactCommandBar = compactCommandBarCheckBox.Checked;
            appSettings.ProcessAllPartsOnImport = processAllPartsOnImportCheckBox.Checked;
            if (resetLayoutCheckBox.Checked) appSettings.LastWorkspaceLayout = string.Empty;

            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(appSettings, iniFilePath);
            if (!saveResult.Succeeded)
            {
                string message = string.Join(Environment.NewLine, saveResult.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));
                ThemedDialog.Error(this, "Settings Save Failed", $"Settings were not saved. The previous file was preserved.{Environment.NewLine}{Environment.NewLine}{message}");
                DialogResult = DialogResult.None;
            }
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

        private static FlowLayoutPanel CreateOptionsLayout() => new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = false,
            Padding = new Padding(4)
        };

        private static AntdUI.Select CreateSelect(IEnumerable<string> items)
        {
            var select = new AntdUI.Select { Dock = DockStyle.Fill, Margin = new Padding(4), Radius = 6 };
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

        private static string SelectedText(AntdUI.Select select, string fallback) =>
            select.SelectedValue?.ToString() ?? select.Text ?? fallback;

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

        private static void ApplyPreviewButtonIcon(
            AntdUI.Button button,
            string iconMode,
            ThemePalette palette)
        {
            bool full = string.Equals(iconMode, "Full", StringComparison.OrdinalIgnoreCase);
            button.IconPosition = AntdUI.TAlignMini.Left;
            button.IconSize = new Size(22, 22);
            button.Icon = full ? BrandIconProvider.GetRibbonIcon("settings", palette) : null;
            button.IconSvg = full
                ? null
                : FluentIconCatalog.Get("settings", palette.TextPrimary);
        }

        private static void ApplyButtonTheme(AntdUI.Button button, ThemePalette palette, bool compact, bool primary)
        {
            button.Radius = compact ? 4 : 6;
            button.Type = primary ? AntdUI.TTypeMini.Primary : AntdUI.TTypeMini.Default;
            button.BackColor = primary ? palette.Accent : palette.Card;
            button.BackHover = primary ? palette.Hover : palette.Hover;
            button.BackActive = primary ? palette.Pressed : palette.Pressed;
            button.ForeColor = primary ? ThemeManager.GetReadableTextColor(palette.Accent) : palette.TextPrimary;
            button.ForeHover = palette.TextPrimary;
            button.ForeActive = palette.TextPrimary;
            button.BorderWidth = 1f;
            button.DefaultBorderColor = palette.Border;
        }
    }
}
