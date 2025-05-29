using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using IniParser;
using IniParser.Model;
using System.Diagnostics;

namespace DSTVER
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
            tabList.Items.Add("Appearance");
            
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
            var globalFont = new Font("Segoe UI", SettingsManager.LoadSettings(iniFilePath).FontSize);

            // apply it to *this* form and all its children & menus:
            this.Font = globalFont;
            FontManager.ApplyGlobalFont(this, globalFont);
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
            else if (tabList.SelectedItem.ToString() == "Appearance")
            {
                LoadAppearanceTab();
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
        private void LoadAppearanceTab()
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
                AutoSize = true
            };
            contentPanel.Controls.Add(colorLabel);

            colorDropdown = new ComboBox
            {
                Location = new Point(400, 60),
                Width = 200,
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

            SettingsManager.SaveSettings(appSettings, iniFilePath);
            MessageBox.Show("Settings saved successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            SettingsManager.LoadSettings(iniFilePath);
            // Close the settings form after saving
            Close();
        }
    }
} 