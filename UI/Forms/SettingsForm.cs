using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    public partial class SettingsForm : Form
    {
        private readonly AppSettings appSettings;
        private readonly string iniFilePath;

        private readonly TabControl tabs;

        private readonly ComboBox themeModeCombo;
        private readonly TextBox accentColorTextBox;
        private readonly Button accentPickButton;
        private readonly ComboBox densityCombo;
        private readonly ComboBox fontSizeCombo;
        private readonly Panel previewPanel;
        private readonly Label previewHeader;
        private readonly Label previewBody;
        private readonly Button previewButton;

        private readonly TextBox importPathTextBox;
        private readonly TextBox partsPathTextBox;

        private readonly CheckBox reverseScrollCheckBox;
        private readonly CheckBox showLineNumbersCheckBox;
        private readonly CheckBox showStatusHintsCheckBox;

        private readonly CheckBox compactCommandBarCheckBox;
        private readonly CheckBox resetLayoutCheckBox;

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
            ClientSize = new Size(820, 560);
            MinimumSize = new Size(760, 520);

            tabs = new TabControl { Dock = DockStyle.Fill };

            var appearanceTab = new TabPage("Appearance");
            var pathsTab = new TabPage("Paths");
            var interactionTab = new TabPage("Interaction");
            var workspaceTab = new TabPage("Workspace");

            tabs.TabPages.AddRange(new[] { appearanceTab, pathsTab, interactionTab, workspaceTab });
            Controls.Add(tabs);

            using Font sizingFont = new("Segoe UI", appSettings.FontSize);
            int measuredTextHeight = TextRenderer.MeasureText(
                "Ag",
                sizingFont,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            bool compactLayout = UiStyler.IsCompact(appSettings);
            int styledButtonPaddingVertical = compactLayout ? 10 : 14;
            int actionButtonHeight = UiLayoutMetrics.CalculateOccupiedTextControlHeight(
                measuredTextHeight,
                styledButtonPaddingVertical,
                externalMarginVertical: 0,
                borderHeight: 2,
                minimumHeight: 34);
            int footerHeight = Math.Max(64, actionButtonHeight + 30);
            var footer = new Panel { Dock = DockStyle.Bottom, Height = footerHeight, Padding = new Padding(12) };
            var footerFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            var saveButton = new Button { Text = "Save", Size = new Size(100, actionButtonHeight), DialogResult = DialogResult.OK };
            var cancelButton = new Button { Text = "Cancel", Size = new Size(100, actionButtonHeight), DialogResult = DialogResult.Cancel };
            saveButton.Click += SaveButton_Click;
            footerFlow.Controls.Add(saveButton);
            footerFlow.Controls.Add(cancelButton);
            footer.Controls.Add(footerFlow);
            Controls.Add(footer);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            // Appearance tab
            var appLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 6,
                Padding = new Padding(18, 16, 18, 16)
            };
            int rowHeight = UiLayoutMetrics.CalculateOccupiedTextControlHeight(
                measuredTextHeight,
                styledButtonPaddingVertical,
                externalMarginVertical: 12,
                borderHeight: 2,
                minimumHeight: 40);
            appLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            appLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            appLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            appLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
            appLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
            appLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
            appLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
            appLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, Math.Max(30, rowHeight - 8)));
            appLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            appearanceTab.Controls.Add(appLayout);

            themeModeCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(6, 6, 6, 6) };
            themeModeCombo.Items.AddRange(new object[] { "Light", "Dark" });
            themeModeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();

            accentColorTextBox = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "#0F6CBD", Margin = new Padding(6, 6, 6, 6) };
            accentColorTextBox.TextChanged += (_, _) => ApplyPreview();
            accentPickButton = new Button { Text = "Pick...", Dock = DockStyle.Fill, Margin = new Padding(0, 6, 6, 6) };
            accentPickButton.Click += AccentPickButton_Click;

            densityCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(6, 6, 6, 6) };
            densityCombo.Items.AddRange(new object[] { "Comfortable", "Compact" });
            densityCombo.SelectedIndexChanged += (_, _) => ApplyPreview();

            fontSizeCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(6, 6, 6, 6) };
            for (int pt = 8; pt <= 18; pt++) fontSizeCombo.Items.Add(pt.ToString());
            fontSizeCombo.SelectedIndexChanged += (_, _) => ApplyPreview();

            previewPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14), Margin = new Padding(0, 4, 0, 0) };
            previewHeader = new Label { Text = "Preview Header", AutoSize = true, Font = new Font("Segoe UI", 11, FontStyle.Bold) };
            previewBody = new Label
            {
                AutoSize = true,
                Text = "Industrial CAD style preview with current theme tokens."
            };
            previewButton = new Button
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(130, actionButtonHeight),
                Text = "Action"
            };
            var previewLayout = new FlowLayoutPanel
            {
                AutoScroll = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            previewHeader.Margin = new Padding(0, 0, 0, 8);
            previewBody.Margin = new Padding(0, 0, 0, 12);
            previewButton.Margin = Padding.Empty;
            previewLayout.Controls.Add(previewHeader);
            previewLayout.Controls.Add(previewBody);
            previewLayout.Controls.Add(previewButton);
            previewPanel.Controls.Add(previewLayout);

            appLayout.Controls.Add(new Label { Text = "Theme Mode", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 8, 0) }, 0, 0);
            appLayout.Controls.Add(themeModeCombo, 1, 0);
            appLayout.SetColumnSpan(themeModeCombo, 2);

            appLayout.Controls.Add(new Label { Text = "Accent Color", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 8, 0) }, 0, 1);
            appLayout.Controls.Add(accentColorTextBox, 1, 1);
            appLayout.Controls.Add(accentPickButton, 2, 1);

            appLayout.Controls.Add(new Label { Text = "UI Density", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 8, 0) }, 0, 2);
            appLayout.Controls.Add(densityCombo, 1, 2);
            appLayout.SetColumnSpan(densityCombo, 2);

            appLayout.Controls.Add(new Label { Text = "Font Size", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 8, 0) }, 0, 3);
            appLayout.Controls.Add(fontSizeCombo, 1, 3);
            appLayout.SetColumnSpan(fontSizeCombo, 2);

            appLayout.Controls.Add(new Label { Text = "Live Preview", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) }, 0, 4);
            appLayout.SetColumnSpan(previewPanel, 3);
            appLayout.Controls.Add(previewPanel, 0, 5);

            // Paths tab
            var pathsLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 3,
                Padding = new Padding(16)
            };
            pathsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
            pathsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pathsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            pathsTab.Controls.Add(pathsLayout);

            importPathTextBox = new TextBox { Dock = DockStyle.Fill };
            partsPathTextBox = new TextBox { Dock = DockStyle.Fill };
            var browseImportButton = new Button { Text = "Browse...", Dock = DockStyle.Fill };
            var browsePartsButton = new Button { Text = "Browse...", Dock = DockStyle.Fill };
            browseImportButton.Click += (_, _) => BrowseFolderInto(importPathTextBox, "Select Import Path");
            browsePartsButton.Click += (_, _) => BrowseFolderInto(partsPathTextBox, "Select Parts Path");

            pathsLayout.Controls.Add(new Label { Text = "Import Path", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            pathsLayout.Controls.Add(importPathTextBox, 1, 0);
            pathsLayout.Controls.Add(browseImportButton, 2, 0);

            pathsLayout.Controls.Add(new Label { Text = "Parts Path", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            pathsLayout.Controls.Add(partsPathTextBox, 1, 1);
            pathsLayout.Controls.Add(browsePartsButton, 2, 1);

            // Interaction tab
            var interactionLayout = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16),
                AutoScroll = true
            };
            interactionTab.Controls.Add(interactionLayout);

            reverseScrollCheckBox = new CheckBox { Text = "Reverse scroll wheel for zoom", AutoSize = true };
            showLineNumbersCheckBox = new CheckBox { Text = "Show line numbers in DSTV inspector", AutoSize = true };
            showStatusHintsCheckBox = new CheckBox { Text = "Show status hints in status bar", AutoSize = true };
            var shortcutLabel = new Label
            {
                AutoSize = true,
                Text = "Shortcuts: Ctrl+O Open Files, Ctrl+K Command Search, F12 Screenshot"
            };

            interactionLayout.Controls.Add(reverseScrollCheckBox);
            interactionLayout.Controls.Add(showLineNumbersCheckBox);
            interactionLayout.Controls.Add(showStatusHintsCheckBox);
            interactionLayout.Controls.Add(new Label { Height = 10, Width = 10 });
            interactionLayout.Controls.Add(shortcutLabel);

            // Workspace tab
            var workspaceLayout = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16),
                AutoScroll = true
            };
            workspaceTab.Controls.Add(workspaceLayout);

            compactCommandBarCheckBox = new CheckBox { Text = "Use compact ribbon layout", AutoSize = true };
            resetLayoutCheckBox = new CheckBox { Text = "Reset workspace layout on save", AutoSize = true };

            workspaceLayout.Controls.Add(compactCommandBarCheckBox);
            workspaceLayout.Controls.Add(resetLayoutCheckBox);

            LoadCurrentSettingsIntoControls();
            ApplyThemeFromSettings();
            ApplyPreview();
        }

        private void LoadCurrentSettingsIntoControls()
        {
            themeModeCombo.SelectedItem = appSettings.ThemeMode;
            if (themeModeCombo.SelectedIndex < 0) themeModeCombo.SelectedIndex = 0;

            accentColorTextBox.Text = appSettings.AccentColor;

            densityCombo.SelectedItem = appSettings.UiDensity;
            if (densityCombo.SelectedIndex < 0) densityCombo.SelectedItem = "Comfortable";

            fontSizeCombo.SelectedItem = appSettings.FontSize.ToString();
            if (fontSizeCombo.SelectedIndex < 0) fontSizeCombo.SelectedItem = "10";

            importPathTextBox.Text = appSettings.ImportPath;
            partsPathTextBox.Text = appSettings.PartsPath;

            reverseScrollCheckBox.Checked = appSettings.ReverseScrollWheel;
            showLineNumbersCheckBox.Checked = appSettings.ShowLineNumbers;
            showStatusHintsCheckBox.Checked = appSettings.ShowStatusHints;

            compactCommandBarCheckBox.Checked = appSettings.UseCompactCommandBar;
            resetLayoutCheckBox.Checked = false;
        }

        private void AccentPickButton_Click(object? sender, EventArgs e)
        {
            using var dialog = new ColorDialog();
            if (!ThemeManager.TryParseHexColor(accentColorTextBox.Text, out Color current))
            {
                current = ColorTranslator.FromHtml("#0F6CBD");
            }
            dialog.Color = current;

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                accentColorTextBox.Text = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            }
        }

        private void BrowseFolderInto(TextBox box, string description)
        {
            using var folderDialog = new FolderBrowserDialog { Description = description };
            if (folderDialog.ShowDialog() == DialogResult.OK)
            {
                box.Text = folderDialog.SelectedPath;
            }
        }

        private void ApplyPreview()
        {
            var previewSettings = new AppSettings
            {
                ThemeMode = themeModeCombo.SelectedItem?.ToString() ?? "Light",
                AccentColor = accentColorTextBox.Text,
                UiDensity = densityCombo.SelectedItem?.ToString() ?? "Comfortable",
                FontSize = int.TryParse(fontSizeCombo.SelectedItem?.ToString(), out int fs) ? fs : 10
            };

            var palette = ThemeManager.GetPalette(previewSettings);
            bool compact = UiStyler.IsCompact(previewSettings);

            UiStyler.ApplyCardStyle(previewPanel, palette, compact);
            previewHeader.ForeColor = palette.TextPrimary;
            previewHeader.BackColor = Color.Transparent;
            previewBody.ForeColor = palette.TextMuted;
            previewBody.BackColor = Color.Transparent;
            UiStyler.ApplyPrimaryButtonStyle(previewButton, palette, compact);

            Font previewFont = new Font("Segoe UI", previewSettings.FontSize);
            previewHeader.Font = new Font(previewFont, FontStyle.Bold);
            previewBody.Font = previewFont;
            previewButton.Font = previewFont;
        }

        private void ApplyThemeFromSettings()
        {
            var palette = ThemeManager.GetPalette(appSettings);
            bool compact = UiStyler.IsCompact(appSettings);
            Font font = new Font("Segoe UI", appSettings.FontSize);
            FontManager.ApplyGlobalFont(this, font);
            UiStyler.ApplyTheme(this, palette, compact);
        }

        private void SaveButton_Click(object? sender, EventArgs e)
        {
            string accent = accentColorTextBox.Text.Trim();
            if (!ThemeManager.TryParseHexColor(accent, out _))
            {
                MessageBox.Show("Accent color must be a valid hex color (example: #0F6CBD).", "Invalid Accent", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }

            appSettings.ThemeMode = themeModeCombo.SelectedItem?.ToString() ?? "Light";
            appSettings.AccentColor = accent;
            appSettings.UiDensity = densityCombo.SelectedItem?.ToString() ?? "Comfortable";
            appSettings.FontSize = int.TryParse(fontSizeCombo.SelectedItem?.ToString(), out int fontSize) ? fontSize : appSettings.FontSize;

            appSettings.ImportPath = importPathTextBox.Text;
            appSettings.PartsPath = partsPathTextBox.Text;

            appSettings.ReverseScrollWheel = reverseScrollCheckBox.Checked;
            appSettings.ShowLineNumbers = showLineNumbersCheckBox.Checked;
            appSettings.ShowStatusHints = showStatusHintsCheckBox.Checked;
            appSettings.UseCompactCommandBar = compactCommandBarCheckBox.Checked;

            if (resetLayoutCheckBox.Checked)
            {
                appSettings.LastWorkspaceLayout = string.Empty;
            }

            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(appSettings, iniFilePath);
            if (!saveResult.Succeeded)
            {
                string message = string.Join(
                    Environment.NewLine,
                    saveResult.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));
                MessageBox.Show(
                    this,
                    $"Settings were not saved. The previous file was preserved.{Environment.NewLine}{Environment.NewLine}{message}",
                    "Settings Save Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                DialogResult = DialogResult.None;
            }
        }
    }
}
