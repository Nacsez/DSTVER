using OpenTK.Graphics.OpenGL4;
using System.Drawing;
using System.Diagnostics;
using DSTVER.Core.Geometry;
using DSTVER.Core.Rendering;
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
            CancelPendingCameraMotion("main form closing");
            ClosePartsListWindow();
            CancelActivePreviewExport("main form closing");
            importWorkspaceGeneration.Invalidate();
            sourceReloadRequests.InvalidateAll();
            partBatchProgress.Reset();
            partProcessingQueue.Dispose();
            CancelAllGeometryPreviewWork();
            geometryBuildCache.Dispose();
            SaveSettingsOnClose();

            if (shaderProgram != 0)
            {
                try
                {
                    glControl.MakeCurrent();
                    inspectionRenderer?.Dispose();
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
                lightGraySurfaceUniformLocation = -1;
                translucentSurfaceUniformLocation = -1;
                orientationXUniformLocation = -1;
                orientationYUniformLocation = -1;
                orientationZUniformLocation = -1;
            }

            meshRenderer?.Dispose();
            renderCube?.Dispose();
        }

        private async void openSettingsFormButton_Click(object? sender, EventArgs e)
        {
            CancelPendingCameraMotion("settings opened");
            int previousArcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                appSettings.FeatureArcSegments);
            string previousOrientationWidgetMode = appSettings.RenderCubeMode;
            int previousOrientationWidgetSize = appSettings.OrientationWidgetSize;
            bool previousShowFace = appSettings.ShowFace;
            PartsListInteractivityState partsListState = SuspendPartsListWindowForSettings();
            DialogResult settingsResult;
            try
            {
                using var settingsForm = new SettingsForm(appSettings, appConfigPath);
                settingsResult = settingsForm.ShowDialog(this);
            }
            finally
            {
                RestorePartsListWindowAfterSettings(partsListState);
            }

            if (settingsResult != DialogResult.OK) return;
            SettingsLoadResult loadResult = SettingsManager.LoadSettingsWithDiagnostics(appConfigPath);
            appSettings = loadResult.Settings;
            int currentArcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                appSettings.FeatureArcSegments);
            AnnounceSettingsDiagnostics(loadResult.Diagnostics);
            orientationCubePress = null;
            if (!string.Equals(
                    previousOrientationWidgetMode,
                    appSettings.RenderCubeMode,
                    StringComparison.OrdinalIgnoreCase) ||
                previousOrientationWidgetSize != appSettings.OrientationWidgetSize ||
                previousShowFace != appSettings.ShowFace)
            {
                Debug.WriteLine(
                    "[DSTVER-ORIENTATION-WIDGET-SETTINGS] " +
                    $"Mode={appSettings.RenderCubeMode}; " +
                    $"Size={appSettings.OrientationWidgetSize}; " +
                    $"ShowNearestFace={appSettings.ShowFace}; " +
                    $"FacePicking={OrientationWidgetPresentation.SupportsFacePicking(GetOrientationWidgetMode())}");
            }
            SyncRenderModeFromSettings();
            ApplyAppTheme();
            ApplyWorkspaceLayout();
            dstvFileReader.SetLineNumbersVisible(appSettings.ShowLineNumbers);
            await ApplySettingsToPartsListWindowAsync();
            if (mainFormClosing || IsDisposed || Disposing)
            {
                return;
            }
            if (previousArcSegments != currentArcSegments)
            {
                await HandleFeatureArcSegmentsChangedAsync(
                    previousArcSegments,
                    currentArcSegments);
            }
            else
            {
                SetStatus("Settings applied.");
            }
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
            Rectangle workingArea = Screen.FromRectangle(candidate).WorkingArea;
            return UiLayoutMetrics.ClampWindowBoundsToWorkingArea(
                candidate,
                workingArea,
                minimumSize);
        }

        private WorkspaceLayoutState CaptureWorkspaceLayout() => new()
        {
            PaneWidthDpi = Math.Max(96, DeviceDpi),
            LeftPaneWidth = GetPersistedLeftPaneWidth(),
            CenterPaneWidth = GetPersistedCenterPaneWidth(),
            RightPaneWidth = GetPersistedRightPaneWidth(),
            InspectorTabIndex = inspectorTabControl.SelectedIndex,
            LeftPaneCollapsed = IsLeftWorkspacePaneCollapsed(),
            RightPaneCollapsed = IsRightInspectorPaneCollapsed(),
            WorkspacePartGroupBy = workspacePartGroupBy?.ToString() ?? string.Empty,
            WorkspacePartSortBy = workspacePartSortBy.ToString(),
            WorkspacePartSortDescending = workspacePartSortDescending
        };

        private void ApplyWorkspaceLayout()
        {
            var layout = WorkspaceLayoutSerializer.DeserializeOrDefault(appSettings.LastWorkspaceLayout);
            int currentDpi = Math.Max(96, DeviceDpi);
            int desiredLeftWidth = UiLayoutMetrics.ScalePixelsBetweenDpi(
                layout.LeftPaneWidth,
                layout.PaneWidthDpi,
                currentDpi);
            int desiredCenterWidth = UiLayoutMetrics.ScalePixelsBetweenDpi(
                layout.CenterPaneWidth,
                layout.PaneWidthDpi,
                currentDpi);
            int desiredRightWidth = UiLayoutMetrics.ScalePixelsBetweenDpi(
                layout.RightPaneWidth,
                layout.PaneWidthDpi,
                currentDpi);
            int leftMinimum = UiLayoutMetrics.ScalePixelsBetweenDpi(180, 96, currentDpi);
            int workspaceMinimum = UiLayoutMetrics.ScalePixelsBetweenDpi(500, 96, currentDpi);
            int centerMinimum = UiLayoutMetrics.ScalePixelsBetweenDpi(350, 96, currentDpi);
            int inspectorMinimum = UiLayoutMetrics.ScalePixelsBetweenDpi(220, 96, currentDpi);
            int safeLeftWidth = UiLayoutMetrics.ClampSplitterDistance(
                desiredLeftWidth,
                splitWorkspace.Width,
                splitWorkspace.SplitterWidth,
                leftMinimum,
                workspaceMinimum);

            // Restore from a known expanded state before applying saved
            // splitter distances so each L/R command can restore the last
            // useful pane width deterministically.
            ApplyWorkspacePanelCollapsedState(
                leftPaneCollapsed: false,
                rightPaneCollapsed: false);

            splitWorkspace.SplitterDistance = safeLeftWidth;

            // The left state changes the width available to the nested
            // center/right splitter, so apply it before calculating the
            // inspector distance. Keep the inspector expanded until its
            // persisted width has also been applied.
            ApplyWorkspacePanelCollapsedState(
                layout.LeftPaneCollapsed,
                rightPaneCollapsed: false);

            // Measure the child width after applying the requested left state
            // because a fully collapsed pane gives the viewport more space.
            splitWorkspace.PerformLayout();
            int targetCenterRightWidth = Math.Max(0, splitCenterRight.Width);
            int targetCenterWidth = layout.RightPaneWidth > 0
                ? targetCenterRightWidth - splitCenterRight.SplitterWidth - desiredRightWidth
                : desiredCenterWidth;
            int safeCenterWidth = UiLayoutMetrics.ClampSplitterDistance(
                targetCenterWidth,
                targetCenterRightWidth,
                splitCenterRight.SplitterWidth,
                centerMinimum,
                inspectorMinimum);
            RememberWorkspacePanelWidths(
                safeLeftWidth,
                targetCenterRightWidth - splitCenterRight.SplitterWidth - safeCenterWidth);

            splitCenterRight.SplitterDistance = safeCenterWidth;
            ApplyWorkspacePanelCollapsedState(
                layout.LeftPaneCollapsed,
                layout.RightPaneCollapsed);

            if (layout.InspectorTabIndex >= 0 && inspectorTabControl.Pages.Count > 0)
                inspectorTabControl.SelectedIndex = Math.Min(layout.InspectorTabIndex, inspectorTabControl.Pages.Count - 1);

            RestoreWorkspacePartViewPreferences(layout);
            RefreshCommandStates();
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
            int propertiesTextHeight = Math.Max(
                propertiesGrid.Font.Height,
                TextRenderer.MeasureText(
                    "Ag",
                    propertiesGrid.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height);
            propertiesGrid.RowHeight = Math.Max(
                compact ? palette.CompactRowHeight : palette.RowHeight,
                propertiesTextHeight + (compact ? 6 : 10));
            propertiesGrid.RowHeightHeader = Math.Max(
                compact ? palette.CompactRowHeight + 4 : palette.RowHeight + 6,
                propertiesTextHeight + (compact ? 10 : 14));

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
            UiStyler.ApplyCardStyle(viewportHudPanel, palette, compact);

            hudViewLabel.ForeColor = palette.TextPrimary;
            hudZoomLabel.ForeColor = palette.TextPrimary;
            hudSelectionLabel.ForeColor = palette.TextPrimary;
            hudStatusLabel.ForeColor = palette.TextPrimary;
            hudStatusLabel.Font = new Font(font.FontFamily, font.SizeInPoints, FontStyle.Bold);
            projectLabel.Text = "WORKSPACE PARTS";
            projectLabel.ForeColor = palette.TextMuted;
            projectLabel.BackColor = Color.Transparent;
            float sectionLabelSize = Math.Max(8f, font.SizeInPoints - 1f);
            projectLabel.Font = new Font(font.FontFamily, sectionLabelSize, FontStyle.Bold);
            ApplyWorkspacePartViewTheme(theme);
            UpdateViewportHudLayout();
            ApplyViewportLegendVisibility();

            if (glInitialized)
            {
                var bg = palette.ViewportBackground;
                GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
                glControl.Invalidate();
            }

            RefreshCommandStates();
        }

        /// <summary>
        /// Applies the independent viewport-legend preference. This deliberately changes
        /// only the WinForms HUD card; the OpenGL scene, contour overlay, markings,
        /// orientation widget, and application footer have separate presentation paths.
        /// </summary>
        private void ApplyViewportLegendVisibility()
        {
            viewportHudPanel.Visible = appSettings.ShowViewportLegend;
            Debug.WriteLine(
                "[DSTVER-VIEWPORT-LEGEND] " +
                $"Visible={appSettings.ShowViewportLegend}; " +
                "Scope=HudPanelOnly");
        }

        private static void ApplyTreeTheme(AntdUI.Tree tree, ThemePalette palette, bool compact)
        {
            tree.BackColor = palette.Card;
            tree.ForeColor = palette.TextPrimary;
            tree.ForeActive = palette.TextPrimary;
            tree.BackActive = palette.Selection;
            tree.BackHover = palette.Hover;
            if (tree is ProjectExplorerTree projectExplorer)
            {
                projectExplorer.GroupSelectionBackColor = palette.Hover;
            }
            tree.Radius = compact ? 4 : 6;
            tree.Gap = compact ? 2 : 4;
        }

        private void UpdateViewportHudLayout()
        {
            int panelPadding = Math.Max(8, appSettings.FontSize - 1);
            int lineGap = Math.Max(4, panelPadding / 2);
            Label[] labels = [hudViewLabel, hudZoomLabel, hudSelectionLabel, hudStatusLabel];
            for (int index = 0; index < labels.Length; index++)
            {
                labels[index].AutoSize = false;
                labels[index].AutoEllipsis = false;
                labels[index].UseMnemonic = false;
            }

            int availableWidth = CalculateViewportHudAvailableWidth(
                viewportHostPanel.ClientSize.Width,
                viewportHudPanel.Left);
            int minimumWidth = Math.Min(260, availableWidth);
            int widestUnwrappedLine = labels.Max(MeasureViewportHudUnwrappedWidth);
            int targetWidth = Math.Min(
                availableWidth,
                Math.Max(minimumWidth, widestUnwrappedLine + (panelPadding * 2)));
            int itemWidth = Math.Max(1, targetWidth - (panelPadding * 2));
            Size[] preferredSizes = labels
                .Select(label => MeasureViewportHudLabel(label, itemWidth))
                .ToArray();

            VerticalStackLayout layout = UiLayoutMetrics.CalculateVerticalStack(
                preferredSizes,
                panelPadding,
                lineGap,
                targetWidth,
                targetWidth);

            for (int index = 0; index < labels.Length; index++)
            {
                labels[index].Bounds = layout.ItemBounds[index];
            }

            viewportHudPanel.Size = layout.ContainerSize;
        }

        internal static int CalculateViewportHudAvailableWidth(
            int hostWidth,
            int leftInset)
        {
            if (hostWidth <= 0)
            {
                return 420;
            }

            return Math.Max(1, hostWidth - (Math.Max(0, leftInset) * 2));
        }

        internal static int MeasureViewportHudUnwrappedWidth(Label label)
        {
            ArgumentNullException.ThrowIfNull(label);
            string text = string.IsNullOrEmpty(label.Text) ? " " : label.Text;
            int measuredLineWidth = text.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Split('\n')
                .Max(line => TextRenderer.MeasureText(
                    string.IsNullOrEmpty(line) ? " " : line,
                    label.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
            return Math.Max(measuredLineWidth, label.GetPreferredSize(Size.Empty).Width);
        }

        internal static Size MeasureViewportHudLabel(Label label, int availableWidth)
        {
            ArgumentNullException.ThrowIfNull(label);
            int safeWidth = Math.Max(1, availableWidth);
            Size preferred = label.GetPreferredSize(new Size(safeWidth, 0));
            return new Size(
                safeWidth,
                Math.Max(label.Font.Height, preferred.Height));
        }

        private void viewportHostPanel_Resize(object sender, EventArgs e) => UpdateViewportHudLayout();
        private void viewportHudLabel_TextChanged(object? sender, EventArgs e) => UpdateViewportHudLayout();
    }
}
