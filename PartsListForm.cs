using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;

namespace DSTVER
{
    public class PartsListForm : Form
    {
        private DataGridView partsGridView;
        private ToolStripDropDown columnSelectorMenu;
        private TableLayoutPanel filterPanel;
        private Dictionary<DataGridViewColumn, TextBox> filterControls;
        private string partsPath;
        private string iniFilePath;
        private AppSettings appSettings;
        // ✅ Event for file import
        public event Action<string> FileImported;

        private readonly Dictionary<string, int> fieldMappings = new Dictionary<string, int>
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

        public PartsListForm(AppSettings settings, string partsPath)
        {
            this.partsPath = partsPath;
            this.appSettings = settings;

            Text = "Parts List";
            Size = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MaximizeBox = true;
            MinimizeBox = true;
            MinimumSize = new Size(650, 350);
            // ✅ Setup DataGridView
            partsGridView = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToResizeColumns = true,
                AllowUserToOrderColumns = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            partsGridView.DefaultCellStyle.Font = this.Font;
            partsGridView.ColumnHeadersDefaultCellStyle.Font = this.Font;
            partsGridView.RowTemplate.Height = this.Font.Height + 20;
            partsGridView.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            partsGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
            partsGridView.ColumnHeadersHeight = this.Font.Height + 30;
            // ✅ Add Columns
            partsGridView.Columns.Add("FileName", "File Name");
            partsGridView.Columns.Add("DateCreated", "Date Created");

            foreach (var field in fieldMappings.Keys)
            {
                var column = new DataGridViewTextBoxColumn
                {
                    Name = field,
                    HeaderText = field,
                    Visible = false // Default hidden
                };
                partsGridView.Columns.Add(column);
            }

            // ✅ Enable Sorting
            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                column.SortMode = DataGridViewColumnSortMode.Automatic;
            }

            // ✅ Create Filter Panel with Placeholder Text
            filterPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = partsGridView.Columns.Count,
                Padding = new Padding(8)
            };

            filterControls = new Dictionary<DataGridViewColumn, TextBox>();

            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                TextBox filterBox = new TextBox
                {
                    Width = column.Width,
                    Margin = new Padding(10),
                    ForeColor = Color.Gray,
                    Text = column.HeaderText, // Placeholder text
                    Tag = column
                };

                // ✅ Handle placeholder behavior
                filterBox.GotFocus += (s, e) =>
                {
                    if (filterBox.ForeColor == Color.Gray)
                    {
                        filterBox.Text = "";
                        filterBox.ForeColor = Color.Black;
                    }
                };

                filterBox.LostFocus += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(filterBox.Text))
                    {
                        filterBox.Text = column.HeaderText;
                        filterBox.ForeColor = Color.Gray;
                    }
                };
                // make its font and height match your global setting
                filterBox.Font = this.Font;
                filterBox.AutoSize = false;
                filterBox.Height = this.Font.Height + 20;
                filterBox.Width = this.Font.Height *10;
                filterBox.GotFocus += (s, e) => { /* … */ };
                filterBox.LostFocus += (s, e) => { /* … */ };
                filterBox.TextChanged += ApplyFilters;
                filterControls[column] = filterBox;
            }

            UpdateFilterPanel();

            // Create Column Selector Menu
            columnSelectorMenu = new ToolStripDropDown();
            columnSelectorMenu.AutoClose = false;  // Prevent automatic closing
            var menuPanel = new ToolStripPanel();
            menuPanel.Dock = DockStyle.Fill;

            foreach (DataGridViewColumn column in partsGridView.Columns)
            {
                if (column.Name == "FileName" || column.Name == "DateCreated") continue;

                var menuItem = new ToolStripMenuItem(column.HeaderText)
                {
                    Checked = column.Visible,
                    CheckOnClick = true
                };

                menuItem.CheckedChanged += (s, e) =>
                {
                    column.Visible = menuItem.Checked;
                };

                columnSelectorMenu.Items.Add(menuItem);
            }

            // Add a separator and close button
            columnSelectorMenu.Items.Add(new ToolStripSeparator());
            var closeButton = new ToolStripMenuItem("Close");
            closeButton.Click += (s, e) =>
            {
                columnSelectorMenu.Close();
                UpdateFilterPanel();
            };
            columnSelectorMenu.Items.Add(closeButton);

            // Handle menu closing
            columnSelectorMenu.Closed += (s, e) =>
            {
                UpdateFilterPanel();
            };

            // Handle upper left corner click
            partsGridView.MouseClick += (s, e) =>
            {
                var hitTest = partsGridView.HitTest(e.X, e.Y);
                if (hitTest.Type == DataGridViewHitTestType.TopLeftHeader)
                {
                    if (columnSelectorMenu.Visible)
                    {
                        columnSelectorMenu.Close();
                    }
                    else
                    {
                        Point screenPoint = partsGridView.PointToScreen(new Point(0, partsGridView.ColumnHeadersHeight));
                        columnSelectorMenu.Show(screenPoint);
                    }
                }
            };

            partsGridView.CellDoubleClick += PartsGridView_CellDoubleClick;
            
            // ✅ Buttons
            Button importButton = new Button
            {
                Text = "Import",
                Size = new Size(80, 35),
                Dock = DockStyle.Bottom
            };
            importButton.Click += ImportSelectedFile;

            Button refreshButton = new Button
            {
                Text = "Refresh",
                Size = new Size(80, 35),
                Dock = DockStyle.Bottom
            };
            refreshButton.Click += (s, e) => LoadParts();

            closeButton.Click += (s, e) => Close();

            Controls.Add(partsGridView);
            Controls.Add(filterPanel);
            Controls.Add(importButton);
            Controls.Add(refreshButton);
            var ini = SettingsManager.GetIniFilePath("appConfig.ini");
            var settings2 = SettingsManager.LoadSettings(ini);
            var f = new Font("Segoe UI", settings2.FontSize);
            this.Font = f;
            FontManager.ApplyGlobalFont(this, f);
            LoadParts();
        }

        // Assist functions
        private void LoadParts()
        {
            partsGridView.Rows.Clear();
            // re‐pull the latest saved settings
            var ini = SettingsManager.GetIniFilePath("appConfig.ini");
            var conf = SettingsManager.LoadSettings(ini);
            partsPath = conf.PartsPath;

            if (!Directory.Exists(partsPath))
            {
                MessageBox.Show("Parts folder does not exist. Please check your settings.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

        private void UpdateFilterPanel()
        {
            filterPanel.Controls.Clear();
            filterPanel.ColumnCount = partsGridView.Columns.Cast<DataGridViewColumn>().Count(c => c.Visible);

            foreach (var column in partsGridView.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible))
            {
                filterPanel.Controls.Add(filterControls[column]); // Add TextBox with Placeholder
            }
        }

        // Event handlers
        private void ImportSelectedFile(object sender, EventArgs e)
        {
            if (partsGridView.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a valid file to import.", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string selectedFileName = partsGridView.SelectedRows[0].Cells["FileName"].Value.ToString();
            string fullFilePath = Path.Combine(partsPath, selectedFileName);

            // ✅ Trigger the import event
            FileImported?.Invoke(fullFilePath);

            Debug.WriteLine($"File imported: {selectedFileName}", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ApplyFilters(object sender, EventArgs e)
        {
            foreach (DataGridViewRow row in partsGridView.Rows)
            {
                if (row.IsNewRow) continue;

                bool visible = true;

                foreach (var column in partsGridView.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible))
                {
                    string filterText = filterControls[column].Text.Trim().ToLower();
                    if (!string.IsNullOrEmpty(filterText) && filterControls[column].ForeColor != Color.Gray)
                    {
                        string cellValue = row.Cells[column.Index].Value?.ToString()?.ToLower() ?? "";
                        if (!cellValue.Contains(filterText))
                        {
                            visible = false;
                            break;
                        }
                    }
                }

                row.Visible = visible;
            }
        }

        private void PartsGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            // ignore header or no‐row clicks
            if (e.RowIndex < 0)
                return;

            // reuse your import code
            ImportSelectedFile(sender, EventArgs.Empty);

            // then close the dialog
            this.Close();
        }
    }
} 