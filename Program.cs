using System;
using System.Windows.Forms;
using OpenTK;
using OpenTK.Graphics.OpenGL;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Text;

namespace TextVisualizer
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetCompatibleTextRenderingDefault(false);
            Application.EnableVisualStyles();
            bool pathCheck = false;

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

            // Variable to store the selected file path
            string selectedFilePath = "";

            // Setup the OpenFileDialog
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "Open Text File",
                Filter = "Text files (*.txt;*.nc1)|*.txt;*.nc1|All files (*.*)|*.*",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };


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
                    MessageBox.Show("File selected: " + selectedFilePath);  // Optional: show a confirmation

                    // Load file content into the ListBox
                    //LoadFileToListBox(selectedFilePath, listBox);

                    listBox.Items.Clear();
                    var parser = new TextParser();
                    var lines = parser.ParseFile(selectedFilePath);
                    foreach (var line in lines)
                    {
                        listBox.Items.Add(line);
                    }
                    parser.Arrayer(selectedFilePath, out string[] array1, out Dictionary<string, List<List<NumericAnnotation>>> matrices);
                    DataDisplayForm displayForm = new DataDisplayForm();
                    displayForm.DisplayData(array1, matrices);
                    displayForm.ShowDialog();
                    pathCheck = true;
                }
            };

            // Event handler stubs for menu items
            //fileMenuItem.Click += (sender, e) => MessageBox.Show("Open File clicked");
            printMenuItem.Click += (sender, e) => MessageBox.Show("Print Screen clicked");
            settingsMenuItem.Click += (sender, e) => MessageBox.Show("Settings clicked");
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

                Matrix4 projection = Matrix4.CreatePerspectiveFieldOfView((float)Math.PI / 4, glControl.Width / (float)glControl.Height, 1.0f, 100.0f);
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

            glControl.Paint += (sender, e) =>
            {
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

                Matrix4 modelview = Matrix4.LookAt(new Vector3(3, 3, 3), Vector3.Zero, Vector3.UnitY);
                Matrix4 rotation = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(cameraAngleY)) * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(cameraAngleX));
                modelview = rotation * modelview; // Apply rotation before applying the LookAt transformation

                GL.MatrixMode(MatrixMode.Modelview);
                GL.LoadMatrix(ref modelview);

                // Render the cube
                RenderCube();

                glControl.SwapBuffers();
            };

            // Load
            Application.Run(mainForm);
        }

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
    }
}