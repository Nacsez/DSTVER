using System;
using System.Windows.Forms;
using OpenTK;
using OpenTK.Graphics.OpenGL;
using System.Collections.Generic;
using System.IO;

namespace TextVisualizer
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetCompatibleTextRenderingDefault(false);
            Application.EnableVisualStyles();

            Form mainForm = new Form
            {
                Text = "Text Visualizer",
                Size = new System.Drawing.Size(800, 600)
            };

            SplitContainer splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                Parent = mainForm,
                SplitterDistance = 550 // Adjust this value as needed
            };

            GLControl glControl = new GLControl
            {
                Dock = DockStyle.Fill,
                VSync = true,
            };
            splitContainer.Panel1.Controls.Add(glControl);

            ListBox listBox = new ListBox
            {
                Dock = DockStyle.Fill,
            };
            splitContainer.Panel2.Controls.Add(listBox);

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

            // Example: Load and display text file content
            string filePath = "E:\\Documents\\TextInputs\\0008-SE0009.nc1"; // Adjust the path as necessary
            var parser = new TextParser();
            var lines = parser.ParseFile(filePath);
            foreach (var line in lines)
            {
                listBox.Items.Add(line);
            }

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
        }
    }
}
