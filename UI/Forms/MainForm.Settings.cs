using OpenTK.Graphics.OpenGL;
using System.Drawing;
using System.Diagnostics;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private void MainForm_Load(object sender, EventArgs e)
        {
            LoadSettingsOnLaunch();
            ApplyAppTheme();
            UpdateHud();

            BeginInvoke(new Action(() =>
            {
                ApplyWorkspaceLayout();
                RefreshCommandStates();
            }));
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            mainFormClosing = true;
            importBatchProcessingCancellation?.Cancel();
            geometryWorkCoordinator.Dispose();
            geometryBuildCache.Dispose();
            SaveSettingsOnClose();

            if (shaderProgram != 0)
            {
                try
                {
                    glControl.MakeCurrent();
                    GL.DeleteProgram(shaderProgram);
                }
                catch
                {
                    // Ignore cleanup failures during shutdown.
                }

                shaderProgram = 0;
                mvpUniformLocation = -1;
                renderModeUniformLocation = -1;
                lightDirectionUniformLocation = -1;
                ambientUniformLocation = -1;
                baseAlphaUniformLocation = -1;
                useForcedColorUniformLocation = -1;
                forcedColorUniformLocation = -1;
                clipDepthBiasUniformLocation = -1;
                cameraPositionUniformLocation = -1;
                surfaceBaseUniformLocation = -1;
                orientationXUniformLocation = -1;
                orientationYUniformLocation = -1;
                orientationZUniformLocation = -1;
            }

            meshRenderer?.Dispose();
            renderCube?.Dispose();
        }

        private void openSettingsFormButton_Click(object? sender, EventArgs e)
        {
            using var settingsForm = new SettingsForm(appSettings, appConfigPath);
            if (settingsForm.ShowDialog(this) != DialogResult.OK) return;
            SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(appConfigPath);
            appSettings = loadResult.Settings;
            AnnounceSettingsDiagnostics(loadResult.Diagnostics);
            SyncRenderModeFromSettings();
            ApplyWorkspaceLayout();
            ApplyAppTheme();
            dstvFileReader.SetLineNumbersVisible(appSettings.ShowLineNumbers);
            SetStatus("Settings applied.");
        }

        private void LoadSettingsOnLaunch()
        {
            appConfigPath = SettingsManager.GetIniFilePath("appConfig.ini");
            SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(appConfigPath);
            appSettings = loadResult.Settings;
            AnnounceSettingsDiagnostics(loadResult.Diagnostics);
            SyncRenderModeFromSettings();

            var windowSettings = SettingsManager.LoadDialogIntSettings("MainForm:main");
            Rectangle defaultBounds = Bounds;
            Rectangle restoredBounds = GetRestoredWindowBounds(windowSettings, defaultBounds, MinimumSize);

            bool hasSavedPosition = windowSettings.ContainsKey("X") && windowSettings.ContainsKey("Y");
            if (hasSavedPosition)
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = restoredBounds;
            }
            else
            {
                Size = restoredBounds.Size;
            }

            var stateSettings = SettingsManager.LoadDialogSettings("MainForm:main");
            WindowState = stateSettings.TryGetValue("Maximized", out bool max) && max ? FormWindowState.Maximized : FormWindowState.Normal;

            ApplyWorkspaceLayout();
            BuildCommandStrip();
        }

        private void SaveSettingsOnClose()
        {
            var settings = new Dictionary<string, int>();
            var stateSettings = new Dictionary<string, bool>();
            stateSettings["Maximized"] = WindowState == FormWindowState.Maximized;

            Rectangle boundsToSave = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            settings["Width"] = boundsToSave.Width;
            settings["Height"] = boundsToSave.Height;
            settings["X"] = boundsToSave.X;
            settings["Y"] = boundsToSave.Y;

            appSettings.LastWorkspaceLayout = WorkspaceLayoutSerializer.Serialize(CaptureWorkspaceLayout());
            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(appSettings, appConfigPath);
            if (!saveResult.Succeeded)
            {
                string message = string.Join(
                    " | ",
                    saveResult.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));
                Debug.WriteLine(message);
                SetStatus($"Settings were not saved: {message}");
            }
            SettingsManager.SaveDialogIntSettings("MainForm:main", settings);
            SettingsManager.SaveDialogSettings("MainForm:main", stateSettings);
        }

        private void AnnounceSettingsDiagnostics(IEnumerable<SettingsDiagnostic> diagnostics)
        {
            SettingsDiagnostic[] findings = diagnostics.ToArray();
            foreach (SettingsDiagnostic diagnostic in findings)
            {
                Debug.WriteLine($"[{diagnostic.Code}] {diagnostic.Message}");
            }

            SettingsDiagnostic? primary = findings
                .OrderByDescending(diagnostic => diagnostic.Severity)
                .FirstOrDefault();
            if (primary is not null)
            {
                SetStatus($"Settings: {primary.Message}");
            }
        }

        private static Rectangle GetRestoredWindowBounds(Dictionary<string, int> windowSettings, Rectangle fallbackBounds, Size minimumSize)
        {
            int minWidth = Math.Max(100, minimumSize.Width);
            int minHeight = Math.Max(100, minimumSize.Height);

            int width = windowSettings.TryGetValue("Width", out int savedWidth)
                ? Math.Max(minWidth, savedWidth)
                : Math.Max(minWidth, fallbackBounds.Width);
            int height = windowSettings.TryGetValue("Height", out int savedHeight)
                ? Math.Max(minHeight, savedHeight)
                : Math.Max(minHeight, fallbackBounds.Height);

            int x = windowSettings.TryGetValue("X", out int savedX) ? savedX : fallbackBounds.X;
            int y = windowSettings.TryGetValue("Y", out int savedY) ? savedY : fallbackBounds.Y;

            var candidate = new Rectangle(x, y, width, height);
            if (IsBoundsVisibleOnAnyScreen(candidate))
            {
                return candidate;
            }

            Rectangle workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
            width = Math.Min(width, workingArea.Width);
            height = Math.Min(height, workingArea.Height);
            int centeredX = workingArea.Left + (workingArea.Width - width) / 2;
            int centeredY = workingArea.Top + (workingArea.Height - height) / 2;
            return new Rectangle(centeredX, centeredY, width, height);
        }

        private static bool IsBoundsVisibleOnAnyScreen(Rectangle bounds)
        {
            const int MinVisiblePixels = 80;

            foreach (Screen screen in Screen.AllScreens)
            {
                Rectangle visibleArea = Rectangle.Intersect(screen.WorkingArea, bounds);
                if (visibleArea.Width >= MinVisiblePixels && visibleArea.Height >= MinVisiblePixels)
                {
                    return true;
                }
            }

            return false;
        }

        private WorkspaceLayoutState CaptureWorkspaceLayout() => new()
        {
            LeftPaneWidth = splitWorkspace.SplitterDistance,
            CenterPaneWidth = splitCenterRight.SplitterDistance,
            InspectorTabIndex = inspectorTabControl.SelectedIndex,
            LeftPaneCollapsed = splitWorkspace.Panel1Collapsed,
            RightPaneCollapsed = splitCenterRight.Panel2Collapsed,
            CompactCommandBar = appSettings.UseCompactCommandBar
        };

        private void ApplyWorkspaceLayout()
        {
            var layout = WorkspaceLayoutSerializer.DeserializeOrDefault(appSettings.LastWorkspaceLayout);
            splitWorkspace.Panel1Collapsed = layout.LeftPaneCollapsed;
            splitCenterRight.Panel2Collapsed = layout.RightPaneCollapsed;

            if (!splitWorkspace.Panel1Collapsed)
                splitWorkspace.SplitterDistance = Math.Max(180, Math.Min(layout.LeftPaneWidth, Math.Max(181, splitWorkspace.Width - 500)));

            if (!splitCenterRight.Panel2Collapsed)
                splitCenterRight.SplitterDistance = Math.Max(350, Math.Min(layout.CenterPaneWidth, Math.Max(351, splitCenterRight.Width - 220)));

            if (layout.InspectorTabIndex >= 0 && inspectorTabControl.Pages.Count > 0)
                inspectorTabControl.SelectedIndex = Math.Min(layout.InspectorTabIndex, inspectorTabControl.Pages.Count - 1);

            if (!string.IsNullOrWhiteSpace(appSettings.LastWorkspaceLayout))
            {
                appSettings.UseCompactCommandBar = layout.CompactCommandBar;
            }
        }

        private void ApplyAppTheme()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            viewportVisualPalette = ViewportVisualContract.ForTheme(
                theme.EffectiveMode == ThemeMode.Dark
                    ? ViewportTheme.Dark
                    : ViewportTheme.Light);
            bool compact = theme.Compact;
            Font font = theme.CreateFont();
            FontManager.ApplyGlobalFont(this, font);
            BuildCommandStrip();
            UiStyler.ApplyTheme(this, palette, compact);
            commandStrip.ApplyTheme(theme);
            statusBar.ApplyTheme(theme);
            inspectorTabControl.Fill = palette.Accent;
            inspectorTabControl.FillActive = palette.Pressed;
            inspectorTabControl.FillHover = palette.Hover;
            inspectorTabControl.ForeColor = palette.TextPrimary;
            inspectorTabControl.ScrollBack = palette.InputSurface;
            inspectorTabControl.ScrollBackHover = palette.Hover;
            inspectorTabControl.ScrollFore = palette.TextMuted;
            inspectorTabControl.ScrollForeHover = palette.TextPrimary;
            inspectorTabControl.Type = AntdUI.TabType.Line;
            ApplyTreeTheme(projectTreeView, palette, compact);
            ApplyTreeTheme(importQueueListBox, palette, compact);
            dstvFileReader.ApplyTheme(palette, compact);
            dstvFileReader.SetLineNumbersVisible(appSettings.ShowLineNumbers);
            propertiesGrid.Font = new Font(font.FontFamily, font.SizeInPoints, FontStyle.Regular);
            propertiesGrid.BackColor = palette.Card;
            propertiesGrid.ForeColor = palette.TextPrimary;
            propertiesGrid.ColumnBack = palette.Chrome;
            propertiesGrid.ColumnFore = palette.TextPrimary;
            propertiesGrid.BorderColor = palette.SoftBorder;
            propertiesGrid.RowHoverBg = palette.Hover;
            propertiesGrid.RowSelectedBg = palette.Selection;
            propertiesGrid.RowSelectedFore = palette.TextPrimary;
            propertiesGrid.CellFocusedBg = palette.Selection;
            propertiesGrid.CellFocusedBorder = palette.Focus;
            propertiesGrid.RowHeight = compact ? palette.CompactRowHeight : palette.RowHeight;
            propertiesGrid.RowHeightHeader = compact ? palette.CompactRowHeight + 4 : palette.RowHeight + 6;

            splitWorkspace.Panel1.BackColor = palette.Surface;
            splitWorkspace.Panel2.BackColor = palette.Surface;
            splitWorkspace.SplitterBack = palette.Separator;
            splitWorkspace.SplitterBackMove = palette.Hover;
            splitWorkspace.ArrowColor = palette.TextMuted;
            splitWorkspace.ArrawColorHover = palette.TextPrimary;
            splitCenterRight.Panel1.BackColor = palette.Surface;
            splitCenterRight.Panel2.BackColor = palette.Surface;
            splitCenterRight.SplitterBack = palette.Separator;
            splitCenterRight.SplitterBackMove = palette.Hover;
            splitCenterRight.ArrowColor = palette.TextMuted;
            splitCenterRight.ArrawColorHover = palette.TextPrimary;
            viewportHostPanel.BackColor = palette.ViewportBackground;
            exportButtonsFlow.BackColor = palette.Surface;
            int exportPadding = compact ? 6 : 10;
            exportButtonsFlow.Padding = new Padding(exportPadding);
            UiStyler.ApplyCardStyle(viewportHudPanel, palette, compact);
            ApplyInlineActionTheme(exportSTLInlineButton, theme, "export-stl");
            ApplyInlineActionTheme(exportSTEPInlineButton, theme, "export-step");
            ApplyInlineActionTheme(captureInlineButton, theme, "screenshot");
            exportSTLDescriptionLabel.ForeColor = exportSTLInlineButton.Enabled ? palette.TextMuted : palette.DisabledText;
            exportSTEPDescriptionLabel.ForeColor = exportSTEPInlineButton.Enabled ? palette.TextMuted : palette.DisabledText;
            captureDescriptionLabel.ForeColor = palette.TextMuted;
            UpdateExportButtonLayout();

            hudViewLabel.ForeColor = palette.TextPrimary;
            hudZoomLabel.ForeColor = palette.TextPrimary;
            hudSelectionLabel.ForeColor = palette.TextPrimary;
            hudStatusLabel.ForeColor = palette.TextPrimary;
            hudStatusLabel.Font = new Font(font.FontFamily, font.SizeInPoints, FontStyle.Bold);
            orientationFaceLabel.ForeColor = palette.TextPrimary;
            orientationFaceLabel.Font = new Font(
                font.FontFamily,
                Math.Max(8f, font.SizeInPoints - 0.5f),
                FontStyle.Bold);
            orientationFaceLabel.Visible = appSettings.ShowFace;
            UiStyler.ApplyCardStyle(orientationFaceLabel, palette, compact);
            projectLabel.Text = "PROJECT EXPLORER";
            queueLabel.Text = "IMPORT QUEUE";
            projectLabel.ForeColor = palette.TextMuted;
            queueLabel.ForeColor = palette.TextMuted;
            projectLabel.BackColor = Color.Transparent;
            queueLabel.BackColor = Color.Transparent;
            float sectionLabelSize = Math.Max(8f, font.SizeInPoints - 1f);
            projectLabel.Font = new Font(font.FontFamily, sectionLabelSize, FontStyle.Bold);
            queueLabel.Font = new Font(font.FontFamily, sectionLabelSize, FontStyle.Bold);
            UpdateViewportHudLayout();
            UpdateOrientationWidgetLayout();

            if (glInitialized)
            {
                var bg = palette.ViewportBackground;
                GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
                glControl.Invalidate();
            }

            RefreshCommandStates();
        }

        private static void ApplyTreeTheme(AntdUI.Tree tree, ThemePalette palette, bool compact)
        {
            tree.BackColor = palette.Card;
            tree.ForeColor = palette.TextPrimary;
            tree.ForeActive = palette.TextPrimary;
            tree.BackActive = palette.Selection;
            tree.BackHover = palette.Hover;
            tree.Radius = compact ? 4 : 6;
            tree.Gap = compact ? 2 : 4;
        }

        private void ApplyInlineActionTheme(AntdUI.Button button, ThemeContext theme, string iconId)
        {
            ThemePalette palette = theme.Palette;
            bool fullIcons = string.Equals(
                appSettings.ButtonIconMode,
                "Full",
                StringComparison.OrdinalIgnoreCase);
            Image? fullIcon = fullIcons
                ? BrandIconProvider.GetRibbonIcon(iconId, palette)
                : null;
            button.Icon = fullIcon;
            button.IconSvg = fullIcons && fullIcon is not null
                ? null
                : FluentIconCatalog.Get(
                    iconId,
                    button.Enabled ? palette.TextPrimary : palette.DisabledText);
            button.IconPosition = AntdUI.TAlignMini.Left;
            button.IconSize = new Size(22, 22);
            button.Radius = theme.Compact ? 4 : 6;
            button.BorderWidth = 1f;
            button.DefaultBorderColor = palette.Border;
            button.BackColor = palette.Card;
            button.BackHover = palette.Hover;
            button.BackActive = palette.Pressed;
            button.ForeColor = button.Enabled ? palette.TextPrimary : palette.DisabledText;
        }

        private void UpdateViewportHudLayout()
        {
            int panelPadding = Math.Max(8, appSettings.FontSize - 1);
            int lineGap = Math.Max(4, panelPadding / 2);
            Label[] labels = [hudViewLabel, hudZoomLabel, hudSelectionLabel, hudStatusLabel];
            Size[] preferredSizes = labels
                .Select(label => TextRenderer.MeasureText(
                    label.Text,
                    label.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix))
                .ToArray();

            int availableWidth = viewportHostPanel.ClientSize.Width > 0
                ? Math.Max(120, viewportHostPanel.ClientSize.Width - (viewportHudPanel.Left * 2))
                : 420;
            int minimumWidth = Math.Min(260, availableWidth);
            VerticalStackLayout layout = UiLayoutMetrics.CalculateVerticalStack(
                preferredSizes,
                panelPadding,
                lineGap,
                minimumWidth,
                availableWidth);

            for (int index = 0; index < labels.Length; index++)
            {
                labels[index].AutoSize = false;
                labels[index].AutoEllipsis = true;
                labels[index].Bounds = layout.ItemBounds[index];
            }

            viewportHudPanel.Size = layout.ContainerSize;
        }

        private void exportButtonsFlow_Resize(object sender, EventArgs e) => UpdateExportButtonLayout();
        private void viewportHostPanel_Resize(object sender, EventArgs e)
        {
            UpdateViewportHudLayout();
            UpdateOrientationWidgetLayout();
        }

        private void UpdateOrientationWidgetLayout()
        {
            CanonicalCameraView nearestFace =
                OrientationFaceResolver.GetNearestFace(cameraState.Orientation);
            orientationFaceLabel.Text = $"Viewing: {nearestFace}";
            orientationFaceLabel.Visible = appSettings.ShowFace;
            if (!orientationFaceLabel.Visible || glControl.Width <= 0 || glControl.Height <= 0)
            {
                return;
            }

            DevicePixelRect cubeViewport = GetOrientationCubeViewport();
            int labelHeight = Math.Max(
                28,
                TextRenderer.MeasureText(
                    orientationFaceLabel.Text,
                    orientationFaceLabel.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height + 10);
            int labelWidth = Math.Max(
                120,
                TextRenderer.MeasureText(
                    orientationFaceLabel.Text,
                    orientationFaceLabel.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 20);
            labelWidth = Math.Min(labelWidth, Math.Max(1, glControl.ClientSize.Width));
            int centerX = (int)Math.Round(cubeViewport.X + (cubeViewport.Width / 2f));
            int left = Math.Clamp(
                centerX - (labelWidth / 2),
                0,
                Math.Max(0, glControl.ClientSize.Width - labelWidth));
            int top = Math.Min(
                Math.Max(0, glControl.ClientSize.Height - labelHeight),
                (int)Math.Round(cubeViewport.Y + cubeViewport.Height + 6f));
            orientationFaceLabel.Bounds = new Rectangle(left, top, labelWidth, labelHeight);
            orientationFaceLabel.BringToFront();
            viewportHudPanel.BringToFront();
        }

        private void UpdateExportButtonLayout()
        {
            var buttons = new[] { exportSTLInlineButton, exportSTEPInlineButton, captureInlineButton };
            int measuredTextHeight = buttons.Max(button => TextRenderer.MeasureText(
                button.Text,
                button.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height);
            int measuredTextWidth = buttons.Max(button => TextRenderer.MeasureText(
                button.Text,
                button.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width);
            int targetHeight = UiLayoutMetrics.CalculateTextControlHeight(
                measuredTextHeight,
                UiStyler.IsCompact(appSettings) ? 8 : 10,
                UiStyler.IsCompact(appSettings) ? 44 : 52);
            int contentMinimumWidth = Math.Max(
                140,
                measuredTextWidth + buttons.Max(button => button.Padding.Horizontal) + 12);
            int availableWidth = exportButtonsFlow.ClientSize.Width -
                exportButtonsFlow.Padding.Horizontal -
                SystemInformation.VerticalScrollBarWidth -
                4;
            int targetWidth = Math.Max(contentMinimumWidth, availableWidth);
            int verticalGap = Math.Max(8, (int)Math.Ceiling(appSettings.FontSize * 0.7f));

            foreach (AntdUI.Button button in buttons)
            {
                button.MinimumSize = new Size(contentMinimumWidth, targetHeight);
                button.Margin = new Padding(0, 0, 0, verticalGap);
                button.Size = new Size(targetWidth, targetHeight);
            }
        }
    }
}
