using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    /// <summary>
    /// Collects and validates one named Parts List folder shortcut. Persistence is deliberately
    /// owned by the Parts List so cancelling this dialog cannot mutate shared settings.
    /// </summary>
    internal sealed class PartsListAliasDialog : Form
    {
        private const string IntroductionText =
            "Name a shortcut to another folder of DSTV/NC1 parts.";

        private readonly AppSettings appSettings;
        private readonly HashSet<string> existingAliasNames;
        private readonly TableLayoutPanel rootLayout;
        private readonly Label introductionLabel;
        private readonly Label aliasNameLabel;
        private readonly AntdUI.Input aliasNameInput;
        private readonly Label aliasPathLabel;
        private readonly TableLayoutPanel pathLayout;
        private readonly AntdUI.Input aliasPathInput;
        private readonly AntdUI.Button browseButton;
        private readonly Label validationLabel;
        private readonly FlowLayoutPanel buttonBar;
        private readonly AntdUI.Button addButton;
        private readonly AntdUI.Button cancelButton;
        private readonly ToolTip toolTip;

        internal string AliasName { get; private set; } = string.Empty;

        internal string AliasPath { get; private set; } = string.Empty;

        internal PartsListAliasDialog(
            AppSettings settings,
            IEnumerable<string> existingNames,
            string? initialFolder)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(existingNames);

            appSettings = settings;
            existingAliasNames = existingNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            Text = "Add Parts List Alias";
            AccessibleName = "Add Parts List alias";
            AccessibleDescription =
                "Creates a named shortcut to another folder of NC1 parts.";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(620, 285);

            toolTip = new ToolTip
            {
                AutoPopDelay = 12000,
                InitialDelay = 350,
                ReshowDelay = 100,
                ShowAlways = true
            };

            rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 5,
                Margin = Padding.Empty,
                Padding = new Padding(18)
            };
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            introductionLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                Text = IntroductionText,
                AccessibleName = "Alias instructions"
            };

            aliasNameLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = "Alias name",
                TextAlign = ContentAlignment.MiddleLeft,
                // AntdUI.Input forwards unclaimed characters through dialog-key processing.
                // A label mnemonic here can therefore consume a normal "a" while the user is
                // typing. ProcessCmdKey retains the useful Alt+A shortcut explicitly instead.
                UseMnemonic = false
            };
            aliasNameInput = new AntdUI.Input
            {
                Name = "AliasNameInput",
                Dock = DockStyle.Fill,
                PlaceholderText = string.Empty,
                AllowClear = true,
                Radius = 6,
                AccessibleName = "Alias name",
                AccessibleDescription =
                    "The unique name shown in the Parts List alias dropdown."
            };

            aliasPathLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = "Folder",
                TextAlign = ContentAlignment.MiddleLeft,
                // See aliasNameLabel: Alt+F is handled explicitly without reserving a normal
                // "f" character during text entry.
                UseMnemonic = false
            };
            pathLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            aliasPathInput = new AntdUI.Input
            {
                Name = "AliasPathInput",
                Dock = DockStyle.Fill,
                PlaceholderText = "Full path to a folder of DSTV parts",
                AllowClear = true,
                Radius = 6,
                AccessibleName = "Alias folder",
                AccessibleDescription =
                    "The full path to an existing folder of DSTV or NC1 part files."
            };
            aliasPathInput.Text = string.IsNullOrWhiteSpace(initialFolder)
                ? settings.PartsPath
                : initialFolder.Trim();
            browseButton = new AntdUI.Button
            {
                Name = "BrowseAliasFolderButton",
                Text = "Browse...",
                // The AntdUI width-only auto-size pass can run after TableLayoutPanel has
                // measured its cell and shave the trailing caption/border at larger fonts.
                // Responsive metrics below assign a measured two-dimensional size instead.
                AutoSizeMode = AntdUI.TAutoSize.None,
                Radius = 6,
                BorderWidth = 1f,
                WaveSize = 0,
                AccessibleName = "Browse for alias folder",
                AccessibleRole = AccessibleRole.PushButton
            };
            const string browseDescription = "Choose an existing folder for this alias.";
            browseButton.AccessibleDescription = browseDescription;
            toolTip.SetToolTip(browseButton, browseDescription);
            browseButton.Click += (_, _) => BrowseForFolder();
            pathLayout.Controls.Add(aliasPathInput, 0, 0);
            pathLayout.Controls.Add(browseButton, 1, 0);

            validationLabel = new Label
            {
                Name = "AliasValidationLabel",
                AutoSize = true,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                Visible = false,
                AccessibleName = "Alias validation error",
                AccessibleRole = AccessibleRole.Alert
            };

            buttonBar = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            addButton = new AntdUI.Button
            {
                Name = "AddAliasButton",
                Text = "Add alias",
                Type = AntdUI.TTypeMini.Primary,
                Radius = 6,
                AccessibleName = "Add Parts List alias",
                AccessibleRole = AccessibleRole.PushButton
            };
            cancelButton = new AntdUI.Button
            {
                Name = "CancelAliasButton",
                Text = "Cancel",
                DialogResult = DialogResult.Cancel,
                Radius = 6,
                AccessibleName = "Cancel adding alias",
                AccessibleRole = AccessibleRole.PushButton
            };
            addButton.Click += (_, _) => AcceptAlias();
            buttonBar.Controls.Add(addButton);
            buttonBar.Controls.Add(cancelButton);

            rootLayout.Controls.Add(introductionLabel, 0, 0);
            rootLayout.SetColumnSpan(introductionLabel, 2);
            rootLayout.Controls.Add(aliasNameLabel, 0, 1);
            rootLayout.Controls.Add(aliasNameInput, 1, 1);
            rootLayout.Controls.Add(aliasPathLabel, 0, 2);
            rootLayout.Controls.Add(pathLayout, 1, 2);
            rootLayout.Controls.Add(validationLabel, 0, 3);
            rootLayout.SetColumnSpan(validationLabel, 2);
            rootLayout.Controls.Add(buttonBar, 0, 4);
            rootLayout.SetColumnSpan(buttonBar, 2);
            Controls.Add(rootLayout);

            aliasNameLabel.TabIndex = 0;
            aliasNameInput.TabIndex = 1;
            aliasPathLabel.TabIndex = 2;
            aliasPathInput.TabIndex = 3;
            browseButton.TabIndex = 4;
            addButton.TabIndex = 5;
            cancelButton.TabIndex = 6;
            AcceptButton = addButton;
            CancelButton = cancelButton;

            aliasNameInput.TextChanged += (_, _) => ClearValidationError();
            aliasPathInput.TextChanged += (_, _) => ClearValidationError();
            Shown += (_, _) => aliasNameInput.Focus();

            ApplyTheme();
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyTheme);
            DpiChanged += (_, _) => ApplyTheme();
        }

        internal static bool TryValidateAlias(
            string? candidateName,
            string? candidatePath,
            IEnumerable<string> existingNames,
            out string normalizedName,
            out string normalizedPath,
            out string errorMessage)
        {
            ArgumentNullException.ThrowIfNull(existingNames);

            normalizedName = candidateName?.Trim() ?? string.Empty;
            normalizedPath = string.Empty;
            errorMessage = string.Empty;

            if (normalizedName.Length == 0)
            {
                errorMessage = "Enter an alias name.";
                return false;
            }

            string candidate = normalizedName;
            bool duplicate = existingNames.Any(existing =>
                !string.IsNullOrWhiteSpace(existing) &&
                string.Equals(existing.Trim(), candidate, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                errorMessage = $"An alias named '{normalizedName}' already exists.";
                return false;
            }

            string trimmedPath = candidatePath?.Trim() ?? string.Empty;
            if (trimmedPath.Length == 0)
            {
                errorMessage = "Choose a folder for this alias.";
                return false;
            }

            try
            {
                if (!Path.IsPathFullyQualified(trimmedPath))
                {
                    errorMessage = "Choose a full folder path.";
                    return false;
                }

                normalizedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(trimmedPath));
            }
            catch (Exception exception) when (
                exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                errorMessage = "The folder path is not valid.";
                normalizedPath = string.Empty;
                return false;
            }

            if (!Directory.Exists(normalizedPath))
            {
                errorMessage = "The folder does not exist or is unavailable.";
                normalizedPath = string.Empty;
                return false;
            }

            return true;
        }

        internal static Size CalculateMinimumClientSize(Font font, bool compact, int dpi)
        {
            ArgumentNullException.ThrowIfNull(font);

            int safeDpi = Math.Max(96, dpi);
            int Scale(int logicalPixels) => Math.Max(
                1,
                (int)Math.Ceiling(logicalPixels * safeDpi / 96d));
            Size Measure(string text) => TextRenderer.MeasureText(
                text,
                font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            int textHeight = Measure("Ag").Height;
            int controlHeight = UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                Scale(compact ? 5 : 7),
                Scale(compact ? 34 : 38));
            int padding = Scale(compact ? 14 : 18);
            int rowGap = Scale(compact ? 7 : 10);
            int columnGap = Scale(compact ? 9 : 12);
            int labelWidth = Math.Max(Measure("Alias name").Width, Measure("Folder").Width);
            int browseWidth = Math.Max(Scale(88), Measure("Browse...").Width + Scale(42));
            int inputWidth = Scale(280);
            int buttonHeight = UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                Scale(compact ? 5 : 7),
                Scale(compact ? 34 : 38));
            int validationHeight = Math.Max(textHeight, Scale(18));
            int introductionHeight = Math.Max(textHeight, Scale(18));
            int fieldContentWidth =
                labelWidth + columnGap + inputWidth + columnGap + browseWidth;
            // Keep the short instruction on one line. If it wraps, TableLayoutPanel's percent
            // validation row is measured before the label grows and can push the bottom command
            // row outside the fixed dialog at larger fonts.
            int introductionWidth = TextRenderer.MeasureText(
                IntroductionText,
                font,
                Size.Empty,
                TextFormatFlags.SingleLine).Width;
            int contentWidth = Math.Max(fieldContentWidth, introductionWidth);

            return new Size(
                (padding * 2) + contentWidth,
                (padding * 2) + introductionHeight + (controlHeight * 2) +
                validationHeight + buttonHeight + (rowGap * 4));
        }

        private void AcceptAlias()
        {
            if (!TryValidateAlias(
                    aliasNameInput.Text,
                    aliasPathInput.Text,
                    existingAliasNames,
                    out string name,
                    out string path,
                    out string error))
            {
                ShowValidationError(error);
                if (string.IsNullOrWhiteSpace(aliasNameInput.Text) ||
                    existingAliasNames.Contains(aliasNameInput.Text.Trim()))
                {
                    aliasNameInput.Focus();
                }
                else
                {
                    aliasPathInput.Focus();
                }
                return;
            }

            AliasName = name;
            AliasPath = path;
            validationLabel.Visible = false;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void BrowseForFolder()
        {
            string selectedPath = aliasPathInput.Text.Trim();
            using var folderDialog = new FolderBrowserDialog
            {
                Description = "Select the folder of DSTV/NC1 parts for this alias.",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true,
                SelectedPath = Directory.Exists(selectedPath)
                    ? selectedPath
                    : (Directory.Exists(appSettings.PartsPath) ? appSettings.PartsPath : string.Empty)
            };
            if (folderDialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            aliasPathInput.Text = folderDialog.SelectedPath;
            ClearValidationError();
        }

        private void ClearValidationError()
        {
            if (!validationLabel.Visible)
            {
                return;
            }

            validationLabel.Text = string.Empty;
            validationLabel.Visible = false;
        }

        private void ShowValidationError(string message)
        {
            validationLabel.Text = message;
            validationLabel.Visible = true;
            validationLabel.AccessibleDescription = message;
            rootLayout.PerformLayout();
        }

        private void ApplyTheme()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            ThemePalette palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            FontManager.ApplyGlobalFont(this, theme.CreateFont());
            UiStyler.ApplyTheme(this, palette, theme.Compact);

            aliasNameInput.BackColor = palette.InputSurface;
            aliasNameInput.ForeColor = palette.TextPrimary;
            aliasNameInput.BorderColor = palette.Border;
            aliasNameInput.BorderHover = palette.Hover;
            aliasNameInput.BorderActive = palette.Focus;
            aliasPathInput.BackColor = palette.InputSurface;
            aliasPathInput.ForeColor = palette.TextPrimary;
            aliasPathInput.BorderColor = palette.Border;
            aliasPathInput.BorderHover = palette.Hover;
            aliasPathInput.BorderActive = palette.Focus;
            validationLabel.ForeColor = palette.Danger;
            introductionLabel.ForeColor = palette.TextMuted;
            UiStyler.ApplyAntdButtonTheme(
                browseButton,
                palette,
                UiButtonEmphasis.Neutral);
            UiStyler.ApplyAntdButtonTheme(
                addButton,
                palette,
                UiButtonEmphasis.Primary);
            UiStyler.ApplyAntdButtonTheme(
                cancelButton,
                palette,
                UiButtonEmphasis.Neutral);

            UpdateResponsiveMetrics(theme);
            Invalidate(true);
        }

        private void UpdateResponsiveMetrics(ThemeContext theme)
        {
            int spacing = ScaleLogical(theme.Compact ? 14 : 18);
            int rowGap = ScaleLogical(theme.Compact ? 7 : 10);
            int columnGap = ScaleLogical(theme.Compact ? 9 : 12);
            rootLayout.Padding = new Padding(spacing);
            introductionLabel.Margin = new Padding(0, 0, 0, rowGap);
            aliasNameLabel.Margin = new Padding(0, 0, columnGap, rowGap);
            aliasNameInput.Margin = new Padding(0, 0, 0, rowGap);
            aliasPathLabel.Margin = new Padding(0, 0, columnGap, rowGap);
            pathLayout.Margin = new Padding(0, 0, 0, rowGap);
            aliasPathInput.Margin = new Padding(0, 0, columnGap, 0);
            validationLabel.Margin = new Padding(0, 0, 0, rowGap);

            int textHeight = TextRenderer.MeasureText(
                "Ag",
                Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int controlHeight = UiLayoutMetrics.CalculateTextControlHeight(
                textHeight,
                ScaleLogical(theme.Compact ? 5 : 7),
                ScaleLogical(theme.Compact ? 34 : 38));
            aliasNameInput.MinimumSize = new Size(ScaleLogical(180), controlHeight);
            aliasPathInput.MinimumSize = new Size(ScaleLogical(180), controlHeight);

            Size browseSize = CalculateButtonSize(browseButton.Text, controlHeight, 42);
            browseButton.MinimumSize = browseSize;
            browseButton.Size = browseSize;
            browseButton.Margin = Padding.Empty;
            Size addSize = CalculateButtonSize(addButton.Text, controlHeight, 40);
            addButton.MinimumSize = addSize;
            addButton.Size = addSize;
            addButton.Margin = Padding.Empty;
            Size cancelSize = CalculateButtonSize(cancelButton.Text, controlHeight, 40);
            cancelButton.MinimumSize = cancelSize;
            cancelButton.Size = cancelSize;
            cancelButton.Margin = new Padding(0, 0, ScaleLogical(8), 0);

            Size minimumClient = CalculateMinimumClientSize(Font, theme.Compact, DeviceDpi);
            MinimumSize = SizeFromClientSize(minimumClient);
            ClientSize = new Size(
                Math.Max(ClientSize.Width, minimumClient.Width),
                Math.Max(ClientSize.Height, minimumClient.Height));
            rootLayout.PerformLayout();
        }

        private Size CalculateButtonSize(string? text, int minimumHeight, int horizontalPadding)
        {
            Size caption = TextRenderer.MeasureText(
                text ?? string.Empty,
                Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return new Size(
                Math.Max(ScaleLogical(80), caption.Width + ScaleLogical(horizontalPadding)),
                Math.Max(minimumHeight, caption.Height + ScaleLogical(10)));
        }

        private int ScaleLogical(int logicalPixels) => Math.Max(
            1,
            (int)Math.Ceiling(logicalPixels * Math.Max(96, DeviceDpi) / 96d));

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys modifiers = keyData & Keys.Modifiers;
            Keys keyCode = keyData & Keys.KeyCode;
            if (modifiers == Keys.Alt && keyCode == Keys.A)
            {
                aliasNameInput.Focus();
                return true;
            }

            if (modifiers == Keys.Alt && keyCode == Keys.F)
            {
                aliasPathInput.Focus();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                toolTip.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
