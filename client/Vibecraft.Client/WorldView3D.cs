using System.Text.Json;
using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client;

/// <summary>
/// Godot 3D presentation layer for the simulation. Gameplay stays on the 2D match
/// plane; this node renders top-down orthographic 3D terrain, imported original
/// glTF resource/unit/building models, and procedural fallbacks.
/// </summary>
public partial class WorldView3D : Node2D
{
    public const int RenderStageZIndex = -10;
    private static readonly Vector2 WorldMapOrigin = new(0f, 0f);
    private static readonly Vector2 WorldMapSize = new(1280f, 720f);
    public const float DefaultYawDegrees = 45f;
    private const float DefaultPitchDegrees = -35.264f;
    private readonly IReadOnlyList<Color> _palette;
    private readonly Dictionary<string, StandardMaterial3D> _materials = new();
    private readonly Dictionary<string, Node3D?> _gltfTemplates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _modelFilesById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UnitModelBounds> _modelBoundsById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UnitModelBounds> _buildingBoundsByType = new(StringComparer.Ordinal);
    private bool _modelBoundsLoaded;
    private bool _knownModelsPreloaded;
    private readonly HashSet<int> _visibleEnemyScratch = new();
    private readonly HashSet<int> _aliveIdScratch = new();
    private readonly List<int> _removeIdScratch = new();
    private readonly HashSet<string> _aliveStringScratch = new(StringComparer.Ordinal);
    private readonly List<string> _removeStringScratch = new();
    private readonly HashSet<int> _projectileAliveScratch = new();
    private readonly List<MatchUnit> _rorghUnitScratch = new();
    private bool _latticeHasContent;
    private int _latticeLastTick = -1;
    private MatchSimulation? _latticeLastMatch;
    private MatchSimulation? _lastSyncedMatch;
    private MatchObservation? _lastSyncedObservation;
    private int _lastSyncedTick = -1;
    private bool[]? _fogVisibilityScratch;
    private bool _fogNeedsFullUpdate = true;
    private int _animationFrame;
    private double _detailDelta;
    private string? _assetRoot;
    private readonly Dictionary<int, Node3D> _resourceViews = new();
    private readonly Dictionary<int, ResourceView> _resourceAnimated = new();
    private readonly Dictionary<int, BatchedResourceState> _batchedResourceStates = new();
    private readonly Dictionary<int, BuildingView> _buildingViews = new();
    private readonly Dictionary<int, UnitView> _unitViews = new();
    private readonly Dictionary<string, BatchModelTemplate?> _batchTemplates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UnitBatchRuntime> _unitBatches = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BuildingBatchRuntime> _buildingBatches = new(StringComparer.Ordinal);
    private MultiMeshInstance3D? _standardSharedNode;
    private MultiMeshInstance3D? _standardOwnerStripNode;
    private MultiMeshInstance3D? _standardBannerNode;
    private MultiMesh? _standardSharedMultiMesh;
    private MultiMesh? _standardOwnerStripMultiMesh;
    private MultiMesh? _standardBannerMultiMesh;
    private ArrayMesh? _standardSharedMesh;
    private BoxMesh? _standardOwnerStripMesh;
    private BoxMesh? _standardBannerMesh;
    private StandardMaterial3D? _standardOwnerMaterial;
    private int _standardBatchCapacity;
    private MeshInstance3D? _destructibleBatchNode;
    private int _destructibleBatchAliveCount = -1;
    private MeshInstance3D? _watchtowerStaticNode;
    private MultiMeshInstance3D? _watchtowerRingANode;
    private MultiMeshInstance3D? _watchtowerRingBNode;
    private MultiMesh? _watchtowerRingAMultiMesh;
    private MultiMesh? _watchtowerRingBMultiMesh;
    private int _watchtowerBatchCapacity;
    private float _watchtowerSpinAngle;
    private bool _watchtowerStaticBuilt;
    private MultiMeshInstance3D? _contactShadowBatchNode;
    private MultiMesh? _contactShadowMultiMesh;
    private int _contactShadowBatchCapacity;
    private static readonly Aabb WorldBatchAabb = new(new Vector3(-16f, -8f, -16f), new Vector3(160f, 24f, 160f));
    private static readonly Basis ContactShadowBasis = Basis.FromEuler(new Vector3(-MathF.PI * 0.5f, 0f, 0f));
    private readonly Dictionary<int, StandardView> _standardViews = new();
    private readonly Dictionary<int, ProjectileView> _projectileViews = new();
    private readonly Dictionary<string, ProjectileBatchRuntime> _projectileBatches = new(StringComparer.Ordinal);
    private readonly Dictionary<int, SuppressionView> _suppressionViews = new();
    private readonly Dictionary<int, ProcessionFieldView> _processionFieldViews = new();
    private readonly Dictionary<string, WatchtowerView> _watchtowerViews = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Node3D> _destructibleViews = new();
    private readonly List<EffectDisc> _effectDiscs = new();
    private readonly List<EffectFlash> _effectFlashes = new();
    private MultiMeshInstance3D? _flashBatchNode;
    private MultiMesh? _flashBatchMultiMesh;
    private ShaderMaterial? _flashBatchMaterial;
    private int _flashBatchCapacity;
    private Vector3[]? _flashTransformBuffer;
    private Color[]? _flashColorBuffer;
    private readonly Dictionary<(AuraPattern Pattern, int RadiusKey), Stack<PooledAuraDisc>> _effectDiscPools = new();
    private readonly Dictionary<int, double> _nextMuzzleFx = new();
    private readonly Dictionary<Color, StandardMaterial3D> _trailMaterials = new();

    private SubViewportContainer? _container;
    private SubViewport? _viewport;
    private Viewport? _rootViewport;
    private Node3D? _root;
    private Node3D? _terrainRoot;
    private Node3D? _editorObjectsRoot;
    private readonly List<ResourceView> _editorResourceViews = new();
    private readonly List<WatchtowerView> _editorWatchtowers = new();
    private readonly Dictionary<string, Node3D> _editorUnitPreviews = new(StringComparer.Ordinal);
    private string? _editorPovExcludedId;
    private Camera3D? _camera;
    private Camera3D? _cineCamera;
    private SubViewportContainer? _pipContainer;
    private SubViewport? _pipViewport;
    private Camera3D? _pipCamera;
    private readonly CameraDirector _cameraDirector = new();
    private Vec2 _requestedCameraCenter;
    private float _requestedCellSize = 26f;
    private PlayerCameraState? _capturedPlayerCameraState;
    private int _povExcludedUnitId = -1;
    private bool _povExclusionApplied;
    private bool _fogIgnoreOverride;
    private bool _cinematicCameraModeInitialized;
    private readonly List<ShaderMaterial> _atmosphereMaterials = new();
    private readonly Dictionary<int, float> _cameraSmoothedYaw = new();
    private readonly Dictionary<int, ConstructionVisualState> _constructionVisuals = new();
    private float _atmosphereQuietIntensity;
    private float _atmosphereQuietTarget;
    private Vector3 _atmosphereTint = Vector3.One;
    private Vector3 _atmosphereTintTarget = Vector3.One;
    private float _atmosphereTintStrength;
    private float _atmosphereTintStrengthTarget;
    private float _atmosphereFogOverride;
    private float _atmosphereFogOverrideTarget;
    private Vector4[] _quietZoneCenters = new Vector4[8];
    private Vector4[] _quietZoneRadii = new Vector4[8];
    private int _activeQuietZoneCount;
    private int _narrativePropCount;
    private bool _cinematicLocked;
    private AccessibilitySettings _cameraSettings = AccessibilitySettings.Default;
    private ImageTexture? _fogTexture;
    private TerrainField? _terrainField;
    private ImageTexture? _terrainMaskTexture;
    private ImageTexture? _terrainHeightTexture;
    private byte[]? _terrainMaskPixels;
    private int _terrainMaskWidth;
    private int _terrainMaskHeight;
    private Image? _fogImage;
    private byte[]? _fogPixels;
    private int _fogGridWidth;
    private int _fogGridHeight;
    private float[]? _fogDisplay;
    private bool[]? _fogExploredScratch;
    private BiomeLook _biome = WorldShaders.LookFor(null);
    private QuadMesh? _contactShadowMesh;
    private ShaderMaterial? _contactShadowMaterial;
    private SphereMesh? _flashMesh;
    private readonly Dictionary<AuraPattern, ImageTexture> _patternTextures = new();
    private int _fogLastTick = -1;
    private MatchCatalog? _catalog;
    private MatchSimulation? _match;
    private TerrainGrid? _grid;
    private float _time;
    private bool _cameraCalibrated;
    private float _calibratedSize;
    private float _calibratedCellSize;
    private float _projXX, _projXY, _projXZ, _projXO;
    private float _projYX, _projYY, _projYZ, _projYO;
    private bool _projectionValid;
    private float _yawDegrees;
    private bool _spectator;
    private int? _spectatorPerspectivePlayerId;
    private int _localPlayerId;
    private ImmediateMesh? _latticeMesh;
    private StandardMaterial3D? _latticeMaterial;

    public WorldView3D(IReadOnlyList<Color> palette)
    {
        _palette = palette;
    }

    public void SetAssetRoot(string? assetRoot)
    {
        FreeImportedModelTemplates();
        _assetRoot = assetRoot;
        _modelBoundsLoaded = false;
        _knownModelsPreloaded = false;
        _modelBoundsById.Clear();
        _buildingBoundsByType.Clear();
        LoadModelBoundsFromManifest();
    }

    // Reviewed visual scales for the imported unit models (authored ~2.0-2.5 world units tall).
    // Workers are intentionally smaller so earthans.artisan lands near 2/3 of a standard
    // banner_guard silhouette (2.09 * 0.36 = 0.75 vs 2.47 * 0.48 = 1.19, ratio ~0.63).
    private static readonly IReadOnlyDictionary<string, float> ReviewedUnitVisualScales =
        new Dictionary<string, float>(StringComparer.Ordinal)
        {
            // Earthans
            ["earthans.artisan"] = 0.36f,
            ["earthans.augur"] = 0.46f,
            ["earthans.banner_guard"] = 0.48f,
            ["earthans.censor"] = 0.46f,
            ["earthans.dragon_cannon"] = 0.58f,
            ["earthans.dragon_junk"] = 0.68f,
            ["earthans.firecart"] = 0.52f,
            ["earthans.jade_ox"] = 0.56f,
            ["earthans.repeater_crossbow"] = 0.46f,
            ["earthans.sky_kite"] = 0.46f,
            ["earthans.sky_lantern"] = 0.56f,
            // Choir
            ["choir.blastcap_beetle"] = 0.42f,
            ["choir.chorister"] = 0.46f,
            ["choir.forager"] = 0.36f,
            ["choir.hornet_cloud"] = 0.40f,
            ["choir.mammoth"] = 0.62f,
            ["choir.quillback"] = 0.48f,
            ["choir.rootweaver"] = 0.46f,
            ["choir.scythe_mantis"] = 0.46f,
            ["choir.skyherd"] = 0.56f,
            ["choir.spitter"] = 0.46f,
            ["choir.storm_owl"] = 0.48f,
            ["choir.tide_serpent"] = 0.46f,
            ["choir.wolfpack"] = 0.40f,
            // Rorgh
            ["rorgh.cantor"] = 0.46f,
            ["rorgh.censer"] = 0.54f,
            ["rorgh.chanter"] = 0.50f,
            ["rorgh.herald"] = 0.48f,
            ["rorgh.hymn"] = 0.54f,
            ["rorgh.pilgrim"] = 0.36f,
            ["rorgh.seraph"] = 0.50f,
            ["rorgh.shepherd"] = 0.56f,
            ["rorgh.visitor"] = 0.42f,
            ["rorgh.weaver"] = 0.58f,
            ["rorgh.willbearer"] = 0.48f,
            // Unwritten
            ["unwritten.draft_golem"] = 0.58f,
            ["unwritten.draughtsman"] = 0.36f,
            ["unwritten.eraser"] = 0.46f,
            ["unwritten.marginal"] = 0.42f,
            ["unwritten.palewing"] = 0.48f,
            ["unwritten.redactor"] = 0.46f,
            ["unwritten.revisionist"] = 0.54f,
            ["unwritten.skirmisher"] = 0.46f,
            ["unwritten.skyfold"] = 0.56f,
            ["unwritten.surveyor"] = 0.42f,
            ["unwritten.treatise"] = 0.70f
        };

    public float UnitVisualScale(UnitDefinition definition)
    {
        if (!string.IsNullOrWhiteSpace(definition.Id) &&
            ReviewedUnitVisualScales.TryGetValue(definition.Id, out var reviewed))
        {
            return reviewed;
        }

        return FallbackUnitVisualScale(definition);
    }

    private static float FallbackUnitVisualScale(UnitDefinition definition)
    {
        if (definition.IsWorker)
        {
            return 0.36f;
        }

        var role = definition.Role ?? string.Empty;
        switch (definition.MovementClass)
        {
            case MovementClass.Air:
                return Math.Clamp(
                    0.38f + definition.Mass * 0.032f + MathF.Max(0f, definition.Radius - 0.3f) * 0.18f,
                    0.40f,
                    0.70f);
            case MovementClass.Hover:
                return Math.Clamp(0.42f + definition.Mass * 0.028f, 0.42f, 0.58f);
            case MovementClass.Aquatic:
                return 0.46f;
        }

        if (role.Contains("capital", StringComparison.OrdinalIgnoreCase) ||
            role.Contains("massive", StringComparison.OrdinalIgnoreCase) ||
            definition.Mass >= 8f)
        {
            return 0.62f;
        }

        if (role.Contains("heavy", StringComparison.OrdinalIgnoreCase) ||
            role.Contains("siege", StringComparison.OrdinalIgnoreCase) ||
            definition.Mass >= 4f)
        {
            return 0.56f;
        }

        return Math.Clamp(0.44f + definition.Mass * 0.015f, 0.42f, 0.62f);
    }

    public float UnitHeadTopHeight(MatchUnit unit)
    {
        var definition = unit.Definition;
        var offset = UnitHeightOffset(definition.MovementClass);
        if (TryGetUnitModelBounds(unit.TypeId, out var bounds))
        {
            return offset + bounds.MaxHeight * UnitVisualScale(definition);
        }

        // Procedural fallback models are not scaled by UnitVisualScale, so use
        // unscaled movement-class defaults for their silhouettes.
        return offset + definition.MovementClass switch
        {
            MovementClass.Air => 1.05f,
            MovementClass.Hover => 0.85f,
            MovementClass.Aquatic => 0.50f,
            MovementClass.Wading => 1.10f,
            _ => 1.25f
        };
    }

    public float UnitGroundRadius(MatchUnit unit)
    {
        var definition = unit.Definition;
        var scale = UnitVisualScale(definition);
        var footprintRadius = TryGetUnitModelBounds(unit.TypeId, out var bounds)
            ? bounds.FootprintRadius * scale
            : definition.Radius * 1.45f;
        var radius = MathF.Max(definition.Radius * 1.15f, footprintRadius * 1.05f) + 0.04f;
        return MathF.Max(radius, 0.22f);
    }

    public float BuildingTopHeight(MatchBuilding building)
    {
        if (_buildingBoundsByType.TryGetValue(building.TypeId, out var bounds))
        {
            return MathF.Max(bounds.MaxHeight, 0.35f);
        }

        return building.Definition.Role switch
        {
            BuildingRole.Headquarters => 2.4f,
            BuildingRole.Production => 1.8f,
            BuildingRole.Supply => 1.35f,
            BuildingRole.Hearthtap => 1.55f,
            BuildingRole.Tech => 1.95f,
            _ => 1.65f
        };
    }

    public float BuildingGroundRadius(MatchBuilding building)
    {
        var footprintRadius = _buildingBoundsByType.TryGetValue(building.TypeId, out var bounds)
            ? bounds.FootprintRadius
            : building.Radius * 1.15f;
        return MathF.Max(building.Radius * 1.05f, footprintRadius * 1.04f) + 0.04f;
    }

    private void CacheBuildingBounds(string typeId, Node3D root)
    {
        if (_buildingBoundsByType.ContainsKey(typeId))
        {
            return;
        }

        var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        var any = false;

        void Visit(Node node, Transform3D parentTransform)
        {
            var transform = parentTransform;
            if (node is Node3D node3D)
            {
                transform = parentTransform * node3D.Transform;
            }

            if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
            {
                var aabb = meshInstance.Mesh.GetAabb();
                for (var corner = 0; corner < 8; corner++)
                {
                    var local = aabb.Position + new Vector3(
                        (corner & 1) != 0 ? aabb.Size.X : 0f,
                        (corner & 2) != 0 ? aabb.Size.Y : 0f,
                        (corner & 4) != 0 ? aabb.Size.Z : 0f);
                    var point = transform * local;
                    min = new Vector3(MathF.Min(min.X, point.X), MathF.Min(min.Y, point.Y), MathF.Min(min.Z, point.Z));
                    max = new Vector3(MathF.Max(max.X, point.X), MathF.Max(max.Y, point.Y), MathF.Max(max.Z, point.Z));
                    any = true;
                }
            }

            foreach (var child in node.GetChildren())
            {
                Visit(child, transform);
            }
        }

        foreach (var child in root.GetChildren())
        {
            Visit(child, Transform3D.Identity);
        }

        if (!any || !float.IsFinite(max.Y) || max.Y <= 0.1f)
        {
            return;
        }

        var footprint = MathF.Max(MathF.Max(MathF.Abs(min.X), MathF.Abs(max.X)), MathF.Max(MathF.Abs(min.Z), MathF.Abs(max.Z)));
        if (!float.IsFinite(footprint) || footprint <= 0.05f)
        {
            footprint = 0.5f;
        }

        _buildingBoundsByType[typeId] = new UnitModelBounds(max.Y, footprint);
    }

    private static float UnitHeightOffset(MovementClass movementClass) => movementClass switch
    {
        MovementClass.Air => 0.62f,
        MovementClass.Hover => 0.20f,
        _ => 0f
    };

    private void EnsureModelBoundsLoaded()
    {
        if (!_modelBoundsLoaded)
        {
            LoadModelBoundsFromManifest();
        }
    }

    private bool TryGetUnitModelBounds(string typeId, out UnitModelBounds bounds)
    {
        EnsureModelBoundsLoaded();
        return _modelBoundsById.TryGetValue(typeId, out bounds);
    }

    private void LoadModelBoundsFromManifest()
    {
        _modelBoundsById.Clear();
        _modelBoundsLoaded = true;
        if (string.IsNullOrWhiteSpace(_assetRoot))
        {
            return;
        }

        var manifestPath = Path.Combine(_assetRoot, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (!document.RootElement.TryGetProperty("models", out var models) ||
                models.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var entry in models.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object ||
                    !entry.TryGetProperty("kind", out var kindElement) ||
                    kindElement.ValueKind != JsonValueKind.String ||
                    kindElement.GetString() != "unit" ||
                    !entry.TryGetProperty("gameId", out var gameIdElement) ||
                    gameIdElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var gameId = gameIdElement.GetString();
                if (string.IsNullOrWhiteSpace(gameId) ||
                    !entry.TryGetProperty("bounds", out var boundsElement) ||
                    boundsElement.ValueKind != JsonValueKind.Object ||
                    !boundsElement.TryGetProperty("max", out var maxElement) ||
                    !TryReadVector3(maxElement, out _, out var maxHeight, out _) ||
                    !boundsElement.TryGetProperty("size", out var sizeElement) ||
                    !TryReadVector3(sizeElement, out var sizeX, out var sizeY, out var sizeZ))
                {
                    continue;
                }

                var footprintRadius = MathF.Max(sizeX, sizeZ) * 0.5f;
                if (!float.IsFinite(maxHeight) || maxHeight <= 0.05f ||
                    !float.IsFinite(footprintRadius) || footprintRadius <= 0.01f)
                {
                    continue;
                }

                _modelBoundsById[gameId] = new UnitModelBounds(maxHeight, footprintRadius, sizeY > 0.05f ? sizeY : maxHeight);
            }
        }
        catch
        {
            // Missing or partially written manifests fall back to movement-class defaults.
        }
    }

    private static bool TryReadVector3(JsonElement element, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() < 3)
        {
            return false;
        }

        var xElement = element[0];
        var yElement = element[1];
        var zElement = element[2];
        if (xElement.ValueKind != JsonValueKind.Number ||
            yElement.ValueKind != JsonValueKind.Number ||
            zElement.ValueKind != JsonValueKind.Number)
        {
            return false;
        }

        x = (float)xElement.GetDouble();
        y = (float)yElement.GetDouble();
        z = (float)zElement.GetDouble();
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
    }

    public override void _ExitTree()
    {
        if (_rootViewport is not null && IsInstanceValid(_rootViewport))
        {
            _rootViewport.SizeChanged -= UpdateRenderStageResolution;
        }
        _rootViewport = null;

        // Template scenes are not parented into the tree, so release their native
        // nodes explicitly before the engine tears down to avoid unsafe-ref
        // finalizers racing shutdown (notably in headless --quit-after runs).
        FreeImportedModelTemplates();
        _materials.Clear();
        _batchedResourceStates.Clear();
        _batchTemplates.Clear();
        _unitBatches.Clear();
        _buildingBatches.Clear();
        _standardSharedNode = null;
        _standardOwnerStripNode = null;
        _standardBannerNode = null;
        _standardSharedMultiMesh = null;
        _standardOwnerStripMultiMesh = null;
        _standardBannerMultiMesh = null;
        _standardSharedMesh = null;
        _standardOwnerStripMesh = null;
        _standardBannerMesh = null;
        _standardOwnerMaterial = null;
        _standardBatchCapacity = 0;
        _destructibleBatchNode = null;
        _destructibleBatchAliveCount = -1;
        _watchtowerStaticNode = null;
        _watchtowerRingANode = null;
        _watchtowerRingBNode = null;
        _watchtowerRingAMultiMesh = null;
        _watchtowerRingBMultiMesh = null;
        _watchtowerBatchCapacity = 0;
        _watchtowerSpinAngle = 0f;
        _watchtowerStaticBuilt = false;
        _lastSyncedMatch = null;
        _lastSyncedObservation = null;
        _lastSyncedTick = -1;
        _latticeLastMatch = null;
        _latticeLastTick = -1;
        _contactShadowBatchNode = null;
        _contactShadowMultiMesh = null;
        _projectileBatches.Clear();
        _patternTextures.Clear();
        _trailMaterials.Clear();
        _effectFlashes.Clear();
        _flashBatchNode = null;
        _flashBatchMultiMesh = null;
        _flashBatchCapacity = 0;
        _flashTransformBuffer = null;
        _flashColorBuffer = null;
        _flashMesh = null;
        _latticeMesh = null;
        _latticeMaterial = null;
        _fogTexture = null;
        _terrainField = null;
        _terrainMaskTexture = null;
        _terrainHeightTexture = null;
        _terrainMaskPixels = null;
        _fogImage = null;
        _cineCamera = null;
        _pipContainer = null;
        _pipViewport = null;
        _pipCamera = null;
        _atmosphereMaterials.Clear();
        _constructionVisuals.Clear();
        _cameraSmoothedYaw.Clear();
        _fogPixels = null;
        _fogDisplay = null;
        _fogExploredScratch = null;
        _contactShadowMesh = null;
        _contactShadowMaterial = null;
        _root = null;
        _container = null;
        _viewport = null;
        _camera = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private void FreeImportedModelTemplates()
    {
        foreach (var template in _gltfTemplates.Values)
        {
            if (template is not null && IsInstanceValid(template))
            {
                template.Free();
            }
        }

        _gltfTemplates.Clear();
        _modelFilesById.Clear();
        _batchTemplates.Clear();
        _unitBatches.Clear();
        BatchMaterials.ResetCaches();
    }

    public int ImportedModelCount => _gltfTemplates.Values.Count(template => template is not null);

    public Vector2I RenderStageLogicalSize => _viewport?.Size2DOverride ?? Vector2I.Zero;

    public Vector2I RenderStagePixelSize => _viewport?.Size ?? Vector2I.Zero;

    public Viewport.Msaa RenderStageMsaa => _viewport?.Msaa3D ?? Viewport.Msaa.Disabled;

    /// <summary>True when the perspective cinematic camera is the active 3D camera (Director's Mode / preview).</summary>
    public bool IsPerspectiveCameraCurrent => _cineCamera?.Current == true;

    /// <summary>Captures the live 3D RenderStage (without editor/HUD controls) as a PNG-ready image.</summary>
    public Image? CaptureStageImage()
    {
        try
        {
            if (_viewport is null || DisplayServer.GetName() == "headless")
            {
                return null;
            }

            var texture = _viewport.GetTexture();
            var image = texture?.GetImage();
            if (image is null || image.GetWidth() <= 0 || image.GetHeight() <= 0)
            {
                return null;
            }

            return image;
        }
        catch
        {
            return null;
        }
    }

    public void GetImportedModelTextureMipmapStats(out int textureCount, out int mipmappedCount)
    {
        textureCount = 0;
        mipmappedCount = 0;
        foreach (var template in _gltfTemplates.Values)
        {
            if (template is null || !IsInstanceValid(template))
            {
                continue;
            }

            RuntimeGltf.CountTextureMipmaps(template, out var templateTextures, out var templateMipmapped);
            textureCount += templateTextures;
            mipmappedCount += templateMipmapped;
        }
    }

    public int AnimatedModelCount => _gltfTemplates.Values.Count(template =>
        template is not null &&
        template.FindChild("AnimationPlayer", recursive: true, owned: false) is AnimationPlayer player &&
        player.HasAnimation("idle") && player.HasAnimation("move") &&
        player.HasAnimation("attack") && player.HasAnimation("cast") && player.HasAnimation("death"));

    public int PreloadKnownImportedModels()
    {
        EnsureModelBoundsLoaded();
        var files = new List<string>();
        _modelFilesById.Clear();
        if (!string.IsNullOrWhiteSpace(_assetRoot))
        {
            var manifestPath = Path.Combine(_assetRoot, "manifest.json");
            if (File.Exists(manifestPath))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    if (document.RootElement.TryGetProperty("models", out var models) &&
                        models.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var entry in models.EnumerateArray())
                        {
                            if (entry.ValueKind == JsonValueKind.Object &&
                                entry.TryGetProperty("file", out var fileElement) &&
                                fileElement.ValueKind == JsonValueKind.String &&
                                !string.IsNullOrWhiteSpace(fileElement.GetString()))
                            {
                                var file = fileElement.GetString()!;
                                if (file.StartsWith("models/", StringComparison.Ordinal))
                                {
                                    file = file["models/".Length..];
                                }

                                files.Add(file);
                                RecordModelFileMapping(entry, file);
                            }
                        }
                    }
                }
                catch
                {
                    // Fall through to the built-in list below.
                }
            }
        }

        if (files.Count == 0)
        {
            files.AddRange(new[]
            {
                "loam_bed.gltf",
                "hearthwell.gltf",
                "units/earthans_artisan.gltf",
                "units/choir_forager.gltf",
                "units/rorgh_pilgrim.gltf",
                "units/unwritten_draughtsman.gltf",
                "buildings/earthans_chancery.gltf",
                "buildings/choir_hearthroot.gltf",
                "buildings/rorgh_reliquary.gltf",
                "buildings/unwritten_scriptorium.gltf"
            });
        }

        foreach (var file in files)
        {
            TryGetImportedModelTemplate(file);
        }

        _knownModelsPreloaded = true;
        return ImportedModelCount;
    }

    public void EnsureCreated()
    {
        if (_container is not null)
        {
            return;
        }

        _container = new SubViewportContainer
        {
            Position = WorldMapOrigin,
            Size = WorldMapSize,
            Stretch = false,
            StretchShrink = 1,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = RenderStageZIndex
        };
        AddChild(_container);

        _viewport = new SubViewport
        {
            Size = new Vector2I((int)WorldMapSize.X, (int)WorldMapSize.Y),
            Size2DOverride = new Vector2I((int)WorldMapSize.X, (int)WorldMapSize.Y),
            Size2DOverrideStretch = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false
        };
        _container.AddChild(_viewport);

        HookRootViewport();
        UpdateRenderStageResolution();
    }

    private void HookRootViewport()
    {
        if (!IsInsideTree())
        {
            return;
        }

        var viewport = GetViewport();
        if (ReferenceEquals(_rootViewport, viewport))
        {
            return;
        }

        if (_rootViewport is not null && IsInstanceValid(_rootViewport))
        {
            _rootViewport.SizeChanged -= UpdateRenderStageResolution;
        }

        _rootViewport = viewport;
        if (_rootViewport is not null)
        {
            _rootViewport.SizeChanged += UpdateRenderStageResolution;
        }
    }

    private void UpdateRenderStageResolution()
    {
        if (_viewport is null || _container is null)
        {
            return;
        }

        RenderStage.ApplyResolution(
            _viewport,
            _container,
            WorldMapSize,
            RenderStage.RenderPixelScale(this));
    }

    public void SetWorldVisible(bool visible)
    {
        if (_container is not null)
        {
            _container.Visible = visible;
        }
    }

    public void SetSpectatorPerspective(int? playerId)
    {
        if (_spectatorPerspectivePlayerId == playerId)
        {
            return;
        }

        _spectatorPerspectivePlayerId = playerId;
        if (_fogExploredScratch is not null)
        {
            Array.Clear(_fogExploredScratch);
        }
        _fogNeedsFullUpdate = true;
        _fogLastTick = -1;
        _lastSyncedTick = -1;
    }

    public int? SpectatorPerspectivePlayerId => _spectatorPerspectivePlayerId;

    /// <summary>Sets the local player whose fog of war and visibility drive rendering.</summary>
    public void SetLocalPlayer(int playerId)
    {
        if (_localPlayerId == playerId)
        {
            return;
        }

        _localPlayerId = playerId;
        if (_fogExploredScratch is not null)
        {
            Array.Clear(_fogExploredScratch);
        }

        _fogNeedsFullUpdate = true;
        _fogLastTick = -1;
        _lastSyncedTick = -1;
    }

    public int LocalPlayerId => _localPlayerId;

    public void Build(MatchCatalog catalog, MatchSimulation match, TerrainGrid grid, bool spectator = false, int localPlayerId = 0)
    {
        EnsureCreated();
        if (!_knownModelsPreloaded)
        {
            PreloadKnownImportedModels();
        }

        _catalog = catalog;
        _match = match;
        _grid = grid;
        _spectator = spectator;
        _spectatorPerspectivePlayerId = null;
        _localPlayerId = localPlayerId;
        _time = 0f;
        _yawDegrees = DefaultYawDegrees;
        _cameraCalibrated = false;
        _fogLastTick = -1;
        _fogNeedsFullUpdate = true;
        _fogTexture = null;
        _fogImage = null;
        _fogPixels = null;
        _fogDisplay = null;
        _fogExploredScratch = null;
        _terrainField = null;
        _terrainMaskTexture = null;
        _terrainHeightTexture = null;
        _terrainMaskPixels = null;
        _biome = WorldShaders.LookFor(match.Scenario.Biome ?? match.Scenario.Id);
        _latticeMesh = null;
        _latticeHasContent = false;

        if (_root is not null)
        {
            _root.QueueFree();
        }

        _terrainRoot = null;
        _editorObjectsRoot = null;
        _editorResourceViews.Clear();
        _editorWatchtowers.Clear();
        _editorUnitPreviews.Clear();
        _editorPovExcludedId = null;
        _buildingViews.Clear();
        _buildingBoundsByType.Clear();
        _unitViews.Clear();
        _unitBatches.Clear();
        _buildingBatches.Clear();
        _standardSharedNode = null;
        _standardOwnerStripNode = null;
        _standardBannerNode = null;
        _standardSharedMultiMesh = null;
        _standardOwnerStripMultiMesh = null;
        _standardBannerMultiMesh = null;
        _standardSharedMesh = null;
        _standardOwnerStripMesh = null;
        _standardBannerMesh = null;
        _standardOwnerMaterial = null;
        _standardBatchCapacity = 0;
        _destructibleBatchNode = null;
        _destructibleBatchAliveCount = -1;
        _watchtowerStaticNode = null;
        _watchtowerRingANode = null;
        _watchtowerRingBNode = null;
        _watchtowerRingAMultiMesh = null;
        _watchtowerRingBMultiMesh = null;
        _watchtowerBatchCapacity = 0;
        _watchtowerSpinAngle = 0f;
        _watchtowerStaticBuilt = false;
        _lastSyncedMatch = null;
        _lastSyncedObservation = null;
        _lastSyncedTick = -1;
        _latticeLastMatch = null;
        _latticeLastTick = -1;
        _contactShadowBatchNode = null;
        _contactShadowMultiMesh = null;
        _contactShadowBatchCapacity = 0;
        _standardViews.Clear();
        _projectileViews.Clear();
        _projectileBatches.Clear();
        _suppressionViews.Clear();
        _processionFieldViews.Clear();
        _watchtowerViews.Clear();
        _destructibleViews.Clear();
        _effectDiscs.Clear();
        _effectDiscPools.Clear();
        _effectFlashes.Clear();
        _flashBatchNode = null;
        _flashBatchMultiMesh = null;
        _flashBatchCapacity = 0;
        _flashTransformBuffer = null;
        _flashColorBuffer = null;
        _nextMuzzleFx.Clear();
        _trailMaterials.Clear();
        _resourceViews.Clear();
        _resourceAnimated.Clear();
        _batchedResourceStates.Clear();
        _materials.Clear();

        _root = new Node3D();
        _viewport!.AddChild(_root);

        BuildEnvironmentAndLights();

        _camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Current = true,
            Near = 0.1f,
            Far = 120f,
            Size = 10f,
            RotationDegrees = new Vector3(DefaultPitchDegrees, DefaultYawDegrees, 0f)
        };
        _root.AddChild(_camera);
        EnsureCinematicCamera();
        _cameraDirector.Reset();
        _capturedPlayerCameraState = null;
        _povExcludedUnitId = -1;
        _povExclusionApplied = false;
        _fogIgnoreOverride = false;
        _atmosphereMaterials.Clear();
        _atmosphereQuietIntensity = 0f;
        _atmosphereQuietTarget = 0f;
        _atmosphereTint = Vector3.One;
        _atmosphereTintTarget = Vector3.One;
        _atmosphereTintStrength = 0f;
        _atmosphereTintStrengthTarget = 0f;
        _atmosphereFogOverride = 0f;
        _atmosphereFogOverrideTarget = 0f;
        _quietZoneCenters = new Vector4[8];
        _quietZoneRadii = new Vector4[8];
        _activeQuietZoneCount = 0;
        _cameraSmoothedYaw.Clear();
        _constructionVisuals.Clear();
        _requestedCameraCenter = Vec2.Zero;
        _requestedCellSize = 26f;

        BuildFogState(grid);
        _terrainRoot = new Node3D { Name = "TerrainRoot" };
        _root.AddChild(_terrainRoot);
        _terrainField = new TerrainField(grid, match.Scenario);
        BuildTerrain(grid);
        BuildWater(grid);
        BuildBridgeProps(grid);
        _atmosphereMaterials.Clear();
        _narrativePropCount = WorldDressing.Build(
            _terrainRoot,
            _terrainField,
            grid,
            match.Scenario,
            _biome,
            _fogTexture!,
            _terrainMaskPixels,
            _terrainMaskWidth,
            _terrainMaskHeight,
            _atmosphereMaterials);
        BuildResourceNodes(match);
        _latticeMesh = new ImmediateMesh();
        _latticeMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color("ffe08a"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = new Color("ffe08a"),
            EmissionEnergyMultiplier = 0.6f
        };
        _root.AddChild(new MeshInstance3D
        {
            Mesh = _latticeMesh,
            MaterialOverride = _latticeMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    public void UpdateView(
        MatchSimulation match,
        MatchObservation observation,
        float cellSize,
        Vec2 cameraCenter,
        double delta)
    {
        if (_root is null || _catalog is null || _grid is null || _camera is null)
        {
            return;
        }

        _match = match;
        _time += (float)delta;
        _animationFrame++;
        _detailDelta += delta;
        var detailFrame = (_animationFrame & 1) == 0;
        var detailDelta = detailFrame ? _detailDelta : 0.0;
        if (detailFrame)
        {
            _detailDelta = 0.0;
        }

        _requestedCameraCenter = cameraCenter;
        _requestedCellSize = cellSize;
        var story = observation.StoryObservation;
        _cameraDirector.Configure(match.Catalog.TickRate, _cameraSettings);
        _cameraDirector.IsInputLockedCinematic = _cinematicLocked || story?.InputLocked == true;
        _cameraDirector.Update(match, story, delta, this);
        if (!_cameraDirector.IsShotActive)
        {
            UpdateCamera(cellSize, cameraCenter);
        }

        ApplyStoryAtmosphere(story, delta);
        var syncNeeded = !ReferenceEquals(_lastSyncedMatch, match) ||
                         _lastSyncedTick != match.Tick ||
                         !ReferenceEquals(_lastSyncedObservation, observation);
        if (syncNeeded)
        {
            UpdateFog(match);
            SyncBuildings(match, observation, cellSize);
            SyncUnits(match, observation, cellSize);
            SyncStandards(match);
            SyncProcessionFields(match);
            SyncWatchtowers(match);
            SyncDestructibles(match);
            SyncSuppression(match);
            SyncLatticeThreads(match);
            _lastSyncedMatch = match;
            _lastSyncedObservation = observation;
            _lastSyncedTick = match.Tick;
        }

        SyncProjectiles(match);
        if (detailFrame)
        {
            AnimateResources(match);
            AnimateBuildings(match, detailDelta);
            AnimateConstructionVisuals(detailDelta);
            AnimateStandards(detailDelta);
            AnimateProcessionFields(detailDelta);
            AnimateSuppression(detailDelta);
            AnimateEffects(detailDelta);
            RenderBatchedBuildings();
            RenderStandards();
        }

        AnimateUnits(match, detailDelta, delta);
        RenderWatchtowers(delta);
        RenderEffectFlashes();
    }

    public void SpawnPulse(Vec2 position, Color color, float radius = 2.4f, float duration = 0.55f)
    {
        if (_root is null)
        {
            return;
        }

        var ground = TerrainHeightAt(position);
        var (disc, material) = AcquireAuraDisc(AuraPattern.None, radius, color, 0.09f, 0.5f);
        disc.Position = new Vector3(position.X, ground + 0.09f, position.Y);
        disc.Scale = new Vector3(0.25f, 1f, 0.25f);
        _effectDiscs.Add(new EffectDisc(disc, material, color, 0f, MathF.Max(0.1f, duration), radius, AuraPattern.None));
        var flashStart = Math.Clamp(radius * 0.10f, 0.10f, 0.42f);
        SpawnFlash(
            new Vector3(position.X, ground + 0.40f, position.Y),
            color,
            flashStart,
            flashStart * 2.3f,
            MathF.Max(0.12f, duration * 0.8f));
    }

    public void SpawnPortal(Vec2 position, Color color, float radius = 2.2f, float duration = 0.85f)
    {
        if (_root is null)
        {
            return;
        }

        var ground = TerrainHeightAt(position) + 0.085f;
        var portalRadius = radius * 1.15f;
        var (disc, material) = AcquireAuraDisc(AuraPattern.Mandala, portalRadius, color, 0.08f, 0.34f);
        disc.Position = new Vector3(position.X, ground, position.Y);
        disc.Scale = new Vector3(0.3f, 1f, 0.3f);
        _effectDiscs.Add(new EffectDisc(disc, material, color, 0f, MathF.Max(0.2f, duration), portalRadius, AuraPattern.Mandala));
        SpawnPulse(position, color, radius, duration);
        SpawnFlash(
            new Vector3(position.X, ground + 0.55f, position.Y),
            color.Lightened(0.2f),
            0.24f,
            0.85f,
            duration * 0.9f);
    }

    public void SpawnFlash(Vector3 position, Color color, float startScale, float endScale, float duration)
    {
        if (_root is null || _flashMesh is null)
        {
            return;
        }

        _effectFlashes.Add(new EffectFlash(
            position,
            color,
            startScale,
            endScale,
            MathF.Max(0.05f, duration)));
    }

    private const string FlashShaderCode = """
        shader_type spatial;
        varying vec3 v_color;
        vec3 srgb_to_linear(vec3 c) {
            vec3 low = c / 12.92;
            vec3 high = pow((c + 0.055) / 1.055, vec3(2.4));
            return mix(high, low, step(c, vec3(0.04045)));
        }
        void vertex() {
            v_color = INSTANCE_CUSTOM.rgb;
        }
        void fragment() {
            vec3 c = srgb_to_linear(v_color);
            ALBEDO = c;
            EMISSION = c * 1.25;
            ROUGHNESS = 0.45;
            METALLIC = 0.15;
            SPECULAR = 0.5;
        }
        """;

    private void EnsureFlashBatch(int count)
    {
        if (_root is null || _flashMesh is null)
        {
            return;
        }

        if (_flashBatchNode is null || !IsInstanceValid(_flashBatchNode))
        {
            _flashBatchMaterial ??= new ShaderMaterial
            {
                Shader = new Shader { Code = FlashShaderCode }
            };
            _flashBatchNode = new MultiMeshInstance3D
            {
                Name = "EffectFlashBatch",
                MaterialOverride = _flashBatchMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _root.AddChild(_flashBatchNode);
            _flashBatchMultiMesh = null;
            _flashBatchCapacity = 0;
        }

        if (_flashBatchMultiMesh is not null && count <= _flashBatchCapacity)
        {
            return;
        }

        _flashBatchCapacity = Math.Max(count, Math.Max(64, _flashBatchCapacity * 2));
        _flashBatchMultiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = false,
            UseCustomData = true,
            Mesh = _flashMesh,
            InstanceCount = _flashBatchCapacity,
            VisibleInstanceCount = 0,
            CustomAabb = WorldBatchAabb
        };
        _flashBatchNode.Multimesh = _flashBatchMultiMesh;
        _flashTransformBuffer = new Vector3[_flashBatchCapacity * 4];
        _flashColorBuffer = new Color[_flashBatchCapacity];
    }

#pragma warning disable CS0618 // Bulk instance arrays avoid per-flash native calls.
    private void RenderEffectFlashes()
    {
        if (_effectFlashes.Count == 0)
        {
            if (_flashBatchMultiMesh is not null)
            {
                _flashBatchMultiMesh.VisibleInstanceCount = 0;
            }

            return;
        }

        EnsureFlashBatch(_effectFlashes.Count);
        if (_flashBatchMultiMesh is null || _flashTransformBuffer is null || _flashColorBuffer is null)
        {
            return;
        }

        var count = _effectFlashes.Count;
        var transforms = _flashTransformBuffer;
        var colors = _flashColorBuffer;
        for (var i = 0; i < count; i++)
        {
            var flash = _effectFlashes[i];
            var scale = flash.CurrentScale;
            var offset = i * 4;
            transforms[offset] = new Vector3(scale, 0f, 0f);
            transforms[offset + 1] = new Vector3(0f, scale, 0f);
            transforms[offset + 2] = new Vector3(0f, 0f, scale);
            transforms[offset + 3] = flash.Position;
            colors[i] = new Color(flash.Color.R, flash.Color.G, flash.Color.B, 1f);
        }

        _flashBatchMultiMesh.TransformArray = transforms;
        _flashBatchMultiMesh.CustomDataArray = colors;
        _flashBatchMultiMesh.VisibleInstanceCount = count;
    }
#pragma warning restore CS0618

    private void SpawnDeathBurst(Vector3 position, Color color, float scale = 1f)
    {
        var ground = TerrainHeightAt(new Vec2(position.X, position.Z));
        SpawnPulse(new Vec2(position.X, position.Z), color, 1.15f * scale, 0.45f);
        for (var i = 0; i < 5; i++)
        {
            var angle = i * MathF.Tau / 5f + position.X * 0.7f;
            var radius = 0.28f * scale;
            SpawnFlash(
                new Vector3(
                    position.X + MathF.Cos(angle) * radius,
                    ground + 0.30f + (i % 3) * 0.17f * scale,
                    position.Z + MathF.Sin(angle) * radius),
                color.Lightened(i % 2 == 0 ? 0.18f : 0.02f),
                0.075f * scale,
                0.28f * scale,
                0.32f + i * 0.045f);
        }
    }

    private StandardMaterial3D TrailMaterialFor(Color color)
    {
        if (_trailMaterials.TryGetValue(color, out var cached))
        {
            return cached;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 0.85f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        _trailMaterials[color] = material;
        return material;
    }

    public float YawDegrees => _yawDegrees;

    public CameraDirector CameraDirector => _cameraDirector;

    public bool IsPerspectiveCameraActive => _cameraDirector.IsPerspectiveActive;

    public bool IsCinematicShotActive => _cameraDirector.IsShotActive;

    public bool IsWitnessModeActive => _cameraDirector.IsWitnessActive;

    public WitnessCameraMode CurrentWitnessMode => _cameraDirector.WitnessMode;

    public bool IsWitnessModeAllowed => true;

    public int PovExcludedUnitId => _povExcludedUnitId;

    public bool IsPovSelfExclusionActive => _povExcludedUnitId >= 0;

    public bool PovExclusionApplied => _povExclusionApplied;

    public bool ShouldSuppressWorldOverlays =>
        _cameraDirector.ShouldSuppressOverlays || _cinematicLocked;

    public bool ShouldSuppressStoryHud =>
        _cameraDirector.SuppressHud ||
        (_cameraDirector.IsPerspectiveActive && (_cinematicLocked || (_match?.StoryDirector.IsInputLocked == true)));

    public bool IsCinematicLocked
    {
        get => _cinematicLocked;
        set => _cinematicLocked = value;
    }

    public bool FogOverrideActive => _fogIgnoreOverride || _atmosphereFogOverrideTarget > 0.5f || _atmosphereFogOverride > 0.5f;

    public float AtmosphereQuietIntensity => _atmosphereQuietIntensity;

    public float AtmosphereQuietTarget => _atmosphereQuietTarget;

    public float AtmosphereTintStrength => _atmosphereTintStrength;

    public float AtmosphereFogOverride => _atmosphereFogOverride;

    public int ActiveQuietZoneCount => _activeQuietZoneCount;

    public int NarrativePropCount => _narrativePropCount;

    public bool PipInsetVisible => _pipContainer?.Visible == true;

    public bool HasCapturedPlayerState => _capturedPlayerCameraState is not null;

    public PlayerCameraState CapturedPlayerCameraState =>
        _capturedPlayerCameraState ?? throw new InvalidOperationException("Player camera state has not been captured.");

    public Vec2 CurrentRequestedCameraCenter => _requestedCameraCenter;

    public float CurrentRequestedCellSize => _requestedCellSize;

    public bool OrthoCameraIsCurrent => _camera?.Current == true;

    public Vector3 CameraFocusWorldPoint
    {
        get
        {
            if (_cameraDirector.HasValidPose)
            {
                return _cameraDirector.CurrentPose.LookAt;
            }

            return new Vector3(_requestedCameraCenter.X, TerrainHeightAt(_requestedCameraCenter), _requestedCameraCenter.Y);
        }
    }

    public Vec2 CameraFocusPoint2D => new(CameraFocusWorldPoint.X, CameraFocusWorldPoint.Z);

    public void SetAccessibilitySettings(AccessibilitySettings settings)
    {
        _cameraSettings = (settings ?? AccessibilitySettings.Default).Normalize();
        _cameraDirector.Configure(Math.Max(1, _match?.Catalog.TickRate ?? 20), _cameraSettings);
    }

    public bool IsUnitPovExcluded(int unitId) => _povExcludedUnitId == unitId;

    public bool IsUnitHiddenForPov(int unitId)
    {
        if (_povExcludedUnitId != unitId)
        {
            return false;
        }

        if (!_unitViews.TryGetValue(unitId, out var view))
        {
            return true;
        }

        if (view.Root is not null)
        {
            return !view.Root.Visible;
        }

        if (view.Batched is { FastTransforms.Length: > 0 } batched)
        {
            return batched.FastTransforms.All(transform => transform.X.LengthSquared() < 1e-8f);
        }

        return true;
    }

    public void ApplyAtmosphereForTest(StoryObservation? story, double delta)
    {
        ApplyStoryAtmosphere(story, delta);
    }

    /// <summary>Live Story Studio atmosphere/Quiet shader preview without a running match.</summary>
    public void SetEditorAtmosphere(
        string? biome,
        float quietIntensity,
        double delta,
        IReadOnlyList<QuietZoneDefinition>? quietZones = null)
    {
        _atmosphereQuietTarget = Math.Clamp(quietIntensity, 0f, 1f);
        _atmosphereTintTarget = Vector3.One;
        _atmosphereTintStrengthTarget = 0f;
        for (var i = 0; i < 8; i++)
        {
            _quietZoneCenters[i] = Vector4.Zero;
            _quietZoneRadii[i] = Vector4.Zero;
        }

        _activeQuietZoneCount = 0;
        if (!string.IsNullOrWhiteSpace(biome))
        {
            var look = WorldShaders.LookFor(biome);
            var accent = look.AccentColor ?? look.Ramp;
            var fog = look.FogColor ?? new Color(0.02f, 0.03f, 0.055f);
            _atmosphereTintTarget = new Vector3(
                0.65f + accent.R * 0.35f,
                0.65f + accent.G * 0.35f,
                0.65f + accent.B * 0.35f + fog.B * 0.15f);
            _atmosphereTintStrengthTarget = 0.45f;
        }

        if (quietZones is not null)
        {
            foreach (var zone in quietZones)
            {
                if (!zone.EnabledInitially || _activeQuietZoneCount >= 8)
                {
                    continue;
                }

                var radius = zone.Shape == MapAreaShape.Rect
                    ? MathF.Max(MathF.Abs(zone.Max.X - zone.Min.X), MathF.Abs(zone.Max.Y - zone.Min.Y)) * 0.5f
                    : zone.Radius;
                if (radius <= 0.01f)
                {
                    continue;
                }

                var center = zone.Shape == MapAreaShape.Rect ? zone.TargetPoint : zone.Center;
                var idx = _activeQuietZoneCount++;
                var severity = Math.Clamp(zone.Severity > 0f ? zone.Severity : 0.35f, 0.05f, 1f);
                _quietZoneCenters[idx] = new Vector4(center.X, center.Y, radius, severity);
                _quietZoneRadii[idx] = new Vector4(radius, severity, 0f, 0f);
                _atmosphereQuietTarget = MathF.Max(_atmosphereQuietTarget, severity);
            }
        }

        _atmosphereFogOverrideTarget = 0f;
        var blend = delta <= 0.0 ? 1f : 1f - MathF.Exp(-(float)delta * 4.5f);
        _atmosphereQuietIntensity = Mathf.Lerp(_atmosphereQuietIntensity, _atmosphereQuietTarget, blend);
        _atmosphereTint = _atmosphereTint.Lerp(_atmosphereTintTarget, blend);
        _atmosphereTintStrength = Mathf.Lerp(_atmosphereTintStrength, _atmosphereTintStrengthTarget, blend);
        _atmosphereFogOverride = Mathf.Lerp(_atmosphereFogOverride, _atmosphereFogOverrideTarget, blend);
        ApplyAtmosphereUniforms();
    }

    public void RotateYaw(float deltaDegrees)
    {
        _yawDegrees = Mathf.PosMod(_yawDegrees + deltaDegrees, 360f);
    }

    public void RefreshCamera(float cellSize, Vec2 cameraCenter)
    {
        _requestedCameraCenter = cameraCenter;
        _requestedCellSize = cellSize;
        if (_cameraDirector.IsShotActive)
        {
            return;
        }

        UpdateCamera(cellSize, cameraCenter);
    }

    private void UpdateCamera(float cellSize, Vec2 cameraCenter)
    {
        if (_camera is null)
        {
            return;
        }

        _requestedCameraCenter = cameraCenter;
        _requestedCellSize = cellSize;
        if (_cameraDirector.IsShotActive)
        {
            return;
        }

        if (!_camera.Current)
        {
            _camera.Current = true;
            if (_cineCamera is not null)
            {
                _cineCamera.Current = false;
            }
        }

        var pitchDegrees = DefaultPitchDegrees;
        _camera.RotationDegrees = new Vector3(pitchDegrees, _yawDegrees, 0f);
        var basis = Basis.FromEuler(new Vector3(
            pitchDegrees * MathF.PI / 180f,
            _yawDegrees * MathF.PI / 180f,
            0f));
        var direction = basis * new Vector3(0f, 0f, -1f);
        var target = new Vector3(cameraCenter.X, 0f, cameraCenter.Y);
        _camera.Position = target - direction * 30f;

        if (!_cameraCalibrated)
        {
            _camera.Size = 10f;
            var right = _camera.Basis.X;
            var a = _camera.UnprojectPosition(Vector3.Zero);
            var b = _camera.UnprojectPosition(right);
            var pixelsPerUnit = MathF.Abs(b.X - a.X);
            if (pixelsPerUnit > 0.001f && float.IsFinite(pixelsPerUnit))
            {
                _calibratedSize = _camera.Size * pixelsPerUnit / cellSize;
                _calibratedCellSize = cellSize;
                _cameraCalibrated = true;
            }
        }

        if (_cameraCalibrated)
        {
            _camera.Size = _calibratedSize * _calibratedCellSize / cellSize;
        }

        UpdateProjectionCoefficients();
    }

    private void UpdateProjectionCoefficients()
    {
        if (_camera is null)
        {
            _projectionValid = false;
            return;
        }

        var origin = _camera.UnprojectPosition(Vector3.Zero);
        var alongX = _camera.UnprojectPosition(Vector3.Right);
        var alongY = _camera.UnprojectPosition(Vector3.Up);
        var alongZ = _camera.UnprojectPosition(Vector3.Back);
        _projXX = alongX.X - origin.X;
        _projXY = alongY.X - origin.X;
        _projXZ = alongZ.X - origin.X;
        _projXO = origin.X;
        _projYX = alongX.Y - origin.Y;
        _projYY = alongY.Y - origin.Y;
        _projYZ = alongZ.Y - origin.Y;
        _projYO = origin.Y;
        _projectionValid = true;
    }

    public float TerrainHeightAtPosition(Vec2 position) => TerrainHeightAt(position);

    public Vector2 ProjectWorldToScreen(Vec2 world, float groundHeight, float height)
    {
        if (_cameraDirector.IsPerspectiveActive && _cineCamera is not null && _cineCamera.Current)
        {
            var worldPos = new Vector3(world.X, groundHeight + height, world.Y);
            var projected = _cineCamera.UnprojectPosition(worldPos);
            return projected;
        }

        if (!_projectionValid)
        {
            return WorldToScreen(world, height);
        }

        var y = groundHeight + height;
        return new Vector2(
            _projXX * world.X + _projXY * y + _projXZ * world.Y + _projXO + WorldMapOrigin.X,
            _projYX * world.X + _projYY * y + _projYZ * world.Y + _projYO + WorldMapOrigin.Y);
    }

    public Vector2 WorldToScreen(Vec2 world, float height = 0f)
    {
        if (_cameraDirector.IsPerspectiveActive && _cineCamera is not null && _cineCamera.Current)
        {
            return _cineCamera.UnprojectPosition(new Vector3(world.X, TerrainHeightAt(world) + height, world.Y));
        }

        if (_camera is null || !_cameraCalibrated)
        {
            return WorldMapOrigin + WorldMapSize / 2f + new Vector2(world.X * 26f, world.Y * 26f);
        }

        // Heights in overlays/hit-testing are relative to the terrain surface; projecting
        // world X/Z at a raw height ignored raised terraces and slid selection rings and
        // health bars downhill relative to their units.
        return ProjectWorldToScreen(world, TerrainHeightAt(world), height);
    }

    public bool TryScreenToWorld(Vector2 screen, out Vec2 world)
    {
        world = Vec2.Zero;
        var activeCamera = _cameraDirector.IsPerspectiveActive && _cineCamera is not null
            ? _cineCamera
            : _camera;
        if (activeCamera is null || (activeCamera == _camera && !_cameraCalibrated))
        {
            return false;
        }

        var local = screen - WorldMapOrigin;
        var origin = activeCamera.ProjectRayOrigin(local);
        var direction = activeCamera.ProjectRayNormal(local);
        if (MathF.Abs(direction.Y) < 1e-6f)
        {
            return false;
        }

        var t = -origin.Y / direction.Y;
        var point = origin + direction * t;
        world = new Vec2(point.X, point.Z);
        return true;
    }

    // ---------------------------------------------------------------------
    // Phase 2 cinematic camera rig / PoV / atmosphere
    // ---------------------------------------------------------------------

    private void EnsureCinematicCamera()
    {
        if (_root is null)
        {
            return;
        }

        if (_cineCamera is not null && IsInstanceValid(_cineCamera))
        {
            return;
        }

        _cineCamera = new Camera3D
        {
            Name = "CinematicCamera",
            Projection = Camera3D.ProjectionType.Perspective,
            Current = false,
            Fov = 55f,
            Near = 0.08f,
            Far = 220f
        };
        _root.AddChild(_cineCamera);
        _cineCamera.Current = false;
        EnsurePipInset();
    }

    private void EnsurePipInset()
    {
        if (_pipContainer is not null && IsInstanceValid(_pipContainer))
        {
            return;
        }

        _pipContainer = new SubViewportContainer
        {
            Name = "CinematicPipInset",
            Position = new Vector2(1018f, 86f),
            Size = new Vector2(244f, 138f),
            Stretch = true,
            StretchShrink = 1,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 6,
            ZAsRelative = false
        };
        AddChild(_pipContainer);
        _pipViewport = new SubViewport
        {
            Name = "CinematicPipViewport",
            Size = new Vector2I(320, 180),
            Size2DOverride = new Vector2I(320, 180),
            Size2DOverrideStretch = true,
            Msaa3D = Viewport.Msaa.Msaa2X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false,
            OwnWorld3D = false
        };
        _pipContainer.AddChild(_pipViewport);
        _pipCamera = new Camera3D
        {
            Name = "CinematicPipCamera",
            Projection = Camera3D.ProjectionType.Perspective,
            Current = true,
            Fov = 62f,
            Near = 0.08f,
            Far = 220f
        };
        _pipViewport.AddChild(_pipCamera);
        SyncPipWorld();
    }

    private void SyncPipWorld()
    {
        if (_pipViewport is null || _viewport is null)
        {
            return;
        }

        var world = _viewport.FindWorld3D();
        if (world is not null && _pipViewport.World3D != world)
        {
            _pipViewport.OwnWorld3D = false;
            _pipViewport.World3D = world;
        }
    }

    public void SetCinematicCameraMode(bool perspective, bool orthoTacticalFocus)
    {
        EnsureCinematicCamera();
        if (_camera is null)
        {
            return;
        }

        if (perspective && _cineCamera is not null)
        {
            _camera.Current = false;
            _cineCamera.Current = true;
            _projectionValid = false;
        }
        else
        {
            if (_cineCamera is not null)
            {
                _cineCamera.Current = false;
            }

            _camera.Current = true;
            if (!orthoTacticalFocus)
            {
                _cinematicCameraModeInitialized = false;
            }
        }
    }

    public void ApplyPerspectivePose(CameraPose pose)
    {
        EnsureCinematicCamera();
        if (_cineCamera is null)
        {
            return;
        }

        if (!_cineCamera.Current)
        {
            if (_camera is not null)
            {
                _camera.Current = false;
            }

            _cineCamera.Current = true;
        }

        var position = pose.Position;
        var lookAt = pose.LookAt;
        LookAtSafely(_cineCamera, position, lookAt);
        if (MathF.Abs(pose.Roll) > 0.001f)
        {
            _cineCamera.RotateObjectLocal(Vector3.Back, Mathf.DegToRad(pose.Roll));
        }

        _cineCamera.Fov = CameraDirector.ClampFov(pose.Fov);
        _projectionValid = false;
    }

    private static void LookAtSafely(Camera3D camera, Vector3 position, Vector3 lookAt)
    {
        var direction = lookAt - position;
        if (direction.LengthSquared() < 0.0001f)
        {
            lookAt = position + Vector3.Forward;
            direction = lookAt - position;
        }

        var normalized = direction.Normalized();
        var up = Vector3.Up;
        if (MathF.Abs(normalized.Dot(up)) > 0.999f)
        {
            var candidate = MathF.Abs(normalized.Dot(Vector3.Right)) < 0.9f ? Vector3.Right : Vector3.Forward;
            up = candidate - normalized * candidate.Dot(normalized);
            up = up.LengthSquared() < 1e-6f ? Vector3.Back : up.Normalized();
        }

        camera.Position = position;
        camera.LookAt(lookAt, up);
    }

    public void ApplyOrthoTacticalFocus(Vec2 center, float cellSize, float yawDegrees)
    {
        if (_camera is null)
        {
            return;
        }

        if (!_camera.Current)
        {
            _camera.Current = true;
            if (_cineCamera is not null)
            {
                _cineCamera.Current = false;
            }
        }

        _camera.RotationDegrees = new Vector3(DefaultPitchDegrees, yawDegrees, 0f);
        var basis = Basis.FromEuler(new Vector3(
            DefaultPitchDegrees * MathF.PI / 180f,
            yawDegrees * MathF.PI / 180f,
            0f));
        var direction = basis * new Vector3(0f, 0f, -1f);
        var target = new Vector3(center.X, 0f, center.Y);
        _camera.Position = target - direction * 30f;
        if (_cameraCalibrated)
        {
            _camera.Size = _calibratedSize * _calibratedCellSize / MathF.Max(1f, cellSize);
        }
        else
        {
            _camera.Size = MathF.Max(2f, cellSize);
        }

        UpdateProjectionCoefficients();
    }

    public void SetPipInset(bool visible, CameraPose? pose)
    {
        if (_pipContainer is null || _pipViewport is null || _pipCamera is null)
        {
            if (visible)
            {
                EnsurePipInset();
            }

            if (_pipContainer is null || _pipViewport is null || _pipCamera is null)
            {
                return;
            }
        }

        _pipContainer.Visible = visible;
        if (!visible)
        {
            return;
        }

        SyncPipWorld();
        var target = pose ?? new CameraPose(
            new Vector3(_requestedCameraCenter.X + 8f, 9f, _requestedCameraCenter.Y + 8f),
            new Vector3(_requestedCameraCenter.X, 0f, _requestedCameraCenter.Y),
            58f,
            0f);
        LookAtSafely(_pipCamera, target.Position, target.LookAt);
        _pipCamera.Fov = CameraDirector.ClampFov(target.Fov + 12f);
    }

    public void SetFogOverride(bool ignore)
    {
        if (_fogIgnoreOverride == ignore)
        {
            return;
        }

        _fogIgnoreOverride = ignore;
        _fogLastTick = -1;
        _fogNeedsFullUpdate = true;
        _lastSyncedObservation = null;
    }

    public void CapturePlayerCameraState()
    {
        if (_capturedPlayerCameraState is not null || _camera is null)
        {
            return;
        }

        _capturedPlayerCameraState = new PlayerCameraState(
            _requestedCameraCenter,
            _requestedCellSize,
            _yawDegrees,
            _camera.Current,
            _camera.Size,
            _camera.Transform);
    }

    public void RestorePlayerCameraState()
    {
        if (_camera is null)
        {
            return;
        }

        if (_capturedPlayerCameraState is { } state)
        {
            _yawDegrees = state.YawDegrees;
            _requestedCameraCenter = state.Center;
            _requestedCellSize = state.CellSize;
            _camera.Transform = state.OrthoTransform;
            _camera.Size = state.OrthoSize;
            _camera.Current = true;
            if (_cineCamera is not null)
            {
                _cineCamera.Current = false;
            }

            _capturedPlayerCameraState = null;
            UpdateProjectionCoefficients();
            return;
        }

        if (_camera is not null)
        {
            _camera.Current = true;
        }

        if (_cineCamera is not null)
        {
            _cineCamera.Current = false;
        }
    }

    public float CameraMinimumHeightAt(float x, float z)
    {
        var terrain = TerrainHeightAt(new Vec2(x, z));
        var water = TerrainField.WaterLevel;
        return MathF.Max(terrain, water) + 0.25f;
    }

    public float UnitSpeedForPov(int unitId)
    {
        var unit = _match?.Units.FirstOrDefault(candidate => candidate.Id == unitId && candidate.IsAlive);
        return unit?.Body.Velocity.Length ?? 0f;
    }

    public void SetPovExcludedUnit(int? unitId)
    {
        var next = unitId ?? -1;
        if (_povExcludedUnitId == next)
        {
            return;
        }

        _povExcludedUnitId = next;
        _povExclusionApplied = false;
    }

    /// <summary>Hides a pre-placed editor unit preview during a Unit PoV camera preview (self-exclusion).</summary>
    public void SetEditorPovExcludedUnit(string? preplacedUnitId)
    {
        if (string.Equals(_editorPovExcludedId, preplacedUnitId, StringComparison.Ordinal))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_editorPovExcludedId) &&
            _editorUnitPreviews.TryGetValue(_editorPovExcludedId!, out var previous) &&
            IsInstanceValid(previous))
        {
            previous.Visible = true;
        }

        _editorPovExcludedId = string.IsNullOrWhiteSpace(preplacedUnitId) ? null : preplacedUnitId;
        if (_editorPovExcludedId is not null &&
            _editorUnitPreviews.TryGetValue(_editorPovExcludedId, out var current) &&
            IsInstanceValid(current))
        {
            current.Visible = false;
        }
    }

    public string? EditorPovExcludedUnit => _editorPovExcludedId;

    public float ModelHeightOf(string typeId, UnitDefinition definition)
    {
        var scale = UnitVisualScale(definition);
        if (TryGetUnitModelBounds(typeId, out var bounds))
        {
            var sizeY = bounds.SizeY > 0.001f ? bounds.SizeY : bounds.MaxHeight;
            return MathF.Max(0.1f, sizeY * scale);
        }

        return definition.MovementClass switch
        {
            MovementClass.Air => 1.05f,
            MovementClass.Hover => 0.85f,
            MovementClass.Aquatic => 0.50f,
            MovementClass.Wading => 1.10f,
            _ => 1.25f
        };
    }

    public bool TryGetUnitPose(
        MatchSimulation? match,
        int unitId,
        float eyeHeightRatio,
        float? eyeHeightOverride,
        float forwardOffset,
        out UnitCameraPose pose)
    {
        pose = null!;
        var unit = match?.Units.FirstOrDefault(candidate => candidate.Id == unitId && candidate.IsAlive);
        if (unit is null)
        {
            return false;
        }

        var definition = unit.Definition;
        var position = unit.Body.Position;
        var groundY = TerrainHeightAt(position);
        var flight = definition.MovementClass switch
        {
            MovementClass.Air => 0.62f,
            MovementClass.Hover => 0.20f,
            _ => 0f
        };
        var worldY = groundY + flight;
        if (definition.MovementClass == MovementClass.Aquatic)
        {
            worldY = MathF.Min(groundY, -0.04f);
        }

        var targetYaw = unit.Body.Velocity.Length > 0.05f
            ? MathF.Atan2(unit.Body.Velocity.X, unit.Body.Velocity.Y)
            : unit.FacingDeg * MathF.PI / 180f;
        if (!_cameraSmoothedYaw.TryGetValue(unitId, out var smoothedYaw))
        {
            smoothedYaw = targetYaw;
        }
        else
        {
            var delta = Mathf.Wrap(targetYaw - smoothedYaw, -MathF.PI, MathF.PI);
            smoothedYaw += delta * 0.35f;
        }

        _cameraSmoothedYaw[unitId] = smoothedYaw;
        var forward = new Vector3(MathF.Sin(smoothedYaw), 0f, MathF.Cos(smoothedYaw));
        var right = new Vector3(MathF.Cos(smoothedYaw), 0f, -MathF.Sin(smoothedYaw));
        var scale = UnitVisualScale(definition);
        var modelHeight = ModelHeightOf(unit.TypeId, definition);
        var ratio = float.IsFinite(eyeHeightRatio) && eyeHeightRatio > 0f ? eyeHeightRatio : 0.82f;
        var eyeHeight = eyeHeightOverride is float overrideHeight && float.IsFinite(overrideHeight) && overrideHeight > 0f
            ? overrideHeight
            : modelHeight * ratio;
        eyeHeight = MathF.Max(0.25f, eyeHeight + (float.IsFinite(forwardOffset) ? forwardOffset : 0f));
        var worldPosition = new Vector3(position.X, worldY, position.Y);
        var headPosition = worldPosition + Vector3.Up * eyeHeight;
        pose = new UnitCameraPose(
            unit.Id,
            unit.TypeId,
            unit.Tag,
            worldPosition,
            groundY,
            flight,
            smoothedYaw,
            scale,
            modelHeight,
            eyeHeight,
            headPosition,
            forward,
            right,
            unit.IsAlive);
        return true;
    }

    public bool TryGetTaggedUnitPose(
        MatchSimulation? match,
        string tag,
        float eyeHeightRatio,
        float? eyeHeightOverride,
        float forwardOffset,
        out UnitCameraPose pose)
    {
        pose = null!;
        if (match is null || string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        var unit = match.Units
            .Where(candidate => candidate.IsAlive && string.Equals(candidate.Tag, tag, StringComparison.Ordinal))
            .OrderBy(candidate => candidate.Id)
            .FirstOrDefault();
        return unit is not null &&
               TryGetUnitPose(match, unit.Id, eyeHeightRatio, eyeHeightOverride, forwardOffset, out pose);
    }

    public bool TryResolveCameraTarget(
        MatchSimulation? match,
        CameraShotDefinition shot,
        out Vector3 point,
        out UnitCameraPose unitPose,
        out bool hasUnitPose,
        out int targetUnitId)
    {
        unitPose = null!;
        hasUnitPose = false;
        targetUnitId = -1;
        var target = shot.Target;
        if (TryResolveStoryTarget(
                match,
                target,
                shot,
                out point,
                out unitPose,
                out hasUnitPose,
                out targetUnitId))
        {
            return true;
        }

        if (target is not null)
        {
            return false;
        }

        if (shot.Mode is CameraShotMode.Fixed or CameraShotMode.Establishing or CameraShotMode.Dolly or CameraShotMode.Spline)
        {
            if (shot.Keyframes is { Count: > 0 })
            {
                var keyLookAt = shot.Keyframes[0].LookAt;
                point = new Vector3(keyLookAt.X, keyLookAt.Y, keyLookAt.Z);
                return true;
            }

            if (shot.LookAt is not null &&
                TryResolveStoryTarget(match, shot.LookAt, shot, out point, out _, out _, out _))
            {
                return true;
            }

            if (match is not null)
            {
                var center = new Vec2(match.Grid.Width * 0.5f, match.Grid.Height * 0.5f);
                point = new Vector3(center.X, TerrainHeightAt(center) + 0.5f, center.Y);
                return true;
            }
        }

        point = Vector3.Zero;
        return false;
    }

    public bool TryResolveShotLookAt(
        MatchSimulation? match,
        CameraShotDefinition shot,
        StoryCameraTarget? lookAt,
        out Vector3 point)
    {
        point = Vector3.Zero;
        if (lookAt is null)
        {
            return false;
        }

        return TryResolveStoryTarget(match, lookAt, shot, out point, out _, out _, out _);
    }

    private bool TryResolveStoryTarget(
        MatchSimulation? match,
        StoryCameraTarget? target,
        CameraShotDefinition shot,
        out Vector3 point,
        out UnitCameraPose unitPose,
        out bool hasUnitPose,
        out int targetUnitId)
    {
        point = Vector3.Zero;
        unitPose = null!;
        hasUnitPose = false;
        targetUnitId = -1;
        if (target is null)
        {
            return false;
        }

        var ratio = shot.EyeHeightRatio <= 0f ? 0.82f : shot.EyeHeightRatio;
        switch (target.Kind)
        {
            case StoryCameraTargetKind.Unit:
            {
                if (match is null || string.IsNullOrWhiteSpace(target.UnitId))
                {
                    return false;
                }

                var unit = match.Units
                    .Where(candidate => candidate.IsAlive)
                    .FirstOrDefault(candidate =>
                        candidate.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == target.UnitId ||
                        string.Equals(candidate.Tag, target.UnitId, StringComparison.Ordinal) ||
                        string.Equals(candidate.DisplayName, target.UnitId, StringComparison.Ordinal));
                if (unit is null ||
                    !TryGetUnitPose(match, unit.Id, ratio, shot.EyeHeightOverride, shot.ForwardOffset, out unitPose))
                {
                    return false;
                }

                hasUnitPose = true;
                targetUnitId = unit.Id;
                point = unitPose.HeadPosition;
                return true;
            }
            case StoryCameraTargetKind.Tag:
            {
                if (match is null ||
                    !TryGetTaggedUnitPose(match, target.Tag ?? string.Empty, ratio, shot.EyeHeightOverride, shot.ForwardOffset, out unitPose))
                {
                    return false;
                }

                hasUnitPose = true;
                targetUnitId = unitPose.UnitId;
                point = unitPose.HeadPosition;
                return true;
            }
            case StoryCameraTargetKind.Area:
            {
                var area = match?.Scenario.Areas.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, target.AreaId, StringComparison.Ordinal));
                if (area is null)
                {
                    return false;
                }

                var areaPoint = area.TargetPoint;
                point = new Vector3(areaPoint.X, TerrainHeightAt(areaPoint) + 0.55f, areaPoint.Y);
                return true;
            }
            case StoryCameraTargetKind.Prop:
            {
                var prop = match?.Scenario.Props.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, target.PropId, StringComparison.Ordinal));
                if (prop is null)
                {
                    return false;
                }

                point = new Vector3(prop.Position.X, TerrainHeightAt(prop.Position) + 0.55f, prop.Position.Y);
                return true;
            }
            case StoryCameraTargetKind.Point:
            {
                if (target.Point is not { } p)
                {
                    return false;
                }

                point = new Vector3(p.X, TerrainHeightAt(p) + 0.55f, p.Y);
                return true;
            }
        }

        return false;
    }

    private void ApplyStoryAtmosphere(StoryObservation? story, double delta)
    {
        _atmosphereQuietTarget = 0f;
        _atmosphereTintTarget = Vector3.One;
        _atmosphereTintStrengthTarget = 0f;
        for (var i = 0; i < 8; i++)
        {
            _quietZoneCenters[i] = Vector4.Zero;
            _quietZoneRadii[i] = Vector4.Zero;
        }

        _activeQuietZoneCount = 0;
        if (story is not null)
        {
            var atmosphere = story.Atmosphere;
            if (atmosphere is not null)
            {
                _atmosphereQuietTarget = Math.Clamp(atmosphere.QuietIntensity, 0f, 1f);
                if (!string.IsNullOrWhiteSpace(atmosphere.Biome))
                {
                    var look = WorldShaders.LookFor(atmosphere.Biome);
                    var accent = look.AccentColor ?? look.Ramp;
                    var fog = look.FogColor ?? new Color(0.02f, 0.03f, 0.055f);
                    _atmosphereTintTarget = new Vector3(
                        0.65f + accent.R * 0.35f,
                        0.65f + accent.G * 0.35f,
                        0.65f + accent.B * 0.35f + fog.B * 0.15f);
                    _atmosphereTintStrengthTarget = 0.45f;
                }
            }

            var zones = story.QuietZones;
            for (var i = 0; i < zones.Count && _activeQuietZoneCount < 8; i++)
            {
                var zone = zones[i];
                if (!zone.Enabled)
                {
                    continue;
                }

                var radius = zone.Shape == MapAreaShape.Rect
                    ? MathF.Max(MathF.Abs(zone.Max.X - zone.Min.X), MathF.Abs(zone.Max.Y - zone.Min.Y)) * 0.5f
                    : zone.CurrentRadius;
                if (radius <= 0.01f)
                {
                    continue;
                }

                var center = zone.Shape == MapAreaShape.Rect ? zone.TargetPoint : zone.Center;
                var idx = _activeQuietZoneCount++;
                _quietZoneCenters[idx] = new Vector4(center.X, center.Y, radius, Math.Clamp(zone.Severity, 0f, 1f));
                _quietZoneRadii[idx] = new Vector4(radius, Math.Clamp(zone.Severity, 0f, 1f), 0f, 0f);
                _atmosphereQuietTarget = MathF.Max(
                    _atmosphereQuietTarget,
                    Math.Clamp(zone.Severity > 0f ? zone.Severity : 0.35f, 0.10f, 1f));
            }
        }

        if (_cameraDirector.IgnoreFogRequested)
        {
            _atmosphereFogOverrideTarget = 1f;
        }
        else
        {
            _atmosphereFogOverrideTarget = 0f;
        }

        var blend = delta <= 0.0 ? 1f : 1f - MathF.Exp(-(float)delta * 4.5f);
        _atmosphereQuietIntensity = Mathf.Lerp(_atmosphereQuietIntensity, _atmosphereQuietTarget, blend);
        _atmosphereTint = _atmosphereTint.Lerp(_atmosphereTintTarget, blend);
        _atmosphereTintStrength = Mathf.Lerp(_atmosphereTintStrength, _atmosphereTintStrengthTarget, blend);
        _atmosphereFogOverride = Mathf.Lerp(_atmosphereFogOverride, _atmosphereFogOverrideTarget, blend);
        ApplyAtmosphereUniforms();
    }

    private void ApplyAtmosphereUniforms()
    {
        for (var i = _atmosphereMaterials.Count - 1; i >= 0; i--)
        {
            var material = _atmosphereMaterials[i];
            if (material is null || !GodotObject.IsInstanceValid(material))
            {
                _atmosphereMaterials.RemoveAt(i);
                continue;
            }

            material.SetShaderParameter("u_quiet_intensity", _atmosphereQuietIntensity);
            material.SetShaderParameter("u_tint_override", _atmosphereTint);
            material.SetShaderParameter("u_tint_strength", _atmosphereTintStrength);
            material.SetShaderParameter("u_fog_override", MathF.Max(_atmosphereFogOverride, _fogIgnoreOverride ? 1f : 0f));
            material.SetShaderParameter("u_quiet_zone_centers", _quietZoneCenters);
            material.SetShaderParameter("u_quiet_zone_radii", _quietZoneRadii);
        }
    }

    // ---------------------------------------------------------------------
    // In-game Map Editor extensions
    // ---------------------------------------------------------------------

    /// <summary>Builds the full 3D world for the in-game map editor (all-visible fog, terrain, dressing and object previews).</summary>
    public void BuildForEditor(MatchCatalog catalog, MapDocument doc)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(doc);
        EnsureCreated();
        if (!_knownModelsPreloaded)
        {
            PreloadKnownImportedModels();
        }

        _catalog = catalog;
        _match = null;
        _spectator = true;
        _spectatorPerspectivePlayerId = null;
        _localPlayerId = 0;
        _time = 0f;
        _yawDegrees = DefaultYawDegrees;
        _cameraCalibrated = false;
        _fogLastTick = -1;
        _fogNeedsFullUpdate = true;
        _fogTexture = null;
        _fogImage = null;
        _fogPixels = null;
        _fogDisplay = null;
        _fogExploredScratch = null;
        _terrainField = null;
        _terrainMaskTexture = null;
        _terrainHeightTexture = null;
        _terrainMaskPixels = null;
        _latticeMesh = null;
        _latticeHasContent = false;
        _biome = WorldShaders.LookFor(doc.Biome ?? doc.Id);

        if (_root is not null)
        {
            _root.QueueFree();
        }

        _terrainRoot = null;
        _editorObjectsRoot = null;
        _editorResourceViews.Clear();
        _editorWatchtowers.Clear();
        _buildingViews.Clear();
        _buildingBoundsByType.Clear();
        _unitViews.Clear();
        _unitBatches.Clear();
        _buildingBatches.Clear();
        _standardSharedNode = null;
        _standardOwnerStripNode = null;
        _standardBannerNode = null;
        _standardSharedMultiMesh = null;
        _standardOwnerStripMultiMesh = null;
        _standardBannerMultiMesh = null;
        _standardSharedMesh = null;
        _standardOwnerStripMesh = null;
        _standardBannerMesh = null;
        _standardOwnerMaterial = null;
        _standardBatchCapacity = 0;
        _destructibleBatchNode = null;
        _destructibleBatchAliveCount = -1;
        _watchtowerStaticNode = null;
        _watchtowerRingANode = null;
        _watchtowerRingBNode = null;
        _watchtowerRingAMultiMesh = null;
        _watchtowerRingBMultiMesh = null;
        _watchtowerBatchCapacity = 0;
        _watchtowerSpinAngle = 0f;
        _watchtowerStaticBuilt = false;
        _lastSyncedMatch = null;
        _lastSyncedObservation = null;
        _lastSyncedTick = -1;
        _latticeLastMatch = null;
        _latticeLastTick = -1;
        _contactShadowBatchNode = null;
        _contactShadowMultiMesh = null;
        _contactShadowBatchCapacity = 0;
        _standardViews.Clear();
        _projectileViews.Clear();
        _projectileBatches.Clear();
        _suppressionViews.Clear();
        _processionFieldViews.Clear();
        _watchtowerViews.Clear();
        _destructibleViews.Clear();
        _effectDiscs.Clear();
        _effectDiscPools.Clear();
        _effectFlashes.Clear();
        _flashBatchNode = null;
        _flashBatchMultiMesh = null;
        _flashBatchCapacity = 0;
        _flashTransformBuffer = null;
        _flashColorBuffer = null;
        _nextMuzzleFx.Clear();
        _trailMaterials.Clear();
        _resourceViews.Clear();
        _resourceAnimated.Clear();
        _batchedResourceStates.Clear();
        _materials.Clear();

        _root = new Node3D();
        _viewport!.AddChild(_root);
        BuildEnvironmentAndLights();

        _camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Current = true,
            Near = 0.1f,
            Far = 120f,
            Size = 10f,
            RotationDegrees = new Vector3(DefaultPitchDegrees, DefaultYawDegrees, 0f)
        };
        _root.AddChild(_camera);
        EnsureCinematicCamera();
        _cameraDirector.Reset();
        _capturedPlayerCameraState = null;
        _povExcludedUnitId = -1;
        _povExclusionApplied = false;
        _fogIgnoreOverride = false;
        _atmosphereMaterials.Clear();
        _cameraSmoothedYaw.Clear();
        _constructionVisuals.Clear();

        _grid = doc.BuildGrid();
        BuildFogState(_grid);
        _terrainRoot = new Node3D { Name = "TerrainRoot" };
        _root.AddChild(_terrainRoot);
        _editorObjectsRoot = new Node3D { Name = "EditorObjectsRoot" };
        _root.AddChild(_editorObjectsRoot);
        RebuildTerrainForEditor(doc, includeDressing: true);
        SyncEditorObjects(doc);
    }

    /// <summary>Frees and recreates only the terrain/water/bridge/dressing subtree for responsive live painting.</summary>
    public void RebuildTerrainForEditor(MapDocument doc, bool includeDressing = true)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (_root is null || _viewport is null)
        {
            return;
        }

        if (_terrainRoot is not null && IsInstanceValid(_terrainRoot))
        {
            if (_terrainRoot.GetParent() == _root)
            {
                _root.RemoveChild(_terrainRoot);
            }

            _terrainRoot.QueueFree();
        }

        _terrainRoot = new Node3D { Name = "TerrainRoot" };
        _root.AddChild(_terrainRoot);
        _grid = doc.BuildGrid();
        var scenario = doc.ToScenario();
        var look = WorldShaders.LookFor(doc.Biome ?? doc.Id);
        if (!Equals(look, _biome))
        {
            _biome = look;
            BuildEnvironmentAndLights();
        }

        if (_fogTexture is null || _fogImage is null ||
            _fogGridWidth != _grid.Width || _fogGridHeight != _grid.Height)
        {
            BuildFogState(_grid);
        }

        _terrainField = new TerrainField(_grid, scenario);
        BuildTerrain(_grid);
        BuildWater(_grid);
        BuildBridgeProps(_grid);
        if (includeDressing)
        {
            var editorMaterials = new List<ShaderMaterial>();
            _narrativePropCount = WorldDressing.Build(
                _terrainRoot,
                _terrainField,
                _grid,
                scenario,
                _biome,
                _fogTexture!,
                _terrainMaskPixels,
                _terrainMaskWidth,
                _terrainMaskHeight,
                editorMaterials);
            _atmosphereMaterials.AddRange(editorMaterials);
        }
    }

    /// <summary>Rebuilds only editor object/entity/start previews without touching the terrain mesh.</summary>
    public void SyncEditorObjects(MapDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (_root is null)
        {
            return;
        }

        if (_editorObjectsRoot is not null && IsInstanceValid(_editorObjectsRoot))
        {
            if (_editorObjectsRoot.GetParent() == _root)
            {
                _root.RemoveChild(_editorObjectsRoot);
            }

            _editorObjectsRoot.QueueFree();
        }

        _editorObjectsRoot = new Node3D { Name = "EditorObjectsRoot" };
        _root.AddChild(_editorObjectsRoot);
        _editorResourceViews.Clear();
        _editorWatchtowers.Clear();
        _editorUnitPreviews.Clear();
        var objectsRoot = _editorObjectsRoot;

        for (var i = 0; i < doc.Nodes.Count; i++)
        {
            var node = doc.Nodes[i];
            var view = node.Kind == ResourceKind.Loam
                ? CreateLoamNode(10000 + i, node.Position)
                : CreateHearthwellNode(10000 + i, node.Position);
            objectsRoot.AddChild(view.Root);
            _editorResourceViews.Add(view);
        }

        foreach (var tower in doc.Watchtowers)
        {
            var view = CreateWatchtowerView(tower.Position);
            objectsRoot.AddChild(view.Root);
            _editorWatchtowers.Add(view);
        }

        foreach (var destructible in doc.Destructibles)
        {
            objectsRoot.AddChild(CreateDestructibleVisual(destructible.Position, destructible.Radius));
        }

        foreach (var start in doc.Starts)
        {
            objectsRoot.AddChild(CreateEditorStartMarker(start.Slot, start.Center));
        }

        foreach (var unit in doc.PreplacedUnits)
        {
            var unitPreview = CreateEditorUnitPreview(unit);
            if (!string.IsNullOrWhiteSpace(_editorPovExcludedId) &&
                string.Equals(_editorPovExcludedId, unit.Id, StringComparison.Ordinal))
            {
                unitPreview.Visible = false;
            }

            _editorUnitPreviews[unit.Id] = unitPreview;
            objectsRoot.AddChild(unitPreview);
        }

        foreach (var building in doc.PreplacedBuildings)
        {
            objectsRoot.AddChild(CreateEditorBuildingPreview(building));
        }
    }

    private Node3D CreateEditorStartMarker(int slot, Vec2 position)
    {
        var root = new Node3D
        {
            Position = new Vector3(position.X, TerrainHeightAt(position), position.Y)
        };
        var color = ColorForPlayer(slot);
        AddAuraDisc(root, 0.92f, color, 0.05f, 0.22f, AuraPattern.Mandala);
        AddCylinder(root, 0.55f, 0.67f, 0.11f, new Vector3(0f, 0.055f, 0f), color.Darkened(0.25f), 12);
        AddCylinder(root, 0.045f, 0.06f, 1.55f, new Vector3(0f, 0.82f, 0f), new Color("d6dbe3"), 6);
        AddBox(root, new Vector3(0.62f, 0.36f, 0.04f), new Vector3(0.34f, 1.38f, 0f), color, emission: true);
        AddSphere(root, 0.10f, new Vector3(0f, 1.63f, 0f), color, emission: true);
        return root;
    }

    private Node3D CreateEditorUnitPreview(PreplacedUnitDefinition unit)
    {
        var owner = ColorForPlayer(unit.OwnerSlot);
        var root = new Node3D
        {
            Position = new Vector3(unit.Position.X, TerrainHeightAt(unit.Position), unit.Position.Y)
        };
        UnitDefinition? definition = null;
        if (_catalog is not null)
        {
            _catalog.Units.TryGetValue(unit.UnitTypeId, out definition);
        }

        var imported = TryInstantiateImportedOwnedModel(unit.UnitTypeId, building: false, owner);
        if (imported is not null)
        {
            if (definition is not null)
            {
                imported.Scale = Vector3.One * UnitVisualScale(definition);
            }

            root.AddChild(imported);
        }
        else
        {
            var accent = RaceAccent(definition?.RaceId ?? RaceFromTypeId(unit.UnitTypeId));
            AddCylinder(root, 0.28f, 0.36f, 0.80f, new Vector3(0f, 0.40f, 0f), owner, 8);
            AddSphere(root, 0.24f, new Vector3(0f, 0.94f, 0f), owner.Lightened(0.18f));
            AddBox(root, new Vector3(0.12f, 0.58f, 0.12f), new Vector3(0.36f, 0.66f, 0f), accent, emission: true);
        }

        AddAuraDisc(root, 0.46f, owner, 0.035f, 0.14f, AuraPattern.Mandala);
        if (!string.Equals(unit.InitialOrder, "idle", StringComparison.OrdinalIgnoreCase))
        {
            AddCylinder(root, 0.32f, 0.32f, 0.03f, new Vector3(0f, 0.035f, 0f), new Color("9ad47a"), 16);
        }

        return root;
    }

    private Node3D CreateEditorBuildingPreview(PreplacedBuildingDefinition building)
    {
        var owner = ColorForPlayer(building.OwnerSlot);
        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        BuildingDefinition? definition = null;
        if (_catalog is not null)
        {
            _catalog.Buildings.TryGetValue(building.BuildingTypeId, out definition);
        }

        var imported = TryInstantiateImportedOwnedModel(building.BuildingTypeId, building: true, owner);
        if (imported is not null)
        {
            root.AddChild(imported);
        }
        else
        {
            var radius = definition?.Radius ?? 1.35f;
            var accent = RaceAccent(definition?.RaceId ?? RaceFromTypeId(building.BuildingTypeId));
            AddBox(root, new Vector3(radius * 1.6f, 0.2f, radius * 1.6f), new Vector3(0f, 0.1f, 0f), new Color("6f6a5e"));
            AddBox(root, new Vector3(radius * 1.15f, 0.75f, radius * 1.15f), new Vector3(0f, 0.55f, 0f), owner.Darkened(0.15f));
            AddBox(root, new Vector3(radius * 0.72f, 0.42f, radius * 0.72f), new Vector3(0f, 1.10f, 0f), accent);
            AddSphere(root, radius * 0.16f, new Vector3(0f, 1.42f, 0f), accent, emission: true);
        }

        AddAuraDisc(root, MathF.Max(1.25f, (definition?.Radius ?? 1.35f) * 0.95f), owner, 0.035f, 0.14f, AuraPattern.Mandala);
        return root;
    }

    private static string RaceFromTypeId(string typeId)
    {
        var dot = typeId.IndexOf('.');
        return dot > 0 ? typeId[..dot] : "earthans";
    }

    /// <summary>Updates the editor camera and animates water/resources without a MatchSimulation.</summary>
    public void UpdateEditorView(float cellSize, Vec2 cameraCenter, double delta)
    {
        if (_root is null || _camera is null)
        {
            return;
        }

        _time += (float)delta;
        _animationFrame++;
        UpdateCamera(cellSize, cameraCenter);

        foreach (var view in _editorResourceViews)
        {
            if (view.Glow is not null && view.GlowBaseScale is { } glowBaseScale)
            {
                view.Glow.Scale = glowBaseScale * (1f + MathF.Sin(_time * 2.6f + view.NodeId * 0.7f) * 0.08f);
            }

            if (view.Spin is not null)
            {
                view.Spin.RotateY(0.011f);
                view.Spin.Position = new Vector3(0f, view.SpinBaseY + MathF.Sin(_time * 1.6f + view.NodeId) * 0.02f, 0f);
            }

            if (view.PulseMaterials is not null && (_animationFrame & 1) == 0)
            {
                foreach (var pulse in view.PulseMaterials)
                {
                    pulse.Material.EmissionEnergyMultiplier = pulse.BaseEnergy *
                        (0.78f + 0.40f * (0.5f + 0.5f * MathF.Sin(_time * 2.2f + view.NodeId * 0.6f)));
                }
            }
        }

        foreach (var tower in _editorWatchtowers)
        {
            var pulse = 1f + MathF.Sin(_time * 2.1f + tower.Root.Position.X * 0.3f) * 0.04f;
            tower.Disc.Scale = new Vector3(pulse, 1f, pulse);
            tower.Spin?.RotateY(0.021f);
        }
    }

    /// <summary>
    /// Elevation-aware orthographic ray-pick: marches down the camera ray from max terrain
    /// height (4.5) to -1.0 testing ray Y &lt;= TerrainHeightAt(x,z) with binary refinement,
    /// falling back to the y = 0 ground plane.
    /// </summary>
    public bool TryScreenToTerrain(Vector2 screen, out Vec2 world)
    {
        world = Vec2.Zero;
        if (_camera is null || !_cameraCalibrated)
        {
            return TryScreenToWorld(screen, out world);
        }

        var local = screen - WorldMapOrigin;
        var origin = _camera.ProjectRayOrigin(local);
        var direction = _camera.ProjectRayNormal(local);
        if (MathF.Abs(direction.Y) < 1e-6f)
        {
            return TryScreenToWorld(screen, out world);
        }

        const float maxHeight = 4.5f;
        const float minHeight = -1.0f;
        var tStart = (maxHeight - origin.Y) / direction.Y;
        var tEnd = (minHeight - origin.Y) / direction.Y;
        if (tStart > tEnd)
        {
            (tStart, tEnd) = (tEnd, tStart);
        }

        var steps = Math.Max(24, (int)MathF.Ceiling((tEnd - tStart) * direction.Length() / 0.12f));
        var previousT = tStart;
        for (var i = 1; i <= steps; i++)
        {
            var t = tStart + (tEnd - tStart) * i / steps;
            var point = origin + direction * t;
            var ground = TerrainHeightAt(new Vec2(point.X, point.Z));
            if (point.Y <= ground)
            {
                var lo = previousT;
                var hi = t;
                for (var refine = 0; refine < 14; refine++)
                {
                    var mid = (lo + hi) * 0.5f;
                    var midPoint = origin + direction * mid;
                    var midGround = TerrainHeightAt(new Vec2(midPoint.X, midPoint.Z));
                    if (midPoint.Y <= midGround)
                    {
                        hi = mid;
                    }
                    else
                    {
                        lo = mid;
                    }
                }

                var hit = origin + direction * ((lo + hi) * 0.5f);
                world = new Vec2(hit.X, hit.Z);
                return true;
            }

            previousT = t;
        }

        return TryScreenToWorld(screen, out world);
    }

    private void RemoveEnvironmentNodes()
    {
        if (_root is null)
        {
            return;
        }

        foreach (var name in new[] { "Environment", "KeyLight", "FillLight", "RimLight" })
        {
            var existing = _root.GetNodeOrNull(name);
            if (existing is null)
            {
                continue;
            }

            _root.RemoveChild(existing);
            existing.QueueFree();
        }
    }

    private void BuildEnvironmentAndLights()
    {
        RemoveEnvironmentNodes();
        var look = _biome;
        var skyMaterial = new ProceduralSkyMaterial
        {
            SkyTopColor = look.SkyTop,
            SkyHorizonColor = look.SkyHorizon,
            SkyCurve = 0.18f,
            SkyEnergyMultiplier = 0.85f,
            GroundBottomColor = new Color("0a1018"),
            GroundHorizonColor = look.SkyHorizon.Darkened(0.38f),
            GroundCurve = 0.12f,
            GroundEnergyMultiplier = 0.55f,
            SunAngleMax = 28f,
            SunCurve = 0.12f
        };
        var sky = new Sky { SkyMaterial = skyMaterial };
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.85f,
            AmbientLightEnergy = look.AmbientEnergy * 0.90f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 1.0f,
            TonemapWhite = 1.0f,
            GlowEnabled = true,
            GlowIntensity = 0.32f,
            GlowStrength = 1.0f,
            GlowBloom = 0.06f,
            GlowHdrThreshold = 1.18f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive
        };
        _root!.AddChild(new WorldEnvironment { Name = "Environment", Environment = environment });

        var keyLight = new DirectionalLight3D
        {
            Name = "KeyLight",
            RotationDegrees = new Vector3(-56f, -34f, 0f),
            LightColor = look.SunColor,
            LightEnergy = look.SunEnergy * 0.86f,
            LightSpecular = 0.85f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = 90f,
            DirectionalShadowFadeStart = 0.9f,
            ShadowBias = 0.035f,
            ShadowNormalBias = 1.2f
        };
        _root.AddChild(keyLight);
        var fillLight = new DirectionalLight3D
        {
            Name = "FillLight",
            RotationDegrees = new Vector3(-32f, 148f, 0f),
            LightColor = look.FillColor,
            LightEnergy = look.FillEnergy * 0.86f,
            ShadowEnabled = false
        };
        _root.AddChild(fillLight);
        var rimLight = new DirectionalLight3D
        {
            Name = "RimLight",
            RotationDegrees = new Vector3(-24f, 64f, 0f),
            LightColor = look.RimColor,
            LightEnergy = 0.20f,
            ShadowEnabled = false
        };
        _root.AddChild(rimLight);

        _flashMesh = new SphereMesh
        {
            Radius = 1f,
            Height = 2f,
            RadialSegments = 8,
            Rings = 4
        };
        _contactShadowMesh = new QuadMesh { Size = new Vector2(1f, 1f) };
        _contactShadowMaterial = new ShaderMaterial
        {
            Shader = new Shader { Code = WorldShaders.ContactShadow },
            RenderPriority = 1
        };
    }

    private void BuildFogState(TerrainGrid grid)
    {
        _fogGridWidth = grid.Width;
        _fogGridHeight = grid.Height;
        var cellCount = grid.Width * grid.Height;
        _fogVisibilityScratch = new bool[cellCount];
        _fogExploredScratch = new bool[cellCount];
        _fogDisplay = new float[cellCount];
        _fogPixels = new byte[cellCount * 4];
        for (var index = 0; index < cellCount; index++)
        {
            _fogPixels[index * 4] = 0;
            _fogPixels[index * 4 + 1] = 0;
            _fogPixels[index * 4 + 2] = 0;
            _fogPixels[index * 4 + 3] = 255;
        }

        _fogImage = Image.CreateFromData(grid.Width, grid.Height, false, Image.Format.Rgba8, _fogPixels);
        _fogTexture = ImageTexture.CreateFromImage(_fogImage);
        _fogNeedsFullUpdate = true;
        _fogLastTick = -1;
    }

    private void UpdateFog(MatchSimulation match)
    {
        if (_fogTexture is null || _fogImage is null || _fogPixels is null ||
            _fogDisplay is null || _grid is null || _fogLastTick == match.Tick)
        {
            return;
        }

        _fogLastTick = match.Tick;
        if (_fogIgnoreOverride && _fogNeedsFullUpdate)
        {
            Array.Clear(_fogDisplay, 0, _fogDisplay.Length);
            Array.Clear(_fogPixels, 0, _fogPixels.Length);
            for (var i = 3; i < _fogPixels.Length; i += 4)
            {
                _fogPixels[i] = 255;
            }

            _fogImage.SetData(_grid.Width, _grid.Height, false, Image.Format.Rgba8, _fogPixels);
            _fogTexture.Update(_fogImage);
            _fogNeedsFullUpdate = false;
        }
        var cellCount = _grid.Width * _grid.Height;
        if (_fogVisibilityScratch is null || _fogVisibilityScratch.Length < cellCount)
        {
            _fogVisibilityScratch = new bool[cellCount];
            _fogNeedsFullUpdate = true;
        }

        if (_fogExploredScratch is null || _fogExploredScratch.Length < cellCount)
        {
            _fogExploredScratch = new bool[cellCount];
            _fogNeedsFullUpdate = true;
        }

        var visibility = _fogVisibilityScratch;
        var allVision = _fogIgnoreOverride || (_spectator && _spectatorPerspectivePlayerId is null);
        if (!allVision)
        {
            var viewerId = _spectator ? _spectatorPerspectivePlayerId!.Value : _localPlayerId;
            if (match.Players.Any(player => player.Id == viewerId))
            {
                match.CopyVisibilityTo(viewerId, visibility);
            }
            else
            {
                Array.Clear(visibility, 0, cellCount);
            }
        }

        var explored = _fogExploredScratch;
        var display = _fogDisplay;
        var pixels = _fogPixels;
        var full = _fogNeedsFullUpdate;
        var changed = false;
        for (var index = 0; index < cellCount; index++)
        {
            var visible = allVision || visibility[index];
            if (visible)
            {
                explored[index] = true;
            }

            var target = visible ? 0f : explored[index] ? 0.28f : 0.55f;
            var current = display[index];
            float next;
            if (full)
            {
                next = target;
            }
            else if (MathF.Abs(target - current) < 0.004f)
            {
                next = target;
            }
            else
            {
                next = current + (target - current) * 0.45f;
            }

            if (MathF.Abs(next - current) > 0.0005f)
            {
                changed = true;
            }

            display[index] = next;
            var value = (byte)Math.Clamp((int)MathF.Round(next * 255f), 0, 255);
            var offset = index * 4;
            if (pixels[offset] != value || pixels[offset + 1] != value || pixels[offset + 2] != value)
            {
                pixels[offset] = value;
                pixels[offset + 1] = value;
                pixels[offset + 2] = value;
                changed = true;
            }
        }

        _fogNeedsFullUpdate = false;
        if (changed)
        {
            _fogImage.SetData(_grid.Width, _grid.Height, false, Image.Format.Rgba8, pixels);
            _fogTexture.Update(_fogImage);
        }
    }

    private static Vector3 ToVector3(Color color) => new(color.R, color.G, color.B);

    private void BuildTerrain(TerrainGrid grid)
    {
        if (_terrainField is null)
        {
            return;
        }

        var tilesX = grid.Width + 2 * TerrainField.SkirtTiles;
        var tilesZ = grid.Height + 2 * TerrainField.SkirtTiles;
        var maskPixels = _terrainField.BuildMaskPixels();
        _terrainMaskPixels = maskPixels;
        _terrainMaskWidth = tilesX * TerrainField.PixelsPerTile;
        _terrainMaskHeight = tilesZ * TerrainField.PixelsPerTile;
        _terrainMaskTexture = ImageTexture.CreateFromImage(
            TerrainField.CreateMaskImage(maskPixels, _terrainMaskWidth, _terrainMaskHeight));
        var heights = _terrainField.BuildHeightPixels(out var heightWidth, out var heightHeight);
        _terrainHeightTexture = ImageTexture.CreateFromImage(
            TerrainField.CreateHeightImage(heights, heightWidth, heightHeight));
        var mesh = _terrainField.BuildTerrainMesh();
        var look = _biome;
        var material = new ShaderMaterial
        {
            Shader = new Shader { Code = WorldShaders.Terrain },
            RenderPriority = 0
        };
        _atmosphereMaterials.Add(material);
        material.SetShaderParameter("fog_tex", _fogTexture!);
        material.SetShaderParameter("fog_world_size", new Vector2(grid.Width, grid.Height));
        material.SetShaderParameter("terrain_mask_tex", _terrainMaskTexture!);
        material.SetShaderParameter("mask_world_min", new Vector2(-TerrainField.SkirtTiles, -TerrainField.SkirtTiles));
        material.SetShaderParameter("mask_world_size", new Vector2(tilesX, tilesZ));
        var fogColor = look.FogColor ?? new Color(0.018f, 0.028f, 0.044f);
        material.SetShaderParameter("playable_size", new Vector2(grid.Width, grid.Height));
        material.SetShaderParameter("water_level", TerrainField.WaterLevel);
        material.SetShaderParameter("fog_color", ToVector3(fogColor));
        material.SetShaderParameter("terrain_style", look.TerrainStyle);
        material.SetShaderParameter("accent_color", ToVector3(look.AccentColor ?? look.Ramp));
        material.SetShaderParameter("accent_strength", look.AccentStrength);
        material.SetShaderParameter("land_color", ToVector3(look.Land));
        material.SetShaderParameter("secondary_color", ToVector3(look.Land.Lerp(look.Ramp, 0.40f).Lightened(0.05f)));
        material.SetShaderParameter("cliff_color", ToVector3(look.Cliff));
        material.SetShaderParameter("shore_color", ToVector3(look.ShallowBed.Lerp(look.Land, 0.25f).Lightened(0.10f)));
        material.SetShaderParameter("shallow_bed_color", ToVector3(look.ShallowBed));
        material.SetShaderParameter("deep_bed_color", ToVector3(look.DeepBed));
        material.SetShaderParameter("road_color", ToVector3(look.Ramp.Lerp(look.Bridge, 0.40f).Lightened(0.06f)));
        (_terrainRoot ?? _root!).AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private void BuildWater(TerrainGrid grid)
    {
        if (_terrainMaskTexture is null || _terrainHeightTexture is null)
        {
            return;
        }

        var tilesX = grid.Width + 2 * TerrainField.SkirtTiles;
        var tilesZ = grid.Height + 2 * TerrainField.SkirtTiles;
        var minX = -TerrainField.SkirtTiles;
        var minZ = -TerrainField.SkirtTiles;
        var maxX = grid.Width + TerrainField.SkirtTiles;
        var maxZ = grid.Height + TerrainField.SkirtTiles;
        var vertices = new List<Vector3>
        {
            new(minX, TerrainField.WaterLevel, minZ),
            new(maxX, TerrainField.WaterLevel, minZ),
            new(minX, TerrainField.WaterLevel, maxZ),
            new(maxX, TerrainField.WaterLevel, maxZ)
        };
        var normals = new List<Vector3> { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
        var indices = new List<int> { 0, 1, 2, 1, 3, 2 };
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);

        var look = _biome;
        var material = new ShaderMaterial
        {
            Shader = new Shader { Code = WorldShaders.Water },
            RenderPriority = 1
        };
        _atmosphereMaterials.Add(material);
        material.SetShaderParameter("fog_tex", _fogTexture!);
        material.SetShaderParameter("fog_world_size", new Vector2(grid.Width, grid.Height));
        var waterFog = look.FogColor ?? new Color(0.018f, 0.028f, 0.044f);
        material.SetShaderParameter("fog_color", ToVector3(waterFog));
        material.SetShaderParameter("terrain_height_tex", _terrainHeightTexture);
        material.SetShaderParameter("terrain_mask_tex", _terrainMaskTexture);
        material.SetShaderParameter("mask_world_min", new Vector2(minX, minZ));
        material.SetShaderParameter("mask_world_size", new Vector2(tilesX, tilesZ));
        material.SetShaderParameter("playable_size", new Vector2(grid.Width, grid.Height));
        material.SetShaderParameter("water_level", TerrainField.WaterLevel);
        material.SetShaderParameter("shallow_color", ToVector3(look.ShallowWater));
        material.SetShaderParameter("wading_color", ToVector3(look.ShallowWater.Lerp(look.Foam, 0.14f).Darkened(0.10f)));
        material.SetShaderParameter("deep_color", ToVector3(look.DeepWater));
        material.SetShaderParameter("foam_color", ToVector3(look.Foam));
        (_terrainRoot ?? _root!).AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private void BuildBridgeProps(TerrainGrid grid)
    {
        if (_terrainField is null)
        {
            return;
        }

        var terrainRoot = _terrainRoot ?? _root!;
        var deckWood = new Color("7b5c3f");
        var deckWoodDark = new Color("644a34");
        var stone = new Color("8a7e6d");
        var iron = new Color("3f4650");
        var lanternGlow = new Color("ffd27a");
        var solidParts = new List<(PrimitiveMesh, Material?, Transform3D)>();
        var foamTransforms = new List<Transform3D>();

        void AddBoxPart(Vector3 size, Vector3 position, Color color)
        {
            solidParts.Add((new BoxMesh { Size = size }, MaterialFor(color), new Transform3D(Basis.Identity, position)));
        }

        void AddCylinderPart(float topRadius, float bottomRadius, float height, Vector3 position, Color color, int radialSegments)
        {
            var mesh = new CylinderMesh
            {
                TopRadius = topRadius,
                BottomRadius = bottomRadius,
                Height = height,
                RadialSegments = radialSegments,
                Rings = 1
            };
            solidParts.Add((mesh, MaterialFor(color), new Transform3D(Basis.Identity, position)));
        }

        void AddSpherePart(float radius, Vector3 position, Color color, bool emission)
        {
            var mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2f,
                RadialSegments = 10,
                Rings = 5
            };
            solidParts.Add((mesh, MaterialFor(color, emission), new Transform3D(Basis.Identity, position)));
        }

        void AddFoamRing(Vector3 position, float scale)
        {
            foamTransforms.Add(new Transform3D(
                Basis.FromEuler(new Vector3(-MathF.PI * 0.5f, 0f, 0f)).Scaled(Vector3.One * scale),
                new Vector3(position.X, TerrainField.WaterLevel + 0.012f, position.Z)));
        }

        foreach (var span in _terrainField.BridgeSpans)
        {
            var horizontal = span.Horizontal;
            var minAlong = horizontal ? span.MinX : span.MinY;
            var maxAlong = horizontal ? span.MaxX : span.MaxY;
            var minAcross = horizontal ? span.MinY : span.MinX;
            var maxAcross = horizontal ? span.MaxY : span.MaxX;
            var acrossWidth = MathF.Max(0.9f, (maxAcross - minAcross + 1) - 0.14f);
            var centerAcross = (minAcross + maxAcross + 1) * 0.5f;
            var lengthTiles = maxAlong - minAlong + 1;
            var segments = Math.Max(2, lengthTiles * 2);
            float DeckHeight(float along)
            {
                var t = Math.Clamp((along - span.CenterAlong) / span.HalfSpan, -1f, 1f);
                return 0.10f + 0.10f * (1f - t * t);
            }

            for (var seg = 0; seg < segments; seg++)
            {
                var t0 = seg / (float)segments;
                var t1 = (seg + 1) / (float)segments;
                var alongStart = minAlong + t0 * lengthTiles;
                var alongEnd = minAlong + t1 * lengthTiles;
                var alongCenter = (alongStart + alongEnd) * 0.5f;
                var deckY = DeckHeight(alongCenter);
                var alongSize = alongEnd - alongStart + 0.015f;
                var x = horizontal ? alongCenter : centerAcross;
                var z = horizontal ? centerAcross : alongCenter;
                var size = horizontal
                    ? new Vector3(alongSize, 0.085f, acrossWidth)
                    : new Vector3(acrossWidth, 0.085f, alongSize);
                AddBoxPart(size, new Vector3(x, deckY - 0.045f, z),
                    seg % 2 == 0 ? deckWood : deckWoodDark);

                // Raised parapet rails along both edges.
                foreach (var side in new[] { -1f, 1f })
                {
                    var across = centerAcross + side * (acrossWidth * 0.5f + 0.02f);
                    var px = horizontal ? alongCenter : across;
                    var pz = horizontal ? across : alongCenter;
                    var railSize = horizontal
                        ? new Vector3(alongSize + 0.02f, 0.16f, 0.055f)
                        : new Vector3(0.055f, 0.16f, alongSize + 0.02f);
                    AddBoxPart(railSize, new Vector3(px, deckY + 0.10f, pz), stone);
                }
            }

            // Stone piers down into the riverbed with water foam collars.
            var pierCount = Math.Max(1, (int)MathF.Round(lengthTiles / 2.1f));
            for (var k = 1; k <= pierCount; k++)
            {
                var frac = k / (float)(pierCount + 1);
                var along = minAlong + frac * lengthTiles;
                var topY = DeckHeight(along) - 0.06f;
                foreach (var side in new[] { -1f, 1f })
                {
                    var across = centerAcross + side * acrossWidth * 0.32f;
                    var px = horizontal ? along : across;
                    var pz = horizontal ? across : along;
                    var bedY = _terrainField.VisualHeightAt(px, pz);
                    if (bedY > TerrainField.WaterLevel - 0.015f)
                    {
                        continue;
                    }

                    var pierHeight = topY - (bedY - 0.10f);
                    if (pierHeight <= 0.08f)
                    {
                        continue;
                    }

                    AddCylinderPart(0.11f, 0.14f, pierHeight, new Vector3(px, topY - pierHeight * 0.5f, pz), stone, 7);
                    AddCylinderPart(0.135f, 0.15f, 0.07f, new Vector3(px, topY - 0.035f, pz), iron, 7);
                    AddFoamRing(new Vector3(px, 0f, pz), 0.62f + 0.10f * (k % 3));
                }
            }

            // Lantern bollards at both bridge banks.
            for (var end = 0; end <= 1; end++)
            {
                var along = end == 0 ? minAlong - 0.18f : maxAlong + 1.18f;
                foreach (var side in new[] { -1f, 1f })
                {
                    var across = centerAcross + side * (acrossWidth * 0.5f - 0.10f);
                    var px = horizontal ? along : across;
                    var pz = horizontal ? across : along;
                    var ground = _terrainField.SurfaceHeightAt(px, pz);
                    if (ground < TerrainField.WaterLevel - 0.02f)
                    {
                        continue;
                    }

                    AddCylinderPart(0.05f, 0.075f, 0.34f, new Vector3(px, ground + 0.17f, pz), iron, 6);
                    AddSpherePart(0.075f, new Vector3(px, ground + 0.40f, pz), lanternGlow, emission: true);
                }
            }
        }

        var merged = StaticMeshMerger.ComposeMergedByMaterial(solidParts);
        if (merged is not null)
        {
            terrainRoot.AddChild(new MeshInstance3D
            {
                Name = "BridgePropsSolid",
                Mesh = merged,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            });
        }

        if (foamTransforms.Count > 0)
        {
            var foamMesh = new QuadMesh { Size = new Vector2(1f, 1f) };
            var foamMaterial = new ShaderMaterial
            {
                Shader = new Shader { Code = WorldShaders.FoamRing },
                RenderPriority = 2
            };
            var foamMultiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = foamMesh,
                InstanceCount = foamTransforms.Count,
                VisibleInstanceCount = foamTransforms.Count,
                CustomAabb = WorldBatchAabb
            };
            for (var i = 0; i < foamTransforms.Count; i++)
            {
                foamMultiMesh.SetInstanceTransform(i, foamTransforms[i]);
            }

            terrainRoot.AddChild(new MultiMeshInstance3D
            {
                Name = "BridgePropsFoam",
                Multimesh = foamMultiMesh,
                MaterialOverride = foamMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    private void BuildResourceNodes(MatchSimulation match)
    {
        var loamNodes = match.Nodes.Where(node => node.Kind == ResourceKind.Loam).ToList();
        var wellNodes = match.Nodes.Where(node => node.Kind == ResourceKind.Lumen).ToList();
        var loamRuntime = TryCreateResourceBatchRuntime(ResourceKind.Loam, loamNodes, "loam_bed", "ResourceBatch_Loam");
        var wellRuntime = TryCreateResourceBatchRuntime(ResourceKind.Lumen, wellNodes, "hearthwell", "ResourceBatch_Hearthwell");
        foreach (var node in match.Nodes)
        {
            var runtime = node.Kind == ResourceKind.Loam ? loamRuntime : wellRuntime;
            if (runtime is not null)
            {
                AddBatchedResourceNode(runtime, node);
                continue;
            }

            var view = node.Kind == ResourceKind.Loam
                ? CreateLoamNode(node.Id, node.Position)
                : CreateHearthwellNode(node.Id, node.Position);
            _root!.AddChild(view.Root);
            _resourceViews.Add(node.Id, view.Root);
            _resourceAnimated.Add(node.Id, view);
        }
    }

    private ResourceBatchRuntime? TryCreateResourceBatchRuntime(
        ResourceKind kind,
        IReadOnlyList<ResourceNode> nodes,
        string modelName,
        string debugPrefix)
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        var file = ResolveResourceModelFile(modelName);
        var template = GetBatchModelTemplate(file, requireAllClips: false, BatchMaterials.EmissiveStyleResource);
        if (template is null)
        {
            return null;
        }

        var spinGroupIndex = -1;
        if (kind == ResourceKind.Loam)
        {
            if (!template.TryGetGroup("Spin", out spinGroupIndex))
            {
                return null;
            }
        }
        else
        {
            if (!template.TryGetGroup("SpinShards", out spinGroupIndex))
            {
                spinGroupIndex = template.TryGetGroup("Spin", out var fallbackSpin) ? fallbackSpin : -1;
            }
        }

        var glowGroupIndex = template.TryGetGroup("Glow", out var glowIndex) ? glowIndex : -1;
        var spinGroup = spinGroupIndex >= 0 ? template.Groups[spinGroupIndex] : null;
        var glowGroup = glowGroupIndex >= 0 ? template.Groups[glowGroupIndex] : null;
        var set = new ModelMultiMeshSet(
            template,
            _root!,
            debugPrefix,
            WorldBatchAabb,
            initialCapacity: nodes.Count,
            castShadow: true);
        set.ClearDirty();
        var identity = new FastTransform(
            new Vector3(1f, 0f, 0f),
            new Vector3(0f, 1f, 0f),
            new Vector3(0f, 0f, 1f),
            Vector3.Zero);
        var parentRest = new FastTransform[template.Groups.Count];
        for (var i = 0; i < template.Groups.Count; i++)
        {
            var parent = template.Groups[i].ParentIndex;
            parentRest[i] = parent >= 0 ? template.RestRootTransforms[parent] : identity;
        }

        var runtime = new ResourceBatchRuntime
        {
            Set = set,
            Kind = kind,
            SpinGroupIndex = spinGroupIndex,
            GlowGroupIndex = glowGroupIndex,
            SpinBaseY = spinGroup?.RestPosition.Y ?? 0f,
            GlowRestScale = glowGroup?.RestScale ?? Vector3.One,
            RestRootTransforms = template.RestRootTransforms,
            ParentRestRoot = parentRest
        };
        AddResourceExtras(kind, template, set);
        return runtime;
    }

    private void AddBatchedResourceNode(ResourceBatchRuntime runtime, ResourceNode node)
    {
        var slot = runtime.NextSlot++;
        runtime.Set.EnsureCapacity(slot + 1);
        var state = new BatchedResourceState
        {
            Runtime = runtime,
            Slot = slot,
            NodeId = node.Id,
            Position = node.Position,
            GroundY = TerrainHeightAt(node.Position),
            Transforms = new FastTransform[runtime.Set.Template.Groups.Count],
            SpinAngle = 0f,
            SpinBob = 0f
        };
        runtime.Set.SetCustomData(slot, new Color(0f, 0f, 0f, node.Id * 0.6f));
        RefreshBatchedResourceTransforms(state, node.Remaining <= 0, advanceSpin: false, updateBob: false, fullWrite: true);
        runtime.Set.SetCount(runtime.NextSlot);
        _batchedResourceStates[node.Id] = state;
    }

    private void AddResourceExtras(ResourceKind kind, BatchModelTemplate template, ModelMultiMeshSet set)
    {
        if (template.Groups.Count == 0)
        {
            return;
        }

        var rootGroup = template.Groups[0];
        if (kind == ResourceKind.Loam)
        {
            var soilA = new SphereMesh { Radius = 0.27f, Height = 0.54f, RadialSegments = 10, Rings = 5 };
            var soilB = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 10, Rings = 5 };
            var stemA = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.028f, Height = 0.24f, RadialSegments = 5, Rings = 1 };
            var stemB = new CylinderMesh { TopRadius = 0.016f, BottomRadius = 0.026f, Height = 0.21f, RadialSegments = 5, Rings = 1 };
            var stemC = new CylinderMesh { TopRadius = 0.014f, BottomRadius = 0.024f, Height = 0.19f, RadialSegments = 5, Rings = 1 };
            var tip = new SphereMesh { Radius = 0.05f, Height = 0.10f, RadialSegments = 10, Rings = 5 };
            var parts = new List<(PrimitiveMesh, Material?, Transform3D)>
            {
                (soilA, MaterialFor(new Color("4d3d2f")),
                    new Transform3D(Basis.Identity.Scaled(new Vector3(1.25f, 0.5f, 1.05f)), new Vector3(0.26f, 0.06f, -0.18f))),
                (soilB, MaterialFor(new Color("46382b")),
                    new Transform3D(Basis.Identity.Scaled(new Vector3(1.2f, 0.48f, 1.1f)), new Vector3(-0.24f, 0.05f, 0.20f))),
                (stemA, MaterialFor(new Color("527a3e")), new Transform3D(Basis.Identity, new Vector3(0.30f, 0.20f, 0.10f))),
                (stemB, MaterialFor(new Color("456c36")), new Transform3D(Basis.Identity, new Vector3(-0.27f, 0.18f, -0.12f))),
                (stemC, MaterialFor(new Color("5c8445")), new Transform3D(Basis.Identity, new Vector3(0.05f, 0.16f, 0.32f))),
                (tip, MaterialFor(new Color("6f9850")), new Transform3D(Basis.Identity, new Vector3(0.31f, 0.33f, 0.10f)))
            };
            var extrasMesh = StaticMeshComposer.Compose(parts);
            if (extrasMesh is not null)
            {
                set.AddExtraEntry(rootGroup, "ResourceBatch_LoamExtras", extrasMesh, castShadow: true);
            }

            return;
        }

        var pad = new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.48f, Height = 0.05f, RadialSegments = 10, Rings = 1 };
        var mote = new SphereMesh { Radius = 0.032f, Height = 0.064f, RadialSegments = 10, Rings = 5 };
        var moteMaterial = MaterialFor(new Color("fff0b5"), emission: true);
        var solidParts = new List<(PrimitiveMesh, Material?, Transform3D)>
        {
            (pad, MaterialFor(new Color("5a5348")), new Transform3D(Basis.Identity, new Vector3(0f, 0.025f, 0f)))
        };
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f + 0.4f;
            solidParts.Add((mote, moteMaterial, new Transform3D(
                Basis.Identity,
                new Vector3(MathF.Cos(angle) * 0.36f, 0.26f + i * 0.05f, MathF.Sin(angle) * 0.36f))));
        }

        var solidMesh = StaticMeshComposer.Compose(solidParts);
        if (solidMesh is not null)
        {
            set.AddExtraEntry(rootGroup, "ResourceBatch_WellExtras", solidMesh, castShadow: true);
        }

        var auraColor = new Color("f4d98b");
        var auraMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(auraColor.R, auraColor.G, auraColor.B, 0.16f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = auraColor,
            EmissionEnergyMultiplier = 0.5f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
            AlbedoTexture = GetPatternTexture(AuraPattern.Calligraphy)
        };
        var auraPlane = new PlaneMesh { Size = new Vector2(1.16f, 1.16f) };
        var auraMesh = StaticMeshComposer.Compose(new List<(PrimitiveMesh, Material?, Transform3D)>
        {
            (auraPlane, auraMaterial, new Transform3D(Basis.Identity, new Vector3(0f, 0.055f, 0f)))
        });
        if (auraMesh is not null)
        {
            set.AddExtraEntry(rootGroup, "ResourceBatch_WellAura", auraMesh, castShadow: false);
        }
    }

    private void RefreshBatchedResourceTransforms(
        BatchedResourceState state,
        bool depleted,
        bool advanceSpin,
        bool updateBob,
        bool fullWrite = false)
    {
        var runtime = state.Runtime;
        var template = runtime.Set.Template;
        var groups = template.Groups;
        if (state.Transforms.Length != groups.Count)
        {
            state.Transforms = new FastTransform[groups.Count];
        }

        var depletionChanged = state.Depleted != depleted;
        state.Depleted = depleted;
        if (!depleted)
        {
            if (advanceSpin)
            {
                state.SpinAngle = Mathf.PosMod(state.SpinAngle + 0.011f, MathF.Tau);
            }

            if (updateBob)
            {
                state.SpinBob = MathF.Sin(_time * 1.6f + state.NodeId) * 0.02f;
            }
        }

        var rootScale = depleted ? 0.62f : 1f;
        var rootTransform = new FastTransform(
            new Vector3(rootScale, 0f, 0f),
            new Vector3(0f, rootScale, 0f),
            new Vector3(0f, 0f, rootScale),
            new Vector3(state.Position.X, state.GroundY, state.Position.Y));
        if (fullWrite || depletionChanged)
        {
            for (var i = 0; i < groups.Count; i++)
            {
                state.Transforms[i] = FastTransform.Multiply(
                    rootTransform,
                    ComputeResourceModelTransform(runtime, state, i, depleted, _time));
            }

            foreach (var entry in runtime.Set.Entries)
            {
                entry.MultiMesh.SetInstanceTransform(state.Slot, state.Transforms[entry.Group.Index].ToGodot());
            }

            return;
        }

        if (depleted)
        {
            return;
        }

        var wrote = false;
        if (runtime.SpinGroupIndex >= 0)
        {
            var spinModel = FastTransform.Multiply(runtime.ParentRestRoot[runtime.SpinGroupIndex], ResourceSpinLocal(runtime, state));
            state.Transforms[runtime.SpinGroupIndex] = FastTransform.Multiply(rootTransform, spinModel);
            wrote = true;
        }

        if (runtime.GlowGroupIndex >= 0)
        {
            var glowModel = FastTransform.Multiply(
                runtime.ParentRestRoot[runtime.GlowGroupIndex],
                ResourceGlowLocal(runtime, state, _time));
            state.Transforms[runtime.GlowGroupIndex] = FastTransform.Multiply(rootTransform, glowModel);
            wrote = true;
        }

        if (!wrote)
        {
            return;
        }

        foreach (var entry in runtime.Set.Entries)
        {
            var groupIndex = entry.Group.Index;
            if (groupIndex == runtime.SpinGroupIndex || groupIndex == runtime.GlowGroupIndex)
            {
                entry.MultiMesh.SetInstanceTransform(state.Slot, state.Transforms[groupIndex].ToGodot());
            }
        }
    }

    private static FastTransform ComputeResourceModelTransform(
        ResourceBatchRuntime runtime,
        BatchedResourceState state,
        int groupIndex,
        bool depleted,
        float time)
    {
        if (groupIndex == runtime.SpinGroupIndex)
        {
            return FastTransform.Multiply(runtime.ParentRestRoot[groupIndex], ResourceSpinLocal(runtime, state));
        }

        if (groupIndex == runtime.GlowGroupIndex)
        {
            return depleted
                ? ZeroScaleGlow(runtime)
                : FastTransform.Multiply(runtime.ParentRestRoot[groupIndex], ResourceGlowLocal(runtime, state, time));
        }

        return runtime.RestRootTransforms[groupIndex];
    }

    private static FastTransform ResourceSpinLocal(ResourceBatchRuntime runtime, BatchedResourceState state)
    {
        var group = runtime.Set.Template.Groups[runtime.SpinGroupIndex];
        var rest = FastTransform.FromGodot(group.RestLocal);
        var rotated = RotateLocalY(rest, state.SpinAngle);
        return new FastTransform(
            rotated.X,
            rotated.Y,
            rotated.Z,
            new Vector3(0f, runtime.SpinBaseY + state.SpinBob, 0f));
    }

    private static FastTransform ResourceGlowLocal(ResourceBatchRuntime runtime, BatchedResourceState state, float time)
    {
        var group = runtime.Set.Template.Groups[runtime.GlowGroupIndex];
        var rest = FastTransform.FromGodot(group.RestLocal);
        var pulse = 1f + MathF.Sin(time * 2.6f + state.NodeId * 0.7f) * 0.08f;
        return new FastTransform(rest.X * pulse, rest.Y * pulse, rest.Z * pulse, rest.O);
    }

    private static FastTransform ZeroScaleGlow(ResourceBatchRuntime runtime)
    {
        var group = runtime.Set.Template.Groups[runtime.GlowGroupIndex];
        return new FastTransform(Vector3.Zero, Vector3.Zero, Vector3.Zero, group.RestPosition);
    }

    private Node3D? TryGetImportedModelTemplate(string fileName)
    {
        if (_gltfTemplates.TryGetValue(fileName, out var cached))
        {
            return cached;
        }

        Node3D? template = null;
        if (!string.IsNullOrWhiteSpace(_assetRoot))
        {
            var path = Path.Combine(_assetRoot, "models", fileName);
            if (File.Exists(path))
            {
                try
                {
                    var scene = RuntimeGltf.LoadScene(path, out var error);
                    if (error == Error.Ok)
                    {
                        template = scene;
                        if (template is not null)
                        {
                            template.Name = Path.GetFileNameWithoutExtension(fileName);
                        }
                    }
                    else
                    {
                        GD.PushWarning($"Could not import glTF model '{path}': {error}");
                    }
                }
                catch (Exception exception)
                {
                    GD.PushWarning($"Could not import glTF model '{path}': {exception.Message}");
                }
            }
        }

        _gltfTemplates[fileName] = template;
        return template;
    }

    private Node3D? TryInstantiateImportedModel(string fileName)
    {
        var template = TryGetImportedModelTemplate(fileName);
        return template?.Duplicate() as Node3D;
    }

    private void RecordModelFileMapping(JsonElement entry, string relativeFile)
    {
        if (!entry.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var kind = kindElement.GetString();
        if (kind is "unit" or "building")
        {
            if (entry.TryGetProperty("gameId", out var gameIdElement) &&
                gameIdElement.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(gameIdElement.GetString()))
            {
                _modelFilesById[$"{kind}:{gameIdElement.GetString()}"] = relativeFile;
            }
        }
        else if (kind == "resource")
        {
            if (entry.TryGetProperty("id", out var idElement) &&
                idElement.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(idElement.GetString()))
            {
                _modelFilesById[$"resource:{idElement.GetString()}"] = relativeFile;
            }
        }
    }

    private string? ResolveImportedModelFile(string typeId, bool building)
    {
        if (string.IsNullOrWhiteSpace(typeId) || typeId.IndexOf('.') < 0)
        {
            return null;
        }

        var key = (building ? "building:" : "unit:") + typeId;
        if (_modelFilesById.TryGetValue(key, out var mapped) && !string.IsNullOrWhiteSpace(mapped))
        {
            return mapped;
        }

        var folder = building ? "buildings" : "units";
        var sanitized = typeId.Replace('.', '_');
        if (!string.IsNullOrWhiteSpace(_assetRoot))
        {
            var glb = $"{folder}/{sanitized}.glb";
            if (File.Exists(Path.Combine(_assetRoot, "models", folder, $"{sanitized}.glb")))
            {
                return glb;
            }

            var gltf = $"{folder}/{sanitized}.gltf";
            if (File.Exists(Path.Combine(_assetRoot, "models", folder, $"{sanitized}.gltf")))
            {
                return gltf;
            }
        }

        return $"{folder}/{sanitized}.gltf";
    }

    private string ResolveResourceModelFile(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            var key = "resource:" + name;
            if (_modelFilesById.TryGetValue(key, out var mapped) && !string.IsNullOrWhiteSpace(mapped))
            {
                return mapped;
            }
        }

        if (!string.IsNullOrWhiteSpace(_assetRoot))
        {
            var glb = $"{name}.glb";
            if (File.Exists(Path.Combine(_assetRoot, "models", $"{name}.glb")))
            {
                return glb;
            }

            var gltf = $"{name}.gltf";
            if (File.Exists(Path.Combine(_assetRoot, "models", $"{name}.gltf")))
            {
                return gltf;
            }
        }

        return $"{name}.gltf";
    }

    private Node3D? TryInstantiateImportedOwnedModel(string typeId, bool building, Color owner)
    {
        var file = ResolveImportedModelFile(typeId, building);
        if (file is null)
        {
            return null;
        }

        var model = TryInstantiateImportedModel(file);
        if (model is not null)
        {
            ApplyOwnerTint(model, owner);
        }

        return model;
    }

    private static void ApplyOwnerTint(Node node, Color owner)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            var surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (var surface = 0; surface < surfaceCount; surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D material ||
                    !material.ResourceName.StartsWith("Owner", StringComparison.Ordinal))
                {
                    continue;
                }

                var tinted = (StandardMaterial3D)material.Duplicate();
                tinted.AlbedoColor = material.ResourceName switch
                {
                    "OwnerSecondary" => owner.Darkened(0.28f),
                    "OwnerAccent" => owner.Lightened(0.38f),
                    _ => owner
                };
                meshInstance.SetSurfaceOverrideMaterial(surface, tinted);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyOwnerTint(child, owner);
        }
    }

    private static List<PulsingMaterial> CollectEmissivePulseMaterials(Node root)
    {
        var sources = new List<StandardMaterial3D>();
        GatherEmissiveSources(root, sources);
        if (sources.Count == 0)
        {
            return new List<PulsingMaterial>();
        }

        var replacements = new List<StandardMaterial3D>(sources.Count);
        var pulses = new List<PulsingMaterial>(sources.Count);
        foreach (var source in sources)
        {
            var duplicate = (StandardMaterial3D)source.Duplicate();
            replacements.Add(duplicate);
            pulses.Add(new PulsingMaterial(duplicate, MathF.Max(0.25f, duplicate.EmissionEnergyMultiplier)));
        }

        ApplyPulseOverrides(root, sources, replacements);
        return pulses;
    }

    private static void GatherEmissiveSources(Node node, List<StandardMaterial3D> sources)
    {
        if (sources.Count < 4 && node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            var surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (var surface = 0; surface < surfaceCount && sources.Count < 4; surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D material ||
                    !material.EmissionEnabled ||
                    material.Emission.R + material.Emission.G + material.Emission.B <= 0.01f ||
                    material.ResourceName.StartsWith("Owner", StringComparison.Ordinal) ||
                    sources.Contains(material))
                {
                    continue;
                }

                sources.Add(material);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            GatherEmissiveSources(child, sources);
        }
    }

    private static void ApplyPulseOverrides(Node node, List<StandardMaterial3D> sources, List<StandardMaterial3D> replacements)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            var surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (var surface = 0; surface < surfaceCount; surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D material)
                {
                    continue;
                }

                var sourceIndex = sources.IndexOf(material);
                if (sourceIndex >= 0)
                {
                    meshInstance.SetSurfaceOverrideMaterial(surface, replacements[sourceIndex]);
                }
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyPulseOverrides(child, sources, replacements);
        }
    }

    private static List<PulsingMaterial>? PulseOrNull(Node root)
    {
        var pulses = CollectEmissivePulseMaterials(root);
        return pulses.Count == 0 ? null : pulses;
    }

    private BuildingBatchRuntime? GetOrCreateBuildingBatchRuntime(string typeId)
    {
        if (_buildingBatches.TryGetValue(typeId, out var existing))
        {
            return existing;
        }

        var file = ResolveImportedModelFile(typeId, building: true);
        if (file is null)
        {
            return null;
        }

        var template = GetBatchModelTemplate(file, requireAllClips: false, BatchMaterials.EmissiveStyleBuilding);
        if (template is null)
        {
            return null;
        }

        var spinIndex = template.TryGetGroup("Spin", out var spin) ? spin : -1;
        var spinInnerIndex = template.TryGetGroup("SpinInner", out var spinInner) ? spinInner : -1;
        var glowIndex = template.TryGetGroup("Glow", out var glow) ? glow : -1;
        var set = new ModelMultiMeshSet(
            template,
            _root!,
            $"BuildingBatch_{typeId.Replace('.', '_')}",
            WorldBatchAabb,
            initialCapacity: 4,
            castShadow: true);
        if (set.Entries.Count == 0)
        {
            return null;
        }

        set.ClearDirty();
        var parentRest = new FastTransform[template.Groups.Count];
        var identity = new FastTransform(new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f), Vector3.Zero);
        for (var i = 0; i < template.Groups.Count; i++)
        {
            var parent = template.Groups[i].ParentIndex;
            parentRest[i] = parent >= 0 ? template.RestRootTransforms[parent] : identity;
        }

        var runtime = new BuildingBatchRuntime
        {
            Set = set,
            Template = template,
            SpinGroupIndex = spinIndex,
            SpinInnerGroupIndex = spinInnerIndex,
            GlowGroupIndex = glowIndex,
            GlowBaseScale = glowIndex >= 0 ? template.Groups[glowIndex].RestScale : Vector3.One,
            ParentRestRoot = parentRest
        };
        _buildingBatches[typeId] = runtime;
        return runtime;
    }

    private BuildingView? TryCreateBatchedBuilding(MatchBuilding building, Color owner)
    {
        var runtime = GetOrCreateBuildingBatchRuntime(building.TypeId);
        if (runtime is null)
        {
            return null;
        }

        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        MeshInstance3D? canopyRing = null;
        StandardMaterial3D? canopyMaterial = null;
        MeshInstance3D? processionRing = null;
        StandardMaterial3D? processionMaterial = null;
        MeshInstance3D? frameRing = null;
        StandardMaterial3D? frameMaterial = null;
        if (building.TypeId == "earthans.standards_hall")
        {
            var (auraDisc, _) = AddAuraDisc(root, MathF.Max(2.4f, building.Definition.AuraRadius), RaceAccent("earthans"), 0.055f, 0.12f, AuraPattern.Calligraphy);
            auraDisc.Scale = Vector3.One;
        }
        else if (building.Definition.CanopyRadius > 0f)
        {
            (canopyRing, canopyMaterial) = AddAuraDisc(root, building.Definition.CanopyRadius, new Color("6fbf8b"), 0.04f, 0.12f, AuraPattern.Canopy);
            canopyRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        else if (building.Definition.ProcessionRadius > 0f)
        {
            (processionRing, processionMaterial) = AddAuraDisc(root, building.Definition.ProcessionRadius, new Color("ffd98a"), 0.045f, 0.14f, AuraPattern.Mandala);
            processionRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        else if (building.Definition.FrameRadius > 0f)
        {
            (frameRing, frameMaterial) = AddAuraDisc(root, building.Definition.FrameRadius, new Color("8fe6ff"), 0.04f, 0.13f, AuraPattern.Blueprint);
            frameRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        var slot = runtime.Active.Count;
        runtime.Set.EnsureCapacity(slot + 1);
        if (runtime.Set.Dirty)
        {
            foreach (var active in runtime.Active)
            {
                active.CustomDirty = true;
            }

            runtime.Set.ClearDirty();
        }

        var phase = (building.Id % 7) * 0.4f;
        var state = new BatchedBuildingState
        {
            Runtime = runtime,
            Slot = slot,
            BuildingId = building.Id,
            OwnerColor = owner,
            Phase = phase,
            CustomData = new Color(owner.R, owner.G, owner.B, phase * 1.7f),
            Position = building.Position,
            GroundY = root.Position.Y,
            HeightScale = 1f,
            Transforms = new Transform3D[runtime.Template.Groups.Count]
        };
        runtime.Active.Add(state);
        runtime.Set.SetCount(runtime.Active.Count);
        RenderBatchedBuildingState(state, updateCustom: true);
        return new BuildingView(
            root,
            null,
            building.Definition.Role,
            phase,
            building.Id,
            canopyRing,
            canopyMaterial,
            processionRing,
            processionMaterial,
            frameRing,
            frameMaterial,
            null,
            null,
            null,
            null,
            state);
    }

    private void ReleaseBatchedBuilding(BatchedBuildingState state)
    {
        var runtime = state.Runtime;
        var lastIndex = runtime.Active.Count - 1;
        if (lastIndex < 0 || state.Slot < 0 || state.Slot > lastIndex)
        {
            return;
        }

        if (state.Slot != lastIndex)
        {
            var moved = runtime.Active[lastIndex];
            runtime.Active[state.Slot] = moved;
            moved.Slot = state.Slot;
            moved.CustomDirty = true;
        }

        runtime.Active.RemoveAt(lastIndex);
        runtime.Set.SetCount(runtime.Active.Count);
        state.Slot = -1;
    }

    private void RenderBatchedBuildings()
    {
        if (_buildingBatches.Count == 0)
        {
            return;
        }

        foreach (var batch in _buildingBatches.Values)
        {
            if (batch.Set.Dirty)
            {
                foreach (var state in batch.Active)
                {
                    state.CustomDirty = true;
                }

                batch.Set.ClearDirty();
            }

            for (var i = 0; i < batch.Active.Count; i++)
            {
                RenderBatchedBuildingState(batch.Active[i], updateCustom: false);
            }
        }
    }

    private void RenderBatchedBuildingState(BatchedBuildingState state, bool updateCustom)
    {
        var runtime = state.Runtime;
        var template = runtime.Template;
        var groups = template.Groups;
        if (state.Transforms.Length != groups.Count)
        {
            state.Transforms = new Transform3D[groups.Count];
        }

        var rootTransform = new FastTransform(
            new Vector3(1f, 0f, 0f),
            new Vector3(0f, state.HeightScale, 0f),
            new Vector3(0f, 0f, 1f),
            new Vector3(state.Position.X, state.GroundY, state.Position.Y));
        for (var i = 0; i < groups.Count; i++)
        {
            if (!groups[i].HasMesh)
            {
                continue;
            }

            var group = groups[i];
            FastTransform model;
            if (i == runtime.SpinGroupIndex)
            {
                model = FastTransform.Multiply(
                    runtime.ParentRestRoot[i],
                    RotateLocalY(FastTransform.FromGodot(group.RestLocal), state.SpinAngle));
            }
            else if (i == runtime.SpinInnerGroupIndex)
            {
                model = FastTransform.Multiply(
                    runtime.ParentRestRoot[i],
                    RotateLocalY(FastTransform.FromGodot(group.RestLocal), state.SpinInnerAngle));
            }
            else if (i == runtime.GlowGroupIndex)
            {
                var pulse = 1f + MathF.Sin(_time * 2.4f + state.Phase * 1.7f) * 0.08f;
                var rest = FastTransform.FromGodot(group.RestLocal);
                var local = new FastTransform(rest.X * pulse, rest.Y * pulse, rest.Z * pulse, rest.O);
                model = FastTransform.Multiply(runtime.ParentRestRoot[i], local);
            }
            else
            {
                model = template.RestRootTransforms[i];
            }

            state.Transforms[i] = FastTransform.Multiply(rootTransform, model).ToGodot();
        }

        var writeCustom = updateCustom || state.CustomDirty;
        var slot = state.Slot;
        foreach (var entry in runtime.Set.Entries)
        {
            var multiMesh = entry.MultiMesh;
            multiMesh.SetInstanceTransform(slot, state.Transforms[entry.Group.Index]);
            if (writeCustom && entry.NeedsCustomData)
            {
                multiMesh.SetInstanceCustomData(slot, state.CustomData);
            }
        }

        if (writeCustom)
        {
            state.CustomDirty = false;
        }
    }

    private static FastTransform RotateLocalY(in FastTransform rest, float angle)
    {
        var cos = MathF.Cos(angle);
        var sin = MathF.Sin(angle);
        static Vector3 Rotate(in FastTransform t, in Vector3 v, float c, float s) => new(
            c * v.X + s * v.Z,
            v.Y,
            -s * v.X + c * v.Z);
        return new FastTransform(
            Rotate(rest, rest.X, cos, sin),
            Rotate(rest, rest.Y, cos, sin),
            Rotate(rest, rest.Z, cos, sin),
            rest.O);
    }

    private void CacheBuildingBoundsFromTemplate(string typeId, BatchModelTemplate template)
    {
        if (_buildingBoundsByType.ContainsKey(typeId))
        {
            return;
        }

        var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        var any = false;
        foreach (var group in template.Groups)
        {
            if (group.RestMesh is null)
            {
                continue;
            }

            var aabb = group.RestMesh.GetAabb();
            var model = template.RestRootTransforms[group.Index];
            for (var corner = 0; corner < 8; corner++)
            {
                var local = aabb.Position + new Vector3(
                    (corner & 1) != 0 ? aabb.Size.X : 0f,
                    (corner & 2) != 0 ? aabb.Size.Y : 0f,
                    (corner & 4) != 0 ? aabb.Size.Z : 0f);
                var point = new Vector3(
                    model.X.X * local.X + model.Y.X * local.Y + model.Z.X * local.Z + model.O.X,
                    model.X.Y * local.X + model.Y.Y * local.Y + model.Z.Y * local.Z + model.O.Y,
                    model.X.Z * local.X + model.Y.Z * local.Y + model.Z.Z * local.Z + model.O.Z);
                min = new Vector3(MathF.Min(min.X, point.X), MathF.Min(min.Y, point.Y), MathF.Min(min.Z, point.Z));
                max = new Vector3(MathF.Max(max.X, point.X), MathF.Max(max.Y, point.Y), MathF.Max(max.Z, point.Z));
                any = true;
            }
        }

        if (!any || !float.IsFinite(max.Y) || max.Y <= 0.1f)
        {
            return;
        }

        var footprint = MathF.Max(MathF.Max(MathF.Abs(min.X), MathF.Abs(max.X)), MathF.Max(MathF.Abs(min.Z), MathF.Abs(max.Z)));
        if (!float.IsFinite(footprint) || footprint <= 0.05f)
        {
            footprint = 0.5f;
        }

        _buildingBoundsByType[typeId] = new UnitModelBounds(max.Y, footprint, max.Y);
    }

    private BuildingView? TryCreateImportedBuilding(MatchBuilding building, Color owner)
    {
        var imported = TryInstantiateImportedOwnedModel(building.TypeId, building: true, owner);
        if (imported is null)
        {
            return null;
        }

        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        root.AddChild(imported);
        var spin = imported.FindChild("Spin", recursive: true, owned: false) as Node3D;
        var spinInner = imported.FindChild("SpinInner", recursive: true, owned: false) as Node3D;
        var glow = imported.FindChild("Glow", recursive: true, owned: false) as Node3D;
        var pulseMaterials = PulseOrNull(imported);
        MeshInstance3D? canopyRing = null;
        StandardMaterial3D? canopyMaterial = null;
        MeshInstance3D? processionRing = null;
        StandardMaterial3D? processionMaterial = null;
        MeshInstance3D? frameRing = null;
        StandardMaterial3D? frameMaterial = null;
        if (building.TypeId == "earthans.standards_hall")
        {
            var (auraDisc, _) = AddAuraDisc(root, MathF.Max(2.4f, building.Definition.AuraRadius), RaceAccent("earthans"), 0.055f, 0.12f, AuraPattern.Calligraphy);
            auraDisc.Scale = Vector3.One;
        }
        else if (building.Definition.CanopyRadius > 0f)
        {
            (canopyRing, canopyMaterial) = AddAuraDisc(root, building.Definition.CanopyRadius, new Color("6fbf8b"), 0.04f, 0.12f, AuraPattern.Canopy);
            canopyRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        else if (building.Definition.ProcessionRadius > 0f)
        {
            (processionRing, processionMaterial) = AddAuraDisc(root, building.Definition.ProcessionRadius, new Color("ffd98a"), 0.045f, 0.14f, AuraPattern.Mandala);
            processionRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        else if (building.Definition.FrameRadius > 0f)
        {
            (frameRing, frameMaterial) = AddAuraDisc(root, building.Definition.FrameRadius, new Color("8fe6ff"), 0.04f, 0.13f, AuraPattern.Blueprint);
            frameRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        return new BuildingView(
            root,
            spin,
            building.Definition.Role,
            (building.Id % 7) * 0.4f,
            building.OwnerId,
            canopyRing,
            canopyMaterial,
            processionRing,
            processionMaterial,
            frameRing,
            frameMaterial,
            spinInner,
            glow,
            glow?.Scale,
            pulseMaterials);
    }

    private ResourceView CreateLoamNode(int nodeId, Vec2 position)
    {
        var root = new Node3D { Position = new Vector3(position.X, TerrainHeightAt(position), position.Y) };
        var importedLoam = TryInstantiateImportedModel(ResolveResourceModelFile("loam_bed"));
        if (importedLoam is not null)
        {
            TuneLoamMaterials(importedLoam);
            root.AddChild(importedLoam);
            // Layered soil terrace + jade shoots framing the imported bed.
            AddSphere(root, 0.27f, new Vector3(0.26f, 0.06f, -0.18f), new Color("4d3d2f"), new Vector3(1.25f, 0.5f, 1.05f));
            AddSphere(root, 0.22f, new Vector3(-0.24f, 0.05f, 0.20f), new Color("46382b"), new Vector3(1.2f, 0.48f, 1.1f));
            AddCylinder(root, 0.018f, 0.028f, 0.24f, new Vector3(0.30f, 0.20f, 0.10f), new Color("527a3e"), 5);
            AddCylinder(root, 0.016f, 0.026f, 0.21f, new Vector3(-0.27f, 0.18f, -0.12f), new Color("456c36"), 5);
            AddCylinder(root, 0.014f, 0.024f, 0.19f, new Vector3(0.05f, 0.16f, 0.32f), new Color("5c8445"), 5);
            AddSphere(root, 0.05f, new Vector3(0.31f, 0.33f, 0.10f), new Color("6f9850"), emission: false);
            var importedSpin = importedLoam.FindChild("Spin", recursive: true, owned: false) as Node3D;
            var importedGlow = importedLoam.FindChild("Glow", recursive: true, owned: false) as Node3D;
            return new ResourceView(
                root,
                importedSpin,
                importedGlow,
                nodeId,
                importedSpin?.Position.Y ?? 0.40f,
                PulseOrNull(importedLoam),
                importedGlow?.Scale);
        }

        var soil = new Color("4a3b2e");
        var loam = new Color("6e8f4f");
        var jade = new Color("a9d37d");

        AddCylinder(root, 0.22f, 0.32f, 0.13f, new Vector3(-0.10f, 0.07f, 0.06f), soil, 7);
        AddCylinder(root, 0.18f, 0.28f, 0.11f, new Vector3(0.14f, 0.06f, 0.10f), soil, 7);
        AddCylinder(root, 0.16f, 0.24f, 0.10f, new Vector3(0.02f, 0.05f, -0.16f), soil, 7);
        AddSphere(root, 0.16f, new Vector3(0.02f, 0.12f, 0.02f), new Color("7ea658"), new Vector3(1.2f, 0.55f, 1.2f));
        AddCylinder(root, 0.025f, 0.035f, 0.26f, new Vector3(-0.13f, 0.22f, -0.02f), jade, 6);
        AddCylinder(root, 0.022f, 0.030f, 0.20f, new Vector3(0.18f, 0.19f, 0.02f), jade, 6);
        AddCylinder(root, 0.020f, 0.028f, 0.17f, new Vector3(0.05f, 0.17f, 0.19f), jade, 6);
        return new ResourceView(root, null, null, nodeId);
    }

    private static void TuneLoamMaterials(Node node)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            var surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (var surface = 0; surface < surfaceCount; surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D material)
                {
                    continue;
                }

                if (material.AlbedoTexture is not null)
                {
                    continue;
                }

                // Authored emissive helper material must keep its own color/emission.
                if (string.Equals(material.ResourceName, "MoteGlow", StringComparison.Ordinal))
                {
                    continue;
                }

                var name = material.ResourceName;
                var albedo = material.AlbedoColor;
                var greenish = albedo.G > albedo.R * 1.12f && albedo.G > albedo.B * 1.12f;
                if (!name.StartsWith("Jade", StringComparison.Ordinal) &&
                    !name.StartsWith("Dew", StringComparison.Ordinal) && !greenish)
                {
                    continue;
                }

                var tuned = (StandardMaterial3D)material.Duplicate();
                var brightLeaf = name.Contains("Leaf", StringComparison.Ordinal) ||
                                 (name.Length == 0 && albedo.G > 0.65f);
                tuned.AlbedoColor = name.StartsWith("Dew", StringComparison.Ordinal)
                    ? new Color("567a44")
                    : brightLeaf
                        ? new Color("3a6334")
                        : new Color("2b5128");
                tuned.EmissionEnabled = true;
                tuned.Emission = new Color("25351a");
                tuned.EmissionEnergyMultiplier = 0.18f;

                meshInstance.SetSurfaceOverrideMaterial(surface, tuned);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            TuneLoamMaterials(child);
        }
    }

    private ResourceView CreateHearthwellNode(int nodeId, Vec2 position)
    {
        var root = new Node3D { Position = new Vector3(position.X, TerrainHeightAt(position), position.Y) };
        var importedWell = TryInstantiateImportedModel(ResolveResourceModelFile("hearthwell"));
        if (importedWell is not null)
        {
            root.AddChild(importedWell);
            AddCylinder(root, 0.42f, 0.48f, 0.05f, new Vector3(0f, 0.025f, 0f), new Color("5a5348"), 10);
            var (wellDisc, wellMaterial) = AddAuraDisc(root, 0.58f, new Color("f4d98b"), 0.055f, 0.16f, AuraPattern.Calligraphy);
            wellMaterial.EmissionEnergyMultiplier = 0.5f;
            for (var i = 0; i < 4; i++)
            {
                var angle = i * MathF.PI * 0.5f + 0.4f;
                AddSphere(
                    root,
                    0.032f,
                    new Vector3(MathF.Cos(angle) * 0.36f, 0.26f + i * 0.05f, MathF.Sin(angle) * 0.36f),
                    new Color("fff0b5"),
                    emission: true);
            }
            var importedSpin = importedWell.FindChild("SpinShards", recursive: true, owned: false) as Node3D;
            var importedGlow = importedWell.FindChild("GlowCore", recursive: true, owned: false) as Node3D;
            return new ResourceView(
                root,
                importedSpin,
                importedGlow,
                nodeId,
                importedSpin?.Position.Y ?? 0.24f,
                PulseOrNull(importedWell),
                importedGlow?.Scale);
        }

        var stone = new Color("3f4854");
        var glow = new Color("f4d98b");
        var accent = new Color("fff0b5");

        AddCylinder(root, 0.34f, 0.40f, 0.12f, new Vector3(0f, 0.06f, 0f), stone, 9);
        AddCylinder(root, 0.24f, 0.30f, 0.05f, new Vector3(0f, 0.13f, 0f), new Color("5d6672"), 9);
        var glowNode = AddSphere(
            root,
            0.18f,
            new Vector3(0f, 0.18f, 0f),
            glow,
            new Vector3(1f, 0.55f, 1f),
            emission: true);
        var spin = new Node3D { Position = new Vector3(0f, 0.24f, 0f) };
        root.AddChild(spin);
        for (var i = 0; i < 5; i++)
        {
            var angle = i * MathF.PI * 2f / 5f;
            var shard = AddCylinder(
                spin,
                0.0f,
                0.075f,
                0.36f,
                new Vector3(MathF.Cos(angle) * 0.21f, 0.15f, MathF.Sin(angle) * 0.21f),
                accent,
                4,
                emission: true);
            shard.RotationDegrees = new Vector3(i % 2 == 0 ? 12f : -10f, i * 37f, i % 2 == 0 ? -9f : 8f);
        }

        return new ResourceView(root, spin, glowNode, nodeId, 0.24f, null, glowNode.Scale);
    }

    private bool HideEnemy(
        MatchSimulation match,
        int ownerId,
        int entityId,
        Vec2 position,
        MatchUnit? unit = null,
        bool useVisibleScratch = false)
    {
        if (_fogIgnoreOverride)
        {
            return false;
        }

        if (!_spectator)
        {
            if (ownerId == _localPlayerId || !match.ArePlayersHostile(_localPlayerId, ownerId))
            {
                return false;
            }

            if (useVisibleScratch)
            {
                return !_visibleEnemyScratch.Contains(entityId);
            }

            return unit is not null
                ? !match.IsUnitVisibleTo(_localPlayerId, unit)
                : !match.IsPositionVisibleTo(_localPlayerId, position);
        }

        if (_spectatorPerspectivePlayerId is not int viewerId || ownerId == viewerId)
        {
            return false;
        }

        return unit is not null
            ? !match.IsUnitVisibleTo(viewerId, unit)
            : !match.IsPositionVisibleTo(viewerId, position);
    }

    private void SyncBuildings(MatchSimulation match, MatchObservation observation, float cellSize)
    {
        _visibleEnemyScratch.Clear();
        foreach (var entity in observation.VisibleEnemies)
        {
            if (entity.IsBuilding)
            {
                _visibleEnemyScratch.Add(entity.EntityId);
            }
        }

        _aliveIdScratch.Clear();
        foreach (var building in match.Buildings)
        {
            if (!building.IsAlive)
            {
                continue;
            }

            _aliveIdScratch.Add(building.Id);
            if (HideEnemy(match, building.OwnerId, building.Id, building.Position, useVisibleScratch: true))
            {
                RemoveView(_buildingViews, building.Id);
                continue;
            }

            if (!_buildingViews.ContainsKey(building.Id))
            {
                var view = CreateBuilding(building, cellSize);
                if (view.Batched is not null)
                {
                    CacheBuildingBoundsFromTemplate(building.TypeId, view.Batched.Runtime.Template);
                }
                else
                {
                    CacheBuildingBounds(building.TypeId, view.Root);
                }

                _root!.AddChild(view.Root);
                _buildingViews.Add(building.Id, view);
            }
        }

        foreach (var pair in _buildingViews)
        {
            if (!_aliveIdScratch.Contains(pair.Key))
            {
                SpawnDeathBurst(pair.Value.Root.Position, ColorForPlayer(pair.Value.OwnerId).Lightened(0.18f), 2.2f);
            }
        }
        RemoveDeadViews(_buildingViews);

        foreach (var building in match.Buildings)
        {
            if (!_buildingViews.TryGetValue(building.Id, out var view))
            {
                continue;
            }

            view.Root.Position = new Vector3(
                building.Position.X,
                TerrainHeightAt(building.Position),
                building.Position.Y);
            var progress = building.IsComplete
                ? 1f
                : Math.Clamp((float)building.BuildProgressTicks / Math.Max(1, building.BuildTicksRequired), 0f, 1f);
            view.Root.Scale = new Vector3(1f, MathF.Max(0.22f, 0.25f + 0.75f * progress), 1f);
            if (view.Batched is { } batchedBuilding)
            {
                batchedBuilding.Position = building.Position;
                batchedBuilding.GroundY = view.Root.Position.Y;
                batchedBuilding.HeightScale = view.Root.Scale.Y;
            }

            UpdateConstructionVisual(building, view, match, progress);
        }
    }

    private void UpdateConstructionVisual(MatchBuilding building, BuildingView view, MatchSimulation match, float progress)
    {
        if (building.IsComplete)
        {
            if (_constructionVisuals.TryGetValue(building.Id, out var existing))
            {
                existing.Root.Visible = false;
                _constructionVisuals.Remove(building.Id);
            }

            return;
        }

        if (!_constructionVisuals.TryGetValue(building.Id, out var state))
        {
            state = CreateConstructionVisual(view.Root, building);
            _constructionVisuals[building.Id] = state;
        }

        state.Root.Visible = true;
        state.Progress = progress;
        state.PowerStalled = building.IsPowerStalled;
        state.DraftStalled = building.IsDraftStalled;
        state.InCanopy = building.ConstructionMode == ConstructionMode.WorkerMutate
            ? match.IsInOwnCanopy(building.OwnerId, building.Position)
            : false;
        state.InFrame = building.ConstructionMode == ConstructionMode.EchoDraft &&
                        match.IsInOwnFrame(building.OwnerId, building.Position);
    }

    private ConstructionVisualState CreateConstructionVisual(Node3D parent, MatchBuilding building)
    {
        var root = new Node3D { Name = "ConstructionVfx" };
        parent.AddChild(root);
        var mode = building.ConstructionMode;
        var radius = MathF.Max(0.75f, building.Radius);
        var materials = new List<StandardMaterial3D>();
        StandardMaterial3D Emissive(Color color, float energy, float alpha = 1f)
        {
            var material = new StandardMaterial3D
            {
                AlbedoColor = new Color(color.R, color.G, color.B, alpha),
                Roughness = 0.42f,
                Metallic = 0.10f,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = energy,
                Transparency = alpha < 0.999f ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
                ShadingMode = alpha < 0.999f ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel
            };
            materials.Add(material);
            return material;
        }

        var state = new ConstructionVisualState
        {
            Root = root,
            Mode = mode,
            Materials = materials,
            BuildingId = building.Id,
            Phase = (building.Id % 9) * 0.7f
        };

        switch (mode)
        {
            case ConstructionMode.WorkerMutate:
            case ConstructionMode.CanopySeed:
            {
                var podColor = mode == ConstructionMode.WorkerMutate ? new Color("8cffb4") : new Color("a8e66f");
                var podMaterial = Emissive(podColor, 1.6f);
                var tendrilMaterial = Emissive(new Color("4f9c62"), 0.65f);
                var core = AddSphere(root, radius * 0.44f, new Vector3(0f, radius * 0.42f, 0f), podColor, new Vector3(1f, 0.84f, 1f));
                core.MaterialOverride = podMaterial;
                state.PodCore = core;
                state.Parts.Add(core);
                for (var i = 0; i < 5; i++)
                {
                    var angle = i * MathF.Tau / 5f + 0.3f;
                    var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
                    var tendril = AddCylinder(
                        root,
                        radius * 0.07f,
                        radius * 0.13f,
                        radius * (0.60f + (i % 2) * 0.18f),
                        dir * radius * 0.48f + new Vector3(0f, radius * 0.28f, 0f),
                        new Color("4f9c62"),
                        6,
                        new Vector3(MathF.Sin(angle) * 32f, 0f, -MathF.Cos(angle) * 32f));
                    tendril.MaterialOverride = tendrilMaterial;
                    state.SparkParts.Add(tendril);
                }

                var budMaterial = Emissive(new Color("d8ff9a"), 1.1f);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f + 0.8f;
                    var bud = AddSphere(
                        root,
                        radius * 0.16f,
                        new Vector3(MathF.Cos(angle) * radius * 0.55f, radius * 0.56f + i * 0.12f, MathF.Sin(angle) * radius * 0.55f),
                        new Color("d8ff9a"));
                    bud.MaterialOverride = budMaterial;
                    state.SparkParts.Add(bud);
                }

                var beacon = AddSphere(root, 0.10f, new Vector3(0f, radius * 1.10f, 0f), new Color("ffb36b"));
                beacon.MaterialOverride = Emissive(new Color("ffb36b"), 2.2f);
                beacon.Visible = false;
                state.StalledBeacon = beacon;
                break;
            }
            case ConstructionMode.AutonomousWarp:
            {
                var ghostMaterial = Emissive(new Color("ffe6a3"), 1.0f, 0.28f);
                var ghost = AddBox(
                    root,
                    new Vector3(radius * 1.1f, radius * 1.25f, radius * 1.1f),
                    new Vector3(0f, radius * 0.64f, 0f),
                    new Color("ffe6a3"));
                ghost.MaterialOverride = ghostMaterial;
                state.GhostSilhouette = ghost;
                state.Parts.Add(ghost);
                var cap = AddCylinder(
                    root,
                    radius * 0.25f,
                    radius * 0.62f,
                    radius * 0.55f,
                    new Vector3(0f, radius * 1.48f, 0f),
                    new Color("ffe6a3"),
                    6);
                cap.MaterialOverride = ghostMaterial;
                state.Parts.Add(cap);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.Tau / 4f + 0.4f;
                    var pillar = AddCylinder(
                        root,
                        radius * 0.055f,
                        radius * 0.075f,
                        radius * 1.3f,
                        new Vector3(MathF.Cos(angle) * radius * 0.85f, radius * 0.65f, MathF.Sin(angle) * radius * 0.85f),
                        new Color("ffe6a3"),
                        5);
                    pillar.MaterialOverride = ghostMaterial;
                    state.Parts.Add(pillar);
                }

                var beacon = AddSphere(root, 0.12f, new Vector3(0f, radius * 1.75f, 0f), new Color("ffb347"));
                beacon.MaterialOverride = Emissive(new Color("ffb347"), 3.0f);
                beacon.Visible = false;
                state.StalledBeacon = beacon;
                break;
            }
            case ConstructionMode.EchoDraft:
            case ConstructionMode.FrameRemote:
            {
                var wireMaterial = Emissive(new Color("8fe6ff"), 1.5f);
                var ghostMaterial = Emissive(new Color("8fe6ff"), 0.7f, 0.20f);
                var w = radius * 1.05f;
                var h = radius * 1.15f;
                var centerY = h * 0.5f + 0.08f;
                var ghost = AddBox(
                    root,
                    new Vector3(w, h, w),
                    new Vector3(0f, centerY, 0f),
                    new Color("8fe6ff"));
                ghost.MaterialOverride = ghostMaterial;
                state.GhostSilhouette = ghost;
                state.Parts.Add(ghost);

                void AddEdge(Vector3 size, Vector3 position)
                {
                    var edge = AddBox(root, size, position, new Color("8fe6ff"));
                    edge.MaterialOverride = wireMaterial;
                    edge.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    state.Parts.Add(edge);
                }

                var hw = w * 0.5f;
                var hz = w * 0.5f;
                foreach (var x in new[] { -hw, hw })
                {
                    foreach (var z in new[] { -hz, hz })
                    {
                        AddEdge(new Vector3(0.035f, h, 0.035f), new Vector3(x, centerY, z));
                    }
                }

                foreach (var y in new[] { 0.08f, h + 0.08f })
                {
                    foreach (var z in new[] { -hz, hz })
                    {
                        AddEdge(new Vector3(w, 0.035f, 0.035f), new Vector3(0f, y, z));
                    }

                    foreach (var x in new[] { -hw, hw })
                    {
                        AddEdge(new Vector3(0.035f, 0.035f, w), new Vector3(x, y, 0f));
                    }
                }

                var echoMaterial = Emissive(new Color("d6f8ff"), 1.5f, 0.58f);
                var echo = AddCapsule(
                    root,
                    0.15f,
                    0.62f,
                    new Vector3(radius * 0.72f, 0.42f, radius * 0.34f),
                    new Color("d6f8ff"));
                echo.MaterialOverride = echoMaterial;
                state.EchoSilhouette = echo;
                state.Parts.Add(echo);

                var frameMaterial = Emissive(new Color("8fe6ff"), 1.2f, 0.25f);
                var frameGlow = AddCylinder(
                    root,
                    radius * 1.42f,
                    radius * 1.42f,
                    0.025f,
                    new Vector3(0f, 0.055f, 0f),
                    new Color("8fe6ff"),
                    28);
                frameGlow.MaterialOverride = frameMaterial;
                frameGlow.Visible = false;
                state.FrameGlow = frameGlow;
                state.Parts.Add(frameGlow);

                var beacon = AddSphere(root, 0.10f, new Vector3(0f, h + 0.32f, 0f), new Color("ffb36b"));
                beacon.MaterialOverride = Emissive(new Color("ffb36b"), 2.4f);
                beacon.Visible = false;
                state.StalledBeacon = beacon;
                break;
            }
            default:
            {
                // Earthans WorkerChannel: lacquer scaffolding/frame + worker build sparks.
                var scaffoldMaterial = Emissive(new Color("8f5a3a"), 0.35f);
                var lacquerMaterial = Emissive(new Color("c77045"), 0.55f);
                var goldMaterial = Emissive(new Color("e2b85f"), 0.85f);
                var height = radius * 1.45f;
                foreach (var x in new[] { -radius * 0.78f, radius * 0.78f })
                {
                    foreach (var z in new[] { -radius * 0.78f, radius * 0.78f })
                    {
                        var post = AddCylinder(root, 0.055f, 0.075f, height, new Vector3(x, height * 0.5f, z), new Color("8f5a3a"), 6);
                        post.MaterialOverride = scaffoldMaterial;
                        state.Parts.Add(post);
                    }
                }

                foreach (var y in new[] { height * 0.32f, height * 0.78f })
                {
                    foreach (var z in new[] { -radius * 0.78f, radius * 0.78f })
                    {
                        var beam = AddBox(root, new Vector3(radius * 1.64f, 0.065f, 0.065f), new Vector3(0f, y, z), new Color("c77045"));
                        beam.MaterialOverride = lacquerMaterial;
                        state.Parts.Add(beam);
                    }

                    foreach (var x in new[] { -radius * 0.78f, radius * 0.78f })
                    {
                        var beam = AddBox(root, new Vector3(0.065f, 0.065f, radius * 1.64f), new Vector3(x, y, 0f), new Color("c77045"));
                        beam.MaterialOverride = lacquerMaterial;
                        state.Parts.Add(beam);
                    }
                }

                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.Tau / 4f + 0.3f;
                    var spark = AddSphere(
                        root,
                        0.065f,
                        new Vector3(MathF.Cos(angle) * radius * 0.72f, height * 0.62f + i * 0.08f, MathF.Sin(angle) * radius * 0.72f),
                        new Color("ffd27a"));
                    spark.MaterialOverride = goldMaterial;
                    spark.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                    state.SparkParts.Add(spark);
                }

                _ = scaffoldMaterial;
                _ = lacquerMaterial;
                _ = goldMaterial;
                break;
            }
        }

        return state;
    }

    private void AnimateConstructionVisuals(double delta)
    {
        foreach (var pair in _constructionVisuals)
        {
            var state = pair.Value;
            if (state.Root is null || !GodotObject.IsInstanceValid(state.Root) || !state.Root.Visible)
            {
                continue;
            }

            if (state.Root.GetParent() is Node3D parent && parent.Scale.Y > 0.01f)
            {
                state.Root.Scale = new Vector3(1f, 1f / parent.Scale.Y, 1f);
            }

            state.Phase += (float)delta;
            var phase = state.Phase;
            var pulse = 0.5f + 0.5f * MathF.Sin(phase * 3.2f);
            switch (state.Mode)
            {
                case ConstructionMode.WorkerMutate:
                case ConstructionMode.CanopySeed:
                {
                    if (state.PodCore is not null)
                    {
                        var beat = 1f + MathF.Sin(phase * 3.6f) * 0.11f;
                        state.PodCore.Scale = new Vector3(beat, beat * 0.86f, beat);
                    }

                    var strong = state.InCanopy ? 2.4f : 1.5f;
                    foreach (var material in state.Materials)
                    {
                        material.EmissionEnergyMultiplier = material.Emission == new Color("ffb36b")
                            ? (state.DraftStalled ? 1.2f + pulse * 2.4f : 0.2f)
                            : strong * (0.72f + pulse * 0.5f);
                    }

                    if (state.StalledBeacon is not null)
                    {
                        state.StalledBeacon.Visible = state.DraftStalled;
                    }

                    break;
                }
                case ConstructionMode.AutonomousWarp:
                {
                    var stalled = state.PowerStalled;
                    foreach (var material in state.Materials)
                    {
                        if (material.Emission == new Color("ffb347"))
                        {
                            material.EmissionEnergyMultiplier = stalled ? 1.4f + pulse * 3.2f : 0.2f;
                            continue;
                        }

                        var baseColor = new Color("ffe6a3");
                        var stallColor = new Color("ffb347");
                        material.Emission = stalled ? baseColor.Lerp(stallColor, 0.55f + 0.45f * pulse) : baseColor;
                        material.AlbedoColor = new Color(material.Emission.R, material.Emission.G, material.Emission.B, 0.22f + 0.12f * pulse);
                        material.EmissionEnergyMultiplier = stalled ? 1.2f + pulse * 1.8f : 0.85f + pulse * 0.35f;
                    }

                    if (state.GhostSilhouette is not null)
                    {
                        var scale = stalled ? 0.97f + 0.05f * MathF.Sin(phase * 28f) : 0.96f + 0.05f * pulse;
                        state.GhostSilhouette.Scale = new Vector3(scale, 0.96f + 0.08f * pulse, scale);
                    }

                    if (state.StalledBeacon is not null)
                    {
                        state.StalledBeacon.Visible = stalled;
                        state.StalledBeacon.Position = new Vector3(0f, state.StalledBeacon.Position.Y + (stalled ? MathF.Sin(phase * 18f) * 0.02f : 0f), 0f);
                    }

                    break;
                }
                case ConstructionMode.EchoDraft:
                case ConstructionMode.FrameRemote:
                {
                    var stalled = state.DraftStalled;
                    foreach (var material in state.Materials)
                    {
                        if (material.Emission == new Color("ffb36b"))
                        {
                            material.EmissionEnergyMultiplier = stalled ? 1.2f + pulse * 2.6f : 0.2f;
                            continue;
                        }

                        if (material.Transparency == BaseMaterial3D.TransparencyEnum.Alpha && material.AlbedoColor.B > material.AlbedoColor.R)
                        {
                            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                        }

                        var color = stalled ? new Color("ffb36b") : new Color("8fe6ff");
                        material.Emission = material.Emission == new Color("d6f8ff")
                            ? new Color("d6f8ff").Lerp(new Color("ffb36b"), stalled ? 0.6f : 0f)
                            : color;
                        material.EmissionEnergyMultiplier = (stalled ? 0.9f : 1.2f + pulse * 0.5f) + (state.InFrame ? 0.55f : 0f);
                    }

                    if (state.EchoSilhouette is not null)
                    {
                        state.EchoSilhouette.Position = new Vector3(
                            state.EchoSilhouette.Position.X,
                            0.42f + MathF.Sin(phase * 2.7f) * 0.08f,
                            state.EchoSilhouette.Position.Z);
                        state.EchoSilhouette.RotateY((float)delta * (stalled ? 0.4f : 1.4f));
                    }

                    if (state.GhostSilhouette is not null)
                    {
                        state.GhostSilhouette.Scale = Vector3.One * (stalled ? 0.97f + 0.03f * MathF.Sin(phase * 24f) : 1f);
                    }

                    if (state.FrameGlow is not null)
                    {
                        state.FrameGlow.Visible = state.InFrame;
                        var glow = 1f + MathF.Sin(phase * 2.1f) * 0.03f;
                        state.FrameGlow.Scale = new Vector3(glow, 1f, glow);
                    }

                    if (state.StalledBeacon is not null)
                    {
                        state.StalledBeacon.Visible = stalled;
                    }

                    break;
                }
                default:
                {
                    foreach (var spark in state.SparkParts)
                    {
                        var s = 0.65f + 0.55f * (0.5f + 0.5f * MathF.Sin(phase * 9f + spark.Position.X * 3.1f));
                        spark.Scale = Vector3.One * s;
                    }

                    foreach (var material in state.Materials)
                    {
                        material.EmissionEnergyMultiplier = 0.55f + pulse * 0.75f;
                    }

                    break;
                }
            }
        }
    }

    private BuildingView CreateBuilding(MatchBuilding building, float cellSize)
    {
        var batchedView = TryCreateBatchedBuilding(building, ColorForPlayer(building.OwnerId));
        if (batchedView is not null)
        {
            return batchedView;
        }

        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        var owner = ColorForPlayer(building.OwnerId);
        var accent = RaceAccent(building.Definition.RaceId);
        var stone = new Color("6f6a5e");
        var dark = owner.Darkened(0.38f);
        var radius = building.Radius;
        var importedBuilding = TryCreateImportedBuilding(building, owner);
        if (importedBuilding is not null)
        {
            return importedBuilding;
        }

        if (building.Definition.RaceId == "earthans")
        {
            return CreateEarthansBuilding(building, owner, accent, radius);
        }

        if (building.Definition.RaceId == "choir")
        {
            return CreateChoirBuilding(building, owner, accent, radius);
        }

        if (building.Definition.RaceId == "rorgh")
        {
            return CreateRorghBuilding(building, owner, accent, radius);
        }

        if (building.Definition.RaceId == "unwritten")
        {
            return CreateUnwrittenBuilding(building, owner, accent, radius);
        }

        Node3D? spin = null;

        switch (building.Definition.Role)
        {
            case BuildingRole.Headquarters:
                AddBox(root, new Vector3(radius * 1.9f, 0.22f, radius * 1.9f), new Vector3(0f, 0.11f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.55f, 0.42f, radius * 1.55f), new Vector3(0f, 0.43f, 0f), owner.Darkened(0.18f));
                AddBox(root, new Vector3(radius * 1.15f, 0.38f, radius * 1.15f), new Vector3(0f, 0.83f, 0f), owner);
                AddBox(root, new Vector3(radius * 0.74f, 0.34f, radius * 0.74f), new Vector3(0f, 1.18f, 0f), accent.Darkened(0.1f));
                AddCylinder(root, 0.04f, radius * 0.62f, radius * 0.45f, new Vector3(0f, 1.55f, 0f), accent, 4);
                AddSphere(root, radius * 0.16f, new Vector3(0f, 1.68f, 0f), accent, emission: true);
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, 0.08f, 0.10f, radius * 0.7f, new Vector3(sx * radius * 0.78f, 0.56f, sz * radius * 0.78f), dark, 6);
                    AddSphere(root, 0.09f, new Vector3(sx * radius * 0.78f, 0.95f, sz * radius * 0.78f), accent, emission: true);
                }
                break;
            case BuildingRole.Production:
                AddBox(root, new Vector3(radius * 1.9f, 0.2f, radius * 1.9f), new Vector3(0f, 0.1f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.5f, 0.55f, radius * 1.65f), new Vector3(0f, 0.47f, 0f), owner.Darkened(0.22f));
                AddBox(root, new Vector3(radius * 1.62f, 0.12f, radius * 0.8f), new Vector3(-radius * 0.35f, 0.91f, 0f), owner).RotationDegrees = new Vector3(0f, 0f, 24f);
                AddBox(root, new Vector3(radius * 1.62f, 0.12f, radius * 0.8f), new Vector3(radius * 0.35f, 0.91f, 0f), accent).RotationDegrees = new Vector3(0f, 0f, -24f);
                AddCylinder(root, 0.12f, 0.17f, 0.8f, new Vector3(-radius * 0.55f, 1.0f, -radius * 0.42f), stone, 7);
                AddCylinder(root, 0.12f, 0.17f, 0.66f, new Vector3(-radius * 0.55f, 1.33f, -radius * 0.42f), accent, 7, emission: true);
                AddBox(root, new Vector3(radius * 0.55f, 0.34f, 0.12f), new Vector3(radius * 0.3f, 0.38f, radius * 0.8f), accent, emission: true);
                break;
            case BuildingRole.Supply:
                AddBox(root, new Vector3(radius * 1.6f, 0.14f, radius * 1.6f), new Vector3(0f, 0.07f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.15f, 0.46f, radius * 1.1f), new Vector3(-radius * 0.25f, 0.36f, 0.05f), owner.Darkened(0.2f));
                AddBox(root, new Vector3(radius * 0.8f, 0.38f, radius * 0.85f), new Vector3(radius * 0.42f, 0.31f, -radius * 0.2f), owner);
                AddBox(root, new Vector3(radius * 0.72f, 0.36f, radius * 0.72f), new Vector3(-radius * 0.1f, 0.77f, -radius * 0.15f), accent.Darkened(0.1f));
                AddCylinder(root, radius * 0.32f, radius * 0.36f, 0.58f, new Vector3(radius * 0.34f, 0.43f, radius * 0.38f), stone, 8);
                AddCylinder(root, radius * 0.36f, radius * 0.36f, 0.05f, new Vector3(radius * 0.34f, 0.74f, radius * 0.38f), accent, 8);
                break;
            case BuildingRole.Hearthtap:
                AddCylinder(root, radius * 0.85f, radius * 1.0f, 0.18f, new Vector3(0f, 0.09f, 0f), stone, 8);
                AddCylinder(root, radius * 0.52f, radius * 0.66f, 0.28f, new Vector3(0f, 0.32f, 0f), owner.Darkened(0.15f), 8);
                spin = new Node3D { Position = new Vector3(0f, 0.46f, 0f) };
                root.AddChild(spin);
                AddCylinder(spin, 0.0f, radius * 0.48f, 0.62f, new Vector3(0f, 0.31f, 0f), accent, 4, emission: true);
                AddCylinder(spin, radius * 0.48f, 0.0f, 0.42f, new Vector3(0f, 0.83f, 0f), accent, 4, emission: true);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f + MathF.PI * 0.25f;
                    AddCylinder(
                        root,
                        0.04f,
                        0.06f,
                        radius * 0.65f,
                        new Vector3(MathF.Cos(angle) * radius * 0.75f, 0.42f, MathF.Sin(angle) * radius * 0.75f),
                        owner,
                        5);
                }
                break;
            case BuildingRole.Tech:
                AddBox(root, new Vector3(radius * 1.5f, 0.18f, radius * 1.5f), new Vector3(0f, 0.09f, 0f), stone);
                AddCylinder(root, radius * 0.34f, radius * 0.5f, radius * 1.15f, new Vector3(0f, 0.72f, 0f), owner.Darkened(0.18f), 6);
                AddBox(root, new Vector3(radius * 1.35f, 0.10f, radius * 0.24f), new Vector3(0f, 1.28f, 0f), accent);
                AddBox(root, new Vector3(radius * 0.24f, 0.10f, radius * 1.35f), new Vector3(0f, 1.34f, 0f), accent);
                AddSphere(root, radius * 0.16f, new Vector3(0f, 1.56f, 0f), accent, emission: true);
                AddCylinder(root, 0.05f, 0.08f, radius * 0.9f, new Vector3(-radius * 0.48f, 0.55f, radius * 0.38f), owner, 5);
                AddCylinder(root, 0.05f, 0.08f, radius * 0.9f, new Vector3(radius * 0.48f, 0.55f, -radius * 0.38f), owner, 5);
                break;
        }

        return new BuildingView(root, spin, building.Definition.Role, (building.Id % 7) * 0.4f);
    }

    private void SyncStandards(MatchSimulation match)
    {
        var aliveIds = _aliveIdScratch;
        aliveIds.Clear();
        foreach (var standard in match.Standards)
        {
            if (!standard.IsAlive)
            {
                continue;
            }

            if (HideEnemy(match, standard.OwnerId, standard.Id, standard.Position))
            {
                if (_standardViews.TryGetValue(standard.Id, out var hidden))
                {
                    hidden.Root.Visible = false;
                }

                aliveIds.Add(standard.Id);
                continue;
            }

            aliveIds.Add(standard.Id);
            if (!_standardViews.TryGetValue(standard.Id, out var view))
            {
                view = CreateStandard(standard);
                _root!.AddChild(view.Root);
                _standardViews.Add(standard.Id, view);
            }

            view.Root.Visible = true;
            view.Root.Position = new Vector3(
                standard.Position.X,
                TerrainHeightAt(standard.Position),
                standard.Position.Y);
        }

        _removeIdScratch.Clear();
        foreach (var id in _standardViews.Keys)
        {
            if (!aliveIds.Contains(id))
            {
                _removeIdScratch.Add(id);
            }
        }

        foreach (var id in _removeIdScratch)
        {
            RemoveView(_standardViews, id);
        }
    }

    private StandardView CreateStandard(MatchStandard standard)
    {
        var root = new Node3D
        {
            Position = new Vector3(
                standard.Position.X,
                TerrainHeightAt(standard.Position),
                standard.Position.Y)
        };
        var accent = RaceAccent("earthans");
        var (ring, ringMaterial) = AddAuraDisc(root, standard.AuraRadius, accent, 0.045f, 0.24f, AuraPattern.Calligraphy);
        return new StandardView(
            root,
            ring,
            ringMaterial,
            standard.OwnerId,
            (standard.Id % 9) * 0.41f,
            standard.AuraRadius);
    }

    private void AnimateStandards(double delta)
    {
        foreach (var view in _standardViews.Values)
        {
            if (!view.Root.Visible)
            {
                continue;
            }

            var pulse = 1f + MathF.Sin((_time + view.Phase) * 2.1f) * 0.035f;
            view.Ring.Scale = new Vector3(pulse, 1f, pulse);
            var alpha = 0.17f + MathF.Sin((_time + view.Phase) * 2.4f) * 0.05f;
            view.RingMaterial.AlbedoColor = new Color(
                view.RingMaterial.AlbedoColor.R,
                view.RingMaterial.AlbedoColor.G,
                view.RingMaterial.AlbedoColor.B,
                Math.Clamp(alpha, 0.06f, 0.32f));
            var gust = MathF.Sin((_time + view.Phase) * 2.3f) * 0.55f +
                       MathF.Sin((_time + view.Phase) * 5.1f) * 0.20f;
            view.BannerRotation = new Vector3(
                MathF.Sin((_time + view.Phase) * 3.4f) * 4.5f,
                gust * 14f,
                MathF.Sin((_time + view.Phase) * 1.7f) * 4.0f);
            view.BannerScaleX = 1f + 0.07f * MathF.Sin((_time + view.Phase) * 4.6f);
        }
    }

    private void EnsureStandardBatch()
    {
        if (_standardSharedMesh is null)
        {
            var accent = RaceAccent("earthans");
            var wood = new Color("c8b68f");
            var parts = new List<(PrimitiveMesh, Material?, Transform3D)>
            {
                (new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.28f, Height = 0.10f, RadialSegments = 8, Rings = 1 },
                    MaterialFor(new Color("6f6a5e")), new Transform3D(Basis.Identity, new Vector3(0f, 0.05f, 0f))),
                (new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.05f, Height = 1.55f, RadialSegments = 6, Rings = 1 },
                    MaterialFor(wood), new Transform3D(Basis.Identity, new Vector3(0f, 0.82f, 0f))),
                (new SphereMesh { Radius = 0.065f, Height = 0.13f, RadialSegments = 10, Rings = 5 },
                    MaterialFor(accent, emission: true), new Transform3D(Basis.Identity, new Vector3(0f, 1.64f, 0f))),
                (new BoxMesh { Size = new Vector3(0.18f, 0.46f, 0.028f) },
                    MaterialFor(accent), new Transform3D(Basis.Identity, new Vector3(0.51f, 1.16f, 0.005f))),
                (new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.024f, Height = 0.34f, RadialSegments = 5, Rings = 1 },
                    MaterialFor(accent, emission: true), new Transform3D(Basis.Identity, new Vector3(-0.32f, 0.76f, 0.18f)))
            };
            _standardSharedMesh = StaticMeshMerger.ComposeMergedByMaterial(parts);
            _standardOwnerStripMesh = new BoxMesh { Size = new Vector3(0.12f, 0.30f, 0.024f) };
            _standardBannerMesh = new BoxMesh { Size = new Vector3(0.44f, 0.56f, 0.035f) };
            _standardOwnerMaterial = new StandardMaterial3D
            {
                AlbedoColor = Colors.White,
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                Roughness = 0.84f,
                Metallic = 0.02f
            };
            _standardBatchCapacity = 0;
        }
    }

    private void RenderStandards()
    {
        var count = 0;
        foreach (var standard in _standardViews.Values)
        {
            if (standard.Root.Visible)
            {
                count++;
                break;
            }
        }

        if (count == 0)
        {
            if (_standardSharedMultiMesh is not null) _standardSharedMultiMesh.VisibleInstanceCount = 0;
            if (_standardOwnerStripMultiMesh is not null) _standardOwnerStripMultiMesh.VisibleInstanceCount = 0;
            if (_standardBannerMultiMesh is not null) _standardBannerMultiMesh.VisibleInstanceCount = 0;
            return;
        }

        EnsureStandardBatch();
        if (_standardSharedMesh is null || _standardOwnerStripMesh is null ||
            _standardBannerMesh is null || _standardOwnerMaterial is null || _root is null)
        {
            return;
        }

        var capacity = _standardBatchCapacity;
        if (capacity < _standardViews.Count)
        {
            capacity = Math.Max(_standardViews.Count, Math.Max(8, _standardBatchCapacity * 2));
            _standardBatchCapacity = capacity;
            if (_standardSharedNode is null || !IsInstanceValid(_standardSharedNode))
            {
                _standardSharedNode = new MultiMeshInstance3D
                {
                    Name = "StandardSharedBatch",
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On
                };
                _root.AddChild(_standardSharedNode);
            }

            if (_standardOwnerStripNode is null || !IsInstanceValid(_standardOwnerStripNode))
            {
                _standardOwnerStripNode = new MultiMeshInstance3D
                {
                    Name = "StandardOwnerStripBatch",
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On
                };
                _root.AddChild(_standardOwnerStripNode);
            }

            if (_standardBannerNode is null || !IsInstanceValid(_standardBannerNode))
            {
                _standardBannerNode = new MultiMeshInstance3D
                {
                    Name = "StandardBannerBatch",
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On
                };
                _root.AddChild(_standardBannerNode);
            }

            _standardSharedMultiMesh = CreateStandardMultiMesh(_standardSharedMesh, capacity, useColors: false);
            _standardOwnerStripMultiMesh = CreateStandardMultiMesh(_standardOwnerStripMesh, capacity, useColors: true);
            _standardBannerMultiMesh = CreateStandardMultiMesh(_standardBannerMesh, capacity, useColors: true);
            _standardSharedNode.Multimesh = _standardSharedMultiMesh;
            _standardSharedNode.MaterialOverride = null;
            _standardOwnerStripNode.Multimesh = _standardOwnerStripMultiMesh;
            _standardOwnerStripNode.MaterialOverride = _standardOwnerMaterial;
            _standardBannerNode.Multimesh = _standardBannerMultiMesh;
            _standardBannerNode.MaterialOverride = _standardOwnerMaterial;
        }

        if (_standardSharedMultiMesh is null || _standardOwnerStripMultiMesh is null || _standardBannerMultiMesh is null)
        {
            return;
        }

        var slot = 0;
        foreach (var standard in _standardViews.Values)
        {
            if (!standard.Root.Visible)
            {
                continue;
            }

            var position = standard.Root.Position;
            var rootTransform = new Transform3D(Basis.Identity, position);
            _standardSharedMultiMesh.SetInstanceTransform(slot, rootTransform);
            _standardOwnerStripMultiMesh.SetInstanceTransform(
                slot,
                new Transform3D(Basis.Identity, position + new Vector3(0.59f, 1.02f, 0.01f)));
            var ownerColor = ColorForPlayer(standard.OwnerId);
            _standardOwnerStripMultiMesh.SetInstanceColor(slot, ownerColor.Lightened(0.26f));

            var rotation = standard.BannerRotation * (MathF.PI / 180f);
            var bannerBasis = Basis.FromEuler(rotation).Scaled(new Vector3(standard.BannerScaleX, 1f, 1f));
            _standardBannerMultiMesh.SetInstanceTransform(
                slot,
                new Transform3D(bannerBasis, position + new Vector3(0.24f, 1.26f, 0f)));
            _standardBannerMultiMesh.SetInstanceColor(slot, ownerColor);
            slot++;
        }

        _standardSharedMultiMesh.VisibleInstanceCount = slot;
        _standardOwnerStripMultiMesh.VisibleInstanceCount = slot;
        _standardBannerMultiMesh.VisibleInstanceCount = slot;
    }

    private static MultiMesh CreateStandardMultiMesh(Mesh mesh, int capacity, bool useColors)
    {
        return new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = useColors,
            Mesh = mesh,
            InstanceCount = capacity,
            VisibleInstanceCount = 0,
            CustomAabb = WorldBatchAabb
        };
    }

    private void SyncProcessionFields(MatchSimulation match)
    {
        var aliveIds = _aliveIdScratch;
        aliveIds.Clear();
        foreach (var field in match.ProcessionFields)
        {
            if (field.RemainingTicks <= 0)
            {
                continue;
            }

            if (HideEnemy(match, field.OwnerId, field.Id, field.Position))
            {
                if (_processionFieldViews.TryGetValue(field.Id, out var hidden))
                {
                    hidden.Root.Visible = false;
                }

                aliveIds.Add(field.Id);
                continue;
            }

            aliveIds.Add(field.Id);
            if (!_processionFieldViews.TryGetValue(field.Id, out var view))
            {
                var root = new Node3D
                {
                    Position = new Vector3(
                        field.Position.X,
                        TerrainHeightAt(field.Position) + 0.06f,
                        field.Position.Y)
                };
                var (disc, material) = AddAuraDisc(root, field.Radius, new Color("ffd98a"), 0f, 0.16f, AuraPattern.Mandala);
                _root!.AddChild(root);
                view = new ProcessionFieldView(root, disc, material, (field.Id % 7) * 0.43f);
                _processionFieldViews.Add(field.Id, view);
            }

            view.Root.Visible = true;
            view.Root.Position = new Vector3(
                field.Position.X,
                TerrainHeightAt(field.Position) + 0.06f,
                field.Position.Y);
        }

        _removeIdScratch.Clear();
        foreach (var id in _processionFieldViews.Keys)
        {
            if (!aliveIds.Contains(id))
            {
                _removeIdScratch.Add(id);
            }
        }

        foreach (var id in _removeIdScratch)
        {
            var view = _processionFieldViews[id];
            _processionFieldViews.Remove(id);
            view.Root.QueueFree();
        }
    }

    private void AnimateProcessionFields(double delta)
    {
        foreach (var view in _processionFieldViews.Values)
        {
            if (!view.Root.Visible)
            {
                continue;
            }

            var pulse = 1f + MathF.Sin(_time * 2.3f + view.Phase) * 0.035f;
            view.Disc.Scale = new Vector3(pulse, 1f, pulse);
            view.Material.AlbedoColor = new Color(
                1f,
                0.85f,
                0.54f,
                0.14f + MathF.Sin(_time * 2.7f + view.Phase) * 0.04f);
        }
    }

    private void SyncWatchtowers(MatchSimulation match)
    {
        var aliveIds = _aliveStringScratch;
        aliveIds.Clear();
        EnsureWatchtowerStaticBatch(match);
        foreach (var tower in match.Watchtowers)
        {
            aliveIds.Add(tower.Id);
            if (!_watchtowerViews.TryGetValue(tower.Id, out var view))
            {
                view = CreateBatchedWatchtowerView(tower.Position);
                _root!.AddChild(view.Root);
                _watchtowerViews.Add(tower.Id, view);
            }

            var color = tower.ControllingTeamId is int teamId
                ? ColorForPlayer(teamId)
                : tower.IsContested
                    ? new Color("ff9d7a")
                    : new Color("b7c0ca");
            view.RingMaterial.AlbedoColor = new Color(color.R, color.G, color.B, 0.16f);
            view.RingMaterial.Emission = color;
            view.GlowMaterial.AlbedoColor = color.Lightened(0.2f);
            view.GlowMaterial.Emission = color;
            var pulse = 1f + MathF.Sin(_time * 2.1f + tower.Position.X * 0.3f) * 0.04f;
            view.Disc.Scale = new Vector3(pulse, 1f, pulse);
        }

        _removeStringScratch.Clear();
        foreach (var id in _watchtowerViews.Keys)
        {
            if (!aliveIds.Contains(id))
            {
                _removeStringScratch.Add(id);
            }
        }

        foreach (var id in _removeStringScratch)
        {
            var view = _watchtowerViews[id];
            _watchtowerViews.Remove(id);
            view.Root.QueueFree();
        }
    }

    private WatchtowerView CreateBatchedWatchtowerView(Vec2 position)
    {
        var root = new Node3D
        {
            Position = new Vector3(position.X, TerrainHeightAt(position), position.Y)
        };
        var accent = new Color("cfd6df");
        var (disc, ringMaterial) = AddAuraDisc(root, 1.18f, accent, 0.06f, 0.24f, AuraPattern.Mandala);
        var glowMaterial = MaterialFor(accent, emission: true);
        return new WatchtowerView(root, disc, ringMaterial, glowMaterial);
    }

    private void EnsureWatchtowerStaticBatch(MatchSimulation match)
    {
        if (_watchtowerStaticBuilt)
        {
            return;
        }

        _watchtowerStaticBuilt = true;
        if (_root is null || match.Watchtowers.Count == 0)
        {
            return;
        }

        var stone = new Color("6f7278");
        var bronze = new Color("9c845b");
        var accent = new Color("cfd6df");
        var parts = new List<(PrimitiveMesh, Material?, Transform3D)>();
        foreach (var tower in match.Watchtowers)
        {
            var rootTransform = new Transform3D(
                Basis.Identity,
                new Vector3(tower.Position.X, TerrainHeightAt(tower.Position), tower.Position.Y));
            void AddCylinderPart(float topRadius, float bottomRadius, float height, Vector3 position, Color color, int segments)
            {
                parts.Add((
                    new CylinderMesh { TopRadius = topRadius, BottomRadius = bottomRadius, Height = height, RadialSegments = segments, Rings = 1 },
                    MaterialFor(color),
                    new Transform3D(Basis.Identity, rootTransform * position)));
            }

            AddCylinderPart(0.62f, 0.78f, 0.16f, new Vector3(0f, 0.08f, 0f), stone.Darkened(0.12f), 10);
            AddCylinderPart(0.46f, 0.58f, 0.10f, new Vector3(0f, 0.20f, 0f), stone, 10);
            AddCylinderPart(0.22f, 0.32f, 1.26f, new Vector3(0f, 0.82f, 0f), stone.Darkened(0.18f), 8);
            AddCylinderPart(0.28f, 0.22f, 0.08f, new Vector3(0f, 1.44f, 0f), bronze, 8);
            AddCylinderPart(0.18f, 0.24f, 0.10f, new Vector3(0f, 1.52f, 0f), accent, 8);
            parts.Add((
                new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 10, Rings = 5 },
                MaterialFor(accent, emission: true),
                new Transform3D(Basis.Identity, rootTransform * new Vector3(0f, 1.82f, 0f))));
        }

        var merged = StaticMeshMerger.ComposeMergedByMaterial(parts);
        if (merged is not null)
        {
            _watchtowerStaticNode = new MeshInstance3D
            {
                Name = "WatchtowerStaticBatch",
                Mesh = merged,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            };
            _root.AddChild(_watchtowerStaticNode);
        }
    }

    private void RenderWatchtowers(double delta)
    {
        if (_watchtowerViews.Count == 0)
        {
            return;
        }

        if (_watchtowerRingAMultiMesh is null || _watchtowerRingBMultiMesh is null ||
            _watchtowerBatchCapacity < _watchtowerViews.Count)
        {
            var capacity = Math.Max(_watchtowerViews.Count, Math.Max(8, _watchtowerBatchCapacity * 2));
            _watchtowerBatchCapacity = capacity;
            var ringMesh = new TorusMesh
            {
                InnerRadius = 0.38f,
                OuterRadius = 0.44f,
                Rings = 20,
                RingSegments = 8
            };
            var bronze = new Color("9c845b");
            if (_watchtowerRingANode is null || !IsInstanceValid(_watchtowerRingANode))
            {
                _watchtowerRingANode = new MultiMeshInstance3D
                {
                    Name = "WatchtowerRingABatch",
                    MaterialOverride = MaterialFor(bronze),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On
                };
                _root!.AddChild(_watchtowerRingANode);
            }

            if (_watchtowerRingBNode is null || !IsInstanceValid(_watchtowerRingBNode))
            {
                _watchtowerRingBNode = new MultiMeshInstance3D
                {
                    Name = "WatchtowerRingBBatch",
                    MaterialOverride = MaterialFor(bronze.Lightened(0.12f)),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On
                };
                _root!.AddChild(_watchtowerRingBNode);
            }

            _watchtowerRingAMultiMesh = CreateStandardMultiMesh(ringMesh, capacity, useColors: false);
            _watchtowerRingBMultiMesh = CreateStandardMultiMesh(ringMesh, capacity, useColors: false);
            _watchtowerRingANode.Multimesh = _watchtowerRingAMultiMesh;
            _watchtowerRingBNode.Multimesh = _watchtowerRingBMultiMesh;
        }

        _watchtowerSpinAngle = Mathf.PosMod(_watchtowerSpinAngle + (float)delta * 1.26f, MathF.Tau);
        var spin = Basis.FromEuler(new Vector3(0f, _watchtowerSpinAngle, 0f));
        var ringABasis = spin * Basis.FromEuler(new Vector3(72f, 0f, 0f) * (MathF.PI / 180f));
        var ringBBasis = (spin * Basis.FromEuler(new Vector3(-58f, 42f, 0f) * (MathF.PI / 180f))).Scaled(new Vector3(0.86f, 0.86f, 0.86f));
        var slot = 0;
        foreach (var view in _watchtowerViews.Values)
        {
            var origin = view.Root.Position + new Vector3(0f, 1.82f, 0f);
            _watchtowerRingAMultiMesh.SetInstanceTransform(slot, new Transform3D(ringABasis, origin));
            _watchtowerRingBMultiMesh.SetInstanceTransform(slot, new Transform3D(ringBBasis, origin));
            slot++;
        }

        _watchtowerRingAMultiMesh.VisibleInstanceCount = slot;
        _watchtowerRingBMultiMesh.VisibleInstanceCount = slot;
    }

    private WatchtowerView CreateWatchtowerView(Vec2 position)
    {
        var root = new Node3D
        {
            Position = new Vector3(position.X, TerrainHeightAt(position), position.Y)
        };
        var stone = new Color("6f7278");
        var bronze = new Color("9c845b");
        var accent = new Color("cfd6df");
        AddCylinder(root, 0.62f, 0.78f, 0.16f, new Vector3(0f, 0.08f, 0f), stone.Darkened(0.12f), 10);
        AddCylinder(root, 0.46f, 0.58f, 0.10f, new Vector3(0f, 0.20f, 0f), stone, 10);
        AddCylinder(root, 0.22f, 0.32f, 1.26f, new Vector3(0f, 0.82f, 0f), stone.Darkened(0.18f), 8);
        AddCylinder(root, 0.28f, 0.22f, 0.08f, new Vector3(0f, 1.44f, 0f), bronze, 8);
        var (disc, ringMaterial) = AddAuraDisc(root, 1.18f, accent, 0.06f, 0.24f, AuraPattern.Mandala);
        AddCylinder(root, 0.18f, 0.24f, 0.10f, new Vector3(0f, 1.52f, 0f), accent, 8);
        var glowMaterial = MaterialFor(accent, emission: true);
        AddSphere(root, 0.18f, new Vector3(0f, 1.82f, 0f), accent, emission: true);
        var spin = new Node3D { Position = new Vector3(0f, 1.82f, 0f) };
        root.AddChild(spin);
        var ringMesh = new TorusMesh
        {
            InnerRadius = 0.38f,
            OuterRadius = 0.44f,
            Rings = 20,
            RingSegments = 8
        };
        var ringA = new MeshInstance3D
        {
            Mesh = ringMesh,
            RotationDegrees = new Vector3(72f, 0f, 0f),
            MaterialOverride = MaterialFor(bronze)
        };
        var ringB = new MeshInstance3D
        {
            Mesh = ringMesh,
            RotationDegrees = new Vector3(-58f, 42f, 0f),
            Scale = new Vector3(0.86f, 0.86f, 0.86f),
            MaterialOverride = MaterialFor(bronze.Lightened(0.12f))
        };
        spin.AddChild(ringA);
        spin.AddChild(ringB);
        return new WatchtowerView(root, disc, ringMaterial, glowMaterial, spin);
    }

    private void SyncDestructibles(MatchSimulation match)
    {
        var aliveCount = 0;
        foreach (var destructible in match.Destructibles)
        {
            if (destructible.IsAlive)
            {
                aliveCount++;
            }
        }

        if (_destructibleBatchNode is not null &&
            IsInstanceValid(_destructibleBatchNode) &&
            _destructibleBatchNode.GetParent() == _root &&
            _destructibleBatchAliveCount == aliveCount)
        {
            return;
        }

        _destructibleBatchAliveCount = aliveCount;
        if (_root is null)
        {
            return;
        }

        if (aliveCount == 0)
        {
            if (_destructibleBatchNode is not null && IsInstanceValid(_destructibleBatchNode))
            {
                _destructibleBatchNode.Mesh = null;
            }

            return;
        }

        var parts = new List<(PrimitiveMesh, Material?, Transform3D)>();
        foreach (var destructible in match.Destructibles)
        {
            if (!destructible.IsAlive)
            {
                continue;
            }

            var radius = destructible.Radius;
            var rootTransform = new Transform3D(
                Basis.Identity,
                new Vector3(destructible.Position.X, TerrainHeightAt(destructible.Position), destructible.Position.Y));
            var rock = new Color("5f5e60");
            var moss = new Color("56654f");
            var bronze = new Color("9c845b");
            void AddSpherePart(float sphereRadius, Vector3 localPosition, Color color, Vector3? scale = null)
            {
                var local = new Transform3D(
                    Basis.Identity.Scaled(scale ?? Vector3.One),
                    localPosition);
                parts.Add((
                    new SphereMesh { Radius = sphereRadius, Height = sphereRadius * 2f, RadialSegments = 10, Rings = 5 },
                    MaterialFor(color),
                    new Transform3D(rootTransform.Basis * local.Basis, rootTransform * local.Origin)));
            }

            void AddBoxPart(Vector3 size, Vector3 localPosition, Color color, Vector3 rotationDegrees)
            {
                var basis = Basis.FromEuler(rotationDegrees * (MathF.PI / 180f));
                parts.Add((
                    new BoxMesh { Size = size },
                    MaterialFor(color),
                    new Transform3D(rootTransform.Basis * basis, rootTransform * localPosition)));
            }

            AddSpherePart(radius * 0.9f, new Vector3(0f, radius * 0.55f, 0f), rock, new Vector3(1.1f, 0.8f, 1.0f));
            AddSpherePart(radius * 0.55f, new Vector3(radius * 0.5f, radius * 0.38f, radius * 0.25f), rock.Lightened(0.08f));
            AddSpherePart(radius * 0.4f, new Vector3(-radius * 0.45f, radius * 0.32f, -radius * 0.3f), moss);
            AddBoxPart(
                new Vector3(radius * 1.15f, radius * 0.72f, radius * 0.95f),
                new Vector3(-radius * 0.25f, radius * 0.34f, radius * 0.22f),
                rock.Darkened(0.10f),
                new Vector3(8f, 24f, -12f));
            AddBoxPart(
                new Vector3(radius * 0.72f, radius * 0.88f, radius * 0.66f),
                new Vector3(radius * 0.30f, radius * 0.42f, -radius * 0.28f),
                rock.Lightened(0.05f),
                new Vector3(-10f, -18f, 14f));
            var cylinderBasis = Basis.FromEuler(new Vector3(18f, 0f, -22f) * (MathF.PI / 180f));
            parts.Add((
                new CylinderMesh
                {
                    TopRadius = 0.024f,
                    BottomRadius = 0.036f,
                    Height = radius * 1.35f,
                    RadialSegments = 5,
                    Rings = 1
                },
                MaterialFor(bronze),
                new Transform3D(
                    rootTransform.Basis * cylinderBasis,
                    rootTransform * new Vector3(radius * 0.42f, radius * 0.95f, radius * 0.30f))));
            AddSpherePart(radius * 0.22f, new Vector3(-radius * 0.1f, radius * 0.96f, 0f), moss.Lightened(0.12f));
        }

        var merged = StaticMeshMerger.ComposeMergedByMaterial(parts);
        if (_destructibleBatchNode is null || !IsInstanceValid(_destructibleBatchNode) || _destructibleBatchNode.GetParent() != _root)
        {
            _destructibleBatchNode = new MeshInstance3D
            {
                Name = "DestructibleBatch",
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            };
            _root.AddChild(_destructibleBatchNode);
        }

        _destructibleBatchNode.Mesh = merged;
    }

    private Node3D CreateDestructibleVisual(Vec2 position, float radius)
    {
        var root = new Node3D
        {
            Position = new Vector3(position.X, TerrainHeightAt(position), position.Y)
        };
        var rock = new Color("5f5e60");
        var moss = new Color("56654f");
        var bronze = new Color("9c845b");
        AddSphere(root, radius * 0.9f, new Vector3(0f, radius * 0.55f, 0f), rock, new Vector3(1.1f, 0.8f, 1.0f));
        AddSphere(root, radius * 0.55f, new Vector3(radius * 0.5f, radius * 0.38f, radius * 0.25f), rock.Lightened(0.08f));
        AddSphere(root, radius * 0.4f, new Vector3(-radius * 0.45f, radius * 0.32f, -radius * 0.3f), moss);
        AddBox(
            root,
            new Vector3(radius * 1.15f, radius * 0.72f, radius * 0.95f),
            new Vector3(-radius * 0.25f, radius * 0.34f, radius * 0.22f),
            rock.Darkened(0.10f),
            new Vector3(8f, 24f, -12f));
        AddBox(
            root,
            new Vector3(radius * 0.72f, radius * 0.88f, radius * 0.66f),
            new Vector3(radius * 0.30f, radius * 0.42f, -radius * 0.28f),
            rock.Lightened(0.05f),
            new Vector3(-10f, -18f, 14f));
        AddCylinder(
            root,
            0.024f,
            0.036f,
            radius * 1.35f,
            new Vector3(radius * 0.42f, radius * 0.95f, radius * 0.30f),
            bronze,
            5,
            new Vector3(18f, 0f, -22f));
        AddSphere(root, radius * 0.22f, new Vector3(-radius * 0.1f, radius * 0.96f, 0f), moss.Lightened(0.12f));
        return root;
    }

    private void SyncProjectiles(MatchSimulation match)
    {
        foreach (var batch in _projectileBatches.Values)
        {
            batch.FrameCount = 0;
        }

        _projectileAliveScratch.Clear();
        foreach (var projectile in match.Projectiles)
        {
            if (HideEnemy(match, projectile.OwnerId, projectile.Id, projectile.Position))
            {
                continue;
            }

            _projectileAliveScratch.Add(projectile.Id);
            var worldPosition = new Vector3(
                projectile.Position.X,
                TerrainHeightAt(projectile.Position) + 0.58f,
                projectile.Position.Y);
            if (!_projectileViews.TryGetValue(projectile.Id, out var view))
            {
                var race = match.Units.FirstOrDefault(unit => unit.Id == projectile.SourceUnitId)?.Definition.RaceId
                           ?? match.Players.FirstOrDefault(player => player.Id == projectile.OwnerId)?.RaceId
                           ?? "earthans";
                var (coreColor, trailColor) = ProjectileColors(race);
                view = new ProjectileView
                {
                    RaceId = race,
                    LastPosition = worldPosition,
                    CoreColor = coreColor,
                    TrailColor = trailColor,
                    Color = coreColor
                };
                _projectileViews.Add(projectile.Id, view);
            }

            var deltaPosition = worldPosition - view.LastPosition;
            if (deltaPosition.LengthSquared() > 1e-8f)
            {
                var direction = deltaPosition.Normalized();
                view.Direction = direction;
                view.Basis = Basis.LookingAt(direction, Vector3.Up);
            }
            else if (view.Direction != Vector3.Zero)
            {
                view.Basis = Basis.LookingAt(view.Direction, Vector3.Up);
            }

            view.LastPosition = worldPosition;
            view.Basis *= new Basis(Vector3.Back, 0.05f);

            var batch = GetOrCreateProjectileBatch(view.RaceId, view.TrailColor, view.CoreColor);
            var slot = batch.FrameCount++;
            batch.EnsureCapacity(slot + 1);
            var pulse = 1f + MathF.Sin((_time + projectile.Id) * 16f) * 0.12f;
            batch.Write(slot, new Transform3D(view.Basis, worldPosition), pulse);
        }

        _removeIdScratch.Clear();
        foreach (var pair in _projectileViews)
        {
            if (!_projectileAliveScratch.Contains(pair.Key))
            {
                _removeIdScratch.Add(pair.Key);
            }
        }

        foreach (var id in _removeIdScratch)
        {
            var view = _projectileViews[id];
            _projectileViews.Remove(id);
            SpawnFlash(view.LastPosition, view.Color, 0.07f, 0.26f, 0.22f);
        }

        foreach (var batch in _projectileBatches.Values)
        {
            batch.SetVisibleCount(batch.FrameCount);
        }
    }

    private ProjectileBatchRuntime GetOrCreateProjectileBatch(string raceId, Color trailColor, Color coreColor)
    {
        if (_projectileBatches.TryGetValue(raceId, out var existing))
        {
            return existing;
        }

        var trailMesh = new CylinderMesh
        {
            TopRadius = 0.008f,
            BottomRadius = 0.040f,
            Height = 0.42f,
            RadialSegments = 6,
            Rings = 1
        };
        var trailMaterial = TrailMaterialFor(trailColor);
        var coreMaterial = MaterialFor(coreColor, emission: true);
        PrimitiveMesh? extraMesh = null;
        Material? extraMaterial = null;
        Transform3D extraLocal = Transform3D.Identity;
        if (raceId == "rorgh")
        {
            extraMesh = new TorusMesh { InnerRadius = 0.075f, OuterRadius = 0.095f, Rings = 12, RingSegments = 5 };
            extraMaterial = MaterialFor(new Color("e5b95c"), emission: true);
        }
        else if (raceId == "unwritten")
        {
            extraMesh = _flashMesh;
            extraMaterial = MaterialFor(new Color("f04e37"), emission: true);
            extraLocal = new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.034f), new Vector3(0f, 0f, 0.11f));
        }
        else if (raceId == "choir")
        {
            extraMesh = _flashMesh;
            extraMaterial = MaterialFor(new Color("d7ff9a"), emission: true);
            extraLocal = new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.040f), new Vector3(0.055f, 0.025f, 0.06f));
        }

        var batch = new ProjectileBatchRuntime(
            _root!,
            raceId,
            trailMesh,
            trailMaterial,
            _flashMesh!,
            coreMaterial,
            extraMesh,
            extraMaterial,
            extraLocal,
            WorldBatchAabb);
        _projectileBatches[raceId] = batch;
        return batch;
    }

    private static (Color Core, Color Trail) ProjectileColors(string raceId) => raceId switch
    {
        "choir" => (new Color("c8ff8a"), new Color("5cd66a")),
        "rorgh" => (new Color("fff2c8"), new Color("e5b95c")),
        "unwritten" => (new Color("9ff4ff"), new Color("f05a42")),
        _ => (new Color("ffe3a8"), new Color("ffb347"))
    };

    private void SyncSuppression(MatchSimulation match)
    {
        var aliveIds = _aliveIdScratch;
        aliveIds.Clear();
        foreach (var zone in match.CanopyClearZones)
        {
            if (zone.RemainingTicks <= 0)
            {
                continue;
            }

            aliveIds.Add(zone.Id);
            if (!_suppressionViews.TryGetValue(zone.Id, out var view))
            {
                var root = new Node3D
                {
                    Position = new Vector3(zone.Position.X, TerrainHeightAt(zone.Position) + 0.055f, zone.Position.Y)
                };
                var (disc, material) = AddAuraDisc(root, zone.Radius, new Color("4a2f24"), 0f, 0.34f);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f + 0.4f;
                    AddSphere(
                        root,
                        zone.Radius * 0.16f,
                        new Vector3(MathF.Cos(angle) * zone.Radius * 0.38f, 0.18f, MathF.Sin(angle) * zone.Radius * 0.38f),
                        new Color("7a4b36"),
                        emission: i == 0);
                }

                _root!.AddChild(root);
                view = new SuppressionView(root, disc, material, (zone.Id % 7) * 0.5f);
                _suppressionViews.Add(zone.Id, view);
            }
        }

        _removeIdScratch.Clear();
        foreach (var id in _suppressionViews.Keys)
        {
            if (!aliveIds.Contains(id))
            {
                _removeIdScratch.Add(id);
            }
        }

        foreach (var id in _removeIdScratch)
        {
            var view = _suppressionViews[id];
            _suppressionViews.Remove(id);
            view.Root.QueueFree();
        }
    }

    private void AnimateSuppression(double delta)
    {
        foreach (var view in _suppressionViews.Values)
        {
            var pulse = 1f + MathF.Sin(_time * 2.6f + view.Phase) * 0.05f;
            view.Disc.Scale = new Vector3(pulse, 1f, pulse);
            view.Material.AlbedoColor = new Color(
                0.29f,
                0.18f,
                0.14f,
                0.26f + MathF.Sin(_time * 3.1f + view.Phase) * 0.06f);
        }
    }

    private void AnimateEffects(double delta)
    {
        if (_effectFlashes.Count > 0)
        {
            for (var i = _effectFlashes.Count - 1; i >= 0; i--)
            {
                var flash = _effectFlashes[i];
                flash.Age += (float)delta;
                var progress = Math.Clamp(flash.Age / flash.Duration, 0f, 1f);
                var eased = 1f - (1f - progress) * (1f - progress);
                flash.CurrentScale = flash.StartScale + (flash.EndScale - flash.StartScale) * eased;
                if (flash.Age >= flash.Duration)
                {
                    _effectFlashes.RemoveAt(i);
                }
            }
        }

        for (var i = _effectDiscs.Count - 1; i >= 0; i--)
        {
            var effect = _effectDiscs[i];
            effect.Age += (float)delta;
            var progress = Math.Clamp(effect.Age / effect.Duration, 0f, 1f);
            var eased = 1f - (1f - progress) * (1f - progress);
            var scale = 0.25f + 0.95f * eased;
            effect.Disc.Scale = new Vector3(scale, 1f, scale);
            effect.Material.AlbedoColor = new Color(
                effect.Color.R,
                effect.Color.G,
                effect.Color.B,
                (1f - progress) * 0.55f);
            if (effect.Age >= effect.Duration)
            {
                effect.Disc.Visible = false;
                var key = (effect.Pattern, Mathf.RoundToInt(effect.Radius * 100f));
                if (!_effectDiscPools.TryGetValue(key, out var pool))
                {
                    pool = new Stack<PooledAuraDisc>();
                    _effectDiscPools[key] = pool;
                }

                pool.Push(new PooledAuraDisc(effect.Disc, effect.Material));
                _effectDiscs.RemoveAt(i);
            }
        }
    }

    private (MeshInstance3D Disc, StandardMaterial3D Material) AcquireAuraDisc(
        AuraPattern pattern,
        float radius,
        Color color,
        float y,
        float alpha)
    {
        var key = (pattern, Mathf.RoundToInt(radius * 100f));
        if (_effectDiscPools.TryGetValue(key, out var pool) && pool.Count > 0)
        {
            var pooled = pool.Pop();
            pooled.Disc.Visible = true;
            pooled.Disc.Position = new Vector3(0f, y, 0f);
            pooled.Material.AlbedoColor = new Color(color.R, color.G, color.B, alpha);
            pooled.Material.Emission = color;
            pooled.Material.EmissionEnergyMultiplier = 0.32f;
            pooled.Material.AlbedoTexture = pattern == AuraPattern.None ? null : GetPatternTexture(pattern);
            return (pooled.Disc, pooled.Material);
        }

        var created = AddAuraDisc(_root!, radius, color, y, alpha, pattern);
        return created;
    }

    private (MeshInstance3D Disc, StandardMaterial3D Material) AddAuraDisc(
        Node3D parent,
        float radius,
        Color color,
        float y,
        float alpha,
        AuraPattern pattern = AuraPattern.None)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 0.32f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear
        };
        PrimitiveMesh mesh;
        if (pattern != AuraPattern.None)
        {
            material.AlbedoTexture = GetPatternTexture(pattern);
            mesh = new PlaneMesh { Size = new Vector2(radius * 2f, radius * 2f) };
        }
        else
        {
            mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius,
                Height = 0.015f,
                RadialSegments = 36,
                Rings = 1
            };
        }

        var instance = new MeshInstance3D
        {
            Mesh = mesh,
            Position = new Vector3(0f, y, 0f),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(instance);
        return (instance, material);
    }

    private ImageTexture GetPatternTexture(AuraPattern pattern)
    {
        if (_patternTextures.TryGetValue(pattern, out var cached))
        {
            return cached;
        }

        const int size = 128;
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var u = (x + 0.5f) / size;
                var v = (y + 0.5f) / size;
                var dx = u * 2f - 1f;
                var dy = v * 2f - 1f;
                var r = MathF.Sqrt(dx * dx + dy * dy);
                var angle = MathF.Atan2(dy, dx);
                float alpha = pattern switch
                {
                    AuraPattern.Canopy => CanopyPatternAlpha(u, v, r),
                    AuraPattern.Mandala => MandalaPatternAlpha(r, angle),
                    AuraPattern.Blueprint => BlueprintPatternAlpha(dx, dy, r),
                    AuraPattern.Calligraphy => CalligraphyPatternAlpha(r, angle),
                    _ => 0f
                };
                var offset = (y * size + x) * 4;
                var value = (byte)Math.Clamp((int)MathF.Round(alpha * 255f), 0, 255);
                pixels[offset] = 255;
                pixels[offset + 1] = 255;
                pixels[offset + 2] = 255;
                pixels[offset + 3] = value;
            }
        }

        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels);
        var texture = ImageTexture.CreateFromImage(image);
        _patternTextures[pattern] = texture;
        return texture;
    }

    private static float PatternNoise(float x, float y)
    {
        var ix = (int)MathF.Floor(x);
        var iy = (int)MathF.Floor(y);
        var fx = x - ix;
        var fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        static float Hash(int hx, int hy)
        {
            unchecked
            {
                var n = (uint)(hx * 374761393 + hy * 668265263);
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return (n & 0xFFFF) / 65535f;
            }
        }

        var a = Hash(ix, iy);
        var b = Hash(ix + 1, iy);
        var c = Hash(ix, iy + 1);
        var d = Hash(ix + 1, iy + 1);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }

    private static float PatternFbm(float x, float y)
    {
        var value = PatternNoise(x, y) * 0.55f;
        value += PatternNoise(x * 2.07f + 11.3f, y * 2.07f + 5.7f) * 0.28f;
        value += PatternNoise(x * 4.13f + 3.1f, y * 4.13f + 17.9f) * 0.17f;
        return value;
    }

    private static float CanopyPatternAlpha(float u, float v, float r)
    {
        if (r > 1.02f)
        {
            return 0f;
        }

        var edge = 1f - Math.Clamp((r - 0.32f) / 0.68f, 0f, 1f);
        edge *= edge;
        var n = PatternFbm(u * 5.2f, v * 5.2f);
        var n2 = PatternFbm(u * 10.5f + 4.2f, v * 10.5f + 9.1f);
        var blotch = Math.Clamp((n * 0.8f + n2 * 0.35f - 0.34f) / 0.36f, 0f, 1f);
        blotch = blotch * blotch * (3f - 2f * blotch);
        var alpha = edge * (0.22f + 0.78f * blotch);
        if (n2 > 0.76f && r < 0.86f)
        {
            alpha = MathF.Max(alpha, 0.72f * edge);
        }

        return Math.Clamp(alpha + edge * 0.08f, 0f, 1f);
    }

    private static float MandalaPatternAlpha(float r, float angle)
    {
        if (r > 1.0f)
        {
            return 0f;
        }

        float ring = 0f;
        foreach (var ringRadius in new[] { 0.20f, 0.34f, 0.48f, 0.62f, 0.76f, 0.90f })
        {
            var distance = MathF.Abs(r - ringRadius);
            ring = MathF.Max(ring, 1f - Math.Clamp(distance / 0.018f, 0f, 1f));
        }

        var segments = 24f;
        var segmentPos = (angle / MathF.Tau + 0.5f) * segments;
        var segmentFrac = segmentPos - MathF.Floor(segmentPos);
        var band = r > 0.79f && r < 0.87f ? 1f : 0f;
        var glyph = band * ((segmentFrac < 0.52f || (MathF.Floor(segmentPos) % 2f == 0f && r > 0.82f)) ? 1f : 0f);
        var spokes = 0f;
        if (r > 0.23f && r < 0.74f && MathF.Floor(segmentPos) % 3f == 0f && segmentFrac < 0.07f)
        {
            spokes = 0.55f;
        }

        var fill = r < 0.92f ? 0.07f : 0f;
        var fade = 1f - Math.Clamp((r - 0.92f) / 0.08f, 0f, 1f);
        return Math.Clamp((ring * 0.95f + glyph * 0.85f + spokes + fill) * fade, 0f, 1f);
    }

    private static float BlueprintPatternAlpha(float dx, float dy, float r)
    {
        var edge = MathF.Max(MathF.Abs(dx), MathF.Abs(dy));
        if (edge > 0.98f)
        {
            return 0f;
        }

        float Line(float value, float center, float halfWidth) =>
            1f - Math.Clamp(MathF.Abs(value - center) / halfWidth, 0f, 1f);

        var outer = MathF.Max(Line(edge, 0.94f, 0.012f), Line(edge, 0.88f, 0.008f));
        var gridX = MathF.Abs(((dx * 0.5f + 0.5f) * 6f) % 1f);
        gridX = MathF.Min(gridX, 1f - gridX);
        var gridY = MathF.Abs(((dy * 0.5f + 0.5f) * 6f) % 1f);
        gridY = MathF.Min(gridY, 1f - gridY);
        var grid = MathF.Max(1f - Math.Clamp(gridX / 0.06f, 0f, 1f), 1f - Math.Clamp(gridY / 0.06f, 0f, 1f)) * 0.34f;

        var corner = MathF.Max(
            MathF.Max(Line(MathF.Abs(dx), 0.80f, 0.02f) * (MathF.Abs(dy) > 0.72f ? 1f : 0f),
                Line(MathF.Abs(dy), 0.80f, 0.02f) * (MathF.Abs(dx) > 0.72f ? 1f : 0f)),
            0f);
        var fade = 1f - Math.Clamp((edge - 0.90f) / 0.08f, 0f, 1f);
        return Math.Clamp(MathF.Max(outer, grid + corner * 0.9f) * fade, 0f, 1f);
    }

    private static float CalligraphyPatternAlpha(float r, float angle)
    {
        if (r > 1.0f)
        {
            return 0f;
        }

        static float Ring(float r, float center, float halfWidth) =>
            1f - Math.Clamp(MathF.Abs(r - center) / halfWidth, 0f, 1f);

        var ring = MathF.Max(Ring(r, 0.88f, 0.035f), Ring(r, 0.78f, 0.018f) * 0.7f);
        var dash = 0f;
        var segments = 16f;
        var seg = (angle / MathF.Tau + 0.5f) * segments;
        var segFrac = seg - MathF.Floor(seg);
        if (r > 0.56f && r < 0.68f && segFrac < 0.48f)
        {
            dash = 1f - Math.Clamp(MathF.Abs(r - 0.62f) / 0.045f, 0f, 1f);
            dash *= 0.85f;
        }

        var ticks = 0f;
        if (r > 0.70f && r < 0.84f)
        {
            var tickSeg = (angle / MathF.Tau + 0.5f) * 12f;
            var tickFrac = tickSeg - MathF.Floor(tickSeg);
            if (tickFrac < 0.12f)
            {
                ticks = 0.75f;
            }
        }

        var fade = 1f - Math.Clamp((r - 0.90f) / 0.09f, 0f, 1f);
        return Math.Clamp(MathF.Max(ring, MathF.Max(dash, ticks)) * fade, 0f, 1f);
    }

    private BuildingView CreateEarthansBuilding(
        MatchBuilding building,
        Color owner,
        Color accent,
        float radius)
    {
        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        var stone = new Color("64615b");
        var porch = new Color("d9d0be");
        var jade = new Color("5ca184");
        var ink = new Color("2b2521");
        var lacquer = owner.Darkened(0.14f);
        var roof = owner.Darkened(0.28f);
        var glow = new Color("ffd98a");
        Node3D? spin = null;

        switch (building.TypeId)
        {
            case "earthans.chancery":
                AddBox(root, new Vector3(radius * 2.04f, 0.20f, radius * 2.04f), new Vector3(0f, 0.10f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.42f, 0.52f, radius * 1.42f), new Vector3(0f, 0.46f, 0f), porch);
                AddBox(root, new Vector3(radius * 1.86f, 0.14f, radius * 1.86f), new Vector3(0f, 0.80f, 0f), lacquer);
                AddBox(root, new Vector3(radius * 1.64f, 0.16f, radius * 1.64f), new Vector3(0f, 0.95f, 0f), roof);
                AddBox(root, new Vector3(radius * 1.06f, 0.38f, radius * 1.06f), new Vector3(0f, 1.22f, 0f), porch);
                AddBox(root, new Vector3(radius * 1.38f, 0.14f, radius * 1.38f), new Vector3(0f, 1.48f, 0f), lacquer);
                AddBox(root, new Vector3(radius * 0.98f, 0.12f, radius * 0.98f), new Vector3(0f, 1.61f, 0f), roof);
                AddBox(root, new Vector3(radius * 0.64f, 0.12f, radius * 0.64f), new Vector3(0f, 1.75f, 0f), accent);
                AddCylinder(root, 0.05f, radius * 0.10f, radius * 0.40f, new Vector3(0f, 1.98f, 0f), accent, 6);
                AddSphere(root, radius * 0.11f, new Vector3(0f, 2.18f, 0f), glow, emission: true);
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.10f, radius * 0.12f, radius * 0.62f, new Vector3(sx * radius * 0.72f, 0.68f, sz * radius * 0.72f), porch, 8);
                    AddCylinder(root, radius * 0.17f, radius * 0.19f, 0.07f, new Vector3(sx * radius * 0.72f, 1.0f, sz * radius * 0.72f), accent, 8);
                    AddSphere(root, radius * 0.08f, new Vector3(sx * radius * 0.72f, 1.16f, sz * radius * 0.72f), glow, emission: true);
                }

                AddBox(root, new Vector3(radius * 0.42f, 0.58f, 0.05f), new Vector3(0f, 0.50f, radius * 0.72f), lacquer);
                AddBox(root, new Vector3(radius * 0.22f, 0.30f, 0.03f), new Vector3(0f, 0.54f, radius * 0.75f), accent);
                AddBox(root, new Vector3(0.34f, 0.28f, 0.06f), new Vector3(0f, 0.52f, radius * 0.97f), stone);
                AddBox(root, new Vector3(0.46f, 0.04f, 0.06f), new Vector3(0f, 0.68f, radius * 0.97f), accent);
                AddCylinder(root, 0.02f, 0.026f, radius * 1.25f, new Vector3(-radius * 0.68f, radius * 0.82f, radius * 0.48f), ink, 5);
                AddBox(root, new Vector3(radius * 0.36f, 0.34f, 0.025f), new Vector3(-radius * 0.88f, radius * 1.08f, radius * 0.48f), accent, new Vector3(0f, 0f, 4f));
                AddBox(root, new Vector3(radius * 0.12f, 0.22f, 0.02f), new Vector3(-radius * 0.96f, radius * 0.98f, radius * 0.49f), owner);
                spin = new Node3D { Position = new Vector3(0f, 1.44f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    AddSphere(
                        spin,
                        radius * 0.075f,
                        new Vector3(MathF.Cos(angle) * radius * 0.68f, 0f, MathF.Sin(angle) * radius * 0.68f),
                        glow,
                        emission: true);
                }
                break;

            case "earthans.drill_hall":
                AddBox(root, new Vector3(radius * 2.02f, 0.18f, radius * 2.02f), new Vector3(0f, 0.09f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.34f, 0.50f, radius * 1.18f), new Vector3(-radius * 0.18f, 0.43f, 0f), porch);
                AddBox(root, new Vector3(radius * 1.52f, 0.14f, radius * 1.30f), new Vector3(-radius * 0.18f, 0.76f, 0f), lacquer);
                AddBox(root, new Vector3(radius * 1.22f, 0.12f, radius * 1.02f), new Vector3(-radius * 0.18f, 0.90f, 0f), roof);
                AddBox(root, new Vector3(radius * 0.46f, 0.44f, 0.05f), new Vector3(-radius * 0.18f, 0.48f, radius * 0.62f), lacquer);
                AddBox(root, new Vector3(radius * 0.24f, 0.22f, 0.03f), new Vector3(-radius * 0.18f, 0.54f, radius * 0.65f), accent);
                // Training yard with practice posts, weapon rack and drum.
                AddBox(root, new Vector3(radius * 0.72f, 0.12f, radius * 0.72f), new Vector3(radius * 0.52f, 0.20f, radius * 0.46f), new Color("8a7456"));
                foreach (var post in new[] { new Vector3(0.34f, 0f, 0.28f), new Vector3(0.68f, 0f, 0.50f), new Vector3(0.38f, 0f, 0.68f) })
                {
                    AddCylinder(root, 0.035f, 0.045f, radius * 0.50f, new Vector3(post.X * radius, 0.44f, post.Z * radius), ink, 5);
                    AddSphere(root, 0.07f, new Vector3(post.X * radius, 0.70f, post.Z * radius), accent);
                }

                AddCylinder(root, 0.03f, 0.035f, radius * 0.66f, new Vector3(radius * 0.78f, 0.5f, -radius * 0.24f), porcelainOr(lacquer, accent), 5);
                AddCylinder(root, 0.17f, 0.17f, 0.10f, new Vector3(-radius * 0.72f, 0.46f, radius * 0.68f), accent, 12, new Vector3(90f, 0f, 0f));
                AddCylinder(root, 0.13f, 0.13f, 0.11f, new Vector3(-radius * 0.72f, 0.46f, radius * 0.68f), porch, 12, new Vector3(90f, 0f, 0f));
                AddCylinder(root, 0.02f, 0.028f, radius * 1.1f, new Vector3(-radius * 0.78f, radius * 0.72f, -radius * 0.60f), ink, 5);
                AddBox(root, new Vector3(radius * 0.34f, 0.30f, 0.025f), new Vector3(-radius * 0.96f, radius * 0.94f, -radius * 0.60f), accent);
                spin = new Node3D { Position = new Vector3(-radius * 0.72f, 0.46f, radius * 0.68f) };
                root.AddChild(spin);
                AddSphere(spin, 0.055f, new Vector3(0.07f, 0f, 0f), glow, emission: true);
                break;

            case "earthans.supply_depot":
                AddBox(root, new Vector3(radius * 1.82f, 0.14f, radius * 1.82f), new Vector3(0f, 0.07f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.12f, 0.46f, radius * 0.86f), new Vector3(-radius * 0.22f, 0.36f, 0.02f), porch);
                AddBox(root, new Vector3(radius * 1.26f, 0.12f, radius * 1.0f), new Vector3(-radius * 0.22f, 0.66f, 0.02f), lacquer);
                AddBox(root, new Vector3(radius * 0.96f, 0.10f, radius * 0.74f), new Vector3(-radius * 0.22f, 0.78f, 0.02f), roof);
                AddBox(root, new Vector3(radius * 0.62f, 0.34f, radius * 0.64f), new Vector3(radius * 0.44f, 0.30f, -radius * 0.24f), porch.Darkened(0.08f));
                AddBox(root, new Vector3(radius * 0.74f, 0.10f, radius * 0.76f), new Vector3(radius * 0.44f, 0.52f, -radius * 0.24f), lacquer);
                // Ceramic storage jars and brass-bound crates.
                AddCylinder(root, radius * 0.14f, radius * 0.20f, radius * 0.34f, new Vector3(radius * 0.28f, 0.19f, radius * 0.48f), new Color("9fb8a0"), 8);
                AddCylinder(root, radius * 0.16f, radius * 0.16f, 0.05f, new Vector3(radius * 0.28f, 0.38f, radius * 0.48f), accent, 8);
                AddBox(root, new Vector3(radius * 0.30f, radius * 0.26f, radius * 0.30f), new Vector3(radius * 0.58f, 0.17f, radius * 0.28f), new Color("9a7a54"));
                AddBox(root, new Vector3(radius * 0.30f, radius * 0.26f, radius * 0.30f), new Vector3(radius * 0.72f, 0.17f, radius * 0.52f), new Color("8a6c49"));
                AddBox(root, new Vector3(radius * 0.06f, radius * 0.28f, radius * 0.32f), new Vector3(radius * 0.58f, 0.17f, radius * 0.28f), accent);
                AddSphere(root, radius * 0.14f, new Vector3(0f, 0.94f, 0f), jade, emission: true);
                AddCylinder(root, radius * 0.18f, radius * 0.26f, 0.05f, new Vector3(0f, 0.82f, 0f), accent, 8);
                break;

            case "earthans.lantern_kiln":
                AddCylinder(root, radius * 0.86f, radius * 1.04f, 0.16f, new Vector3(0f, 0.08f, 0f), stone, 10);
                AddCylinder(root, radius * 0.48f, radius * 0.68f, radius * 0.64f, new Vector3(0f, 0.46f, 0f), new Color("8a6f58"), 10);
                AddCylinder(root, radius * 0.32f, radius * 0.50f, 0.12f, new Vector3(0f, 0.84f, 0f), accent, 10);
                AddCylinder(root, radius * 0.13f, radius * 0.22f, radius * 0.68f, new Vector3(-radius * 0.36f, 1.06f, -radius * 0.32f), new Color("6d5d50"), 8);
                AddSphere(root, radius * 0.17f, new Vector3(-radius * 0.36f, 1.44f, -radius * 0.32f), glow, emission: true);
                AddCylinder(root, radius * 0.30f, radius * 0.19f, 0.10f, new Vector3(0f, 0.94f, 0f), darkOr(lacquer, accent), 10);
                AddSphere(root, radius * 0.15f, new Vector3(0f, 1.0f, 0f), new Color("ff9f43"), new Vector3(1f, 0.8f, 1f), emission: true);
                spin = new Node3D { Position = new Vector3(0f, 1.06f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    var armX = MathF.Cos(angle) * radius * 0.44f;
                    var armZ = MathF.Sin(angle) * radius * 0.44f;
                    AddBox(spin, new Vector3(radius * 0.28f, 0.035f, 0.035f), new Vector3(armX, 0f, armZ), accent);
                    AddCylinder(spin, 0.03f, 0.05f, 0.22f, new Vector3(armX * 1.4f, 0.10f, armZ * 1.4f), darkOr(lacquer, accent), 6);
                    AddSphere(spin, radius * 0.075f, new Vector3(armX * 1.4f, 0.25f, armZ * 1.4f), glow, emission: true);
                }
                AddCylinder(root, radius * 0.10f, radius * 0.12f, 0.08f, new Vector3(radius * 0.44f, 0.18f, radius * 0.42f), accent, 8);
                AddSphere(root, radius * 0.08f, new Vector3(radius * 0.44f, 0.28f, radius * 0.42f), new Color("ffb347"), emission: true);
                break;

            case "earthans.sky_dock":
                AddBox(root, new Vector3(radius * 1.94f, 0.16f, radius * 1.94f), new Vector3(0f, 0.08f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.48f, 0.16f, radius * 0.88f), new Vector3(0f, 0.24f, radius * 0.26f), new Color("9a7a54"));
                AddBox(root, new Vector3(radius * 1.34f, 0.42f, radius * 0.68f), new Vector3(-radius * 0.18f, 0.44f, -radius * 0.28f), porch);
                AddBox(root, new Vector3(radius * 1.46f, 0.12f, radius * 0.80f), new Vector3(-radius * 0.18f, 0.71f, -radius * 0.28f), lacquer);
                AddBox(root, new Vector3(radius * 0.58f, 0.44f, 0.05f), new Vector3(-radius * 0.18f, 0.50f, radius * 0.08f), lacquer);
                AddBox(root, new Vector3(radius * 0.30f, 0.22f, 0.03f), new Vector3(-radius * 0.18f, 0.56f, radius * 0.11f), accent);
                // Gantry mast with rotating crane arm and suspended sky lantern.
                AddCylinder(root, 0.06f, 0.10f, radius * 1.5f, new Vector3(radius * 0.62f, radius * 0.75f, -radius * 0.15f), ink, 6);
                spin = new Node3D { Position = new Vector3(radius * 0.62f, radius * 1.38f, -radius * 0.15f) };
                root.AddChild(spin);
                AddBox(spin, new Vector3(radius * 1.2f, 0.07f, 0.08f), new Vector3(radius * 0.42f, 0f, 0f), accent);
                AddCylinder(spin, 0.012f, 0.012f, radius * 0.36f, new Vector3(radius * 0.92f, -radius * 0.18f, 0f), accent, 4);
                AddSphere(spin, radius * 0.12f, new Vector3(radius * 0.92f, -radius * 0.40f, 0f), glow, emission: true);
                // Moored lantern balloon on the pad.
                AddCylinder(root, 0.02f, 0.03f, radius * 0.72f, new Vector3(-radius * 0.42f, radius * 0.62f, radius * 0.32f), ink, 5);
                AddSphere(root, radius * 0.24f, new Vector3(-radius * 0.42f, radius * 1.22f, radius * 0.32f), glow, new Vector3(0.85f, 1.05f, 0.85f), emission: true);
                AddBox(root, new Vector3(radius * 0.42f, 0.05f, radius * 0.28f), new Vector3(-radius * 0.42f, radius * 1.50f, radius * 0.32f), accent);
                AddBox(root, new Vector3(radius * 0.38f, 0.035f, radius * 0.24f), new Vector3(-radius * 0.42f, radius * 0.96f, radius * 0.32f), owner);
                AddSphere(root, radius * 0.06f, new Vector3(-radius * 0.76f, 0.30f, radius * 0.64f), glow, emission: true);
                AddSphere(root, radius * 0.06f, new Vector3(radius * 0.76f, 0.30f, radius * 0.64f), glow, emission: true);
                break;

            case "earthans.standards_hall":
                var (auraDisc, _) = AddAuraDisc(root, MathF.Max(2.4f, building.Definition.AuraRadius), accent, 0.055f, 0.12f, AuraPattern.Calligraphy);
                auraDisc.Scale = new Vector3(1f, 1f, 1f);
                AddBox(root, new Vector3(radius * 1.72f, 0.18f, radius * 1.72f), new Vector3(0f, 0.09f, 0f), stone);
                AddBox(root, new Vector3(radius * 1.34f, 0.16f, radius * 1.18f), new Vector3(0f, 0.26f, 0f), porch.Darkened(0.12f));
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.075f, radius * 0.09f, radius * 0.82f, new Vector3(sx * radius * 0.48f, 0.68f, sz * radius * 0.40f), lacquer, 8);
                    AddCylinder(root, radius * 0.12f, radius * 0.13f, 0.06f, new Vector3(sx * radius * 0.48f, 1.0f, sz * radius * 0.40f), accent, 8);
                }

                AddBox(root, new Vector3(radius * 1.36f, 0.54f, radius * 0.76f), new Vector3(0f, 0.62f, 0f), porch.Darkened(0.06f));
                AddBox(root, new Vector3(radius * 1.78f, 0.14f, radius * 1.18f), new Vector3(0f, 1.06f, 0f), roof);
                AddBox(root, new Vector3(radius * 1.94f, 0.12f, radius * 1.34f), new Vector3(0f, 1.20f, 0f), lacquer);
                AddBox(root, new Vector3(radius * 1.46f, 0.10f, radius * 0.96f), new Vector3(0f, 1.34f, 0f), accent);
                AddBox(root, new Vector3(radius * 0.64f, 0.34f, 0.06f), new Vector3(0f, 0.64f, radius * 0.40f), lacquer);
                AddBox(root, new Vector3(radius * 0.32f, 0.18f, 0.03f), new Vector3(0f, 0.66f, radius * 0.43f), accent);
                AddBox(root, new Vector3(radius * 0.28f, 0.64f, 0.045f), new Vector3(-radius * 0.54f, 0.72f, radius * 0.42f), owner);
                AddBox(root, new Vector3(radius * 0.12f, 0.42f, 0.03f), new Vector3(-radius * 0.54f, 0.70f, radius * 0.45f), accent);
                AddBox(root, new Vector3(radius * 0.28f, 0.64f, 0.045f), new Vector3(radius * 0.54f, 0.72f, radius * 0.42f), owner);
                AddBox(root, new Vector3(radius * 0.12f, 0.42f, 0.03f), new Vector3(radius * 0.54f, 0.70f, radius * 0.45f), accent);
                AddCylinder(root, 0.028f, 0.04f, radius * 1.62f, new Vector3(radius * 0.58f, radius * 0.82f, -radius * 0.48f), ink, 6);
                AddSphere(root, 0.08f, new Vector3(radius * 0.58f, radius * 1.64f, -radius * 0.48f), glow, emission: true);
                AddBox(root, new Vector3(radius * 0.46f, 0.34f, 0.03f), new Vector3(radius * 0.36f, radius * 1.40f, -radius * 0.48f), owner);
                AddBox(root, new Vector3(radius * 0.20f, 0.22f, 0.025f), new Vector3(radius * 0.26f, radius * 1.36f, -radius * 0.49f), accent);
                AddCylinder(root, 0.02f, 0.024f, radius * 1.1f, new Vector3(-radius * 0.58f, radius * 0.72f, -radius * 0.48f), ink, 5);
                AddBox(root, new Vector3(radius * 0.30f, 0.30f, 0.025f), new Vector3(-radius * 0.74f, radius * 1.08f, -radius * 0.48f), accent);
                AddBox(root, new Vector3(radius * 1.44f, 0.08f, radius * 0.86f), new Vector3(0f, 0.38f, 0f), jade.Darkened(0.25f));
                break;

            default:
                AddBox(root, new Vector3(radius * 1.5f, 0.2f, radius * 1.5f), new Vector3(0f, 0.1f, 0f), stone);
                AddCylinder(root, radius * 0.5f, radius * 0.62f, radius, new Vector3(0f, 0.6f, 0f), owner, 8);
                break;
        }

        return new BuildingView(root, spin, building.Definition.Role, (building.Id % 7) * 0.4f);
    }

    private static Color porcelainOr(Color fallback, Color accent) => fallback.Lightened(0.18f);

    private static Color darkOr(Color fallback, Color accent) => fallback.Darkened(0.12f);

    private BuildingView CreateChoirBuilding(
        MatchBuilding building,
        Color owner,
        Color accent,
        float radius)
    {
        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        var bark = new Color("5b4b3a");
        var barkDark = owner.Darkened(0.35f);
        var leaf = new Color("4f9c62");
        var leafPale = new Color("9fe08a");
        var glow = new Color("d8ff9a");
        var chitin = new Color("6b5a7a");
        var flesh = new Color("b95b72");
        Node3D? spin = null;

        switch (building.TypeId)
        {
            case "choir.hearthroot":
                AddCylinder(root, radius * 0.52f, radius * 0.95f, radius * 0.35f, new Vector3(0f, 0.18f, 0f), barkDark, 9);
                for (var i = 0; i < 5; i++)
                {
                    var angle = i * MathF.PI * 2f / 5f;
                    AddCylinder(
                        root,
                        radius * 0.10f,
                        radius * 0.22f,
                        radius * 0.82f,
                        new Vector3(MathF.Cos(angle) * radius * 0.62f, 0.34f, MathF.Sin(angle) * radius * 0.62f),
                        bark,
                        6,
                        new Vector3(MathF.Sin(angle) * 38f, 0f, -MathF.Cos(angle) * 38f));
                    AddBox(
                        root,
                        new Vector3(radius * 0.32f, radius * 0.12f, radius * 0.34f),
                        new Vector3(MathF.Cos(angle) * radius * 0.66f, 0.12f, MathF.Sin(angle) * radius * 0.66f),
                        leaf.Darkened(0.12f),
                        new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                }

                AddCylinder(root, radius * 0.26f, radius * 0.36f, radius * 1.25f, new Vector3(0f, radius * 0.82f, 0f), bark, 9);
                AddCylinder(root, radius * 0.12f, radius * 0.22f, radius * 0.85f, new Vector3(radius * 0.32f, radius * 1.15f, 0f), bark, 7, new Vector3(0f, 0f, -34f));
                AddCylinder(root, radius * 0.10f, radius * 0.20f, radius * 0.78f, new Vector3(-radius * 0.30f, radius * 1.18f, 0f), bark, 7, new Vector3(0f, 0f, 36f));
                AddSphere(root, radius * 0.78f, new Vector3(0f, radius * 1.68f, 0f), leaf, new Vector3(1.15f, 0.72f, 1.05f));
                AddSphere(root, radius * 0.60f, new Vector3(radius * 0.36f, radius * 1.92f, radius * 0.16f), leaf.Lightened(0.25f), new Vector3(1f, 0.7f, 1f));
                AddSphere(root, radius * 0.54f, new Vector3(-radius * 0.40f, radius * 1.84f, -radius * 0.18f), leaf.Darkened(0.12f), new Vector3(1f, 0.72f, 1f));
                AddSphere(root, radius * 0.23f, new Vector3(0f, radius * 0.92f, radius * 0.28f), glow, emission: true);
                AddCylinder(root, radius * 0.16f, radius * 0.20f, 0.10f, new Vector3(0f, radius * 1.12f, radius * 0.32f), accent, 8, new Vector3(74f, 0f, 0f));
                spin = new Node3D { Position = new Vector3(0f, radius * 1.48f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 5; i++)
                {
                    var angle = i * MathF.PI * 0.4f;
                    AddSphere(
                        spin,
                        radius * 0.085f,
                        new Vector3(MathF.Cos(angle) * radius * 0.70f, MathF.Sin(angle * 2f) * radius * 0.16f, MathF.Sin(angle) * radius * 0.70f),
                        glow,
                        emission: true);
                }
                break;

            case "choir.brood_grove":
                AddCylinder(root, radius * 0.80f, radius * 0.95f, 0.16f, new Vector3(0f, 0.08f, 0f), barkDark, 10);
                AddCylinder(root, radius * 0.48f, radius * 0.64f, radius * 0.42f, new Vector3(0f, 0.36f, 0f), flesh.Darkened(0.22f), 9);
                // Mushroom caps and glowing brood sacs clustered around the grove.
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f + 0.35f;
                    var x = MathF.Cos(angle) * radius * 0.52f;
                    var z = MathF.Sin(angle) * radius * 0.52f;
                    AddCylinder(root, radius * 0.10f, radius * 0.14f, radius * 0.62f + (i % 2) * radius * 0.18f, new Vector3(x, 0.48f + (i % 2) * radius * 0.09f, z), bark, 7);
                    AddSphere(
                        root,
                        radius * 0.28f,
                        new Vector3(x, 0.82f + (i % 2) * radius * 0.20f, z),
                        i % 2 == 0 ? leaf : leafPale,
                        new Vector3(1f, 0.56f, 1f));
                    AddSphere(root, radius * 0.075f, new Vector3(x * 0.82f, 0.95f + (i % 2) * radius * 0.20f, z * 0.82f), glow, emission: true);
                }

                AddSphere(root, radius * 0.30f, new Vector3(0f, 0.68f, 0f), flesh);
                AddSphere(root, radius * 0.12f, new Vector3(0f, 0.86f, 0f), glow, emission: true);
                AddBox(root, new Vector3(radius * 0.84f, 0.055f, 0.16f), new Vector3(0f, 0.46f, radius * 0.32f), accent);
                spin = new Node3D { Position = new Vector3(0f, 0.75f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.PI * 2f / 3f;
                    AddSphere(spin, radius * 0.07f, new Vector3(MathF.Cos(angle) * radius * 0.34f, 0.16f, MathF.Sin(angle) * radius * 0.34f), glow, emission: true);
                }
                break;

            case "choir.seedpod":
                AddCylinder(root, radius * 0.78f, radius * 0.94f, 0.14f, new Vector3(0f, 0.07f, 0f), barkDark, 9);
                AddCylinder(root, radius * 0.34f, radius * 0.46f, radius * 0.65f, new Vector3(0f, 0.42f, 0f), leaf.Darkened(0.18f), 9);
                AddSphere(root, radius * 0.50f, new Vector3(0f, 0.78f, 0f), flesh, new Vector3(1f, 1.12f, 1f));
                AddCylinder(root, radius * 0.16f, radius * 0.28f, radius * 0.28f, new Vector3(0f, 1.12f, 0f), accent, 8);
                AddSphere(root, radius * 0.11f, new Vector3(0f, 1.26f, 0f), glow, emission: true);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    AddCylinder(
                        root,
                        radius * 0.06f,
                        radius * 0.09f,
                        radius * 0.46f,
                        new Vector3(MathF.Cos(angle) * radius * 0.40f, 0.52f, MathF.Sin(angle) * radius * 0.40f),
                        leafPale,
                        6,
                        new Vector3(MathF.Sin(angle) * 48f, 0f, -MathF.Cos(angle) * 48f));
                }
                AddSphere(root, radius * 0.10f, new Vector3(radius * 0.30f, 0.62f, radius * 0.22f), glow, emission: true);
                AddSphere(root, radius * 0.08f, new Vector3(-radius * 0.28f, 0.82f, -radius * 0.20f), glow, emission: true);
                break;

            case "choir.sunwell_bloom":
                AddCylinder(root, radius * 0.80f, radius * 0.95f, 0.16f, new Vector3(0f, 0.08f, 0f), barkDark, 10);
                AddCylinder(root, radius * 0.14f, radius * 0.24f, radius * 0.58f, new Vector3(0f, 0.44f, 0f), leaf.Darkened(0.15f), 8);
                spin = new Node3D { Position = new Vector3(0f, 0.78f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 6; i++)
                {
                    var angle = i * MathF.PI / 3f;
                    var petal = AddSphere(
                        spin,
                        radius * 0.34f,
                        new Vector3(MathF.Cos(angle) * radius * 0.46f, 0.02f, MathF.Sin(angle) * radius * 0.46f),
                        i % 2 == 0 ? leafPale : new Color("e7c9ff"),
                        new Vector3(1.2f, 0.24f, 0.62f));
                    petal.RotationDegrees = new Vector3(0f, -angle * 180f / MathF.PI, 10f);
                }

                AddCylinder(spin, radius * 0.27f, radius * 0.34f, 0.18f, new Vector3(0f, 0.08f, 0f), accent, 10);
                AddSphere(spin, radius * 0.19f, new Vector3(0f, 0.26f, 0f), glow, emission: true);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f + 0.4f;
                    AddCylinder(
                        root,
                        radius * 0.04f,
                        radius * 0.06f,
                        radius * 0.64f,
                        new Vector3(MathF.Cos(angle) * radius * 0.62f, 0.40f, MathF.Sin(angle) * radius * 0.62f),
                        leaf,
                        6,
                        new Vector3(MathF.Sin(angle) * 30f, 0f, -MathF.Cos(angle) * 30f));
                    AddSphere(root, radius * 0.07f, new Vector3(MathF.Cos(angle) * radius * 0.82f, 0.68f, MathF.Sin(angle) * radius * 0.82f), glow, emission: true);
                }
                break;

            case "choir.hearttree":
                AddCylinder(root, radius * 0.48f, radius * 0.85f, radius * 0.30f, new Vector3(0f, 0.15f, 0f), barkDark, 9);
                for (var i = 0; i < 6; i++)
                {
                    var angle = i * MathF.PI / 3f;
                    AddCylinder(
                        root,
                        radius * 0.07f,
                        radius * 0.16f,
                        radius * 0.74f,
                        new Vector3(MathF.Cos(angle) * radius * 0.52f, 0.30f, MathF.Sin(angle) * radius * 0.52f),
                        bark,
                        6,
                        new Vector3(MathF.Sin(angle) * 42f, 0f, -MathF.Cos(angle) * 42f));
                }

                AddCylinder(root, radius * 0.18f, radius * 0.30f, radius * 1.55f, new Vector3(0f, radius * 0.92f, 0f), bark, 9);
                AddBox(root, new Vector3(radius * 0.30f, radius * 0.48f, radius * 0.20f), new Vector3(0f, radius * 1.12f, radius * 0.22f), flesh);
                AddSphere(root, radius * 0.18f, new Vector3(0f, radius * 1.16f, radius * 0.32f), glow, emission: true);
                AddCylinder(root, radius * 0.07f, radius * 0.15f, radius * 1.25f, new Vector3(radius * 0.34f, radius * 1.36f, radius * 0.16f), bark, 6, new Vector3(12f, 0f, -40f));
                AddCylinder(root, radius * 0.07f, radius * 0.15f, radius * 1.20f, new Vector3(-radius * 0.36f, radius * 1.38f, -radius * 0.12f), bark, 6, new Vector3(-8f, 0f, 42f));
                AddSphere(root, radius * 0.72f, new Vector3(0f, radius * 2.0f, 0f), leaf, new Vector3(1.0f, 0.62f, 1.0f));
                AddSphere(root, radius * 0.48f, new Vector3(radius * 0.44f, radius * 2.12f, radius * 0.14f), leafPale, new Vector3(1f, 0.64f, 1f));
                AddSphere(root, radius * 0.44f, new Vector3(-radius * 0.46f, radius * 2.06f, -radius * 0.16f), leaf.Darkened(0.12f), new Vector3(1f, 0.66f, 1f));
                spin = new Node3D { Position = new Vector3(0f, radius * 1.18f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f;
                    AddCylinder(spin, 0.015f, 0.02f, radius * 0.40f, new Vector3(MathF.Cos(angle) * radius * 0.44f, radius * 0.28f, MathF.Sin(angle) * radius * 0.44f), accent, 5);
                    AddSphere(spin, radius * 0.075f, new Vector3(MathF.Cos(angle) * radius * 0.44f, radius * 0.06f, MathF.Sin(angle) * radius * 0.44f), glow, emission: true);
                }
                break;

            case "choir.cloud_roost":
                AddCylinder(root, radius * 0.78f, radius * 0.92f, 0.16f, new Vector3(0f, 0.08f, 0f), barkDark, 9);
                AddCylinder(root, radius * 0.20f, radius * 0.34f, radius * 1.75f, new Vector3(0f, radius * 0.96f, 0f), bark, 8);
                AddCylinder(root, radius * 0.46f, radius * 0.58f, 0.10f, new Vector3(0f, radius * 0.66f, 0f), leaf.Darkened(0.10f), 10);
                AddSphere(root, radius * 0.52f, new Vector3(0f, radius * 0.66f, 0f), new Color("7a6a52"), new Vector3(1f, 0.25f, 1f));
                AddCylinder(root, radius * 0.38f, radius * 0.48f, 0.09f, new Vector3(0f, radius * 1.26f, 0f), leaf, 9);
                AddSphere(root, radius * 0.40f, new Vector3(0f, radius * 1.26f, 0f), new Color("8a775d"), new Vector3(1f, 0.24f, 1f));
                AddCylinder(root, radius * 0.24f, radius * 0.34f, 0.08f, new Vector3(0f, radius * 1.70f, 0f), leafPale, 8);
                AddCylinder(root, radius * 0.16f, radius * 0.24f, radius * 0.32f, new Vector3(radius * 0.30f, radius * 1.52f, radius * 0.16f), leaf, 7, new Vector3(0f, 0f, -28f));
                AddSphere(root, radius * 0.12f, new Vector3(radius * 0.42f, radius * 1.70f, radius * 0.22f), glow, emission: true);
                AddBox(root, new Vector3(radius * 0.32f, 0.05f, radius * 0.16f), new Vector3(-radius * 0.32f, radius * 0.96f, radius * 0.10f), accent);
                spin = new Node3D { Position = new Vector3(0f, radius * 1.98f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.PI * 2f / 3f;
                    AddBox(spin, new Vector3(radius * 0.28f, 0.025f, 0.06f), new Vector3(MathF.Cos(angle) * radius * 0.18f, 0f, MathF.Sin(angle) * radius * 0.18f), accent, new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                }
                AddSphere(spin, radius * 0.085f, new Vector3(0f, 0.10f, 0f), glow, emission: true);
                break;

            case "choir.elder_glade":
                AddCylinder(root, radius * 0.82f, radius * 1.02f, 0.18f, new Vector3(0f, 0.09f, 0f), barkDark, 10);
                for (var i = 0; i < 6; i++)
                {
                    var angle = i * MathF.PI / 3f + 0.2f;
                    AddCylinder(
                        root,
                        radius * 0.08f,
                        radius * 0.18f,
                        radius * 0.88f,
                        new Vector3(MathF.Cos(angle) * radius * 0.58f, 0.38f, MathF.Sin(angle) * radius * 0.58f),
                        bark,
                        6,
                        new Vector3(MathF.Sin(angle) * 42f, 0f, -MathF.Cos(angle) * 42f));
                    AddSphere(
                        root,
                        radius * 0.12f,
                        new Vector3(MathF.Cos(angle) * radius * 0.82f, 0.18f, MathF.Sin(angle) * radius * 0.82f),
                        i % 2 == 0 ? leafPale : accent,
                        emission: i % 2 == 0);
                }

                AddCylinder(root, radius * 0.30f, radius * 0.44f, radius * 1.72f, new Vector3(0f, radius * 1.02f, 0f), bark, 10);
                AddSphere(root, radius * 0.30f, new Vector3(0f, radius * 1.16f, radius * 0.28f), glow, emission: true);
                AddCylinder(root, radius * 0.09f, radius * 0.18f, radius * 1.34f, new Vector3(radius * 0.42f, radius * 1.46f, radius * 0.14f), bark, 7, new Vector3(10f, 0f, -42f));
                AddCylinder(root, radius * 0.09f, radius * 0.18f, radius * 1.28f, new Vector3(-radius * 0.44f, radius * 1.48f, -radius * 0.12f), bark, 7, new Vector3(-8f, 0f, 44f));
                AddSphere(root, radius * 0.86f, new Vector3(0f, radius * 2.14f, 0f), leaf, new Vector3(1.1f, 0.60f, 1.05f));
                AddSphere(root, radius * 0.58f, new Vector3(radius * 0.46f, radius * 2.28f, radius * 0.16f), leafPale, new Vector3(1f, 0.62f, 1f));
                AddSphere(root, radius * 0.52f, new Vector3(-radius * 0.48f, radius * 2.20f, -radius * 0.18f), leaf.Darkened(0.12f), new Vector3(1f, 0.64f, 1f));
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f + 0.4f;
                    AddCylinder(
                        root,
                        radius * 0.04f,
                        radius * 0.055f,
                        radius * 0.76f,
                        new Vector3(MathF.Cos(angle) * radius * 0.72f, radius * 0.72f, MathF.Sin(angle) * radius * 0.72f),
                        bark,
                        5,
                        new Vector3(MathF.Sin(angle) * 20f, 0f, -MathF.Cos(angle) * 20f));
                    AddSphere(root, radius * 0.08f, new Vector3(MathF.Cos(angle) * radius * 0.86f, radius * 0.32f, MathF.Sin(angle) * radius * 0.86f), glow, emission: true);
                }

                spin = new Node3D { Position = new Vector3(0f, radius * 1.88f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    AddSphere(spin, radius * 0.085f, new Vector3(MathF.Cos(angle) * radius * 0.78f, 0f, MathF.Sin(angle) * radius * 0.78f), accent, emission: true);
                }
                break;

            default:
                AddCylinder(root, radius * 0.6f, radius * 0.85f, radius, new Vector3(0f, radius * 0.5f, 0f), leaf, 9);
                AddSphere(root, radius * 0.6f, new Vector3(0f, radius * 1.2f, 0f), leafPale);
                break;
        }

        MeshInstance3D? canopyRing = null;
        StandardMaterial3D? canopyMaterial = null;
        if (building.Definition.CanopyRadius > 0f)
        {
            (canopyRing, canopyMaterial) = AddAuraDisc(
                root,
                building.Definition.CanopyRadius,
                new Color("6fbf8b"),
                0.04f,
                0.12f,
                AuraPattern.Canopy);
            canopyRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        return new BuildingView(
            root,
            spin,
            building.Definition.Role,
            (building.Id % 7) * 0.4f,
            building.OwnerId,
            canopyRing,
            canopyMaterial);
    }

    private BuildingView CreateRorghBuilding(
        MatchBuilding building,
        Color owner,
        Color accent,
        float radius)
    {
        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        var porcelain = new Color("e8e3d8");
        var ivory = new Color("f4efe4");
        var glass = new Color("1d2028");
        var gold = accent;
        var robe = new Color("8c2f3a");
        var glow = new Color("ffe6a3");
        Node3D? spin = null;

        switch (building.TypeId)
        {
            case "rorgh.reliquary":
                AddCylinder(root, radius * 1.02f, radius * 1.12f, 3f, new Vector3(0f, 0.09f, 0f), porcelain, 10);
                AddCylinder(root, radius * 0.88f, radius * 0.94f, 0.10f, new Vector3(0f, 0.27f, 0f), gold, 12);
                AddBox(root, new Vector3(radius * 1.32f, radius * 0.72f, radius * 1.12f), new Vector3(0f, radius * 0.70f, 0f), robe);
                AddBox(root, new Vector3(radius * 1.12f, radius * 0.22f, radius * 0.94f), new Vector3(0f, radius * 1.12f, -radius * 0.04f), porcelain);
                AddBox(root, new Vector3(radius * 0.72f, radius * 0.78f, radius * 0.72f), new Vector3(0f, radius * 1.42f, 0f), ivory);
                AddBox(root, new Vector3(radius * 0.36f, radius * 0.48f, 0.045f), new Vector3(0f, radius * 0.86f, radius * 0.61f), glass);
                AddBox(root, new Vector3(radius * 0.30f, radius * 0.42f, 0.05f), new Vector3(0f, radius * 0.86f, radius * 0.64f), gold, new Vector3(0f, 0f, 45f));
                AddSphere(root, radius * 0.18f, new Vector3(0f, radius * 1.44f, radius * 0.48f), glow, emission: true);
                AddCylinder(root, 0.05f, radius * 0.30f, radius * 0.46f, new Vector3(0f, radius * 1.96f, 0f), gold, 8);
                AddCylinder(root, 0.0f, radius * 0.13f, radius * 0.62f, new Vector3(0f, radius * 2.34f, 0f), ivory, 8);
                AddSphere(root, radius * 0.12f, new Vector3(0f, radius * 2.70f, 0f), glow, emission: true);
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.10f, radius * 0.14f, radius * 1.28f, new Vector3(sx * radius * 0.68f, radius * 0.64f, sz * radius * 0.58f), porcelain, 8);
                    AddSphere(root, radius * 0.075f, new Vector3(sx * radius * 0.68f, radius * 1.38f, sz * radius * 0.58f), glow, emission: true);
                    AddCylinder(root, radius * 0.16f, radius * 0.18f, 0.05f, new Vector3(sx * radius * 0.68f, radius * 1.28f, sz * radius * 0.58f), gold, 8);
                }

                spin = new Node3D { Position = new Vector3(0f, radius * 1.44f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f + 0.3f;
                    AddBox(spin, new Vector3(radius * 0.42f, 0.045f, 0.06f), new Vector3(MathF.Cos(angle) * radius * 0.78f, 0f, MathF.Sin(angle) * radius * 0.78f), gold, new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                    AddSphere(spin, radius * 0.06f, new Vector3(MathF.Cos(angle) * radius * 0.98f, 0f, MathF.Sin(angle) * radius * 0.98f), glow, emission: true);
                }
                break;

            case "rorgh.chorus_hall":
                AddBox(root, new Vector3(radius * 1.94f, 0.16f, radius * 1.94f), new Vector3(0f, 0.08f, 0f), porcelain);
                AddBox(root, new Vector3(radius * 1.32f, radius * 0.58f, radius * 1.16f), new Vector3(0f, radius * 0.46f, 0f), robe);
                AddBox(root, new Vector3(radius * 1.48f, 0.12f, radius * 1.30f), new Vector3(0f, radius * 0.90f, 0f), porcelain);
                AddBox(root, new Vector3(radius * 1.18f, 0.12f, radius * 1.02f), new Vector3(0f, radius * 1.04f, 0f), gold);
                AddBox(root, new Vector3(radius * 0.68f, radius * 0.32f, radius * 0.68f), new Vector3(0f, radius * 1.20f, 0f), ivory);
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.085f, radius * 0.11f, radius * 0.82f, new Vector3(sx * radius * 0.57f, radius * 0.50f, sz * radius * 0.48f), ivory, 8);
                    AddBox(root, new Vector3(radius * 0.18f, 0.07f, radius * 0.18f), new Vector3(sx * radius * 0.57f, radius * 0.94f, sz * radius * 0.48f), gold);
                }

                AddBox(root, new Vector3(radius * 0.34f, radius * 0.48f, 0.05f), new Vector3(0f, radius * 0.52f, radius * 0.61f), glass);
                AddBox(root, new Vector3(radius * 0.24f, radius * 0.36f, 0.055f), new Vector3(0f, radius * 0.54f, radius * 0.64f), glow, emission: true);
                AddCylinder(root, 0.03f, 0.05f, radius * 1.34f, new Vector3(-radius * 0.70f, radius * 0.76f, radius * 0.46f), ivory, 6);
                AddBox(root, new Vector3(radius * 0.42f, radius * 0.34f, 0.03f), new Vector3(-radius * 0.88f, radius * 1.02f, radius * 0.46f), robe);
                AddBox(root, new Vector3(radius * 0.20f, radius * 0.20f, 0.035f), new Vector3(-radius * 0.88f, radius * 1.02f, radius * 0.48f), gold);
                spin = new Node3D { Position = new Vector3(0f, radius * 1.40f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f;
                    AddSphere(spin, radius * 0.07f, new Vector3(MathF.Cos(angle) * radius * 0.46f, 0f, MathF.Sin(angle) * radius * 0.46f), glow, emission: true);
                }
                break;

            case "rorgh.relay":
                AddCylinder(root, radius * 0.78f, radius * 0.90f, 0.14f, new Vector3(0f, 0.07f, 0f), porcelain, 8);
                AddCylinder(root, radius * 0.26f, radius * 0.38f, radius * 0.72f, new Vector3(0f, 0.44f, 0f), ivory, 8);
                AddCylinder(root, radius * 0.20f, radius * 0.26f, radius * 0.24f, new Vector3(0f, radius * 0.94f, 0f), gold, 8);
                AddCylinder(root, radius * 0.10f, radius * 0.16f, radius * 0.86f, new Vector3(0f, radius * 1.34f, 0f), glass, 6);
                AddSphere(root, radius * 0.17f, new Vector3(0f, radius * 1.82f, 0f), glow, emission: true);
                AddCylinder(root, radius * 0.28f, radius * 0.28f, 0.045f, new Vector3(0f, radius * 1.58f, 0f), gold, 14);
                spin = new Node3D { Position = new Vector3(0f, radius * 1.02f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f;
                    AddBox(spin, new Vector3(radius * 0.48f, 0.035f, 0.055f), new Vector3(MathF.Cos(angle) * radius * 0.46f, 0f, MathF.Sin(angle) * radius * 0.46f), gold, new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                    AddSphere(spin, radius * 0.055f, new Vector3(MathF.Cos(angle) * radius * 0.72f, 0f, MathF.Sin(angle) * radius * 0.72f), glow, emission: true);
                }
                break;

            case "rorgh.chorus_lens":
                AddCylinder(root, radius * 0.82f, radius * 0.94f, 0.15f, new Vector3(0f, 0.075f, 0f), porcelain, 9);
                AddCylinder(root, radius * 0.26f, radius * 0.44f, radius * 0.62f, new Vector3(0f, 0.40f, 0f), robe, 8);
                AddCylinder(root, radius * 0.34f, radius * 0.28f, 0.16f, new Vector3(0f, 0.78f, 0f), gold, 10);
                AddSphere(root, radius * 0.27f, new Vector3(0f, 1.02f, 0f), glow, new Vector3(1f, 1.1f, 1f), emission: true);
                AddCylinder(root, radius * 0.38f, radius * 0.38f, 0.04f, new Vector3(0f, 1.02f, 0f), ivory, 16, new Vector3(28f, 0f, 0f));
                spin = new Node3D { Position = new Vector3(0f, 1.02f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    AddBox(spin, new Vector3(radius * 0.46f, 0.035f, 0.06f), new Vector3(MathF.Cos(angle) * radius * 0.48f, 0f, MathF.Sin(angle) * radius * 0.48f), gold, new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                }

                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f + 0.4f;
                    AddCylinder(root, radius * 0.05f, radius * 0.08f, radius * 0.52f, new Vector3(MathF.Cos(angle) * radius * 0.58f, 0.38f, MathF.Sin(angle) * radius * 0.58f), ivory, 6, new Vector3(MathF.Sin(angle) * 34f, 0f, -MathF.Cos(angle) * 34f));
                }
                break;

            case "rorgh.sanctum":
                AddBox(root, new Vector3(radius * 1.84f, 0.16f, radius * 1.84f), new Vector3(0f, 0.08f, 0f), porcelain);
                AddBox(root, new Vector3(radius * 1.26f, radius * 0.42f, radius * 1.0f), new Vector3(0f, radius * 0.34f, 0f), robe);
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.085f, radius * 0.11f, radius * 1.42f, new Vector3(sx * radius * 0.48f, radius * 0.78f, sz * radius * 0.44f), ivory, 8);
                    AddCylinder(root, radius * 0.14f, radius * 0.16f, 0.06f, new Vector3(sx * radius * 0.48f, radius * 1.48f, sz * radius * 0.44f), gold, 8);
                }

                AddBox(root, new Vector3(radius * 1.36f, 0.14f, radius * 1.16f), new Vector3(0f, radius * 1.56f, 0f), porcelain);
                AddBox(root, new Vector3(radius * 1.06f, 0.12f, radius * 0.86f), new Vector3(0f, radius * 1.70f, 0f), gold);
                AddBox(root, new Vector3(radius * 0.34f, radius * 0.54f, 0.05f), new Vector3(0f, radius * 0.68f, radius * 0.52f), glass);
                AddBox(root, new Vector3(radius * 0.25f, radius * 0.42f, 0.055f), new Vector3(0f, radius * 0.68f, radius * 0.55f), glow, emission: true);
                AddCylinder(root, radius * 0.10f, radius * 0.20f, radius * 0.64f, new Vector3(0f, radius * 1.96f, 0f), gold, 7);
                AddSphere(root, radius * 0.15f, new Vector3(0f, radius * 2.32f, 0f), glow, emission: true);
                spin = new Node3D { Position = new Vector3(0f, radius * 1.18f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f;
                    AddCylinder(spin, 0.018f, 0.024f, radius * 0.36f, new Vector3(MathF.Cos(angle) * radius * 0.34f, -radius * 0.22f, MathF.Sin(angle) * radius * 0.34f), gold, 5);
                    AddSphere(spin, radius * 0.06f, new Vector3(MathF.Cos(angle) * radius * 0.34f, -radius * 0.42f, MathF.Sin(angle) * radius * 0.34f), glow, emission: true);
                }
                break;

            case "rorgh.procession_gate":
                AddBox(root, new Vector3(radius * 1.9f, 0.16f, radius * 1.9f), new Vector3(0f, 0.08f, 0f), porcelain);
                AddBox(root, new Vector3(radius * 1.42f, radius * 0.42f, radius * 0.68f), new Vector3(0f, radius * 0.34f, 0f), robe);
                for (var i = 0; i < 2; i++)
                {
                    var sx = i == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.13f, radius * 0.17f, radius * 1.78f, new Vector3(sx * radius * 0.52f, radius * 0.97f, 0f), ivory, 8);
                    AddCylinder(root, radius * 0.19f, radius * 0.21f, 0.07f, new Vector3(sx * radius * 0.52f, radius * 0.36f, 0f), gold, 8);
                    AddCylinder(root, radius * 0.20f, radius * 0.16f, 0.12f, new Vector3(sx * radius * 0.52f, radius * 1.86f, 0f), gold, 8);
                    AddSphere(root, radius * 0.08f, new Vector3(sx * radius * 0.52f, radius * 2.06f, 0f), glow, emission: true);
                }

                AddBox(root, new Vector3(radius * 1.46f, 0.18f, radius * 0.5f), new Vector3(0f, radius * 1.88f, 0f), porcelain);
                AddBox(root, new Vector3(radius * 1.16f, 0.14f, radius * 0.24f), new Vector3(0f, radius * 2.04f, 0f), gold);
                var portal = AddCylinder(root, radius * 0.46f, radius * 0.46f, 0.08f, new Vector3(0f, radius * 1.14f, 0f), new Color("9fe8ff"), 18, new Vector3(90f, 0f, 0f), emission: true);
                portal.Scale = new Vector3(1f, 1f, 1.15f);
                AddCylinder(root, radius * 0.36f, radius * 0.36f, 0.09f, new Vector3(0f, radius * 1.14f, 0f), glass, 16, new Vector3(90f, 0f, 0f));
                AddSphere(root, radius * 0.14f, new Vector3(0f, radius * 1.14f, radius * 0.2f), glow, emission: true);
                spin = new Node3D { Position = new Vector3(0f, radius * 1.14f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    AddBox(spin, new Vector3(radius * 0.54f, 0.04f, 0.06f), new Vector3(MathF.Cos(angle) * radius * 0.56f, 0f, MathF.Sin(angle) * radius * 0.14f), gold, new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                }
                break;

            default:
                AddCylinder(root, radius * 0.72f, radius * 0.9f, radius, new Vector3(0f, radius * 0.5f, 0f), porcelain, 9);
                AddCylinder(root, radius * 0.34f, radius * 0.42f, radius * 0.9f, new Vector3(0f, radius * 1.25f, 0f), gold, 8);
                break;
        }

        MeshInstance3D? processionRing = null;
        StandardMaterial3D? processionMaterial = null;
        if (building.Definition.ProcessionRadius > 0f)
        {
            (processionRing, processionMaterial) = AddAuraDisc(
                root,
                building.Definition.ProcessionRadius,
                new Color("ffd98a"),
                0.045f,
                0.14f,
                AuraPattern.Mandala);
            processionRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        return new BuildingView(
            root,
            spin,
            building.Definition.Role,
            (building.Id % 7) * 0.4f,
            building.OwnerId,
            null,
            null,
            processionRing,
            processionMaterial);
    }

    private void SyncLatticeThreads(MatchSimulation match)
    {
        if (_latticeMesh is null)
        {
            return;
        }

        if (ReferenceEquals(_latticeLastMatch, match) && _latticeLastTick == match.Tick)
        {
            return;
        }

        _latticeLastMatch = match;
        _latticeLastTick = match.Tick;
        var hasRorghPlayer = false;
        foreach (var player in match.Players)
        {
            if (player.RaceId == "rorgh")
            {
                hasRorghPlayer = true;
                break;
            }
        }

        if (!hasRorghPlayer)
        {
            if (_latticeHasContent)
            {
                _latticeMesh.ClearSurfaces();
                _latticeHasContent = false;
            }

            return;
        }

        _latticeMesh.ClearSurfaces();
        _latticeHasContent = false;
        _rorghUnitScratch.Clear();
        foreach (var unit in match.Units)
        {
            if (unit.IsAlive && _unitViews.ContainsKey(unit.Id) && match.IsRorghUnit(unit))
            {
                _rorghUnitScratch.Add(unit);
            }
        }

        _rorghUnitScratch.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        var rorghUnits = _rorghUnitScratch;
        var wroteSurface = false;
        for (var i = 0; i < rorghUnits.Count; i++)
        {
            var first = rorghUnits[i];
            var radius = match.GetLatticeRadius(first.OwnerId);
            var radiusSquared = radius * radius;
            for (var j = i + 1; j < rorghUnits.Count; j++)
            {
                var second = rorghUnits[j];
                if (second.OwnerId != first.OwnerId ||
                    Vec2.DistanceSquared(first.Body.Position, second.Body.Position) > radiusSquared)
                {
                    continue;
                }

                if (!wroteSurface)
                {
                    _latticeMesh.SurfaceBegin(Mesh.PrimitiveType.Lines, _latticeMaterial);
                    wroteSurface = true;
                }

                _latticeMesh.SurfaceAddVertex(new Vector3(
                    first.Body.Position.X,
                    TerrainHeightAt(first.Body.Position) + 0.56f,
                    first.Body.Position.Y));
                _latticeMesh.SurfaceAddVertex(new Vector3(
                    second.Body.Position.X,
                    TerrainHeightAt(second.Body.Position) + 0.56f,
                    second.Body.Position.Y));
            }
        }

        if (wroteSurface)
        {
            _latticeMesh.SurfaceEnd();
            _latticeHasContent = true;
        }
    }

    private BuildingView CreateUnwrittenBuilding(
        MatchBuilding building,
        Color owner,
        Color accent,
        float radius)
    {
        var root = new Node3D
        {
            Position = new Vector3(building.Position.X, TerrainHeightAt(building.Position), building.Position.Y)
        };
        var ivory = new Color("eee7d6");
        var parchment = new Color("d8c9a8");
        var graphite = new Color("3a404b");
        var ink = new Color("2b313d");
        var cyan = new Color("7fdcff");
        var vermilion = new Color("d94f3d");
        Node3D? spin = null;

        switch (building.TypeId)
        {
            case "unwritten.scriptorium":
                AddCylinder(root, radius * 0.92f, radius * 1.02f, 0.16f, new Vector3(0f, 0.08f, 0f), ivory, 8);
                AddBox(root, new Vector3(radius * 1.34f, radius * 0.62f, radius * 1.0f), new Vector3(0f, radius * 0.48f, 0f), parchment);
                AddBox(root, new Vector3(radius * 1.44f, 0.12f, radius * 1.12f), new Vector3(0f, radius * 0.82f, 0f), ivory);
                AddBox(root, new Vector3(radius * 0.94f, radius * 0.48f, radius * 0.76f), new Vector3(0f, radius * 1.10f, 0f), ivory);
                AddBox(root, new Vector3(radius * 1.06f, 0.10f, radius * 0.86f), new Vector3(0f, radius * 1.36f, 0f), graphite);
                AddCylinder(root, 0.04f, radius * 0.24f, radius * 0.52f, new Vector3(0f, radius * 1.60f, 0f), cyan, 4, emission: true);
                AddBox(root, new Vector3(radius * 0.34f, radius * 0.50f, 0.04f), new Vector3(0f, radius * 0.68f, radius * 0.51f), ink);
                AddBox(root, new Vector3(radius * 0.26f, radius * 0.38f, 0.045f), new Vector3(0f, radius * 0.68f, radius * 0.53f), cyan, emission: true);
                AddBox(root, new Vector3(radius * 0.62f, 0.045f, radius * 0.22f), new Vector3(0f, radius * 0.56f, radius * 0.66f), vermilion);
                for (var i = 0; i < 4; i++)
                {
                    var sx = i < 2 ? -1f : 1f;
                    var sz = i % 2 == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.085f, radius * 0.11f, radius * 0.72f, new Vector3(sx * radius * 0.58f, radius * 0.46f, sz * radius * 0.42f), ivory, 7);
                    AddBox(root, new Vector3(radius * 0.16f, 0.06f, radius * 0.16f), new Vector3(sx * radius * 0.58f, radius * 0.82f, sz * radius * 0.42f), cyan, emission: true);
                }

                spin = new Node3D { Position = new Vector3(0f, radius * 1.32f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    var angle = i * MathF.PI * 0.5f;
                    AddBox(spin, new Vector3(radius * 0.56f, 0.03f, 0.05f), new Vector3(MathF.Cos(angle) * radius * 0.38f, 0f, MathF.Sin(angle) * radius * 0.38f), cyan, new Vector3(0f, -angle * 180f / MathF.PI, 0f), emission: true);
                }
                break;

            case "unwritten.drafting_hall":
                AddBox(root, new Vector3(radius * 1.9f, 0.15f, radius * 1.9f), new Vector3(0f, 0.075f, 0f), ivory);
                AddBox(root, new Vector3(radius * 1.2f, radius * 0.52f, radius * 1.0f), new Vector3(-radius * 0.16f, radius * 0.40f, 0f), parchment);
                AddBox(root, new Vector3(radius * 1.36f, 0.10f, radius * 1.14f), new Vector3(-radius * 0.16f, radius * 0.72f, 0f), graphite);
                AddBox(root, new Vector3(radius * 0.96f, radius * 0.40f, radius * 0.8f), new Vector3(-radius * 0.16f, radius * 0.95f, 0f), ivory);
                AddBox(root, new Vector3(radius * 0.66f, 0.16f, radius * 0.56f), new Vector3(radius * 0.48f, 0.32f, radius * 0.28f), parchment, new Vector3(0f, 18f, 0f));
                AddBox(root, new Vector3(radius * 0.50f, 0.05f, radius * 0.38f), new Vector3(radius * 0.48f, 0.42f, radius * 0.28f), cyan, new Vector3(0f, 18f, 0f), emission: true);
                AddCylinder(root, 0.022f, 0.028f, radius * 0.72f, new Vector3(radius * 0.52f, 0.62f, radius * 0.28f), ivory, 5);
                AddBox(root, new Vector3(radius * 0.26f, 0.10f, 0.04f), new Vector3(radius * 0.64f, 0.98f, radius * 0.28f), vermilion);
                AddBox(root, new Vector3(radius * 0.32f, radius * 0.36f, 0.05f), new Vector3(-radius * 0.16f, radius * 0.46f, radius * 0.51f), ink);
                AddBox(root, new Vector3(radius * 0.24f, radius * 0.26f, 0.055f), new Vector3(-radius * 0.16f, radius * 0.46f, radius * 0.53f), cyan, emission: true);
                for (var i = 0; i < 3; i++)
                {
                    AddBox(root, new Vector3(radius * 0.30f, 0.05f, radius * 0.22f), new Vector3(radius * (0.18f + i * 0.24f), 0.24f, -radius * (0.42f - i * 0.26f)), i == 1 ? cyan : parchment);
                }

                spin = new Node3D { Position = new Vector3(0f, radius * 1.18f, 0f) };
                root.AddChild(spin);
                AddCylinder(spin, radius * 0.34f, radius * 0.34f, 0.03f, Vector3.Zero, cyan, 16, new Vector3(90f, 0f, 0f), emission: true);
                break;

            case "unwritten.folio_cache":
                AddCylinder(root, radius * 0.82f, radius * 0.94f, 0.14f, new Vector3(0f, 0.07f, 0f), ivory, 8);
                AddBox(root, new Vector3(radius * 0.94f, radius * 0.72f, radius * 0.86f), new Vector3(-radius * 0.14f, radius * 0.42f, 0f), parchment);
                AddBox(root, new Vector3(radius * 0.82f, radius * 0.16f, radius * 0.74f), new Vector3(-radius * 0.14f, radius * 0.82f, 0f), ivory);
                AddBox(root, new Vector3(radius * 0.70f, radius * 0.52f, radius * 0.64f), new Vector3(radius * 0.34f, radius * 0.34f, radius * 0.10f), ivory);
                AddBox(root, new Vector3(radius * 0.62f, 0.06f, radius * 0.56f), new Vector3(radius * 0.34f, radius * 0.61f, radius * 0.10f), graphite);
                for (var i = 0; i < 3; i++)
                {
                    AddBox(root, new Vector3(radius * 0.46f, 0.08f, radius * 0.34f), new Vector3(-radius * 0.16f, radius * (0.98f + i * 0.11f), 0f), i == 2 ? cyan : parchment, new Vector3(0f, i * 8f, 0f), emission: i == 2);
                }

                AddCylinder(root, radius * 0.05f, radius * 0.08f, radius * 0.5f, new Vector3(radius * 0.12f, radius * 0.98f, -radius * 0.22f), ivory, 6);
                AddBox(root, new Vector3(radius * 0.24f, 0.08f, 0.04f), new Vector3(radius * 0.34f, radius * 1.2f, -radius * 0.22f), vermilion);
                break;

            case "unwritten.margin_siphon":
                AddCylinder(root, radius * 0.82f, radius * 0.94f, 0.15f, new Vector3(0f, 0.075f, 0f), ivory, 9);
                AddCylinder(root, radius * 0.24f, radius * 0.4f, radius * 0.58f, new Vector3(0f, 0.39f, 0f), parchment, 8);
                AddCylinder(root, radius * 0.38f, radius * 0.34f, 0.2f, new Vector3(0f, 0.72f, 0f), graphite, 10);
                AddSphere(root, radius * 0.28f, new Vector3(0f, 0.92f, 0f), cyan, new Vector3(1f, 0.8f, 1f), emission: true);
                AddCylinder(root, radius * 0.40f, radius * 0.40f, 0.04f, new Vector3(0f, 0.92f, 0f), ivory, 16, new Vector3(26f, 0f, 0f));
                spin = new Node3D { Position = new Vector3(0f, 0.92f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f;
                    AddBox(spin, new Vector3(radius * 0.34f, 0.04f, 0.05f), new Vector3(MathF.Cos(angle) * radius * 0.34f, 0f, MathF.Sin(angle) * radius * 0.34f), cyan, new Vector3(0f, -angle * 180f / MathF.PI, 0f), emission: true);
                }

                for (var i = 0; i < 3; i++)
                {
                    var angle = i * MathF.Tau / 3f + 0.5f;
                    AddCylinder(root, 0.025f, 0.04f, radius * 0.6f, new Vector3(MathF.Cos(angle) * radius * 0.56f, 0.38f, MathF.Sin(angle) * radius * 0.56f), ink, 5, new Vector3(MathF.Sin(angle) * 28f, 0f, -MathF.Cos(angle) * 28f));
                    AddBox(root, new Vector3(radius * 0.14f, 0.20f, 0.05f), new Vector3(MathF.Cos(angle) * radius * 0.78f, 0.28f, MathF.Sin(angle) * radius * 0.78f), i == 0 ? vermilion : parchment, new Vector3(0f, -angle * 180f / MathF.PI, 0f));
                }
                break;

            case "unwritten.observatory":
                AddCylinder(root, radius * 0.88f, radius * 1.0f, 0.16f, new Vector3(0f, 0.08f, 0f), ivory, 10);
                AddCylinder(root, radius * 0.36f, radius * 0.50f, radius * 0.78f, new Vector3(0f, 0.50f, 0f), parchment, 9);
                AddCylinder(root, radius * 0.42f, radius * 0.38f, 0.14f, new Vector3(0f, 0.94f, 0f), graphite, 10);
                AddSphere(root, radius * 0.28f, new Vector3(0f, 1.18f, 0f), cyan, emission: true);
                AddCylinder(root, radius * 0.10f, radius * 0.14f, radius * 0.86f, new Vector3(radius * 0.28f, 1.42f, 0.06f), ivory, 7, new Vector3(0f, 0f, -34f));
                AddCylinder(root, radius * 0.16f, radius * 0.12f, 0.16f, new Vector3(radius * 0.50f, 1.78f, 0.06f), cyan, 8, new Vector3(0f, 0f, -34f), emission: true);
                spin = new Node3D { Position = new Vector3(0f, 1.18f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 2; i++)
                {
                    AddCylinder(spin, radius * 0.58f, radius * 0.58f, 0.035f, Vector3.Zero, i == 0 ? cyan : ivory, 18, new Vector3(i == 0 ? 28f : -32f, 0f, i == 0 ? 14f : -18f), emission: i == 0);
                    AddSphere(spin, radius * 0.07f, new Vector3(radius * 0.58f, 0f, 0f), i == 0 ? cyan : vermilion, emission: i == 0);
                }

                AddCylinder(root, radius * 0.04f, radius * 0.06f, radius * 0.58f, new Vector3(-radius * 0.48f, 0.42f, radius * 0.26f), ivory, 5);
                AddBox(root, new Vector3(radius * 0.34f, radius * 0.28f, 0.04f), new Vector3(-radius * 0.60f, 0.72f, radius * 0.26f), parchment);
                AddBox(root, new Vector3(radius * 0.16f, 0.04f, 0.05f), new Vector3(-radius * 0.60f, 0.76f, radius * 0.28f), vermilion);
                break;

            case "unwritten.cathedral":
                AddBox(root, new Vector3(radius * 1.94f, 0.16f, radius * 1.94f), new Vector3(0f, 0.08f, 0f), ivory);
                AddBox(root, new Vector3(radius * 1.42f, radius * 0.64f, radius * 1.08f), new Vector3(0f, radius * 0.48f, 0f), parchment);
                AddBox(root, new Vector3(radius * 1.52f, 0.12f, radius * 1.18f), new Vector3(0f, radius * 0.84f, 0f), graphite);
                AddBox(root, new Vector3(radius * 1.08f, radius * 0.76f, radius * 0.78f), new Vector3(0f, radius * 1.30f, 0f), ivory);
                AddBox(root, new Vector3(radius * 0.82f, radius * 0.54f, radius * 0.58f), new Vector3(0f, radius * 1.95f, 0f), parchment);
                AddBox(root, new Vector3(radius * 0.98f, 0.10f, radius * 0.72f), new Vector3(0f, radius * 2.24f, 0f), graphite);
                for (var i = 0; i < 2; i++)
                {
                    var sx = i == 0 ? -1f : 1f;
                    AddCylinder(root, radius * 0.085f, radius * 0.12f, radius * 1.24f, new Vector3(sx * radius * 0.66f, radius * 0.74f, radius * 0.10f), ivory, 8);
                    AddCylinder(root, radius * 0.12f, radius * 0.14f, 0.07f, new Vector3(sx * radius * 0.66f, radius * 1.38f, radius * 0.10f), vermilion, 8);
                    AddCylinder(root, radius * 0.05f, radius * 0.08f, radius * 0.68f, new Vector3(sx * radius * 0.78f, radius * 1.62f, -radius * 0.22f), ivory, 6);
                }

                AddBox(root, new Vector3(radius * 0.58f, radius * 0.58f, 0.05f), new Vector3(0f, radius * 0.98f, radius * 0.40f), ink);
                AddBox(root, new Vector3(radius * 0.46f, radius * 0.46f, 0.055f), new Vector3(0f, radius * 0.98f, radius * 0.42f), cyan, emission: true);
                AddBox(root, new Vector3(radius * 0.14f, radius * 0.66f, 0.06f), new Vector3(0f, radius * 0.98f, radius * 0.45f), ink);
                AddBox(root, new Vector3(radius * 0.56f, radius * 0.14f, 0.06f), new Vector3(0f, radius * 0.98f, radius * 0.45f), ink);
                AddCylinder(root, 0.04f, radius * 0.26f, radius * 0.46f, new Vector3(0f, radius * 2.54f, 0f), cyan, 6, emission: true);
                AddBox(root, new Vector3(radius * 0.32f, 0.10f, radius * 0.24f), new Vector3(0f, radius * 0.72f, -radius * 0.56f), vermilion);
                spin = new Node3D { Position = new Vector3(0f, radius * 1.62f, 0f) };
                root.AddChild(spin);
                for (var i = 0; i < 5; i++)
                {
                    var angle = i * MathF.Tau / 5f;
                    AddBox(spin, new Vector3(radius * 0.26f, 0.045f, 0.055f), new Vector3(MathF.Cos(angle) * radius * 0.54f, 0f, MathF.Sin(angle) * radius * 0.54f), cyan, new Vector3(0f, -angle * 180f / MathF.PI, 0f), emission: true);
                    AddSphere(spin, radius * 0.055f, new Vector3(MathF.Cos(angle) * radius * 0.72f, 0f, MathF.Sin(angle) * radius * 0.72f), ivory);
                }
                break;

            default:
                AddCylinder(root, radius * 0.74f, radius * 0.9f, radius, new Vector3(0f, radius * 0.5f, 0f), ivory, 8);
                AddBox(root, new Vector3(radius * 0.5f, radius * 0.7f, radius * 0.5f), new Vector3(0f, radius * 1.2f, 0f), cyan, emission: true);
                break;
        }

        MeshInstance3D? frameRing = null;
        StandardMaterial3D? frameMaterial = null;
        if (building.Definition.FrameRadius > 0f)
        {
            (frameRing, frameMaterial) = AddAuraDisc(
                root,
                building.Definition.FrameRadius,
                new Color("8fe6ff"),
                0.04f,
                0.13f,
                AuraPattern.Blueprint);
            frameRing.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        return new BuildingView(
            root,
            spin,
            building.Definition.Role,
            (building.Id % 7) * 0.4f,
            building.OwnerId,
            null,
            null,
            null,
            null,
            frameRing,
            frameMaterial);
    }

    private void AnimateBuildings(MatchSimulation match, double delta)
    {
        foreach (var batch in _buildingBatches.Values)
        {
            foreach (var state in batch.Active)
            {
                state.SpinAngle = Mathf.PosMod(state.SpinAngle + (float)delta * 0.9f, MathF.Tau);
                state.SpinInnerAngle = Mathf.PosMod(state.SpinInnerAngle - (float)delta * 1.55f, MathF.Tau);
            }
        }

        foreach (var view in _buildingViews.Values)
        {
            view.Spin?.RotateY((float)delta * 0.9f);
            view.SpinInner?.RotateY((float)delta * -1.55f);
            if (view.Glow is not null && view.GlowBaseScale is { } glowBaseScale)
            {
                view.Glow.Scale = glowBaseScale * (1f + MathF.Sin(_time * 2.4f + view.Phase * 1.7f) * 0.08f);
            }

            if (view.PulseMaterials is not null && (_animationFrame & 1) == 0)
            {
                foreach (var pulse in view.PulseMaterials)
                {
                    pulse.Material.EmissionEnergyMultiplier = pulse.BaseEnergy * (0.78f + 0.42f * (0.5f + 0.5f * MathF.Sin(_time * 2.3f + view.Phase * 1.7f)));
                }
            }

            if (view.ProcessionRing is not null && view.ProcessionMaterial is not null)
            {
                var portalPulse = 1f + MathF.Sin(_time * 1.9f + view.Phase) * 0.04f;
                view.ProcessionRing.Scale = new Vector3(portalPulse, 1f, portalPulse);
                view.ProcessionMaterial.AlbedoColor = new Color(1f, 0.86f, 0.48f, 0.10f + MathF.Sin(_time * 2.2f + view.Phase) * 0.035f);
            }

            if (view.FrameRing is not null && view.FrameMaterial is not null)
            {
                var framePulse = 1f + MathF.Sin(_time * 1.4f + view.Phase) * 0.025f;
                view.FrameRing.Scale = new Vector3(framePulse, 1f, framePulse);
                view.FrameMaterial.AlbedoColor = new Color(0.55f, 0.9f, 1f, 0.09f + MathF.Sin(_time * 1.8f + view.Phase) * 0.025f);
            }

            if (view.CanopyRing is not null && view.CanopyMaterial is not null && view.OwnerId >= 0)
            {
                var player = match.Players.FirstOrDefault(candidate => candidate.Id == view.OwnerId);
                var biome = player?.PendingSuccessionBiomeId ?? player?.SuccessionBiomeId;
                var color = biome switch
                {
                    "bloom" => new Color("a7e86f"),
                    "mire" => new Color("63d6c4"),
                    "ember" => new Color("ff9550"),
                    _ => new Color("6fbf8b")
                };
                var pulse = 1.02f + MathF.Sin(_time * 1.7f + view.Phase) * 0.035f;
                view.CanopyRing.Scale = new Vector3(pulse, 1f, pulse);
                view.CanopyRing.RotateY(0.0022f);
                var alpha = biome is null ? 0.13f : 0.20f;
                view.CanopyMaterial.AlbedoColor = new Color(color.R, color.G, color.B, alpha);
                view.CanopyMaterial.Emission = color;
            }
        }
    }

    private void SyncUnits(MatchSimulation match, MatchObservation observation, float cellSize)
    {
        _visibleEnemyScratch.Clear();
        foreach (var entity in observation.VisibleEnemies)
        {
            if (!entity.IsBuilding)
            {
                _visibleEnemyScratch.Add(entity.EntityId);
            }
        }

        _aliveIdScratch.Clear();
        foreach (var unit in match.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            _aliveIdScratch.Add(unit.Id);
            if (HideEnemy(match, unit.OwnerId, unit.Id, unit.Body.Position, unit, useVisibleScratch: true))
            {
                RemoveView(_unitViews, unit.Id);
                continue;
            }

            if (_unitViews.TryGetValue(unit.Id, out var existing) && existing.TypeId != unit.TypeId)
            {
                RemoveView(_unitViews, unit.Id);
            }

            if (!_unitViews.ContainsKey(unit.Id))
            {
                var view = CreateUnit(unit, cellSize);
                if (view.Root is not null)
                {
                    _root!.AddChild(view.Root);
                }

                _unitViews.Add(unit.Id, view);
            }
        }

        foreach (var pair in _unitViews)
        {
            if (!_aliveIdScratch.Contains(pair.Key))
            {
                var race = pair.Value.Unit.Definition.RaceId;
                var color = RaceFxColor(race).Lerp(ColorForPlayer(pair.Value.Unit.OwnerId), 0.35f);
                SpawnDeathBurst(UnitVisualPosition(pair.Value), color, pair.Value.Kind == VisualKind.Air ? 1.15f : 1f);
                _nextMuzzleFx.Remove(pair.Key);
            }
        }
        RemoveDeadViews(_unitViews);
    }

    private static Color RaceFxColor(string raceId) => raceId switch
    {
        "earthans" => new Color("ffcf7a"),
        "choir" => new Color("9ff07a"),
        "rorgh" => new Color("ffe9a8"),
        "unwritten" => new Color("8ff2ff"),
        _ => new Color("ffe0a0")
    };

    private UnitView CreateUnit(MatchUnit unit, float cellSize)
    {
        var root = new Node3D();
        var owner = ColorForPlayer(unit.OwnerId);
        if (unit.IsEcho)
        {
            owner = owner.Lightened(0.38f);
        }

        var accent = RaceAccent(unit.Definition.RaceId);
        var dark = owner.Darkened(0.35f);
        var pale = owner.Lightened(0.48f);
        Node3D? left = null;
        Node3D? right = null;
        var kind = unit.Definition.MovementClass switch
        {
            MovementClass.Air => VisualKind.Air,
            MovementClass.Hover => VisualKind.Hover,
            MovementClass.Aquatic => VisualKind.Aquatic,
            _ => VisualKind.Walker
        };
        var visualScale = UnitVisualScale(unit.Definition);
        UnitModelBounds? modelBounds = TryGetUnitModelBounds(unit.TypeId, out var unitBounds) ? unitBounds : null;
        var batchedView = TryCreateBatchedUnitView(unit, owner, visualScale, kind, modelBounds);
        if (batchedView is not null)
        {
            return batchedView;
        }

        var shadow = AttachContactShadow(root, unit.Definition, kind, visualScale, modelBounds);
        var importedUnit = TryInstantiateImportedOwnedModel(unit.TypeId, building: false, owner);
        if (importedUnit is not null)
        {
            importedUnit.Scale = Vector3.One * visualScale;
            root.AddChild(importedUnit);
            var animator = importedUnit.FindChild("AnimationPlayer", recursive: true, owned: false) as AnimationPlayer;
            left = importedUnit.FindChild("LegL", recursive: true, owned: false) as Node3D;
            right = importedUnit.FindChild("LegR", recursive: true, owned: false) as Node3D;
            var spin = importedUnit.FindChild("Spin", recursive: true, owned: false) as Node3D;
            var spinInner = importedUnit.FindChild("SpinInner", recursive: true, owned: false) as Node3D;
            var glow = importedUnit.FindChild("Glow", recursive: true, owned: false) as Node3D;
            var muzzle = importedUnit.FindChild("Muzzle", recursive: true, owned: false) as Node3D;
            var wingLeft = importedUnit.FindChild("WingL", recursive: true, owned: false) as Node3D;
            var wingRight = importedUnit.FindChild("WingR", recursive: true, owned: false) as Node3D;
            return new UnitView(
                root,
                unit,
                left,
                right,
                kind,
                (unit.Id % 11) * 0.57f,
                unit.Definition.IsWorker,
                unit.Definition.Mass,
                unit.TypeId,
                spin,
                spinInner,
                glow,
                glow?.Scale,
                muzzle,
                muzzle?.Position,
                wingLeft,
                wingRight,
                PulseOrNull(importedUnit),
                Shadow: shadow,
                Animator: animator);
        }

        switch (unit.TypeId)
        {
            case "earthans.artisan":
                BuildHumanoid(root, out left, out right, owner, dark, accent, pale, bulk: 0.82f, height: 1.0f, hat: true, pack: true);
                break;
            case "earthans.banner_guard":
                BuildHumanoid(root, out left, out right, owner, dark, accent, pale, bulk: 1.15f, height: 1.12f, armor: true);
                AddBox(root, new Vector3(0.40f, 0.50f, 0.07f), new Vector3(-0.29f, 0.68f, 0.10f), owner.Darkened(0.12f), new Vector3(0f, 0f, 8f));
                AddBox(root, new Vector3(0.30f, 0.20f, 0.03f), new Vector3(-0.29f, 0.69f, 0.15f), accent);
                AddCylinder(root, 0.025f, 0.03f, 1.35f, new Vector3(0.31f, 0.85f, -0.10f), pale, 6);
                AddBox(root, new Vector3(0.34f, 0.22f, 0.035f), new Vector3(0.48f, 1.35f, -0.10f), accent);
                break;
            case "earthans.repeater_crossbow":
                BuildRepeaterCrossbow(root, out left, out right, owner, dark, accent, pale);
                break;
            case "earthans.firecart":
                BuildFirecart(root, out left, out right, owner, dark, accent, pale);
                break;
            case "earthans.dragon_cannon":
                BuildDragonCannon(root, out left, out right, owner, dark, accent, pale);
                break;
            case "earthans.sky_lantern":
                BuildSkyLantern(root, owner, dark, accent, pale);
                break;
            case "earthans.jade_ox":
                BuildJadeOx(root, out left, out right, owner, dark, accent, pale);
                break;
            case "earthans.sky_kite":
                BuildSkyKite(root, owner, dark, accent, pale);
                break;
            case "earthans.augur":
                BuildAugur(root, out left, out right, owner, dark, accent, pale);
                break;
            case "earthans.dragon_junk":
                BuildDragonJunk(root, owner, dark, accent, pale);
                break;
            case "choir.forager":
                BuildQuadruped(root, out left, out right, owner, dark, accent, size: 0.72f, spiky: false);
                break;
            case "choir.wolfpack":
                BuildQuadruped(root, out left, out right, owner, dark, accent, size: 1.0f, spiky: true);
                break;
            case "choir.quillback":
                BuildQuillback(root, out left, out right, owner, dark, accent, pale);
                break;
            case "choir.scythe_mantis":
                BuildScytheMantis(root, out left, out right, owner, dark, accent, pale);
                break;
            case "choir.tide_serpent":
                BuildTideSerpent(root, owner, dark, accent, pale);
                break;
            case "choir.skyherd":
                BuildSkyherd(root, owner, dark, accent, pale);
                break;
            case "choir.spitter":
                BuildSpitter(root, out left, out right, owner, dark, accent, pale);
                break;
            case "choir.blastcap_beetle":
                BuildBlastcapBeetle(root, out left, out right, owner, dark, accent, pale);
                break;
            case "choir.rootweaver":
                BuildRootweaver(root, out left, out right, owner, dark, accent, pale);
                break;
            case "choir.storm_owl":
                BuildStormOwl(root, owner, dark, accent, pale);
                break;
            case "choir.chorister":
                BuildChorister(root, out left, out right, owner, dark, accent, pale);
                break;
            case "choir.hornet_cloud":
                BuildHornetCloud(root, owner, dark, accent, pale);
                break;
            case "choir.mammoth":
                BuildMammoth(root, out left, out right, owner, dark, accent, pale);
                break;
            case "rorgh.pilgrim":
                BuildRobed(root, owner, dark, accent, pale);
                break;
            case "rorgh.willbearer":
                BuildHumanoid(root, out left, out right, owner, dark, accent, pale, bulk: 1.28f, height: 1.30f, armor: true);
                AddSphere(root, 0.16f, new Vector3(-0.31f, 0.94f, 0f), accent);
                AddSphere(root, 0.16f, new Vector3(0.31f, 0.94f, 0f), accent);
                AddBox(root, new Vector3(0.44f, 0.64f, 0.07f), new Vector3(-0.33f, 0.68f, 0.08f), pale);
                AddCylinder(root, 0.035f, 0.05f, 0.72f, new Vector3(0.36f, 0.76f, 0.06f), accent, 5, emission: true).RotationDegrees = new Vector3(0f, 0f, -24f);
                AddSphere(root, 0.09f, new Vector3(0f, 1.32f, 0f), accent, emission: true);
                break;
            case "rorgh.chanter":
                BuildChanter(root, owner, dark, accent, pale);
                break;
            case "rorgh.weaver":
                BuildWeaver(root, out left, out right, owner, dark, accent, pale);
                break;
            case "rorgh.visitor":
                BuildVisitor(root, owner, dark, accent, pale);
                break;
            case "rorgh.shepherd":
                BuildShepherd(root, owner, dark, accent, pale);
                break;
            case "rorgh.cantor":
                BuildCantor(root, out left, out right, owner, dark, accent, pale);
                break;
            case "rorgh.censer":
                BuildCenser(root, out left, out right, owner, dark, accent, pale);
                break;
            case "rorgh.herald":
                BuildHerald(root, owner, dark, accent, pale);
                break;
            case "rorgh.seraph":
                BuildSeraph(root, owner, dark, accent, pale);
                break;
            case "unwritten.draughtsman":
                BuildSlimHumanoid(root, out left, out right, owner, dark, accent, pale, pair: false);
                AddBox(root, new Vector3(0.28f, 0.025f, 0.22f), new Vector3(0.23f, 0.72f, 0.08f), pale, new Vector3(20f, 20f, 12f));
                AddCylinder(root, 0.018f, 0.028f, 0.38f, new Vector3(0.23f, 0.94f, 0.03f), accent, 5, emission: true);
                break;
            case "unwritten.skirmisher":
                BuildSlimHumanoid(root, out left, out right, owner, dark, accent, pale, pair: true);
                break;
            case "unwritten.eraser":
                BuildEraser(root, out left, out right, owner, dark, accent, pale);
                break;
            case "unwritten.marginal":
                BuildMarginal(root, owner, dark, accent, pale);
                break;
            case "unwritten.revisionist":
                BuildRevisionist(root, out left, out right, owner, dark, accent, pale);
                break;
            case "unwritten.skyfold":
                BuildSkyfold(root, owner, dark, accent, pale);
                break;
            case "unwritten.surveyor":
                BuildSurveyor(root, owner, dark, accent, pale);
                break;
            case "unwritten.redactor":
                BuildRedactor(root, out left, out right, owner, dark, accent, pale);
                break;
            case "unwritten.draft_golem":
                BuildDraftGolem(root, out left, out right, owner, dark, accent, pale);
                break;
            case "unwritten.palewing":
                BuildPalewing(root, owner, dark, accent, pale);
                break;
            default:
                BuildProxy(root, unit, owner, dark, accent, pale);
                break;
        }

        return new UnitView(
            root,
            unit,
            left,
            right,
            kind,
            (unit.Id % 11) * 0.57f,
            unit.Definition.IsWorker,
            unit.Definition.Mass,
            unit.TypeId,
            Shadow: shadow);
    }

    private MeshInstance3D? AttachContactShadow(
        Node3D root,
        UnitDefinition definition,
        VisualKind kind,
        float visualScale,
        UnitModelBounds? bounds)
    {
        if (_contactShadowMesh is null || _contactShadowMaterial is null)
        {
            return null;
        }

        var size = bounds is { FootprintRadius: > 0.01f } modelBounds
            ? MathF.Max(0.42f, modelBounds.FootprintRadius * 2f * visualScale * 1.18f)
            : MathF.Max(0.42f, definition.Radius * 1.9f);
        if (kind == VisualKind.Air)
        {
            size *= 1.12f;
        }

        var shadow = new MeshInstance3D
        {
            Mesh = _contactShadowMesh,
            MaterialOverride = _contactShadowMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3(0f, 0.025f, 0f),
            RotationDegrees = new Vector3(-90f, 0f, 0f),
            Scale = new Vector3(size, size, 1f)
        };
        root.AddChild(shadow);
        return shadow;
    }

    private void BuildHumanoid(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale,
        float bulk,
        float height,
        bool hat = false,
        bool pack = false,
        bool armor = false)
    {
        leftLeg = AddLimb(root, new Vector3(-0.13f * bulk, 0.38f * height, 0f), 0.36f * height, dark);
        rightLeg = AddLimb(root, new Vector3(0.13f * bulk, 0.38f * height, 0f), 0.36f * height, dark);
        AddBox(
            root,
            new Vector3(0.42f * bulk, 0.46f * height, 0.28f * bulk),
            new Vector3(0f, 0.66f * height, 0f),
            armor ? owner : owner.Darkened(0.08f));
        AddBox(root, new Vector3(0.34f * bulk, 0.10f * height, 0.31f * bulk), new Vector3(0f, 0.88f * height, 0f), accent);
        AddSphere(root, 0.115f * bulk, new Vector3(0f, 1.01f * height, 0f), pale);
        if (hat)
        {
            AddCylinder(root, 0.0f, 0.22f, 0.17f, new Vector3(0f, 1.14f * height, 0f), accent, 8);
        }

        if (armor)
        {
            AddSphere(root, 0.125f * bulk, new Vector3(-0.26f * bulk, 0.84f * height, 0f), pale);
            AddSphere(root, 0.125f * bulk, new Vector3(0.26f * bulk, 0.84f * height, 0f), pale);
            AddBox(root, new Vector3(0.30f * bulk, 0.07f * height, 0.05f), new Vector3(0f, 0.76f * height, 0.17f * bulk), accent, emission: true);
        }

        if (pack)
        {
            AddBox(root, new Vector3(0.26f, 0.26f, 0.18f), new Vector3(0f, 0.72f * height, -0.20f * bulk), accent.Darkened(0.15f));
            AddCylinder(root, 0.02f, 0.025f, 0.38f, new Vector3(0.26f * bulk, 0.68f * height, 0.04f), pale, 5);
        }
    }

    private void BuildSlimHumanoid(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale,
        bool pair)
    {
        leftLeg = AddLimb(root, new Vector3(-0.10f, 0.36f, 0f), 0.34f, dark);
        rightLeg = AddLimb(root, new Vector3(0.10f, 0.36f, 0f), 0.34f, dark);
        AddBox(root, new Vector3(0.30f, 0.44f, 0.22f), new Vector3(0f, 0.64f, 0f), owner);
        AddBox(root, new Vector3(0.32f, 0.06f, 0.23f), new Vector3(0f, 0.84f, 0f), accent);
        AddSphere(root, 0.095f, new Vector3(0f, 0.96f, 0f), pale);
        AddCylinder(root, 0.018f, 0.025f, 0.46f, new Vector3(0.22f, 0.66f, 0.02f), accent, 5, emission: true);

        if (pair)
        {
            var echo = new Node3D { Position = new Vector3(-0.25f, 0.05f, -0.14f) };
            root.AddChild(echo);
            AddBox(echo, new Vector3(0.24f, 0.34f, 0.18f), new Vector3(0f, 0.48f, 0f), pale.Darkened(0.12f));
            AddSphere(echo, 0.075f, new Vector3(0f, 0.75f, 0f), accent);
            AddCylinder(echo, 0.0f, 0.045f, 0.28f, new Vector3(0.17f, 0.58f, 0f), accent, 5, emission: true).RotationDegrees = new Vector3(0f, 0f, -18f);
        }
    }

    private void BuildQuadruped(
        Node3D root,
        out Node3D frontLeft,
        out Node3D frontRight,
        Color owner,
        Color dark,
        Color accent,
        float size,
        bool spiky)
    {
        frontLeft = AddLimb(root, new Vector3(-0.16f * size, 0.28f * size, 0.22f * size), 0.26f * size, dark);
        frontRight = AddLimb(root, new Vector3(0.16f * size, 0.28f * size, 0.22f * size), 0.26f * size, dark);
        var backLeft = AddLimb(root, new Vector3(-0.16f * size, 0.28f * size, -0.22f * size), 0.26f * size, dark);
        var backRight = AddLimb(root, new Vector3(0.16f * size, 0.28f * size, -0.22f * size), 0.26f * size, dark);
        backLeft.Visible = true;
        backRight.Visible = true;
        AddBox(root, new Vector3(0.42f * size, 0.30f * size, 0.62f * size), new Vector3(0f, 0.40f * size, 0f), owner.Darkened(0.12f));
        AddBox(root, new Vector3(0.34f * size, 0.28f * size, 0.30f * size), new Vector3(0f, 0.44f * size, 0.42f * size), owner);
        AddBox(root, new Vector3(0.18f * size, 0.15f * size, 0.18f * size), new Vector3(0f, 0.39f * size, 0.63f * size), dark);
        AddCylinder(root, 0.0f, 0.09f * size, 0.28f * size, new Vector3(-0.14f * size, 0.57f * size, 0.39f * size), accent, 4).RotationDegrees = new Vector3(-18f, 0f, -18f);
        AddCylinder(root, 0.0f, 0.09f * size, 0.28f * size, new Vector3(0.14f * size, 0.57f * size, 0.39f * size), accent, 4).RotationDegrees = new Vector3(-18f, 0f, 18f);
        AddCylinder(root, 0.0f, 0.06f * size, 0.46f * size, new Vector3(0f, 0.43f * size, -0.52f * size), dark, 5, emission: false).RotationDegrees = new Vector3(76f, 0f, 0f);

        if (spiky)
        {
            for (var i = 0; i < 4; i++)
            {
                AddCylinder(
                    root,
                    0.0f,
                    0.07f * size,
                    0.28f * size,
                    new Vector3(0f, 0.64f * size, (-0.22f + i * 0.16f) * size),
                    accent,
                    4,
                    emission: i == 0);
            }
        }
    }

    private void BuildRobed(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        AddCylinder(root, 0.14f, 0.30f, 0.66f, new Vector3(0f, 0.43f, 0f), owner.Darkened(0.15f), 8);
        AddCylinder(root, 0.21f, 0.24f, 0.12f, new Vector3(0f, 0.80f, 0f), accent, 8);
        AddSphere(root, 0.105f, new Vector3(0f, 0.95f, 0f), pale);
        AddCylinder(root, 0.025f, 0.03f, 0.9f, new Vector3(0f, 0.55f, 0f), dark, 5).Visible = false;
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f + MathF.PI * 0.25f;
            AddSphere(
                root,
                0.055f,
                new Vector3(MathF.Cos(angle) * 0.19f, 1.12f + (i % 2) * 0.03f, MathF.Sin(angle) * 0.19f),
                accent,
                emission: true);
        }

        AddBox(root, new Vector3(0.28f, 0.18f, 0.05f), new Vector3(0f, 0.64f, 0.23f), pale);
        AddBox(root, new Vector3(0.07f, 0.38f, 0.06f), new Vector3(0f, 0.62f, 0.27f), accent, emission: true);
    }

    private void BuildRepeaterCrossbow(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.94f, height: 1.02f, pack: true);
        AddCylinder(root, 0.024f, 0.03f, 0.42f, new Vector3(0f, 0.92f, 0.16f), dark, 5, new Vector3(90f, 0f, 0f));
        AddBox(root, new Vector3(0.40f, 0.06f, 0.05f), new Vector3(0.10f, 0.94f, 0.31f), accent);
        AddBox(root, new Vector3(0.06f, 0.34f, 0.05f), new Vector3(0.10f, 1.06f, 0.31f), accent, new Vector3(0f, 0f, 16f));
        AddBox(root, new Vector3(0.06f, 0.34f, 0.05f), new Vector3(0.10f, 0.82f, 0.31f), accent, new Vector3(0f, 0f, -16f));
        AddCylinder(root, 0.012f, 0.012f, 0.36f, new Vector3(0.10f, 0.94f, 0.34f), pale, 4, new Vector3(0f, 0f, 90f));
        AddSphere(root, 0.045f, new Vector3(0f, 0.62f, -0.30f), accent, emission: true);
    }

    private void BuildFirecart(
        Node3D root,
        out Node3D leftWheel,
        out Node3D rightWheel,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        leftWheel = new Node3D { Position = new Vector3(-0.34f, 0.25f, -0.08f) };
        rightWheel = new Node3D { Position = new Vector3(0.34f, 0.25f, -0.08f) };
        root.AddChild(leftWheel);
        root.AddChild(rightWheel);
        foreach (var wheel in new[] { leftWheel, rightWheel })
        {
            AddCylinder(wheel, 0.24f, 0.24f, 0.12f, Vector3.Zero, dark, 10, new Vector3(0f, 0f, 90f));
            AddCylinder(wheel, 0.10f, 0.10f, 0.13f, Vector3.Zero, accent, 8, new Vector3(0f, 0f, 90f));
        }

        AddBox(root, new Vector3(0.56f, 0.24f, 0.76f), new Vector3(0f, 0.43f, 0f), owner.Darkened(0.12f));
        AddBox(root, new Vector3(0.62f, 0.08f, 0.82f), new Vector3(0f, 0.58f, 0f), dark);
        AddBox(root, new Vector3(0.42f, 0.20f, 0.24f), new Vector3(0f, 0.68f, -0.24f), accent.Darkened(0.2f));
        AddCylinder(root, 0.20f, 0.15f, 0.12f, new Vector3(0f, 0.68f, 0.18f), dark, 9);
        AddSphere(root, 0.11f, new Vector3(-0.07f, 0.82f, 0.18f), new Color("ff9f43"), emission: true);
        AddSphere(root, 0.09f, new Vector3(0.08f, 0.80f, 0.20f), new Color("ffd166"), emission: true);
        AddSphere(root, 0.07f, new Vector3(0f, 0.92f, 0.14f), new Color("ff6b3d"), emission: true);
        AddCylinder(root, 0.06f, 0.08f, 0.50f, new Vector3(0f, 0.46f, 0.56f), accent, 6, new Vector3(76f, 0f, 0f));
        AddCylinder(root, 0.02f, 0.025f, 0.52f, new Vector3(0.22f, 0.82f, -0.12f), pale, 5);
        AddBox(root, new Vector3(0.18f, 0.24f, 0.025f), new Vector3(0.30f, 1.04f, -0.12f), owner, new Vector3(0f, 0f, -8f));
        AddCylinder(root, 0.13f, 0.14f, 0.22f, new Vector3(0f, 0.52f, -0.42f), new Color("7d6b55"), 8, new Vector3(90f, 0f, 0f));
    }

    private void BuildDragonCannon(
        Node3D root,
        out Node3D leftWheel,
        out Node3D rightWheel,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        leftWheel = new Node3D { Position = new Vector3(-0.42f, 0.30f, 0f) };
        rightWheel = new Node3D { Position = new Vector3(0.42f, 0.30f, 0f) };
        root.AddChild(leftWheel);
        root.AddChild(rightWheel);
        foreach (var wheel in new[] { leftWheel, rightWheel })
        {
            AddCylinder(wheel, 0.30f, 0.30f, 0.14f, Vector3.Zero, dark, 12, new Vector3(0f, 0f, 90f));
            AddCylinder(wheel, 0.13f, 0.13f, 0.15f, Vector3.Zero, accent, 8, new Vector3(0f, 0f, 90f));
        }

        AddBox(root, new Vector3(0.66f, 0.22f, 0.86f), new Vector3(0f, 0.48f, -0.06f), owner.Darkened(0.14f));
        AddBox(root, new Vector3(0.50f, 0.18f, 0.34f), new Vector3(0f, 0.66f, -0.28f), accent.Darkened(0.22f));
        // Dragon-prow barrel with horned muzzle and glowing throat.
        AddCylinder(root, 0.13f, 0.20f, 1.12f, new Vector3(0f, 0.72f, 0.34f), dark, 9, new Vector3(80f, 0f, 0f));
        AddCylinder(root, 0.06f, 0.10f, 0.42f, new Vector3(0f, 0.82f, 0.94f), accent, 8, new Vector3(80f, 0f, 0f));
        AddSphere(root, 0.12f, new Vector3(0f, 0.85f, 1.08f), accent, emission: true);
        AddSphere(root, 0.075f, new Vector3(-0.10f, 0.74f, 0.58f), pale.Darkened(0.1f));
        AddSphere(root, 0.075f, new Vector3(0.10f, 0.74f, 0.58f), pale.Darkened(0.1f));
        AddCylinder(root, 0.0f, 0.055f, 0.34f, new Vector3(-0.13f, 0.95f, 0.84f), accent, 4, new Vector3(-30f, 0f, -26f));
        AddCylinder(root, 0.0f, 0.055f, 0.34f, new Vector3(0.13f, 0.95f, 0.84f), accent, 4, new Vector3(-30f, 0f, 26f));
        AddCylinder(root, 0.022f, 0.028f, 0.95f, new Vector3(-0.34f, 0.78f, -0.26f), pale, 5);
        AddBox(root, new Vector3(0.22f, 0.26f, 0.025f), new Vector3(-0.45f, 1.14f, -0.26f), accent, new Vector3(0f, 0f, 6f));
        AddBox(root, new Vector3(0.50f, 0.10f, 0.16f), new Vector3(0f, 0.52f, 0.58f), accent);
    }

    private void BuildSkyLantern(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var paper = new Color("ffe29a");
        AddCylinder(root, 0.18f, 0.24f, 0.34f, new Vector3(0f, 0.46f, 0f), owner.Darkened(0.08f), 9);
        AddSphere(root, 0.30f, new Vector3(0f, 0.68f, 0f), paper, new Vector3(0.84f, 1.0f, 0.84f), emission: true);
        AddCylinder(root, 0.13f, 0.20f, 0.06f, new Vector3(0f, 0.35f, 0f), dark, 9);
        AddBox(root, new Vector3(0.62f, 0.05f, 0.42f), new Vector3(0f, 0.95f, 0f), accent);
        AddBox(root, new Vector3(0.42f, 0.05f, 0.30f), new Vector3(0f, 1.00f, 0f), dark);
        AddCylinder(root, 0.015f, 0.022f, 0.24f, new Vector3(0f, 0.20f, 0f), accent, 5);
        AddSphere(root, 0.055f, new Vector3(0f, 0.10f, 0f), accent, emission: true);
        AddBox(root, new Vector3(0.64f, 0.035f, 0.12f), new Vector3(0f, 0.50f, -0.20f), accent.Lightened(0.15f), new Vector3(16f, 0f, 0f));
        AddBox(root, new Vector3(0.08f, 0.28f, 0.035f), new Vector3(-0.27f, 0.42f, 0.08f), owner);
        AddBox(root, new Vector3(0.08f, 0.28f, 0.035f), new Vector3(0.27f, 0.42f, 0.08f), owner);
        for (var i = 0; i < 3; i++)
        {
            AddCylinder(
                root,
                0.008f,
                0.012f,
                0.22f,
                new Vector3((-0.12f + i * 0.12f), 0.34f, -0.24f),
                accent,
                4,
                new Vector3(12f, 0f, (i - 1) * 9f));
            AddSphere(root, 0.028f, new Vector3((-0.12f + i * 0.12f), 0.22f, -0.26f), accent, emission: true);
        }
    }

    private void BuildJadeOx(
        Node3D root,
        out Node3D frontLeft,
        out Node3D frontRight,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var jade = new Color("5ca184");
        var jadePale = new Color("b9dfcb");
        frontLeft = AddLimb(root, new Vector3(-0.24f, 0.42f, 0.30f), 0.36f, dark);
        frontRight = AddLimb(root, new Vector3(0.24f, 0.42f, 0.30f), 0.36f, dark);
        var backLeft = AddLimb(root, new Vector3(-0.24f, 0.42f, -0.30f), 0.36f, dark);
        var backRight = AddLimb(root, new Vector3(0.24f, 0.42f, -0.30f), 0.36f, dark);
        AddBox(backLeft, new Vector3(0.11f, 0.07f, 0.16f), new Vector3(0f, -0.38f, 0.03f), accent);
        AddBox(backRight, new Vector3(0.11f, 0.07f, 0.16f), new Vector3(0f, -0.38f, 0.03f), accent);
        AddBox(root, new Vector3(0.64f, 0.42f, 0.86f), new Vector3(0f, 0.68f, 0f), owner.Darkened(0.12f));
        AddBox(root, new Vector3(0.54f, 0.28f, 0.74f), new Vector3(0f, 0.94f, -0.02f), jade);
        AddBox(root, new Vector3(0.46f, 0.33f, 0.42f), new Vector3(0f, 0.78f, 0.58f), owner);
        AddBox(root, new Vector3(0.30f, 0.18f, 0.24f), new Vector3(0f, 0.76f, 0.82f), jadePale);
        AddCylinder(root, 0.0f, 0.08f, 0.36f, new Vector3(-0.22f, 1.0f, 0.66f), accent, 5, new Vector3(-52f, 0f, -34f));
        AddCylinder(root, 0.0f, 0.08f, 0.36f, new Vector3(0.22f, 1.0f, 0.66f), accent, 5, new Vector3(-52f, 0f, 34f));
        AddSphere(root, 0.045f, new Vector3(-0.15f, 0.86f, 0.88f), accent, emission: true);
        AddSphere(root, 0.045f, new Vector3(0.15f, 0.86f, 0.88f), accent, emission: true);
        for (var i = 0; i < 3; i++)
        {
            AddCylinder(root, 0.09f, 0.12f, 0.14f, new Vector3(0f, 1.14f, -0.28f + i * 0.24f), jadePale, 6);
        }

        AddSphere(root, 0.13f, new Vector3(0f, 1.28f, -0.06f), accent, emission: true);
        AddBox(root, new Vector3(0.44f, 0.06f, 0.12f), new Vector3(0f, 0.56f, 0.32f), accent);
        AddBox(root, new Vector3(0.50f, 0.07f, 0.10f), new Vector3(0f, 0.54f, -0.34f), accent);
    }

    private void BuildSkyKite(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var paper = new Color("e8dcc5");
        AddBox(root, new Vector3(0.66f, 0.06f, 0.66f), new Vector3(0f, 0.55f, 0f), owner, new Vector3(0f, 45f, 0f));
        AddBox(root, new Vector3(0.48f, 0.04f, 0.48f), new Vector3(0f, 0.60f, 0f), paper, new Vector3(0f, 45f, 0f));
        AddBox(root, new Vector3(0.92f, 0.035f, 0.08f), new Vector3(0f, 0.56f, 0f), accent);
        AddBox(root, new Vector3(0.08f, 0.035f, 0.92f), new Vector3(0f, 0.57f, 0f), accent);
        AddSphere(root, 0.12f, new Vector3(0f, 0.63f, 0f), accent, emission: true);
        AddBox(root, new Vector3(0.12f, 0.045f, 0.38f), new Vector3(-0.38f, 0.54f, -0.24f), owner.Lightened(0.18f), new Vector3(0f, 24f, 12f));
        AddBox(root, new Vector3(0.12f, 0.045f, 0.38f), new Vector3(0.38f, 0.54f, -0.24f), owner.Lightened(0.18f), new Vector3(0f, -24f, -12f));
        AddCylinder(root, 0.012f, 0.016f, 0.52f, new Vector3(0f, 0.50f, -0.52f), accent, 5, new Vector3(78f, 0f, 0f));
        for (var i = 0; i < 3; i++)
        {
            AddBox(
                root,
                new Vector3(0.18f, 0.03f, 0.06f),
                new Vector3(0f, 0.48f - i * 0.01f, -0.84f - i * 0.26f),
                i % 2 == 0 ? accent : owner,
                new Vector3(8f, 0f, 10f));
        }

        AddCylinder(root, 0.014f, 0.018f, 0.34f, new Vector3(0f, 0.72f, 0.04f), pale, 5);
        AddBox(root, new Vector3(0.20f, 0.16f, 0.025f), new Vector3(0f, 0.90f, 0.04f), accent, new Vector3(0f, 0f, 8f));
    }

    private void BuildAugur(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.86f, height: 1.02f);
        AddCylinder(root, 0.17f, 0.32f, 0.44f, new Vector3(0f, 0.34f, -0.02f), owner.Darkened(0.16f), 8);
        AddCylinder(root, 0.12f, 0.17f, 0.14f, new Vector3(0f, 0.58f, 0f), dark, 8);
        AddCylinder(root, 0.0f, 0.18f, 0.34f, new Vector3(0f, 1.22f, 0f), accent, 8);
        AddSphere(root, 0.075f, new Vector3(0f, 1.42f, 0f), accent, emission: true);
        AddBox(root, new Vector3(0.22f, 0.08f, 0.03f), new Vector3(0f, 1.02f, 0.13f), accent, emission: true);
        AddCylinder(root, 0.022f, 0.032f, 1.10f, new Vector3(0.31f, 0.68f, 0.02f), pale, 6);
        AddSphere(root, 0.12f, new Vector3(0.31f, 1.28f, 0.02f), accent, emission: true);
        AddCylinder(root, 0.085f, 0.085f, 0.025f, new Vector3(0.31f, 1.28f, 0.02f), pale, 16, new Vector3(32f, 0f, 0f));
        AddCylinder(root, 0.05f, 0.05f, 0.02f, new Vector3(0.31f, 1.28f, 0.02f), dark, 14, new Vector3(0f, 0f, 52f));
        AddSphere(root, 0.045f, new Vector3(-0.24f, 0.92f, 0.10f), pale, emission: true);
    }

    private void BuildDragonJunk(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var hull = owner.Darkened(0.20f);
        var deck = new Color("c8b68f");
        var sail = new Color("e7dbc3");
        AddBox(root, new Vector3(0.48f, 0.28f, 1.28f), new Vector3(0f, 0.46f, 0f), hull);
        AddBox(root, new Vector3(0.34f, 0.16f, 1.08f), new Vector3(0f, 0.64f, -0.02f), owner);
        AddBox(root, new Vector3(0.52f, 0.08f, 0.44f), new Vector3(0f, 0.62f, -0.58f), accent.Darkened(0.1f));
        AddCylinder(root, 0.13f, 0.20f, 0.46f, new Vector3(0f, 0.58f, 0.66f), accent, 7, new Vector3(90f, 0f, 0f));
        AddBox(root, new Vector3(0.30f, 0.24f, 0.34f), new Vector3(0f, 0.62f, 0.96f), owner);
        AddBox(root, new Vector3(0.22f, 0.14f, 0.20f), new Vector3(0f, 0.58f, 1.16f), accent);
        AddSphere(root, 0.05f, new Vector3(-0.11f, 0.66f, 1.04f), accent, emission: true);
        AddSphere(root, 0.05f, new Vector3(0.11f, 0.66f, 1.04f), accent, emission: true);
        AddCylinder(root, 0.0f, 0.05f, 0.34f, new Vector3(-0.12f, 0.82f, 0.92f), accent, 5, new Vector3(-38f, 0f, -28f));
        AddCylinder(root, 0.0f, 0.05f, 0.34f, new Vector3(0.12f, 0.82f, 0.92f), accent, 5, new Vector3(-38f, 0f, 28f));
        // Three masts with battened sails.
        for (var i = 0; i < 3; i++)
        {
            var z = -0.34f + i * 0.34f;
            var height = 0.88f - i * 0.10f;
            AddCylinder(root, 0.022f, 0.032f, 1.05f - i * 0.12f, new Vector3(0f, 0.78f, z), deck, 5);
            AddBox(root, new Vector3(0.88f - i * 0.10f, 0.46f - i * 0.05f, 0.035f), new Vector3(0f, 1.0f, z + 0.02f), sail);
            AddBox(root, new Vector3(0.92f - i * 0.10f, 0.045f, 0.05f), new Vector3(0f, 1.0f, z + 0.02f), accent);
            AddBox(root, new Vector3(0.10f, 0.24f, 0.02f), new Vector3(0f, 1.0f, z + 0.05f), owner);
        }

        AddSphere(root, 0.06f, new Vector3(0f, 0.66f, -0.72f), accent, emission: true);
        AddBox(root, new Vector3(0.08f, 0.36f, 0.28f), new Vector3(0f, 0.86f, -0.74f), accent, new Vector3(-18f, 0f, 0f));
        AddSphere(root, 0.09f, new Vector3(-0.22f, 0.58f, -0.24f), new Color("ffd166"), emission: true);
        AddSphere(root, 0.09f, new Vector3(0.22f, 0.58f, -0.24f), new Color("ffd166"), emission: true);
        AddSphere(root, 0.09f, new Vector3(-0.22f, 0.58f, 0.20f), new Color("ffd166"), emission: true);
        AddSphere(root, 0.09f, new Vector3(0.22f, 0.58f, 0.20f), new Color("ffd166"), emission: true);
        AddCylinder(root, 0.09f, 0.09f, 0.08f, new Vector3(-0.34f, 0.46f, 0.10f), dark, 8, new Vector3(0f, 0f, 90f));
        AddCylinder(root, 0.09f, 0.09f, 0.08f, new Vector3(0.34f, 0.46f, 0.10f), dark, 8, new Vector3(0f, 0f, 90f));
    }

    private void BuildQuillback(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        BuildQuadruped(root, out leftLeg, out rightLeg, owner, dark, accent, size: 1.26f, spiky: false);
        var shell = new Color("7b8f62");
        AddSphere(root, 0.46f, new Vector3(0f, 0.64f, -0.02f), shell, new Vector3(1.1f, 0.62f, 0.92f));
        AddBox(root, new Vector3(0.56f, 0.10f, 0.68f), new Vector3(0f, 0.70f, 0f), owner.Darkened(0.18f));
        for (var i = 0; i < 5; i++)
        {
            var z = -0.34f + i * 0.17f;
            AddCylinder(
                root,
                0.0f,
                0.075f,
                0.40f - i * 0.025f,
                new Vector3(0f, 0.86f, z),
                accent,
                5,
                new Vector3(-16f, 0f, 0f));
        }

        AddSphere(root, 0.10f, new Vector3(-0.20f, 0.70f, 0.58f), pale);
        AddSphere(root, 0.10f, new Vector3(0.20f, 0.70f, 0.58f), pale);
        AddCylinder(root, 0.0f, 0.07f, 0.26f, new Vector3(-0.24f, 0.86f, 0.30f), accent, 5);
        AddCylinder(root, 0.0f, 0.07f, 0.26f, new Vector3(0.24f, 0.86f, 0.30f), accent, 5);
        AddSphere(root, 0.045f, new Vector3(-0.10f, 0.56f, 0.76f), accent, emission: true);
        AddSphere(root, 0.045f, new Vector3(0.10f, 0.56f, 0.76f), accent, emission: true);
    }

    private void BuildScytheMantis(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var chitin = new Color("6d7d52");
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.72f, height: 1.16f);
        AddBox(root, new Vector3(0.24f, 0.56f, 0.24f), new Vector3(0f, 0.62f, -0.24f), chitin.Darkened(0.15f), new Vector3(24f, 0f, 0f));
        AddSphere(root, 0.15f, new Vector3(0f, 1.22f, 0.03f), chitin, new Vector3(0.82f, 0.9f, 1.15f));
        AddSphere(root, 0.055f, new Vector3(-0.085f, 1.28f, 0.15f), accent, emission: true);
        AddSphere(root, 0.055f, new Vector3(0.085f, 1.28f, 0.15f), accent, emission: true);
        AddCylinder(root, 0.0f, 0.025f, 0.34f, new Vector3(-0.10f, 1.44f, 0.08f), accent, 4, new Vector3(-14f, 0f, -20f));
        AddCylinder(root, 0.0f, 0.025f, 0.34f, new Vector3(0.10f, 1.44f, 0.08f), accent, 4, new Vector3(-14f, 0f, 20f));
        // Folded scythe forelimbs.
        AddCylinder(root, 0.035f, 0.045f, 0.50f, new Vector3(-0.30f, 0.88f, 0.16f), chitin, 6, new Vector3(24f, 0f, -42f));
        AddBox(root, new Vector3(0.06f, 0.44f, 0.12f), new Vector3(-0.46f, 0.66f, 0.34f), accent, new Vector3(30f, 0f, 18f));
        AddCylinder(root, 0.035f, 0.045f, 0.50f, new Vector3(0.30f, 0.88f, 0.16f), chitin, 6, new Vector3(24f, 0f, 42f));
        AddBox(root, new Vector3(0.06f, 0.44f, 0.12f), new Vector3(0.46f, 0.66f, 0.34f), accent, new Vector3(30f, 0f, -18f));
        AddSphere(root, 0.09f, new Vector3(0f, 0.62f, 0.14f), pale, emission: true);
    }

    private void BuildTideSerpent(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var scale = new Color("3f8f8a");
        AddSphere(root, 0.20f, new Vector3(0f, 0.34f, 0.42f), owner);
        AddSphere(root, 0.11f, new Vector3(0f, 0.38f, 0.68f), scale);
        AddSphere(root, 0.20f, new Vector3(0f, 0.34f, 0.12f), scale, new Vector3(0.92f, 0.88f, 1.2f));
        AddSphere(root, 0.18f, new Vector3(0f, 0.32f, -0.22f), owner.Darkened(0.10f), new Vector3(0.86f, 0.82f, 1.2f));
        AddSphere(root, 0.15f, new Vector3(0f, 0.30f, -0.52f), scale.Darkened(0.12f), new Vector3(0.78f, 0.76f, 1.2f));
        AddCylinder(root, 0.0f, 0.14f, 0.46f, new Vector3(0f, 0.28f, -0.86f), dark, 6, new Vector3(90f, 0f, 0f));
        AddBox(root, new Vector3(0.04f, 0.30f, 0.46f), new Vector3(0f, 0.58f, 0.02f), accent, new Vector3(-10f, 0f, 0f));
        AddBox(root, new Vector3(0.38f, 0.04f, 0.20f), new Vector3(-0.24f, 0.34f, 0.14f), accent.Lightened(0.18f), new Vector3(0f, 18f, 12f));
        AddBox(root, new Vector3(0.38f, 0.04f, 0.20f), new Vector3(0.24f, 0.34f, 0.14f), accent.Lightened(0.18f), new Vector3(0f, -18f, -12f));
        AddBox(root, new Vector3(0.36f, 0.035f, 0.18f), new Vector3(-0.20f, 0.32f, -0.36f), owner.Lightened(0.2f), new Vector3(0f, -16f, 16f));
        AddBox(root, new Vector3(0.36f, 0.035f, 0.18f), new Vector3(0.20f, 0.32f, -0.36f), owner.Lightened(0.2f), new Vector3(0f, 16f, -16f));
        AddSphere(root, 0.045f, new Vector3(-0.11f, 0.44f, 0.60f), pale, emission: true);
        AddSphere(root, 0.045f, new Vector3(0.11f, 0.44f, 0.60f), pale, emission: true);
        AddCylinder(root, 0.0f, 0.045f, 0.30f, new Vector3(-0.12f, 0.56f, 0.46f), accent, 4, new Vector3(-30f, 0f, -24f));
        AddCylinder(root, 0.0f, 0.045f, 0.30f, new Vector3(0.12f, 0.56f, 0.46f), accent, 4, new Vector3(-30f, 0f, 24f));
    }

    private void BuildSkyherd(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var hide = new Color("6a9b8a");
        AddCapsule(root, 0.24f, 1.10f, new Vector3(0f, 0.56f, 0f), owner.Darkened(0.08f), new Vector3(90f, 0f, 0f));
        AddSphere(root, 0.22f, new Vector3(0f, 0.60f, 0.46f), hide);
        AddSphere(root, 0.16f, new Vector3(0f, 0.58f, 0.64f), owner);
        AddBox(root, new Vector3(1.30f, 0.055f, 0.48f), new Vector3(0f, 0.62f, -0.02f), hide.Lightened(0.15f), new Vector3(0f, 0f, 10f));
        AddBox(root, new Vector3(1.10f, 0.045f, 0.36f), new Vector3(-0.86f, 0.46f, -0.10f), accent, new Vector3(0f, 14f, -20f));
        AddBox(root, new Vector3(1.10f, 0.045f, 0.36f), new Vector3(0.86f, 0.46f, -0.10f), accent, new Vector3(0f, -14f, 20f));
        AddCylinder(root, 0.0f, 0.11f, 0.52f, new Vector3(0f, 0.54f, -0.72f), dark, 6, new Vector3(82f, 0f, 0f));
        AddSphere(root, 0.065f, new Vector3(-0.10f, 0.65f, 0.72f), pale, emission: true);
        AddSphere(root, 0.065f, new Vector3(0.10f, 0.65f, 0.72f), pale, emission: true);
        AddSphere(root, 0.13f, new Vector3(0f, 0.36f, -0.08f), accent, emission: true);
        AddSphere(root, 0.10f, new Vector3(0f, 0.36f, 0.24f), accent, emission: true);
        AddCylinder(root, 0.018f, 0.024f, 0.34f, new Vector3(-0.11f, 0.74f, 0.72f), accent, 4, new Vector3(-18f, 0f, -26f));
        AddCylinder(root, 0.018f, 0.024f, 0.34f, new Vector3(0.11f, 0.74f, 0.72f), accent, 4, new Vector3(-18f, 0f, 26f));
    }

    private void BuildSpitter(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        BuildQuadruped(root, out leftLeg, out rightLeg, owner, dark, accent, size: 0.88f, spiky: false);
        var acid = new Color("b7f06a");
        AddSphere(root, 0.24f, new Vector3(0f, 0.62f, -0.10f), acid, new Vector3(0.9f, 0.96f, 0.86f), emission: false);
        AddSphere(root, 0.12f, new Vector3(0f, 0.80f, -0.16f), acid.Lightened(0.25f), emission: true);
        AddCylinder(root, 0.06f, 0.10f, 0.34f, new Vector3(0f, 0.48f, 0.62f), dark, 7, new Vector3(78f, 0f, 0f));
        AddSphere(root, 0.07f, new Vector3(0f, 0.46f, 0.82f), acid, emission: true);
        for (var i = 0; i < 3; i++)
        {
            AddCylinder(root, 0.0f, 0.045f, 0.18f, new Vector3(0f, 0.72f, (-0.26f + i * 0.16f)), accent, 4);
        }

        AddSphere(root, 0.04f, new Vector3(-0.10f, 0.52f, 0.56f), pale, emission: true);
        AddSphere(root, 0.04f, new Vector3(0.10f, 0.52f, 0.56f), pale, emission: true);
        AddCylinder(root, 0.0f, 0.06f, 0.38f, new Vector3(0f, 0.48f, -0.62f), dark, 5, new Vector3(74f, 0f, 0f));
    }

    private void BuildBlastcapBeetle(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        BuildQuadruped(root, out leftLeg, out rightLeg, owner, dark, accent, size: 0.82f, spiky: false);
        var cap = new Color("d94f45");
        var spot = new Color("ffb35c");
        AddSphere(root, 0.36f, new Vector3(0f, 0.64f, 0f), cap, new Vector3(1f, 0.68f, 0.92f));
        AddCylinder(root, 0.16f, 0.24f, 0.14f, new Vector3(0f, 0.48f, 0f), pale, 9);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f + 0.3f;
            AddSphere(
                root,
                0.065f,
                new Vector3(MathF.Cos(angle) * 0.22f, 0.78f, MathF.Sin(angle) * 0.20f),
                spot,
                emission: true);
        }

        AddSphere(root, 0.08f, new Vector3(0f, 0.83f, 0f), spot, emission: true);
        AddSphere(root, 0.04f, new Vector3(-0.08f, 0.44f, 0.42f), accent, emission: true);
        AddSphere(root, 0.04f, new Vector3(0.08f, 0.44f, 0.42f), accent, emission: true);
        AddCylinder(root, 0.0f, 0.05f, 0.22f, new Vector3(-0.12f, 0.64f, 0.14f), dark, 4, new Vector3(-22f, 0f, -24f));
        AddCylinder(root, 0.0f, 0.05f, 0.22f, new Vector3(0.12f, 0.64f, 0.14f), dark, 4, new Vector3(-22f, 0f, 24f));
    }

    private void BuildRootweaver(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var bark = new Color("6c5842");
        var leaf = new Color("7fcf80");
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.86f, height: 1.06f);
        AddCylinder(root, 0.16f, 0.32f, 0.40f, new Vector3(0f, 0.34f, -0.02f), bark, 8);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f + 0.4f;
            AddCylinder(
                root,
                0.02f,
                0.05f,
                0.42f,
                new Vector3(MathF.Cos(angle) * 0.25f, 0.22f, MathF.Sin(angle) * 0.25f),
                bark.Darkened(0.1f),
                5,
                new Vector3(MathF.Sin(angle) * 44f, 0f, -MathF.Cos(angle) * 44f));
        }

        AddCylinder(root, 0.02f, 0.04f, 0.42f, new Vector3(-0.13f, 1.26f, 0f), bark, 5, new Vector3(0f, 0f, -24f));
        AddCylinder(root, 0.02f, 0.04f, 0.42f, new Vector3(0.13f, 1.26f, 0f), bark, 5, new Vector3(0f, 0f, 24f));
        AddSphere(root, 0.085f, new Vector3(-0.28f, 1.48f, 0f), leaf, emission: false);
        AddSphere(root, 0.085f, new Vector3(0.28f, 1.48f, 0f), leaf, emission: false);
        AddSphere(root, 0.08f, new Vector3(0f, 1.34f, 0.03f), leaf.Lightened(0.25f), emission: true);
        AddCylinder(root, 0.022f, 0.032f, 0.92f, new Vector3(0.30f, 0.66f, 0.02f), bark, 6);
        AddSphere(root, 0.11f, new Vector3(0.30f, 1.16f, 0.02f), leaf, emission: true);
        AddBox(root, new Vector3(0.24f, 0.20f, 0.06f), new Vector3(0f, 0.66f, 0.18f), accent);
        AddSphere(root, 0.04f, new Vector3(-0.09f, 1.04f, 0.12f), accent, emission: true);
        AddSphere(root, 0.04f, new Vector3(0.09f, 1.04f, 0.12f), accent, emission: true);
    }

    private void BuildStormOwl(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var feather = new Color("c8c3d9");
        var storm = new Color("8fd8ff");
        AddCapsule(root, 0.20f, 0.74f, new Vector3(0f, 0.56f, 0f), owner.Darkened(0.10f));
        AddSphere(root, 0.21f, new Vector3(0f, 0.82f, 0.08f), feather);
        AddSphere(root, 0.12f, new Vector3(0f, 0.56f, 0.18f), pale);
        AddCylinder(root, 0.05f, 0.08f, 0.16f, new Vector3(0f, 0.78f, 0.26f), accent, 6, new Vector3(84f, 0f, 0f));
        AddSphere(root, 0.055f, new Vector3(-0.09f, 0.88f, 0.22f), storm, emission: true);
        AddSphere(root, 0.055f, new Vector3(0.09f, 0.88f, 0.22f), storm, emission: true);
        AddBox(root, new Vector3(0.82f, 0.055f, 0.38f), new Vector3(-0.54f, 0.62f, 0f), feather.Darkened(0.12f), new Vector3(0f, 18f, 24f));
        AddBox(root, new Vector3(0.82f, 0.055f, 0.38f), new Vector3(0.54f, 0.62f, 0f), feather.Darkened(0.12f), new Vector3(0f, -18f, -24f));
        AddBox(root, new Vector3(0.66f, 0.045f, 0.30f), new Vector3(-0.76f, 0.52f, -0.08f), accent, new Vector3(0f, 22f, 12f));
        AddBox(root, new Vector3(0.66f, 0.045f, 0.30f), new Vector3(0.76f, 0.52f, -0.08f), accent, new Vector3(0f, -22f, -12f));
        AddBox(root, new Vector3(0.28f, 0.05f, 0.44f), new Vector3(0f, 0.54f, -0.42f), dark, new Vector3(-12f, 0f, 0f));
        AddCylinder(root, 0.0f, 0.06f, 0.34f, new Vector3(-0.15f, 1.04f, 0.03f), accent, 4, new Vector3(0f, 0f, -34f));
        AddCylinder(root, 0.0f, 0.06f, 0.34f, new Vector3(0.15f, 1.04f, 0.03f), accent, 4, new Vector3(0f, 0f, 34f));
        AddSphere(root, 0.085f, new Vector3(0f, 1.16f, -0.02f), storm, emission: true);
    }

    private void BuildChorister(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var fan = new Color("e8b86a");
        var seedGlow = new Color("e9ff9f");
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.82f, height: 0.98f);
        AddCylinder(root, 0.14f, 0.26f, 0.34f, new Vector3(0f, 0.32f, -0.02f), dark, 8);
        // Fan crest behind the shoulders.
        for (var i = -2; i <= 2; i++)
        {
            var angle = i * 16f;
            var blade = AddBox(
                root,
                new Vector3(0.10f, 0.46f, 0.035f),
                new Vector3(i * 0.13f, 1.02f, -0.20f),
                i % 2 == 0 ? fan : accent,
                new Vector3(-18f, 0f, angle));
            blade.Scale = new Vector3(1f, 1f - MathF.Abs(i) * 0.10f, 1f);
        }

        AddSphere(root, 0.13f, new Vector3(0f, 0.72f, 0.16f), seedGlow, emission: true);
        AddCylinder(root, 0.16f, 0.16f, 0.025f, new Vector3(0f, 1.28f, 0f), pale, 14, new Vector3(90f, 0f, 0f));
        AddSphere(root, 0.06f, new Vector3(0f, 1.28f, 0f), seedGlow, emission: true);
        AddCylinder(root, 0.015f, 0.022f, 0.34f, new Vector3(0.28f, 0.74f, 0.02f), pale, 5);
        AddSphere(root, 0.07f, new Vector3(0.28f, 1.0f, 0.02f), accent, emission: true);
        AddSphere(root, 0.045f, new Vector3(-0.09f, 1.0f, 0.11f), accent, emission: true);
        AddSphere(root, 0.045f, new Vector3(0.09f, 1.0f, 0.11f), accent, emission: true);
    }

    private void BuildHornetCloud(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var chitin = new Color("e3b23c");
        var wing = new Color("d8f0e8");
        var positions = new[]
        {
            new Vector3(-0.24f, 0.58f, -0.08f),
            new Vector3(0.22f, 0.64f, 0.12f),
            new Vector3(0.02f, 0.52f, -0.28f)
        };
        for (var i = 0; i < positions.Length; i++)
        {
            var offset = positions[i];
            AddSphere(root, 0.105f, offset, i == 1 ? accent : chitin, new Vector3(0.82f, 0.78f, 1.35f));
            AddSphere(root, 0.055f, offset + new Vector3(0f, 0.02f, 0.16f), dark);
            AddBox(
                root,
                new Vector3(0.26f, 0.02f, 0.14f),
                offset + new Vector3(-0.15f, 0.12f, 0f),
                wing,
                new Vector3(0f, 16f, 16f));
            AddBox(
                root,
                new Vector3(0.26f, 0.02f, 0.14f),
                offset + new Vector3(0.15f, 0.12f, 0f),
                wing,
                new Vector3(0f, -16f, -16f));
            AddSphere(root, 0.028f, offset + new Vector3(0f, 0.0f, -0.24f), accent, emission: true);
            AddCylinder(root, 0.0f, 0.02f, 0.14f, offset + new Vector3(0f, -0.04f, -0.26f), dark, 4, new Vector3(74f, 0f, 0f));
        }

        AddSphere(root, 0.055f, new Vector3(0f, 0.76f, 0.04f), new Color("ffd166"), emission: true);
    }

    private void BuildMammoth(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var fur = new Color("7a5b47");
        var tusk = new Color("ebe1c8");
        leftLeg = AddLimb(root, new Vector3(-0.34f, 0.52f, 0.36f), 0.50f, fur.Darkened(0.18f));
        rightLeg = AddLimb(root, new Vector3(0.34f, 0.52f, 0.36f), 0.50f, fur.Darkened(0.18f));
        var backLeft = AddLimb(root, new Vector3(-0.34f, 0.52f, -0.36f), 0.50f, fur.Darkened(0.22f));
        var backRight = AddLimb(root, new Vector3(0.34f, 0.52f, -0.36f), 0.50f, fur.Darkened(0.22f));
        AddBox(backLeft, new Vector3(0.16f, 0.08f, 0.22f), new Vector3(0f, -0.50f, 0.04f), dark);
        AddBox(backRight, new Vector3(0.16f, 0.08f, 0.22f), new Vector3(0f, -0.50f, 0.04f), dark);
        AddBox(root, new Vector3(0.86f, 0.56f, 1.22f), new Vector3(0f, 0.88f, 0f), fur);
        AddSphere(root, 0.56f, new Vector3(0f, 1.04f, -0.10f), owner.Darkened(0.12f), new Vector3(0.9f, 0.68f, 1.02f));
        AddBox(root, new Vector3(0.72f, 0.10f, 0.92f), new Vector3(0f, 1.22f, -0.10f), accent);
        AddSphere(root, 0.38f, new Vector3(0f, 0.96f, 0.78f), fur.Lightened(0.12f), new Vector3(1f, 0.92f, 0.86f));
        AddCylinder(root, 0.16f, 0.22f, 0.62f, new Vector3(0f, 0.74f, 1.06f), fur, 8, new Vector3(20f, 0f, 0f));
        AddCylinder(root, 0.0f, 0.10f, 0.66f, new Vector3(-0.28f, 0.48f, 1.02f), tusk, 7, new Vector3(58f, 0f, -28f));
        AddCylinder(root, 0.0f, 0.10f, 0.66f, new Vector3(0.28f, 0.48f, 1.02f), tusk, 7, new Vector3(58f, 0f, 28f));
        AddSphere(root, 0.065f, new Vector3(-0.15f, 1.02f, 1.10f), accent, emission: true);
        AddSphere(root, 0.065f, new Vector3(0.15f, 1.02f, 1.10f), accent, emission: true);
        AddBox(root, new Vector3(0.94f, 0.08f, 0.46f), new Vector3(0f, 0.72f, 0.72f), owner.Darkened(0.08f));
        AddBox(root, new Vector3(0.82f, 0.08f, 0.46f), new Vector3(0f, 0.70f, -0.70f), owner.Darkened(0.08f));
        // Ancestor shrine / seed-sac on the back.
        AddCylinder(root, 0.22f, 0.30f, 0.26f, new Vector3(0f, 1.34f, -0.22f), dark, 8);
        AddSphere(root, 0.20f, new Vector3(0f, 1.56f, -0.22f), new Color("d9ff9f"), emission: true);
        for (var i = 0; i < 3; i++)
        {
            AddCylinder(
                root,
                0.0f,
                0.05f,
                0.28f,
                new Vector3(-0.28f, 1.36f, -0.42f + i * 0.28f),
                accent,
                5,
                new Vector3(-10f, 0f, -18f));
        }
    }

    private void BuildChanter(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var porcelain = new Color("eee8dc");
        var glass = new Color("1e222b");
        var gold = accent;
        AddCylinder(root, 0.23f, 0.34f, 0.12f, new Vector3(0f, 0.28f, 0f), glass, 10);
        AddCylinder(root, 0.20f, 0.24f, 0.05f, new Vector3(0f, 0.36f, 0f), gold, 12);
        AddCylinder(root, 0.15f, 0.30f, 0.58f, new Vector3(0f, 0.64f, 0f), owner.Darkened(0.14f), 9);
        AddBox(root, new Vector3(0.34f, 0.10f, 0.26f), new Vector3(0f, 0.84f, 0f), porcelain);
        AddBox(root, new Vector3(0.30f, 0.08f, 0.05f), new Vector3(0f, 0.70f, 0.21f), gold);
        AddSphere(root, 0.12f, new Vector3(0f, 0.98f, 0f), pale);
        AddCylinder(root, 0.0f, 0.17f, 0.20f, new Vector3(0f, 1.10f, 0f), gold, 8);
        AddCylinder(root, 0.20f, 0.20f, 0.04f, new Vector3(0f, 1.06f, 0f), glass, 14);
        AddSphere(root, 0.07f, new Vector3(0f, 1.30f, 0f), gold, emission: true);
        AddCylinder(root, 0.03f, 0.05f, 0.86f, new Vector3(-0.30f, 0.76f, 0.04f), porcelain, 6);
        AddSphere(root, 0.11f, new Vector3(-0.30f, 1.22f, 0.04f), gold, emission: true);
        AddCylinder(root, 0.02f, 0.03f, 0.22f, new Vector3(-0.30f, 1.08f, 0.04f), glass, 6);
        AddCylinder(root, 0.02f, 0.03f, 0.40f, new Vector3(0.20f, 0.60f, 0.16f), pale, 5, new Vector3(0f, 0f, -22f));
        AddBox(root, new Vector3(0.28f, 0.20f, 0.035f), new Vector3(0.30f, 0.50f, 0.20f), owner, new Vector3(0f, 0f, -18f));
    }

    private void BuildWeaver(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var porcelain = new Color("e8e2d6");
        var glass = new Color("20242e");
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 1.38f, height: 1.30f, armor: true);
        AddBox(root, new Vector3(0.68f, 0.42f, 0.58f), new Vector3(0f, 1.04f, 0f), porcelain);
        AddBox(root, new Vector3(0.52f, 0.24f, 0.46f), new Vector3(0f, 1.28f, 0f), glass);
        AddBox(root, new Vector3(0.62f, 0.06f, 0.50f), new Vector3(0f, 1.42f, 0f), accent);
        AddSphere(root, 0.17f, new Vector3(0f, 1.46f, 0.05f), accent, emission: true);
        AddSphere(root, 0.17f, new Vector3(-0.44f, 1.04f, 0f), porcelain);
        AddSphere(root, 0.17f, new Vector3(0.44f, 1.04f, 0f), porcelain);
        AddBox(root, new Vector3(0.58f, 0.72f, 0.08f), new Vector3(-0.46f, 0.76f, 0.18f), porcelain, new Vector3(0f, 0f, 8f));
        AddBox(root, new Vector3(0.44f, 0.56f, 0.06f), new Vector3(-0.46f, 0.78f, 0.22f), accent);
        AddCylinder(root, 0.05f, 0.07f, 0.92f, new Vector3(0.46f, 0.86f, 0.12f), glass, 6);
        AddSphere(root, 0.14f, new Vector3(0.46f, 1.36f, 0.12f), accent, emission: true);
        AddCylinder(root, 0.03f, 0.04f, 0.76f, new Vector3(0.30f, 0.52f, -0.28f), accent, 5);
        AddBox(root, new Vector3(0.40f, 0.16f, 0.05f), new Vector3(0.30f, 0.88f, -0.30f), owner);
    }

    private void BuildVisitor(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var porcelain = new Color("f0ece2");
        var glass = new Color("1c2028");
        AddSphere(root, 0.20f, new Vector3(0f, 0.56f, 0f), porcelain, new Vector3(1f, 0.85f, 1f));
        AddSphere(root, 0.12f, new Vector3(0f, 0.55f, 0.12f), glass, new Vector3(1f, 0.9f, 0.55f));
        AddSphere(root, 0.065f, new Vector3(0f, 0.56f, 0.24f), accent, emission: true);
        AddCylinder(root, 0.25f, 0.25f, 0.035f, new Vector3(0f, 0.57f, 0f), accent, 16);
        AddCylinder(root, 0.19f, 0.19f, 0.03f, new Vector3(0f, 0.57f, 0f), porcelain, 14, new Vector3(54f, 0f, 0f));
        AddBox(root, new Vector3(0.10f, 0.035f, 0.36f), new Vector3(-0.24f, 0.57f, -0.06f), accent, new Vector3(0f, 26f, 18f));
        AddBox(root, new Vector3(0.10f, 0.035f, 0.36f), new Vector3(0.24f, 0.57f, -0.06f), accent, new Vector3(0f, -26f, -18f));
        AddCylinder(root, 0.0f, 0.045f, 0.22f, new Vector3(0f, 0.42f, -0.03f), owner, 5, new Vector3(180f, 0f, 0f));
        AddSphere(root, 0.045f, new Vector3(0f, 0.72f, 0f), accent, emission: true);
    }

    private void BuildShepherd(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var porcelain = new Color("ebe6db");
        var glass = new Color("1d212a");
        AddBox(root, new Vector3(0.64f, 0.30f, 1.16f), new Vector3(0f, 0.54f, 0f), porcelain);
        AddBox(root, new Vector3(0.48f, 0.16f, 0.92f), new Vector3(0f, 0.72f, 0f), owner.Darkened(0.08f));
        AddBox(root, new Vector3(0.56f, 0.09f, 0.28f), new Vector3(0f, 0.57f, 0.62f), accent);
        AddSphere(root, 0.15f, new Vector3(0f, 0.66f, 0.74f), porcelain);
        AddSphere(root, 0.085f, new Vector3(0f, 0.68f, 0.88f), glass);
        AddSphere(root, 0.05f, new Vector3(0f, 0.68f, 0.96f), accent, emission: true);
        AddCylinder(root, 0.18f, 0.24f, 0.10f, new Vector3(0f, 0.88f, -0.16f), accent);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f + 0.4f;
            AddSphere(root, 0.09f, new Vector3(MathF.Cos(angle) * 0.40f, 0.74f, MathF.Sin(angle) * 0.42f), accent);
            AddCylinder(root, 0.0f, 0.04f, 0.30f, new Vector3(MathF.Cos(angle) * 0.48f, 0.46f, MathF.Sin(angle) * 0.48f), accent, 5, new Vector3(90f, -angle * 180f / MathF.PI, 0f));
        }

        for (var i = 0; i < 3; i++)
        {
            AddBox(root, new Vector3(0.42f, 0.035f, 0.22f), new Vector3(-0.40f, 0.57f, -0.58f + i * 0.52f), owner.Lightened(0.16f), new Vector3(0f, 0f, 18f));
            AddBox(root, new Vector3(0.42f, 0.035f, 0.22f), new Vector3(0.40f, 0.57f, -0.58f + i * 0.52f), owner.Lightened(0.16f), new Vector3(0f, 0f, -18f));
        }

        AddCylinder(root, 0.03f, 0.04f, 0.42f, new Vector3(0f, 0.36f, 0.42f), accent, 5);
        AddSphere(root, 0.12f, new Vector3(0f, 0.16f, 0.42f), new Color("ffe6a3"), emission: true);
        AddCylinder(root, 0.03f, 0.04f, 0.38f, new Vector3(0f, 0.38f, -0.38f), accent, 5);
        AddSphere(root, 0.10f, new Vector3(0f, 0.20f, -0.38f), new Color("ffe6a3"), emission: true);
    }

    private void BuildCantor(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var porcelain = new Color("efeade");
        var robe = owner.Darkened(0.14f);
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.86f, height: 1.02f);
        AddCylinder(root, 0.17f, 0.33f, 0.46f, new Vector3(0f, 0.36f, -0.02f), robe, 8);
        AddBox(root, new Vector3(0.32f, 0.11f, 0.24f), new Vector3(0f, 0.82f, 0f), porcelain);
        AddBox(root, new Vector3(0.24f, 0.08f, 0.05f), new Vector3(0f, 0.70f, 0.19f), accent);
        AddCylinder(root, 0.0f, 0.20f, 0.24f, new Vector3(0f, 1.16f, 0f), accent, 8);
        AddCylinder(root, 0.23f, 0.23f, 0.035f, new Vector3(0f, 1.24f, 0f), porcelain, 16);
        AddSphere(root, 0.075f, new Vector3(0f, 1.38f, 0f), accent, emission: true);
        AddCylinder(root, 0.03f, 0.05f, 1.10f, new Vector3(0.31f, 0.72f, 0.02f), porcelain, 6);
        AddCylinder(root, 0.12f, 0.16f, 0.08f, new Vector3(0.31f, 1.28f, 0.02f), accent, 9);
        AddSphere(root, 0.10f, new Vector3(0.31f, 1.38f, 0.02f), new Color("ffe6a3"), emission: true);
        AddCylinder(root, 0.05f, 0.12f, 0.16f, new Vector3(0.31f, 1.28f, 0.02f), new Color("e8e3d8"), 8);
        AddBox(root, new Vector3(0.22f, 0.08f, 0.03f), new Vector3(0f, 1.00f, 0.13f), accent, emission: true);
    }

    private void BuildCenser(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var porcelain = new Color("ebe6db");
        var glass = new Color("1d212a");
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 0.82f, height: 1.26f, armor: true);
        AddCylinder(root, 0.17f, 0.28f, 0.46f, new Vector3(0f, 0.44f, -0.02f), owner.Darkened(0.16f), 8);
        AddBox(root, new Vector3(0.34f, 0.08f, 0.26f), new Vector3(0f, 1.04f, 0f), porcelain);
        AddBox(root, new Vector3(0.24f, 0.06f, 0.05f), new Vector3(0f, 0.90f, 0.20f), accent);
        // Elevated censer brazier with glowing coals.
        AddCylinder(root, 0.05f, 0.07f, 0.62f, new Vector3(0f, 1.52f, -0.04f), glass, 6);
        AddCylinder(root, 0.30f, 0.19f, 0.16f, new Vector3(0f, 1.86f, -0.04f), accent, 10);
        AddCylinder(root, 0.24f, 0.24f, 0.035f, new Vector3(0f, 1.95f, -0.04f), porcelain, 14);
        AddSphere(root, 0.13f, new Vector3(0f, 2.0f, -0.04f), new Color("ffb45c"), emission: true);
        AddSphere(root, 0.08f, new Vector3(-0.10f, 2.10f, 0.02f), new Color("ffe6a3"), emission: true);
        AddSphere(root, 0.06f, new Vector3(0.12f, 2.06f, -0.02f), new Color("ff9a4d"), emission: true);
        for (var i = 0; i < 3; i++)
        {
            var angle = i * MathF.Tau / 3f;
            AddCylinder(root, 0.018f, 0.025f, 0.50f, new Vector3(MathF.Cos(angle) * 0.22f, 1.52f, MathF.Sin(angle) * 0.22f - 0.04f), accent, 5, new Vector3(MathF.Sin(angle) * 10f, 0f, -MathF.Cos(angle) * 10f));
        }

        AddBox(root, new Vector3(0.28f, 0.46f, 0.06f), new Vector3(-0.34f, 0.92f, 0.18f), porcelain, new Vector3(0f, 0f, 6f));
        AddBox(root, new Vector3(0.18f, 0.30f, 0.03f), new Vector3(-0.34f, 0.94f, 0.22f), accent);
    }

    private void BuildHerald(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var porcelain = new Color("f0ebe0");
        var glass = new Color("1c2028");
        AddCylinder(root, 0.34f, 0.42f, 0.12f, new Vector3(0f, 0.36f, 0f), glass, 10);
        AddCylinder(root, 0.30f, 0.34f, 0.04f, new Vector3(0f, 0.44f, 0f), accent, 14);
        AddSphere(root, 0.24f, new Vector3(0f, 0.66f, 0f), porcelain);
        AddSphere(root, 0.13f, new Vector3(0f, 0.66f, 0.13f), accent, emission: true);
        AddCylinder(root, 0.38f, 0.38f, 0.035f, new Vector3(0f, 0.66f, 0f), accent, 18, new Vector3(26f, 0f, 18f));
        AddCylinder(root, 0.34f, 0.34f, 0.03f, new Vector3(0f, 0.66f, 0f), porcelain, 16, new Vector3(-30f, 0f, -22f));
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f;
            AddSphere(root, 0.08f, new Vector3(MathF.Cos(angle) * 0.46f, 0.66f, MathF.Sin(angle) * 0.46f), accent, emission: true);
            AddCylinder(root, 0.0f, 0.04f, 0.22f, new Vector3(MathF.Cos(angle) * 0.48f, 0.66f, MathF.Sin(angle) * 0.48f), porcelain, 5, new Vector3(0f, 0f, 90f));
        }

        AddSphere(root, 0.07f, new Vector3(0f, 0.94f, 0f), accent, emission: true);
    }

    private void BuildSeraph(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var porcelain = new Color("f1ece2");
        var glass = new Color("1d212a");
        AddCapsule(root, 0.16f, 0.78f, new Vector3(0f, 0.66f, 0f), owner.Darkened(0.10f));
        AddSphere(root, 0.16f, new Vector3(0f, 0.94f, 0.04f), porcelain);
        AddSphere(root, 0.07f, new Vector3(0f, 0.96f, 0.18f), accent, emission: true);
        AddCylinder(root, 0.0f, 0.16f, 0.24f, new Vector3(0f, 1.12f, 0f), accent, 8);
        AddCylinder(root, 0.24f, 0.24f, 0.025f, new Vector3(0f, 1.22f, 0f), accent, 16, new Vector3(90f, 0f, 0f));
        for (var i = 0; i < 3; i++)
        {
            var z = -0.12f + i * 0.16f;
            var len = 0.92f - i * 0.12f;
            AddBox(root, new Vector3(len, 0.035f, 0.26f), new Vector3(-0.48f - len * 0.15f, 0.74f + i * 0.05f, z), i == 0 ? porcelain : owner.Lightened(0.18f), new Vector3(0f, 18f, 24f + i * 8f));
            AddBox(root, new Vector3(len, 0.035f, 0.26f), new Vector3(0.48f + len * 0.15f, 0.74f + i * 0.05f, z), i == 0 ? porcelain : owner.Lightened(0.18f), new Vector3(0f, -18f, -24f - i * 8f));
        }

        AddCylinder(root, 0.03f, 0.04f, 0.82f, new Vector3(0.28f, 0.74f, 0.10f), accent, 6);
        AddSphere(root, 0.10f, new Vector3(0.28f, 1.20f, 0.10f), porcelain, emission: true);
        AddBox(root, new Vector3(0.08f, 0.40f, 0.035f), new Vector3(0.28f, 1.04f, 0.10f), accent);
        AddBox(root, new Vector3(0.42f, 0.045f, 0.20f), new Vector3(0f, 0.52f, -0.44f), owner.Darkened(0.12f), new Vector3(-20f, 0f, 0f));
    }

    private void BuildEraser(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var ivory = new Color("ece5d4");
        var ink = new Color("2c313b");
        var vermilion = new Color("d94f3d");
        BuildHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, bulk: 1.12f, height: 1.18f, armor: true);
        AddBox(root, new Vector3(0.46f, 0.38f, 0.34f), new Vector3(0f, 0.84f, 0f), ivory);
        AddBox(root, new Vector3(0.32f, 0.10f, 0.36f), new Vector3(0f, 1.04f, 0f), ink);
        AddBox(root, new Vector3(0.24f, 0.06f, 0.37f), new Vector3(0f, 1.10f, 0f), vermilion);
        AddCylinder(root, 0.04f, 0.055f, 0.82f, new Vector3(-0.38f, 0.76f, 0.16f), ink, 6);
        AddBox(root, new Vector3(0.42f, 0.30f, 0.08f), new Vector3(-0.38f, 0.42f, 0.30f), ivory, new Vector3(18f, 0f, 0f));
        AddBox(root, new Vector3(0.34f, 0.07f, 0.09f), new Vector3(-0.38f, 0.26f, 0.34f), vermilion, new Vector3(18f, 0f, 0f));
        AddBox(root, new Vector3(0.26f, 0.42f, 0.045f), new Vector3(0.34f, 0.78f, 0.18f), pale);
        AddBox(root, new Vector3(0.16f, 0.28f, 0.03f), new Vector3(0.34f, 0.80f, 0.22f), accent, emission: true);
    }

    private void BuildMarginal(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var paper = new Color("efe8d8");
        var ink = new Color("343a46");
        AddBox(root, new Vector3(0.46f, 0.05f, 0.70f), new Vector3(0f, 0.54f, 0f), paper, new Vector3(0f, 45f, 0f));
        AddBox(root, new Vector3(0.30f, 0.04f, 0.46f), new Vector3(0f, 0.58f, 0f), accent, new Vector3(0f, 45f, 0f));
        AddBox(root, new Vector3(0.09f, 0.035f, 0.92f), new Vector3(0f, 0.55f, 0f), ink);
        AddBox(root, new Vector3(0.92f, 0.035f, 0.09f), new Vector3(0f, 0.55f, 0f), ink);
        AddSphere(root, 0.12f, new Vector3(0f, 0.61f, 0f), owner);
        AddSphere(root, 0.07f, new Vector3(0f, 0.63f, 0.16f), accent, emission: true);
        AddBox(root, new Vector3(0.22f, 0.035f, 0.12f), new Vector3(0f, 0.52f, -0.46f), accent, new Vector3(12f, 0f, 0f));
        AddBox(root, new Vector3(0.33f, 0.04f, 0.08f), new Vector3(0f, 0.54f, 0.36f), owner.Lightened(0.18f), new Vector3(-18f, 0f, 0f));
        AddCylinder(root, 0.02f, 0.03f, 0.30f, new Vector3(0.34f, 0.44f, -0.08f), pale, 5, new Vector3(0f, 0f, -20f));
        AddCylinder(root, 0.02f, 0.03f, 0.30f, new Vector3(-0.34f, 0.44f, -0.08f), pale, 5, new Vector3(0f, 0f, 20f));
        AddCylinder(root, 0.0f, 0.045f, 0.22f, new Vector3(0f, 0.40f, -0.06f), ink, 5, new Vector3(180f, 0f, 0f));
    }

    private void BuildRevisionist(
        Node3D root,
        out Node3D leftWheel,
        out Node3D rightWheel,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var ivory = new Color("ebe4d4");
        var paper = new Color("d8c9a8");
        var ink = new Color("303642");
        var vermilion = new Color("d94f3d");
        leftWheel = new Node3D { Position = new Vector3(-0.38f, 0.27f, 0f) };
        rightWheel = new Node3D { Position = new Vector3(0.38f, 0.27f, 0f) };
        root.AddChild(leftWheel);
        root.AddChild(rightWheel);
        foreach (var wheel in new[] { leftWheel, rightWheel })
        {
            AddCylinder(wheel, 0.27f, 0.27f, 0.12f, Vector3.Zero, ink, 12, new Vector3(0f, 0f, 90f));
            AddCylinder(wheel, 0.12f, 0.12f, 0.13f, Vector3.Zero, accent, 8, new Vector3(0f, 0f, 90f));
        }

        AddBox(root, new Vector3(0.58f, 0.24f, 0.92f), new Vector3(0f, 0.46f, -0.04f), owner.Darkened(0.14f));
        AddBox(root, new Vector3(0.50f, 0.22f, 0.62f), new Vector3(0f, 0.68f, -0.16f), ivory);
        AddBox(root, new Vector3(0.32f, 0.08f, 0.46f), new Vector3(0f, 0.82f, -0.16f), paper);
        AddBox(root, new Vector3(0.24f, 0.04f, 0.34f), new Vector3(0f, 0.87f, -0.16f), accent, emission: true);
        // Long-barrelled scroll mortar.
        AddCylinder(root, 0.11f, 0.17f, 1.04f, new Vector3(0f, 0.86f, 0.48f), ink, 9, new Vector3(56f, 0f, 0f));
        AddCylinder(root, 0.17f, 0.19f, 0.16f, new Vector3(0f, 1.10f, 0.88f), ivory, 10, new Vector3(56f, 0f, 0f));
        AddSphere(root, 0.08f, new Vector3(0f, 1.18f, 0.94f), accent, emission: true);
        AddCylinder(root, 0.05f, 0.07f, 0.62f, new Vector3(-0.30f, 0.78f, 0.16f), paper, 7, new Vector3(16f, 0f, -8f));
        AddCylinder(root, 0.05f, 0.07f, 0.62f, new Vector3(0.30f, 0.78f, 0.16f), paper, 7, new Vector3(16f, 0f, 8f));
        AddBox(root, new Vector3(0.30f, 0.34f, 0.04f), new Vector3(0f, 0.98f, -0.52f), vermilion, new Vector3(-8f, 0f, 0f));
        AddBox(root, new Vector3(0.26f, 0.08f, 0.34f), new Vector3(0f, 0.48f, 0.66f), ivory);
    }

    private void BuildSkyfold(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var paper = new Color("e9dfca");
        var ivory = new Color("f0eadc");
        var ink = new Color("303642");
        var vermilion = new Color("d94f3d");
        AddBox(root, new Vector3(0.62f, 0.28f, 1.16f), new Vector3(0f, 0.56f, 0f), owner.Darkened(0.12f));
        AddBox(root, new Vector3(0.48f, 0.16f, 0.92f), new Vector3(0f, 0.74f, 0f), ivory);
        AddBox(root, new Vector3(0.56f, 0.08f, 0.30f), new Vector3(0f, 0.56f, 0.64f), accent);
        AddBox(root, new Vector3(0.44f, 0.05f, 0.26f), new Vector3(0f, 0.76f, 0.44f), paper);
        for (var i = 0; i < 3; i++)
        {
            var z = -0.38f + i * 0.36f;
            AddBox(root, new Vector3(1.16f - i * 0.12f, 0.05f, 0.36f), new Vector3(-0.52f, 0.62f, z), i % 2 == 0 ? paper : ivory, new Vector3(0f, 18f, 26f - i * 8f));
            AddBox(root, new Vector3(1.16f - i * 0.12f, 0.05f, 0.36f), new Vector3(0.52f, 0.62f, z), i % 2 == 0 ? paper : ivory, new Vector3(0f, -18f, -26f + i * 8f));
            AddBox(root, new Vector3(0.10f, 0.035f, 0.34f), new Vector3(-0.62f - i * 0.03f, 0.64f, z), accent);
            AddBox(root, new Vector3(0.10f, 0.035f, 0.34f), new Vector3(0.62f + i * 0.03f, 0.64f, z), accent);
        }

        AddBox(root, new Vector3(0.44f, 0.06f, 0.34f), new Vector3(0f, 0.54f, -0.68f), accent, new Vector3(-18f, 0f, 0f));
        AddBox(root, new Vector3(0.26f, 0.05f, 0.26f), new Vector3(0f, 0.52f, -0.90f), ivory, new Vector3(-26f, 0f, 0f));
        AddBox(root, new Vector3(0.30f, 0.05f, 0.10f), new Vector3(0f, 0.82f, 0.34f), vermilion);
        AddSphere(root, 0.07f, new Vector3(0f, 0.60f, 0.80f), accent, emission: true);
        AddSphere(root, 0.05f, new Vector3(0f, 0.90f, -0.18f), accent, emission: true);
        AddCylinder(root, 0.0f, 0.04f, 0.24f, new Vector3(0f, 0.82f, 0.24f), paper, 5, new Vector3(-20f, 0f, 0f));
    }

    private void BuildSurveyor(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var ivory = new Color("f0eadc");
        var ink = new Color("252b36");
        var cyan = new Color("7fdcff");
        AddSphere(root, 0.17f, new Vector3(0f, 0.64f, 0f), ivory);
        AddSphere(root, 0.115f, new Vector3(0f, 0.64f, 0.12f), ink, new Vector3(1f, 0.9f, 0.55f));
        AddSphere(root, 0.07f, new Vector3(0f, 0.64f, 0.22f), cyan, emission: true);
        AddCylinder(root, 0.31f, 0.31f, 0.035f, new Vector3(0f, 0.64f, 0f), accent, 18);
        AddCylinder(root, 0.25f, 0.25f, 0.03f, new Vector3(0f, 0.64f, 0f), ivory, 16, new Vector3(52f, 0f, 0f));
        AddCylinder(root, 0.20f, 0.20f, 0.03f, new Vector3(0f, 0.64f, 0f), accent, 14, new Vector3(-42f, 0f, 28f));
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.PI * 0.5f + 0.4f;
            AddBox(root, new Vector3(0.10f, 0.03f, 0.28f), new Vector3(MathF.Cos(angle) * 0.29f, 0.64f, MathF.Sin(angle) * 0.29f), i % 2 == 0 ? accent : cyan, new Vector3(0f, -angle * 180f / MathF.PI, 0f), emission: i % 2 == 0);
            AddSphere(root, 0.045f, new Vector3(MathF.Cos(angle) * 0.38f, 0.64f, MathF.Sin(angle) * 0.38f), cyan, emission: true);
        }

        AddCylinder(root, 0.0f, 0.06f, 0.24f, new Vector3(0f, 0.47f, -0.02f), ink, 5, new Vector3(180f, 0f, 0f));
    }

    private void BuildRedactor(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var ivory = new Color("f0eadc");
        var paper = new Color("ded1b7");
        var ink = new Color("2f3540");
        var vermilion = new Color("d94f3d");
        BuildSlimHumanoid(root, out leftLeg, out rightLeg, owner, dark, accent, pale, pair: false);
        AddCylinder(root, 0.14f, 0.28f, 0.46f, new Vector3(0f, 0.36f, -0.02f), owner.Darkened(0.14f), 8);
        AddBox(root, new Vector3(0.32f, 0.09f, 0.24f), new Vector3(0f, 0.84f, 0f), ivory);
        AddBox(root, new Vector3(0.20f, 0.07f, 0.04f), new Vector3(0f, 0.72f, 0.18f), vermilion);
        AddCylinder(root, 0.022f, 0.032f, 1.10f, new Vector3(0.32f, 0.72f, 0.02f), paper, 5);
        AddBox(root, new Vector3(0.16f, 0.30f, 0.035f), new Vector3(0.32f, 1.32f, 0.02f), vermilion, new Vector3(0f, 0f, -12f));
        AddBox(root, new Vector3(0.11f, 0.22f, 0.03f), new Vector3(0.32f, 1.32f, 0.05f), ivory, new Vector3(0f, 0f, -12f));
        AddBox(root, new Vector3(0.30f, 0.04f, 0.24f), new Vector3(-0.28f, 0.82f, 0.04f), paper, new Vector3(0f, 24f, 0f));
        AddSphere(root, 0.06f, new Vector3(0f, 1.08f, 0f), accent, emission: true);
        AddBox(root, new Vector3(0.24f, 0.28f, 0.03f), new Vector3(-0.36f, 0.70f, 0.16f), ink, new Vector3(0f, 0f, -16f));
    }

    private void BuildDraftGolem(
        Node3D root,
        out Node3D leftLeg,
        out Node3D rightLeg,
        Color owner,
        Color dark,
        Color accent,
        Color pale)
    {
        var ivory = new Color("e9e2d0");
        var paper = new Color("d4c5a6");
        var graphite = new Color("3a404c");
        var cyan = new Color("7fdcff");
        var vermilion = new Color("d94f3d");
        leftLeg = AddLimb(root, new Vector3(-0.24f, 0.42f, 0f), 0.38f, graphite);
        rightLeg = AddLimb(root, new Vector3(0.24f, 0.42f, 0f), 0.38f, graphite);
        AddBox(leftLeg, new Vector3(0.22f, 0.12f, 0.34f), new Vector3(0f, -0.36f, 0.05f), ivory);
        AddBox(rightLeg, new Vector3(0.22f, 0.12f, 0.34f), new Vector3(0f, -0.36f, 0.05f), ivory);
        AddBox(root, new Vector3(0.70f, 0.54f, 0.52f), new Vector3(0f, 0.78f, 0f), ivory);
        AddBox(root, new Vector3(0.56f, 0.18f, 0.44f), new Vector3(0f, 1.04f, 0f), graphite);
        AddBox(root, new Vector3(0.38f, 0.28f, 0.36f), new Vector3(0f, 1.24f, 0.04f), paper);
        AddBox(root, new Vector3(0.28f, 0.09f, 0.30f), new Vector3(0f, 1.42f, 0.04f), accent, emission: true);
        AddSphere(root, 0.075f, new Vector3(-0.12f, 1.26f, 0.23f), cyan, emission: true);
        AddSphere(root, 0.075f, new Vector3(0.12f, 1.26f, 0.23f), cyan, emission: true);
        AddBox(root, new Vector3(0.22f, 0.42f, 0.24f), new Vector3(-0.48f, 0.68f, 0.06f), paper, new Vector3(0f, 0f, 10f));
        AddBox(root, new Vector3(0.20f, 0.38f, 0.22f), new Vector3(0.48f, 0.68f, 0.06f), paper, new Vector3(0f, 0f, -10f));
        AddBox(root, new Vector3(0.34f, 0.26f, 0.30f), new Vector3(-0.64f, 0.38f, 0.18f), ivory);
        AddBox(root, new Vector3(0.34f, 0.26f, 0.30f), new Vector3(0.64f, 0.38f, 0.18f), ivory);
        AddBox(root, new Vector3(0.52f, 0.08f, 0.44f), new Vector3(0f, 0.56f, 0f), vermilion);
        AddBox(root, new Vector3(0.40f, 0.04f, 0.34f), new Vector3(0f, 0.86f, 0f), cyan, emission: true);
        AddCylinder(root, 0.03f, 0.05f, 0.72f, new Vector3(0.26f, 1.46f, -0.18f), graphite, 5);
        AddBox(root, new Vector3(0.34f, 0.24f, 0.04f), new Vector3(0.26f, 1.82f, -0.18f), vermilion);
    }

    private void BuildPalewing(Node3D root, Color owner, Color dark, Color accent, Color pale)
    {
        var paper = new Color("f0eadc");
        var ivory = new Color("e7dfcb");
        var ink = new Color("303642");
        var cyan = new Color("7fdcff");
        var vermilion = new Color("d94f3d");
        AddCapsule(root, 0.14f, 0.72f, new Vector3(0f, 0.62f, 0f), owner.Darkened(0.12f));
        AddSphere(root, 0.14f, new Vector3(0f, 0.84f, 0.06f), ivory);
        AddBox(root, new Vector3(0.11f, 0.10f, 0.11f), new Vector3(0f, 0.86f, 0.16f), ink);
        AddSphere(root, 0.045f, new Vector3(0f, 0.87f, 0.21f), cyan, emission: true);
        for (var i = 0; i < 3; i++)
        {
            var z = -0.14f + i * 0.17f;
            var span = 0.92f - i * 0.14f;
            AddBox(root, new Vector3(span, 0.04f, 0.30f), new Vector3(-0.42f - span * 0.10f, 0.72f + i * 0.04f, z), i == 0 ? paper : ivory, new Vector3(-6f, 20f, 28f + i * 7f));
            AddBox(root, new Vector3(span, 0.04f, 0.30f), new Vector3(0.42f + span * 0.10f, 0.72f + i * 0.04f, z), i == 0 ? paper : ivory, new Vector3(-6f, -20f, -28f - i * 7f));
            AddBox(root, new Vector3(span * 0.8f, 0.03f, 0.05f), new Vector3(-0.40f - span * 0.10f, 0.73f + i * 0.04f, z), i == 1 ? cyan : accent, new Vector3(0f, 0f, 18f), emission: i == 1);
            AddBox(root, new Vector3(span * 0.8f, 0.03f, 0.05f), new Vector3(0.40f + span * 0.10f, 0.73f + i * 0.04f, z), i == 1 ? cyan : accent, new Vector3(0f, 0f, -18f), emission: i == 1);
        }

        AddBox(root, new Vector3(0.28f, 0.05f, 0.38f), new Vector3(0f, 0.56f, -0.42f), accent, new Vector3(-16f, 0f, 0f));
        AddBox(root, new Vector3(0.16f, 0.04f, 0.22f), new Vector3(0f, 0.54f, -0.62f), vermilion, new Vector3(-20f, 0f, 0f));
        AddSphere(root, 0.06f, new Vector3(0f, 0.76f, -0.18f), accent, emission: true);
        AddCylinder(root, 0.02f, 0.03f, 0.72f, new Vector3(0.28f, 0.68f, 0.08f), ivory, 5);
        AddBox(root, new Vector3(0.08f, 0.28f, 0.04f), new Vector3(0.28f, 0.98f, 0.08f), cyan, emission: true);
    }

    private void BuildProxy(Node3D root, MatchUnit unit, Color owner, Color dark, Color accent, Color pale)
    {
        var scale = Math.Clamp(unit.Definition.Radius * 2.4f, 0.42f, 1.15f);
        var massScale = Math.Clamp(MathF.Pow(unit.Definition.Mass, 0.15f), 0.85f, 1.55f);
        var body = scale * massScale;
        switch (unit.Definition.MovementClass)
        {
            case MovementClass.Aquatic:
                AddCapsule(root, body * 0.28f, body * 0.95f, new Vector3(0f, body * 0.32f, 0f), owner.Darkened(0.1f), new Vector3(90f, 0f, 0f));
                AddCylinder(root, 0.0f, body * 0.26f, body * 0.42f, new Vector3(0f, body * 0.32f, -body * 0.55f), dark, 5).RotationDegrees = new Vector3(90f, 0f, 0f);
                AddSphere(root, body * 0.13f, new Vector3(0f, body * 0.34f, body * 0.46f), accent, emission: true);
                break;
            case MovementClass.Hover:
                AddCylinder(root, body * 0.42f, body * 0.50f, body * 0.16f, new Vector3(0f, body * 0.44f, 0f), owner.Darkened(0.15f), 8);
                AddCylinder(root, body * 0.22f, body * 0.28f, body * 0.24f, new Vector3(0f, body * 0.62f, 0f), owner, 8);
                AddSphere(root, body * 0.14f, new Vector3(0f, body * 0.76f, 0f), accent, emission: true);
                break;
            case MovementClass.Air:
                AddCapsule(root, body * 0.22f, body * 1.0f, new Vector3(0f, body * 0.48f, 0f), owner.Darkened(0.08f), new Vector3(90f, 0f, 0f));
                AddBox(root, new Vector3(body * 1.4f, body * 0.07f, body * 0.34f), new Vector3(0f, body * 0.5f, 0.05f), owner);
                AddBox(root, new Vector3(body * 0.42f, body * 0.12f, body * 0.5f), new Vector3(0f, body * 0.5f, -body * 0.48f), accent);
                AddSphere(root, body * 0.11f, new Vector3(0f, body * 0.53f, body * 0.48f), pale);
                break;
            case MovementClass.Wading:
                AddBox(root, new Vector3(body * 0.9f, body * 0.45f, body * 0.7f), new Vector3(0f, body * 0.35f, 0f), owner.Darkened(0.1f));
                AddBox(root, new Vector3(body * 0.55f, body * 0.26f, body * 0.45f), new Vector3(0f, body * 0.62f, 0.05f), owner);
                AddSphere(root, body * 0.17f, new Vector3(0f, body * 0.78f, 0.05f), accent);
                AddCylinder(root, 0.0f, body * 0.22f, body * 0.45f, new Vector3(0f, body * 0.5f, -body * 0.5f), accent, 5).RotationDegrees = new Vector3(90f, 0f, 0f);
                break;
            default:
                AddCapsule(root, body * 0.3f, body * 0.9f, new Vector3(0f, body * 0.5f, 0f), owner.Darkened(0.1f));
                AddSphere(root, body * 0.16f, new Vector3(0f, body * 0.98f, 0f), pale);
                AddBox(root, new Vector3(body * 0.48f, body * 0.07f, body * 0.34f), new Vector3(0f, body * 0.68f, 0.04f), accent);
                break;
        }
    }

    private Node3D AddLimb(Node3D parent, Vector3 hipPosition, float length, Color color)
    {
        var pivot = new Node3D { Position = hipPosition };
        parent.AddChild(pivot);
        AddCylinder(pivot, 0.045f, 0.055f, length, new Vector3(0f, -length * 0.5f, 0f), color, 6);
        return pivot;
    }

    private static void UpdateUnitAnimation(UnitView view, float speed)
    {
        var animator = view.Animator;
        if (animator is null)
        {
            return;
        }

        string clip;
        if (!view.Unit.IsAlive)
        {
            clip = "death";
        }
        else if (view.Unit.Order == UnitOrderKind.Channel)
        {
            clip = "cast";
        }
        else if (view.Unit.AttackTargetId.HasValue)
        {
            clip = "attack";
        }
        else if (speed > 0.08f)
        {
            clip = "move";
        }
        else
        {
            clip = "idle";
        }

        if (!animator.HasAnimation(clip))
        {
            clip = "idle";
            if (!animator.HasAnimation(clip))
            {
                return;
            }
        }

        var moveSpeed = clip == "move"
            ? Math.Clamp(0.6f + speed * 0.4f, 0.75f, 1.7f)
            : 1f;
        if (animator.IsPlaying() && animator.CurrentAnimation == clip)
        {
            animator.SpeedScale = moveSpeed;
            return;
        }

        var animation = animator.GetAnimation(clip);
        if (animation is not null)
        {
            animation.LoopMode = clip == "death" ? Animation.LoopModeEnum.None : Animation.LoopModeEnum.Linear;
        }

        animator.Play(clip, customBlend: 0.12);
        animator.SpeedScale = moveSpeed;
    }

    private void AnimateUnits(MatchSimulation match, double delta, double frameDelta)
    {
        var batchedCount = 0;
        foreach (var batch in _unitBatches.Values)
        {
            if (batch.Set.Dirty)
            {
                foreach (var state in batch.Active)
                {
                    state.CustomDirty = true;
                }

                batch.Set.ClearDirty();
            }

            batchedCount += batch.Active.Count;
        }

        if (batchedCount > 0)
        {
            EnsureContactShadowBatch(batchedCount);
        }
        else if (_contactShadowMultiMesh is not null)
        {
            _contactShadowMultiMesh.VisibleInstanceCount = 0;
        }

        var shadowSlot = 0;
        foreach (var view in _unitViews.Values)
        {
            var unit = view.Unit;
            if (!unit.IsAlive)
            {
                continue;
            }

            var position = unit.Body.Position;
            var speed = unit.Body.Velocity.Length;
            var attacking = unit.AttackTargetId.HasValue;
            float groundY;
            if (view.Batched is { } terrainCache)
            {
                if (terrainCache.HasTerrainCache && terrainCache.LastTerrainPosition == position)
                {
                    groundY = terrainCache.CachedGroundY;
                }
                else
                {
                    groundY = TerrainHeightAt(position);
                    terrainCache.LastTerrainPosition = position;
                    terrainCache.CachedGroundY = groundY;
                    terrainCache.HasTerrainCache = true;
                }
            }
            else
            {
                groundY = TerrainHeightAt(position);
            }

            var y = groundY;
            if (view.Kind == VisualKind.Air)
            {
                y += 0.62f + MathF.Sin((_time + view.Phase) * 2.3f) * 0.05f;
            }
            else if (view.Kind == VisualKind.Hover)
            {
                y += 0.20f + MathF.Sin((_time + view.Phase) * 2.8f) * 0.04f;
            }
            else if (view.Kind == VisualKind.Aquatic)
            {
                y = MathF.Min(y, -0.04f);
                if (speed > 0.05f)
                {
                    y += MathF.Sin((_time + view.Phase) * 6f) * 0.025f;
                }
            }
            else if (speed > 0.05f)
            {
                y += MathF.Sin((_time + view.Phase) * 10f) * 0.035f;
            }

            if (attacking)
            {
                y += MathF.Abs(MathF.Sin((_time + view.Phase) * 7.5f)) * 0.025f;
            }

            var worldPosition = new Vector3(position.X, y, position.Y);

            if (_povExcludedUnitId == unit.Id)
            {
                if (view.Batched is { } excludedBatched)
                {
                    UpdateBatchedUnit(excludedBatched, view, worldPosition, speed, attacking, (float)frameDelta);
                    ZeroBatchedUnitTransforms(excludedBatched);
                    _povExclusionApplied = true;
                    continue;
                }

                if (view.Root is not null)
                {
                    view.Root.Visible = false;
                    _povExclusionApplied = true;
                    continue;
                }
            }
            else if (view.Root is not null && !view.Root.Visible)
            {
                view.Root.Visible = true;
            }

            if (view.Batched is { } batched)
            {
                if (speed > 0.08f)
                {
                    batched.Yaw = MathF.Atan2(unit.Body.Velocity.X, unit.Body.Velocity.Y);
                }

                UpdateBatchedUnit(batched, view, worldPosition, speed, attacking, (float)frameDelta);

                if (attacking)
                {
                    if (!_nextMuzzleFx.TryGetValue(unit.Id, out var nextMuzzle) || _time >= nextMuzzle)
                    {
                        _nextMuzzleFx[unit.Id] = _time + 0.30f;
                        var forward = new Vector3(MathF.Sin(batched.Yaw), 0f, MathF.Cos(batched.Yaw));
                        var muzzleColor = RaceFxColor(unit.Definition.RaceId).Lerp(ColorForPlayer(unit.OwnerId), 0.30f);
                        SpawnFlash(
                            new Vector3(position.X, y + 0.55f, position.Y) + forward * 0.36f,
                            muzzleColor,
                            0.055f,
                            0.19f,
                            0.14f);
                    }
                }
                else
                {
                    _nextMuzzleFx.Remove(unit.Id);
                }

                if (_contactShadowMultiMesh is not null && shadowSlot < _contactShadowBatchCapacity)
                {
                    var shadowTransform = new Transform3D(
                        ContactShadowBasis.Scaled(new Vector3(batched.ShadowSize, batched.ShadowSize, 1f)),
                        new Vector3(position.X, groundY + 0.03f, position.Y));
                    _contactShadowMultiMesh.SetInstanceTransform(shadowSlot++, shadowTransform);
                }

                continue;
            }

            var root = view.Root!;
            if (speed > 0.08f)
            {
                root.Rotation = new Vector3(0f, MathF.Atan2(unit.Body.Velocity.X, unit.Body.Velocity.Y), 0f);
            }

            root.Position = worldPosition;
            if (view.Shadow is not null)
            {
                view.Shadow.Position = new Vector3(0f, groundY - y + 0.03f, 0f);
            }

            if (delta <= 0.0)
            {
                continue;
            }

            if (attacking)
            {
                if (!_nextMuzzleFx.TryGetValue(unit.Id, out var nextMuzzle) || _time >= nextMuzzle)
                {
                    _nextMuzzleFx[unit.Id] = _time + 0.30f;
                    var yaw = root.Rotation.Y;
                    var forward = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
                    var muzzleColor = RaceFxColor(unit.Definition.RaceId).Lerp(ColorForPlayer(unit.OwnerId), 0.30f);
                    SpawnFlash(
                        new Vector3(position.X, y + 0.55f, position.Y) + forward * 0.36f,
                        muzzleColor,
                        0.055f,
                        0.19f,
                        0.14f);
                }
            }
            else
            {
                _nextMuzzleFx.Remove(unit.Id);
            }

            if (view.Animator is not null)
            {
                UpdateUnitAnimation(view, speed);
            }
            else
            {
                view.Spin?.RotateY((float)delta * 1.8f);
                view.SpinInner?.RotateY((float)delta * -2.7f);
            }

            if (view.Animator is null && view.Glow is not null && view.GlowBaseScale is { } glowBaseScale)
            {
                view.Glow.Scale = glowBaseScale * (1f + MathF.Sin((_time + view.Phase) * 3.1f) * 0.10f);
            }

            if (view.Animator is null && view.Muzzle is not null && view.MuzzleBasePosition is { } muzzleBase)
            {
                var recoil = attacking ? -MathF.Max(0f, MathF.Sin((_time + view.Phase) * 11f)) * 0.075f : 0f;
                view.Muzzle.Position = muzzleBase + new Vector3(0f, 0f, recoil);
            }

            if (view.PulseMaterials is not null && (_animationFrame & 1) == 0)
            {
                var glowBoost = attacking ? 1.18f : 1f;
                foreach (var pulse in view.PulseMaterials)
                {
                    pulse.Material.EmissionEnergyMultiplier = pulse.BaseEnergy * glowBoost * (0.78f + 0.42f * (0.5f + 0.5f * MathF.Sin((_time + view.Phase) * 2.6f)));
                }
            }

            if (view.Animator is null && view.LeftLeg is not null && view.RightLeg is not null)
            {
                if (view.Kind == VisualKind.Air)
                {
                    var flap = speed > 0.05f
                        ? 0.22f + MathF.Sin((_time + view.Phase) * 11f) * 0.48f
                        : MathF.Sin((_time + view.Phase) * 2.6f) * 0.14f;
                    view.LeftLeg.Rotation = new Vector3(0f, 0f, flap);
                    view.RightLeg.Rotation = new Vector3(0f, 0f, -flap);
                }
                else
                {
                    var swing = speed > 0.05f ? MathF.Sin((_time + view.Phase) * 9f) * 0.65f : 0f;
                    view.LeftLeg.Rotation = new Vector3(swing, 0f, 0f);
                    view.RightLeg.Rotation = new Vector3(-swing, 0f, 0f);
                }
            }

            if (view.Animator is null && view.WingLeft is not null && view.WingRight is not null)
            {
                var wingFlap = view.Kind == VisualKind.Air
                    ? (speed > 0.05f
                        ? 0.18f + MathF.Sin((_time + view.Phase) * 11f + 0.7f) * 0.36f
                        : MathF.Sin((_time + view.Phase) * 2.6f + 0.7f) * 0.10f)
                    : 0f;
                view.WingLeft.Rotation = new Vector3(0f, 0f, wingFlap);
                view.WingRight.Rotation = new Vector3(0f, 0f, -wingFlap);
            }
        }

        WriteBatchedUnitTransforms();

        if (_contactShadowMultiMesh is not null)
        {
            _contactShadowMultiMesh.VisibleInstanceCount = shadowSlot;
        }
    }

#pragma warning disable CS0618 // Bulk TransformArray avoids thousands of per-instance native calls.
    private void WriteBatchedUnitTransforms()
    {
        foreach (var batch in _unitBatches.Values)
        {
            var active = batch.Active;
            var count = active.Count;
            if (count == 0)
            {
                continue;
            }

            var set = batch.Set;
            var capacity = set.Capacity;
            foreach (var entry in set.Entries)
            {
                var buffer = entry.TransformBuffer;
                if (buffer is null || buffer.Length != capacity * 4)
                {
                    buffer = new Vector3[capacity * 4];
                    entry.TransformBuffer = buffer;
                }

                for (var i = 0; i < count; i++)
                {
                    var state = active[i];
                    var transform = state.FastTransforms[entry.Group.Index];
                    var offset = state.Slot * 4;
                    buffer[offset] = transform.X;
                    buffer[offset + 1] = transform.Y;
                    buffer[offset + 2] = transform.Z;
                    buffer[offset + 3] = transform.O;
                }

                entry.MultiMesh.TransformArray = buffer;
                if (entry.NeedsCustomData)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var state = active[i];
                        if (state.CustomDirty)
                        {
                            entry.MultiMesh.SetInstanceCustomData(state.Slot, state.CustomData);
                        }
                    }
                }
            }

            for (var i = 0; i < count; i++)
            {
                active[i].CustomDirty = false;
            }
        }
    }
#pragma warning restore CS0618

    private static readonly string[] UnitClipNames = { "idle", "move", "attack", "cast", "death" };

    private UnitView? TryCreateBatchedUnitView(
        MatchUnit unit,
        Color owner,
        float visualScale,
        VisualKind kind,
        UnitModelBounds? bounds)
    {
        var file = ResolveImportedModelFile(unit.TypeId, building: false);
        if (file is null)
        {
            return null;
        }

        var batchTemplate = GetBatchModelTemplate(file, requireAllClips: true, BatchMaterials.EmissiveStyleUnit);
        if (batchTemplate is null)
        {
            return null;
        }

        if (!_unitBatches.TryGetValue(unit.TypeId, out var runtime))
        {
            var clips = new BatchClipTemplate[UnitClipNames.Length];
            for (var i = 0; i < UnitClipNames.Length; i++)
            {
                if (!batchTemplate.Clips.TryGetValue(UnitClipNames[i], out var clip))
                {
                    return null;
                }

                clips[i] = clip;
            }

            var set = new ModelMultiMeshSet(
                batchTemplate,
                _root!,
                $"UnitBatch_{unit.TypeId.Replace('.', '_')}",
                WorldBatchAabb,
                initialCapacity: 8);
            if (set.Entries.Count == 0)
            {
                return null;
            }

            runtime = new UnitBatchRuntime { Set = set, Clips = clips };
            _unitBatches[unit.TypeId] = runtime;
        }

        var slot = runtime.Active.Count;
        runtime.Set.EnsureCapacity(slot + 1);
        var phase = (unit.Id % 11) * 0.57f;
        var state = new BatchedUnitState
        {
            Runtime = runtime,
            TypeId = unit.TypeId,
            Kind = kind,
            UnitId = unit.Id,
            Phase = phase,
            PulsePhase = phase * 2.6f,
            OwnerColor = owner,
            VisualScale = visualScale,
            ShadowSize = ComputeContactShadowSize(unit.Definition, kind, visualScale, bounds),
            Slot = slot
        };
        runtime.Active.Add(state);
        runtime.Set.SetCount(runtime.Active.Count);
        return new UnitView(
            null,
            unit,
            null,
            null,
            kind,
            phase,
            unit.Definition.IsWorker,
            unit.Definition.Mass,
            unit.TypeId,
            Batched: state);
    }

    private BatchModelTemplate? GetBatchModelTemplate(string file, bool requireAllClips, int emissiveStyle)
    {
        var key = $"{file}|{(requireAllClips ? 1 : 0)}|{emissiveStyle}";
        if (_batchTemplates.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var template = TryGetImportedModelTemplate(file);
        var batch = template is null ? null : BatchModelTemplate.Extract(template, requireAllClips, emissiveStyle);
        _batchTemplates[key] = batch;
        return batch;
    }

    private static float ComputeContactShadowSize(
        UnitDefinition definition,
        VisualKind kind,
        float visualScale,
        UnitModelBounds? bounds)
    {
        var size = bounds is { FootprintRadius: > 0.01f } modelBounds
            ? MathF.Max(0.42f, modelBounds.FootprintRadius * 2f * visualScale * 1.18f)
            : MathF.Max(0.42f, definition.Radius * 1.9f);
        if (kind == VisualKind.Air)
        {
            size *= 1.12f;
        }

        return size;
    }

    private Vector3 UnitVisualPosition(UnitView view)
    {
        if (view.Root is not null)
        {
            return view.Root.Position;
        }

        var body = view.Unit.Body.Position;
        return new Vector3(body.X, TerrainHeightAt(body), body.Y);
    }

    private void ReleaseBatchedUnit(BatchedUnitState state)
    {
        var runtime = state.Runtime;
        var lastIndex = runtime.Active.Count - 1;
        if (lastIndex < 0 || state.Slot < 0 || state.Slot > lastIndex)
        {
            return;
        }

        if (state.Slot != lastIndex)
        {
            var moved = runtime.Active[lastIndex];
            runtime.Active[state.Slot] = moved;
            moved.Slot = state.Slot;
            moved.CustomDirty = true;
        }

        runtime.Active.RemoveAt(lastIndex);
        runtime.Set.SetCount(runtime.Active.Count);
        state.Slot = -1;
    }

    private void EnsureContactShadowBatch(int count)
    {
        if (_contactShadowMesh is null || _contactShadowMaterial is null || _root is null)
        {
            return;
        }

        if (_contactShadowBatchNode is not null &&
            IsInstanceValid(_contactShadowBatchNode) &&
            _contactShadowMultiMesh is not null &&
            count <= _contactShadowBatchCapacity)
        {
            return;
        }

        var capacity = Math.Max(count, Math.Max(64, _contactShadowBatchCapacity * 2));
        _contactShadowMultiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = _contactShadowMesh,
            InstanceCount = capacity,
            VisibleInstanceCount = 0,
            CustomAabb = WorldBatchAabb
        };
        _contactShadowBatchCapacity = capacity;
        if (_contactShadowBatchNode is null || !IsInstanceValid(_contactShadowBatchNode))
        {
            _contactShadowBatchNode = new MultiMeshInstance3D
            {
                Name = "ContactShadowBatch",
                MaterialOverride = _contactShadowMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Multimesh = _contactShadowMultiMesh
            };
            _root.AddChild(_contactShadowBatchNode);
        }
        else
        {
            _contactShadowBatchNode.Multimesh = _contactShadowMultiMesh;
        }
    }

    private static float AdvanceBatchedClipTime(BatchClipTemplate clip, float time)
    {
        if (clip.Loop)
        {
            return Mathf.PosMod(time, clip.Length);
        }

        return MathF.Min(time, clip.Length);
    }

    private static void ZeroBatchedUnitTransforms(BatchedUnitState state)
    {
        for (var i = 0; i < state.FastTransforms.Length; i++)
        {
            state.FastTransforms[i] = new FastTransform(Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero);
        }
    }

    private static void UpdateBatchedUnit(
        BatchedUnitState state,
        UnitView view,
        Vector3 worldPosition,
        float speed,
        bool attacking,
        float frameDelta)
    {
        var unit = view.Unit;
        var clipIndex = !unit.IsAlive
            ? 4
            : unit.Order == UnitOrderKind.Channel
                ? 3
                : attacking
                    ? 2
                    : speed > 0.08f
                        ? 1
                        : 0;
        var moveSpeed = clipIndex == 1
            ? Math.Clamp(0.6f + speed * 0.4f, 0.75f, 1.7f)
            : 1f;
        if (state.ClipIndex != clipIndex)
        {
            if (state.ClipIndex >= 0)
            {
                state.PreviousClipIndex = state.ClipIndex;
                state.PreviousClipTime = state.ClipTime;
                state.PreviousSpeedScale = state.SpeedScale;
                state.BlendRemaining = 0.12f;
            }

            state.ClipIndex = clipIndex;
            state.ClipTime = 0f;
        }

        state.SpeedScale = moveSpeed;
        if (frameDelta > 0f)
        {
            var currentClip = state.Runtime.Clips[state.ClipIndex];
            state.ClipTime = AdvanceBatchedClipTime(currentClip, state.ClipTime + frameDelta * state.SpeedScale);
            if (state.PreviousClipIndex >= 0 && state.BlendRemaining > 0f)
            {
                var previousClip = state.Runtime.Clips[state.PreviousClipIndex];
                state.PreviousClipTime = AdvanceBatchedClipTime(previousClip, state.PreviousClipTime + frameDelta * state.PreviousSpeedScale);
                state.BlendRemaining = MathF.Max(0f, state.BlendRemaining - frameDelta);
                if (state.BlendRemaining <= 0f)
                {
                    state.PreviousClipIndex = -1;
                }
            }
        }

        if (state.Attacking != attacking)
        {
            state.Attacking = attacking;
            state.CustomDirty = true;
        }

        if (state.CustomDirty)
        {
            state.CustomData = new Color(
                state.OwnerColor.R,
                state.OwnerColor.G,
                state.OwnerColor.B,
                state.PulsePhase + (attacking ? 1000f : 0f));
        }

        var template = state.Runtime.Set.Template;
        var groups = template.Groups;
        if (state.FastTransforms.Length != groups.Count)
        {
            state.FastTransforms = new FastTransform[groups.Count];
        }

        var cos = MathF.Cos(state.Yaw) * state.VisualScale;
        var sin = MathF.Sin(state.Yaw) * state.VisualScale;
        var scale = state.VisualScale;
        var current = state.Runtime.Clips[state.ClipIndex];
        var blending = state.PreviousClipIndex >= 0 && state.BlendRemaining > 0f;
        var blendAlpha = blending ? 1f - state.BlendRemaining / 0.12f : 1f;
        var previous = blending ? state.Runtime.Clips[state.PreviousClipIndex] : current;
        var currentAnimated = current.GroupAnimated;
        var previousAnimated = blending ? previous.GroupAnimated : null;
        var restRoot = template.RestRootTransforms;
        for (var i = 0; i < groups.Count; i++)
        {
            if (!groups[i].HasMesh)
            {
                continue;
            }

            var animated = currentAnimated[i] || (previousAnimated is not null && previousAnimated[i]);
            FastTransform model;
            if (!animated)
            {
                model = restRoot[i];
            }
            else
            {
                model = BatchModelTemplate.SampleModelTransform(current, i, state.ClipTime);
                if (blending)
                {
                    var oldPose = BatchModelTemplate.SampleModelTransform(previous, i, state.PreviousClipTime);
                    model = FastTransform.Lerp(oldPose, model, blendAlpha);
                }
            }

            state.FastTransforms[i] = ApplyUnitRoot(model, cos, sin, scale, worldPosition);
        }
    }

    private static FastTransform ApplyUnitRoot(
        in FastTransform model,
        float cosScaled,
        float sinScaled,
        float scale,
        Vector3 position)
    {
        static Vector3 TransformColumn(in Vector3 v, float c, float s, float uniformScale) => new(
            c * v.X + s * v.Z,
            uniformScale * v.Y,
            -s * v.X + c * v.Z);
        var ox = cosScaled * model.O.X + sinScaled * model.O.Z + position.X;
        var oy = scale * model.O.Y + position.Y;
        var oz = -sinScaled * model.O.X + cosScaled * model.O.Z + position.Z;
        return new FastTransform(
            TransformColumn(model.X, cosScaled, sinScaled, scale),
            TransformColumn(model.Y, cosScaled, sinScaled, scale),
            TransformColumn(model.Z, cosScaled, sinScaled, scale),
            new Vector3(ox, oy, oz));
    }

    private void AnimateResources(MatchSimulation match)
    {
        foreach (var node in match.Nodes)
        {
            if (_batchedResourceStates.TryGetValue(node.Id, out var batched))
            {
                RefreshBatchedResourceTransforms(batched, node.Remaining <= 0, advanceSpin: true, updateBob: true);
                continue;
            }

            if (!_resourceAnimated.TryGetValue(node.Id, out var view))
            {
                continue;
            }

            var depleted = node.Remaining <= 0;
            view.Root.Scale = depleted ? new Vector3(0.62f, 0.62f, 0.62f) : Vector3.One;
            if (view.Glow is not null)
            {
                view.Glow.Visible = !depleted;
                if (!depleted && view.GlowBaseScale is { } glowBaseScale)
                {
                    view.Glow.Scale = glowBaseScale * (1f + MathF.Sin(_time * 2.6f + node.Id * 0.7f) * 0.08f);
                }
            }

            if (view.Spin is not null && !depleted)
            {
                view.Spin.RotateY(0.011f);
                view.Spin.Position = new Vector3(0f, view.SpinBaseY + MathF.Sin(_time * 1.6f + node.Id) * 0.02f, 0f);
            }

            if (view.PulseMaterials is not null && !depleted && (_animationFrame & 1) == 0)
            {
                foreach (var pulse in view.PulseMaterials)
                {
                    pulse.Material.EmissionEnergyMultiplier = pulse.BaseEnergy * (0.78f + 0.40f * (0.5f + 0.5f * MathF.Sin(_time * 2.2f + node.Id * 0.6f)));
                }
            }
        }
    }

    private float TerrainHeightAt(Vec2 position)
    {
        if (_terrainField is not null)
        {
            return _terrainField.SurfaceHeightAt(position.X, position.Y);
        }

        if (_grid is null)
        {
            return 0f;
        }

        var cell = GridGeometry.CellOf(position);
        return _grid.InBounds(cell)
            ? TerrainHeight(_grid[cell]) + ElevationHeight(_grid, cell.X, cell.Y)
            : 0f;
    }

    internal TerrainField? TerrainField => _terrainField;
    internal BiomeLook CurrentBiome => _biome;

    private static float ElevationHeight(TerrainGrid grid, int x, int y)
    {
        if (!grid.HasElevation)
        {
            return 0f;
        }

        if (grid.IsRamp(x, y))
        {
            return 0.18f;
        }

        return grid.GetElevation(x, y) * 0.36f;
    }

    private static float TerrainHeight(TerrainKind kind) => kind switch
    {
        TerrainKind.Bridge => 0.04f,
        TerrainKind.ShallowWater => -0.08f,
        TerrainKind.DeepWater => -0.20f,
        TerrainKind.Cliff => 0.18f,
        _ => 0f
    };

    private Color ColorForPlayer(int playerId) =>
        _palette[Math.Abs(playerId) % _palette.Count];

    private static Color RaceAccent(string raceId) => raceId switch
    {
        "earthans" => new Color("d9b45a"),
        "choir" => new Color("7ed69a"),
        "rorgh" => new Color("f0e2b8"),
        "unwritten" => new Color("d9c7ff"),
        _ => new Color("d9b45a")
    };

    private StandardMaterial3D MaterialFor(Color color, bool emission = false)
    {
        var key = $"{(int)Math.Clamp(color.R * 255f, 0f, 255f):X2}{(int)Math.Clamp(color.G * 255f, 0f, 255f):X2}{(int)Math.Clamp(color.B * 255f, 0f, 255f):X2}{(int)Math.Clamp(color.A * 255f, 0f, 255f):X2}|{(emission ? 1 : 0)}";
        if (_materials.TryGetValue(key, out var material))
        {
            return material;
        }

        material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = emission ? 0.45f : 0.84f,
            Metallic = emission ? 0.15f : 0.02f
        };
        if (emission)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = 1.25f;
        }

        _materials.Add(key, material);
        return material;
    }

    private MeshInstance3D AddBox(
        Node3D parent,
        Vector3 size,
        Vector3 position,
        Color color,
        Vector3? rotationDegrees = null,
        bool emission = false)
    {
        var mesh = new BoxMesh { Size = size };
        return AddMesh(parent, mesh, position, color, rotationDegrees, emission);
    }

    private MeshInstance3D AddCylinder(
        Node3D parent,
        float topRadius,
        float bottomRadius,
        float height,
        Vector3 position,
        Color color,
        int radialSegments = 8,
        Vector3? rotationDegrees = null,
        bool emission = false)
    {
        var mesh = new CylinderMesh
        {
            TopRadius = topRadius,
            BottomRadius = bottomRadius,
            Height = height,
            RadialSegments = radialSegments,
            Rings = 1
        };
        return AddMesh(parent, mesh, position, color, rotationDegrees, emission);
    }

    private MeshInstance3D AddSphere(
        Node3D parent,
        float radius,
        Vector3 position,
        Color color,
        Vector3? scale = null,
        bool emission = false)
    {
        var mesh = new SphereMesh
        {
            Radius = radius,
            Height = radius * 2f,
            RadialSegments = 10,
            Rings = 5
        };
        var instance = AddMesh(parent, mesh, position, color, null, emission);
        if (scale is not null)
        {
            instance.Scale = scale.Value;
        }

        return instance;
    }

    private MeshInstance3D AddCapsule(
        Node3D parent,
        float radius,
        float height,
        Vector3 position,
        Color color,
        Vector3? rotationDegrees = null)
    {
        var mesh = new CapsuleMesh
        {
            Radius = radius,
            Height = MathF.Max(height, radius * 2f),
            RadialSegments = 8,
            Rings = 3
        };
        return AddMesh(parent, mesh, position, color, rotationDegrees, false);
    }

    private MeshInstance3D AddMesh(
        Node3D parent,
        PrimitiveMesh mesh,
        Vector3 position,
        Color color,
        Vector3? rotationDegrees,
        bool emission)
    {
        var instance = new MeshInstance3D
        {
            Mesh = mesh,
            Position = position,
            MaterialOverride = MaterialFor(color, emission)
        };
        if (rotationDegrees is not null)
        {
            instance.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(instance);
        return instance;
    }

    private void RemoveDeadViews<T>(Dictionary<int, T> views) where T : class
    {
        if (views.Count == 0)
        {
            return;
        }

        _removeIdScratch.Clear();
        foreach (var id in views.Keys)
        {
            if (!_aliveIdScratch.Contains(id))
            {
                _removeIdScratch.Add(id);
            }
        }

        foreach (var id in _removeIdScratch)
        {
            RemoveView(views, id);
        }
    }

    private void RemoveView<T>(Dictionary<int, T> views, int id) where T : class
    {
        if (!views.TryGetValue(id, out var view))
        {
            return;
        }

        views.Remove(id);
        if (view is BuildingView building)
        {
            _constructionVisuals.Remove(id);
            if (building.Batched is not null)
            {
                ReleaseBatchedBuilding(building.Batched);
            }

            building.Root.QueueFree();
        }
        else if (view is UnitView unit)
        {
            if (unit.Batched is not null)
            {
                ReleaseBatchedUnit(unit.Batched);
            }

            if (unit.Root is not null)
            {
                unit.Root.QueueFree();
            }
        }
        else if (view is StandardView standard)
        {
            standard.Root.QueueFree();
        }
    }

    private readonly record struct UnitModelBounds(float MaxHeight, float FootprintRadius, float SizeY = 0f);

    public sealed record PlayerCameraState(
        Vec2 Center,
        float CellSize,
        float YawDegrees,
        bool OrthoWasCurrent,
        float OrthoSize,
        Transform3D OrthoTransform);

    private sealed class ConstructionVisualState
    {
        public required Node3D Root { get; init; }
        public required ConstructionMode Mode { get; init; }
        public required List<StandardMaterial3D> Materials { get; init; }
        public required int BuildingId { get; init; }
        public List<MeshInstance3D> Parts { get; init; } = new();
        public List<MeshInstance3D> SparkParts { get; init; } = new();
        public MeshInstance3D? EchoSilhouette { get; set; }
        public MeshInstance3D? StalledBeacon { get; set; }
        public MeshInstance3D? GhostSilhouette { get; set; }
        public MeshInstance3D? PodCore { get; set; }
        public MeshInstance3D? FrameGlow { get; set; }
        public float Progress { get; set; }
        public bool PowerStalled { get; set; }
        public bool DraftStalled { get; set; }
        public bool InCanopy { get; set; }
        public bool InFrame { get; set; }
        public float Phase { get; set; }
    }

    private sealed record PulsingMaterial(StandardMaterial3D Material, float BaseEnergy);

    private sealed record ResourceView(
        Node3D Root,
        Node3D? Spin,
        Node3D? Glow,
        int NodeId,
        float SpinBaseY = 0.24f,
        List<PulsingMaterial>? PulseMaterials = null,
        Vector3? GlowBaseScale = null);

    private sealed record BuildingView(
        Node3D Root,
        Node3D? Spin,
        BuildingRole Role,
        float Phase,
        int OwnerId = -1,
        MeshInstance3D? CanopyRing = null,
        StandardMaterial3D? CanopyMaterial = null,
        MeshInstance3D? ProcessionRing = null,
        StandardMaterial3D? ProcessionMaterial = null,
        MeshInstance3D? FrameRing = null,
        StandardMaterial3D? FrameMaterial = null,
        Node3D? SpinInner = null,
        Node3D? Glow = null,
        Vector3? GlowBaseScale = null,
        List<PulsingMaterial>? PulseMaterials = null,
        BatchedBuildingState? Batched = null);

    private sealed class BuildingBatchRuntime
    {
        public required ModelMultiMeshSet Set { get; init; }
        public required BatchModelTemplate Template { get; init; }
        public required int SpinGroupIndex { get; init; }
        public required int SpinInnerGroupIndex { get; init; }
        public required int GlowGroupIndex { get; init; }
        public required Vector3 GlowBaseScale { get; init; }
        public required FastTransform[] ParentRestRoot { get; init; }
        public List<BatchedBuildingState> Active { get; } = new();
    }

    private sealed class BatchedBuildingState
    {
        public required BuildingBatchRuntime Runtime { get; init; }
        public required int Slot { get; set; }
        public required int BuildingId { get; init; }
        public required Color OwnerColor { get; init; }
        public required float Phase { get; init; }
        public required Color CustomData { get; init; }
        public Vec2 Position { get; set; }
        public float GroundY { get; set; }
        public float HeightScale { get; set; } = 1f;
        public float SpinAngle;
        public float SpinInnerAngle;
        public bool CustomDirty = true;
        public Transform3D[] Transforms { get; set; } = Array.Empty<Transform3D>();
    }

    private sealed class ResourceBatchRuntime
    {
        public required ModelMultiMeshSet Set { get; init; }
        public required ResourceKind Kind { get; init; }
        public required int SpinGroupIndex { get; init; }
        public required int GlowGroupIndex { get; init; }
        public required float SpinBaseY { get; init; }
        public required Vector3 GlowRestScale { get; init; }
        public required FastTransform[] RestRootTransforms { get; init; }
        public required FastTransform[] ParentRestRoot { get; init; }
        public int NextSlot;
    }

    private sealed class BatchedResourceState
    {
        public required ResourceBatchRuntime Runtime { get; init; }
        public required int Slot { get; init; }
        public required int NodeId { get; init; }
        public required Vec2 Position { get; init; }
        public required float GroundY { get; init; }
        public required float SpinAngle { get; set; }
        public required float SpinBob { get; set; }
        public bool Depleted { get; set; }
        public FastTransform[] Transforms { get; set; } = Array.Empty<FastTransform>();
    }

    private sealed class UnitBatchRuntime
    {
        public required ModelMultiMeshSet Set { get; init; }
        public required BatchClipTemplate[] Clips { get; init; }
        public List<BatchedUnitState> Active { get; } = new();
    }

    private sealed class BatchedUnitState
    {
        public required UnitBatchRuntime Runtime { get; init; }
        public required string TypeId { get; init; }
        public required VisualKind Kind { get; init; }
        public required int UnitId { get; init; }
        public required float Phase { get; init; }
        public required float PulsePhase { get; init; }
        public required Color OwnerColor { get; init; }
        public required float VisualScale { get; init; }
        public required float ShadowSize { get; init; }
        public int Slot { get; set; }
        public float Yaw;
        public int ClipIndex = -1;
        public int PreviousClipIndex = -1;
        public float ClipTime;
        public float PreviousClipTime;
        public float PreviousSpeedScale = 1f;
        public float BlendRemaining;
        public float SpeedScale = 1f;
        public bool Attacking;
        public bool CustomDirty = true;
        public Color CustomData;
        public FastTransform[] FastTransforms = Array.Empty<FastTransform>();
        public Vec2 LastTerrainPosition;
        public float CachedGroundY;
        public bool HasTerrainCache;
    }

    private sealed record UnitView(
        Node3D? Root,
        MatchUnit Unit,
        Node3D? LeftLeg,
        Node3D? RightLeg,
        VisualKind Kind,
        float Phase,
        bool IsWorker,
        float Mass,
        string TypeId,
        Node3D? Spin = null,
        Node3D? SpinInner = null,
        Node3D? Glow = null,
        Vector3? GlowBaseScale = null,
        Node3D? Muzzle = null,
        Vector3? MuzzleBasePosition = null,
        Node3D? WingLeft = null,
        Node3D? WingRight = null,
        List<PulsingMaterial>? PulseMaterials = null,
        MeshInstance3D? Shadow = null,
        AnimationPlayer? Animator = null,
        BatchedUnitState? Batched = null);

    private sealed record SuppressionView(
        Node3D Root,
        MeshInstance3D Disc,
        StandardMaterial3D Material,
        float Phase);

    private sealed record ProcessionFieldView(
        Node3D Root,
        MeshInstance3D Disc,
        StandardMaterial3D Material,
        float Phase);

    private sealed record WatchtowerView(
        Node3D Root,
        MeshInstance3D Disc,
        StandardMaterial3D RingMaterial,
        StandardMaterial3D GlowMaterial,
        Node3D? Spin = null);

    private sealed class StandardView
    {
        public StandardView(
            Node3D root,
            MeshInstance3D ring,
            StandardMaterial3D ringMaterial,
            int ownerId,
            float phase,
            float auraRadius)
        {
            Root = root;
            Ring = ring;
            RingMaterial = ringMaterial;
            OwnerId = ownerId;
            Phase = phase;
            AuraRadius = auraRadius;
        }

        public Node3D Root { get; }
        public MeshInstance3D Ring { get; }
        public StandardMaterial3D RingMaterial { get; }
        public int OwnerId { get; }
        public float Phase { get; }
        public float AuraRadius { get; }
        public Vector3 BannerRotation;
        public float BannerScaleX = 1f;
    }

    private sealed class ProjectileView
    {
        public string RaceId { get; init; } = "earthans";
        public Vector3 LastPosition { get; set; }
        public Vector3 Direction { get; set; }
        public Basis Basis { get; set; } = Basis.Identity;
        public Color CoreColor { get; init; }
        public Color TrailColor { get; init; }
        public Color Color { get; init; }
    }

    private sealed class ProjectileBatchRuntime
    {
        private MultiMesh _trail;
        private MultiMesh _core;
        private MultiMesh? _extra;
        private readonly Transform3D _trailLocal;
        private readonly Transform3D _extraLocal;
        private readonly MultiMeshInstance3D _trailNode;
        private readonly MultiMeshInstance3D _coreNode;
        private readonly MultiMeshInstance3D? _extraNode;
        private int _capacity;

        public ProjectileBatchRuntime(
            Node3D parent,
            string raceId,
            PrimitiveMesh trailMesh,
            Material trailMaterial,
            PrimitiveMesh coreMesh,
            Material coreMaterial,
            PrimitiveMesh? extraMesh,
            Material? extraMaterial,
            Transform3D extraLocal,
            Aabb aabb)
        {
            _trailLocal = new Transform3D(Basis.FromEuler(new Vector3(MathF.PI * 0.5f, 0f, 0f)), new Vector3(0f, 0f, 0.21f));
            _extraLocal = extraLocal;
            _trailNode = CreateNode(parent, $"ProjectileTrail_{raceId}", trailMesh, trailMaterial, aabb, out _trail);
            _coreNode = CreateNode(parent, $"ProjectileCore_{raceId}", coreMesh, coreMaterial, aabb, out _core);
            if (extraMesh is not null && extraMaterial is not null)
            {
                _extraNode = CreateNode(parent, $"ProjectileExtra_{raceId}", extraMesh, extraMaterial, aabb, out _extra);
            }
        }

        public int FrameCount;

        private static MultiMeshInstance3D CreateNode(
            Node3D parent,
            string name,
            Mesh mesh,
            Material material,
            Aabb aabb,
            out MultiMesh multiMesh)
        {
            multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = 0,
                CustomAabb = aabb
            };
            var node = new MultiMeshInstance3D
            {
                Name = name,
                Multimesh = multiMesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            parent.AddChild(node);
            return node;
        }

        public void EnsureCapacity(int count)
        {
            if (count <= _capacity)
            {
                return;
            }

            _capacity = Math.Max(count, Math.Max(32, _capacity * 2));
            Recreate(_trailNode, _trail.Mesh, _capacity, out _trail);
            Recreate(_coreNode, _core.Mesh, _capacity, out _core);
            if (_extraNode is not null && _extra is not null)
            {
                Recreate(_extraNode, _extra.Mesh, _capacity, out _extra);
            }
        }

        private static void Recreate(MultiMeshInstance3D node, Mesh mesh, int capacity, out MultiMesh multiMesh)
        {
            multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = capacity,
                VisibleInstanceCount = 0,
                CustomAabb = WorldBatchAabb
            };
            node.Multimesh = multiMesh;
        }

        public void Write(int slot, Transform3D rootTransform, float pulse)
        {
            _trail.SetInstanceTransform(slot, rootTransform * _trailLocal);
            _core.SetInstanceTransform(slot, rootTransform * new Transform3D(Basis.Identity.Scaled(Vector3.One * (0.075f * pulse)), Vector3.Zero));
            _extra?.SetInstanceTransform(slot, rootTransform * _extraLocal);
        }

        public void SetVisibleCount(int count)
        {
            _trail.VisibleInstanceCount = count;
            _core.VisibleInstanceCount = count;
            if (_extra is not null)
            {
                _extra.VisibleInstanceCount = count;
            }
        }
    }

    private sealed class EffectFlash
    {
        public EffectFlash(Vector3 position, Color color, float startScale, float endScale, float duration)
        {
            Position = position;
            Color = color;
            StartScale = startScale;
            EndScale = endScale;
            Duration = duration;
            CurrentScale = startScale;
        }

        public Vector3 Position { get; }

        public Color Color { get; }

        public float StartScale { get; }

        public float EndScale { get; }

        public float Duration { get; }

        public float Age { get; set; }

        public float CurrentScale { get; set; }
    }

    private sealed class EffectDisc
    {
        public EffectDisc(
            MeshInstance3D disc,
            StandardMaterial3D material,
            Color color,
            float age,
            float duration,
            float radius,
            AuraPattern pattern)
        {
            Disc = disc;
            Material = material;
            Color = color;
            Age = age;
            Duration = duration;
            Radius = radius;
            Pattern = pattern;
        }

        public MeshInstance3D Disc { get; }

        public StandardMaterial3D Material { get; }

        public Color Color { get; }

        public float Age { get; set; }

        public float Duration { get; }

        public float Radius { get; }
        public AuraPattern Pattern { get; }
    }

    private sealed record PooledAuraDisc(MeshInstance3D Disc, StandardMaterial3D Material);

    private enum VisualKind
    {
        Walker,
        Aquatic,
        Hover,
        Air
    }

    private enum AuraPattern
    {
        None,
        Canopy,
        Mandala,
        Blueprint,
        Calligraphy
    }
}
