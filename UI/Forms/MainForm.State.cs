using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
using DSTVER.Core.Diagnostics;
using DSTVER.Core.Domain;
using DSTVER.Core.Execution;
using DSTVER.Core.Export;
using DSTVER.Core.Geometry;
using DSTVER.Core.Geometry.Canonical;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
using DSTVER.Core.Rendering.Camera;
using DSTVER.Core.Status;
using DSTVER.Infrastructure.Branding;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private int shaderProgram;
        private int mvpUniformLocation = -1;
        private int renderModeUniformLocation = -1;
        private int lightDirectionUniformLocation = -1;
        private int ambientUniformLocation = -1;
        private int baseAlphaUniformLocation = -1;
        private int useForcedColorUniformLocation = -1;
        private int forcedColorUniformLocation = -1;
        private int clipDepthBiasUniformLocation = -1;
        private int cameraPositionUniformLocation = -1;
        private int surfaceBaseUniformLocation = -1;
        private int lightGraySurfaceUniformLocation = -1;
        private int translucentSurfaceUniformLocation = -1;
        private int orientationXUniformLocation = -1;
        private int orientationYUniformLocation = -1;
        private int orientationZUniformLocation = -1;
        private readonly int[] savedViewport = new int[4];
        private RenderMesh? meshRenderer;
        private RenderCube? renderCube;
        private bool geometryDirty = true;
        private int lastBuiltHeaderSignature = int.MinValue;
        private int requestedGeometryHeaderSignature = int.MinValue;
        private long geometryRequestVersion;
        private bool geometryBuildInProgress;
        private GeometryPreviewUpload? pendingGeometryPreview;
        private GeometryFinalUpload? pendingGeometryUpload;
        private readonly KeyedBackgroundWorkQueue<FileNode, GeometryWorkPayload> partProcessingQueue;
        private readonly BoundedLruCache<string, GeometryPresentationBuild> geometryBuildCache;
        private readonly ConcurrentDictionary<FileNode, GeometryProcessingPreview> geometryPreviews = new();
        private readonly ConcurrentDictionary<FileNode, GeometryPreviewWork> geometryPreviewWork = new();
        private readonly ImportWorkspaceGeneration importWorkspaceGeneration = new();
        private readonly KeyedRequestGeneration<FileNode> sourceReloadRequests = new();
        private readonly KeyedBatchProgressLedger<FileNode> partBatchProgress = new();
        private bool mainFormClosing;
        private string activePartBatchStage = "Processing imported parts";
        private string activePartBatchMessage = "Background processing";
        private string activePartBatchCompletion = "Import processing";
        private bool glInitialized;
        private bool traceFirstViewportFrame;
        private bool cameraFitPending = true;
        private bool preserveCameraOnNextGeometryBuild;
        private readonly CameraController cameraController;
        private readonly CameraNavigationAdapter cameraNavigation;
        private readonly CameraMotionAccumulator cameraMotion = new();
        private System.Windows.Forms.Timer? cameraMotionTimer;
        private long cameraMotionLastTimestamp;
        private CameraState cameraState;
        private Point lastPointerPosition;
        private OrientationCubePointerPress? orientationCubePress;

        private string selectedFilePath = string.Empty;
        private string? selectedProcessingIdentity;
        private string appConfigPath = string.Empty;
        private AppSettings appSettings;
        private ThemePalette palette;
        private ViewportVisualPalette viewportVisualPalette;
        private Headerizer headerizer;
        private DstvParseResult? currentParseResult;
        private DstvPartModel? loadedPart;
        private CanonicalSolidBuildResult? currentCanonicalResult;
        private GeometryBuildResult? currentGeometryResult;
        private DocumentStatusResult? currentDocumentStatus;
        private string? documentProcessingStateOverride;
        private readonly DocumentStatusEvaluator documentStatusEvaluator = new();
        private readonly PreviewExportService previewExportService = new();
        private readonly CanonicalEngineRegistry canonicalEngineRegistry = CanonicalEngineRegistry.BetaDefault;
        private bool previewExportInProgress;
        private CancellationTokenSource? previewExportCancellation;
        private ViewportRenderMode renderViewMode = ViewportRenderMode.TranslucentBlue;
        private bool showOverlayLines = true;

        private readonly Dictionary<string, UiCommand> commands = new();
        private readonly List<string> commandOrder = new();

        public MainForm()
        {
            partProcessingQueue = new KeyedBackgroundWorkQueue<FileNode, GeometryWorkPayload>(
                maximumConcurrency: 1);
            partProcessingQueue.StateChanged += HandlePartProcessingStateChanged;
            geometryBuildCache = new BoundedLruCache<string, GeometryPresentationBuild>(
                maximumItemCount: 64,
                maximumByteWeight: 768L * 1024L * 1024L,
                onEvicted: LogGeometryCacheEviction,
                comparer: StringComparer.Ordinal);
            cameraController = new CameraController();
            cameraNavigation = new CameraNavigationAdapter(cameraController);
            appSettings = new AppSettings();
            palette = ThemeManager.GetPalette(appSettings);
            viewportVisualPalette = ViewportVisualContract.ForTheme(
                palette.Mode == ThemeMode.Dark
                    ? ViewportTheme.Dark
                    : ViewportTheme.Light);
            cameraState = cameraController.CreateFitted(
                SceneBounds.Create(
                    new System.Numerics.Vector3(-0.5f),
                    new System.Numerics.Vector3(0.5f)),
                aspectRatio: 1d);
            InitializeComponent();
            InitializeSourceInspection();
            statusBar.ActionRequested += () => ShowImportedPart();
            cameraMotionTimer = new System.Windows.Forms.Timer(components!)
            {
                Interval = 16
            };
            cameraMotionTimer.Tick += CameraMotionTimer_Tick;
            BrandIconProvider.ApplyWindowIcon(this);
            headerizer = new Headerizer();
            InitializeCommands();
            InitializeProjectExplorerInteractions();
            InitializeWorkspacePartView();
            InitializeWorkspacePartStatusPresentation();
            InitializeViewportContextMenu();
            BuildCommandStrip();
            NativeWindowTheme.TrackSystemTheme(this, () => appSettings, ApplyAppTheme);
        }

    }
}
