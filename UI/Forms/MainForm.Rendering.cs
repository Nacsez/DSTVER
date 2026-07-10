using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DSTVER.Core.Domain;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private void glControl_Load(object sender, EventArgs e)
        {
            var bg = palette.ViewportBackground;
            GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
            GL.Enable(EnableCap.DepthTest);

            string vs = @"
                #version 330 core
                layout(location = 0) in vec3 aPosition;
                layout(location = 1) in vec3 aColor;
                uniform mat4 mvp;
                out vec3 vColor;
                out vec3 vPosition;
                void main(){ gl_Position = mvp * vec4(aPosition, 1.0); vColor = aColor; vPosition = aPosition; }
            ";

            string fs = @"
                #version 330 core
                in vec3 vColor;
                in vec3 vPosition;
                uniform int renderMode;
                uniform vec3 lightDirection;
                uniform float ambientStrength;
                uniform float baseAlpha;
                uniform int useForcedColor;
                uniform vec3 forcedColor;
                out vec4 fragColor;
                void main(){
                    vec3 baseColor = useForcedColor == 1 ? forcedColor : vColor;
                    if (renderMode == 2)
                    {
                        vec3 p = normalize(abs(vPosition) + vec3(0.001));
                        baseColor = 0.25 + 0.75 * vec3(p.z, p.y, p.x);
                    }

                    if (renderMode == 1)
                    {
                        vec3 dx = dFdx(vPosition);
                        vec3 dy = dFdy(vPosition);
                        vec3 n = normalize(cross(dx, dy));
                        float diffuse = max(abs(dot(n, normalize(lightDirection))), 0.0);
                        float light = clamp(ambientStrength + (1.0 - ambientStrength) * diffuse, 0.0, 1.0);
                        fragColor = vec4(baseColor * light, 1.0);
                    }
                    else if (renderMode == 3)
                    {
                        vec3 dx = dFdx(vPosition);
                        vec3 dy = dFdy(vPosition);
                        vec3 n = normalize(cross(dx, dy));
                        float diffuse = max(abs(dot(n, normalize(lightDirection))), 0.0);
                        float stepped = floor(diffuse * 4.0) / 3.0;
                        float rim = pow(1.0 - abs(n.z), 2.0) * 0.18;
                        float light = clamp(ambientStrength + (1.0 - ambientStrength) * stepped + rim, 0.0, 1.0);
                        vec3 studioColor = vec3(0.88, 0.9, 0.94) * light;
                        fragColor = vec4(studioColor, 1.0);
                    }
                    else if (renderMode == 4)
                    {
                        vec3 dx = dFdx(vPosition);
                        vec3 dy = dFdy(vPosition);
                        vec3 n = normalize(cross(dx, dy));
                        float diffuse = max(abs(dot(n, normalize(lightDirection))), 0.0);
                        float light = clamp((ambientStrength * 0.7) + (1.0 - ambientStrength) * diffuse, 0.0, 1.0);
                        vec3 xrayTint = vec3(0.38, 0.88, 0.95);
                        fragColor = vec4(mix(baseColor, xrayTint, 0.75) * light, baseAlpha);
                    }
                    else
                    {
                        fragColor = vec4(baseColor, baseAlpha);
                    }
                }
            ";

            shaderProgram = CreateShaderProgram(vs, fs);
            mvpUniformLocation = GL.GetUniformLocation(shaderProgram, "mvp");
            renderModeUniformLocation = GL.GetUniformLocation(shaderProgram, "renderMode");
            lightDirectionUniformLocation = GL.GetUniformLocation(shaderProgram, "lightDirection");
            ambientUniformLocation = GL.GetUniformLocation(shaderProgram, "ambientStrength");
            baseAlphaUniformLocation = GL.GetUniformLocation(shaderProgram, "baseAlpha");
            useForcedColorUniformLocation = GL.GetUniformLocation(shaderProgram, "useForcedColor");
            forcedColorUniformLocation = GL.GetUniformLocation(shaderProgram, "forcedColor");
            meshRenderer = new RenderMesh();
            renderCube = new RenderCube();
            GL.Enable(EnableCap.LineSmooth);
            glInitialized = true;
        }

        private void glControl_Resize(object sender, EventArgs e)
        {
            if (glControl.Width <= 0 || glControl.Height <= 0) return;
            GL.Viewport(0, 0, glControl.Width, glControl.Height);
            ApplyCameraUpdate(
                cameraNavigation.Resize(cameraState, GetViewportAspectRatio()),
                updateHud: false);
        }

        private void glControl_MouseDown(object sender, MouseEventArgs e)
        {
            lastPointerPosition = e.Location;
            if (e.Button == MouseButtons.Left && glControl.Width > 0 && glControl.Height > 0)
            {
                NumericsVector2 point = new(e.X, e.Y);
                CanonicalCameraView? target = OrientationCubeInteraction.HitTest(
                    point,
                    GetOrientationCubeViewport(),
                    cameraState.Orientation);
                orientationCubePress = target.HasValue
                    ? new OrientationCubePointerPress(target.Value, point)
                    : null;
            }
            else
            {
                orientationCubePress = null;
            }
        }

        private void glControl_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (orientationCubePress.HasValue)
                {
                    return;
                }

                NumericsVector2 delta = PointerDelta(e.Location);
                lastPointerPosition = e.Location;
                ApplyCameraUpdate(cameraNavigation.Orbit(cameraState, delta));
            }
            else if ((e.Button & (MouseButtons.Right | MouseButtons.Middle)) != MouseButtons.None)
            {
                NumericsVector2 delta = PointerDelta(e.Location);
                lastPointerPosition = e.Location;
                ApplyCameraUpdate(cameraNavigation.Pan(
                    cameraState,
                    delta,
                    Math.Max(1, glControl.Height)));
            }
        }

        private void glControl_Paint(object sender, PaintEventArgs e)
        {
            if (!glInitialized) return;
            if (meshRenderer is null || renderCube is null) return;
            GL.ColorMask(true, true, true, true);
            GL.Enable(EnableCap.DepthTest);
            GL.DepthFunc(DepthFunction.Less);
            GL.DepthMask(true);
            GL.Disable(EnableCap.Blend);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            EnsureGeometryBuilt();

            Matrix4 view = GetViewMatrix();
            Matrix4 projection = GetProjectionMatrix();
            Matrix4 mvp = Matrix4.Identity * view * projection;
            GL.UseProgram(shaderProgram);
            GL.UniformMatrix4(mvpUniformLocation, false, ref mvp);
            RenderModeVisualProfile modeProfile = GetRenderModeVisualProfile(renderViewMode);
            GL.Uniform3(lightDirectionUniformLocation, modeProfile.LightDirection);
            GL.Uniform1(ambientUniformLocation, modeProfile.AmbientStrength);
            GL.Uniform1(useForcedColorUniformLocation, 0);

            GL.Enable(EnableCap.PolygonOffsetFill);
            GL.PolygonOffset(1.2f, 1.2f);
            GL.PolygonMode(TriangleFace.FrontAndBack, modeProfile.WireframeTriangles ? PolygonMode.Line : PolygonMode.Fill);
            GL.Uniform1(renderModeUniformLocation, GetTriangleShaderMode(renderViewMode));
            GL.Uniform1(baseAlphaUniformLocation, modeProfile.SurfaceAlpha);

            if (modeProfile.EnableSurfaceBlend)
            {
                // Depth pre-pass so overlay hidden-line dimming can reliably detect occlusion.
                GL.ColorMask(false, false, false, false);
                GL.Disable(EnableCap.Blend);
                GL.DepthMask(true);
                meshRenderer.DrawTriangles();
                GL.ColorMask(true, true, true, true);

                // The translucent pass redraws the same nearest surface written by the
                // depth pre-pass. Accept equal depths explicitly; relying on a leaked
                // Lequal state from a previous frame made X-Ray disappear after the
                // renderer state was correctly reset at frame start.
                GL.DepthFunc(ResolveSurfaceColorDepthFunction(depthPrepassCompleted: true));
                GL.Enable(EnableCap.Blend);
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                GL.DepthMask(false);
            }

            meshRenderer.DrawTriangles();

            if (modeProfile.EnableSurfaceBlend)
            {
                GL.DepthMask(true);
                GL.Disable(EnableCap.Blend);
                GL.DepthFunc(DepthFunction.Less);
            }

            GL.Disable(EnableCap.PolygonOffsetFill);
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            GL.Uniform1(renderModeUniformLocation, 0);
            if (showOverlayLines)
            {
                DrawOverlayPasses(meshRenderer, modeProfile);
            }
            DrawMarkingPass(meshRenderer);
            GL.Uniform1(useForcedColorUniformLocation, 0);
            GL.Uniform1(baseAlphaUniformLocation, 1f);
            GL.BindVertexArray(0);

            GL.GetInteger(GetPName.Viewport, savedViewport);
            DevicePixelRect cubeViewport = GetOrientationCubeViewport();
            int cubeX = (int)cubeViewport.X;
            int cubeY = glControl.Height - (int)(cubeViewport.Y + cubeViewport.Height);
            int cubeWidth = (int)cubeViewport.Width;
            int cubeHeight = (int)cubeViewport.Height;
            GL.Viewport(cubeX, cubeY, cubeWidth, cubeHeight);
            GL.Clear(ClearBufferMask.DepthBufferBit);

            NumericsVector3 cubeEye = -cameraState.Orientation.Forward * OrientationCubeInteraction.CubeCameraDistance;
            Matrix4 viewCube = Matrix4.LookAt(
                ToOpenTk(cubeEye),
                Vector3.Zero,
                ToOpenTk(cameraState.Orientation.Up));
            Matrix4 projCube = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(45f), 1f, 0.1f, 100f);
            Matrix4 mvpCube = Matrix4.CreateScale(OrientationCubeInteraction.CubeScale) * viewCube * projCube;
            GL.UniformMatrix4(mvpUniformLocation, false, ref mvpCube);
            GL.Uniform1(renderModeUniformLocation, 0);
            GL.Uniform1(useForcedColorUniformLocation, 0);
            GL.Uniform1(baseAlphaUniformLocation, 1f);
            renderCube.Draw();
            GL.BindVertexArray(0);
            GL.UseProgram(0);
            GL.Viewport(savedViewport[0], savedViewport[1], savedViewport[2], savedViewport[3]);
            glControl.SwapBuffers();
        }

        private void DrawOverlayPasses(RenderMesh renderer, RenderModeVisualProfile modeProfile)
        {
            GL.Uniform1(renderModeUniformLocation, 0);
            GL.Uniform1(useForcedColorUniformLocation, 1);
            GL.DepthFunc(DepthFunction.Lequal);
            float obscuredAlpha = modeProfile.HiddenOverlayAlpha;
            if (obscuredAlpha > 0f)
            {
                GL.Enable(EnableCap.Blend);
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                GL.Disable(EnableCap.DepthTest);
                GL.Uniform3(forcedColorUniformLocation, modeProfile.HiddenOverlayColor);
                GL.Uniform1(baseAlphaUniformLocation, obscuredAlpha);
                renderer.DrawLineOverlays(modeProfile.HiddenOverlayWidth);
                GL.Enable(EnableCap.DepthTest);
                GL.Disable(EnableCap.Blend);
            }

            GL.Uniform3(forcedColorUniformLocation, modeProfile.VisibleOverlayColor);
            GL.Uniform1(baseAlphaUniformLocation, modeProfile.VisibleOverlayAlpha);
            renderer.DrawLineOverlays(modeProfile.VisibleOverlayWidth);
            GL.DepthFunc(DepthFunction.Less);
        }

        internal static DepthFunction ResolveSurfaceColorDepthFunction(bool depthPrepassCompleted) =>
            depthPrepassCompleted ? DepthFunction.Lequal : DepthFunction.Less;

        private void DrawMarkingPass(RenderMesh renderer)
        {
            GL.Uniform1(renderModeUniformLocation, 0);
            GL.Uniform1(useForcedColorUniformLocation, 1);
            GL.Uniform3(forcedColorUniformLocation, new Vector3(0.95f, 0.78f, 0.22f));
            GL.Uniform1(baseAlphaUniformLocation, 1f);
            renderer.DrawMarkingOverlays(2.2f);
        }

        private static RenderModeVisualProfile GetRenderModeVisualProfile(RenderViewMode mode)
        {
            Vector3 defaultLight = new(0.45f, 0.8f, 0.35f);
            return mode switch
            {
                RenderViewMode.Shaded => new RenderModeVisualProfile(
                    lightDirection: defaultLight,
                    ambientStrength: 0.32f,
                    surfaceAlpha: 1f,
                    enableSurfaceBlend: false,
                    wireframeTriangles: false,
                    visibleOverlayWidth: 2.3f,
                    visibleOverlayAlpha: 1f,
                    hiddenOverlayWidth: 1.4f,
                    hiddenOverlayAlpha: 0.16f,
                    visibleOverlayColor: new Vector3(1.0f, 0.93f, 0.36f),
                    hiddenOverlayColor: new Vector3(0.35f, 0.64f, 0.84f)),
                RenderViewMode.Flat => new RenderModeVisualProfile(
                    lightDirection: defaultLight,
                    ambientStrength: 0.34f,
                    surfaceAlpha: 1f,
                    enableSurfaceBlend: false,
                    wireframeTriangles: false,
                    visibleOverlayWidth: 2.5f,
                    visibleOverlayAlpha: 1f,
                    hiddenOverlayWidth: 1.5f,
                    hiddenOverlayAlpha: 0.24f,
                    visibleOverlayColor: new Vector3(1.0f, 0.90f, 0.24f),
                    hiddenOverlayColor: new Vector3(0.29f, 0.56f, 0.75f)),
                RenderViewMode.Colorful => new RenderModeVisualProfile(
                    lightDirection: new Vector3(0.36f, 0.92f, 0.28f),
                    ambientStrength: 0.40f,
                    surfaceAlpha: 1f,
                    enableSurfaceBlend: false,
                    wireframeTriangles: false,
                    visibleOverlayWidth: 2.4f,
                    visibleOverlayAlpha: 0.98f,
                    hiddenOverlayWidth: 1.4f,
                    hiddenOverlayAlpha: 0.18f,
                    visibleOverlayColor: new Vector3(1.0f, 0.97f, 0.72f),
                    hiddenOverlayColor: new Vector3(0.40f, 0.58f, 0.69f)),
                RenderViewMode.Wireframe => new RenderModeVisualProfile(
                    lightDirection: defaultLight,
                    ambientStrength: 0.30f,
                    surfaceAlpha: 1f,
                    enableSurfaceBlend: false,
                    wireframeTriangles: true,
                    visibleOverlayWidth: 1.9f,
                    visibleOverlayAlpha: 0.9f,
                    hiddenOverlayWidth: 1.0f,
                    hiddenOverlayAlpha: 0.07f,
                    visibleOverlayColor: new Vector3(0.30f, 0.92f, 1.0f),
                    hiddenOverlayColor: new Vector3(0.24f, 0.52f, 0.67f)),
                RenderViewMode.XRay => new RenderModeVisualProfile(
                    lightDirection: new Vector3(0.28f, 0.95f, 0.22f),
                    ambientStrength: 0.38f,
                    surfaceAlpha: 0.34f,
                    enableSurfaceBlend: true,
                    wireframeTriangles: false,
                    visibleOverlayWidth: 2.8f,
                    visibleOverlayAlpha: 1f,
                    hiddenOverlayWidth: 2.2f,
                    hiddenOverlayAlpha: 0.58f,
                    visibleOverlayColor: new Vector3(1.0f, 0.95f, 0.35f),
                    hiddenOverlayColor: new Vector3(0.92f, 0.72f, 0.20f)),
                RenderViewMode.Studio => new RenderModeVisualProfile(
                    lightDirection: new Vector3(0.62f, 0.74f, 0.18f),
                    ambientStrength: 0.28f,
                    surfaceAlpha: 1f,
                    enableSurfaceBlend: false,
                    wireframeTriangles: false,
                    visibleOverlayWidth: 2.2f,
                    visibleOverlayAlpha: 1f,
                    hiddenOverlayWidth: 1.3f,
                    hiddenOverlayAlpha: 0.18f,
                    visibleOverlayColor: new Vector3(0.98f, 0.84f, 0.28f),
                    hiddenOverlayColor: new Vector3(0.33f, 0.61f, 0.80f)),
                _ => new RenderModeVisualProfile(
                    lightDirection: defaultLight,
                    ambientStrength: 0.34f,
                    surfaceAlpha: 1f,
                    enableSurfaceBlend: false,
                    wireframeTriangles: false,
                    visibleOverlayWidth: 2.2f,
                    visibleOverlayAlpha: 1f,
                    hiddenOverlayWidth: 1.2f,
                    hiddenOverlayAlpha: 0.15f,
                    visibleOverlayColor: new Vector3(1.0f, 0.93f, 0.36f),
                    hiddenOverlayColor: new Vector3(0.35f, 0.64f, 0.84f))
            };
        }

        private readonly struct RenderModeVisualProfile
        {
            public RenderModeVisualProfile(
                Vector3 lightDirection,
                float ambientStrength,
                float surfaceAlpha,
                bool enableSurfaceBlend,
                bool wireframeTriangles,
                float visibleOverlayWidth,
                float visibleOverlayAlpha,
                float hiddenOverlayWidth,
                float hiddenOverlayAlpha,
                Vector3 visibleOverlayColor,
                Vector3 hiddenOverlayColor)
            {
                LightDirection = lightDirection;
                AmbientStrength = ambientStrength;
                SurfaceAlpha = surfaceAlpha;
                EnableSurfaceBlend = enableSurfaceBlend;
                WireframeTriangles = wireframeTriangles;
                VisibleOverlayWidth = visibleOverlayWidth;
                VisibleOverlayAlpha = visibleOverlayAlpha;
                HiddenOverlayWidth = hiddenOverlayWidth;
                HiddenOverlayAlpha = hiddenOverlayAlpha;
                VisibleOverlayColor = visibleOverlayColor;
                HiddenOverlayColor = hiddenOverlayColor;
            }

            public Vector3 LightDirection { get; }
            public float AmbientStrength { get; }
            public float SurfaceAlpha { get; }
            public bool EnableSurfaceBlend { get; }
            public bool WireframeTriangles { get; }
            public float VisibleOverlayWidth { get; }
            public float VisibleOverlayAlpha { get; }
            public float HiddenOverlayWidth { get; }
            public float HiddenOverlayAlpha { get; }
            public Vector3 VisibleOverlayColor { get; }
            public Vector3 HiddenOverlayColor { get; }
        }

        private void glControl_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            OrientationCubePointerPress? press = orientationCubePress;
            orientationCubePress = null;
            if (!press.HasValue || glControl.Width <= 0 || glControl.Height <= 0) return;

            NumericsVector2 releasePoint = new(e.X, e.Y);
            CanonicalCameraView? releaseTarget = OrientationCubeInteraction.HitTest(
                releasePoint,
                GetOrientationCubeViewport(),
                cameraState.Orientation);
            DpiScale dpiScale = DpiScale.FromDpi(glControl.DeviceDpi, glControl.DeviceDpi);
            if (!OrientationCubeInteraction.TryCompleteClick(
                    press.Value,
                    releaseTarget,
                    releasePoint,
                    dpiScale,
                    out CanonicalCameraView selectedView))
            {
                return;
            }

            ApplyCameraUpdate(cameraNavigation.SnapCanonical(cameraState, selectedView));
        }

        private void glControl_MouseWheel(object sender, MouseEventArgs e)
        {
            ApplyCameraUpdate(cameraNavigation.Zoom(
                cameraState,
                e.Delta,
                appSettings.ReverseScrollWheel));
        }

        private void redrawButton_Click(object? sender, EventArgs e)
        {
            ApplyCameraUpdate(cameraNavigation.ResetAndFit(cameraState));
            SetStatus("View reset.");
        }

        private void printScreenButton_Click(object? sender, EventArgs e)
        {
            try
            {
                glControl.MakeCurrent();
                int width = glControl.Width;
                int height = glControl.Height;
                if (width <= 0 || height <= 0)
                {
                    MessageBox.Show("Unable to capture the viewport because it has no size.", "Screenshot Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                GL.Finish();
                GL.ReadBuffer(ReadBufferMode.Front);

                byte[] pixelData = new byte[width * height * 4];
                GL.ReadPixels(0, 0, width, height, OpenTK.Graphics.OpenGL.PixelFormat.Bgra, PixelType.UnsignedByte, pixelData);

                byte[] flipped = new byte[pixelData.Length];
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                    System.Buffer.BlockCopy(pixelData, y * stride, flipped, (height - 1 - y) * stride, stride);

                using var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try { Marshal.Copy(flipped, 0, data.Scan0, flipped.Length); }
                finally { bitmap.UnlockBits(data); }

                using var saveDialog = new SaveFileDialog
                {
                    Title = "Save Screenshot",
                    Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg;*.jpeg)|*.jpg;*.jpeg|Bitmap Image (*.bmp)|*.bmp",
                    FileName = $"DSTVER_Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png"
                };

                if (saveDialog.ShowDialog() != DialogResult.OK) return;

                ImageFormat format = ImageFormat.Png;
                string ext = Path.GetExtension(saveDialog.FileName)?.ToLowerInvariant() ?? string.Empty;
                if (ext is ".jpg" or ".jpeg") format = ImageFormat.Jpeg;
                else if (ext == ".bmp") format = ImageFormat.Bmp;

                bitmap.Save(saveDialog.FileName, format);
                SetStatus($"Screenshot saved: {saveDialog.FileName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to capture screenshot:\n{ex.Message}", "Screenshot Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void EnsureGeometryBuilt()
        {
            if (meshRenderer is null)
            {
                return;
            }

            int headerSignature = CalculateHeaderSignature();
            if (headerSignature != lastBuiltHeaderSignature)
            {
                geometryDirty = true;
                cameraFitPending = true;
            }

            if (!geometryDirty)
            {
                return;
            }

            if (loadedPart is not null)
            {
                bool canonicalDisplayed = TryBuildCanonicalPresentation();
                if (!canonicalDisplayed)
                {
                    currentGeometryResult = DstvGeometryBuilder.Build(loadedPart, CreateGeometryBuildOptions());
                    meshRenderer.BuildFromMesh(
                        currentGeometryResult.SolidMesh,
                        currentGeometryResult.ContourOverlays,
                        currentGeometryResult.MarkingOverlays,
                        loadedPart.Header.StCodeProfile,
                        deriveFeatureEdges: currentGeometryResult.ProfileBoundarySourceMesh is not null,
                        featureEdgeSourceMesh: currentGeometryResult.ProfileBoundarySourceMesh);
                }

                if (cameraFitPending)
                {
                    FitCameraToMesh(currentGeometryResult!.SolidMesh);
                }

                int additionalWarnings = currentCanonicalResult is null
                    ? Math.Max(0, currentGeometryResult!.BuildWarnings.Count - loadedPart.Warnings.Count)
                    : currentCanonicalResult.Diagnostics.Count(diagnostic => diagnostic.IsBlocking);
                if (additionalWarnings > 0)
                {
                    SetStatus($"Geometry has {additionalWarnings} blocking diagnostic(s).", true);
                }

                RefreshDocumentStatus();
            }
            else
            {
                meshRenderer.BuildProfileMesh(
                    headerizer.StCodeProfile,
                    headerizer.NbLength,
                    headerizer.NbWebThickness,
                    headerizer.NbFlangeWidth,
                    headerizer.NbProfileHeight,
                    headerizer.NbFlangeThickness);
                currentGeometryResult = null;
                currentCanonicalResult = null;
            }

            lastBuiltHeaderSignature = headerSignature;
            geometryDirty = false;
            cameraFitPending = false;
        }

        private bool TryBuildCanonicalPresentation()
        {
            currentCanonicalResult = null;
            if (currentParseResult is null ||
                !canonicalEngineRegistry.TryResolve(
                    currentParseResult.Part.Header.StCodeProfile,
                    out ICanonicalSolidEngine engine))
            {
                return false;
            }

            currentCanonicalResult = engine.Build(
                currentParseResult,
                new CanonicalBuildOptions(
                    minimumCurveSegments: Math.Max(8, appSettings.FeatureArcSegments)));
            if (!currentCanonicalResult.IsExactValidated ||
                currentCanonicalResult.Topology is null ||
                currentCanonicalResult.Validation?.IsValid != true)
            {
                return false;
            }

            try
            {
                CanonicalPresentationSnapshot presentation =
                    CanonicalPresentationAdapter.Create(currentCanonicalResult);
                currentGeometryResult = new GeometryBuildResult
                {
                    SolidMesh = presentation.SurfaceMesh,
                    Fidelity = currentCanonicalResult.Fidelity,
                    Diagnostics = currentCanonicalResult.Diagnostics,
                    OperationAccounting = currentCanonicalResult.OperationAccounting,
                    ContourOverlays = presentation.SemanticEdgeOverlays.ToList()
                };
                meshRenderer!.BuildFromMesh(
                    presentation.SurfaceMesh,
                    presentation.SemanticEdgeOverlays,
                    markingOverlays: null,
                    debugProfileCode: currentParseResult.Part.Header.StCodeProfile,
                    deriveFeatureEdges: false);
                return true;
            }
            catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or ArgumentException)
            {
                currentCanonicalResult = null;
                SetStatus($"Canonical presentation blocked: {ex.Message}");
                return false;
            }
        }

        private void FitCameraToMesh(Mesh mesh)
        {
            if (mesh.Vertices.Count == 0)
            {
                SetStatus("Camera fit skipped because the display geometry is empty.", true);
                return;
            }

            try
            {
                SceneBounds bounds = SceneBounds.FromPoints(mesh.Vertices);
                cameraState = cameraController.CreateFitted(
                    bounds,
                    GetViewportAspectRatio(),
                    CameraController.DefaultOrientation);
                UpdateHud();
            }
            catch (ArgumentException ex)
            {
                SetStatus($"Camera fit skipped: {ex.Message}", true);
            }
        }

        private void ApplyCameraUpdate(
            CameraNavigationUpdate update,
            bool updateHud = true)
        {
            if (update.RequiresGeometryRebuild)
            {
                throw new InvalidOperationException(
                    "A camera-only transition attempted to invalidate manufacturing geometry.");
            }

            cameraState = update.State;
            if (updateHud)
            {
                UpdateHud();
            }

            glControl.Invalidate();
        }

        private NumericsVector2 PointerDelta(Point current) =>
            new(current.X - lastPointerPosition.X, current.Y - lastPointerPosition.Y);

        private double GetViewportAspectRatio() =>
            Math.Max(1, glControl.Width) / (double)Math.Max(1, glControl.Height);

        private DevicePixelRect GetOrientationCubeViewport() =>
            OrientationCubeInteraction.CalculateViewport(
                Math.Max(1, glControl.Width),
                Math.Max(1, glControl.Height));

        private static Vector3 ToOpenTk(NumericsVector3 value) =>
            new(value.X, value.Y, value.Z);

        private Matrix4 GetViewMatrix()
        {
            return Matrix4.LookAt(
                ToOpenTk(cameraState.Position),
                ToOpenTk(cameraState.TargetWorld),
                ToOpenTk(cameraState.Orientation.Up));
        }

        private Matrix4 GetProjectionMatrix()
        {
            CameraProjection projection = cameraState.Projection;
            return Matrix4.CreatePerspectiveFieldOfView(
                (float)projection.VerticalFieldOfViewRadians,
                (float)projection.AspectRatio,
                (float)projection.NearPlane,
                (float)projection.FarPlane);
        }

        private int CalculateHeaderSignature()
        {
            unchecked
            {
                if (loadedPart is not null)
                {
                    int featureHash = loadedPart.ContentHash;
                    featureHash = featureHash * 23 + Math.Max(8, appSettings.FeatureArcSegments).GetHashCode();
                    return featureHash;
                }

                int hash = 17;
                hash = hash * 23 + headerizer.StCodeProfile.GetHashCode();
                hash = hash * 23 + headerizer.NbLength.GetHashCode();
                hash = hash * 23 + headerizer.NbWebThickness.GetHashCode();
                hash = hash * 23 + headerizer.NbFlangeWidth.GetHashCode();
                hash = hash * 23 + headerizer.NbProfileHeight.GetHashCode();
                hash = hash * 23 + headerizer.NbFlangeThickness.GetHashCode();
                return hash;
            }
        }

        private void InvalidateGeometryCache()
        {
            geometryDirty = true;
            cameraFitPending = true;
            lastBuiltHeaderSignature = int.MinValue;
            currentCanonicalResult = null;
            currentGeometryResult = null;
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
            if (status == 0) throw new Exception($"Error linking program: {GL.GetProgramInfoLog(program)}");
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
            if (status == 0) throw new Exception($"Error compiling {type}: {GL.GetShaderInfoLog(shader)}");
            return shader;
        }
    }
}
