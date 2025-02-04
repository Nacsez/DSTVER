using System;
using System.Windows.Forms;
using OpenTK;
using OpenTK.Graphics.OpenGL;
using System.IO;
using System.Text.RegularExpressions;
using System.Text;
using System.Diagnostics;
using IniParser;
using IniParser.Model;

namespace TextVisualizer
{
    static class Program
    {
        public class AppSettings
        {
            // define variables for loaded/saved settings
            // the below assigned valued are defaults when creating a new file when one does not exist
            public string ImportPath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            public int Units { get; set; } = 1;
            public bool ReverseScrollWheel { get; set; } = false;
        }
        static string GetIniFilePath(string fileName)
        {
            string iniFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IniFiles");

            if (!Directory.Exists(iniFolder))
                Directory.CreateDirectory(iniFolder); // Ensure the folder exists

            return Path.Combine(iniFolder, fileName);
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

            settings.Units = data["System Options"].ContainsKey("Units")
                ? int.Parse(data["System Options"]["Units"])
                : settings.Units;

            settings.ReverseScrollWheel = data["System Options"].ContainsKey("ReverseScrollWheel")
                ? bool.Parse(data["System Options"]["ReverseScrollWheel"])
                : settings.ReverseScrollWheel;

            return settings;
        }

        static void SaveSettings(AppSettings settings, string savePath)
        {
            var parser = new FileIniDataParser();
            IniData data = new IniData();

            // next steps, create logic to only write defaults when neccessary
            // right now it is writing this every time save settings is called
            data["Paths"]["ImportPath"] = settings.ImportPath;
            data["System Options"]["Units"] = settings.Units.ToString();
            data["System Options"]["ReverseScrollWheel"] = settings.ReverseScrollWheel.ToString();

            parser.WriteFile(savePath, data);
        }

        public class SettingsForm : Form
        {
            private CheckBox reverseScrollCheckBox;
            private TextBox importPathTextBox;
            private Button browseImportPathButton;
            private Button saveButton;
            private AppSettings appSettings;
            private string iniFilePath;
            private ListBox tabList;
            private Panel contentPanel;

            public SettingsForm(AppSettings settings, string iniPath)
            {
                this.appSettings = settings;
                this.iniFilePath = iniPath;

                Text = "Settings";
                Size = new Size(800, 400);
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
                    Width = 120, // Slightly wider for better readability
                    Font = new Font("Segoe UI", 10, FontStyle.Bold), // Modern font
                    IntegralHeight = false, // Prevents automatic height resizing
                    ItemHeight = 40, // Makes each item rectangular
                    BorderStyle = BorderStyle.FixedSingle // Removes rounded borders
                };

                // Add items to the list
                tabList.Items.Add("Paths");
                tabList.Items.Add("General");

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
                        e.Graphics.DrawString(tabList.Items[e.Index].ToString(), tabList.Font, textBrush, e.Bounds.X + 10, e.Bounds.Y + 10);

                    e.DrawFocusRectangle();
                };

                // Set event handlers
                tabList.SelectedIndexChanged += TabList_SelectedIndexChanged;
                tabList.SelectedIndex = 0; // Default to "Paths"

                // Save Button
                saveButton = new Button
                {
                    Text = "Save",
                    Dock = DockStyle.Bottom,
                    Height = 30
                };
                saveButton.Click += SaveButton_Click;

                Controls.Add(tabList);
                Controls.Add(contentPanel);
                Controls.Add(saveButton);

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
            }

            private void LoadPathsTab()
            {
                Label importPathLabel = new Label
                {
                    Text = "Import Path:",
                    Location = new Point(130, 10),
                    Font = new Font("Segoe UI", 10, FontStyle.Regular),
                    AutoSize = true
                };
                contentPanel.Controls.Add(importPathLabel);

                importPathTextBox = new TextBox
                {
                    Location = new Point(130, 40),
                    Width = 370,
                    Font = new Font("Segoe UI", 10),
                    BorderStyle = BorderStyle.FixedSingle,
                    Text = appSettings.ImportPath // ✅ Ensure the text box loads the saved path
                };
                contentPanel.Controls.Add(importPathTextBox);

                browseImportPathButton = new Button
                {
                    Text = "Browse...",
                    Location = new Point(510, 38),
                    Width = 100,
                    Height = 27,
                    Font = new Font("Segoe UI", 9, FontStyle.Regular),
                    BackColor = Color.LightGray,
                    FlatStyle = FlatStyle.Flat
                };
                browseImportPathButton.FlatAppearance.BorderSize = 0; // Remove button border
                browseImportPathButton.MouseEnter += (s, e) => browseImportPathButton.BackColor = Color.DarkGray;
                browseImportPathButton.MouseLeave += (s, e) => browseImportPathButton.BackColor = Color.LightGray;
                browseImportPathButton.Click += BrowseImportPathButton_Click;

                contentPanel.Controls.Add(browseImportPathButton);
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

            private void SaveButton_Click(object sender, EventArgs e)
            {
                // Save updated settings
                appSettings.ImportPath = importPathTextBox.Text;
                appSettings.ReverseScrollWheel = reverseScrollCheckBox?.Checked ?? appSettings.ReverseScrollWheel;

                Program.SaveSettings(appSettings, iniFilePath);
                MessageBox.Show("Settings saved successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
        }

        [STAThread]
        static void Main()
        {
            Headerizer headerizer = new Headerizer(); // instantiate Headerizer public class

            // Handle INI files and settings load
            string appConfigPath = GetIniFilePath("appConfig.ini"); // Ensure INI file is stored properly
            //Debug.WriteLine(appConfigPath);
            // Load settings at startup
            AppSettings appSettings = LoadSettings(appConfigPath);
            Debug.WriteLine($"Loaded settings: ImportPath={appSettings.ImportPath}, Units={appSettings.Units}, RSW={appSettings.ReverseScrollWheel}");

            // Setup main form 
            Application.SetCompatibleTextRenderingDefault(false);
            Application.EnableVisualStyles();
            Form mainForm = new Form
            {
                Text = "Text Visualizer",
                Size = new System.Drawing.Size(800, 600)
            };

            // Creating and setting up the MenuStrip
            MenuStrip menuStrip = new MenuStrip();
            ToolStripMenuItem fileMenuItem = new ToolStripMenuItem("Open File");
            ToolStripMenuItem printMenuItem = new ToolStripMenuItem("Print Screen");
            ToolStripMenuItem settingsMenuItem = new ToolStripMenuItem("Settings");
            ToolStripMenuItem exitMenuItem = new ToolStripMenuItem("Exit Program");

            // Add menu items to the MenuStrip
            menuStrip.Items.AddRange(new ToolStripItem[] { fileMenuItem, printMenuItem, settingsMenuItem, exitMenuItem });

            TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1
            };
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, menuStrip.Height));
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainForm.Controls.Add(tableLayoutPanel);

            // Add MenuStrip to the first row of the TableLayoutPanel
            tableLayoutPanel.Controls.Add(menuStrip, 0, 0);

            // Allow drag and drop functionality
            mainForm.AllowDrop = true;

            // Variable to store the selected file path
            string selectedFilePath = "";

            // Setup the OpenFileDialog
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "Open Text File",
                Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*",
                InitialDirectory = appSettings.ImportPath

            };

            // Setup listbox
            ListBox listBox = new ListBox
            {
                Dock = DockStyle.Fill,
            };

            // Setup event handler for Open File
            fileMenuItem.Click += (sender, e) =>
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

                // Optional form to debug imported data
                //
                // DataDisplayForm displayForm = new DataDisplayForm();
                // displayForm.DisplayData(array1, matrices);
                // displayForm.ShowDialog();
            };

            // Event handler stubs for menu items
            //fileMenuItem.Click += (sender, e) => MessageBox.Show("Open File clicked");
            printMenuItem.Click += (sender, e) => MessageBox.Show("Print Screen clicked");

            settingsMenuItem.Click += (sender, e) =>
            {
                SettingsForm settingsForm = new SettingsForm(appSettings, appConfigPath);
                settingsForm.ShowDialog();
            };

            exitMenuItem.Click += (sender, e) => Application.Exit();

            SplitContainer splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                Parent = mainForm,
                SplitterDistance = 550 // Adjust this value as needed
            };
            mainForm.Controls.Add(splitContainer);

            GLControl glControl = new GLControl
            {
                Dock = DockStyle.Fill,
                VSync = true,
            };



            splitContainer.Panel2.Controls.Add(listBox);
            splitContainer.Panel1.Controls.Add(glControl);
            // Add SplitContainer to the second row of the TableLayoutPanel
            tableLayoutPanel.Controls.Add(splitContainer, 0, 1);

            // Camera control variables
            Vector2 lastMousePos = new Vector2();
            float cameraAngleX = 0.0f;
            float cameraAngleY = 0.0f;

            glControl.Load += (sender, e) =>
            {
                GL.ClearColor(0.1f, 0.2f, 0.3f, 1.0f);
                GL.Enable(EnableCap.DepthTest);
            };

            glControl.Resize += (sender, e) =>
            {
                GL.Viewport(0, 0, glControl.Width, glControl.Height);

                Matrix4 projection = Matrix4.CreatePerspectiveFieldOfView((float)Math.PI / 4, glControl.Width / (float)glControl.Height, 1.0f, 10000.0f);
                GL.MatrixMode(MatrixMode.Projection);
                GL.LoadMatrix(ref projection);
            };

            glControl.MouseDown += (sender, e) =>
            {
                lastMousePos = new Vector2(e.X, e.Y);
            };

            glControl.MouseMove += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    Vector2 delta = new Vector2(e.X - lastMousePos.X, e.Y - lastMousePos.Y);
                    lastMousePos = new Vector2(e.X, e.Y);

                    cameraAngleX += delta.X;
                    cameraAngleY -= delta.Y; // Inverted Y for more intuitive up/down rotation

                    glControl.Invalidate(); // Force the GLControl to redraw
                }
            };

            float cameraZoom = 300.0f; // Default zoom distance

            glControl.MouseWheel += (sender, e) =>
            {
                float zoomFactor = 10.0f; // Adjust sensitivity
                int direction = appSettings.ReverseScrollWheel ? -1 : 1;

                if (e.Delta > 0)
                {
                    cameraZoom -= zoomFactor * direction;
                }
                else
                {
                    cameraZoom += zoomFactor * direction;
                }

                cameraZoom = Math.Max(10.0f, Math.Min(1000.0f, cameraZoom)); // Clamp zoom range
                glControl.Invalidate(); // Redraw the scene
            };

            glControl.Paint += (sender, e) =>
            {
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

                Vector3 cameraPosition = new Vector3(cameraZoom, cameraZoom, cameraZoom); // Adjusted by zoom level
                Matrix4 modelview = Matrix4.LookAt(cameraPosition, Vector3.Zero, Vector3.UnitY);
                Matrix4 rotation = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(cameraAngleY)) *
                                   Matrix4.CreateRotationY(MathHelper.DegreesToRadians(cameraAngleX));
                modelview = rotation * modelview;

                GL.MatrixMode(MatrixMode.Modelview);
                GL.LoadMatrix(ref modelview);

                if (!string.IsNullOrEmpty(headerizer.StCodeProfile))
                {
                    RenderProfile(headerizer.StCodeProfile, headerizer.NbWebThickness, headerizer.NbFlangeWidth, headerizer.NbProfileHeight, headerizer.NbFlangeThickness);
                }

                glControl.SwapBuffers();
            };

            // Load
            Application.Run(mainForm);
        }

        static void RenderProfile(string StcodeProfile, float nbwebThickness, float nbflangeWidth, float nbprofileHeight, float nbflangeThickness)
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
                    DrawIbeam(nbprofileHeight, nbflangeWidth, nbflangeThickness, nbwebThickness);
                    break;
                case "L":
                    // DrawAngle(webThickness, profileHeight, flangeWidth, flangeThickness);
                    break;
                case "U":
                    // DrawUChannel(webThickness, profileHeight, flangeWidth, flangeThickness);
                    break;
                case "B":
                    // DrawPlate(webThickness, flangeWidth, flangeThickness);
                    break;
                case "RU":
                    // DrawRoundTube(webThickness, flangeWidth); // Assuming width as diameter here
                    break;
                case "RO":
                    // DrawRoundBar(webThickness, flangeWidth); // Assuming width as diameter here
                    break;
                case "M":
                    DrawRectangularTube(nbwebThickness, nbprofileHeight, nbflangeWidth);
                    break;
                case "C":
                    // DrawCBeam(webThickness, profileHeight, flangeWidth, flangeThickness);
                    break;
                case "T":
                    // DrawTBeam(webThickness, profileHeight, flangeWidth, flangeThickness);
                    break;
                default:
                    // Handle unknown or unsupported profiles
                    //RenderCube();
                    DrawIbeam(nbprofileHeight, nbflangeWidth, nbflangeThickness, nbwebThickness);
                    break;
            }
        }

        // Define each drawing method based on the typical geometric representation of each profile
        static void DrawIbeam(float ProfileHeight, float FlangeWidth, float FlangeThickness, float WebThickness)
        {
            // Convert decimal values to float for OpenGL
            float height = ProfileHeight;
            float width = FlangeWidth;
            float thickness = FlangeThickness / 2;
            float webThick = WebThickness;
            float depth = 254.0f; // Thickness of the I-beam in the Z direction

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
            Vector3[] vertices = new Vector3[]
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

            // Draw faces using quads
            GL.Begin(PrimitiveType.Quads);

            // Top flange front face
            GL.Color3(1.0f, 0.0f, 0.0f); // red
            DrawQuad(vertices[0], vertices[1], vertices[2], vertices[3]);

            // Bottom flange front face
            GL.Color3(0.0f, 1.0f, 0.0f); // green
            DrawQuad(vertices[4], vertices[5], vertices[6], vertices[7]);

            // Web front face
            GL.Color3(0.0f, 0.0f, 1.0f); // blue
            DrawQuad(vertices[8], vertices[9], vertices[10], vertices[11]);

            // Back faces
            GL.Color3(1.0f, 0.65f, 0.0f); // orange
            DrawQuad(vertices[12], vertices[13], vertices[14], vertices[15]); // Top flange
            GL.Color3(0.0f, 1.0f, 1.0f); // cyan
            DrawQuad(vertices[16], vertices[17], vertices[18], vertices[19]); // Bottom flange
            GL.Color3(1.0f, 0.0f, 1.0f); // magenta
            DrawQuad(vertices[20], vertices[21], vertices[22], vertices[23]); // Web

            // Connect front and back faces
            GL.Color3(1.0f, 1.0f, 0.0f); //yellow
            DrawQuad(vertices[0], vertices[1], vertices[13], vertices[12]); // Top flange side
            DrawQuad(vertices[2], vertices[3], vertices[15], vertices[14]); // Lower top flange side

            GL.Color3(0.5f, 0.0f, 0.5f); // purple
            DrawQuad(vertices[4], vertices[5], vertices[17], vertices[16]); // Upper bottom flange side
            DrawQuad(vertices[6], vertices[7], vertices[19], vertices[18]); // Bottom flange side

            GL.Color3(1.0f, 1.0f, 1.0f); // white
            DrawQuad(vertices[8], vertices[9], vertices[21], vertices[20]); // Web left side
            DrawQuad(vertices[10], vertices[11], vertices[23], vertices[22]); // Web right side

            GL.End();
        }

        static void DrawAngle(double length, double height, double width, double thickness)
        {
            // Sample logic for Angle/L-Beam
            // Draw L-shaped beam
        }

        static void DrawUChannel(double length, double height, double width, double thickness)
        {
            // Sample logic for U-Channel
            // Draw U-shaped channel
        }

        static void DrawPlate(double length, double width, double thickness)
        {
            // Sample logic for Plate
            // Draw rectangular plate
        }

        static void DrawRoundTube(double length, double diameter)
        {
            // Sample logic for Round Tube
            // Draw cylindrical tube
        }

        static void DrawRoundBar(double length, double diameter)
        {
            // Sample logic for Round Bar
            // Draw cylindrical bar
        }

        static void DrawRectangularTube(float ProfileHeight, float ProfileWidth, float WebThickness)
        {
            // Convert values for OpenGL
            float height = ProfileHeight;
            float width = ProfileWidth;
            float thickness = WebThickness;
            float depth = 254.0f; // Tube depth in the Z direction

            // Compute offsets for easy positioning
            float halfWidth = width / 2;
            float halfHeight = height / 2;
            float halfDepth = depth / 2;
            float innerHalfWidth = halfWidth - thickness;
            float innerHalfHeight = halfHeight - thickness;

            // Outer vertices (full rectangular shape)
            Vector3[] outerVertices = new Vector3[]
            {
                // Front face (Outer)
                new Vector3(-halfWidth, halfHeight, halfDepth), // 0
                new Vector3(halfWidth, halfHeight, halfDepth),  // 1
                new Vector3(halfWidth, -halfHeight, halfDepth), // 2
                new Vector3(-halfWidth, -halfHeight, halfDepth), // 3

                // Back face (Outer)
                new Vector3(-halfWidth, halfHeight, -halfDepth), // 4
                new Vector3(halfWidth, halfHeight, -halfDepth),  // 5
                new Vector3(halfWidth, -halfHeight, -halfDepth), // 6
                new Vector3(-halfWidth, -halfHeight, -halfDepth) // 7
            };

            // Inner vertices (the hollow part inside the tube)
            Vector3[] innerVertices = new Vector3[]
            {
                new Vector3(-innerHalfWidth, innerHalfHeight, halfDepth), // 0
                new Vector3(innerHalfWidth, innerHalfHeight, halfDepth),  // 1
                new Vector3(innerHalfWidth, -innerHalfHeight, halfDepth), // 2
                new Vector3(-innerHalfWidth, -innerHalfHeight, halfDepth), // 3

                new Vector3(-innerHalfWidth, innerHalfHeight, -halfDepth), // 4
                new Vector3(innerHalfWidth, innerHalfHeight, -halfDepth),  // 5
                new Vector3(innerHalfWidth, -innerHalfHeight, -halfDepth), // 6
                new Vector3(-innerHalfWidth, -innerHalfHeight, -halfDepth) // 7
            };

            // Draw outer faces
            GL.Begin(PrimitiveType.Quads);

            // Front face (outer)
            GL.Color3(1.0f, 0.0f, 0.0f); // Red
            DrawQuad(outerVertices[0], outerVertices[1], outerVertices[2], outerVertices[3]);

            // Back face (outer)
            GL.Color3(0.0f, 1.0f, 0.0f); // Green
            DrawQuad(outerVertices[4], outerVertices[5], outerVertices[6], outerVertices[7]);

            // Left face (outer)
            GL.Color3(0.0f, 0.0f, 1.0f); // Blue
            DrawQuad(outerVertices[0], outerVertices[4], outerVertices[7], outerVertices[3]);

            // Right face (outer)
            GL.Color3(1.0f, 1.0f, 0.0f); // Yellow
            DrawQuad(outerVertices[1], outerVertices[5], outerVertices[6], outerVertices[2]);

            // Top face (outer)
            GL.Color3(1.0f, 0.65f, 0.0f); // Orange
            DrawQuad(outerVertices[0], outerVertices[1], outerVertices[5], outerVertices[4]);

            // Bottom face (outer)
            GL.Color3(1.0f, 0.0f, 1.0f); // Magenta
            DrawQuad(outerVertices[3], outerVertices[2], outerVertices[6], outerVertices[7]);

            GL.End();

            // Draw inner hole faces (cutout)
            GL.Begin(PrimitiveType.Quads);

            // Front face (inner cutout)
            GL.Color3(0.5f, 0.5f, 0.5f); // Gray
            DrawQuad(innerVertices[0], innerVertices[1], innerVertices[2], innerVertices[3]);

            // Back face (inner cutout)
            GL.Color3(0.3f, 0.3f, 0.3f); // Dark Gray
            DrawQuad(innerVertices[4], innerVertices[5], innerVertices[6], innerVertices[7]);

            // Left face (inner cutout)
            GL.Color3(0.0f, 0.5f, 0.5f); // Teal
            DrawQuad(innerVertices[0], innerVertices[4], innerVertices[7], innerVertices[3]);

            // Right face (inner cutout)
            GL.Color3(0.5f, 0.0f, 0.5f); // Purple
            DrawQuad(innerVertices[1], innerVertices[5], innerVertices[6], innerVertices[2]);

            // Top face (inner cutout)
            GL.Color3(0.5f, 0.5f, 0.0f); // Olive
            DrawQuad(innerVertices[0], innerVertices[1], innerVertices[5], innerVertices[4]);

            // Bottom face (inner cutout)
            GL.Color3(0.3f, 0.0f, 0.3f); // Dark Purple
            DrawQuad(innerVertices[3], innerVertices[2], innerVertices[6], innerVertices[7]);

            GL.End();
        }


        static void DrawCBeam(double length, double height, double width, double thickness)
        {
            // Sample logic for C-Beam
            // Draw C-shaped beam
        }

        static void DrawTBeam(double length, double height, double width, double thickness)
        {
            // Sample logic for T-Beam
            // Draw T-shaped beam
        }

        //void DrawSpecialProfile(double length, double height, double width)
        // {
        // Sample logic for Special Profile
        // Maybe call a more complex or customizable drawing function
        // }

        //void DrawUnknownProfile()
        // {
        // Handle unknown profile types
        // Maybe log an error or draw a default shape like a cube
        // }

        static void RenderCube()
        {
            // Define cube vertices A, B, C, D (front face) and E, F, G, H (back face)
            Vector3 A = new Vector3(-2.0f, -1.0f, 1.0f);
            Vector3 B = new Vector3(2.0f, -1.0f, 1.0f);
            Vector3 C = new Vector3(2.0f, 1.0f, 1.0f);
            Vector3 D = new Vector3(-2.0f, 1.0f, 1.0f);
            Vector3 E = new Vector3(-1.0f, -1.0f, -1.0f);
            Vector3 F = new Vector3(1.0f, -1.0f, -1.0f);
            Vector3 G = new Vector3(1.0f, 1.0f, -1.0f);
            Vector3 H = new Vector3(-1.0f, 1.0f, -1.0f);

            GL.Begin(PrimitiveType.Quads);

            // Front face (A-D)
            GL.Color3(Color.Red);
            GL.Vertex3(A); GL.Vertex3(B); GL.Vertex3(C); GL.Vertex3(D);

            // Back face (E-H)
            GL.Color3(Color.Green);
            GL.Vertex3(E); GL.Vertex3(F); GL.Vertex3(G); GL.Vertex3(H);

            // Top face (D-C-G-H)
            GL.Color3(Color.Blue);
            GL.Vertex3(D); GL.Vertex3(C); GL.Vertex3(G); GL.Vertex3(H);

            // Bottom face (A-B-F-E)
            GL.Color3(Color.Yellow);
            GL.Vertex3(A); GL.Vertex3(B); GL.Vertex3(F); GL.Vertex3(E);

            // Right face (B-C-G-F)
            GL.Color3(Color.Orange);
            GL.Vertex3(B); GL.Vertex3(C); GL.Vertex3(G); GL.Vertex3(F);

            // Left face (A-D-H-E)
            GL.Color3(Color.Purple);
            GL.Vertex3(A); GL.Vertex3(D); GL.Vertex3(H); GL.Vertex3(E);

            GL.End();
        }

        static void DrawQuads(Vector3[] vertices)
        {
            GL.Begin(PrimitiveType.Quads);
            foreach (var vertex in vertices)
            {
                GL.Vertex3(vertex);
            }
            GL.End();
        }

        // Helper function to draw a quad with four vertices
        static void DrawQuad(Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4)
        {
            GL.Vertex3(v1);
            GL.Vertex3(v2);
            GL.Vertex3(v3);
            GL.Vertex3(v4);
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
                    Font = new System.Drawing.Font("Consolas", 9.75F),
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
            public string StStartFile { get; private set; }
            public string StCommentLine { get; private set; }
            public string StOrderIdentification { get; private set; }
            public string StDrawingIdentification { get; private set; }
            public string StPhaseIdentification { get; private set; }
            public string StPieceIdentification { get; private set; }
            public string StSteelQuality { get; private set; }

            public string StQuantityOfPieces { get; private set; }
            public float NbQuantityOfPieces { get; private set; }

            public string StProfile { get; private set; }

            public string StCodeProfile { get; private set; }

            public string StLength { get; private set; }
            public float NbLength { get; private set; }

            public string StProfileHeight { get; private set; }
            public float NbProfileHeight { get; private set; }

            public string StFlangeWidth { get; private set; }
            public float NbFlangeWidth { get; private set; }

            public string StFlangeThickness { get; private set; }
            public float NbFlangeThickness { get; private set; }

            public string StWebThickness { get; private set; }
            public float NbWebThickness { get; private set; }

            public string StRadius { get; private set; }
            public float NbRadius { get; private set; }

            public string StWeightByMeter { get; private set; }
            public float NbWeightByMeter { get; private set; }

            public string StPaintingSurfaceByMeter { get; private set; }
            public float NbPaintingSurfaceByMeter { get; private set; }

            public string StWebStartCut { get; private set; }
            public float NbWebStartCut { get; private set; }

            public string StWebEndCut { get; private set; }
            public float NbWebEndCut { get; private set; }

            public string StFlangeStartCut { get; private set; }
            public float NbFlangeStartCut { get; private set; }

            public string StFlangeEndCut { get; private set; }
            public float NbFlangeEndCut { get; private set; }

            public string StTextInfoOnPiece1 { get; private set; }

            public string StTextInfoOnPiece2 { get; private set; }

            public string StTextInfoOnPiece3 { get; private set; }

            public string StTextInfoOnPiece4 { get; private set; }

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