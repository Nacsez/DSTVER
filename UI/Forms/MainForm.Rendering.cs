using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Controls;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private void glControl_Load(object sender, EventArgs e)
        {
            glControl.MakeCurrent();
            LogOpenGlDiagnostics();
            traceFirstViewportFrame = OverlayDebugLogger.IsEnabled;
            var bg = palette.ViewportBackground;
            GL.ClearColor(bg.R / 255f, bg.G / 255f, bg.B / 255f, 1f);
            GL.Enable(EnableCap.DepthTest);

            string vs = @"
                #version 330 core
                layout(location = 0) in vec3 aPosition;
                layout(location = 1) in vec3 aColor;
                uniform mat4 mvp;
                uniform float clipDepthBias;
                out vec3 vColor;
                out vec3 vPosition;
                void main(){
                    gl_Position = mvp * vec4(aPosition, 1.0);
                    gl_Position.z -= clipDepthBias * gl_Position.w;
                    vColor = aColor;
                    vPosition = aPosition;
                }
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
                uniform vec3 cameraPosition;
                uniform vec3 surfaceBaseColor;
                uniform vec3 lightGraySurfaceColor;
                uniform vec3 translucentSurfaceColor;
                uniform vec3 orientationXColor;
                uniform vec3 orientationYColor;
                uniform vec3 orientationZColor;
                out vec4 fragColor;
                void main(){
                    vec3 baseColor = useForcedColor == 1 ? forcedColor : vColor;
                    if (renderMode >= 1)
                    {
                        vec3 dx = dFdx(vPosition);
                        vec3 dy = dFdy(vPosition);
                        vec3 n = normalize(cross(dx, dy));
                        vec3 keyDirection = normalize(lightDirection);
                        vec3 fillDirection = normalize(vec3(-0.80, 0.25, 0.54));
                        float key = abs(dot(n, keyDirection));
                        float fill = abs(dot(n, fillDirection));
                        float inspection = clamp(ambientStrength + 0.52 * key + 0.14 * fill, 0.0, 1.0);
                        float surfaceTone = 0.50 + 0.50 * inspection;

                        if (renderMode == 1)
                        {
                            fragColor = vec4(lightGraySurfaceColor * surfaceTone, 1.0);
                        }
                        else if (renderMode == 2)
                        {
                            vec3 weights = n * n;
                            vec3 orientationColor =
                                orientationXColor * weights.x +
                                orientationYColor * weights.y +
                                orientationZColor * weights.z;
                            fragColor = vec4(orientationColor * surfaceTone, 1.0);
                        }
                        else if (renderMode == 3)
                        {
                            vec3 viewDirection = normalize(cameraPosition - vPosition);
                            vec3 halfSum = keyDirection + viewDirection;
                            float halfLengthSquared = dot(halfSum, halfSum);
                            vec3 halfDirection = halfLengthSquared > 0.000001
                                ? halfSum * inversesqrt(halfLengthSquared)
                                : keyDirection;
                            float specular = pow(
                                clamp(abs(dot(n, halfDirection)), 0.0, 1.0),
                                42.0);
                            float facing = clamp(abs(dot(n, viewDirection)), 0.0, 1.0);
                            float fresnel = pow(1.0 - facing, 3.0);
                            vec3 diffuseMetal = surfaceBaseColor * (0.30 + 0.70 * inspection);
                            vec3 coolHighlight = vec3(0.82, 0.88, 0.94) *
                                (0.62 * specular + 0.10 * fresnel);
                            fragColor = vec4(clamp(diffuseMetal + coolHighlight, 0.0, 1.0), 1.0);
                        }
                        else
                        {
                            vec3 blueSurface = translucentSurfaceColor *
                                surfaceTone;
                            fragColor = vec4(blueSurface, baseAlpha);
                        }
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
            clipDepthBiasUniformLocation = GL.GetUniformLocation(shaderProgram, "clipDepthBias");
            cameraPositionUniformLocation = GL.GetUniformLocation(shaderProgram, "cameraPosition");
            surfaceBaseUniformLocation = GL.GetUniformLocation(shaderProgram, "surfaceBaseColor");
            lightGraySurfaceUniformLocation = GL.GetUniformLocation(shaderProgram, "lightGraySurfaceColor");
            translucentSurfaceUniformLocation = GL.GetUniformLocation(shaderProgram, "translucentSurfaceColor");
            orientationXUniformLocation = GL.GetUniformLocation(shaderProgram, "orientationXColor");
            orientationYUniformLocation = GL.GetUniformLocation(shaderProgram, "orientationYColor");
            orientationZUniformLocation = GL.GetUniformLocation(shaderProgram, "orientationZColor");
            inspectionRenderer = new InspectionRenderer(CreateShaderProgram(InspectionRenderer.VertexShader,
                InspectionRenderer.FragmentShader, InspectionRenderer.GeometryShader));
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
            if (e.Button == MouseButtons.Right)
            {
                BeginViewportRightPointer(e.Location);
            }

            if (e.Button == MouseButtons.Left &&
                glControl.Width > 0 &&
                glControl.Height > 0 &&
                OrientationWidgetPresentation.SupportsFacePicking(
                    GetOrientationWidgetMode()))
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
                if (orientationCubePress is { } cubePress)
                {
                    NumericsVector2 currentPoint = new(e.X, e.Y);
                    NumericsVector2 previousPoint = new(
                        lastPointerPosition.X,
                        lastPointerPosition.Y);
                    DpiScale dpiScale = DpiScale.FromDpi(
                        glControl.DeviceDpi,
                        glControl.DeviceDpi);
                    OrientationCubePointerMove pointerMove =
                        OrientationCubeInteraction.EvaluatePointerMove(
                            cubePress,
                            previousPoint,
                            currentPoint,
                            dpiScale);
                    lastPointerPosition = e.Location;
                    if (!pointerMove.PromoteToOrbit)
                    {
                        return;
                    }

                    orientationCubePress = null;
                    QueueCameraMotion(
                        dpiScale.DeviceDeltaToLogical(pointerMove.OrbitDeviceDelta),
                        wheelDelta: 0d);
                    return;
                }

                NumericsVector2 delta = PointerDelta(e.Location);
                lastPointerPosition = e.Location;
                QueueCameraMotion(
                    GetViewportDpiScale().DeviceDeltaToLogical(delta),
                    wheelDelta: 0d);
            }
            else if ((e.Button & (MouseButtons.Right | MouseButtons.Middle)) != MouseButtons.None)
            {
                if ((e.Button & MouseButtons.Right) != MouseButtons.None)
                {
                    ContinueViewportRightPointer(e.Location);
                    return;
                }

                PanViewportFromPointer(e.Location);
            }
        }

        private void glControl_Paint(object sender, PaintEventArgs e) => RenderViewport();

        private void RenderViewport(bool present = true)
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
            bool canDrawSelectedGeometry =
                selectedProcessingIdentity is null || loadedPart is not null;

            Matrix4 view = GetViewMatrix();
            Matrix4 projection = GetProjectionMatrix();
            Matrix4 mvp = Matrix4.Identity * view * projection;
            GL.UseProgram(shaderProgram);
            GL.UniformMatrix4(mvpUniformLocation, false, ref mvp);
            ViewportRenderPlan renderPlan = ViewportPresentationContract.CreatePlan(
                renderViewMode,
                showOverlayLines);
            RenderModeVisualProfile modeProfile = GetRenderModeVisualProfile(renderViewMode);
            GL.Uniform3(lightDirectionUniformLocation, modeProfile.LightDirection);
            GL.Uniform1(ambientUniformLocation, modeProfile.AmbientStrength);
            GL.Uniform3(cameraPositionUniformLocation, ToOpenTk(cameraState.Position));
            GL.Uniform3(surfaceBaseUniformLocation, ToOpenTk(viewportVisualPalette.SurfaceBase));
            GL.Uniform3(
                lightGraySurfaceUniformLocation,
                ToOpenTk(ViewportPresentationContract.LightGraySurface));
            GL.Uniform3(
                translucentSurfaceUniformLocation,
                ToOpenTk(viewportVisualPalette.TranslucentSurface));
            GL.Uniform3(orientationXUniformLocation, ToOpenTk(viewportVisualPalette.OrientationX));
            GL.Uniform3(orientationYUniformLocation, ToOpenTk(viewportVisualPalette.OrientationY));
            GL.Uniform3(orientationZUniformLocation, ToOpenTk(viewportVisualPalette.OrientationZ));
            GL.Uniform1(clipDepthBiasUniformLocation, 0f);
            GL.Uniform1(useForcedColorUniformLocation, 1);
            GL.Uniform3(forcedColorUniformLocation, ToOpenTk(viewportVisualPalette.SurfaceBase));

            GL.Enable(EnableCap.PolygonOffsetFill);
            GL.PolygonOffset(1.2f, 1.2f);
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            GL.Uniform1(renderModeUniformLocation, renderPlan.TriangleShaderMode);
            GL.Uniform1(baseAlphaUniformLocation, renderPlan.SurfaceAlpha);

            if (renderPlan.EnableSurfaceBlend && canDrawSelectedGeometry)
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

            if (canDrawSelectedGeometry)
            {
                meshRenderer.DrawTriangles();
            }

            if (renderPlan.EnableSurfaceBlend && canDrawSelectedGeometry)
            {
                GL.DepthMask(true);
                GL.Disable(EnableCap.Blend);
                GL.DepthFunc(DepthFunction.Less);
            }

            GL.Disable(EnableCap.PolygonOffsetFill);
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            GL.Uniform1(renderModeUniformLocation, 0);
            if (renderPlan.DrawContourOverlays && canDrawSelectedGeometry)
            {
                DrawOverlayPasses(meshRenderer);
            }

            if (canDrawSelectedGeometry &&
                renderPlan.DrawGeometryMarkings &&
                renderPlan.DrawTextMarkings)
            {
                DrawMarkingPass(meshRenderer);
            }
            if (canDrawSelectedGeometry) DrawInspection(ref mvp);
            GL.UseProgram(shaderProgram);
            GL.Uniform1(useForcedColorUniformLocation, 0);
            GL.Uniform1(baseAlphaUniformLocation, 1f);
            GL.Uniform1(clipDepthBiasUniformLocation, 0f);
            GL.BindVertexArray(0);

            GL.GetInteger(GetPName.Viewport, savedViewport);
            DevicePixelRect cubeViewport = GetOrientationCubeViewport();
            int cubeX = (int)cubeViewport.X;
            int cubeY = glControl.Height - (int)(cubeViewport.Y + cubeViewport.Height);
            int cubeWidth = (int)cubeViewport.Width;
            int cubeHeight = (int)cubeViewport.Height;
            try
            {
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
                GL.ColorMask(true, true, true, true);
                GL.Enable(EnableCap.DepthTest);
                GL.DepthFunc(DepthFunction.Less);
                GL.DepthMask(true);
                GL.Disable(EnableCap.Blend);
                GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
                GL.Uniform1(renderModeUniformLocation, 0);
                GL.Uniform1(useForcedColorUniformLocation, 0);
                GL.Uniform1(baseAlphaUniformLocation, 1f);
                GL.Uniform1(clipDepthBiasUniformLocation, 0f);
                if (GetOrientationWidgetMode() == OrientationWidgetMode.DirectionalArrows)
                {
                    renderCube.DrawDirectionalArrows();
                }
                else
                {
                    renderCube.Draw();
                }
            }
            finally
            {
                GL.BindVertexArray(0);
                GL.UseProgram(0);
                GL.Viewport(savedViewport[0], savedViewport[1], savedViewport[2], savedViewport[3]);
            }
            if (present)
            {
                glControl.SwapBuffers();
                if (inspectionInputTimestamp != 0)
                {
                    if (OverlayDebugLogger.IsEnabled)
                        OverlayDebugLogger.Write($"[DSTV-INSPECTION-PRESENT] Line={inspectionLine}; ElapsedMs={Stopwatch.GetElapsedTime(inspectionInputTimestamp).TotalMilliseconds:F2}");
                    inspectionInputTimestamp = 0;
                }
            }
            if (traceFirstViewportFrame)
            {
                traceFirstViewportFrame = false;
                OverlayDebugLogger.Write(
                    $"[DSTV-OPENGL-FIRST-FRAME] Width={glControl.Width}; Height={glControl.Height}; " +
                    $"GlError={GL.GetError()}");
            }
        }

        private void DrawOverlayPasses(RenderMesh renderer)
        {
            GL.Uniform1(renderModeUniformLocation, 0);
            GL.Uniform1(useForcedColorUniformLocation, 1);
            // The surface pass already uses polygon offset. Pulling contours forward
            // again in clip space can exceed a thin wall's real depth separation when
            // the camera is close, causing rear lines to become falsely front-visible.
            GL.Uniform1(
                clipDepthBiasUniformLocation,
                ViewportPresentationContract.SemanticLayerClipDepthBias);
            GL.DepthMask(false);
            const float obscuredAlpha = ViewportPresentationContract.HiddenContourAlpha;
            if (obscuredAlpha > 0f)
            {
                GL.Enable(EnableCap.Blend);
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                GL.Disable(EnableCap.DepthTest);
                GL.Uniform3(
                    forcedColorUniformLocation,
                    ToOpenTk(viewportVisualPalette.HiddenContour));
                GL.Uniform1(baseAlphaUniformLocation, obscuredAlpha);
                renderer.DrawLineOverlays(2.2f);
                GL.Enable(EnableCap.DepthTest);
            }

            // Strict depth testing deliberately rejects depth-equal, quantized rear
            // fragments; only contours genuinely in front of the offset surface pass.
            GL.DepthFunc(DepthFunction.Less);
            GL.Uniform3(
                forcedColorUniformLocation,
                ToOpenTk(viewportVisualPalette.SemanticContour));
            GL.Uniform1(baseAlphaUniformLocation, 1f);
            renderer.DrawLineOverlays(2.8f);
            GL.DepthMask(true);
            GL.Disable(EnableCap.Blend);
            GL.DepthFunc(DepthFunction.Less);
            GL.Uniform1(clipDepthBiasUniformLocation, 0f);
        }

        internal static DepthFunction ResolveSurfaceColorDepthFunction(bool depthPrepassCompleted) =>
            depthPrepassCompleted ? DepthFunction.Lequal : DepthFunction.Less;

        private void DrawMarkingPass(RenderMesh renderer)
        {
            GL.Uniform1(renderModeUniformLocation, 0);
            GL.Uniform1(useForcedColorUniformLocation, 1);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.DepthMask(false);

            const float hiddenAlpha = 0.36f;
            GL.Disable(EnableCap.DepthTest);
            GL.Uniform1(
                clipDepthBiasUniformLocation,
                ViewportPresentationContract.SemanticLayerClipDepthBias);
            GL.Uniform3(
                forcedColorUniformLocation,
                ToOpenTk(viewportVisualPalette.GeometryMarking));
            GL.Uniform1(baseAlphaUniformLocation, hiddenAlpha);
            renderer.DrawMarkingOverlays(2.0f);
            GL.Uniform1(
                clipDepthBiasUniformLocation,
                ViewportPresentationContract.SemanticLayerClipDepthBias);
            GL.Uniform3(
                forcedColorUniformLocation,
                ToOpenTk(viewportVisualPalette.TextMarking));
            renderer.DrawTextMarkingOverlays(2.1f);

            GL.Enable(EnableCap.DepthTest);
            GL.DepthFunc(DepthFunction.Less);
            GL.Uniform1(baseAlphaUniformLocation, 1f);
            GL.Uniform1(
                clipDepthBiasUniformLocation,
                ViewportPresentationContract.SemanticLayerClipDepthBias);
            GL.Uniform3(
                forcedColorUniformLocation,
                ToOpenTk(viewportVisualPalette.GeometryMarking));
            renderer.DrawMarkingOverlays(2.5f);
            GL.Uniform1(
                clipDepthBiasUniformLocation,
                ViewportPresentationContract.SemanticLayerClipDepthBias);
            GL.Uniform3(
                forcedColorUniformLocation,
                ToOpenTk(viewportVisualPalette.TextMarking));
            renderer.DrawTextMarkingOverlays(2.6f);

            GL.DepthMask(true);
            GL.Disable(EnableCap.Blend);
            GL.DepthFunc(DepthFunction.Less);
            GL.Uniform1(clipDepthBiasUniformLocation, 0f);
        }

        private static RenderModeVisualProfile GetRenderModeVisualProfile(ViewportRenderMode mode)
        {
            Vector3 defaultLight = new(0.45f, 0.8f, 0.35f);
            return mode switch
            {
                ViewportRenderMode.TranslucentBlue => new RenderModeVisualProfile(
                    lightDirection: new Vector3(0.28f, 0.95f, 0.22f),
                    ambientStrength: 0.38f),
                ViewportRenderMode.LightGray => new RenderModeVisualProfile(
                    lightDirection: defaultLight,
                    ambientStrength: 0.34f),
                ViewportRenderMode.ColoredFaces => new RenderModeVisualProfile(
                    lightDirection: new Vector3(0.36f, 0.92f, 0.28f),
                    ambientStrength: 0.40f),
                ViewportRenderMode.Metal => new RenderModeVisualProfile(
                    lightDirection: new Vector3(0.62f, 0.74f, 0.18f),
                    ambientStrength: 0.28f),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(mode),
                    mode,
                    "Unknown viewport render mode.")
            };
        }

        private readonly struct RenderModeVisualProfile
        {
            public RenderModeVisualProfile(
                Vector3 lightDirection,
                float ambientStrength)
            {
                LightDirection = lightDirection;
                AmbientStrength = ambientStrength;
            }

            public Vector3 LightDirection { get; }
            public float AmbientStrength { get; }
        }

        private void glControl_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                CompleteViewportRightPointer(e.Location);
                return;
            }

            if (e.Button != MouseButtons.Left) return;
            OrientationCubePointerPress? press = orientationCubePress;
            orientationCubePress = null;
            if (!OrientationWidgetPresentation.SupportsFacePicking(
                    GetOrientationWidgetMode()))
            {
                return;
            }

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
            double effectiveWheelDelta = appSettings.ReverseScrollWheel
                ? -e.Delta
                : e.Delta;
            QueueCameraMotion(NumericsVector2.Zero, effectiveWheelDelta);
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
                    ThemedDialog.Warning(this, "Screenshot Error", "Unable to capture the viewport because it has no size.");
                    return;
                }

                byte[] pixelData = new byte[checked(width * height * 4)];
                captureCleanPicture = !dstvFileReader.IncludeInPicture;
                try
                {
                    RenderViewport(present: false);
                    GL.ReadBuffer(ReadBufferMode.Back);
                    GL.ReadPixels(0, 0, width, height, OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, pixelData);
                }
                finally { captureCleanPicture = false; glControl.Invalidate(); }

                byte[] flipped = new byte[pixelData.Length];
                int stride = width * 4;
                for (int y = 0; y < height; y++)
                    System.Buffer.BlockCopy(pixelData, y * stride, flipped, (height - 1 - y) * stride, stride);

                using var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try { Marshal.Copy(flipped, 0, data.Scan0, flipped.Length); }
                finally { bitmap.UnlockBits(data); }

                DateTime timestamp = DateTime.Now;
                string screenshotFormat = ScreenshotExportSettings.TryNormalizeFormat(
                    appSettings.ScreenshotFormat,
                    out string normalizedScreenshotFormat)
                        ? normalizedScreenshotFormat
                        : ScreenshotExportSettings.DefaultFormat;
                var defaultProfile = GetScreenshotFormatProfile(screenshotFormat);
                string namingMask = ExportFileNaming.TryNormalizeScreenshotMask(
                    appSettings.ScreenshotNamingMask,
                    out string normalizedNamingMask)
                        ? normalizedNamingMask
                        : ExportFileNaming.DefaultScreenshotMask;
                string defaultBaseName = ExportFileNaming.ExpandMask(
                    namingMask,
                    selectedFilePath,
                    timestamp,
                    loadedPart?.Header ?? headerizer);
                using var saveDialog = new SaveFileDialog
                {
                    Title = "Save Screenshot",
                    Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg;*.jpeg)|*.jpg;*.jpeg|Bitmap Image (*.bmp)|*.bmp",
                    FilterIndex = defaultProfile.FilterIndex,
                    DefaultExt = defaultProfile.Extension,
                    AddExtension = true,
                    OverwritePrompt = true,
                    CheckPathExists = true,
                    RestoreDirectory = true,
                    FileName = $"{defaultBaseName}.{defaultProfile.Extension}"
                };

                if (saveDialog.ShowDialog(this) != DialogResult.OK) return;

                string extension = Path.GetExtension(saveDialog.FileName);
                if (!ScreenshotExportSettings.TryGetFormatForExtension(
                        extension,
                        out string selectedFormat))
                {
                    ThemedDialog.Warning(
                        this,
                        "Unsupported Screenshot Type",
                        "Choose a PNG (.png), JPEG (.jpg or .jpeg), or bitmap (.bmp) filename.");
                    return;
                }
                var selectedProfile = GetScreenshotFormatProfile(selectedFormat);

                bitmap.Save(saveDialog.FileName, selectedProfile.ImageFormat);
                SetStatus(
                    $"Screenshot saved ({bitmap.Width} x {bitmap.Height}): {saveDialog.FileName}");
                ThemedDialog.ToastSuccess(this, $"Screenshot saved: {Path.GetFileName(saveDialog.FileName)}");
            }
            catch (Exception ex)
            {
                ThemedDialog.Error(this, "Screenshot Error", $"Failed to capture screenshot:\n{ex.Message}");
            }
        }

        private static (string Extension, int FilterIndex, ImageFormat ImageFormat)
            GetScreenshotFormatProfile(string format) => format switch
            {
                ScreenshotExportSettings.Jpeg => ("jpg", 2, ImageFormat.Jpeg),
                ScreenshotExportSettings.Bitmap => ("bmp", 3, ImageFormat.Bmp),
                _ => ("png", 1, ImageFormat.Png)
            };

        private void EnsureGeometryBuilt()
        {
            if (meshRenderer is null)
            {
                return;
            }

            int headerSignature = CalculateHeaderSignature();
            if (loadedPart is not null)
            {
                if (headerSignature != requestedGeometryHeaderSignature &&
                    !mainFormClosing)
                {
                    QueueGeometryProcessing();
                }

                // CPU topology is produced on a worker. Paint performs only the GL upload
                // of already-prepared CPU meshes and the normal draw calls.
                ApplyPendingGeometryWork();
                return;
            }

            // A newly selected node may still be waiting for its independently scheduled
            // nominal preview. Do not flash the legacy/default profile while that short
            // worker is running; only a source-linked preview or completed result may replace
            // the current viewport.
            if (selectedProcessingIdentity is not null)
            {
                ApplyPendingGeometryWork();
                return;
            }

            if (!geometryDirty)
            {
                return;
            }

            meshRenderer.BuildProfileMesh(
                headerizer.StCodeProfile,
                headerizer.NbLength,
                headerizer.NbWebThickness,
                headerizer.NbFlangeWidth,
                headerizer.NbProfileHeight,
                headerizer.NbFlangeThickness);
            currentGeometryResult = null;
            currentCanonicalResult = null;

            lastBuiltHeaderSignature = headerSignature;
            geometryDirty = false;
            cameraFitPending = false;
            preserveCameraOnNextGeometryBuild = false;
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
                CancelPendingCameraMotion("fit new geometry");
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

        private void RebindCameraToMeshPreservingView(Mesh mesh)
        {
            if (mesh.Vertices.Count == 0)
            {
                Debug.WriteLine(
                    "[DSTV-CAMERA-REPROCESS-PRESERVE-SKIPPED] Regenerated display geometry is empty.");
                return;
            }

            try
            {
                CancelPendingCameraMotion("rebind regenerated geometry");
                SceneBounds bounds = SceneBounds.FromPoints(mesh.Vertices);
                double previousDistance = cameraState.Distance;
                cameraState = cameraController.RebindSceneBoundsPreservingView(cameraState, bounds);
                Debug.WriteLine(
                    "[DSTV-CAMERA-REPROCESS-PRESERVED] " +
                    $"DistanceBefore={previousDistance:0.###}; " +
                    $"DistanceAfter={cameraState.Distance:0.###}; " +
                    $"DistanceClamped={!previousDistance.Equals(cameraState.Distance)}; " +
                    $"Target={cameraState.TargetWorld}; " +
                    $"BoundsCenter={bounds.Center}; BoundsRadius={bounds.Radius:0.###}");
                UpdateHud();
            }
            catch (ArgumentException ex)
            {
                Debug.WriteLine(
                    $"[DSTV-CAMERA-REPROCESS-PRESERVE-SKIPPED] Invalid regenerated bounds: {ex.Message}");
            }
        }

        private void ApplyCameraUpdate(
            CameraNavigationUpdate update,
            bool updateHud = true)
        {
            CancelPendingCameraMotion("immediate camera command");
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

        private void QueueCameraMotion(
            NumericsVector2 orbitLogicalPixels,
            double wheelDelta)
        {
            cameraMotion.Queue(orbitLogicalPixels, wheelDelta);
            if (!cameraMotion.HasPending)
            {
                StopCameraMotionTimer();
                return;
            }

            if (cameraMotionTimer is null || cameraMotionTimer.Enabled)
            {
                return;
            }

            cameraMotionLastTimestamp = Stopwatch.GetTimestamp();
            cameraMotionTimer.Start();
            Debug.WriteLine(
                "[DSTV-CAMERA-MOTION-START] " +
                $"OrbitPending={cameraMotion.PendingOrbitLogicalPixels}; " +
                $"WheelPending={cameraMotion.PendingWheelDelta:0.###}");
        }

        private void CameraMotionTimer_Tick(object? sender, EventArgs e)
        {
            if (mainFormClosing || IsDisposed || Disposing)
            {
                CancelPendingCameraMotion("window closing");
                return;
            }

            long now = Stopwatch.GetTimestamp();
            double elapsedSeconds = cameraMotionLastTimestamp == 0L
                ? 0.016d
                : (now - cameraMotionLastTimestamp) / (double)Stopwatch.Frequency;
            cameraMotionLastTimestamp = now;
            elapsedSeconds = Math.Clamp(elapsedSeconds, 1d / 240d, 0.050d);

            CameraMotionStep step = cameraMotion.Consume(elapsedSeconds);
            CameraState next = cameraState;
            if (step.OrbitLogicalPixels != NumericsVector2.Zero)
            {
                CameraNavigationUpdate orbit = cameraNavigation.Orbit(
                    next,
                    step.OrbitLogicalPixels);
                EnsureViewportOnlyCameraUpdate(orbit);
                next = orbit.State;
            }

            if (step.WheelDelta != 0d)
            {
                CameraNavigationUpdate zoom = cameraNavigation.Zoom(
                    next,
                    step.WheelDelta,
                    reverseDirection: false);
                EnsureViewportOnlyCameraUpdate(zoom);
                next = zoom.State;
            }

            if (step.HasMotion)
            {
                cameraState = next;
                glControl.Invalidate();
            }

            if (!cameraMotion.HasPending)
            {
                StopCameraMotionTimer();
                UpdateHud();
                Debug.WriteLine(
                    "[DSTV-CAMERA-MOTION-SETTLED] " +
                    $"Distance={cameraState.Distance:0.###}; " +
                    $"Orientation={cameraState.Orientation.Rotation}");
            }
        }

        private static void EnsureViewportOnlyCameraUpdate(CameraNavigationUpdate update)
        {
            if (update.RequiresGeometryRebuild)
            {
                throw new InvalidOperationException(
                    "Smoothed camera input attempted to invalidate manufacturing geometry.");
            }
        }

        private void CancelPendingCameraMotion(string reason)
        {
            bool hadPending = cameraMotion.HasPending;
            cameraMotion.Clear();
            StopCameraMotionTimer();
            if (hadPending)
            {
                Debug.WriteLine($"[DSTV-CAMERA-MOTION-CANCELLED] Reason={reason}");
            }
        }

        private void StopCameraMotionTimer()
        {
            cameraMotionTimer?.Stop();
            cameraMotionLastTimestamp = 0L;
        }

        private DpiScale GetViewportDpiScale() =>
            DpiScale.FromDpi(glControl.DeviceDpi, glControl.DeviceDpi);

        private NumericsVector2 PointerDelta(Point current) =>
            new(current.X - lastPointerPosition.X, current.Y - lastPointerPosition.Y);

        private void PanViewportFromPointer(Point current)
        {
            NumericsVector2 delta = PointerDelta(current);
            lastPointerPosition = current;
            ApplyCameraUpdate(cameraNavigation.Pan(
                cameraState,
                delta,
                Math.Max(1, glControl.Height)));
        }

        private double GetViewportAspectRatio() =>
            Math.Max(1, glControl.Width) / (double)Math.Max(1, glControl.Height);

        private DevicePixelRect GetOrientationCubeViewport() =>
            OrientationCubeInteraction.CalculateViewport(
                Math.Max(1, glControl.Width),
                Math.Max(1, glControl.Height),
                appSettings.OrientationWidgetSize);

        internal OrientationWidgetMode GetOrientationWidgetMode() =>
            OrientationWidgetPresentation.TryParse(
                appSettings.RenderCubeMode,
                out OrientationWidgetMode mode)
                ? mode
                : OrientationWidgetPresentation.DefaultMode;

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
                    int arcSegments = GeometryTessellationLimits.ClampSegmentsPerCurve(
                        appSettings.FeatureArcSegments);
                    featureHash = featureHash * 23 + arcSegments.GetHashCode();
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

        private void InvalidateGeometryCache(bool fitCameraOnNextBuild = true)
        {
            geometryDirty = true;
            cameraFitPending = fitCameraOnNextBuild;
            preserveCameraOnNextGeometryBuild = !fitCameraOnNextBuild;
            lastBuiltHeaderSignature = int.MinValue;
            requestedGeometryHeaderSignature = int.MinValue;
            currentCanonicalResult = null;
            currentGeometryResult = null;
        }

        private void LogOpenGlDiagnostics()
        {
            try
            {
                var lineWidthRange = new float[2];
                GL.GetFloat(GetPName.AliasedLineWidthRange, lineWidthRange);
                GL.GetFramebufferAttachmentParameter(FramebufferTarget.DrawFramebuffer,
                    FramebufferAttachment.Depth, FramebufferParameterName.FramebufferAttachmentDepthSize, out int depthBits);
                GL.GetInteger(GetPName.ContextProfileMask, out int profileMask);
                string message =
                    "[DSTV-OPENGL-CAPABILITIES] " +
                    $"Runtime={Environment.Version}; Requested={glControl.APIVersion.ToString(2)} {glControl.Profile}; " +
                    $"ProfileMask={profileMask}; " +
                    $"Vendor={GL.GetString(StringName.Vendor)}; " +
                    $"Renderer={GL.GetString(StringName.Renderer)}; " +
                    $"Version={GL.GetString(StringName.Version)}; " +
                    $"GLSL={GL.GetString(StringName.ShadingLanguageVersion)}; " +
                    $"DepthBits={depthBits}; " +
                    $"AliasedLineWidth={lineWidthRange[0]:0.##}..{lineWidthRange[1]:0.##}";
                Debug.WriteLine(message);
                OverlayDebugLogger.Write(message);
            }
            catch (Exception exception)
            {
                string message = $"[DSTV-OPENGL-CAPABILITIES-UNAVAILABLE] {exception.Message}";
                Debug.WriteLine(message);
                OverlayDebugLogger.Write(message);
            }
        }

        private int CreateShaderProgram(string vertexSource, string fragmentSource, string? geometrySource = null)
        {
            int program = GL.CreateProgram();
            var shaders = new List<int>(3);
            try
            {
                shaders.Add(CompileShader(ShaderType.VertexShader, vertexSource));
                shaders.Add(CompileShader(ShaderType.FragmentShader, fragmentSource));
                if (geometrySource is not null) shaders.Add(CompileShader(ShaderType.GeometryShader, geometrySource));
                foreach (int shader in shaders) GL.AttachShader(program, shader);
                GL.LinkProgram(program);
                GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int status);
                if (status == 0) throw new InvalidOperationException(GL.GetProgramInfoLog(program));
                return program;
            }
            catch { GL.DeleteProgram(program); throw; }
            finally { foreach (int shader in shaders) GL.DeleteShader(shader); }
        }

        private int CompileShader(ShaderType type, string source)
        {
            int shader = GL.CreateShader(type);
            GL.ShaderSource(shader, source);
            GL.CompileShader(shader);
            GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
            if (status == 0)
            {
                string message = GL.GetShaderInfoLog(shader);
                GL.DeleteShader(shader);
                throw new InvalidOperationException($"Error compiling {type}: {message}");
            }
            return shader;
        }
    }
}
