using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DSTVER
{
    public partial class MainForm : Form
    {
        // OpenGL related fields
        private int shaderProgram;
        private RenderMesh meshRenderer;
        private RenderCube renderCube;
        private bool geometryDirty = true;
        private int lastBuiltHeaderSignature = int.MinValue;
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

        // Application state
        private string selectedFilePath = "";
        private string appConfigPath;
        private AppSettings appSettings;
        private Headerizer headerizer;


        public MainForm()
        {
            InitializeComponent();
            headerizer = new Headerizer();
            appSettings = new AppSettings();

            // Wire up TreeView event
            dstvFileReader.FileSelected += fileTreeView_AfterSelect;
        }

        /// <summary>
        /// Event Handlers
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>

        //MainForm
        private void MainForm_Load(object sender, EventArgs e)
        {
            LoadSettingsOnLaunch();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettingsOnClose();
            renderCube?.Dispose();
        }

        //glControl
        private void glControl_Load(object sender, EventArgs e)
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

        private void glControl_Resize(object sender, EventArgs e)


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

        private void glControl_MouseDown(object sender, MouseEventArgs e)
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

        private void glControl_MouseMove(object sender, MouseEventArgs e)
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

        private void glControl_Paint(object sender, PaintEventArgs e)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            int headerSignature = CalculateHeaderSignature();
            if (headerSignature != lastBuiltHeaderSignature)
            {
                geometryDirty = true;
            }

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
                lastBuiltHeaderSignature = headerSignature;
                if (Debugger.IsAttached)
                {
                    Debug.WriteLine($"Mesh rebuilt for signature {headerSignature}.");
                }
                geometryDirty = false;
            }
            else if (Debugger.IsAttached && headerSignature == lastBuiltHeaderSignature)
            {
                Debug.WriteLine($"Mesh up-to-date for signature {headerSignature}.");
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

        private void glControl_MouseUp(object sender, MouseEventArgs e)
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

        private void glControl_MouseWheel(object sender, MouseEventArgs e)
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

        private void glControl_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            foreach (string filePath in files)
            {
                if (filePath.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase))
                {
                    ImportFile(filePath);
                }
            }
        }

        private void glControl_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                // Accept if at least one file ends with .nc1
                if (files.Any(f => f.EndsWith(".nc1", StringComparison.OrdinalIgnoreCase)))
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

        private void openFileButton_Click(object sender, EventArgs e)
        {
            if (importFileDialog.ShowDialog() == DialogResult.OK)
            {
                foreach (string filePath in importFileDialog.FileNames)
                {
                    ImportFile(filePath);
                }
            }
        }

        private void openPartsListFormButton_Click(object sender, EventArgs e)
        {
            var partsList = new PartsListForm(appSettings, appConfigPath);
            partsList.FileImported += HandleFileImport;
            var globalFont = new Font("Segoe UI", appSettings.FontSize);
            partsList.Font = globalFont;
            FontManager.ApplyGlobalFont(partsList, globalFont);

            partsList.ShowDialog();
        }

        private void redrawButton_Click(object sender, EventArgs e)
        {
            Debug.WriteLine("Redraw clicked - Resetting camera");

            cameraAngleX = 45.0f;
            cameraAngleY = 30.0f;
            cameraZoom = 500.0f;
            targetPosition = new Vector3(0, 0, 0);
            viewportDragOffset = new Vector2(0, 0);

            InvalidateGeometryCache();
            glControl.Invalidate();
        }

        private void clearPartButton_Click(object sender, EventArgs e)
        {
            // Get the currently selected node
            var selectedNode = dstvFileReader.FileTreeView.SelectedNode;
            if (selectedNode != null)
            {
                // Get both next and previous nodes before removing the current one
                var nextNode = selectedNode.NextNode;
                var prevNode = selectedNode.PrevNode;

                // Remove the current node from the TreeView
                dstvFileReader.FileTreeView.Nodes.Remove(selectedNode);

                // Try to select next node first, if not available try previous node
                var nodeToSelect = nextNode ?? prevNode;

                if (nodeToSelect != null)
                {
                    dstvFileReader.FileTreeView.SelectedNode = nodeToSelect;
                    if (nodeToSelect.Tag is FileNode fileNode)
                    {
                        LoadFileData(fileNode);
                    }
                }
                else
                {
                    // No nodes left, clear everything as normal
                    dstvFileReader.DSTVFileListBox.Items.Clear();
                    headerizer.StCodeProfile = "";
                    headerizer.NbLength = 0;
                    headerizer.NbWebThickness = 0;
                    headerizer.NbFlangeWidth = 0;
                    headerizer.NbProfileHeight = 0;
                    headerizer.NbFlangeThickness = 0;
                    InvalidateGeometryCache();
                    glControl.Invalidate();
                }

                Debug.WriteLine("Part cleared successfully.");
            }
            else
            {
                Debug.WriteLine("No part selected to clear.");
            }
        }

        private void clearAllPartsButton_Click(object sender, EventArgs e)
        {
            // Clear all nodes from the TreeView
            dstvFileReader.FileTreeView.Nodes.Clear();

            // Clear the DSTVFileListBox
            dstvFileReader.DSTVFileListBox.Items.Clear();

            // Reset headerizer values
            headerizer.StCodeProfile = "";
            headerizer.NbLength = 0;
            headerizer.NbWebThickness = 0;
            headerizer.NbFlangeWidth = 0;
            headerizer.NbProfileHeight = 0;
            headerizer.NbFlangeThickness = 0;

            // Mark geometry as dirty and redraw
            InvalidateGeometryCache();
            glControl.Invalidate();

            Debug.WriteLine("All parts cleared successfully.");
        }

        private void exportSTLButton_Click(object sender, EventArgs e)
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

        private void exportSTEPButton_Click(object sender, EventArgs e)
        {
            using var dlg = new SaveFileDialog();
            dlg.Filter = "STEP files (*.step;*.stp)|*.step;*.stp";
            if (dlg.ShowDialog() != DialogResult.OK) return;

            (float[] rawVerts, int vertCount) =
                ProfileRender.CalculateVerticesCount.RenderProfile(
                    headerizer.StCodeProfile,
                    headerizer.NbLength,
                    headerizer.NbWebThickness,
                    headerizer.NbFlangeWidth,
                    headerizer.NbProfileHeight,
                    headerizer.NbFlangeThickness
                );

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

            var mesh = BuildMesh.CompileFromData(positions, indices);

            string path = dlg.FileName;
            try
            {
                MeshIO.ExportAsStep(mesh, path);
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

        private void printScreenButton_Click(object sender, EventArgs e)
        {
            try
            {
                glControl.MakeCurrent();

                int width = glControl.Width;
                int height = glControl.Height;

                if (width <= 0 || height <= 0)
                {
                    MessageBox.Show("Unable to capture the viewport because it has no size.",
                                    "Screenshot Error",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                    return;
                }

                GL.Finish();
                GL.ReadBuffer(ReadBufferMode.Front);

                byte[] pixelData = new byte[width * height * 4];
                GL.ReadPixels(0, 0, width, height, OpenTK.Graphics.OpenGL.PixelFormat.Bgra, PixelType.UnsignedByte, pixelData);

                byte[] flipped = new byte[pixelData.Length];
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                {
                    System.Buffer.BlockCopy(pixelData, y * stride, flipped, (height - 1 - y) * stride, stride);
                }

                using (var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    var rect = new Rectangle(0, 0, width, height);
                    var data = bitmap.LockBits(rect, ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    try
                    {
                        Marshal.Copy(flipped, 0, data.Scan0, flipped.Length);
                    }
                    finally
                    {
                        bitmap.UnlockBits(data);
                    }

                    var promptResult = MessageBox.Show(
                        "Would you like to save the screenshot to disk?\nChoose Yes to save, No to copy to the clipboard.",
                        "Capture Screenshot",
                        MessageBoxButtons.YesNoCancel,
                        MessageBoxIcon.Question);

                    if (promptResult == DialogResult.Cancel)
                    {
                        return;
                    }

                    if (promptResult == DialogResult.No)
                    {
                        Clipboard.SetImage((Bitmap)bitmap.Clone());
                        MessageBox.Show("Screenshot copied to the clipboard.",
                                        "Screenshot Captured",
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Information);
                        return;
                    }

                    using (var saveDialog = new SaveFileDialog())
                    {
                        saveDialog.Title = "Save Screenshot";
                        saveDialog.Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg;*.jpeg)|*.jpg;*.jpeg|Bitmap Image (*.bmp)|*.bmp";
                        saveDialog.FileName = $"DSTVER_Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";

                        if (saveDialog.ShowDialog() != DialogResult.OK)
                        {
                            return;
                        }

                        ImageFormat format = ImageFormat.Png;
                        string extension = Path.GetExtension(saveDialog.FileName)?.ToLowerInvariant() ?? string.Empty;
                        switch (extension)
                        {
                            case ".jpg":
                            case ".jpeg":
                                format = ImageFormat.Jpeg;
                                break;
                            case ".bmp":
                                format = ImageFormat.Bmp;
                                break;
                        }

                        bitmap.Save(saveDialog.FileName, format);

                        MessageBox.Show($"Screenshot saved to:\n{saveDialog.FileName}",
                                        "Screenshot Saved",
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Information);

                        try
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = "explorer.exe",
                                Arguments = $"/select,\"{saveDialog.FileName}\"",
                                UseShellExecute = true
                            });
                        }
                        catch (Exception openEx)
                        {
                            Debug.WriteLine($"Unable to open file explorer: {openEx.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to capture screenshot:\n{ex.Message}",
                                "Screenshot Error",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);
            }
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F12 || (e.Control && e.Shift && e.KeyCode == Keys.S))
            {
                e.Handled = true;
                printScreenButton.PerformClick();
            }
        }

        private void openSettingsFormButton_Click(object sender, EventArgs e)
        {
            using (var settingsForm = new SettingsForm(appSettings, appConfigPath))
            {
                if (settingsForm.ShowDialog() == DialogResult.OK)
                {
                    // Store current form size and state
                    Size currentSize = this.Size;
                    FormWindowState currentState = this.WindowState;

                    appSettings = SettingsManager.LoadSettings(appConfigPath);
                    mainFormToolStrip.BackColor = ThemeManager.GetBackgroundColor(appSettings.WindowColor);

                    var bg = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
                    GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
                    glControl.Invalidate();

                    var f = new Font("Segoe UI", appSettings.FontSize);
                    this.Font = f;
                    FontManager.ApplyGlobalFont(this, f);

                    // Restore form size and state
                    this.Size = currentSize;
                    this.WindowState = currentState;
                }
            }
        }

        private void openHelpFormButton_Click(object sender, EventArgs e)
        {
            using var helpForm = new HelpForm(appSettings);
            helpForm.ShowDialog(this);
        }

        /// <summary>
        /// Helper Function and Methods
        /// </summary>
        /// <param name="filePath"></param>
        /// 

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

        private int CalculateHeaderSignature()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 23 + (headerizer?.StCodeProfile?.GetHashCode() ?? 0);
                hash = hash * 23 + (headerizer?.NbLength.GetHashCode() ?? 0);
                hash = hash * 23 + (headerizer?.NbWebThickness.GetHashCode() ?? 0);
                hash = hash * 23 + (headerizer?.NbFlangeWidth.GetHashCode() ?? 0);
                hash = hash * 23 + (headerizer?.NbProfileHeight.GetHashCode() ?? 0);
                hash = hash * 23 + (headerizer?.NbFlangeThickness.GetHashCode() ?? 0);
                return hash;
            }
        }

        private void InvalidateGeometryCache()
        {
            geometryDirty = true;
            lastBuiltHeaderSignature = int.MinValue;
            if (Debugger.IsAttached)
            {
                Debug.WriteLine("Geometry cache invalidated.");
            }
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

        // Add TreeView selection changed handler
        private void fileTreeView_AfterSelect(object sender, TreeViewEventArgs e)
        {
            if (e.Node?.Tag is FileNode fileNode)
            {
                LoadFileData(fileNode);
            }
        }

        private void LoadSettingsOnLaunch()
        {
            // Load settings first
            appConfigPath = SettingsManager.GetIniFilePath("appConfig.ini");
            appSettings = SettingsManager.LoadSettings(appConfigPath);

            // Apply loaded settings
            mainFormToolStrip.BackColor = ThemeManager.GetBackgroundColor(appSettings.WindowColor);
            
            var bg = ThemeManager.GetBackgroundColor(appSettings.BackgroundColor);
            GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
            glControl.Invalidate();

            var f = new Font("Segoe UI", appSettings.FontSize);
            this.Font = f;
            FontManager.ApplyGlobalFont(this, f);

            // Load saved window size or use default
            var windowSettings = SettingsManager.LoadDialogIntSettings("MainForm:main");
            if (windowSettings.ContainsKey("Width") && windowSettings.ContainsKey("Height"))
            {
                // Set minimum size to prevent form from becoming too small
                MinimumSize = new Size(800, 600);
                
                // Set the size after layout is initialized
                BeginInvoke(new Action(() =>
                {
                    Size = new Size(windowSettings["Width"], windowSettings["Height"]);
                }));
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
        }

        private void SaveSettingsOnClose()
        {
            // Save window size and state
            var settings = new Dictionary<string, int>();
            var stateSettings = new Dictionary<string, bool>();

            // Save the maximized state
            stateSettings["Maximized"] = WindowState == FormWindowState.Maximized;

            // Save size based on current state
            if (WindowState == FormWindowState.Maximized)
            {
                // When maximized, save the size that would be restored to
                settings["Width"] = RestoreBounds.Width;
                settings["Height"] = RestoreBounds.Height;
            }
            else
            {
                // When not maximized, save the current size
                settings["Width"] = Size.Width;
                settings["Height"] = Size.Height;
            }

            // Save both settings
            SettingsManager.SaveDialogIntSettings("MainForm:main", settings);
            SettingsManager.SaveDialogSettings("MainForm:main", stateSettings);
        }

        private void ImportFile(string filePath)
        {
            Debug.WriteLine("File imported: " + filePath);

            // Create a new FileNode
            var fileNode = new FileNode(filePath);

            // Parse the file
            var parser = new TextParser();
            var lines = parser.ParseFile(filePath);
            parser.Arrayer(filePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);

            // Store the file data
            fileNode.FileData["lines"] = string.Join("\n", lines);
            fileNode.FileData["array"] = string.Join("\n", array1);

            // Add to TreeView
            var node = new TreeNode(fileNode.FileName)
            {
                Tag = fileNode
            };
            dstvFileReader.FileTreeView.Nodes.Add(node);

            // If this is the first file, select it
            if (dstvFileReader.FileTreeView.Nodes.Count == 1)
            {
                dstvFileReader.FileTreeView.SelectedNode = node;
                LoadFileData(fileNode);
            }
        }

        public void LoadFileData(FileNode fileNode)
        {
            // Clear existing items
            dstvFileReader.DSTVFileListBox.Items.Clear();

            // Load the file data
            var lines = fileNode.FileData["lines"].Split('\n');
            foreach (var line in lines)
            {
                dstvFileReader.DSTVFileListBox.Items.Add(line);
            }

            // Parse and load header data
            var parser = new TextParser();
            parser.Arrayer(fileNode.FilePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
            headerizer.LoadHeader(array1);

            InvalidateGeometryCache();
            // Redraw the scene
            glControl.Invalidate();
        }

        private void HandleFileImport(string filePath)
        {
            Debug.WriteLine($"Importing file from Parts List: {filePath}");
            ImportFile(filePath);
        }

    }
}
