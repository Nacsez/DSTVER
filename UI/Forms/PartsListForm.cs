using System.ComponentModel;
using System.Diagnostics;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Parsing;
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

        private AppSettings appSettings;
        private readonly string appConfigPath;
        private bool fitInitialColumns;
        private readonly RangeSelectableTable partsGridView;
        private readonly Panel filterPanel;
        private readonly Panel filterCanvas;
        private readonly Panel bannerPanel;
        private readonly Label bannerLabel;
        private readonly System.Windows.Forms.Timer bannerTimer;
        private readonly Panel partsLoadingPanel;
        private readonly Label partsLoadingLabel;
        private readonly AntdUI.Progress partsLoadingProgress;
        private readonly TableLayoutPanel partsPathBar;
        private readonly AntdUI.Input partsPathInput;
        private readonly AntdUI.Button browsePartsPathButton;
        private readonly AntdUI.Button refreshButton;
        private readonly FlowLayoutPanel commandStrip;
        private readonly TableLayoutPanel commandBar;
        private readonly FlowLayoutPanel aliasStrip;
        private readonly AntdUI.Button importButton;
        private readonly AntdUI.Button columnsButton;
        private readonly AntdUI.Button bestFitButton;
        private readonly AntdUI.Button clearFiltersButton;
        private readonly AntdUI.Checkbox useAliasCheckBox;
        private readonly AntdUI.Select aliasSelect;
        private readonly AntdUI.Button addAliasButton;
        private readonly AntdUI.Button deleteAliasButton;
        private readonly ContextMenuStrip columnsMenu;
        private readonly System.Windows.Forms.Timer filterLayoutTimer;
        private readonly Panel footerPanel;
        private readonly Label footerSummaryLabel;
        private readonly Label footerSelectionLabel;
        private readonly ToolTip toolTip;
        private readonly CancellationTokenSource formLifetimeCancellation;
        private readonly CancellationToken formLifetimeToken;
        private readonly Dictionary<AntdUI.Column, AntdUI.Input> filterControls = new();
        private List<PartRow> allRows = new();
        private List<PartRow> visibleRows = new();
        private bool suppressGridStatePersistence = true;
        private int lastFilterLayoutSignature;
        private int dragSelectionAnchorRow = -1;
        private int dragSelectionLastRow = -1;
        private Point dragSelectionPointer;
        private bool dragSelectionPointerTracked;
        private PartFolderAliasCatalog aliasCatalog;
        private PartFolderAlias? activeAlias;
        private string loadedPartsPath = string.Empty;
        private bool lastPartsPathPreferenceSaveFailed;
        private bool suppressAliasControlEvents;
        private bool aliasOperationInProgress;
        private bool partsLoadInProgress;
        private CancellationTokenSource? partsLoadCancellation;
        private int partsLoadGeneration;
        private ThemePalette palette = ThemeManager.GetPalette(new AppSettings());
        private bool updatingResponsiveLayout;

        private readonly AntdUI.Button showImportedButton;
        private string? lastImportedPath;
        internal event Action<string>? ShowImportedRequested;
        public event Action<string>? FileImported;
        public event Action<IReadOnlyList<string>>? FilesImported;

        public PartsListForm(AppSettings settings, string configPath)
        {
            formLifetimeCancellation = new CancellationTokenSource();
            formLifetimeToken = formLifetimeCancellation.Token;
            appSettings = settings ?? throw new ArgumentNullException(nameof(settings));
            appConfigPath = configPath;
            aliasCatalog = PartFolderAliasCatalog.Parse(appSettings.PartFolderAliases);
            Text = "Parts List";
            BrandIconProvider.ApplyWindowIcon(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            ShowIcon = true;
            ShowInTaskbar = true;
            MinimizeBox = true;
            MaximizeBox = true;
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
                PlaceholderText = "Folder containing DSTV parts",
                AllowClear = true,
                Radius = 6
            };
            partsPathInput.Text = appSettings.PartsPath;
            partsPathInput.KeyDown += async (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                await RefreshPartsFromPathAsync();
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
            refreshButton.Click += async (_, _) => await RefreshPartsFromPathAsync();
            toolTip.SetToolTip(refreshButton, "Reload DSTV parts from the selected folder");
            partsPathBar.Controls.Add(partsPathLabel, 0, 0);
            partsPathBar.Controls.Add(partsPathInput, 1, 0);
            partsPathBar.Controls.Add(browsePartsPathButton, 2, 0);
            partsPathBar.Controls.Add(refreshButton, 3, 0);

            commandStrip = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 52,
                Padding = new Padding(8),
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                AutoScroll = true
            };
            importButton = CreateCommandButton("Import selected", primary: true);
            importButton.Enabled = false;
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
            showImportedButton = CreateCommandButton("Show imported part");
            showImportedButton.Visible = false;
            showImportedButton.Click += (_, _) => { if (lastImportedPath is not null) ShowImportedRequested?.Invoke(lastImportedPath); };
            commandStrip.Controls.Add(importButton);
            commandStrip.Controls.Add(showImportedButton);
            commandStrip.Controls.Add(CreateCommandSeparator());
            commandStrip.Controls.Add(columnsButton);
            commandStrip.Controls.Add(bestFitButton);
            commandStrip.Controls.Add(CreateCommandSeparator());
            commandStrip.Controls.Add(clearFiltersButton);

            aliasStrip = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 52,
                Padding = new Padding(8),
                WrapContents = false,
                FlowDirection = FlowDirection.RightToLeft,
                AutoScroll = true,
                Margin = Padding.Empty
            };
            useAliasCheckBox = new AntdUI.Checkbox
            {
                Name = "UseAliasCheckBox",
                Text = "Use Alias",
                AutoSize = true,
                AccessibleName = "Use alias folder",
                AccessibleDescription =
                    "When checked, load parts from the alias selected in the adjacent list."
            };
            useAliasCheckBox.CheckedChanged += async (_, _) =>
            {
                if (!suppressAliasControlEvents)
                {
                    await RunAliasControlOperationAsync(
                        () => SetAliasUsageAsync(useAliasCheckBox.Checked));
                }
            };
            aliasSelect = new AntdUI.Select
            {
                Name = "AliasSelect",
                List = true,
                ListAutoWidth = true,
                DropDownArrow = true,
                ClickSwitchDropdown = true,
                WheelModifyEnabled = false,
                PlaceholderText = "Select alias",
                Radius = 6,
                AccessibleName = "Parts folder alias",
                AccessibleDescription = "Select the named parts folder used by Use Alias."
            };
            aliasSelect.SelectedIndexChanged += async (_, _) =>
            {
                if (!suppressAliasControlEvents && useAliasCheckBox.Checked)
                {
                    await RunAliasControlOperationAsync(ActivateSelectedAliasAsync);
                }
                else if (!suppressAliasControlEvents)
                {
                    UpdateAliasControlAvailability();
                }
            };
            addAliasButton = CreateCommandButton("+");
            addAliasButton.AccessibleName = "Add parts-folder alias";
            addAliasButton.AccessibleDescription = "Create a named shortcut to another parts folder.";
            addAliasButton.Click += (_, _) => AddAlias();
            toolTip.SetToolTip(addAliasButton, "Add a parts-folder alias");
            deleteAliasButton = CreateCommandButton("-");
            deleteAliasButton.AccessibleName = "Delete selected parts-folder alias";
            deleteAliasButton.AccessibleDescription =
                "Delete the alias selected in the adjacent list after confirmation.";
            deleteAliasButton.Type = AntdUI.TTypeMini.Error;
            deleteAliasButton.Click += async (_, _) =>
                await RunAliasControlOperationAsync(DeleteSelectedAliasAsync);
            toolTip.SetToolTip(deleteAliasButton, "Delete the selected parts-folder alias");

            // Right-to-left flow right-aligns the strip. Adding controls in reverse visual
            // order keeps the requested left-to-right presentation: checkbox, list, +, -.
            aliasStrip.Controls.Add(deleteAliasButton);
            aliasStrip.Controls.Add(addAliasButton);
            aliasStrip.Controls.Add(aliasSelect);
            aliasStrip.Controls.Add(useAliasCheckBox);

            commandBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                ColumnCount = 2,
                RowCount = 1
            };
            commandBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            commandBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180f));
            commandBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            commandBar.Controls.Add(commandStrip, 0, 0);
            commandBar.Controls.Add(aliasStrip, 1, 0);
            RebuildAliasControls();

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

            partsLoadingLabel = new Label
            {
                AutoSize = false,
                Dock = DockStyle.Fill,
                Text = "Loading parts",
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false,
                AccessibleName = "Parts List loading status"
            };
            partsLoadingProgress = new AntdUI.Progress
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Radius = 3,
                Loading = false,
                Value = 0f,
                AccessibleName = "Loading parts"
            };
            var partsLoadingLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                ColumnCount = 2,
                RowCount = 1
            };
            partsLoadingLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            partsLoadingLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            partsLoadingLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            partsLoadingLayout.Controls.Add(partsLoadingLabel, 0, 0);
            partsLoadingLayout.Controls.Add(partsLoadingProgress, 1, 0);
            partsLoadingPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 28,
                Padding = new Padding(10, 5, 10, 5),
                Margin = Padding.Empty,
                Visible = false,
                AccessibleName = "Parts List loading progress"
            };
            partsLoadingPanel.Controls.Add(partsLoadingLayout);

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
                EmptyText = "No DSTV parts found",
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
            Controls.Add(partsLoadingPanel);
            Controls.Add(commandBar);
            Controls.Add(partsPathBar);
            Controls.Add(footerPanel);

            ApplyStyling();
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyStyling);
            LoadGridState();
            EnsureHeadersFit();
            suppressGridStatePersistence = false;
            Load += async (_, _) =>
            {
                // Start before the first paint, then yield immediately inside LoadPartsAsync so
                // the window appears with its progress row instead of blocking MainForm.
                await LoadPartsAsync(
                    appSettings.PartsPath,
                    persistAsDefault: true,
                    clearRowsOnFailure: true);
            };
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
            fitInitialColumns = savedOrder.Count == 0;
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

        private async Task<bool> LoadPartsAsync(
            string? requestedPath = null,
            bool persistAsDefault = true,
            bool clearRowsOnFailure = true)
        {
            if (IsDisposed || Disposing || formLifetimeToken.IsCancellationRequested)
            {
                WritePartsLoadDiagnostic(
                    $"RejectedBeforeStart Disposed={IsDisposed}; Disposing={Disposing}; " +
                    $"LifetimeCanceled={formLifetimeToken.IsCancellationRequested}");
                return false;
            }

            // A newer request supersedes the previous scan even when its own path is invalid.
            // Otherwise the older worker can commit stale rows after the newer error is shown.
            CancelPendingPartsLoad();
            lastPartsPathPreferenceSaveFailed = false;
            string partsPath = requestedPath ?? partsPathInput.Text?.Trim() ?? string.Empty;
            if (!TryApplyPartsPath(partsPath, out string normalizedPath))
            {
                WritePartsLoadDiagnostic(
                    $"RejectedInvalidPath Requested='{partsPath}'; ClearRows={clearRowsOnFailure}");
                RestoreAfterPartsLoadFailure(clearRowsOnFailure);
                return false;
            }

            var cancellation = new CancellationTokenSource();
            partsLoadCancellation = cancellation;
            int generation = ++partsLoadGeneration;
            WritePartsLoadDiagnostic(
                $"Started Generation={generation}; Path='{normalizedPath}'; " +
                $"PersistDefault={persistAsDefault}; ClearRows={clearRowsOnFailure}");
            SetPartsLoadInProgress(true, normalizedPath);
            var progress = new Progress<PartsLoadProgress>(update =>
            {
                _ = InvokeOnUiThreadAsync(() =>
                {
                    if (generation == partsLoadGeneration)
                    {
                        UpdatePartsLoadingProgress(update);
                    }
                });
            });

            try
            {
                // Return to the UI message loop once so the progress row can paint before I/O
                // begins. This also gives an immediately newer request a deterministic chance
                // to supersede this generation before its worker starts.
                await Task.Yield();
                if (cancellation.IsCancellationRequested || generation != partsLoadGeneration)
                {
                    return false;
                }

                List<PartRow> loadedRows = await Task.Run(
                    () => ReadPartRows(normalizedPath, cancellation.Token, progress),
                    cancellation.Token).ConfigureAwait(false);
                WritePartsLoadDiagnostic(
                    $"WorkerCompleted Generation={generation}; Rows={loadedRows.Count}; " +
                    $"CurrentGeneration={partsLoadGeneration}; Canceled={cancellation.IsCancellationRequested}");
                if (cancellation.IsCancellationRequested || generation != partsLoadGeneration)
                {
                    WritePartsLoadDiagnostic(
                        $"WorkerResultSuppressed Generation={generation}; " +
                        $"CurrentGeneration={partsLoadGeneration}; Canceled={cancellation.IsCancellationRequested}");
                    return false;
                }

                bool committed = false;
                bool publicationDispatched = await InvokeOnUiThreadAsync(() =>
                {
                    // Recheck on the UI thread. A newer request can cancel this generation after
                    // the worker-side check but before this queued callback is dispatched.
                    if (cancellation.IsCancellationRequested || generation != partsLoadGeneration)
                    {
                        return;
                    }

                    CommitLoadedParts(normalizedPath, loadedRows, persistAsDefault);
                    committed = true;
                }).ConfigureAwait(false);
                WritePartsLoadDiagnostic(
                    $"PublicationCompleted Generation={generation}; Dispatched={publicationDispatched}; " +
                    $"Committed={committed}; CurrentGeneration={partsLoadGeneration}; " +
                    $"Canceled={cancellation.IsCancellationRequested}");
                return committed;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                WritePartsLoadDiagnostic(
                    $"Canceled Generation={generation}; CurrentGeneration={partsLoadGeneration}");
                return false;
            }
            catch (Exception ex) when (
                ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                WritePartsLoadDiagnostic(
                    $"Failed Generation={generation}; CurrentGeneration={partsLoadGeneration}; " +
                    $"Error={ex.GetType().Name}; Message={ex.Message}");
                if (generation == partsLoadGeneration)
                {
                    await InvokeOnUiThreadAsync(() =>
                    {
                        if (generation != partsLoadGeneration)
                        {
                            return;
                        }

                        RestoreAfterPartsLoadFailure(clearRowsOnFailure);
                        ShowBanner("The selected parts folder could not be read.", true);
                    }).ConfigureAwait(false);
                }
                return false;
            }
            finally
            {
                bool completionDispatched = await InvokeOnUiThreadAsync(() =>
                {
                    if (generation == partsLoadGeneration)
                    {
                        partsLoadCancellation = null;
                        SetPartsLoadInProgress(false, normalizedPath);
                    }
                }).ConfigureAwait(false);
                WritePartsLoadDiagnostic(
                    $"Finished Generation={generation}; CompletionDispatched={completionDispatched}; " +
                    $"CurrentGeneration={partsLoadGeneration}; LoadedPath='{loadedPartsPath}'");
                cancellation.Dispose();
            }
        }

        private static void WritePartsLoadDiagnostic(string message)
        {
            string entry = $"[DSTV-PARTS-LIST-LOAD] {message}";
            Debug.WriteLine(entry);
            OverlayDebugLogger.Write(entry);
        }

        private static List<PartRow> ReadPartRows(
            string normalizedPath,
            CancellationToken cancellationToken,
            IProgress<PartsLoadProgress>? progress)
        {
            string[] paths = Directory.EnumerateFiles(normalizedPath).Where(DstvFileTypes.Supports).ToArray();
            var loadedRows = new List<PartRow>(paths.Length);
            progress?.Report(new PartsLoadProgress(0, paths.Length));
            int reportStride = Math.Max(1, paths.Length / 100);
            for (int index = 0; index < paths.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string path = paths[index];
                loadedRows.Add(new PartRow(
                    Path.GetFileName(path),
                    File.GetCreationTime(path).ToString("yyyy-MM-dd HH:mm:ss"),
                    ExtractFileData(path)));
                int completed = index + 1;
                if (completed == paths.Length || completed % reportStride == 0)
                {
                    progress?.Report(new PartsLoadProgress(completed, paths.Length));
                }
            }

            return loadedRows
                .OrderBy(row => row.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void CommitLoadedParts(
            string normalizedPath,
            List<PartRow> loadedRows,
            bool persistAsDefault)
        {
            loadedPartsPath = normalizedPath;
            allRows = loadedRows;
            if (fitInitialColumns && allRows.Count > 0)
            {
                fitInitialColumns = false;
                FitColumnWidths();
            }
            ApplyFilters(this, EventArgs.Empty);
            RestoreSortState();
            UpdateFooter();
            if (persistAsDefault &&
                !PathsEqual(appSettings.PartsPath, normalizedPath))
            {
                AppSettings candidateSettings = appSettings.CreateSnapshot();
                candidateSettings.PartsPath = normalizedPath;
                SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(
                    candidateSettings,
                    appConfigPath);
                if (saveResult.Succeeded)
                {
                    appSettings.PartsPath = normalizedPath;
                }
                else
                {
                    lastPartsPathPreferenceSaveFailed = true;
                    ShowBanner("The folder was opened, but the preference could not be saved.", true);
                }
            }
        }

        private void RestoreAfterPartsLoadFailure(bool clearRowsOnFailure)
        {
            if (clearRowsOnFailure)
            {
                allRows.Clear();
                visibleRows.Clear();
                partsGridView.DataSource = null;
                loadedPartsPath = string.Empty;
                UpdateFooter();
            }
            else if (!string.IsNullOrWhiteSpace(loadedPartsPath))
            {
                partsPathInput.Text = loadedPartsPath;
            }
        }

        private void CancelPendingPartsLoad()
        {
            partsLoadGeneration++;
            CancellationTokenSource? pending = partsLoadCancellation;
            partsLoadCancellation = null;
            pending?.Cancel();
            SetPartsLoadInProgress(false, loadedPartsPath);
        }

        private void SetPartsLoadInProgress(bool inProgress, string path)
        {
            partsLoadInProgress = inProgress;
            if (!IsDisposed)
            {
                partsLoadingLabel.Text = inProgress
                    ? $"Finding parts in {Path.GetFileName(Path.TrimEndingDirectorySeparator(path))}"
                    : "Loading parts";
                partsLoadingProgress.Loading = inProgress;
                partsLoadingProgress.Value = 0f;
                partsLoadingPanel.Visible = inProgress;
                partsPathInput.Enabled = !inProgress && activeAlias is null;
                browsePartsPathButton.Enabled = !inProgress && activeAlias is null;
                refreshButton.Enabled = !inProgress;
                UpdateFooter();
                UpdateAliasControlAvailability();
            }
        }

        private void UpdatePartsLoadingProgress(PartsLoadProgress update)
        {
            if (!partsLoadInProgress)
            {
                return;
            }

            if (update.Total <= 0)
            {
                partsLoadingLabel.Text = "No DSTV parts found";
                partsLoadingProgress.Loading = false;
                partsLoadingProgress.Value = 1f;
                return;
            }

            partsLoadingLabel.Text = $"Loading parts {update.Completed:N0} / {update.Total:N0}";
            partsLoadingProgress.Loading = false;
            partsLoadingProgress.Value = Math.Clamp(
                (float)update.Completed / update.Total,
                0f,
                1f);
        }

        private bool TryApplyPartsPath(
            string candidate,
            out string normalizedPath)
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

        private void AddAlias()
        {
            using var dialog = new PartsListAliasDialog(
                appSettings,
                aliasCatalog.Aliases.Select(alias => alias.Name),
                Directory.Exists(loadedPartsPath) ? loadedPartsPath : appSettings.PartsPath);
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            TryAddAlias(dialog.AliasName, dialog.AliasPath);
        }

        internal bool TryAddAlias(string aliasName, string aliasPath)
        {
            PartFolderAliasCatalog candidateCatalog = PartFolderAliasCatalog.Parse(
                appSettings.PartFolderAliases);
            if (!candidateCatalog.TryAdd(
                    aliasName,
                    aliasPath,
                    out PartFolderAlias? addedAlias,
                    out string validationMessage) ||
                addedAlias is null)
            {
                ShowBanner(validationMessage, true);
                return false;
            }

            AppSettings candidateSettings = appSettings.CreateSnapshot();
            candidateSettings.PartFolderAliases = candidateCatalog.Serialize();
            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(
                candidateSettings,
                appConfigPath);
            if (!saveResult.Succeeded)
            {
                ShowBanner("The alias could not be saved. No alias was added.", true);
                return false;
            }

            appSettings.PartFolderAliases = candidateSettings.PartFolderAliases;
            aliasCatalog = candidateCatalog;
            RebuildAliasControls(activeAlias?.Name ?? addedAlias.Name);
            ShowBanner($"Alias '{addedAlias.Name}' added.", false);
            return true;
        }

        private async Task RunAliasControlOperationAsync(Func<Task> operation)
        {
            if (aliasOperationInProgress || IsDisposed || Disposing)
            {
                return;
            }

            aliasOperationInProgress = true;
            UpdateAliasControlAvailability();
            try
            {
                await operation().ConfigureAwait(false);
            }
            finally
            {
                await InvokeOnUiThreadAsync(() =>
                {
                    aliasOperationInProgress = false;
                    UpdateAliasControlAvailability();
                }).ConfigureAwait(false);
            }
        }

        private async Task SetAliasUsageAsync(bool useAlias)
        {
            if (useAlias)
            {
                await ActivateSelectedAliasAsync();
                return;
            }

            string? preferredAlias = activeAlias?.Name ?? GetSelectedAlias()?.Name;
            if (activeAlias is null)
            {
                RebuildAliasControls(preferredAlias);
                return;
            }

            PartFolderAlias previousAlias = activeAlias;
            bool loaded = await LoadPartsAsync(
                appSettings.PartsPath,
                persistAsDefault: false,
                clearRowsOnFailure: false).ConfigureAwait(false);
            await InvokeOnUiThreadAsync(() =>
            {
                if (!loaded)
                {
                    RebuildAliasControls(previousAlias.Name);
                    return;
                }

                activeAlias = null;
                RebuildAliasControls(preferredAlias);
                ShowBanner("Showing parts from the default folder.", false);
            }).ConfigureAwait(false);
        }

        private async Task ActivateSelectedAliasAsync()
        {
            PartFolderAlias? selectedAlias = GetSelectedAlias();
            if (selectedAlias is null)
            {
                ShowBanner("Add or select an alias before enabling Use Alias.", true);
                RebuildAliasControls();
                return;
            }

            PartFolderAlias? previousAlias = activeAlias;
            if (previousAlias is not null &&
                string.Equals(previousAlias.Name, selectedAlias.Name, StringComparison.OrdinalIgnoreCase) &&
                PathsEqual(previousAlias.Path, selectedAlias.Path))
            {
                RebuildAliasControls(selectedAlias.Name);
                return;
            }

            bool loaded = await LoadPartsAsync(
                    selectedAlias.Path,
                    persistAsDefault: false,
                    clearRowsOnFailure: false).ConfigureAwait(false);
            await InvokeOnUiThreadAsync(() =>
            {
                if (!loaded)
                {
                    RebuildAliasControls(previousAlias?.Name ?? selectedAlias.Name);
                    return;
                }

                activeAlias = selectedAlias;
                RebuildAliasControls(selectedAlias.Name);
                ShowBanner($"Showing parts from '{selectedAlias.Name}'.", false);
            }).ConfigureAwait(false);
        }

        private async Task DeleteSelectedAliasAsync()
        {
            PartFolderAlias? selectedAlias = GetSelectedAlias();
            if (selectedAlias is null)
            {
                ShowBanner("Select an alias to delete.", true);
                return;
            }

            bool confirmed = ThemedDialog.Confirm(
                this,
                "Delete Alias?",
                $"Delete the alias '{selectedAlias.Name}'?\n\n" +
                "Only the saved shortcut will be removed. Its folder and NC1 source files remain on disk.",
                "Yes",
                "No");
            if (!confirmed)
            {
                return;
            }

            await TryDeleteAliasAsync(selectedAlias.Name);
        }

        internal async Task<bool> TryDeleteAliasAsync(string aliasName)
        {
            PartFolderAliasCatalog candidateCatalog = PartFolderAliasCatalog.Parse(
                appSettings.PartFolderAliases);
            if (!candidateCatalog.TryRemove(aliasName, out PartFolderAlias? removedAlias) ||
                removedAlias is null)
            {
                ShowBanner("The selected alias no longer exists.", true);
                RebuildAliasControls();
                return false;
            }

            AppSettings candidateSettings = appSettings.CreateSnapshot();
            candidateSettings.PartFolderAliases = candidateCatalog.Serialize();
            SettingsSaveResult saveResult = SettingsManager.TrySaveSettings(
                candidateSettings,
                appConfigPath);
            if (!saveResult.Succeeded)
            {
                ShowBanner("The alias could not be deleted. No changes were made.", true);
                return false;
            }

            bool removedActiveAlias = activeAlias is not null &&
                string.Equals(activeAlias.Name, removedAlias.Name, StringComparison.OrdinalIgnoreCase) &&
                PathsEqual(activeAlias.Path, removedAlias.Path);
            appSettings.PartFolderAliases = candidateSettings.PartFolderAliases;
            aliasCatalog = candidateCatalog;

            if (removedActiveAlias)
            {
                bool loadedDefault = await LoadPartsAsync(
                    appSettings.PartsPath,
                    persistAsDefault: false,
                    clearRowsOnFailure: true).ConfigureAwait(false);
                return await InvokeOnUiThreadAsync(() =>
                {
                    activeAlias = null;
                    RebuildAliasControls();
                    ShowBanner(
                        loadedDefault
                            ? $"Alias '{removedAlias.Name}' deleted. Showing the default folder."
                            : $"Alias '{removedAlias.Name}' deleted, but the default folder could not be loaded.",
                        !loadedDefault);
                }).ConfigureAwait(false);
            }
            else
            {
                RebuildAliasControls();
                ShowBanner($"Alias '{removedAlias.Name}' deleted.", false);
            }

            return true;
        }

        private void RebuildAliasControls(string? preferredAliasName = null)
        {
            if (aliasSelect is null)
            {
                return;
            }

            string? selectedBefore = GetSelectedAlias()?.Name;
            string? selectionName = activeAlias?.Name ?? preferredAliasName ?? selectedBefore;
            suppressAliasControlEvents = true;
            try
            {
                aliasSelect.Items.Clear();
                foreach (PartFolderAlias alias in aliasCatalog.Aliases)
                {
                    aliasSelect.Items.Add(alias.Name);
                }

                int selectedIndex = aliasCatalog.Aliases
                    .Select((alias, index) => (alias, index))
                    .Where(entry => string.Equals(
                        entry.alias.Name,
                        selectionName,
                        StringComparison.OrdinalIgnoreCase))
                    .Select(entry => entry.index)
                    .DefaultIfEmpty(aliasCatalog.Aliases.Count > 0 ? 0 : -1)
                    .First();
                aliasSelect.SelectedIndex = selectedIndex;
                useAliasCheckBox.Checked = activeAlias is not null;
            }
            finally
            {
                suppressAliasControlEvents = false;
            }

            UpdateAliasControlAvailability();
            if (IsHandleCreated)
            {
                ApplyStyling();
            }
        }

        private PartFolderAlias? GetSelectedAlias()
        {
            int index = aliasSelect.SelectedIndex;
            return index >= 0 && index < aliasCatalog.Aliases.Count
                ? aliasCatalog.Aliases[index]
                : null;
        }

        private void UpdateAliasControlAvailability()
        {
            bool hasAliases = aliasCatalog.Aliases.Count > 0;
            bool controlsAvailable = !partsLoadInProgress && !aliasOperationInProgress;
            useAliasCheckBox.Enabled = hasAliases && controlsAvailable;
            aliasSelect.Enabled = hasAliases && controlsAvailable;
            addAliasButton.Enabled = controlsAvailable;
            deleteAliasButton.Enabled = GetSelectedAlias() is not null && controlsAvailable;
            partsPathInput.Enabled = controlsAvailable && activeAlias is null;
            browsePartsPathButton.Enabled = controlsAvailable && activeAlias is null;
            refreshButton.Enabled = controlsAvailable;
        }

        private static bool PathsEqual(string? left, string? right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            {
                return false;
            }

            try
            {
                string normalizedLeft = Path.TrimEndingDirectorySeparator(Path.GetFullPath(left ?? string.Empty));
                string normalizedRight = Path.TrimEndingDirectorySeparator(Path.GetFullPath(right ?? string.Empty));
                return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return false;
            }
        }

        private Task<bool> InvokeOnUiThreadAsync(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            if (IsDisposed || Disposing || formLifetimeToken.IsCancellationRequested)
            {
                return Task.FromResult(false);
            }

            if (!InvokeRequired)
            {
                action();
                return Task.FromResult(true);
            }

            var completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationTokenRegistration cancellationRegistration;
            try
            {
                cancellationRegistration = formLifetimeToken.Register(
                    () => completion.TrySetResult(false));
            }
            catch (ObjectDisposedException)
            {
                return Task.FromResult(false);
            }
            _ = completion.Task.ContinueWith(
                _ => cancellationRegistration.Dispose(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed || Disposing || formLifetimeToken.IsCancellationRequested)
                    {
                        completion.TrySetResult(false);
                        return;
                    }

                    try
                    {
                        action();
                        completion.TrySetResult(true);
                    }
                    catch (Exception exception)
                    {
                        completion.TrySetException(exception);
                    }
                }));
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or ObjectDisposedException)
            {
                completion.TrySetResult(false);
            }

            return completion.Task;
        }

        private void UseBestFitColumns()
        {
            UseWaitCursor = true;
            try
            {
                FitColumnWidths();
                SaveColumnSettings();
                ShowBanner("Columns resized to their best fit.", false);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void FitColumnWidths()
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

        internal async Task<bool> RefreshPartsFromPathAsync()
        {
            bool usingAlias = activeAlias is not null;
            string? activeAliasName = activeAlias?.Name;
            string requestedPath = activeAlias?.Path ?? partsPathInput.Text?.Trim() ?? string.Empty;
            bool loaded = await LoadPartsAsync(
                requestedPath,
                persistAsDefault: !usingAlias,
                clearRowsOnFailure: !usingAlias).ConfigureAwait(false);
            if (loaded && !lastPartsPathPreferenceSaveFailed)
            {
                await InvokeOnUiThreadAsync(() => ShowBanner(
                        usingAlias
                            ? $"Alias '{activeAliasName}' refreshed."
                            : "Parts list refreshed.",
                        false))
                    .ConfigureAwait(false);
            }

            return loaded;
        }

        private void UpdateFooter()
        {
            int selectedCount = partsGridView.SelectedsReal().OfType<PartRow>().Count();
            footerSummaryLabel.Text = $"Total parts: {allRows.Count:N0}    Showing: {visibleRows.Count:N0}";
            footerSelectionLabel.Text = $"Selected: {selectedCount:N0}";
            importButton.Enabled = selectedCount > 0 && !partsLoadInProgress;
        }

        private void ImportSelectedFile(object? sender, EventArgs e)
        {
            // Resolve bound records so sorting and filtering cannot change which files are imported.
            var selectedRows = partsGridView.SelectedsReal().OfType<PartRow>().ToArray();
            if (selectedRows.Length == 0)
            {
                ShowBanner("Select one or more rows to import.", true);
                return;
            }

            string partsPath = loadedPartsPath;
            var selectedPaths = selectedRows
                .Select(row => Path.Combine(partsPath, row.FileName))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            lastImportedPath = null;
            showImportedButton.Visible = false;
            ShowBanner($"Adding {selectedPaths.Count:N0} file(s) to Workspace Parts…", false);
            if (FilesImported is not null) FilesImported.Invoke(selectedPaths);
            else foreach (string path in selectedPaths) FileImported?.Invoke(path);
        }

        internal void ReportImport(int count, string? path)
        {
            lastImportedPath = path;
            showImportedButton.Visible = path is not null;
            ShowBanner($"{count:N0} file(s) available in Workspace Parts.", count == 0);
        }

        private void PartsGridView_DoubleClick(object? sender, EventArgs e)
        {
            if (partsGridView.SelectedIndex <= 0) return;
            ImportSelectedFile(sender, EventArgs.Empty);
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

        internal async Task ApplySettingsAsync(AppSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            appSettings = settings;
            PartFolderAliasCatalog refreshedCatalog = PartFolderAliasCatalog.Parse(
                appSettings.PartFolderAliases);
            if (activeAlias is not null)
            {
                activeAlias = refreshedCatalog.Aliases.FirstOrDefault(alias =>
                    string.Equals(alias.Name, activeAlias.Name, StringComparison.OrdinalIgnoreCase) &&
                    PathsEqual(alias.Path, activeAlias.Path));
            }

            aliasCatalog = refreshedCatalog;
            string effectivePath = activeAlias?.Path ?? appSettings.PartsPath;
            bool reloadEffectivePath = !PathsEqual(loadedPartsPath, effectivePath);
            if (reloadEffectivePath)
            {
                // Supersede the prior scan before responsive/theme work can pump a queued stale
                // completion back onto this window.
                CancelPendingPartsLoad();
            }

            RebuildAliasControls(activeAlias?.Name);
            if (reloadEffectivePath)
            {
                partsPathInput.Text = effectivePath;
                await LoadPartsAsync(
                    effectivePath,
                    persistAsDefault: false,
                    clearRowsOnFailure: activeAlias is null).ConfigureAwait(false);
            }

            await InvokeOnUiThreadAsync(() => ApplyStyling()).ConfigureAwait(false);
        }

        private void PartsListForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (!formLifetimeToken.IsCancellationRequested)
            {
                formLifetimeCancellation.Cancel();
            }
            CancelPendingPartsLoad();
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
                if (!formLifetimeToken.IsCancellationRequested)
                {
                    formLifetimeCancellation.Cancel();
                }
                partsLoadCancellation?.Cancel();
                partsLoadCancellation?.Dispose();
                partsLoadCancellation = null;
                bannerTimer.Stop();
                filterLayoutTimer.Stop();
                bannerTimer.Dispose();
                filterLayoutTimer.Dispose();
                columnsMenu.Dispose();
                toolTip.Dispose();
                formLifetimeCancellation.Dispose();
            }

            base.Dispose(disposing);
        }

        private void ShowBanner(string message, bool isError)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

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
            commandBar.BackColor = palette.Chrome;
            commandStrip.BackColor = palette.Chrome;
            aliasStrip.BackColor = palette.Chrome;
            partsLoadingPanel.BackColor = palette.Chrome;
            partsLoadingLabel.BackColor = Color.Transparent;
            partsLoadingLabel.ForeColor = palette.TextMuted;
            partsLoadingProgress.Back = palette.InputSurface;
            partsLoadingProgress.Fill = palette.Accent;
            partsLoadingProgress.ForeColor = palette.TextPrimary;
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
            foreach (AntdUI.Button button in aliasStrip.Controls.OfType<AntdUI.Button>()) ApplyButtonTheme(button, theme);
            useAliasCheckBox.BackColor = Color.Transparent;
            useAliasCheckBox.ForeColor = palette.TextPrimary;
            aliasSelect.BackColor = palette.InputSurface;
            aliasSelect.ForeColor = palette.TextPrimary;
            aliasSelect.BorderColor = palette.Border;
            aliasSelect.BorderHover = palette.Hover;
            aliasSelect.BorderActive = palette.Focus;
            aliasSelect.Radius = theme.Compact ? 4 : 6;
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

                aliasStrip.Padding = new Padding(
                    stripHorizontalPadding,
                    stripVerticalPadding,
                    stripHorizontalPadding,
                    stripVerticalPadding);
                useAliasCheckBox.AutoSize = false;
                int useAliasWidth = MeasureSingleLineWidth(
                    useAliasCheckBox.Text,
                    useAliasCheckBox.Font) + ScaleLogical(52);
                useAliasCheckBox.MinimumSize = new Size(useAliasWidth, controlHeight);
                useAliasCheckBox.Size = useAliasCheckBox.MinimumSize;
                useAliasCheckBox.Margin = new Padding(commandGap, 0, 0, 0);
                useAliasCheckBox.TabIndex = 0;

                int longestAliasWidth = aliasCatalog.Aliases.Count == 0
                    ? MeasureSingleLineWidth("Select alias", aliasSelect.Font)
                    : aliasCatalog.Aliases.Max(alias =>
                        MeasureSingleLineWidth(alias.Name, aliasSelect.Font));
                int aliasSelectWidth = Math.Clamp(
                    longestAliasWidth + (horizontalInset * 2) + ScaleLogical(24),
                    ScaleLogical(theme.Compact ? 126 : 142),
                    ScaleLogical(theme.Compact ? 220 : 250));
                aliasSelect.MinimumSize = new Size(aliasSelectWidth, controlHeight);
                aliasSelect.Size = aliasSelect.MinimumSize;
                aliasSelect.Margin = new Padding(commandGap, 0, 0, 0);
                aliasSelect.TabIndex = 1;

                foreach (AntdUI.Button button in new[] { addAliasButton, deleteAliasButton })
                {
                    button.AutoEllipsis = false;
                    button.MinimumSize = new Size(controlHeight, controlHeight);
                    button.Size = button.MinimumSize;
                    button.Margin = new Padding(commandGap, 0, 0, 0);
                }
                addAliasButton.TabIndex = 2;
                deleteAliasButton.TabIndex = 3;

                int occupiedAliasWidth = aliasStrip.Controls.Cast<Control>()
                    .Where(control => control.Visible)
                    .Sum(control => control.Width + control.Margin.Horizontal) +
                    aliasStrip.Padding.Horizontal;
                int minimumAliasWidth = Math.Min(
                    occupiedAliasWidth,
                    ScaleLogical(theme.Compact ? 300 : 330));
                int maximumAliasWidth = Math.Max(
                    minimumAliasWidth,
                    (int)Math.Floor(Math.Max(1, ClientSize.Width) * 0.62f));
                int aliasColumnWidth = Math.Clamp(
                    occupiedAliasWidth,
                    minimumAliasWidth,
                    maximumAliasWidth);
                commandBar.ColumnStyles[1].Width = aliasColumnWidth;

                int occupiedStripWidth = commandStrip.Controls.Cast<Control>()
                    .Sum(control => control.Width + control.Margin.Horizontal) +
                    commandStrip.Padding.Horizontal;
                int availableCommandWidth = Math.Max(1, ClientSize.Width - aliasColumnWidth);
                bool needsHorizontalScroll = occupiedStripWidth > availableCommandWidth;
                bool aliasesNeedHorizontalScroll = occupiedAliasWidth > aliasColumnWidth;
                int commandHeight = controlHeight + commandStrip.Padding.Vertical +
                    (needsHorizontalScroll ? SystemInformation.HorizontalScrollBarHeight : 0);
                int aliasHeight = controlHeight + aliasStrip.Padding.Vertical +
                    (aliasesNeedHorizontalScroll ? SystemInformation.HorizontalScrollBarHeight : 0);
                commandStrip.Height = commandHeight;
                aliasStrip.Height = aliasHeight;
                commandBar.Height = Math.Max(commandHeight, aliasHeight);
                commandBar.PerformLayout();
                aliasStrip.PerformLayout();
                aliasStrip.AutoScrollPosition = aliasesNeedHorizontalScroll
                    ? new Point(aliasStrip.HorizontalScroll.Maximum, 0)
                    : Point.Empty;

                int loadingVerticalPadding = ScaleLogical(theme.Compact ? 4 : 5);
                int loadingHorizontalPadding = ScaleLogical(theme.Compact ? 8 : 10);
                partsLoadingPanel.Padding = new Padding(
                    loadingHorizontalPadding,
                    loadingVerticalPadding,
                    loadingHorizontalPadding,
                    loadingVerticalPadding);
                partsLoadingLabel.MinimumSize = new Size(
                    Math.Min(
                        ScaleLogical(240),
                        MeasureSingleLineWidth(partsLoadingLabel.Text, partsLoadingLabel.Font) +
                        ScaleLogical(12)),
                    textHeight);
                partsLoadingLabel.Margin = new Padding(0, 0, commandGap, 0);
                partsLoadingPanel.Height = Math.Max(
                    ScaleLogical(theme.Compact ? 24 : 28),
                    textHeight + (loadingVerticalPadding * 2));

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
            bool danger = button.Type == AntdUI.TTypeMini.Error;
            button.Radius = theme.Compact ? 4 : 6;
            UiStyler.ApplyAntdButtonTheme(
                button,
                palette,
                danger
                    ? UiButtonEmphasis.Danger
                    : primary
                        ? UiButtonEmphasis.Primary
                        : UiButtonEmphasis.Neutral);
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
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool RangeSelectionActive { get; set; }

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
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

        private readonly record struct PartsLoadProgress(int Completed, int Total);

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
