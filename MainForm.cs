using DSTVER.Utilities;
using OpenTK;
using OpenTK.GLControl;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;


namespace DSTVER
{
    public class MainForm : Form
    {
        // OpenGL related fields
        private GLControl glControl;
        private int shaderProgram;
        private RenderMesh meshRenderer;
        private RenderCube renderCube;
        private int profileVertexCount;
        private float[] profileGeometry;
        private bool geometryDirty = true;
        private Rectangle viewport;
        private Matrix4 projectionMatrix;

        // Camera and view related fields
        private float cameraAngleX = 45.0f;
        private float cameraAngleY = 30.0f;
        private float cameraZoom = 500.0f;
        private Vector3 targetPosition = new Vector3(0, 0, 0);
        private Vector2 viewportDragOffset = new Vector2(0, 0);
        private Vector3 lastIntersection = new Vector3();
        private Vector2 lastLeftMousePos = new Vector2();
        private Vector2 lastRightMousePos = new Vector2();
        private Vector2 lastMiddleMousePos = new Vector2();

        // UI Components
        private ToolStrip toolStrip;
        private ListBox listBox;
        private SplitContainer splitContainer;
        private TableLayoutPanel tableLayoutPanel;
        private OpenFileDialog openFileDialog;

        // Application state
        private string selectedFilePath = "";
        private string appConfigPath;
        private AppSettings appSettings;
        private Headerizer headerizer;

        public MainForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            // Form setup
            this.Text = "DSTVER";
            // Load saved window size or use default
            var windowSettings = SettingsManager.LoadDialogIntSettings("MainForm:main");
            if (windowSettings.ContainsKey("Width") && windowSettings.ContainsKey("Height"))
            {
                Size = new Size(windowSettings["Width"], windowSettings["Height"]);
            }
            else
            {
                Size = new Size(1200, 900);
            }

            // Load saved window state
            var stateSettings = SettingsManager.LoadDialogSettings("MainForm:main");
            if (stateSettings.ContainsKey("Maximized") && stateSettings["Maximized"])
            {
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                WindowState = FormWindowState.Normal;
            }

            this.Icon = new Icon(Path.Combine(Application.StartupPath, "icons", "DSTVER.ico"));
            this.AllowDrop = true;

            // Load settings
            appConfigPath = SettingsManager.GetIniFilePath("appConfig.ini");
            appSettings = SettingsManager.LoadSettings(appConfigPath);
            headerizer = new Headerizer();

            // Set form properties based on settings
            this.BackColor = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
            this.Font = new Font("Segoe UI", appSettings.FontSize);

            // Initialize UI components
            InitializeToolStrip();
            InitializeLayout();
            InitializeOpenGL();
            InitializeOpenFileDialog();
            SetupEventHandlers();

            // Add form closing event handler
            this.FormClosing += MainForm_FormClosing;
        }

        private void InitializeLayout()
        {
            // Create TableLayoutPanel
            tableLayoutPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1
            };

            // Define row sizes
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));  // ToolStrip row
            tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // SplitContainer row

            // Add ToolStrip to the first row
            tableLayoutPanel.Controls.Add(toolStrip, 0, 0);

            // Create SplitContainer
            splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                FixedPanel = FixedPanel.Panel2
            };

            // Create GLControl
            glControl = new GLControl()
            {
                Dock = DockStyle.Fill
            };

            // Create ListBox
            listBox = new ListBox
            {
                Dock = DockStyle.Fill
            };

            // Add controls to SplitContainer
            splitContainer.Panel1.Controls.Add(glControl);
            splitContainer.Panel2.Controls.Add(listBox);

            // Add SplitContainer to second row of TableLayoutPanel
            tableLayoutPanel.Controls.Add(splitContainer, 0, 1);

            // Add TableLayoutPanel to form
            this.Controls.Add(tableLayoutPanel);

            // Set initial splitter distance
            this.Load += (s, e) =>
            {
                int totalWidth = this.ClientSize.Width;
                splitContainer.SplitterDistance = (int)(totalWidth * 0.70);
            };
        }

        private void InitializeToolStrip()
        {
            toolStrip = new ToolStrip
            {
                Dock = DockStyle.Top,
                ImageScalingSize = new Size(32, 32),
                TextDirection = ToolStripTextDirection.Horizontal,
                BackColor = ThemeManager.GetBackgroundColor(appSettings.WindowColor),
                GripStyle = ToolStripGripStyle.Hidden
            };

            // Load icons
            Image openFileIcon = Image.FromFile("icons/open.png");
            Image redrawIcon = Image.FromFile("icons/redraw.png");
            Image closePartIcon = Image.FromFile("icons/close.png");
            Image partsListIcon = Image.FromFile("icons/parts.png");
            Image exportSTLIcon = Image.FromFile("icons/exportstl.png");
            Image exportSTEPIcon = Image.FromFile("icons/exportstep.png");
            Image printScreenIcon = Image.FromFile("icons/print.png");
            Image settingsIcon = Image.FromFile("icons/settings.png");
            Image helpIcon = Image.FromFile("icons/help.png");

            // Create buttons with icons and text
            ToolStripButton openFileButton = new ToolStripButton("Open File", openFileIcon);
            ToolStripButton redrawButton = new ToolStripButton("Redraw", redrawIcon);
            ToolStripButton closePartButton = new ToolStripButton("Close Part", closePartIcon);
            ToolStripButton partsListButton = new ToolStripButton("Parts List", partsListIcon);
            ToolStripButton exportSTLButton = new ToolStripButton("Export STL", exportSTLIcon);
            ToolStripButton exportSTEPButton = new ToolStripButton("Export STEP", exportSTEPIcon);
            ToolStripButton printScreenButton = new ToolStripButton("Print Screen", printScreenIcon);
            ToolStripButton settingsButton = new ToolStripButton("Settings", settingsIcon);
            ToolStripButton helpButton = new ToolStripButton("Help", helpIcon);

            // Align text below the icons
            foreach (ToolStripButton button in new[] { openFileButton, redrawButton, closePartButton, partsListButton, exportSTLButton, exportSTEPButton, printScreenButton, settingsButton, helpButton })
            {
                button.TextImageRelation = TextImageRelation.ImageAboveText;
            }

            // Add buttons to ToolStrip
            toolStrip.Items.AddRange(new ToolStripItem[]
            {
                openFileButton,
                redrawButton,
                closePartButton,
                partsListButton,
                exportSTLButton,
                exportSTEPButton,
                printScreenButton,
                settingsButton,
                helpButton
            });

            // Add ToolStrip to form
            this.Controls.Add(toolStrip);
        }

        private void InitializeOpenGL()
        {
            // Set up event handlers
            glControl.Load += GLControl_Load;
            glControl.Resize += GLControl_Resize;
            glControl.Paint += GLControl_Paint;
            glControl.MouseDown += GLControl_MouseDown;
            glControl.MouseMove += GLControl_MouseMove;
            glControl.MouseWheel += GLControl_MouseWheel;
            glControl.MouseUp += GLControl_MouseUp;
        }

        private void InitializeOpenFileDialog()
        {
            openFileDialog = new OpenFileDialog
            {
                Title = "Open Text File",
                Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*",
                InitialDirectory = appSettings.ImportPath
            };
        }

        private void SetupEventHandlers()
        {
            // Form events
            this.DragEnter += MainForm_DragEnter;
            this.DragDrop += MainForm_DragDrop;

            // GLControl events
            glControl.Load += GLControl_Load;
            glControl.Resize += GLControl_Resize;
            glControl.MouseDown += GLControl_MouseDown;
            glControl.MouseMove += GLControl_MouseMove;
            glControl.MouseWheel += GLControl_MouseWheel;
            glControl.Paint += GLControl_Paint;

            // ToolStrip button events
            foreach (ToolStripItem item in toolStrip.Items)
            {
                if (item is ToolStripButton button)
                {
                    switch (button.Text)
                    {
                        case "Open File":
                            button.Click += OpenFileButton_Click;
                            break;
                        case "Redraw":
                            button.Click += RedrawButton_Click;
                            break;
                        case "Close Part":
                            button.Click += ClosePartButton_Click;
                            break;
                        case "Parts List":
                            button.Click += PartsListButton_Click;
                            break;
                        case "Export STL":
                            button.Click += ExportSTLButton_Click;
                            break;
                        case "Export STEP":
                            button.Click += ExportSTEPButton_Click;
                            break;
                        case "Print Screen":
                            button.Click += PrintScreenButton_Click;
                            break;
                        case "Settings":
                            button.Click += SettingsButton_Click;
                            break;
                        case "Help":
                            button.Click += HelpButton_Click;
                            break;
                    }
                }
            }
        }

        private int CompileShader(ShaderType type, string source)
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

        private int CreateShaderProgram(string vertexSource, string fragmentSource)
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
            GL.DetachShader(program, vertexShader);
            GL.DetachShader(program, fragmentShader);
            GL.DeleteShader(vertexShader);
            GL.DeleteShader(fragmentShader);
            return program;
        }

        private Matrix4 GetViewMatrix()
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

        // Event handlers
        private void GLControl_Load(object sender, EventArgs e)
        {
            // Set up OpenGL clear color
            Color bgColor = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
            GL.ClearColor(bgColor.R / 255f, bgColor.G / 255f, bgColor.B / 255f, 1.0f);
            GL.Enable(EnableCap.DepthTest);

            // Compile and link shaders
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

            // Instantiate our mesh‐wrapper
            meshRenderer = new RenderMesh();
            renderCube = new RenderCube(glControl.Width, glControl.Height);
        }

        private void GLControl_Resize(object sender, EventArgs e)
        {
            GL.Viewport(0, 0, glControl.Width, glControl.Height);
            viewport = new Rectangle(0, 0, glControl.Width, glControl.Height);
            projectionMatrix = Matrix4.CreatePerspectiveFieldOfView(
                (float)Math.PI / 4,
                glControl.Width / (float)glControl.Height,
                1.0f,
                10000.0f);

            // Update render cube with new control size
            renderCube?.UpdateControlSize(glControl.Width, glControl.Height);
        }

        private void GLControl_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                lastLeftMousePos = new Vector2(e.X, e.Y);
            }
            else if (e.Button == MouseButtons.Right)
            {
                int mouseX = e.X;
                int mouseY = viewport.Height - e.Y;
                lastIntersection = ProfileRender.UnProject(new Vector3(mouseX, mouseY, 0f), GetViewMatrix(), projectionMatrix, viewport);
            }
            else if (e.Button == MouseButtons.Middle)
            {
                lastMiddleMousePos = new Vector2(e.X, e.Y);
            }
        }

        private void GLControl_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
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
                Vector3 newIntersection = ProfileRender.UnProject(new Vector3(mouseX, mouseY, 0f), GetViewMatrix(), projectionMatrix, viewport);
                Vector3 delta = newIntersection - lastIntersection;
                targetPosition += delta;
                lastIntersection = newIntersection;
                glControl.Invalidate();
            }
            else if (e.Button == MouseButtons.Middle)
            {
                Vector2 currentMiddlePos = new Vector2(e.X, e.Y);
                Vector2 delta = currentMiddlePos - lastMiddleMousePos;
                viewportDragOffset += delta * 1000f;
                lastMiddleMousePos = currentMiddlePos;
                glControl.Invalidate();
            }
        }

        private void GLControl_MouseWheel(object sender, MouseEventArgs e)
        {
            float zoomFactor = 10.0f;
            int direction = appSettings.ReverseScrollWheel ? -1 : 1;

            if (e.Delta > 0)
                cameraZoom -= zoomFactor * direction;
            else
                cameraZoom += zoomFactor * direction;

            cameraZoom = Math.Max(10.0f, Math.Min(1000.0f, cameraZoom));
            glControl.Invalidate();
        }

        private void GLControl_Paint(object sender, PaintEventArgs e)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            // Always mark dirty whenever header changes
            (profileGeometry, profileVertexCount) = ProfileRender.CalculateVerticesCount.RenderProfile(
                headerizer.StCodeProfile,
                headerizer.NbLength,
                headerizer.NbWebThickness,
                headerizer.NbFlangeWidth,
                headerizer.NbProfileHeight,
                headerizer.NbFlangeThickness);
            geometryDirty = true;

            Matrix4 view = GetViewMatrix();
            Matrix4 model = Matrix4.Identity;
            Matrix4 mvp = model * view * projectionMatrix;

            // Draw the main scene
            GL.UseProgram(shaderProgram);

            int mvpLocation = GL.GetUniformLocation(shaderProgram, "mvp");
            GL.UniformMatrix4(mvpLocation, false, ref mvp);

            Vector2 normalizedDrag = new Vector2(2f * viewportDragOffset.X / glControl.Width, -2f * viewportDragOffset.Y / glControl.Height);
            int viewportDragLocation = GL.GetUniformLocation(shaderProgram, "viewportDrag");
            GL.Uniform2(viewportDragLocation, normalizedDrag);

            // Re‐build the mesh if anything changed
            if (geometryDirty)
            {
                meshRenderer.BuildProfileMesh(
                    headerizer.StCodeProfile,
                    headerizer.NbLength,
                    headerizer.NbWebThickness,
                    headerizer.NbFlangeWidth,
                    headerizer.NbProfileHeight,
                    headerizer.NbFlangeThickness
                );
                geometryDirty = false;
            }

            // Draw the mesh
            meshRenderer.Draw();
            GL.BindVertexArray(0);

            // Now draw the view-cube in a separate small viewport
            // Save old viewport
            int[] oldVp = new int[4];
            GL.GetInteger(GetPName.Viewport, oldVp);

            // Compute new viewport rectangle - scale with window size
            int minDimension = Math.Min(glControl.Width, glControl.Height);
            int cubeSize = (int)(minDimension * 0.2f);  // Reduced from 0.5f to 0.3f
            int margin = (int)(minDimension * 0.02f);   // % margin
            int x0 = glControl.Width - cubeSize - margin;
            int y0 = glControl.Height - cubeSize - margin;
            GL.Viewport(x0, y0, cubeSize, cubeSize);

            // Clear only depth (so cube draws on top)
            GL.Clear(ClearBufferMask.DepthBufferBit);

            // Build cube-only view/proj (ignore pan, only use rotation)
            float radX = MathHelper.DegreesToRadians(cameraAngleX);
            float radY = MathHelper.DegreesToRadians(cameraAngleY);
            Vector3 camDir = new Vector3(
                (float)(Math.Cos(radY) * Math.Sin(radX)),
                (float)(Math.Sin(radY)),
                (float)(Math.Cos(radY) * Math.Cos(radX))
            );
            Vector3 camUp = Vector3.UnitY;
            Vector3 cubeCam = camDir * 2.0f;

            Matrix4 viewCube = Matrix4.LookAt(cubeCam, Vector3.Zero, camUp);
            Matrix4 projCube = Matrix4.CreatePerspectiveFieldOfView(
                MathHelper.DegreesToRadians(45f),
                1f,        // square aspect
                0.1f,
                100f
            );

            // Draw cube with its own view/proj
            Matrix4 modelCube = Matrix4.CreateScale(0.8f);  // Increased from 0.25f to 0.4f
            Matrix4 mvpCube = modelCube * viewCube * projCube;

            GL.UniformMatrix4(mvpLocation, false, ref mvpCube);

            // Cube should not be dragged by viewportDragOffset
            Vector2 zeroDrag = Vector2.Zero;
            GL.Uniform2(viewportDragLocation, zeroDrag);

            renderCube.Draw();

            GL.BindVertexArray(0);
            GL.UseProgram(0);

            // Restore the old viewport
            GL.Viewport(oldVp[0], oldVp[1], oldVp[2], oldVp[3]);

            glControl.SwapBuffers();
        }

        private void GLControl_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                // Check if click was on the render cube
                Vector2 normalizedPoint = new Vector2(
                    (float)e.X / glControl.Width * 2 - 1,
                    -((float)e.Y / glControl.Height * 2 - 1)
                );

                if (renderCube.IsPointInside(normalizedPoint))
                {
                    int face = renderCube.GetFaceAtPoint(normalizedPoint);
                    if (face != -1)
                    {
                        // Get the orientation for the selected face
                        var (angleX, angleY) = renderCube.GetFaceOrientation(face);
                        
                        // Update camera angles
                        cameraAngleX = angleX;
                        cameraAngleY = angleY;
                        
                        // Reset camera zoom and position
                        cameraZoom = 500.0f;
                        targetPosition = new Vector3(0, 0, 0);
                        viewportDragOffset = new Vector2(0, 0);
                        
                        // Redraw the scene
                        glControl.Invalidate();
                    }
                }
            }
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files.Length == 1 && (files[0].EndsWith(".nc1", StringComparison.OrdinalIgnoreCase)))
                {
                    e.Effect = DragDropEffects.Copy;
                }
                else
                {
                    e.Effect = DragDropEffects.None;
                }
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            string draggedFilePath = files[0];

            Debug.WriteLine("File imported: " + draggedFilePath);

            listBox.Items.Clear();
            var parser = new TextParser();
            var lines = parser.ParseFile(draggedFilePath);
            foreach (var line in lines)
            {
                listBox.Items.Add(line);
            }
            parser.Arrayer(draggedFilePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
            headerizer.LoadHeader(array1);

            glControl.Invalidate();
        }

        private void OpenFileButton_Click(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                selectedFilePath = openFileDialog.FileName;
                Debug.WriteLine("File selected: " + selectedFilePath);

                listBox.Items.Clear();
                var parser = new TextParser();
                var lines = parser.ParseFile(selectedFilePath);
                foreach (var line in lines)
                {
                    listBox.Items.Add(line);
                }
                parser.Arrayer(selectedFilePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
                headerizer.LoadHeader(array1);

                glControl.Invalidate();
            }
        }

        private void RedrawButton_Click(object sender, EventArgs e)
        {
            Debug.WriteLine("Redraw clicked - Resetting camera");

            cameraAngleX = 45.0f;
            cameraAngleY = 30.0f;
            cameraZoom = 500.0f;
            targetPosition = new Vector3(0, 0, 0);
            viewportDragOffset = new Vector2(0, 0);

            glControl.Invalidate();
        }

        private void ClosePartButton_Click(object sender, EventArgs e)
        {
            listBox.Items.Clear();

            headerizer.StCodeProfile = "";
            headerizer.NbLength = 0;
            headerizer.NbWebThickness = 0;
            headerizer.NbFlangeWidth = 0;
            headerizer.NbProfileHeight = 0;
            headerizer.NbFlangeThickness = 0;

            geometryDirty = true;
            glControl.Invalidate();

            Debug.WriteLine("Close Part completed.");
        }

        private void PartsListButton_Click(object sender, EventArgs e)
        {
            var partsList = new PartsListForm(appSettings, appConfigPath);
            partsList.FileImported += HandleFileImport;
            var globalFont = new Font("Segoe UI", appSettings.FontSize);
            partsList.Font = globalFont;
            FontManager.ApplyGlobalFont(partsList, globalFont);

            partsList.ShowDialog();
        }

        private void ExportSTLButton_Click(object sender, EventArgs e)
        {
            using var dlg = new SaveFileDialog();
            dlg.Filter = "STL files (*.stl)|*.stl";
            if (dlg.ShowDialog() != DialogResult.OK) return;

            // 1) Re-generate your mesh data from the current headerizer
            (float[] rawVerts, int vertCount) =
                ProfileRender.CalculateVerticesCount.RenderProfile(
                    headerizer.StCodeProfile,
                    headerizer.NbLength,
                    headerizer.NbWebThickness,
                    headerizer.NbFlangeWidth,
                    headerizer.NbProfileHeight,
                    headerizer.NbFlangeThickness
                );

            // new: explicitly use the System.Numerics type
            var positions = new List<System.Numerics.Vector3>(vertCount);
            for (int i = 0; i < vertCount; i++)
            {
                int o = 6 * i;
                positions.Add(new System.Numerics.Vector3(
                    rawVerts[o + 0],
                    rawVerts[o + 1],
                    rawVerts[o + 2]
                ));
            }
            var indices = new List<int>(vertCount);
            for (int i = 0; i < vertCount; i++)
                indices.Add(i);

            // 3) Build your Mesh container
            var mesh = BuildMesh.CompileFromData(positions, indices);

            // 4) Export as STL
            string path = dlg.FileName;
            try
            {
                MeshIO.ExportAsStl(mesh, path);
                MessageBox.Show($"Successfully exported to:\n{path}",
                                "Export Complete",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed:\n{ex.Message}",
                                "Error",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);
            }
        }

        private void ExportSTEPButton_Click(object sender, EventArgs e)
        {
            MessageBox.Show("STEP export functionality is not yet implemented.", 
                            "Coming Soon", 
                            MessageBoxButtons.OK, 
                            MessageBoxIcon.Information);
        }

        private void PrintScreenButton_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Print Screen clicked");
        }

        private void SettingsButton_Click(object sender, EventArgs e)
        {
            using (var settingsForm = new SettingsForm(appSettings, appConfigPath))
            {
                if (settingsForm.ShowDialog() == DialogResult.OK)
                {
                    appSettings = SettingsManager.LoadSettings(appConfigPath);
                    this.BackColor = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
                    toolStrip.BackColor = ThemeManager.GetBackgroundColor(appSettings.WindowColor);

                    var bg = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
                    GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
                    glControl.Invalidate();

                    var f = new Font("Segoe UI", appSettings.FontSize);
                    this.Font = f;
                    FontManager.ApplyGlobalFont(this, f);
                }
            }
        }

        private void HelpButton_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Help is not yet implemented. Oh no...", "Help");
        }

        private void HandleFileImport(string filePath)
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
            headerizer.LoadHeader(array1);

            glControl.SwapBuffers();
            glControl.Refresh();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Save window size and state
            var settings = new Dictionary<string, int>();
            var stateSettings = new Dictionary<string, bool>();

            // Only save size if not maximized
            if (WindowState != FormWindowState.Maximized)
            {
                settings["Width"] = Size.Width;
                settings["Height"] = Size.Height;
            }
            else
            {
                // If maximized, save the restored size
                settings["Width"] = RestoreBounds.Width;
                settings["Height"] = RestoreBounds.Height;
            }

            // Save the maximized state
            stateSettings["Maximized"] = WindowState == FormWindowState.Maximized;

            // Save both settings
            SettingsManager.SaveDialogIntSettings("MainForm:main", settings);
            SettingsManager.SaveDialogSettings("MainForm:main", stateSettings);

            // Dispose of OpenGL resources
            renderCube?.Dispose();
        }
    }
} 