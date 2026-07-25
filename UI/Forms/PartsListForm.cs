using System.ComponentModel;
using System.Diagnostics;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;

namespace DSTVER.UI.Forms
{
    public class PartsListForm : Form
    {
        private readonly AppSettings appSettings;
        private readonly string appConfigPath;

        private readonly DataGridView partsGridView;
        private readonly FlowLayoutPanel filterPanel;
        private readonly Panel bannerPanel;
        private readonly Label bannerLabel;
        private readonly System.Windows.Forms.Timer bannerTimer;
        private readonly ToolStrip commandStrip;
        private readonly ToolStripDropDownButton columnsButton;
        private bool suppressGridStatePersistence = true;

        private readonly Dictionary<DataGridViewColumn, TextBox> filterControls = new();
        private Color filterPlaceholderColor = SystemColors.GrayText;
        private Color filterActiveColor = SystemColors.WindowText;
        private readonly Dictionary<string, int> fieldMappings = new()
        {
            {"Order Identification", 3},
            {"Drawing Identification", 4},
            {"Phase Identification", 5},
            {"Piece Identification", 6},
            {"Steel Quality", 7},
            {"Quantity Of Pieces", 8},
            {"Profile", 9},
            {"Code Profile", 10},
            {"Length", 11},
            {"Profile Height", 12},
            {"Flange Width", 13},
            {"Flange Thickness", 14},
            {"Web Thickness", 15},
            {"Radius", 16},
            {"Weight By Meter", 17},
            {"Painting Surface By Meter", 18},
            {"Web Start Cut", 19},
            {"Web End Cut", 20},
            {"Flange Start Cut", 21},
            {"Flange End Cut", 22}
        };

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
            var defaultBounds = new Rectangle(Location, new Size(1200, 700));
            var restoredBounds = GetRestoredWindowBounds(sizeSettings, defaultBounds, MinimumSize);

            bool hasSavedPosition = sizeSettings.ContainsKey("X") && sizeSettings.ContainsKey("Y");
            if (hasSavedPosition)
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = restoredBounds;
            }
            else
            {
                Size = restoredBounds.Size;
            }

            var stateSettings = SettingsManager.LoadDialogSettings("PartsListForm:main");
            WindowState = stateSettings.TryGetValue("Maximized", out bool max) && max
                ? FormWindowState.Maximized
                : FormWindowState.Normal;

            commandStrip = new ToolStrip { Dock = DockStyle.Top };
            var importButton = new ToolStripButton("Import Selected");
            importButton.Click += ImportSelectedFile;
            var refreshButton = new ToolStripButton("Refresh");
            refreshButton.Click += (_, _) => ReloadAndResetFilters();
            columnsButton = new ToolStripDropDownButton("Columns");
            var clearButton = new ToolStripButton("Clear Filters");
            clearButton.Click += (_, _) => ClearFilters();
            commandStrip.Items.AddRange(new ToolStripItem[] { importButton, refreshButton, columnsButton, clearButton });

            bannerLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 4, 12, 4) };
            bannerPanel = new Panel { Dock = DockStyle.Top, Height = 30, Visible = false };
            bannerPanel.Controls.Add(bannerLabel);

            bannerTimer = new System.Windows.Forms.Timer { Interval = 2800 };
            bannerTimer.Tick += (_, _) => { bannerTimer.Stop(); bannerPanel.Visible = false; };

            filterPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoScroll = true,
                AutoSize = false,
                WrapContents = false,
                Padding = new Padding(8),
                FlowDirection = FlowDirection.LeftToRight,
                Height = 56
            };

            partsGridView = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToResizeColumns = true,
                AllowUserToOrderColumns = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            partsGridView.CellDoubleClick += PartsGridView_CellDoubleClick;
            partsGridView.ColumnDisplayIndexChanged += (_, _) => RebuildFilterPanel();
            partsGridView.ColumnWidthChanged += (_, _) =>
            {
                if (!suppressGridStatePersistence)
                {
                    SaveColumnSettings();
                }
            };
            partsGridView.Sorted += (_, _) => SaveSortState();

            BuildColumns();
            BuildColumnSelectorMenu();
            BuildFilters();

            Controls.Add(partsGridView);
            Controls.Add(filterPanel);
            Controls.Add(bannerPanel);
            Controls.Add(commandStrip);

            ApplyStyling();
            LoadGridState();
            suppressGridStatePersistence = false;
            LoadParts();

            FormClosing += PartsListForm_FormClosing;
        }

        private void BuildColumns()
        {
            partsGridView.Columns.Clear();
            partsGridView.Columns.Add("FileName", "File Name");
            partsGridView.Columns.Add("DateCreated", "Date Created");

            foreach (var field in fieldMappings.Keys)
            {
                partsGridView.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = field,
                    HeaderText = field,
                    Visible = false,
                    SortMode = DataGridViewColumnSortMode.Automatic
                });
            }

            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                column.SortMode = DataGridViewColumnSortMode.Automatic;
            }

            var visibilitySettings = SettingsManager.LoadDialogSettings("PartsListForm:columnSelectorMenu");
            foreach (DataGridViewColumn col in partsGridView.Columns)
            {
                if (col.Name is "FileName" or "DateCreated") continue;
                col.Visible = visibilitySettings.TryGetValue(col.Name, out bool visible) && visible;
            }
        }

        private void BuildFilters()
        {
            filterControls.Clear();
            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                var box = CreateFilterBox(column);
                filterControls[column] = box;
            }

            RebuildFilterPanel();
        }

        private TextBox CreateFilterBox(DataGridViewColumn column)
        {
            var filterBox = new TextBox
            {
                Width = GetFilterBoxWidth(UiStyler.IsCompact(appSettings)),
                Margin = new Padding(6),
                Tag = column,
                BorderStyle = BorderStyle.FixedSingle
            };
            SetPlaceholder(filterBox, column);

            filterBox.GotFocus += (_, _) =>
            {
                if (IsPlaceholder(filterBox, column))
                {
                    filterBox.Clear();
                    filterBox.ForeColor = filterActiveColor;
                }
            };

            filterBox.LostFocus += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(filterBox.Text))
                {
                    SetPlaceholder(filterBox, column);
                }
            };

            filterBox.TextChanged += ApplyFilters;
            return filterBox;
        }

        private void RebuildFilterPanel()
        {
            filterPanel.SuspendLayout();
            filterPanel.Controls.Clear();

            foreach (var column in partsGridView.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex))
            {
                filterPanel.Controls.Add(filterControls[column]);
            }

            filterPanel.ResumeLayout();
        }

        private void BuildColumnSelectorMenu()
        {
            columnsButton.DropDownItems.Clear();

            var searchBox = new ToolStripTextBox { Text = string.Empty };
            searchBox.TextChanged += (_, _) => FilterColumnMenu(searchBox.Text);
            columnsButton.DropDownItems.Add(searchBox);
            columnsButton.DropDownItems.Add(new ToolStripSeparator());

            var selectAll = new ToolStripMenuItem("Select All");
            selectAll.Click += (_, _) => SetAllColumnsVisible(true);
            var selectNone = new ToolStripMenuItem("Select None");
            selectNone.Click += (_, _) => SetAllColumnsVisible(false);
            columnsButton.DropDownItems.Add(selectAll);
            columnsButton.DropDownItems.Add(selectNone);
            columnsButton.DropDownItems.Add(new ToolStripSeparator());

            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                if (column.Name is "FileName" or "DateCreated") continue;

                var menuItem = new ToolStripMenuItem(column.HeaderText)
                {
                    Name = $"col_{column.Name}",
                    Checked = column.Visible,
                    CheckOnClick = true,
                    Tag = column
                };

                menuItem.CheckedChanged += (_, _) =>
                {
                    column.Visible = menuItem.Checked;
                    SaveColumnVisibilitySettings();
                    RebuildFilterPanel();
                };

                columnsButton.DropDownItems.Add(menuItem);
            }
        }

        private void FilterColumnMenu(string query)
        {
            query = query.Trim();
            foreach (ToolStripItem item in columnsButton.DropDownItems)
            {
                if (item is not ToolStripMenuItem menuItem || menuItem.Tag is not DataGridViewColumn) continue;
                string menuText = menuItem.Text ?? string.Empty;
                menuItem.Visible = string.IsNullOrEmpty(query) || menuText.Contains(query, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void SetAllColumnsVisible(bool visible)
        {
            foreach (ToolStripItem item in columnsButton.DropDownItems)
            {
                if (item is ToolStripMenuItem menuItem && menuItem.Tag is DataGridViewColumn)
                {
                    menuItem.Checked = visible;
                }
            }

            SaveColumnVisibilitySettings();
            RebuildFilterPanel();
        }

        private void ReloadAndResetFilters()
        {
            foreach (var kvp in filterControls)
            {
                SetPlaceholder(kvp.Value, kvp.Key);
            }

            LoadParts();
            ShowBanner("Parts list refreshed.", false);
        }

        private void LoadParts()
        {
            partsGridView.Rows.Clear();

            var conf = SettingsManager.LoadSettings(appConfigPath);
            string partsPath = conf.PartsPath;
            if (!Directory.Exists(partsPath))
            {
                ShowBanner("Parts folder does not exist. Update path in settings.", true);
                return;
            }

            var files = Directory.GetFiles(partsPath, "*.nc1")
                .Select(f => new
                {
                    Name = Path.GetFileName(f),
                    CreatedDate = File.GetCreationTime(f).ToString("yyyy-MM-dd HH:mm:ss"),
                    Data = ExtractFileData(f)
                })
                .OrderBy(f => f.Name)
                .ToList();

            foreach (var file in files)
            {
                var row = new List<object> { file.Name, file.CreatedDate };
                row.AddRange(file.Data);
                partsGridView.Rows.Add(row.ToArray());
            }

            ApplyFilters(this, EventArgs.Empty);
            RestoreSortState();
        }

        private List<string> ExtractFileData(string filePath)
        {
            var data = new List<string>();
            try
            {
                var lines = File.ReadAllLines(filePath);
                foreach (var field in fieldMappings)
                {
                    int lineIndex = field.Value - 1;
                    data.Add(lineIndex < lines.Length ? lines[lineIndex].Trim() : "N/A");
                }
            }
            catch
            {
                data.AddRange(Enumerable.Repeat("Error", fieldMappings.Count));
            }

            return data;
        }

        private void ApplyFilters(object? sender, EventArgs e)
        {
            foreach (DataGridViewRow row in partsGridView.Rows)
            {
                if (row.IsNewRow) continue;

                bool visible = true;
                foreach (DataGridViewColumn column in partsGridView.Columns)
                {
                    if (!column.Visible || !filterControls.TryGetValue(column, out TextBox? box)) continue;
                    string filterText = box.Text.Trim();
                    if (string.IsNullOrEmpty(filterText) || IsPlaceholder(box, column)) continue;

                    string value = row.Cells[column.Index].Value?.ToString() ?? string.Empty;
                    if (!value.Contains(filterText, StringComparison.OrdinalIgnoreCase))
                    {
                        visible = false;
                        break;
                    }
                }

                row.Visible = visible;
            }

            SaveFilterState();
        }

        private void ClearFilters()
        {
            foreach (var kvp in filterControls)
            {
                SetPlaceholder(kvp.Value, kvp.Key);
            }

            ApplyFilters(this, EventArgs.Empty);
            ShowBanner("Filters cleared.", false);
        }

        private void ImportSelectedFile(object? sender, EventArgs e)
        {
            if (partsGridView.SelectedRows.Count == 0)
            {
                ShowBanner("Select one or more rows to import.", true);
                return;
            }

            var conf = SettingsManager.LoadSettings(appConfigPath);
            string partsPath = conf.PartsPath;

            var selectedPaths = new List<string>(partsGridView.SelectedRows.Count);
            foreach (DataGridViewRow row in partsGridView.SelectedRows)
            {
                string fileName = row.Cells["FileName"].Value?.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(fileName)) continue;
                selectedPaths.Add(Path.Combine(partsPath, fileName));
            }

            if (FilesImported is not null)
            {
                FilesImported.Invoke(selectedPaths);
            }
            else
            {
                foreach (string path in selectedPaths)
                {
                    FileImported?.Invoke(path);
                }
            }

            ShowBanner($"Imported {partsGridView.SelectedRows.Count} file(s).", false);
        }

        private void PartsGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            partsGridView.ClearSelection();
            partsGridView.Rows[e.RowIndex].Selected = true;
            ImportSelectedFile(sender, EventArgs.Empty);
            Close();
        }

        private void SaveColumnVisibilitySettings()
        {
            var settings = new Dictionary<string, bool>();
            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                if (column.Name is "FileName" or "DateCreated") continue;
                settings[column.Name] = column.Visible;
            }

            SettingsManager.SaveDialogSettings("PartsListForm:columnSelectorMenu", settings);
        }

        private void SaveColumnSettings()
        {
            var settings = new Dictionary<string, (int DisplayIndex, int Width)>();
            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                settings[column.Name] = (column.DisplayIndex, column.Width);
            }

            SettingsManager.SaveDialogColumnSettings("PartsListForm:partsGridView", settings);
        }

        private void SaveSortState()
        {
            if (partsGridView.SortedColumn == null || partsGridView.SortOrder == SortOrder.None) return;
            var settings = new Dictionary<string, string>
            {
                ["SortColumn"] = partsGridView.SortedColumn.Name,
                ["SortDirection"] = partsGridView.SortOrder == SortOrder.Descending ? "Desc" : "Asc"
            };
            SettingsManager.SaveDialogStringSettings("PartsListForm:sort", settings);
        }

        private void RestoreSortState()
        {
            var settings = SettingsManager.LoadDialogStringSettings("PartsListForm:sort");
            if (!settings.TryGetValue("SortColumn", out string? columnName)) return;
            if (!partsGridView.Columns.Contains(columnName)) return;
            ListSortDirection direction = settings.TryGetValue("SortDirection", out string? dir) && dir == "Desc"
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending;
            partsGridView.Sort(partsGridView.Columns[columnName], direction);
        }

        private void SaveFilterState()
        {
            var settings = new Dictionary<string, string>();
            foreach (var kvp in filterControls)
            {
                bool active = !IsPlaceholder(kvp.Value, kvp.Key) && !string.IsNullOrWhiteSpace(kvp.Value.Text);
                settings[$"Filter:{kvp.Key.Name}"] = active ? kvp.Value.Text : string.Empty;
            }
            SettingsManager.SaveDialogStringSettings("PartsListForm:filters", settings);
        }

        private void RestoreFilterState()
        {
            var settings = SettingsManager.LoadDialogStringSettings("PartsListForm:filters");
            foreach (var kvp in filterControls)
            {
                string key = $"Filter:{kvp.Key.Name}";
                if (settings.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
                {
                    kvp.Value.Text = value;
                    kvp.Value.ForeColor = filterActiveColor;
                }
                else
                {
                    SetPlaceholder(kvp.Value, kvp.Key);
                }
            }
            ApplyFilters(this, EventArgs.Empty);
        }

        private void LoadGridState()
        {
            var columnSettings = SettingsManager.LoadDialogColumnSettings("PartsListForm:partsGridView");
            if (columnSettings.Count > 0)
            {
                partsGridView.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
                foreach (DataGridViewColumn column in partsGridView.Columns)
                {
                    if (columnSettings.TryGetValue(column.Name, out var set))
                    {
                        column.DisplayIndex = set.DisplayIndex;
                        column.Width = Math.Max(column.MinimumWidth, set.Width);
                    }
                }
            }

            RestoreFilterState();
            RestoreSortState();
            RebuildFilterPanel();
        }

        private void PartsListForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            Rectangle boundsToSave = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            SettingsManager.SaveDialogIntSettings("PartsListForm:main", new Dictionary<string, int>
            {
                ["Width"] = boundsToSave.Width,
                ["Height"] = boundsToSave.Height,
                ["X"] = boundsToSave.X,
                ["Y"] = boundsToSave.Y
            });
            SettingsManager.SaveDialogSettings("PartsListForm:main", new Dictionary<string, bool>
            {
                ["Maximized"] = WindowState == FormWindowState.Maximized
            });

            SaveColumnSettings();
            SaveSortState();
            SaveFilterState();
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

        private void ShowBanner(string message, bool isError)
        {
            bannerLabel.Text = message;
            bannerPanel.BackColor = isError ? palette.Danger : palette.Success;
            bannerLabel.ForeColor = Color.White;
            bannerPanel.Visible = true;
            bannerTimer.Stop();
            bannerTimer.Start();
        }

        private ThemePalette palette = ThemeManager.GetPalette(new AppSettings());

        private void ApplyStyling()
        {
            palette = ThemeManager.GetPalette(appSettings);
            bool compact = UiStyler.IsCompact(appSettings);
            Font font = new("Segoe UI", appSettings.FontSize);
            FontManager.ApplyGlobalFont(this, font);
            UiStyler.ApplyTheme(this, palette, compact);
            UiStyler.ApplyToolStripTheme(commandStrip, palette, compact);
            UiStyler.ApplyDataGridTheme(partsGridView, palette, compact);
            filterPanel.BackColor = palette.Chrome;
            filterPanel.ForeColor = palette.TextPrimary;
            bannerLabel.BackColor = Color.Transparent;

            filterPlaceholderColor = palette.TextMuted;
            filterActiveColor = palette.TextPrimary;

            int spacing = compact ? Math.Max(4, palette.BaseSpacing - 2) : Math.Max(6, palette.BaseSpacing);
            filterPanel.Padding = new Padding(spacing);
            bannerLabel.Padding = new Padding(spacing + 4, Math.Max(2, spacing / 2), spacing + 4, Math.Max(2, spacing / 2));
            int measuredTextHeight = TextRenderer.MeasureText(
                "Ag",
                font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            bannerPanel.Height = UiLayoutMetrics.CalculateTextControlHeight(
                measuredTextHeight,
                compact ? 5 : 7,
                compact ? 30 : 34);
            int filterControlHeight = UiLayoutMetrics.CalculateTextControlHeight(
                measuredTextHeight,
                compact ? 4 : 6,
                compact ? 28 : 32);
            filterPanel.Height =
                filterControlHeight +
                filterPanel.Padding.Vertical +
                SystemInformation.HorizontalScrollBarHeight +
                (compact ? 6 : 10);

            foreach (var kvp in filterControls)
            {
                DataGridViewColumn column = kvp.Key;
                TextBox box = kvp.Value;
                box.Width = GetFilterBoxWidth(compact);
                box.Margin = new Padding(Math.Max(4, spacing - 2));
                if (string.IsNullOrWhiteSpace(box.Text) || string.Equals(box.Text, column.HeaderText, StringComparison.Ordinal))
                {
                    SetPlaceholder(box, column);
                }
                else
                {
                    box.ForeColor = filterActiveColor;
                }
            }

            ApplyMinimumColumnWidths();
        }

        private void ApplyMinimumColumnWidths()
        {
            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                int measuredHeaderWidth = TextRenderer.MeasureText(
                    column.HeaderText,
                    partsGridView.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix |
                    TextFormatFlags.NoPadding).Width;
                int minimumWidth = UiLayoutMetrics.CalculateTextControlWidth(
                    measuredHeaderWidth,
                    partsGridView.ColumnHeadersDefaultCellStyle.Padding.Horizontal,
                    chromeWidth: 22,
                    minimumWidth: 72);
                column.MinimumWidth = minimumWidth;
                column.Width = Math.Max(column.Width, minimumWidth);
            }
        }

        private int GetFilterBoxWidth(bool compact)
        {
            float scale = Math.Clamp(appSettings.FontSize / 10f, 0.85f, 1.8f);
            int baseWidth = compact ? 148 : 170;
            return Math.Max(130, (int)Math.Round(baseWidth * scale));
        }

        private bool IsPlaceholder(TextBox filterBox, DataGridViewColumn column)
        {
            return filterBox.ForeColor.ToArgb() == filterPlaceholderColor.ToArgb() &&
                string.Equals(filterBox.Text, column.HeaderText, StringComparison.Ordinal);
        }

        private void SetPlaceholder(TextBox filterBox, DataGridViewColumn column)
        {
            filterBox.ForeColor = filterPlaceholderColor;
            filterBox.Text = column.HeaderText;
        }
    }
}
