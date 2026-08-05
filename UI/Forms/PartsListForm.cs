using System.ComponentModel;
using DSTVER.Core.Diagnostics;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;

namespace DSTVER.UI.Forms
{
    public class PartsListForm : Form
    {
        private static readonly (string Title, int SourceLine)[] PartFields =
        [
            ("Order Identification", 3), ("Drawing Identification", 4),
            ("Phase Identification", 5), ("Piece Identification", 6),
            ("Steel Quality", 7), ("Quantity Of Pieces", 8), ("Profile", 9),
            ("Code Profile", 10), ("Length", 11), ("Profile Height", 12),
            ("Flange Width", 13), ("Flange Thickness", 14), ("Web Thickness", 15),
            ("Radius", 16), ("Weight By Meter", 17), ("Painting Surface By Meter", 18),
            ("Web Start Cut", 19), ("Web End Cut", 20), ("Flange Start Cut", 21),
            ("Flange End Cut", 22)
        ];

        private readonly AppSettings appSettings;
        private readonly string appConfigPath;
        private readonly RangeSelectableTable partsGridView;
        private readonly Panel filterPanel;
        private readonly Panel filterCanvas;
        private readonly Panel bannerPanel;
        private readonly Label bannerLabel;
        private readonly System.Windows.Forms.Timer bannerTimer;
        private readonly TableLayoutPanel partsPathBar;
        private readonly AntdUI.Input partsPathInput;
        private readonly AntdUI.Button browsePartsPathButton;
        private readonly AntdUI.Button refreshButton;
        private readonly FlowLayoutPanel commandStrip;
        private readonly AntdUI.Button importButton;
        private readonly AntdUI.Button columnsButton;
        private readonly AntdUI.Button bestFitButton;
        private readonly AntdUI.Button clearFiltersButton;
        private readonly ContextMenuStrip columnsMenu;
        private readonly System.Windows.Forms.Timer filterLayoutTimer;
        private readonly Panel footerPanel;
        private readonly Label footerSummaryLabel;
        private readonly Label footerSelectionLabel;
        private readonly ToolTip toolTip;
        private readonly Dictionary<AntdUI.Column, AntdUI.Input> filterControls = new();
        private List<PartRow> allRows = new();
        private List<PartRow> visibleRows = new();
        private bool suppressGridStatePersistence = true;
        private int lastFilterLayoutSignature;
        private int dragSelectionAnchorRow = -1;
        private int dragSelectionLastRow = -1;
        private Point dragSelectionPointer;
        private bool dragSelectionPointerTracked;
        private ThemePalette palette = ThemeManager.GetPalette(new AppSettings());
        private bool updatingResponsiveLayout;

        public event Action<string>? FileImported;
        public event Action<IReadOnlyList<string>>? FilesImported;

        public PartsListForm(AppSettings settings, string configPath)
        {
            appSettings = settings;
            appConfigPath = configPath;
            Text = "Parts List";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MinimumSize = new Size(760, 420);

            var sizeSettings = SettingsManager.LoadDialogIntSettings("PartsListForm:main");
            var restoredBounds = GetRestoredWindowBounds(sizeSettings, new Rectangle(Location, new Size(1200, 700)), MinimumSize);
            if (sizeSettings.ContainsKey("X") && sizeSettings.ContainsKey("Y"))
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = restoredBounds;
            }
            else Size = restoredBounds.Size;
            var stateSettings = SettingsManager.LoadDialogSettings("PartsListForm:main");
            WindowState = stateSettings.TryGetValue("Maximized", out bool maximized) && maximized
                ? FormWindowState.Maximized
                : FormWindowState.Normal;

            toolTip = new ToolTip { ShowAlways = true };

            partsPathBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 54,
                Padding = new Padding(8),
                Margin = Padding.Empty,
                ColumnCount = 4,
                RowCount = 1
            };
            partsPathBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            partsPathBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            partsPathBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44f));
            partsPathBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            partsPathBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            var partsPathLabel = new Label
            {
                Text = "Parts folder",
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 0, 12, 0)
            };
            partsPathInput = new AntdUI.Input
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 8, 0),
                PlaceholderText = "Folder containing NC1 parts",
                AllowClear = true,
                Radius = 6
            };
            partsPathInput.Text = SettingsManager.LoadSettings(appConfigPath).PartsPath;
            partsPathInput.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                RefreshPartsFromPath();
            };
            browsePartsPathButton = new AntdUI.Button
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 8, 0),
                Radius = 6,
                BorderWidth = 1f,
                WaveSize = 0,
                AccessibleName = "Select parts folder",
                AccessibleRole = AccessibleRole.PushButton
            };
            toolTip.SetToolTip(browsePartsPathButton, "Select parts folder");
            browsePartsPathButton.Click += (_, _) => BrowseForPartsFolder();
            refreshButton = CreateCommandButton("Refresh");
            refreshButton.Dock = DockStyle.Fill;
            refreshButton.Margin = Padding.Empty;
            refreshButton.Click += (_, _) => RefreshPartsFromPath();
            toolTip.SetToolTip(refreshButton, "Reload NC1 parts from the selected folder");
            partsPathBar.Controls.Add(partsPathLabel, 0, 0);
            partsPathBar.Controls.Add(partsPathInput, 1, 0);
            partsPathBar.Controls.Add(browsePartsPathButton, 2, 0);
            partsPathBar.Controls.Add(refreshButton, 3, 0);

            commandStrip = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                Padding = new Padding(8),
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                AutoScroll = true
            };
            importButton = CreateCommandButton("Import selected", primary: true);
            columnsButton = CreateCommandButton("Columns");
            bestFitButton = CreateCommandButton("Use Best Fit");
            clearFiltersButton = CreateCommandButton("Clear filters");
            importButton.Click += ImportSelectedFile;
            bestFitButton.Click += (_, _) => UseBestFitColumns();
            clearFiltersButton.Click += (_, _) => ClearFilters();
            toolTip.SetToolTip(importButton, "Import every selected part into the viewer");
            toolTip.SetToolTip(columnsButton, "Choose the columns displayed in the parts table");
            toolTip.SetToolTip(bestFitButton, "Size every column to fit its heading and loaded values");
            toolTip.SetToolTip(clearFiltersButton, "Clear every column filter");
            commandStrip.Controls.Add(importButton);
            commandStrip.Controls.Add(CreateCommandSeparator());
            commandStrip.Controls.Add(columnsButton);
            commandStrip.Controls.Add(bestFitButton);
            commandStrip.Controls.Add(CreateCommandSeparator());
            commandStrip.Controls.Add(clearFiltersButton);

            columnsMenu = new ContextMenuStrip { ShowImageMargin = false };
            columnsButton.Click += (_, _) => columnsMenu.Show(columnsButton, new Point(0, columnsButton.Height));

            bannerLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 4, 12, 4),
                AutoEllipsis = false,
                UseMnemonic = false
            };
            bannerPanel = new Panel { Dock = DockStyle.Top, Height = 32, Visible = false };
            bannerPanel.Controls.Add(bannerLabel);
            bannerTimer = new System.Windows.Forms.Timer { Interval = 2800 };
            bannerTimer.Tick += (_, _) => { bannerTimer.Stop(); bannerPanel.Visible = false; };

            filterPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                Padding = Padding.Empty
            };
            filterCanvas = new Panel { Location = Point.Empty, Margin = Padding.Empty };
            filterPanel.Controls.Add(filterCanvas);
            filterPanel.Resize += (_, _) => SynchronizeFilterLayout(force: true);
            filterLayoutTimer = new System.Windows.Forms.Timer { Interval = 50 };
            filterLayoutTimer.Tick += (_, _) => SynchronizeFilterLayout();
            partsGridView = new RangeSelectableTable
            {
                Dock = DockStyle.Fill,
                MultipleRows = true,
                ColumnDragSort = true,
                EnableHeaderResizing = true,
                AutoSizeColumnsMode = AntdUI.ColumnsMode.Auto,
                FixedHeader = true,
                EmptyText = "No NC1 parts found",
                ClipboardCopy = true,
                EnableFocusNavigation = true,
                FocusNavigationAutoSelectRow = true
            };
            partsGridView.ScrollBar.ValueXChanged += (_, _) => SynchronizeFilterLayout(force: true);
            partsGridView.ScrollBar.ValueYChanged += (_, _) => PartsGridView_VerticalScrollChanged();
            partsGridView.DoubleClick += PartsGridView_DoubleClick;
            partsGridView.MouseDown += PartsGridView_MouseDown;
            partsGridView.MouseMove += PartsGridView_MouseMove;
            partsGridView.MouseUp += (_, _) =>
            {
                ResetDragSelection();
                SynchronizeFilterLayout(force: true);
                if (!suppressGridStatePersistence) SaveColumnSettings();
            };
            partsGridView.ColumnIndexChanged += (_, _) =>
            {
                RebuildFilterPanel();
                if (!suppressGridStatePersistence) SaveColumnSettings();
            };
            footerSummaryLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = "Total parts: 0    Showing: 0",
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty,
                AutoEllipsis = false,
                UseMnemonic = false
            };
            footerSelectionLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = "Selected: 0",
                TextAlign = ContentAlignment.MiddleRight,
                Margin = Padding.Empty,
                AutoEllipsis = false,
                UseMnemonic = false
            };
            var footerLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                ColumnCount = 2,
                RowCount = 1
            };
            footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            footerLayout.Controls.Add(footerSummaryLabel, 0, 0);
            footerLayout.Controls.Add(footerSelectionLabel, 1, 0);
            footerPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                Padding = new Padding(10, 4, 10, 4),
                Margin = Padding.Empty
            };
            footerPanel.Controls.Add(footerLayout);
            partsGridView.SelectIndexChanged += (_, _) => UpdateFooter();

            BuildColumns();
            BuildColumnSelectorMenu();
            BuildFilters();
            Controls.Add(partsGridView);
            Controls.Add(filterPanel);
            Controls.Add(bannerPanel);
            Controls.Add(commandStrip);
            Controls.Add(partsPathBar);
            Controls.Add(footerPanel);

            ApplyStyling();
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyStyling);
            LoadGridState();
            EnsureHeadersFit();
            suppressGridStatePersistence = false;
            LoadParts();
            Shown += (_, _) =>
            {
                // Re-measure after the native handle has its actual monitor DPI.
                ApplyStyling();
                SynchronizeFilterLayout(force: true);
                filterLayoutTimer.Start();
            };
            Resize += (_, _) => ApplyResponsiveLayout(
                ThemeManager.GetContext(appSettings),
                ensureHeaders: false);
            DpiChanged += (_, _) => ApplyStyling();
            FormClosing += PartsListForm_FormClosing;
        }

        private void BuildColumns()
        {
            partsGridView.Columns.Clear();
            var visibility = SettingsManager.LoadDialogSettings("PartsListForm:columnSelectorMenu");
            var columns = new List<AntdUI.Column>
            {
                new(nameof(PartRow.FileName), "File name") { Width = "180", Ellipsis = true, SortMode = (AntdUI.SortMode)0 },
                new(nameof(PartRow.DateCreated), "Date created") { Width = "150", Ellipsis = true, SortMode = (AntdUI.SortMode)0 }
            };
            for (int index = 0; index < PartFields.Length; index++)
            {
                string key = $"Field{index:00}";
                columns.Add(new AntdUI.Column(key, PartFields[index].Title)
                {
                    Width = "150",
                    Ellipsis = true,
                    Visible = visibility.TryGetValue(PartFields[index].Title, out bool visible) && visible,
                    SortMode = (AntdUI.SortMode)0
                });
            }

            var savedOrder = SettingsManager.LoadDialogColumnSettings("PartsListForm:partsGridView");
            foreach (AntdUI.Column column in PartsListViewLogic.OrderBySavedDisplayIndex(
                columns,
                column => column.Key,
                savedOrder))
            {
                partsGridView.Columns.Add(column);
            }
        }

        private void BuildFilters()
        {
            filterControls.Clear();
            foreach (AntdUI.Column column in partsGridView.Columns)
            {
                var input = new AntdUI.Input
                {
                    Height = 34,
                    Margin = Padding.Empty,
                    PlaceholderText = column.Title,
                    AllowClear = true,
                    Radius = 6,
                    Tag = column
                };
                input.TextChanged += ApplyFilters;
                filterControls[column] = input;
                filterCanvas.Controls.Add(input);
            }
            RebuildFilterPanel();
        }

        private void RebuildFilterPanel()
        {
            foreach ((AntdUI.Column column, AntdUI.Input input) in filterControls)
            {
                input.Visible = column.Visible;
            }
            SynchronizeFilterLayout(force: true);
        }

        private void BuildColumnSelectorMenu()
        {
            columnsMenu.Items.Clear();
            var searchBox = new ToolStripTextBox { ToolTipText = "Find column" };
            searchBox.TextChanged += (_, _) => FilterColumnMenu(searchBox.Text);
            columnsMenu.Items.Add(searchBox);
            columnsMenu.Items.Add(new ToolStripSeparator());
            var selectAll = new ToolStripMenuItem("Select all");
            var selectNone = new ToolStripMenuItem("Select none");
            selectAll.Click += (_, _) => SetAllColumnsVisible(true);
            selectNone.Click += (_, _) => SetAllColumnsVisible(false);
            columnsMenu.Items.Add(selectAll);
            columnsMenu.Items.Add(selectNone);
            columnsMenu.Items.Add(new ToolStripSeparator());
            foreach (AntdUI.Column column in partsGridView.Columns.Where(column =>
                column.Key is not nameof(PartRow.FileName) and not nameof(PartRow.DateCreated)))
            {
                var item = new ToolStripMenuItem(column.Title)
                {
                    Name = $"col_{column.Key}",
                    Checked = column.Visible,
                    CheckOnClick = true,
                    Tag = column
                };
                item.CheckedChanged += (_, _) =>
                {
                    column.Visible = item.Checked;
                    SaveColumnVisibilitySettings();
                    RebuildFilterPanel();
                };
                columnsMenu.Items.Add(item);
            }
        }

        private void FilterColumnMenu(string query)
        {
            foreach (ToolStripItem item in columnsMenu.Items)
            {
                if (item is ToolStripMenuItem menu && menu.Tag is AntdUI.Column)
                    menu.Visible = string.IsNullOrWhiteSpace(query) || (menu.Text ?? string.Empty).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
            }
        }

        private void SetAllColumnsVisible(bool visible)
        {
            foreach (ToolStripItem item in columnsMenu.Items)
            {
                if (item is ToolStripMenuItem menu && menu.Tag is AntdUI.Column) menu.Checked = visible;
            }
            SaveColumnVisibilitySettings();
            RebuildFilterPanel();
        }

        private bool LoadParts()
        {
            string partsPath = partsPathInput.Text?.Trim() ?? string.Empty;
            if (!TryApplyPartsPath(partsPath, out string normalizedPath))
            {
                allRows.Clear();
                visibleRows.Clear();
                partsGridView.DataSource = null;
                UpdateFooter();
                return false;
            }

            allRows = Directory.GetFiles(normalizedPath, "*.nc1")
                .Select(path => new PartRow(
                    Path.GetFileName(path),
                    File.GetCreationTime(path).ToString("yyyy-MM-dd HH:mm:ss"),
                    ExtractFileData(path)))
                .OrderBy(row => row.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            ApplyFilters(this, EventArgs.Empty);
            RestoreSortState();
            UpdateFooter();
            return true;
        }

        private bool TryApplyPartsPath(string candidate, out string normalizedPath)
        {
            normalizedPath = string.Empty;
            if (string.IsNullOrWhiteSpace(candidate))
            {
                ShowBanner("Choose a parts folder before refreshing.", true);
                return false;
            }

            try
            {
                normalizedPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(candidate.Trim()));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                ShowBanner("The parts folder path is not valid.", true);
                return false;
            }

            if (!Directory.Exists(normalizedPath))
            {
                ShowBanner("The selected parts folder does not exist.", true);
                return false;
            }

            partsPathInput.Text = normalizedPath;
            if (!string.Equals(appSettings.PartsPath, normalizedPath, StringComparison.OrdinalIgnoreCase))
            {
                appSettings.PartsPath = normalizedPath;
                SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(appSettings, appConfigPath);
                if (!saveResult.Succeeded)
                {
                    ShowBanner("The folder was opened, but the preference could not be saved.", true);
                }
            }
            return true;
        }

        private void BrowseForPartsFolder()
        {
            using var folderDialog = new FolderBrowserDialog
            {
                Description = "Select Parts Folder",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true,
                SelectedPath = Directory.Exists(partsPathInput.Text) ? partsPathInput.Text : string.Empty
            };
            if (folderDialog.ShowDialog(this) == DialogResult.OK)
            {
                partsPathInput.Text = folderDialog.SelectedPath;
                partsPathInput.Focus();
            }
        }

        private void UseBestFitColumns()
        {
            UseWaitCursor = true;
            try
            {
                foreach (AntdUI.Column column in partsGridView.Columns)
                {
                    int width = PartsListViewLogic.CalculateBestFitWidth(
                        column.Title,
                        allRows.Select(row => row.GetValue(column.Key)),
                        text => MeasureColumnText(text),
                        minimumWidth: 96,
                        maximumWidth: 4096);
                    SetColumnWidth(column, width);
                }

                PartsListViewLogic.ResetCachedColumnWidths(
                    partsGridView,
                    static message =>
                    {
                        System.Diagnostics.Debug.WriteLine(message);
                        OverlayDebugLogger.Write(message);
                    });
                partsGridView.LoadLayout();
                partsGridView.Refresh();
                SynchronizeFilterLayout(force: true);
                SaveColumnSettings();
                ShowBanner("Columns resized to their best fit.", false);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void EnsureHeadersFit()
        {
            bool changed = false;
            foreach (AntdUI.Column column in partsGridView.Columns)
            {
                int minimum = PartsListViewLogic.CalculateBestFitWidth(
                    column.Title,
                    Array.Empty<string>(),
                    text => MeasureColumnText(text),
                    minimumWidth: 96,
                    maximumWidth: 420);
                int current = GetColumnWidth(column);
                if (current < minimum)
                {
                    SetColumnWidth(column, minimum);
                    changed = true;
                }
            }

            if (changed) partsGridView.LoadLayout();
            partsGridView.Refresh();
            SynchronizeFilterLayout(force: true);
        }

        private int MeasureColumnText(string text) => TextRenderer.MeasureText(
            text ?? string.Empty,
            partsGridView.Font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;

        private static int GetColumnWidth(AntdUI.Column column)
        {
            if (column.WidthPixel > 0) return column.WidthPixel;
            return int.TryParse(column.Width, out int configuredWidth) ? Math.Max(72, configuredWidth) : 150;
        }

        private static void SetColumnWidth(AntdUI.Column column, int width)
        {
            int normalized = Math.Max(72, width);
            column.Width = normalized.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private void SynchronizeFilterLayout(bool force = false)
        {
            if (filterPanel.IsDisposed || filterCanvas.IsDisposed) return;

            AntdUI.Column[] visibleColumns = GetColumnsInDisplayOrder()
                .Where(column => column.Visible)
                .ToArray();
            int scrollX = Math.Max(0, partsGridView.ScrollBar.ValueX);
            var signatureBuilder = new HashCode();
            signatureBuilder.Add(scrollX);
            signatureBuilder.Add(filterPanel.ClientSize);
            foreach (AntdUI.Column column in visibleColumns)
            {
                signatureBuilder.Add(column.Key);
                signatureBuilder.Add(GetColumnWidth(column));
            }
            int signature = signatureBuilder.ToHashCode();
            if (!force && signature == lastFilterLayoutSignature) return;
            lastFilterLayoutSignature = signature;

            int x = 0;
            int inputHeight = filterControls.Values.FirstOrDefault()?.Height ?? 34;
            int y = Math.Max(0, (filterPanel.ClientSize.Height - inputHeight) / 2);
            foreach (AntdUI.Column column in visibleColumns)
            {
                int width = GetColumnWidth(column);
                if (filterControls.TryGetValue(column, out AntdUI.Input? input))
                {
                    input.Visible = true;
                    input.Bounds = new Rectangle(x + 4, y, Math.Max(64, width - 8), inputHeight);
                }
                x += width;
            }
            foreach ((AntdUI.Column column, AntdUI.Input input) in filterControls)
            {
                if (!column.Visible) input.Visible = false;
            }

            filterCanvas.Bounds = new Rectangle(
                -scrollX,
                0,
                Math.Max(x, filterPanel.ClientSize.Width + scrollX),
                filterPanel.ClientSize.Height);
        }

        private static string[] ExtractFileData(string filePath)
        {
            try
            {
                string[] lines = File.ReadAllLines(filePath);
                return PartFields.Select(field => field.SourceLine - 1 < lines.Length ? lines[field.SourceLine - 1].Trim() : "N/A").ToArray();
            }
            catch
            {
                return Enumerable.Repeat("Error", PartFields.Length).ToArray();
            }
        }

        private void ApplyFilters(object? sender, EventArgs e)
        {
            PartsListFilter[] filters = filterControls
                .Select(pair => new PartsListFilter(pair.Key.Key, pair.Key.Visible, pair.Value.Text ?? string.Empty))
                .ToArray();
            visibleRows = allRows
                .Where(row => PartsListViewLogic.MatchesFilters(filters, row.GetValue))
                .ToList();
            partsGridView.DataSource = visibleRows;
            SaveFilterState();
            UpdateFooter();
        }

        private void ClearFilters()
        {
            foreach (AntdUI.Input input in filterControls.Values) input.Text = string.Empty;
            ApplyFilters(this, EventArgs.Empty);
            ShowBanner("Filters cleared.", false);
        }

        private void RefreshPartsFromPath()
        {
            if (LoadParts()) ShowBanner("Parts list refreshed.", false);
        }

        private void UpdateFooter()
        {
            int selectedCount = partsGridView.SelectedIndexsReal()
                .Where(index => index > 0 && index <= visibleRows.Count)
                .Distinct()
                .Count();
            footerSummaryLabel.Text = $"Total parts: {allRows.Count:N0}    Showing: {visibleRows.Count:N0}";
            footerSelectionLabel.Text = $"Selected: {selectedCount:N0}";
        }

        private void ImportSelectedFile(object? sender, EventArgs e)
        {
            int[] selectedRealRows = partsGridView.SelectedIndexsReal();
            if (selectedRealRows.Length == 0)
            {
                ShowBanner("Select one or more rows to import.", true);
                return;
            }

            string partsPath = appSettings.PartsPath;
            IReadOnlyList<PartRow> selectedRows = PartsListViewLogic.ResolveSelectedRows(visibleRows, selectedRealRows);
            if (selectedRows.Count == 0)
            {
                ShowBanner("Select one or more rows to import.", true);
                return;
            }

            var selectedPaths = selectedRows
                .Select(row => Path.Combine(partsPath, row.FileName))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (FilesImported is not null) FilesImported.Invoke(selectedPaths);
            else foreach (string path in selectedPaths) FileImported?.Invoke(path);
            ShowBanner($"Imported {selectedPaths.Count} file(s).", false);
        }

        private void PartsGridView_DoubleClick(object? sender, EventArgs e)
        {
            if (partsGridView.SelectedIndex <= 0) return;
            ImportSelectedFile(sender, EventArgs.Empty);
            Close();
        }

        private void PartsGridView_MouseDown(object? sender, MouseEventArgs e)
        {
            ResetDragSelection();
            if (e.Button != MouseButtons.Left || ModifierKeys != Keys.None) return;

            int row = HitTestPartsGridRow(e.Location);
            if (row <= 0) return;

            dragSelectionAnchorRow = row;
            dragSelectionLastRow = row;
            dragSelectionPointer = e.Location;
            dragSelectionPointerTracked = true;
            partsGridView.RangeSelectionActive = true;
        }

        private void PartsGridView_MouseMove(object? sender, MouseEventArgs e)
        {
            if (dragSelectionAnchorRow <= 0) return;
            if ((e.Button & MouseButtons.Left) == 0)
            {
                ResetDragSelection();
                return;
            }

            dragSelectionPointer = e.Location;
            dragSelectionPointerTracked = true;
            UpdateDragSelectionAt(e.Location);
        }

        private void PartsGridView_VerticalScrollChanged()
        {
            if (dragSelectionAnchorRow <= 0 || !dragSelectionPointerTracked) return;
            if ((Control.MouseButtons & MouseButtons.Left) == 0)
            {
                ResetDragSelection();
                return;
            }

            // Mouse-wheel/touchpad scrolling can move rows while the pointer is
            // stationary, so no MouseMove is guaranteed. Re-evaluate the same
            // client point whenever the table's vertical viewport changes.
            UpdateDragSelectionAt(dragSelectionPointer);
        }

        private void UpdateDragSelectionAt(Point location)
        {
            int row = HitTestPartsGridRow(location);
            if (row <= 0 || row == dragSelectionLastRow) return;

            int[] selection = PartsListViewLogic.BuildOneBasedDragRange(
                dragSelectionAnchorRow,
                row,
                visibleRows.Count);
            if (selection.Length == 0) return;

            partsGridView.SelectedIndexs = selection;
            partsGridView.RangeSelectionCommitted = true;
            dragSelectionLastRow = row;
        }

        private int HitTestPartsGridRow(Point location)
        {
            if (!partsGridView.ClientRectangle.Contains(location)) return -1;
            if (partsGridView.ScrollBar.ShowY &&
                location.X >= partsGridView.ClientSize.Width - partsGridView.ScrollBar.SIZE) return -1;
            if (partsGridView.ScrollBar.ShowX &&
                location.Y >= partsGridView.ClientSize.Height - partsGridView.ScrollBar.SIZE) return -1;

            Rectangle fixedHeader = partsGridView.CellRectangle(0, 0);
            if (PartsListViewLogic.IsWithinFixedHeader(location.Y, fixedHeader)) return -1;

            // AntdUI 2.4.3 reports CellRectangle in stable content coordinates.
            // Account for the current viewport on every hit test; this matters
            // both after scrolling and while a drag remains active during scroll.
            return PartsListViewLogic.HitTestVerticallyScrolledRow(
                location.Y,
                partsGridView.ScrollBar.ValueY,
                visibleRows.Count,
                row => partsGridView.CellRectangle(row, 0));
        }

        private void ResetDragSelection()
        {
            dragSelectionAnchorRow = -1;
            dragSelectionLastRow = -1;
            dragSelectionPointer = Point.Empty;
            dragSelectionPointerTracked = false;
            partsGridView.RangeSelectionActive = false;
            partsGridView.RangeSelectionCommitted = false;
        }

        private void SaveColumnVisibilitySettings()
        {
            SettingsManager.SaveDialogSettings(
                "PartsListForm:columnSelectorMenu",
                partsGridView.Columns
                    .Where(column => column.Key is not nameof(PartRow.FileName) and not nameof(PartRow.DateCreated))
                    .ToDictionary(column => column.Title, column => column.Visible));
        }

        private void SaveColumnSettings()
        {
            var settings = new Dictionary<string, (int DisplayIndex, int Width)>();
            int index = 0;
            foreach (AntdUI.Column column in GetColumnsInDisplayOrder())
            {
                settings[column.Key] = (index++, Math.Max(72, GetColumnWidth(column)));
            }
            SettingsManager.SaveDialogColumnSettings("PartsListForm:partsGridView", settings);
        }

        private IReadOnlyList<AntdUI.Column> GetColumnsInDisplayOrder() =>
            PartsListViewLogic.OrderByVisibleIndex(
                partsGridView.Columns.ToArray(),
                column => column.VisibleIndex);

        private void SaveSortState()
        {
            AntdUI.Column? sorted = partsGridView.Columns.FirstOrDefault(column => (int)column.SortMode != 0);
            if (sorted is null) return;
            SettingsManager.SaveDialogStringSettings("PartsListForm:sort", new Dictionary<string, string>
            {
                ["SortColumn"] = sorted.Key,
                ["SortDirection"] = sorted.SortMode == AntdUI.SortMode.DESC ? "Desc" : "Asc"
            });
        }

        private void RestoreSortState()
        {
            var settings = SettingsManager.LoadDialogStringSettings("PartsListForm:sort");
            if (!settings.TryGetValue("SortColumn", out string? key)) return;
            AntdUI.Column? column = partsGridView.Columns.FirstOrDefault(candidate => candidate.Key == key);
            if (column is null) return;
            column.SortMode = settings.TryGetValue("SortDirection", out string? direction) && direction == "Desc"
                ? AntdUI.SortMode.DESC
                : AntdUI.SortMode.ASC;
        }

        private void SaveFilterState()
        {
            SettingsManager.SaveDialogStringSettings(
                "PartsListForm:filters",
                filterControls.ToDictionary(pair => $"Filter:{pair.Key.Key}", pair => pair.Value.Text ?? string.Empty));
        }

        private void RestoreFilterState()
        {
            var settings = SettingsManager.LoadDialogStringSettings("PartsListForm:filters");
            foreach ((AntdUI.Column column, AntdUI.Input input) in filterControls)
            {
                if (settings.TryGetValue($"Filter:{column.Key}", out string? value)) input.Text = value;
            }
        }

        private void LoadGridState()
        {
            var saved = SettingsManager.LoadDialogColumnSettings("PartsListForm:partsGridView");
            foreach (AntdUI.Column column in partsGridView.Columns)
            {
                if (saved.TryGetValue(column.Key, out var setting)) SetColumnWidth(column, setting.Width);
            }
            RestoreFilterState();
            RestoreSortState();
            RebuildFilterPanel();
        }

        private void PartsListForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            bannerTimer.Stop();
            filterLayoutTimer.Stop();
            Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            SettingsManager.SaveDialogIntSettings("PartsListForm:main", new Dictionary<string, int>
            {
                ["Width"] = bounds.Width, ["Height"] = bounds.Height, ["X"] = bounds.X, ["Y"] = bounds.Y
            });
            SettingsManager.SaveDialogSettings("PartsListForm:main", new Dictionary<string, bool>
            {
                ["Maximized"] = WindowState == FormWindowState.Maximized
            });
            SaveColumnSettings();
            SaveSortState();
            SaveFilterState();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                bannerTimer.Stop();
                filterLayoutTimer.Stop();
                bannerTimer.Dispose();
                filterLayoutTimer.Dispose();
                columnsMenu.Dispose();
                toolTip.Dispose();
            }

            base.Dispose(disposing);
        }

        private void ShowBanner(string message, bool isError)
        {
            bannerLabel.Text = $"{(isError ? "!" : "✓")}  {message}";
            bannerPanel.BackColor = isError ? palette.DangerBackground : palette.SuccessBackground;
            bannerLabel.ForeColor = isError ? palette.Danger : palette.Success;
            bannerPanel.Visible = true;
            toolTip.SetToolTip(bannerLabel, bannerLabel.Text);
            UpdateBannerHeight(ThemeManager.GetContext(appSettings));
            bannerTimer.Stop();
            bannerTimer.Start();
        }

        private void ApplyStyling()
        {
            ThemeContext theme = ThemeManager.GetContext(appSettings);
            palette = theme.Palette;
            ThemeManager.ConfigureAntdUi(theme);
            NativeWindowTheme.Apply(this, theme);
            FontManager.ApplyGlobalFont(this, theme.CreateFont());
            UiStyler.ApplyTheme(this, palette, theme.Compact);
            commandStrip.BackColor = palette.Chrome;
            foreach (Panel separator in commandStrip.Controls.OfType<Panel>()) separator.BackColor = palette.Separator;
            filterPanel.BackColor = palette.Chrome;
            filterCanvas.BackColor = palette.Chrome;
            bannerLabel.BackColor = Color.Transparent;
            partsGridView.BackColor = palette.Card;
            partsGridView.ForeColor = palette.TextPrimary;
            partsGridView.ColumnBack = palette.Chrome;
            partsGridView.ColumnFore = palette.TextPrimary;
            partsGridView.BorderColor = palette.SoftBorder;
            partsGridView.RowHoverBg = palette.Hover;
            partsGridView.RowSelectedBg = palette.Selection;
            partsGridView.RowSelectedFore = palette.TextPrimary;
            partsGridView.CellFocusedBg = palette.Selection;
            partsGridView.CellFocusedBorder = palette.Focus;
            int textHeight = Math.Max(
                partsGridView.Font.Height,
                TextRenderer.MeasureText(
                    "Ag",
                    partsGridView.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height);
            int rowHeight = Math.Max(
                ScaleLogical(theme.Compact ? palette.CompactRowHeight : palette.RowHeight),
                textHeight + ScaleLogical(theme.Compact ? 6 : 10));
            partsGridView.RowHeight = rowHeight;
            partsGridView.RowHeightHeader = rowHeight + ScaleLogical(theme.Compact ? 6 : 8);
            UiStyler.ApplyToolStripTheme(columnsMenu, palette, theme.Compact);

            partsPathBar.BackColor = palette.Chrome;
            partsPathInput.BackColor = palette.InputSurface;
            partsPathInput.ForeColor = palette.TextPrimary;
            partsPathInput.BorderColor = palette.Border;
            partsPathInput.BorderHover = palette.Hover;
            partsPathInput.BorderActive = palette.Focus;
            partsPathInput.Radius = theme.Compact ? 4 : 6;
            bool browseHasIcon = BrandIconProvider.ApplyCommandIcon(
                browsePartsPathButton,
                "open-file",
                palette,
                appSettings.CommandIconDisplay,
                textHeight);
            browsePartsPathButton.Text = browseHasIcon ? string.Empty : "Browse";
            browsePartsPathButton.IconPosition = AntdUI.TAlignMini.Left;
            ApplyButtonTheme(browsePartsPathButton, theme);
            ApplyButtonTheme(refreshButton, theme);
            footerPanel.BackColor = palette.Chrome;
            footerSummaryLabel.BackColor = Color.Transparent;
            footerSelectionLabel.BackColor = Color.Transparent;
            footerSummaryLabel.ForeColor = palette.TextMuted;
            footerSelectionLabel.ForeColor = palette.TextMuted;

            foreach (AntdUI.Button button in commandStrip.Controls.OfType<AntdUI.Button>()) ApplyButtonTheme(button, theme);
            foreach (AntdUI.Input input in filterControls.Values)
            {
                input.Height = Math.Max(34, textHeight + 14);
                input.BackColor = palette.InputSurface;
                input.ForeColor = palette.TextPrimary;
                input.BorderColor = palette.Border;
                input.BorderHover = palette.Hover;
                input.BorderActive = palette.Focus;
                input.Radius = theme.Compact ? 4 : 6;
            }
            ApplyResponsiveLayout(theme, ensureHeaders: true, browseHasIcon);
        }

        private void ApplyResponsiveLayout(
            ThemeContext theme,
            bool ensureHeaders,
            bool? browseHasIconOverride = null)
        {
            if (updatingResponsiveLayout || IsDisposed) return;

            updatingResponsiveLayout = true;
            try
            {
                int textHeight = Math.Max(
                    Font.Height,
                    TextRenderer.MeasureText(
                        "Ag",
                        Font,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height);
                int controlVerticalInset = ScaleLogical(theme.Compact ? 5 : 7);
                int controlHeight = UiLayoutMetrics.CalculateTextControlHeight(
                    textHeight,
                    controlVerticalInset,
                    ScaleLogical(theme.Compact ? 34 : 38));
                int horizontalInset = ScaleLogical(theme.Compact ? 12 : 14);
                int commandGap = ScaleLogical(theme.Compact ? 6 : 8);
                int stripHorizontalPadding = ScaleLogical(theme.Compact ? 6 : 8);
                int stripVerticalPadding = ScaleLogical(theme.Compact ? 5 : 7);
                commandStrip.Padding = new Padding(
                    stripHorizontalPadding,
                    stripVerticalPadding,
                    stripHorizontalPadding,
                    stripVerticalPadding);

                foreach (AntdUI.Button button in commandStrip.Controls.OfType<AntdUI.Button>())
                {
                    Size measured = TextRenderer.MeasureText(
                        string.IsNullOrWhiteSpace(button.Text) ? " " : button.Text,
                        button.Font,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    int width = UiLayoutMetrics.CalculateTextControlWidth(
                        measured.Width,
                        horizontalInset * 2,
                        2,
                        ScaleLogical(theme.Compact ? 108 : 124));
                    button.AutoEllipsis = false;
                    button.MinimumSize = new Size(width, controlHeight);
                    button.Size = button.MinimumSize;
                    button.Margin = new Padding(0, 0, commandGap, 0);
                }

                foreach (Panel separator in commandStrip.Controls.OfType<Panel>())
                {
                    separator.Height = Math.Max(ScaleLogical(20), controlHeight - ScaleLogical(8));
                    VerticalCenterInsets center = UiLayoutMetrics.CalculateVerticalCenterInsets(
                        controlHeight,
                        separator.Height);
                    separator.Margin = new Padding(
                        ScaleLogical(4),
                        center.Top,
                        ScaleLogical(12),
                        center.Bottom);
                }

                int occupiedStripWidth = commandStrip.Controls.Cast<Control>()
                    .Sum(control => control.Width + control.Margin.Horizontal) +
                    commandStrip.Padding.Horizontal;
                bool needsHorizontalScroll = occupiedStripWidth > Math.Max(1, ClientSize.Width);
                commandStrip.Height = controlHeight + commandStrip.Padding.Vertical +
                    (needsHorizontalScroll ? SystemInformation.HorizontalScrollBarHeight : 0);

                int browseIconPixels = browseHasIconOverride == true ||
                    (browseHasIconOverride is null && browsePartsPathButton.Icon is not null)
                        ? browsePartsPathButton.IconSize.Height
                        : 0;
                int pathControlHeight = Math.Max(
                    controlHeight,
                    browseIconPixels + ScaleLogical(theme.Compact ? 8 : 10));
                int pathHorizontalPadding = ScaleLogical(theme.Compact ? 6 : 8);
                int pathVerticalPadding = ScaleLogical(theme.Compact ? 6 : 8);
                partsPathBar.Padding = new Padding(
                    pathHorizontalPadding,
                    pathVerticalPadding,
                    pathHorizontalPadding,
                    pathVerticalPadding);
                partsPathBar.Height = pathControlHeight + partsPathBar.Padding.Vertical;
                partsPathInput.Height = pathControlHeight;
                partsPathInput.Margin = new Padding(0, 0, commandGap, 0);
                Label? pathLabel = partsPathBar.Controls.OfType<Label>().FirstOrDefault();
                if (pathLabel is not null)
                {
                    pathLabel.MinimumSize = new Size(0, textHeight);
                    pathLabel.Margin = new Padding(0, 0, ScaleLogical(12), 0);
                }

                int browseWidth = browseIconPixels > 0
                    ? Math.Max(pathControlHeight, browseIconPixels + (horizontalInset * 2))
                    : UiLayoutMetrics.CalculateTextControlWidth(
                        MeasureSingleLineWidth(browsePartsPathButton.Text, browsePartsPathButton.Font),
                        horizontalInset * 2,
                        2,
                        ScaleLogical(88));
                browsePartsPathButton.Margin = new Padding(0, 0, commandGap, 0);
                browsePartsPathButton.MinimumSize = new Size(browseWidth, pathControlHeight);
                browsePartsPathButton.Size = browsePartsPathButton.MinimumSize;
                partsPathBar.ColumnStyles[2].Width = browseWidth + browsePartsPathButton.Margin.Horizontal;

                int refreshWidth = UiLayoutMetrics.CalculateTextControlWidth(
                    MeasureSingleLineWidth(refreshButton.Text, refreshButton.Font),
                    horizontalInset * 2,
                    2,
                    ScaleLogical(104));
                refreshButton.MinimumSize = new Size(refreshWidth, pathControlHeight);
                refreshButton.Size = refreshButton.MinimumSize;

                foreach (AntdUI.Input input in filterControls.Values)
                {
                    input.Height = controlHeight;
                }
                filterPanel.Height = controlHeight + (ScaleLogical(theme.Compact ? 6 : 8) * 2);

                int footerVerticalPadding = ScaleLogical(theme.Compact ? 3 : 4);
                int footerHorizontalPadding = ScaleLogical(theme.Compact ? 8 : 10);
                footerPanel.Padding = new Padding(
                    footerHorizontalPadding,
                    footerVerticalPadding,
                    footerHorizontalPadding,
                    footerVerticalPadding);
                footerSummaryLabel.MinimumSize = new Size(0, textHeight);
                footerSelectionLabel.MinimumSize = new Size(0, textHeight);
                footerPanel.Height = UiLayoutMetrics.CalculateTextControlHeight(
                    textHeight,
                    footerVerticalPadding,
                    ScaleLogical(theme.Compact ? 28 : 32));

                UpdateBannerHeight(theme);
                SynchronizeFilterLayout(force: true);
                if (ensureHeaders) EnsureHeadersFit();
            }
            finally
            {
                updatingResponsiveLayout = false;
            }
        }

        private void UpdateBannerHeight(ThemeContext theme)
        {
            int horizontalPadding = ScaleLogical(theme.Compact ? 10 : 12);
            int verticalPadding = ScaleLogical(theme.Compact ? 4 : 6);
            bannerLabel.Padding = new Padding(
                horizontalPadding,
                verticalPadding,
                horizontalPadding,
                verticalPadding);
            int availableTextWidth = Math.Max(1, ClientSize.Width - bannerLabel.Padding.Horizontal);
            Size measured = TextRenderer.MeasureText(
                string.IsNullOrEmpty(bannerLabel.Text) ? " " : bannerLabel.Text,
                bannerLabel.Font,
                new Size(availableTextWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            bannerPanel.Height = UiLayoutMetrics.CalculateTextControlHeight(
                Math.Max(measured.Height, bannerLabel.Font.Height),
                verticalPadding,
                ScaleLogical(theme.Compact ? 30 : 34));
        }

        private static int MeasureSingleLineWidth(string? text, Font font) => TextRenderer.MeasureText(
            string.IsNullOrWhiteSpace(text) ? " " : text,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;

        private int ScaleLogical(int value) => Math.Max(
            1,
            (int)Math.Ceiling(value * Math.Max(96, DeviceDpi) / 96f));

        private static void ApplyButtonTheme(AntdUI.Button button, ThemeContext theme)
        {
            ThemePalette palette = theme.Palette;
            bool primary = button.Type == AntdUI.TTypeMini.Primary;
            button.Radius = theme.Compact ? 4 : 6;
            button.BackColor = primary ? palette.Accent : palette.Card;
            button.BackHover = palette.Hover;
            button.BackActive = palette.Pressed;
            button.ForeColor = primary ? ThemeManager.GetReadableTextColor(palette.Accent) : palette.TextPrimary;
            button.DefaultBorderColor = palette.Border;
            button.BorderWidth = 1f;
        }

        private static AntdUI.Button CreateCommandButton(string text, bool primary = false) => new()
        {
            Text = text,
            AccessibleName = text,
            AccessibleRole = AccessibleRole.PushButton,
            Size = new Size(124, 36),
            Margin = new Padding(0, 0, 8, 0),
            Radius = 6,
            AutoEllipsis = false,
            Type = primary ? AntdUI.TTypeMini.Primary : AntdUI.TTypeMini.Default
        };

        private static Panel CreateCommandSeparator() => new()
        {
            Size = new Size(1, 28),
            Margin = new Padding(4, 4, 12, 0)
        };

        private static Rectangle GetRestoredWindowBounds(Dictionary<string, int> settings, Rectangle fallback, Size minimum)
        {
            int width = settings.TryGetValue("Width", out int savedWidth) ? Math.Max(minimum.Width, savedWidth) : Math.Max(minimum.Width, fallback.Width);
            int height = settings.TryGetValue("Height", out int savedHeight) ? Math.Max(minimum.Height, savedHeight) : Math.Max(minimum.Height, fallback.Height);
            int x = settings.TryGetValue("X", out int savedX) ? savedX : fallback.X;
            int y = settings.TryGetValue("Y", out int savedY) ? savedY : fallback.Y;
            var candidate = new Rectangle(x, y, width, height);
            if (Screen.AllScreens.Any(screen => Rectangle.Intersect(screen.WorkingArea, candidate) is { Width: >= 80, Height: >= 80 })) return candidate;
            Rectangle area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
            width = Math.Min(width, area.Width);
            height = Math.Min(height, area.Height);
            return new Rectangle(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
        }

        private sealed class RangeSelectableTable : AntdUI.Table
        {
            public bool RangeSelectionActive { get; set; }
            public bool RangeSelectionCommitted { get; set; }

            protected override bool OnTouchMove(int x, int y) =>
                RangeSelectionActive || base.OnTouchMove(x, y);

            protected override void OnMouseUp(MouseEventArgs e)
            {
                // AntdUI performs its native click selection during mouse-up. Preserve a range
                // already committed by our mouse-move adapter so that native click handling
                // cannot collapse the drag back to one row. A click with no drag remains native.
                int[]? committedRange = PartsListViewLogic.CaptureCommittedDragRange(
                    e.Button == MouseButtons.Left,
                    RangeSelectionActive,
                    RangeSelectionCommitted,
                    SelectedIndexs);

                base.OnMouseUp(e);

                if (committedRange is { Length: > 0 })
                {
                    SelectedIndexs = committedRange;
                }
            }
        }

        private sealed class PartRow
        {
            private readonly string[] values;
            public PartRow(string fileName, string dateCreated, string[] values) { FileName = fileName; DateCreated = dateCreated; this.values = values; }
            public string FileName { get; }
            public string DateCreated { get; }
            public string Field00 => values[0]; public string Field01 => values[1]; public string Field02 => values[2];
            public string Field03 => values[3]; public string Field04 => values[4]; public string Field05 => values[5];
            public string Field06 => values[6]; public string Field07 => values[7]; public string Field08 => values[8];
            public string Field09 => values[9]; public string Field10 => values[10]; public string Field11 => values[11];
            public string Field12 => values[12]; public string Field13 => values[13]; public string Field14 => values[14];
            public string Field15 => values[15]; public string Field16 => values[16]; public string Field17 => values[17];
            public string Field18 => values[18]; public string Field19 => values[19]; public string Field20 => values[20];
            public string GetValue(string key) => key switch
            {
                nameof(FileName) => FileName, nameof(DateCreated) => DateCreated,
                _ when key.StartsWith("Field", StringComparison.Ordinal) && int.TryParse(key.AsSpan(5), out int index) && index >= 0 && index < values.Length => values[index],
                _ => string.Empty
            };
        }
    }
}
