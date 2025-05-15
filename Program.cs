using System;
using OpenTK;
using OpenTK.Graphics.OpenGL;
using System.IO;
using System.Text.RegularExpressions;
using System.Text;
using System.Diagnostics;
using IniParser;
using IniParser.Model;
using OpenTK.Mathematics;
using OpenTK.GLControl;
using static TextVisualizer.Program;
using OpenTK.Windowing.Common;
using System.Text.Json.Serialization;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TextVisualizer
{
    static class Program
    {
        public class AppSettings
        {
            // define variables for loaded/saved settings
            // the below assigned valued are defaults when creating a new file when one does not exist
            public string ImportPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            public string PartsPath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Parts");
            public bool ReverseScrollWheel { get; set; } = false;
            public string BackgroundColor { get; set; } = "LightGray"; // Default color
            public string WindowColor { get; set; } = "LightGray";    // WinForms back‑color
            public int FontSize { get; set; } = 10;                    // default 10pt
        }

        public class SettingsForm : Form
        {
            private CheckBox reverseScrollCheckBox;
            private TextBox importPathTextBox;
            private Button browseImportPathButton;
            private TextBox partsPathTextBox;
            private Button browsePartsPathButton;
            private Button saveButton;
            private Button closeButton;
            private AppSettings appSettings;
            private string iniFilePath;
            private ListBox tabList;
            private Panel contentPanel;

            public SettingsForm(AppSettings settings, string iniPath)
            {
                this.appSettings = settings;
                this.iniFilePath = iniPath;

                Text = "Settings";
                Size = new Size(900, 460); // Ensure form is large enough
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                // Content panel
                contentPanel = new Panel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(10)
                };

                // Left-side navigation for tabs
                tabList = new ListBox
                {
                    Dock = DockStyle.Left,
                    Width = 125, // Slightly wider for better readability
                    IntegralHeight = false, // Prevents automatic height resizing
                    ItemHeight = 50, // Makes each item rectangular
                    BorderStyle = BorderStyle.FixedSingle // Removes rounded borders
                };

                // Add items to the list
                tabList.Items.Add("Paths");
                tabList.Items.Add("General");
                tabList.Items.Add("Colors");
                
                // Custom draw mode for a modern, rectangular look
                tabList.DrawMode = DrawMode.OwnerDrawFixed;
                tabList.DrawItem += (sender, e) =>
                {
                    e.DrawBackground();

                    // Define colors
                    Color textColor = e.State.HasFlag(DrawItemState.Selected) ? Color.White : Color.Black;
                    Color backColor = e.State.HasFlag(DrawItemState.Selected) ? Color.DarkGray : Color.LightGray;

                    // Fill background
                    using (SolidBrush brush = new SolidBrush(backColor))
                        e.Graphics.FillRectangle(brush, e.Bounds);

                    // Draw text
                    using (SolidBrush textBrush = new SolidBrush(textColor))
                        e.Graphics.DrawString(tabList.Items[e.Index].ToString(), tabList.Font, textBrush, e.Bounds.X + 15, e.Bounds.Y + 15);

                    e.DrawFocusRectangle();
                };

                // Set event handlers
                tabList.SelectedIndexChanged += TabList_SelectedIndexChanged;
                tabList.SelectedIndex = 0; // Default to "Paths"

                // Bottom panel to contain Save and Close buttons
                Panel buttonPanel = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 60,
                    Padding = new Padding(0, 0, 0, 0)
                };

                // Save Button (Smaller and aligned bottom right)
                saveButton = new Button
                {
                    Text = "Save",
                    Size = new Size(100, 40),
                    Padding = new Padding(0, 0, 0, 0),
                    DialogResult = DialogResult.OK    // ←
                };
                saveButton.Click += SaveButton_Click;
                this.AcceptButton = saveButton;      // pressing Enter will also Save

                // Close Button (Next to Save, just closes the form)
                closeButton = new Button
                {
                    Text = "Cancel",
                    Size = new Size(100, 40),
                    Padding = new Padding(0, 0, 0, 0),
                    DialogResult = DialogResult.Cancel // ←
                };
                this.CancelButton = closeButton;     // pressing Esc will Cancel

                // FlowLayoutPanel to manage button layout
                FlowLayoutPanel buttonFlow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(10),
                    WrapContents = false
                };

                buttonFlow.Controls.Add(saveButton);
                buttonFlow.Controls.Add(closeButton);
                buttonPanel.Controls.Add(buttonFlow);

                // Add controls to form
                Controls.Add(tabList);
                Controls.Add(contentPanel);
                Controls.Add(buttonPanel); // Add bottom button panel
                                           // once everything is built, pull the global size from your settings…
                var globalFont = new Font("Segoe UI", Program.LoadSettings(iniFilePath).FontSize);

                // apply it to *this* form and all its children & menus:
                this.Font = globalFont;
                Program.ApplyGlobalFont(this, globalFont);
                // Load the first tab by default
                LoadPathsTab();
            }

            private void TabList_SelectedIndexChanged(object sender, EventArgs e)
            {
                contentPanel.Controls.Clear();
                if (tabList.SelectedItem.ToString() == "Paths")
                {
                    LoadPathsTab();
                }
                else if (tabList.SelectedItem.ToString() == "General")
                {
                    LoadGeneralTab();
                }
                else if (tabList.SelectedItem.ToString() == "Colors")
                {
                    LoadColorsTab();
                }
            }

            private void LoadPathsTab()
            {
                Label importPathLabel = new Label
                {
                    Text = "Import Path:",
                    Location = new Point(130, 10),
                    AutoSize = true
                };
                contentPanel.Controls.Add(importPathLabel);

                importPathTextBox = new TextBox
                {
                    Location = new Point(140, 50),
                    Width = 370,
                    BorderStyle = BorderStyle.FixedSingle,
                    Text = appSettings.ImportPath // ✅ Ensure the text box loads the saved path
                };
                contentPanel.Controls.Add(importPathTextBox);

                browseImportPathButton = new Button
                {
                    Text = "Browse...",
                    Location = new Point(530, 50),
                    Width = 120,
                    Height = 40,
                    BackColor = Color.LightGray,
                    FlatStyle = FlatStyle.Flat
                };
                browseImportPathButton.FlatAppearance.BorderSize = 0; // Remove button border
                browseImportPathButton.MouseEnter += (s, e) => browseImportPathButton.BackColor = Color.DarkGray;
                browseImportPathButton.MouseLeave += (s, e) => browseImportPathButton.BackColor = Color.LightGray;
                browseImportPathButton.Click += BrowseImportPathButton_Click;
                contentPanel.Controls.Add(browseImportPathButton);

                // Parts Path Label
                Label partsPathLabel = new Label
                {
                    Text = "Parts Path:",
                    Location = new Point(130, 90),
                    AutoSize = true
                };
                contentPanel.Controls.Add(partsPathLabel);

                // Parts Path TextBox
                partsPathTextBox = new TextBox
                {
                    Location = new Point(140, 130),
                    Width = 370,
                    BorderStyle = BorderStyle.FixedSingle,
                    Text = appSettings.PartsPath
                };
                contentPanel.Controls.Add(partsPathTextBox);

                // Parts Path Browse Button
                browsePartsPathButton = new Button
                {
                    Text = "Browse...",
                    Location = new Point(530, 130),
                    Width = 120,
                    Height = 40,
                    BackColor = Color.LightGray,
                    FlatStyle = FlatStyle.Flat
                };

                browsePartsPathButton.FlatAppearance.BorderSize = 0;
                browsePartsPathButton.MouseEnter += (s, e) => browsePartsPathButton.BackColor = Color.DarkGray;
                browsePartsPathButton.MouseLeave += (s, e) => browsePartsPathButton.BackColor = Color.LightGray;
                browsePartsPathButton.Click += BrowsePartsPathButton_Click;
                contentPanel.Controls.Add(browsePartsPathButton);
            }

            private void LoadGeneralTab()
            {
                reverseScrollCheckBox = new CheckBox
                {
                    Text = "Reverse Scroll Wheel",
                    Checked = appSettings.ReverseScrollWheel,
                    Location = new Point(130, 10),
                    AutoSize = true
                };
                contentPanel.Controls.Add(reverseScrollCheckBox);
            }

            private ComboBox colorDropdown;
            private ComboBox windowColorDropdown, fontSizeDropdown;
            private void LoadColorsTab()
            {
                int y = 10;

                // Window background
                Label winColorLbl = new Label
                {
                    Text = "Window Color:",
                    Location = new Point(130, 10),
                    AutoSize = true
                };
                contentPanel.Controls.Add(winColorLbl);

                windowColorDropdown = new ComboBox
                {
                    Location = new Point(400, 10),
                    Width = 150,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                foreach (var c in new[] { "White", "LightGray", "DarkGray", "LightBlue" })
                    windowColorDropdown.Items.Add(c);
                windowColorDropdown.SelectedItem = appSettings.WindowColor;
                contentPanel.Controls.Add(windowColorDropdown);

                Label colorLabel = new Label
                {
                    Text = "Background Color:",
                    Location = new Point(130, 60),
                    //Font = new Font("Segoe UI", 10, FontStyle.Regular),
                    AutoSize = true
                };
                contentPanel.Controls.Add(colorLabel);

                colorDropdown = new ComboBox
                {
                    Location = new Point(400, 60),
                    Width = 200,
                    //Font = new Font("Segoe UI", 10),
                    DropDownStyle = ComboBoxStyle.DropDownList
                };

                // Add color options
                colorDropdown.Items.Add("Black");
                colorDropdown.Items.Add("White");
                colorDropdown.Items.Add("LightGray");
                colorDropdown.Items.Add("DarkGray");
                colorDropdown.Items.Add("LightBlue");

                // Set the current selection to the saved value
                colorDropdown.SelectedItem = appSettings.BackgroundColor;
                contentPanel.Controls.Add(colorDropdown);

                // Font size
                y += 40;
                Label fontSizeLbl = new Label
                {
                    Text = "Font Size:",
                    Location = new Point(130, 110),
                    AutoSize = true
                };
                contentPanel.Controls.Add(fontSizeLbl);

                fontSizeDropdown = new ComboBox
                {
                    Location = new Point(400, 110),
                    Width = 80,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                for (int pt = 8; pt <= 18; pt += 2)
                    fontSizeDropdown.Items.Add(pt.ToString());
                fontSizeDropdown.SelectedItem = appSettings.FontSize.ToString();
                contentPanel.Controls.Add(fontSizeDropdown);
            }

            private void BrowseImportPathButton_Click(object sender, EventArgs e)
            {
                using (FolderBrowserDialog folderDialog = new FolderBrowserDialog())
                {
                    folderDialog.Description = "Select Import Path";
                    if (folderDialog.ShowDialog() == DialogResult.OK)
                    {
                        importPathTextBox.Text = folderDialog.SelectedPath;
                    }
                }
            }

            private void BrowsePartsPathButton_Click(object sender, EventArgs e)
            {
                using (FolderBrowserDialog folderDialog = new FolderBrowserDialog())
                {
                    folderDialog.Description = "Select Parts Path";
                    if (folderDialog.ShowDialog() == DialogResult.OK)
                    {
                        partsPathTextBox.Text = folderDialog.SelectedPath;
                    }
                }
            }

            private void SaveButton_Click(object sender, EventArgs e)
            {
                appSettings.ImportPath = importPathTextBox.Text;
                appSettings.PartsPath = partsPathTextBox.Text;
                appSettings.ReverseScrollWheel = reverseScrollCheckBox?.Checked ?? appSettings.ReverseScrollWheel;

                // Save selected background color
                if (colorDropdown?.SelectedItem != null)
                {
                    appSettings.BackgroundColor = colorDropdown.SelectedItem.ToString();
                }
                if (windowColorDropdown?.SelectedItem != null)
                {
                    appSettings.WindowColor = windowColorDropdown.SelectedItem.ToString();
                }
                if (fontSizeDropdown?.SelectedItem != null)
                {
                    appSettings.FontSize = int.Parse(fontSizeDropdown.SelectedItem.ToString());
                }

                Program.SaveSettings(appSettings, iniFilePath);
                MessageBox.Show("Settings saved successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Program.LoadSettings(iniFilePath);
                // Close the settings form after saving
                Close();
            }
        }

        public class PartsListForm : Form
        {
            private DataGridView partsGridView;
            private ContextMenuStrip columnSelectorMenu;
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

                // ✅ Create Column Selector Menu
                columnSelectorMenu = new ContextMenuStrip();
                foreach (DataGridViewColumn column in partsGridView.Columns)
                {
                    if (column.Name == "FileName" || column.Name == "DateCreated") continue;

                    ToolStripMenuItem menuItem = new ToolStripMenuItem(column.HeaderText)
                    {
                        Checked = column.Visible,
                        CheckOnClick = true
                    };

                    menuItem.CheckedChanged += (s, e) =>
                    {
                        column.Visible = menuItem.Checked;
                        UpdateFilterPanel();
                    };
                    columnSelectorMenu.Items.Add(menuItem);
                }

                // ✅ Detect Click on Upper Left Corner for Column Selection
                partsGridView.MouseClick += (s, e) =>
                {
                    var hitTest = partsGridView.HitTest(e.X, e.Y);
                    if (hitTest.Type == DataGridViewHitTestType.TopLeftHeader)
                    {
                        columnSelectorMenu.Show(partsGridView, e.Location);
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

                Button closeButton = new Button
                {
                    Text = "Close",
                    Size = new Size(80, 35),
                    Dock = DockStyle.Bottom
                };
                closeButton.Click += (s, e) => Close();

                Controls.Add(partsGridView);
                Controls.Add(filterPanel);
                Controls.Add(importButton);
                Controls.Add(refreshButton);
                Controls.Add(closeButton);
                var ini = Program.GetIniFilePath("appConfig.ini");
                var settings2 = Program.LoadSettings(ini);
                var f = new Font("Segoe UI", settings2.FontSize);
                this.Font = f;
                Program.ApplyGlobalFont(this, f);
                LoadParts();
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

            private void LoadParts()
            {
                partsGridView.Rows.Clear();
                // re‐pull the latest saved settings
                var ini = Program.GetIniFilePath("appConfig.ini");
                var conf = Program.LoadSettings(ini);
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

            private void UpdateFilterPanel()
            {
                filterPanel.Controls.Clear();
                filterPanel.ColumnCount = partsGridView.Columns.Cast<DataGridViewColumn>().Count(c => c.Visible);

                foreach (var column in partsGridView.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible))
                {
                    filterPanel.Controls.Add(filterControls[column]); // Add TextBox with Placeholder
                }
            }
        }

        static void SaveSettings(AppSettings settings, string savePath)
        {
            var parser = new FileIniDataParser();
            IniData data = new IniData();

            // next steps, create logic to only write defaults when neccessary
            // right now it is writing this every time save settings is called
            data["Paths"]["ImportPath"] = settings.ImportPath;
            data["Paths"]["PartsPath"] = settings.PartsPath;
            data["System Options"]["ReverseScrollWheel"] = settings.ReverseScrollWheel.ToString();
            data["Appearance"]["BackgroundColor"] = settings.BackgroundColor;
            data["Appearance"]["WindowColor"] = settings.WindowColor;
            data["Appearance"]["FontSize"] = settings.FontSize.ToString();

            parser.WriteFile(savePath, data);
        }

        static AppSettings LoadSettings(string loadPath)
        {
            var parser = new FileIniDataParser();
            AppSettings settings = new AppSettings();

            if (!File.Exists(loadPath))
            {
                // If the file doesn't exist, create it with default settings
                Debug.WriteLine("INI file not found. Creating a new one with default values.");
                SaveSettings(settings, loadPath);
                return settings; // Return defaults since we just created the file
            }

            IniData data = parser.ReadFile(loadPath);

            settings.ImportPath = data["Paths"].ContainsKey("ImportPath")
                ? data["Paths"]["ImportPath"]
                : settings.ImportPath;

            settings.PartsPath = data["Paths"].ContainsKey("PartsPath")
                ? data["Paths"]["PartsPath"]
                : settings.PartsPath;

            settings.ReverseScrollWheel = data["System Options"].ContainsKey("ReverseScrollWheel")
                ? bool.Parse(data["System Options"]["ReverseScrollWheel"])
                : settings.ReverseScrollWheel;

            settings.BackgroundColor = data["Appearance"].ContainsKey("BackgroundColor")
                ? data["Appearance"]["BackgroundColor"]
                : settings.BackgroundColor;

            settings.WindowColor = data["Appearance"].ContainsKey("WindowColor")
                ? data["Appearance"]["WindowColor"]
                : settings.WindowColor;
            
            settings.FontSize = data["Appearance"].ContainsKey("FontSize")
                ? int.Parse(data["Appearance"]["FontSize"])
                : settings.FontSize;


            return settings;
        }

        static string GetIniFilePath(string fileName)
        {
            string iniFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IniFiles");

            if (!Directory.Exists(iniFolder))
                Directory.CreateDirectory(iniFolder); // Ensure the folder exists

            return Path.Combine(iniFolder, fileName);
        }

        private static Color GetBackgroundColor(string colorName)
        {
            return colorName switch
            {
                "Black" => Color.Black,
                "White" => Color.White,
                "LightGray" => Color.LightGray,
                "DarkGray" => Color.DarkGray,
                "LightBlue" => Color.LightBlue,
                _ => Color.LightGray // Default if unrecognized
            };
        }

        public static class MathHelperExtensions
        {
            /// <summary>
            /// Unprojects a screen-space point into world space.
            /// </summary>
            /// <param name="screenPos">Screen-space coordinates (X, Y in pixels, Z in [0,1]).</param>
            /// <param name="view">The view matrix.</param>
            /// <param name="projection">The projection matrix.</param>
            /// <param name="viewport">The viewport rectangle.</param>
            /// <returns>The unprojected world-space coordinate.</returns>
            public static Vector3 UnProject(Vector3 screenPos, Matrix4 view, Matrix4 projection, Rectangle viewport)
            {
                // Convert screen coordinates to normalized device coordinates.
                Vector4 ndc = new Vector4();
                ndc.X = (screenPos.X - viewport.X) / viewport.Width * 2.0f - 1.0f;
                ndc.Y = (screenPos.Y - viewport.Y) / viewport.Height * 2.0f - 1.0f;
                ndc.Z = 2.0f * screenPos.Z - 1.0f;
                ndc.W = 1.0f;

                // Compute combined projection-view matrix and invert it.
                Matrix4 projView = projection * view;
                Matrix4 invProjView = Matrix4.Invert(projView);

                // Explicitly use the Matrix4 overload.
                Vector4 world = invProjView * ndc;

                // Perform perspective divide.
                if (world.W != 0.0f)
                {
                    world.X /= world.W;
                    world.Y /= world.W;
                    world.Z /= world.W;
                }

                return new Vector3(world.X, world.Y, world.Z);
            }
        }

        /// <summary>
        /// Recursively applies the given Font to every Control
        /// and to every ToolStrip/MenuStrip/ContextMenuStrip and their items.
        /// </summary>
        public static void ApplyGlobalFont(Control parent, Font font)
        {
            // 1) apply to the Control itself
            parent.Font = font;

            // 2) recurse into WinForms children
            foreach (Control c in parent.Controls)
                ApplyGlobalFont(c, font);

            // 3) if this Control *is* a ToolStrip (includes MenuStrip, ContextMenuStrip)
            if (parent is ToolStrip ts)
                ApplyToToolStrip(ts, font);

            // 4) if it has a ContextMenuStrip attached
            if (parent.ContextMenuStrip != null)
                ApplyToToolStrip(parent.ContextMenuStrip, font);
        }

        static void ApplyToToolStrip(ToolStrip strip, Font font)
        {
            strip.Font = font;
            foreach (ToolStripItem item in strip.Items)
                ApplyToItemAndChildren(item, font);
        }

        static void ApplyToItemAndChildren(ToolStripItem item, Font font)
        {
            item.Font = font;
            if (item is ToolStripDropDownItem dd)
            {
                foreach (ToolStripItem child in dd.DropDownItems)
                    ApplyToItemAndChildren(child, font);
            }
        }

        [STAThread]
        static void Main()
        {
            // Initialize variables
            int shaderProgram = 0;
            int vao = 0;
            int vbo = 0;
            int profileVertexCount = 0;
            float[] profileGeometry = null;
            bool geometryDirty = true;
            string selectedFilePath = "";
            string appConfigPath = GetIniFilePath("appConfig.ini"); // set INI path

            Headerizer headerizer = new Headerizer(); // instantiate Headerizer public class

            var appSettings = LoadSettings(appConfigPath); // load INI

            // Do some more initializing
            Application.SetCompatibleTextRenderingDefault(false);
            Application.EnableVisualStyles();

            // uncomment to debug load settings
            //Debug.WriteLine($"Loaded settings: ImportPath={appSettings.ImportPath}, RSW={appSettings.ReverseScrollWheel}, BackgroundColor={appSettings.BackgroundColor}");

            // Orbit camera parameters:
            float cameraAngleX = 45.0f; // in degrees; adjust default as needed
            float cameraAngleY = 30.0f; // in degrees; adjust default as needed
            float cameraZoom = 500.0f;  // distance from target

            // The object’s center (the pivot for rotation)
            Vector3 targetPosition = new Vector3(0, 0, 0);
            Vector2 viewportDragOffset = new Vector2(0, 0);

            int CompileShader(ShaderType type, string source)
            {
                int shader = GL.CreateShader(type);
                GL.ShaderSource(shader, source);
                GL.CompileShader(shader);
                GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
                if (status == 0)
                {
                    string info = GL.GetShaderInfoLog(shader);
                    throw new Exception($"Error compiling {type}: {info}");
                }
                return shader;
            }

            int CreateShaderProgram(string vertexSource, string fragmentSource)
            {
                int vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
                int fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);
                int program = GL.CreateProgram();
                GL.AttachShader(program, vertexShader);
                GL.AttachShader(program, fragmentShader);
                GL.LinkProgram(program);
                GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int status);
                if (status == 0)
                {
                    string info = GL.GetProgramInfoLog(program);
                    throw new Exception($"Error linking program: {info}");
                }
                // Shaders can be detached and deleted after linking
                GL.DetachShader(program, vertexShader);
                GL.DetachShader(program, fragmentShader);
                GL.DeleteShader(vertexShader);
                GL.DeleteShader(fragmentShader);
                return program;
            }

            var newFont = new Font("Segoe UI", appSettings.FontSize);

            // Setup main form 
            Form mainForm = new Form
            {
                Text = "DSTVER",
                Size = new System.Drawing.Size(1200, 900),
                // load "app.ico" from your <exeFolder>\icons\app.ico
                Icon = new Icon(Path.Combine(Application.StartupPath,"icons","DSTVER.ico"))
            };

            mainForm.BackColor = GetBackgroundColor(appSettings.BackgroundColor);
            mainForm.Font = new Font("Segoe UI", appSettings.FontSize);
            // apply everywhere on your main form:
            mainForm.Font = newFont;   // ensures inheritance

            // mainForm.Font = new Font("Segoe UI", appSettings.FontSize);
            // Creating and setting up the ToolStrip
            ToolStrip toolStrip = new ToolStrip
            {
                Dock = DockStyle.Top,
                ImageScalingSize = new System.Drawing.Size(32, 32), // Set icon size
                TextDirection = ToolStripTextDirection.Horizontal,
                BackColor = GetBackgroundColor(appSettings.WindowColor),
                GripStyle = ToolStripGripStyle.Hidden
            };

            // Load icons (Ensure these image files exist)
            Image openFileIcon = Image.FromFile("icons/open.png");
            Image redrawIcon = Image.FromFile("icons/redraw.png");
            Image closePartIcon = Image.FromFile("icons/close.png");
            Image partsListIcon = Image.FromFile("icons/parts.png");
            Image exportSTPIcon = Image.FromFile("icons/exportstep.png");
            Image printScreenIcon = Image.FromFile("icons/print.png");
            Image settingsIcon = Image.FromFile("icons/settings.png");
            Image helpIcon = Image.FromFile("icons/help.png");

            // Create buttons with icons and text
            ToolStripButton openFileButton = new ToolStripButton("Open File", openFileIcon);
            ToolStripButton redrawButton = new ToolStripButton("Redraw", redrawIcon);
            ToolStripButton closePartButton = new ToolStripButton("Close Part", closePartIcon);
            ToolStripButton partsListButton = new ToolStripButton("Parts List", partsListIcon);
            ToolStripButton exportSTPButton = new ToolStripButton("Export STEP", exportSTPIcon);
            ToolStripButton printScreenButton = new ToolStripButton("Print Screen", printScreenIcon);
            ToolStripButton settingsButton = new ToolStripButton("Settings", settingsIcon);
            ToolStripButton helpButton = new ToolStripButton("Help", helpIcon);

            // Align text below the icons
            foreach (ToolStripButton button in new[] { openFileButton, redrawButton, closePartButton, partsListButton, exportSTPButton, printScreenButton, settingsButton, helpButton })
            {
                button.TextImageRelation = TextImageRelation.ImageAboveText;
            }

            // Add buttons to ToolStrip (In the correct order)
            toolStrip.Items.AddRange(new ToolStripItem[]
            {
                openFileButton,
                redrawButton,
                closePartButton,
                partsListButton,
                exportSTPButton,
                printScreenButton,
                settingsButton,
                helpButton
            });

            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1
            };

            // Define row sizes (ToolStrip takes minimal space, SplitContainer takes remaining)
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));  // ToolStrip row (minimal size)
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // SplitContainer row (fills remaining space)

            // Add ToolStrip to the first row of the TableLayoutPanel
            tableLayoutPanel.Controls.Add(toolStrip, 0, 0);

            // Create the SplitContainer to divide render area and text list
            SplitContainer splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                FixedPanel = FixedPanel.Panel2 // Keep ListBox panel fixed if resizing
            };

            GLControl glControl = new GLControl()
            {
                Dock = DockStyle.Fill,
                // Optionally set VSync, etc.
            };

            // Create ListBox for text display
            ListBox listBox = new ListBox
            {
                Dock = DockStyle.Fill
            };

            // Add GLControl to left panel, ListBox to right panel
            splitContainer.Panel1.Controls.Add(glControl);
            splitContainer.Panel2.Controls.Add(listBox);
            splitContainer.FixedPanel = FixedPanel.Panel2;

            // Allow drag and drop functionality
            mainForm.AllowDrop = true;

            mainForm.Load += (s, e) =>
            {
                // now the form has its true ClientSize
                int totalWidth = mainForm.ClientSize.Width;
                splitContainer.SplitterDistance = (int)(totalWidth * 0.70);
            };

            // Add SplitContainer to second row of the TableLayoutPanel
            tableLayoutPanel.Controls.Add(splitContainer, 0, 1);

            // Finally, add the TableLayoutPanel to the form
            mainForm.Controls.Add(tableLayoutPanel);

            // Setup the OpenFileDialog
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "Open Text File",
                Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*",
                InitialDirectory = appSettings.ImportPath

            };

            // Redraw button event
            redrawButton.Click += (sender, e) =>
            {
                Debug.WriteLine("Redraw clicked - Resetting camera");

                // Reset camera angles to default
                cameraAngleX = 45.0f; // Default X-axis angle
                cameraAngleY = 30.0f; // Default Y-axis angle
                cameraZoom = 500.0f;  // Default zoom level

                // Reset target position (pivot point for rotation)
                targetPosition = new Vector3(0, 0, 0);

                // Reset drag offset
                viewportDragOffset = new Vector2(0, 0);

                // Refresh the OpenGL render
                glControl.Invalidate();
            };

            // Export STEP button event
            exportSTPButton.Click += (sender, e) =>
            {
                MessageBox.Show("Exporting STEP file... OOps?");
            };

            closePartButton.Click += (sender, e) =>
            {
                // Clear the ListBox
                listBox.Items.Clear();

                // Reset all Headerizer values to default (empty)
                headerizer.StCodeProfile = "";
                headerizer.NbLength = 0;
                headerizer.NbWebThickness = 0;
                headerizer.NbFlangeWidth = 0;
                headerizer.NbProfileHeight = 0;
                headerizer.NbFlangeThickness = 0;

                // Mark geometry as needing an update (forces the Paint event to run)
                geometryDirty = true;

                // Trigger the Paint event (this will clear the renderer if there are no values)
                glControl.Invalidate();

                Debug.WriteLine("Close Part completed.");
            };


            // Help button event
            helpButton.Click += (sender, e) =>
            {
                MessageBox.Show("Help is not yet implemented. Oh no...", "Help");
            };

            // Setup event handler for Open File
            openFileButton.Click += (sender, e) =>
            {
                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    selectedFilePath = openFileDialog.FileName;
                    Debug.WriteLine("File selected: " + selectedFilePath);  // Optional: show a confirmation

                    listBox.Items.Clear();
                    var parser = new TextParser();
                    var lines = parser.ParseFile(selectedFilePath);
                    foreach (var line in lines)
                    {
                        listBox.Items.Add(line);
                    }
                    parser.Arrayer(selectedFilePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
                    headerizer.LoadHeader(array1); // Load header data

                    // refresh the grid
                    glControl.Invalidate();

                    // uncomment the below to debug the input data
                    //DataDisplayForm displayForm = new DataDisplayForm();
                    //displayForm.DisplayData(array1, matrices);
                    //displayForm.ShowDialog();
                }
            };

            // Setup event handler to show allowable files for drag and drop import
            mainForm.DragEnter += (sender, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);

                    // Allow only one file and check the extension
                    if (files.Length == 1 && (files[0].EndsWith(".nc1", StringComparison.OrdinalIgnoreCase)))
                    {
                        e.Effect = DragDropEffects.Copy; // Allow drop
                    }
                    else
                    {
                        e.Effect = DragDropEffects.None; // Block invalid files
                    }
                }
                else
                {
                    e.Effect = DragDropEffects.None;
                }
            };

            // Setup event handler for drag and drop import
            mainForm.DragDrop += (sender, e) =>
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                string draggedFilePath = files[0]; // Guaranteed to be one valid file

                Debug.WriteLine("File imported: " + draggedFilePath); // Optional: show a confirmation

                listBox.Items.Clear();
                var parser = new TextParser();
                var lines = parser.ParseFile(draggedFilePath);
                foreach (var line in lines)
                {
                    listBox.Items.Add(line);
                }
                parser.Arrayer(draggedFilePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
                headerizer.LoadHeader(array1); // Load header data

                // refresh the grid
                glControl.Invalidate();

                // Optional form to debug imported data
                //
                // DataDisplayForm displayForm = new DataDisplayForm();
                // displayForm.DisplayData(array1, matrices);
                // displayForm.ShowDialog();
            };

            void HandleFileImport(string filePath)
            {
                Debug.WriteLine($"Importing file from Parts List: {filePath}");

                listBox.Items.Clear();
                var parser = new TextParser();
                var lines = parser.ParseFile(filePath);

                foreach (var line in lines)
                {
                    listBox.Items.Add(line);
                }

                parser.Arrayer(filePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
                headerizer.LoadHeader(array1); // Load header data

                // refresh the grid
                glControl.SwapBuffers();
                glControl.Refresh();
            }

            // Event handler stubs for menu items;
            printScreenButton.Click += (sender, e) => MessageBox.Show("Print Screen clicked");

            partsListButton.Click += (sender, e) =>
            {
                var partsList = new PartsListForm(appSettings, appConfigPath);
                partsList.FileImported += HandleFileImport; // handle any imported parts
                                                            // stamp on your global font before you show it:
                var globalFont = new Font("Segoe UI", appSettings.FontSize);
                partsList.Font = globalFont;
                ApplyGlobalFont(partsList, globalFont);

                partsList.ShowDialog();
            };

            settingsButton.Click += (sender, e) =>
            {
                using (var settingsForm = new SettingsForm(appSettings, appConfigPath))
                {
                    if (settingsForm.ShowDialog() == DialogResult.OK)
                    {
                        // 1) Pull in your new paths
                        //openFileDialog.InitialDirectory = appSettings.ImportPath;
                        LoadSettings(appConfigPath);
                        // 2) Re-apply window & control back‑colors
                        mainForm.BackColor = GetBackgroundColor(appSettings.WindowColor);
                        toolStrip.BackColor = GetBackgroundColor(appSettings.WindowColor);

                        // 2) re‑apply GL clear‑color…
                        var bg = GetBackgroundColor(appSettings.BackgroundColor);
                        GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
                        glControl.Invalidate();

                        // 3) re‑apply global font:
                        var f = new Font("Segoe UI", appSettings.FontSize);
                        // sets the Font on the form itself (so newly created child controls inherit)
                        mainForm.Font = f;
                        // *and* walk every existing control + strip:
                        ApplyGlobalFont(mainForm, f);
                    }
                }
            };

            // For ray‐casting panning
            Vector3 lastIntersection = new Vector3();

            // For tracking mouse movement for each button
            Vector2 lastLeftMousePos = new Vector2();
            Vector2 lastRightMousePos = new Vector2();

            // Variables for viewport drag (in pixel units)
            Vector2 lastMiddleMousePos = new Vector2();


            // Initialize viewport to a default value (you can update it in the Resize event)
            Rectangle viewport = new Rectangle(0, 0, glControl.Width, glControl.Height);

            // Initialize projectionMatrix to Identity (will be updated on Resize)
            Matrix4 projectionMatrix = Matrix4.Identity;
            
            glControl.Load += (sender, e) =>
            {
                Color bgColor = GetBackgroundColor(appSettings.BackgroundColor);
                GL.ClearColor(bgColor.R / 255f, bgColor.G / 255f, bgColor.B / 255f, 1.0f);
                GL.Enable(EnableCap.DepthTest);
                ApplyGlobalFont(mainForm, newFont);
                // Compile and link shaders.
                string vertexShaderSource = @"
                    #version 330 core
                    layout(location = 0) in vec3 aPosition;
                    layout(location = 1) in vec3 aColor;
                    uniform mat4 mvp;
                    uniform vec2 viewportDrag;
                    out vec3 vColor;
                    void main()
                    {
                        gl_Position = mvp * vec4(aPosition, 1.0);
                        gl_Position.xy += viewportDrag;
                        vColor = aColor;
                    }
                ";
                string fragmentShaderSource = @"
                    #version 330 core
                    in vec3 vColor;
                    out vec4 fragColor;
                    void main()
                    {
                        fragColor = vec4(vColor, 1.0);
                    }
                ";
                shaderProgram = CreateShaderProgram(vertexShaderSource, fragmentShaderSource);

                // Create VAO and VBO.
                vao = GL.GenVertexArray();
                vbo = GL.GenBuffer();

            };

            glControl.Resize += (sender, e) =>
            {
                GL.Viewport(0, 0, glControl.Width, glControl.Height);
                viewport = new Rectangle(0, 0, glControl.Width, glControl.Height);
                projectionMatrix = Matrix4.CreatePerspectiveFieldOfView(
                                       (float)Math.PI / 4,
                                       glControl.Width / (float)glControl.Height,
                                       1.0f,
                                       10000.0f);
                GL.MatrixMode(MatrixMode.Projection);
                GL.LoadMatrix(ref projectionMatrix);
            };

            Matrix4 GetViewMatrix()
            {
                float radX = MathHelper.DegreesToRadians(cameraAngleX);
                float radY = MathHelper.DegreesToRadians(cameraAngleY);
                Vector3 offset = new Vector3(
                    cameraZoom * (float)(Math.Cos(radY) * Math.Sin(radX)),
                    cameraZoom * (float)Math.Sin(radY),
                    cameraZoom * (float)(Math.Cos(radY) * Math.Cos(radX))
                );
                Vector3 cameraPosition = targetPosition + offset;
                return Matrix4.LookAt(cameraPosition, targetPosition, Vector3.UnitY);
            }

            glControl.MouseDown += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    lastLeftMousePos = new Vector2(e.X, e.Y);
                }
                else if (e.Button == MouseButtons.Right)
                {
                    // Because OpenTK’s screen coordinates have Y=0 at the top in WinForms,
                    // convert the mouse Y coordinate as needed.
                    int mouseX = e.X;
                    int mouseY = viewport.Height - e.Y; // viewport should be set in your Resize event
                                                        // For the near-plane, use 0 as Z.
                    lastIntersection = MathHelperExtensions.UnProject(new Vector3(mouseX, mouseY, 0f), GetViewMatrix(), projectionMatrix, viewport);
                }
                else if (e.Button == MouseButtons.Middle)
                {
                    // NEW: Start tracking viewport drag
                    lastMiddleMousePos = new Vector2(e.X, e.Y);
                }
            };

            glControl.MouseMove += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    // Orbit rotation
                    Vector2 delta = new Vector2(e.X - lastLeftMousePos.X, e.Y - lastLeftMousePos.Y);
                    lastLeftMousePos = new Vector2(e.X, e.Y);
                    float rotationSensitivity = 0.5f;
                    cameraAngleX += delta.X * rotationSensitivity;
                    cameraAngleY -= delta.Y * rotationSensitivity;
                    cameraAngleY = MathHelper.Clamp(cameraAngleY, -89f, 89f);
                    glControl.Invalidate();
                }
                else if (e.Button == MouseButtons.Right)
                {
                    int mouseX = e.X;
                    int mouseY = viewport.Height - e.Y;
                    Vector3 newIntersection = MathHelperExtensions.UnProject(new Vector3(mouseX, mouseY, 0f), GetViewMatrix(), projectionMatrix, viewport);
                    Vector3 delta = newIntersection - lastIntersection;
                    targetPosition += delta;
                    lastIntersection = newIntersection;
                    glControl.Invalidate();
                }
                else if (e.Button == MouseButtons.Middle)
                {
                    // NEW: Handle viewport drag (shift rendered image in screen space)
                    Vector2 currentMiddlePos = new Vector2(e.X, e.Y);
                    Vector2 delta = currentMiddlePos - lastMiddleMousePos;
                    viewportDragOffset += delta*1000f;
                    lastMiddleMousePos = currentMiddlePos;
                    glControl.Invalidate();
                }
            };

            glControl.MouseWheel += (sender, e) =>
            {
                float zoomFactor = 10.0f; // Adjust sensitivity
                int direction = appSettings.ReverseScrollWheel ? -1 : 1;

                if (e.Delta > 0)
                    cameraZoom -= zoomFactor * direction;
                else
                    cameraZoom += zoomFactor * direction;

                cameraZoom = Math.Max(10.0f, Math.Min(1000.0f, cameraZoom));
                glControl.Invalidate();
            };

            glControl.Paint += (sender, e) =>
            {
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

                (profileGeometry, profileVertexCount) = RenderProfile(headerizer.StCodeProfile,
                        headerizer.NbLength,
                        headerizer.NbWebThickness,
                        headerizer.NbFlangeWidth,
                        headerizer.NbProfileHeight,
                        headerizer.NbFlangeThickness);
                geometryDirty = true;

                // Compute the view matrix (using your GetViewMatrix routine) and the mvp.
                Matrix4 view = GetViewMatrix();
                Matrix4 model = Matrix4.Identity; // object in its local space
                Matrix4 mvp = model * view * projectionMatrix; // note: adjust multiplication order as needed
                                                               // (If you use column‑major matrices, you typically do mvp = projection * view * model)
                                                               //mvp = projectionMatrix * view * model;

                // Use our shader program.
                GL.UseProgram(shaderProgram);

                // Set the mvp uniform.
                int mvpLocation = GL.GetUniformLocation(shaderProgram, "mvp");
                GL.UniformMatrix4(mvpLocation, false, ref mvp);

                // Convert pixel offset to normalized device coordinates:
                Vector2 normalizedDrag = new Vector2(2f * viewportDragOffset.X / glControl.Width, -2f * viewportDragOffset.Y / glControl.Height);
                int viewportDragLocation = GL.GetUniformLocation(shaderProgram, "viewportDrag");
                GL.Uniform2(viewportDragLocation, normalizedDrag);

                // If we have an I-beam and geometry is dirty, update VBO.
                if (profileGeometry != null && geometryDirty)
                {
                    GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
                    GL.BufferData(BufferTarget.ArrayBuffer, profileGeometry.Length * sizeof(float), profileGeometry, BufferUsageHint.DynamicDraw);
                    geometryDirty = false;
                }

                // Bind the VAO and set up attribute pointers.
                GL.BindVertexArray(vao);
                GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
                // Position attribute (location 0)
                GL.EnableVertexAttribArray(0);
                GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 0);
                // Color attribute (location 1)
                GL.EnableVertexAttribArray(1);
                GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 6 * sizeof(float), 3 * sizeof(float));

                // Draw the I-beam geometry if available.
                if (profileGeometry != null)
                {
                    GL.DrawArrays(PrimitiveType.Triangles, 0, profileVertexCount);
                }

                // Unbind VAO and program.
                GL.BindVertexArray(0);
                GL.UseProgram(0);

                glControl.SwapBuffers();
            };

            // Load
            Application.Run(mainForm);
        }

        /// <summary>
        /// Decides which profile we are are rendering and sends the required parameters to the Draw###() functions.
        /// </summary>
        /// <param name="headerizer.NbLength">array1[10] = Line 11 in file</param>
        /// <param name="headerizer.NbProfileHeight">array1[11] = Line 12 in file</param>
        /// <param name="headerizer.NbFlangeWidth">array1[12] = Line 13 in file</param>
        /// <param name="headerizer.NbFlangeThickness">array1[13] = Line 14 in file</param>
        /// <param name="headerizer.NbWebThickness">array1[14] = Line 15 in file</param>
        /// <param name="headerizer.NbRadius">array1[15] = Line 16 in file</param>

        static (float[] vertices, int vertexCount) RenderProfile(string StcodeProfile, float NbLength, float NbWebThickness, float NbFlangeWidth, float NbProfileHeight, float NbFlangeThickness)
        {
            switch (StcodeProfile)
            {
                case "I":
                    // uncomment to debug the input dimensions from the imported file
                    //Debug.WriteLine("Drawing I-beam with:");
                    //Debug.WriteLine($" - Profile Height: {nbprofileHeight}");
                    //Debug.WriteLine($" - Flange Width: {nbflangeWidth}");
                    //Debug.WriteLine($" - Flange Thickness: {nbflangeThickness}");
                    //Debug.WriteLine($" - Web Thickness: {nbwebThickness}");
                    (float[] iBeamGeometry, int iBeamVertexCount) = DrawIbeam(NbLength, NbProfileHeight, NbFlangeWidth, NbFlangeThickness, NbWebThickness);
                    //Debug.WriteLine($"Rendering IBeam: Height={nbprofileHeight}, FlangeWidth={nbflangeWidth}, FlangeThickness={nbflangeThickness}, WebThickness={nbwebThickness}");
                    return (iBeamGeometry, iBeamVertexCount);
                case "L":
                    (float[] AngleGeometry, int AngleVertexCount) = DrawAngle(NbLength, NbProfileHeight, NbFlangeWidth, NbFlangeThickness);
                    return (AngleGeometry, AngleVertexCount);
                case "U":
                    (float[] UChannelGeometry, int UChannelVertexCount) = DrawUChannel(NbLength, NbProfileHeight, NbFlangeWidth, NbWebThickness);
                    return (UChannelGeometry, UChannelVertexCount);
                case "B":
                    (float[] PlateGeometry, int PlateVertexCount) = DrawPlate(NbLength, NbProfileHeight, NbWebThickness);
                    return (PlateGeometry, PlateVertexCount);
                case "RU":
                    (float[] RoundTubeGeometry, int RoundTubeVertexCount) = DrawRoundTube(NbLength, NbProfileHeight, NbFlangeThickness);
                    return (RoundTubeGeometry, RoundTubeVertexCount);
                case "RO":
                    (float[] RoundBarGeometry, int RoundBarVertexCount) = DrawRoundBar(NbLength, NbProfileHeight);
                    return (RoundBarGeometry, RoundBarVertexCount);
                case "M":
                    (float[] RectTubeGeometry, int RectTubeVertexCount) = DrawRectangularTube(NbLength, NbProfileHeight, NbFlangeWidth, NbWebThickness);
                    return (RectTubeGeometry, RectTubeVertexCount);
                //case "C":
                // DrawCBeam(webThickness, profileHeight, flangeWidth, flangeThickness);
                //break;
                case "T":
                    (float[] TBeamGeometry, int TBeamVertexCount) = DrawTBeam(NbLength, NbProfileHeight, NbFlangeWidth, NbFlangeThickness);
                    return (TBeamGeometry, TBeamVertexCount);
                default:
                    // Handle unknown or unsupported profiles
                    //RenderCube();
                    //(float[] iBeamGeometry, int iBeamVertexCount) = DrawIbeam(nbprofileHeight, nbflangeWidth, nbflangeThickness, nbwebThickness);
                    float[] junk2 = new float[5];
                    return (junk2, 0); //(iBeamGeometry, iBeamVertexCount);
            }
        }

        /// <summary>
        /// Functions to calculate the vertices and vertex count for each profile type.
        /// </summary>
        /// 

        static (float[] vertices, int vertexCount) DrawIbeam(float ProfileLength, float ProfileHeight, float FlangeWidth, float FlangeThickness, float WebThickness)
        {
            // Convert decimal values to float for OpenGL
            float height = ProfileHeight;
            float width = FlangeWidth;
            float thickness = FlangeThickness / 2;
            float webThick = WebThickness;
            float depth = ProfileLength; // Thickness of the I-beam in the Z direction

            // Compute offsets for easy positioning
            float halfWidth = width / 2;
            float halfHeight = height / 2;
            float halfWebThick = webThick / 2;
            float halfDepth = depth / 2;

            // uncomment to debug input parameters
            //Debug.WriteLine($" - Profile Height: {halfHeight}");
            //Debug.WriteLine($" - Flange Width: {halfWidth}");
            //Debug.WriteLine($" - Flange Thickness: {thickness}");
            //Debug.WriteLine($" - Web Thickness: {halfWebThick}");

            // Define vertices for I-Beam
            Vector3[] v = new Vector3[]
            {
                // Top flange front face
                new Vector3(-halfWidth, halfHeight, halfDepth), // 0
                new Vector3(halfWidth, halfHeight, halfDepth),  // 1
                new Vector3(halfWidth, halfHeight - thickness, halfDepth), // 2
                new Vector3(-halfWidth, halfHeight - thickness, halfDepth), // 3

                // Bottom flange front face
                new Vector3(-halfWidth, -halfHeight + thickness, halfDepth), // 4
                new Vector3(halfWidth, -halfHeight + thickness, halfDepth),  // 5
                new Vector3(halfWidth, -halfHeight, halfDepth),  // 6
                new Vector3(-halfWidth, -halfHeight, halfDepth), // 7

                // Web front face
                new Vector3(-halfWebThick, -halfHeight + thickness, halfDepth), // 8
                new Vector3(halfWebThick, -halfHeight + thickness, halfDepth), // 9
                new Vector3(halfWebThick, halfHeight - thickness, halfDepth), // 10
                new Vector3(-halfWebThick, halfHeight - thickness, halfDepth), // 11

                // Duplicate for back face (shifted in Z)
                new Vector3(-halfWidth, halfHeight, -halfDepth), // 12
                new Vector3(halfWidth, halfHeight, -halfDepth),  // 13
                new Vector3(halfWidth, halfHeight - thickness, -halfDepth), // 14
                new Vector3(-halfWidth, halfHeight - thickness, -halfDepth), // 15

                new Vector3(-halfWidth, -halfHeight + thickness, -halfDepth), // 16
                new Vector3(halfWidth, -halfHeight + thickness, -halfDepth),  // 17
                new Vector3(halfWidth, -halfHeight, -halfDepth),  // 18
                new Vector3(-halfWidth, -halfHeight, -halfDepth), // 19

                new Vector3(-halfWebThick, -halfHeight + thickness, -halfDepth), // 20
                new Vector3(halfWebThick, -halfHeight + thickness, -halfDepth), // 21
                new Vector3(halfWebThick, halfHeight - thickness, -halfDepth), // 22
                new Vector3(-halfWebThick, halfHeight - thickness, -halfDepth)  // 23
            };


            // Create a list of floats for our vertex data.
            List<float> verts = new List<float>();

            // Define colors as Vector3 (RGB)
            Vector3 red = new Vector3(1, 0, 0);
            Vector3 green = new Vector3(0, 1, 0);
            Vector3 blue = new Vector3(0, 0, 1);
            Vector3 orange = new Vector3(1, 0.65f, 0);
            Vector3 cyan = new Vector3(0, 1, 1);
            Vector3 magenta = new Vector3(1, 0, 1);
            Vector3 magenta2 = new Vector3(1, 0, 0.5f);
            Vector3 magenta3 = new Vector3(1, 0, 0.7f);
            Vector3 yellow = new Vector3(1, 1, 0);
            Vector3 yellow2 = new Vector3(1, 0.88f, 0);
            Vector3 yellow3 = new Vector3(1, 0.92f, 0);
            Vector3 purple = new Vector3(0.5f, 0, 0.5f);
            Vector3 purple2 = new Vector3(0.55f, 0, 0.5f);
            Vector3 purple3 = new Vector3(0.6f, 0, 0.5f);
            Vector3 white = new Vector3(1, 1, 1);


            // Add quads (each quad is specified by four vertices)
            AddQuad(verts, v[0], v[1], v[2], v[3], red);           // Top flange front
            AddQuad(verts, v[4], v[5], v[6], v[7], green);          // Bottom flange front
            AddQuad(verts, v[8], v[9], v[10], v[11], blue);          // Web front
            AddQuad(verts, v[12], v[13], v[14], v[15], orange);       // Top flange back
            AddQuad(verts, v[16], v[17], v[18], v[19], cyan);         // Bottom flange back
            AddQuad(verts, v[20], v[21], v[22], v[23], magenta3);      // Web back
            AddQuad(verts, v[8], v[11], v[23], v[20], magenta2);      // Web side R
            AddQuad(verts, v[9], v[10], v[22], v[21], magenta);      // Web side L

            AddQuad(verts, v[0], v[1], v[13], v[12], yellow);        // Top flange top
            AddQuad(verts, v[2], v[3], v[15], v[14], yellow2);         // Lower top flange side
            AddQuad(verts, v[0], v[3], v[15], v[12], yellow3);         // Top flange side R
            AddQuad(verts, v[1], v[2], v[14], v[13], yellow3);         // Top flange side L
            AddQuad(verts, v[4], v[5], v[17], v[16], purple);         // Bottom flange top
            AddQuad(verts, v[6], v[7], v[19], v[18], purple2);         // Bottom flange bottom
            AddQuad(verts, v[4], v[7], v[19], v[16], purple3);         // Bottom flange side
            AddQuad(verts, v[5], v[6], v[18], v[17], purple3);         // Bottom flange side
            AddQuad(verts, v[8], v[9], v[21], v[20], white);          // Web left side
            AddQuad(verts, v[10], v[11], v[23], v[22], white);         // Web right side

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawAngle(float ProfileLength, float ProfileHeight, float FlangeWidth, float FlangeThickness)
        {
            // Convert decimal values to float for OpenGL
            float height = ProfileHeight;
            float width = FlangeWidth;
            float thickness = FlangeThickness;
            float depth = 254.0f; // Thickness of the L-beam in the Z direction

            // Compute offsets for correct positioning
            float halfWidth = width / 2;
            float halfHeight = height / 2;
            float halfDepth = depth / 2;

            // Compute adjusted edges to position the L shape correctly
            float verticalFarX = halfWidth;                     // Far edge of vertical flange
            float verticalNearX = halfWidth - thickness;        // Near edge of vertical flange

            float horizontalFarY = halfHeight;                  // Far face of bottom flange
            float horizontalNearY = halfHeight - thickness;     // Near face of bottom flange

            // Define vertices for L-Beam (Correctly Positioned)
            Vector3[] v = new Vector3[]
            {
        // Vertical flange front face
                new Vector3(verticalNearX, halfHeight, halfDepth), // 0
                new Vector3(verticalFarX, halfHeight, halfDepth),  // 1
                new Vector3(verticalFarX, -halfHeight, halfDepth), // 2
                new Vector3(verticalNearX, -halfHeight, halfDepth),// 3

                // Horizontal flange front face
                new Vector3(-halfWidth, -horizontalNearY, halfDepth), // 4
                new Vector3(halfWidth, -horizontalNearY, halfDepth),  // 5
                new Vector3(halfWidth, -horizontalFarY, halfDepth),   // 6
                new Vector3(-halfWidth, -horizontalFarY, halfDepth),  // 7

                // Duplicate for back face (shifted in Z)
                new Vector3(verticalNearX, halfHeight, -halfDepth), // 8
                new Vector3(verticalFarX, halfHeight, -halfDepth),  // 9
                new Vector3(verticalFarX, -halfHeight, -halfDepth), // 10
                new Vector3(verticalNearX, -halfHeight, -halfDepth),// 11

                new Vector3(-halfWidth, -horizontalNearY, -halfDepth), // 12
                new Vector3(halfWidth, -horizontalNearY, -halfDepth),  // 13
                new Vector3(halfWidth, -horizontalFarY, -halfDepth),   // 14
                new Vector3(-halfWidth, -horizontalFarY, -halfDepth)   // 15
            };

            // Create a list of floats for our vertex data.
            List<float> verts = new List<float>();

            // Define colors as Vector3 (RGB)
            Vector3 red = new Vector3(1, 0, 0);
            Vector3 green = new Vector3(0, 1, 0);
            Vector3 blue = new Vector3(0, 0, 1);
            Vector3 orange = new Vector3(1, 0.65f, 0);
            Vector3 cyan = new Vector3(0, 1, 1);
            Vector3 magenta = new Vector3(1, 0, 1);
            Vector3 magenta2 = new Vector3(1, 0, 0.5f);
            Vector3 magenta3 = new Vector3(1, 0, 0.7f);
            Vector3 yellow = new Vector3(1, 1, 0);
            Vector3 yellow2 = new Vector3(1, 0.88f, 0);
            Vector3 yellow3 = new Vector3(1, 0.92f, 0);
            Vector3 purple = new Vector3(0.5f, 0, 0.5f);
            Vector3 purple2 = new Vector3(0.55f, 0, 0.5f);
            Vector3 purple3 = new Vector3(0.6f, 0, 0.5f);
            Vector3 white = new Vector3(1, 1, 1);

            // Add quads (each quad is specified by four vertices)
            AddQuad(verts, v[0], v[1], v[2], v[3], red);           // Vertical flange back
            AddQuad(verts, v[4], v[5], v[6], v[7], green);          // Horizontal flange back
            AddQuad(verts, v[8], v[9], v[10], v[11], blue);          // Vertical flange front
            AddQuad(verts, v[12], v[13], v[14], v[15], orange);      // Horizontal flange front
            AddQuad(verts, v[0], v[1], v[9], v[8], cyan);           // Vertical side (left)
            AddQuad(verts, v[2], v[3], v[11], v[10], magenta);      // Vertical side (right)
            AddQuad(verts, v[4], v[5], v[13], v[12], yellow);       // Horizontal side (top)
            AddQuad(verts, v[6], v[7], v[15], v[14], purple);       // Horizontal side (bottom)
            AddQuad(verts, v[0], v[3], v[11], v[8], yellow2);        // Inner vertical connection
            AddQuad(verts, v[1], v[2], v[10], v[9], purple3);        // Inner horizontal connection
            AddQuad(verts, v[12], v[15], v[7], v[4], yellow3);        // Inner horizontal connection

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawUChannel(float ProfileLength, float ProfileHeight, float FlangeWidth, float FlangeThickness)
        {
            // Convert decimal values to float for OpenGL
            float height = ProfileHeight;
            float width = FlangeWidth;
            float thickness = FlangeThickness;
            float depth = ProfileLength; // Thickness of the U-channel in the Z direction

            // Compute offsets for easy positioning
            float halfWidth = width / 2;
            float halfHeight = height / 2;
            float halfDepth = depth / 2;
            float halfThickness = thickness / 2;

            // Define vertices for U-Channel
            Vector3[] v = new Vector3[]
            {
        // Front face vertices
        // Left flange
        new Vector3(-halfWidth, halfHeight, halfDepth),             // 0
        new Vector3(-halfWidth + thickness, halfHeight, halfDepth), // 1
        new Vector3(-halfWidth + thickness, -halfHeight, halfDepth),// 2
        new Vector3(-halfWidth, -halfHeight, halfDepth),            // 3

        // Right flange
        new Vector3(halfWidth - thickness, halfHeight, halfDepth),  // 4
        new Vector3(halfWidth, halfHeight, halfDepth),              // 5
        new Vector3(halfWidth, -halfHeight, halfDepth),             // 6
        new Vector3(halfWidth - thickness, -halfHeight, halfDepth), // 7

        // Web (bottom)
        new Vector3(-halfWidth + thickness, -halfHeight + thickness, halfDepth), // 8
        new Vector3(halfWidth - thickness, -halfHeight + thickness, halfDepth),  // 9
        new Vector3(halfWidth - thickness, -halfHeight, halfDepth),             // 10
        new Vector3(-halfWidth + thickness, -halfHeight, halfDepth),            // 11

        // Back face vertices (same pattern, different Z)
        // Left flange
        new Vector3(-halfWidth, halfHeight, -halfDepth),             // 12
        new Vector3(-halfWidth + thickness, halfHeight, -halfDepth), // 13
        new Vector3(-halfWidth + thickness, -halfHeight, -halfDepth),// 14
        new Vector3(-halfWidth, -halfHeight, -halfDepth),            // 15

        // Right flange
        new Vector3(halfWidth - thickness, halfHeight, -halfDepth),  // 16
        new Vector3(halfWidth, halfHeight, -halfDepth),              // 17
        new Vector3(halfWidth, -halfHeight, -halfDepth),             // 18
        new Vector3(halfWidth - thickness, -halfHeight, -halfDepth), // 19

        // Web (bottom)
        new Vector3(-halfWidth + thickness, -halfHeight + thickness, -halfDepth), // 20
        new Vector3(halfWidth - thickness, -halfHeight + thickness, -halfDepth),  // 21
        new Vector3(halfWidth - thickness, -halfHeight, -halfDepth),             // 22
        new Vector3(-halfWidth + thickness, -halfHeight, -halfDepth)             // 23
            };

            // Create a list of floats for our vertex data
            List<float> verts = new List<float>();

            // Define colors as Vector3 (RGB)
            Vector3 red = new Vector3(1, 0, 0);         // Front faces
            Vector3 green = new Vector3(0, 1, 0);         // Back faces
            Vector3 blue = new Vector3(0, 0, 1);         // Top faces
            Vector3 yellow = new Vector3(1, 1, 0);         // Inner faces
            Vector3 orange = new Vector3(1, 0.65f, 0);     // Outer faces
            Vector3 purple = new Vector3(0.5f, 0, 0.5f);   // Bottom faces

                                                           // Add quads for all faces
                                                           // Front faces
            AddQuad(verts, v[0], v[1], v[2], v[3], red);     // Left flange front
            AddQuad(verts, v[4], v[5], v[6], v[7], red);     // Right flange front
            AddQuad(verts, v[8], v[9], v[10], v[11], red);   // Web front

            // Back faces
            AddQuad(verts, v[12], v[13], v[14], v[15], green); // Left flange back
            AddQuad(verts, v[16], v[17], v[18], v[19], green); // Right flange back
            AddQuad(verts, v[20], v[21], v[22], v[23], green); // Web back

            // Top faces
            AddQuad(verts, v[0], v[1], v[13], v[12], blue);   // Left flange top
            AddQuad(verts, v[4], v[5], v[17], v[16], blue);   // Right flange top

            // Inner faces
            AddQuad(verts, v[2], v[7], v[19], v[14], yellow); // Bottom inner face

            // *** Newly added: inner vertical flange walls ***
            AddQuad(verts, v[1], v[2], v[14], v[13], yellow); // Left flange inner face
            AddQuad(verts, v[4], v[7], v[19], v[16], yellow); // Right flange inner face

            // Outer faces
            AddQuad(verts, v[0], v[3], v[15], v[12], orange); // Left flange outer
            AddQuad(verts, v[5], v[6], v[18], v[17], orange); // Right flange outer

            // Bottom faces
            AddQuad(verts, v[3], v[2], v[14], v[15], purple); // Left flange bottom
            AddQuad(verts, v[7], v[6], v[18], v[19], purple); // Right flange bottom
            AddQuad(verts, v[8], v[9], v[21], v[20], purple); // Web bottom

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawPlate(float ProfileLength, float PlateHeight, float PlateThickness)
        {
            // Convert decimal values to float for OpenGL
            float height = PlateHeight;
            float thickness = PlateThickness;
            float depth = 254.0f; // Depth of the plate steel in the Z direction

            // Compute offsets for correct positioning
            float halfHeight = height / 2;
            float halfThickness = thickness / 2;
            float halfDepth = depth / 2;

            // Define vertices for Plate Steel
            Vector3[] v = new Vector3[]
            {
        // Front face
                new Vector3(-halfThickness, halfHeight, halfDepth), // 0
                new Vector3(halfThickness, halfHeight, halfDepth),  // 1
                new Vector3(halfThickness, -halfHeight, halfDepth), // 2
                new Vector3(-halfThickness, -halfHeight, halfDepth),// 3

                // Back face
                new Vector3(-halfThickness, halfHeight, -halfDepth), // 4
                new Vector3(halfThickness, halfHeight, -halfDepth),  // 5
                new Vector3(halfThickness, -halfHeight, -halfDepth), // 6
                new Vector3(-halfThickness, -halfHeight, -halfDepth),// 7

                // Top face
                new Vector3(-halfThickness, halfHeight, halfDepth), // 8
                new Vector3(halfThickness, halfHeight, halfDepth),  // 9
                new Vector3(halfThickness, halfHeight, -halfDepth), // 10
                new Vector3(-halfThickness, halfHeight, -halfDepth),// 11

                // Bottom face
                new Vector3(-halfThickness, -halfHeight, halfDepth), // 12
                new Vector3(halfThickness, -halfHeight, halfDepth),  // 13
                new Vector3(halfThickness, -halfHeight, -halfDepth), // 14
                new Vector3(-halfThickness, -halfHeight, -halfDepth),// 15

                // Left face
                new Vector3(-halfThickness, halfHeight, halfDepth), // 16
                new Vector3(-halfThickness, halfHeight, -halfDepth), // 17
                new Vector3(-halfThickness, -halfHeight, -halfDepth), // 18
                new Vector3(-halfThickness, -halfHeight, halfDepth), // 19

                // Right face
                new Vector3(halfThickness, halfHeight, halfDepth), // 20
                new Vector3(halfThickness, halfHeight, -halfDepth), // 21
                new Vector3(halfThickness, -halfHeight, -halfDepth), // 22
                new Vector3(halfThickness, -halfHeight, halfDepth) // 23
            };

            // Create a list of floats for our vertex data.
            List<float> verts = new List<float>();

            // Define colors as Vector3 (RGB)
            Vector3 red = new Vector3(1, 0, 0);
            Vector3 green = new Vector3(0, 1, 0);
            Vector3 blue = new Vector3(0, 0, 1);
            Vector3 orange = new Vector3(1, 0.65f, 0);
            Vector3 cyan = new Vector3(0, 1, 1);
            Vector3 magenta = new Vector3(1, 0, 1);
            Vector3 yellow = new Vector3(1, 1, 0);
            Vector3 purple = new Vector3(0.5f, 0, 0.5f);
            Vector3 white = new Vector3(1, 1, 1);

            // Add quads (each quad is specified by four vertices)
            AddQuad(verts, v[0], v[1], v[2], v[3], red);       // Front face
            AddQuad(verts, v[4], v[5], v[6], v[7], green);     // Back face
            AddQuad(verts, v[8], v[9], v[10], v[11], blue);    // Top face
            AddQuad(verts, v[12], v[13], v[14], v[15], orange); // Bottom face
            AddQuad(verts, v[16], v[17], v[18], v[19], cyan);  // Left face
            AddQuad(verts, v[20], v[21], v[22], v[23], magenta); // Right face

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawRoundTube(float ProfileLength, float ProfileHeight, float FlangeThickness)
        {
            const int segments = 36; // Number of segments for smoothness
            float outerRadius = ProfileHeight / 2; // Outer radius from the diameter
            float innerRadius = outerRadius - FlangeThickness; // Inner radius for the hollow part
            float halfLength = ProfileLength / 2;

            List<float> verts = new List<float>();

            // Define colors for different faces
            Vector3 outerColor = new Vector3(0.5f, 0.5f, 0.5f);  // Medium gray
            Vector3 innerColor = new Vector3(0.3f, 0.3f, 0.3f);  // Dark gray
            Vector3 capColor = new Vector3(0.7f, 0.7f, 0.7f);    // Light gray

            // Generate outer and inner circle vertices
            Vector3[] outerFront = new Vector3[segments];
            Vector3[] outerBack = new Vector3[segments];
            Vector3[] innerFront = new Vector3[segments];
            Vector3[] innerBack = new Vector3[segments];

            for (int i = 0; i < segments; i++)
            {
                float theta = (float)(i * 2 * Math.PI / segments);
                float cosTheta = (float)Math.Cos(theta);
                float sinTheta = (float)Math.Sin(theta);

                // Outer circle
                outerFront[i] = new Vector3(outerRadius * cosTheta, outerRadius * sinTheta, halfLength);
                outerBack[i] = new Vector3(outerRadius * cosTheta, outerRadius * sinTheta, -halfLength);

                // Inner circle
                innerFront[i] = new Vector3(innerRadius * cosTheta, innerRadius * sinTheta, halfLength);
                innerBack[i] = new Vector3(innerRadius * cosTheta, innerRadius * sinTheta, -halfLength);
            }

            // Add quads for the cylindrical side surface (outer)
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;

                // Outer surface
                AddQuad(verts,
                    outerFront[i], outerFront[next],
                    outerBack[next], outerBack[i],
                    outerColor);

                // Inner surface
                AddQuad(verts,
                    innerBack[i], innerBack[next],
                    innerFront[next], innerFront[i],
                    innerColor);

                // Side walls
                AddQuad(verts,
                    outerFront[i], innerFront[i],
                    innerFront[next], outerFront[next],
                    capColor); // Front cap wall

                AddQuad(verts,
                    innerBack[i], outerBack[i],
                    outerBack[next], innerBack[next],
                    capColor); // Back cap wall
            }

            // Front cap
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                AddQuad(verts,
                    outerFront[i], outerFront[next],
                    innerFront[next], innerFront[i],
                    capColor);
            }

            // Back cap
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                AddQuad(verts,
                    innerBack[i], innerBack[next],
                    outerBack[next], outerBack[i],
                    capColor);
            }

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawRoundBar(float ProfileLength, float ProfileHeight)
        {
            const int segments = 36; // More segments for a smoother circle
            float radius = ProfileHeight / 2;
            float halfLength = ProfileLength / 2;

            List<float> verts = new List<float>();

            Vector3 darkGray = new Vector3(0.3f, 0.3f, 0.3f);    // Dark gray
            Vector3 mediumGray = new Vector3(0.5f, 0.5f, 0.5f);  // Medium gray
            Vector3 lightGray = new Vector3(0.7f, 0.7f, 0.7f);   // Light gray


            Vector3[] frontCircle = new Vector3[segments];
            Vector3[] backCircle = new Vector3[segments];

            // Generate circle vertices
            for (int i = 0; i < segments; i++)
            {
                float theta = (float)(i * 2 * Math.PI / segments);
                float x = radius * (float)Math.Cos(theta);
                float y = radius * (float)Math.Sin(theta);

                frontCircle[i] = new Vector3(x, y, halfLength);
                backCircle[i] = new Vector3(x, y, -halfLength);
            }

            // Add quads for the cylindrical side surface
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments; // Wrap around at the last segment

                AddQuad(verts,
                    frontCircle[i], frontCircle[next],
                    backCircle[next], backCircle[i],
                    mediumGray);
            }

            // Add end caps using triangle fans
            Vector3 centerFront = new Vector3(0, 0, halfLength);
            Vector3 centerBack = new Vector3(0, 0, -halfLength);

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;

                // Front face
                AddQuad(verts,
                    centerFront, frontCircle[i],
                    frontCircle[next], centerFront,
                    darkGray);

                // Back face
                AddQuad(verts,
                    centerBack, backCircle[next],
                    backCircle[i], centerBack,
                    darkGray);
            }

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawRectangularTube(float ProfileLength, float ProfileHeight, float FlangeWidth, float WallThickness)
        {
            // half‑dimensions
            float halfLen = ProfileLength * 0.5f;     // Z extents
            float halfH = ProfileHeight * 0.5f;     // Y extents
            float halfW = FlangeWidth * 0.5f;     // X extents
            float t = WallThickness;            // wall thickness

            // inner half‑dims
            float iH = halfH - t;
            float iW = halfW - t;

            // Outer corners (front 0–3, back 4–7), CCW
            Vector3[] o = new Vector3[8] {
        new Vector3(-halfW,  halfH,  halfLen),  // 0
        new Vector3( halfW,  halfH,  halfLen),  // 1
        new Vector3( halfW, -halfH,  halfLen),  // 2
        new Vector3(-halfW, -halfH,  halfLen),  // 3
        new Vector3(-halfW,  halfH, -halfLen),  // 4
        new Vector3( halfW,  halfH, -halfLen),  // 5
        new Vector3( halfW, -halfH, -halfLen),  // 6
        new Vector3(-halfW, -halfH, -halfLen)   // 7
    };

            // Inner corners (front 0–3, back 4–7)
            Vector3[] i = new Vector3[8] {
        new Vector3(-iW,  iH,  halfLen),  // 0
        new Vector3( iW,  iH,  halfLen),  // 1
        new Vector3( iW, -iH,  halfLen),  // 2
        new Vector3(-iW, -iH,  halfLen),  // 3
        new Vector3(-iW,  iH, -halfLen),  // 4
        new Vector3( iW,  iH, -halfLen),  // 5
        new Vector3( iW, -iH, -halfLen),  // 6
        new Vector3(-iW, -iH, -halfLen)   // 7
    };

            // Colors (reuse your U‑Channel palette)
            Vector3 red = new Vector3(1, 0, 0);
            Vector3 green = new Vector3(0, 1, 0);
            Vector3 blue = new Vector3(0, 0, 1);
            Vector3 orange = new Vector3(1, 0.65f, 0);
            Vector3 yellow = new Vector3(1, 1, 0);
            Vector3 purple = new Vector3(0.5f, 0, 0.5f);
            Vector3 white = new Vector3(1, 1, 1);

            var verts = new List<float>();

            // 1) Long faces of the tube
            AddQuad(verts, o[0], o[4], o[7], o[3], blue);    // left
            AddQuad(verts, o[1], o[5], o[6], o[2], orange);  // right
            AddQuad(verts, o[0], o[1], o[5], o[4], yellow);  // top
            AddQuad(verts, o[3], o[2], o[6], o[7], purple);  // bottom

            // 2) Front “ring” (four quads) instead of a solid face
            AddQuad(verts, o[0], o[1], i[1], i[0], red);  // front‑top
            AddQuad(verts, o[1], o[2], i[2], i[1], orange);  // front‑right
            AddQuad(verts, o[2], o[3], i[3], i[2], yellow);  // front‑bottom
            AddQuad(verts, o[3], o[0], i[0], i[3], blue);  // front‑left

            // 3) Back “ring” (four quads)
            AddQuad(verts, o[4], o[5], i[5], i[4], green);  // back‑top
            AddQuad(verts, o[5], o[6], i[6], i[5], red);  // back‑right
            AddQuad(verts, o[6], o[7], i[7], i[6], purple);  // back‑bottom
            AddQuad(verts, o[7], o[4], i[4], i[7], blue);  // back‑left

            // 4) Inner side walls to show the hollow interior
            AddQuad(verts, i[3], i[7], i[4], i[0], red);  // inner left
            AddQuad(verts, i[2], i[6], i[5], i[1], purple);  // inner right
            AddQuad(verts, i[0], i[1], i[5], i[4], orange);  // inner top
            AddQuad(verts, i[3], i[2], i[6], i[7], yellow);  // inner bottom

            return (verts.ToArray(), verts.Count / 6);
        }

        static (float[] vertices, int vertexCount) DrawCBeam(double length, double height, double width, double thickness)
        {
            // Sample logic for C-Beam
            // Draw C-shaped beam
            float[] junk2 = new float[5];
            return (junk2, 0);
        }

        static (float[] vertices, int vertexCount) DrawTBeam(double length, double height, double width, double thickness)
        {
            // Convert parameters to float for OpenGL
            float depth = (float)length;       // Depth of the T-beam in Z direction
            float beamHeight = (float)height;  // Total height of T-beam
            float flangeWidth = (float)width;  // Width of top flange
            float flangeThickness = (float)thickness; // Thickness of flange and web

            // Compute half dimensions for easier positioning
            float halfDepth = depth / 2;
            float halfHeight = beamHeight / 2;
            float halfWidth = flangeWidth / 2;
            float halfThickness = flangeThickness / 2;

            // Compute positions for the T shape
            float webBottom = -halfHeight;          // Bottom of the web
            float webTop = halfHeight - flangeThickness; // Top of the web, below the flange

            // Define vertices for T-Beam
            Vector3[] v = new Vector3[]
            {
                // Top flange front face
                new Vector3(-halfWidth, halfHeight, halfDepth),         // 0
                new Vector3(halfWidth, halfHeight, halfDepth),          // 1
                new Vector3(halfWidth, halfHeight - flangeThickness, halfDepth),  // 2
                new Vector3(-halfWidth, halfHeight - flangeThickness, halfDepth), // 3

                // Web front face
                new Vector3(-halfThickness, halfHeight - flangeThickness, halfDepth),  // 4
                new Vector3(halfThickness, halfHeight - flangeThickness, halfDepth),   // 5
                new Vector3(halfThickness, webBottom, halfDepth),                      // 6
                new Vector3(-halfThickness, webBottom, halfDepth),                     // 7

                // Duplicate for back face (shifted in Z)
                // Top flange back face
                new Vector3(-halfWidth, halfHeight, -halfDepth),         // 8
                new Vector3(halfWidth, halfHeight, -halfDepth),          // 9
                new Vector3(halfWidth, halfHeight - flangeThickness, -halfDepth),  // 10
                new Vector3(-halfWidth, halfHeight - flangeThickness, -halfDepth), // 11

                // Web back face
                new Vector3(-halfThickness, halfHeight - flangeThickness, -halfDepth),  // 12
                new Vector3(halfThickness, halfHeight - flangeThickness, -halfDepth),   // 13
                new Vector3(halfThickness, webBottom, -halfDepth),                      // 14
                new Vector3(-halfThickness, webBottom, -halfDepth)                      // 15
            };

            // Create a list of floats for our vertex data
            List<float> verts = new List<float>();

            // Define colors as Vector3 (RGB)
            Vector3 red = new Vector3(1, 0, 0);        // Top flange front
            Vector3 green = new Vector3(0, 1, 0);      // Web front
            Vector3 blue = new Vector3(0, 0, 1);       // Top flange top
            Vector3 orange = new Vector3(1, 0.65f, 0); // Top flange back
            Vector3 cyan = new Vector3(0, 1, 1);       // Web back
            Vector3 magenta = new Vector3(1, 0, 1);    // Web sides
            Vector3 yellow = new Vector3(1, 1, 0);     // Flange sides
            Vector3 purple = new Vector3(0.5f, 0, 0.5f); // Web bottom
            Vector3 grey = new Vector3(0.8f, 0.8f, 0.8f);      // Flange-web connection

            // Add quads (each quad is specified by four vertices)
            // Front and back faces
            AddQuad(verts, v[0], v[1], v[2], v[3], red);        // Top flange front
            AddQuad(verts, v[4], v[5], v[6], v[7], green);      // Web front
            AddQuad(verts, v[8], v[9], v[10], v[11], orange);   // Top flange back
            AddQuad(verts, v[12], v[13], v[14], v[15], cyan);   // Web back

            // Top and bottom faces
            AddQuad(verts, v[0], v[1], v[9], v[8], blue);       // Top flange top (top surface)
            AddQuad(verts, v[6], v[7], v[15], v[14], purple);   // Web bottom

            // Side faces
            AddQuad(verts, v[0], v[3], v[11], v[8], yellow);    // Top flange left side
            AddQuad(verts, v[1], v[2], v[10], v[9], yellow);    // Top flange right side
            AddQuad(verts, v[4], v[7], v[15], v[12], magenta);  // Web left side
            AddQuad(verts, v[5], v[6], v[14], v[13], magenta);  // Web right side

            // Underside of flange and connection to web
            AddQuad(verts, v[3], v[2], v[10], v[11], grey);    // Underside of flange
            AddQuad(verts, v[3], v[4], v[12], v[11], grey);    // Flange-web connection left
            AddQuad(verts, v[2], v[5], v[13], v[10], grey);    // Flange-web connection right

            return (verts.ToArray(), verts.Count / 6);
        }

        /// <summary>
        /// Assist functions for calculating and creating quads.
        /// </summary>
        ///

        static void DrawQuad(Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4)
        {
            GL.Vertex3(v1);
            GL.Vertex3(v2);
            GL.Vertex3(v3);
            GL.Vertex3(v4);
        }

        static void AddQuad(List<float> verts, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4, Vector3 color)
        {
            // Triangle 1: v1, v2, v3
            verts.AddRange(new float[] { v1.X, v1.Y, v1.Z, color.X, color.Y, color.Z });
            verts.AddRange(new float[] { v2.X, v2.Y, v2.Z, color.X, color.Y, color.Z });
            verts.AddRange(new float[] { v3.X, v3.Y, v3.Z, color.X, color.Y, color.Z });
            // Triangle 2: v1, v3, v4
            verts.AddRange(new float[] { v1.X, v1.Y, v1.Z, color.X, color.Y, color.Z });
            verts.AddRange(new float[] { v3.X, v3.Y, v3.Z, color.X, color.Y, color.Z });
            verts.AddRange(new float[] { v4.X, v4.Y, v4.Z, color.X, color.Y, color.Z });
        }

        public class TextParser
        {
            public List<string> ParseFile(string filePath)
            {
                var lines = new List<string>();
                using (var reader = new StreamReader(filePath))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        lines.Add(line);
                    }
                }
                return lines;
            }

            public void Arrayer(string filePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices)
            {
                var lines = ParseFile(filePath);
                List<string> list1 = new List<string>();
                Dictionary<string, int> codeCounts = new Dictionary<string, int>();
                matrices = new Dictionary<string, List<List<NumericAnnotation>>>();
                List<List<NumericAnnotation>> currentMatrix = null;
                string currentCode = null;

                int lineCounter = 0;
                foreach (var line in lines)
                {
                    if (lineCounter < 26)  // First 26 lines go to array1
                    {
                        list1.Add(line);
                        lineCounter++;
                    }
                    else if (!string.IsNullOrWhiteSpace(line))  // Process lines for matrices
                    {
                        Match codeMatch = Regex.Match(line, @"^\s*([A-Z]{2})\s*$");
                        if (codeMatch.Success)  // Start new matrix block
                        {
                            if (currentMatrix != null && currentMatrix.Count > 0 && currentCode != null)
                            {
                                string matrixName = $"{currentCode}{codeCounts[currentCode]:D2}";
                                matrices[matrixName] = currentMatrix;
                            }

                            currentCode = codeMatch.Groups[1].Value;
                            if (!codeCounts.ContainsKey(currentCode))
                            {
                                codeCounts[currentCode] = 0;
                            }
                            else
                            {
                                codeCounts[currentCode]++;
                            }

                            currentMatrix = new List<List<NumericAnnotation>>();
                        }
                        else if (currentMatrix != null)  // Add numbers to the current matrix
                        {
                            var numbers = Regex.Split(line.Trim(), @"\s+")
                                               .Select(NumericAnnotation.Parse)
                                               .Where(x => x != null)
                                               .ToList();
                            currentMatrix.Add(numbers);
                        }
                    }
                }

                // Add the last matrix if not already added
                if (currentMatrix != null && currentMatrix.Count > 0 && currentCode != null)
                {
                    string matrixName = $"{currentCode}{codeCounts[currentCode]:D2}";
                    matrices[matrixName] = currentMatrix;
                }

                array1 = list1.ToArray();

                // DEBUG FEATURE: Write matrix data to file
                // Comment out the block below when not needed
                try
                {
                    string debugFilePath = Path.Combine(Path.GetDirectoryName(filePath),
                        Path.GetFileNameWithoutExtension(filePath) + "_matrix_debug.txt");

                    using (StreamWriter writer = new StreamWriter(debugFilePath))
                    {
                        writer.WriteLine($"Debug file for: {Path.GetFileName(filePath)}");
                        writer.WriteLine($"Created: {DateTime.Now}");
                        writer.WriteLine("-------------------------------------");

                        // Write header data
                        writer.WriteLine("\nHEADER DATA:");
                        for (int i = 0; i < array1.Length; i++)
                        {
                            writer.WriteLine($"[{i}] {array1[i]}");
                        }

                        // Write matrix data
                        writer.WriteLine("\nMATRIX DATA:");
                        foreach (var entry in matrices)
                        {
                            writer.WriteLine($"\nMatrix: {entry.Key}");
                            writer.WriteLine("-------------------------------------");

                            for (int rowIndex = 0; rowIndex < entry.Value.Count; rowIndex++)
                            {
                                var row = entry.Value[rowIndex];
                                writer.Write($"Row {rowIndex}: ");
                                for (int colIndex = 0; colIndex < row.Count; colIndex++)
                                {
                                    writer.Write($"{row[colIndex].Value}{row[colIndex].Annotation} ");
                                }
                                writer.WriteLine();
                            }
                        }
                    }

                    Debug.WriteLine($"Matrix debug file written to: {debugFilePath}");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Error writing debug file: {ex.Message}");
                }
                // END DEBUG FEATURE
            }

        }

        public class NumericAnnotation
        {
            public decimal Value { get; set; }
            public string Annotation { get; set; }

            public NumericAnnotation(decimal value, string annotation)
            {
                Value = value;
                Annotation = annotation;
            }

            public override string ToString()
            {
                return $"{Value}{Annotation}";
            }

            public static NumericAnnotation Parse(string input)
            {
                try
                {
                    var match = Regex.Match(input, @"(-?\d+\.?\d*)(\D*)");
                    if (!match.Success)
                    {
                        throw new FormatException("The input string is not in a correct format.");
                    }

                    decimal value = decimal.Parse(match.Groups[1].Value);
                    string annotation = match.Groups[2].Value.Trim(); // Trim any unnecessary white space

                    return new NumericAnnotation(value, annotation);
                }
                catch (Exception ex)
                {
                    // You can log the exception or handle it according to your error policy
                    System.Diagnostics.Debug.WriteLine($"Failed to parse '{input}': {ex.Message}");
                    return null; // or rethrow the exception if you cannot recover
                }
            }

        }

        public class DataDisplayForm : Form
        {
            private RichTextBox richTextBox;

            public DataDisplayForm()
            {
                SetupForm();
            }

            private void SetupForm()
            {
                this.Text = "Data Viewer";
                this.ClientSize = new System.Drawing.Size(600, 400);
                this.StartPosition = FormStartPosition.CenterParent;

                richTextBox = new RichTextBox
                {
                    Dock = DockStyle.Fill,
                    //Font = new System.Drawing.Font("Consolas", 9.75F),
                    ReadOnly = true
                };
                this.Controls.Add(richTextBox);
            }

            public void DisplayData(string[] array1, Dictionary<string, List<List<NumericAnnotation>>> matrices)
            {
                StringBuilder dataBuilder = new StringBuilder();
                dataBuilder.AppendLine("Array1:");
                foreach (var line in array1)
                {
                    dataBuilder.AppendLine(line);
                }

                dataBuilder.AppendLine("\nMatrices:");
                foreach (var entry in matrices)
                {
                    dataBuilder.AppendLine($"{entry.Key}:");  // Use the key which is the matrix name
                    foreach (var row in entry.Value)
                    {
                        dataBuilder.AppendLine(string.Join(", ", row.Select(x => x.ToString())));
                    }
                    dataBuilder.AppendLine();
                }

                richTextBox.Text = dataBuilder.ToString();
            }


        }

        public class Headerizer
        {
            public string StStartFile { get; set; }
            public string StCommentLine { get; set; }
            public string StOrderIdentification { get; set; }
            public string StDrawingIdentification { get; set; }
            public string StPhaseIdentification { get; set; }
            public string StPieceIdentification { get; set; }
            public string StSteelQuality { get; set; }

            public string StQuantityOfPieces { get; set; }
            public float NbQuantityOfPieces { get; set; }

            public string StProfile { get; set; }

            public string StCodeProfile { get; set; }

            public string StLength { get; set; }
            public float NbLength { get; set; }

            public string StProfileHeight { get; set; }
            public float NbProfileHeight { get; set; }

            public string StFlangeWidth { get; set; }
            public float NbFlangeWidth { get; set; }

            public string StFlangeThickness { get; set; }
            public float NbFlangeThickness { get; set; }

            public string StWebThickness { get; set; }
            public float NbWebThickness { get; set; }

            public string StRadius { get; set; }
            public float NbRadius { get; set; }

            public string StWeightByMeter { get; set; }
            public float NbWeightByMeter { get; set; }

            public string StPaintingSurfaceByMeter { get; set; }
            public float NbPaintingSurfaceByMeter { get; set; }

            public string StWebStartCut { get; set; }
            public float NbWebStartCut { get; set; }

            public string StWebEndCut { get; set; }
            public float NbWebEndCut { get; set; }

            public string StFlangeStartCut { get; set; }
            public float NbFlangeStartCut { get; set; }

            public string StFlangeEndCut { get; set; }
            public float NbFlangeEndCut { get; set; }

            public string StTextInfoOnPiece1 { get; set; }
            public string StTextInfoOnPiece2 { get; set; }
            public string StTextInfoOnPiece3 { get; set; }
            public string StTextInfoOnPiece4 { get; set; }

            public void LoadHeader(string[] array1)
            {
                if (array1.Length < 26)
                    throw new ArgumentException("Header array does not contain enough lines.");

                // Debug array contents
                // Uncomment to debug the input array
                //for (int i = 0; i < array1.Length; i++)
                //{
                //    Debug.WriteLine($"array1[{i}] = '{array1[i]}'");
                //}

                // Direct String Assignments (Trimmed)
                // upper header
                StStartFile = array1[0].Trim();
                StCommentLine = array1[1]; // no trim on comment
                StOrderIdentification = array1[2].Trim();
                StDrawingIdentification = array1[3].Trim();
                StPhaseIdentification = array1[4].Trim();
                StPieceIdentification = array1[5].Trim();
                StSteelQuality = array1[6].Trim();
                StQuantityOfPieces = array1[7].Trim();
                StProfile = array1[8].Trim();
                StCodeProfile = array1[9].Trim();
                // dimensions
                StLength = array1[10].Trim();
                StProfileHeight = array1[11].Trim();
                StFlangeWidth = array1[12].Trim();
                StFlangeThickness = array1[13].Trim();
                StWebThickness = array1[14].Trim();
                StRadius = array1[15].Trim();
                // properties
                StWeightByMeter = array1[16].Trim();
                StPaintingSurfaceByMeter = array1[17].Trim();
                StWebStartCut = array1[18].Trim();
                StWebEndCut = array1[19].Trim();
                StFlangeStartCut = array1[20].Trim();
                StFlangeEndCut = array1[21].Trim();
                // misc info
                StTextInfoOnPiece1 = array1[22];
                StTextInfoOnPiece2 = array1[23];
                StTextInfoOnPiece3 = array1[24];
                StTextInfoOnPiece4 = array1[25];

                // Parse and Assign Floats
                NbQuantityOfPieces = ParseFloat(array1[7], "NbQuantityOfPieces");
                // dimensions
                NbLength = ParseFloat(array1[10], "NbLength");
                NbProfileHeight = ParseFloat(array1[11], "NbProfileHeight");
                NbFlangeWidth = ParseFloat(array1[12], "NbFlangeWidth");
                NbFlangeThickness = ParseFloat(array1[13], "NbFlangeThickness");
                NbWebThickness = ParseFloat(array1[14], "NbWebThickness");
                NbRadius = ParseFloat(array1[15], "NbRadius");
                // properties
                NbWeightByMeter = ParseFloat(array1[16], "NbWeightByMeter");
                NbPaintingSurfaceByMeter = ParseFloat(array1[17], "NbPaintingSurfaceByMeter");
                NbWebStartCut = ParseFloat(array1[18], "NbWebStartCut");
                NbWebEndCut = ParseFloat(array1[19], "NbWebEndCut");
                NbFlangeStartCut = ParseFloat(array1[20], "NbFlangeStartCut");
                NbFlangeEndCut = ParseFloat(array1[21], "NbFlangeEndCut");
            }

            private float ParseFloat(string input, string variableName)
            {
                if (float.TryParse(input.Trim(), out float result))
                {
                    Debug.WriteLine($"Parsed {variableName}: {result}");
                    return result;
                }
                else
                {
                    Debug.WriteLine($"Failed to parse {variableName}, setting to 0.0f. Input was: '{input}'");
                    return 0.0f;
                }
            }

        }
    }
}