using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;
using DSTVER.Core.Rendering;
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
        private int viewportDragUniformLocation = -1;
        private int renderModeUniformLocation = -1;
        private int lightDirectionUniformLocation = -1;
        private int ambientUniformLocation = -1;
        private int baseAlphaUniformLocation = -1;
        private int useForcedColorUniformLocation = -1;
        private int forcedColorUniformLocation = -1;
        private readonly int[] savedViewport = new int[4];
        private RenderMesh? meshRenderer;
        private RenderCube? renderCube;
        private bool geometryDirty = true;
        private int lastBuiltHeaderSignature = int.MinValue;
        private Rectangle viewport;
        private Matrix4 projectionMatrix;
        private bool glInitialized;

        private const float DefaultCameraZoom = 500.0f;
        private const float MinCameraZoom = 10.0f;
        private const float MaxCameraZoom = 10000.0f;

        private float cameraAngleX = 45.0f;
        private float cameraAngleY = 30.0f;
        private float cameraZoom = DefaultCameraZoom;
        private Vector3 targetPosition = new(0, 0, 0);
        private Vector2 viewportDragOffset = new(0, 0);
        private Vector3 lastIntersection = new();
        private Vector2 lastLeftMousePos = new();
        private Vector2 lastMiddleMousePos = new();

        private string selectedFilePath = string.Empty;
        private string appConfigPath = string.Empty;
        private AppSettings appSettings;
        private ThemePalette palette;
        private Headerizer headerizer;
        private DstvParseResult? currentParseResult;
        private DstvPartModel? loadedPart;
        private GeometryBuildResult? currentGeometryResult;
        private DocumentStatusResult? currentDocumentStatus;
        private readonly DocumentStatusEvaluator documentStatusEvaluator = new();
        private bool hasValidPartData;
        private RenderViewMode renderViewMode = RenderViewMode.XRay;
        private bool showOverlayLines = true;

        private readonly Dictionary<string, UiCommand> commands = new();
        private readonly List<string> commandOrder = new();

        private enum RenderViewMode
        {
            Shaded,
            Flat,
            Colorful,
            Wireframe,
            XRay,
            Studio
        }

        public MainForm()
        {
            InitializeComponent();
            BrandIconProvider.ApplyWindowIcon(this);
            headerizer = new Headerizer();
            appSettings = new AppSettings();
            palette = ThemeManager.GetPalette(appSettings);
            InitializeCommands();
            BuildCommandStrip();
        }

    }
}
