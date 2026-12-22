using System.Globalization;
using System.Text.Json;
using Godot;
using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Benchmarks;
using Vibecraft.Ai.Bot;
using Vibecraft.Ai.Matches;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Saves;
using Vibecraft.Sim.Terrain;
using Vibecraft.Client.UI;
using Vibecraft.Net.Updates;

namespace Vibecraft.Client;

public partial class Main : Node2D
{
    private static readonly Vector2 MapOrigin = new(0f, 0f);
    private static readonly Vector2 MapViewSize = new(1280f, 720f);
    private static readonly Rect2 MapViewRect = new(MapOrigin, MapViewSize);
    private static readonly Vector2 MapViewCenter = MapOrigin + MapViewSize / 2f;
    private static readonly Rect2 TopBarRect = BattleHudView.TopBarRect;
    private static readonly Rect2 BottomConsoleRect = BattleHudView.BottomConsoleRect;
    private static readonly Rect2 MinimapPanelRect = BattleHudView.MinimapPanelRect;
    private static readonly Rect2 InspectorPanelRect = BattleHudView.InspectorPanelRect;
    private static readonly Rect2 CommandPanelRect = BattleHudView.CommandPanelRect;
    private const float LeftPanelWidth = 212f;
    private const float MinCellSize = 4f;
    private const float MaxCellSize = 64f;

    private static Color PanelColor = new("121922");
    private static Color PanelBorder = new("2b3948");
    private static Color TextColor = new("e7edf5");
    private static Color MutedText = new("93a4b8");
    private static Color FriendlyAccent = new("ffd166");
    private static readonly string[] RaceOrder = { "earthans", "choir", "rorgh", "unwritten" };
    private static readonly (string Title, string[] Lines, TutorialImageData[] Images)[] TutorialPages =
    {
        ("Controls and Camera", new[]
        {
            "Left-click a unit or drag a box to select; Shift adds/toggles, Ctrl+LMB selects all of that type (buildings: on-screen), double-click selects all same-type units.",
            "Right-click to move, gather, attack, resume construction on an unfinished building, or set a rally point on a selected building. A + left-click attack-moves. H holds, P patrols, S stops.",
            "Control groups: 1-0 recall (double-tap centers camera), Ctrl+1-0 create, Shift add, Alt steal, Ctrl+Shift remove. Camera bookmarks use Ctrl+Shift+F1-F8 / Shift+F1-F8.",
            "Q/E rotate the 3D camera, arrows or middle/Ctrl-drag pan, wheel zooms, Space pauses, [ ] sets speed, Tab toggles AI control, Esc/M opens the game menu (Save/Load/Surrender/Return), F5 quick saves, F9 quick loads, R restarts."
        }, new[]
        {
            new TutorialImageData("earthans.banner_guard", "Banner Guard · selection"),
            new TutorialImageData("choir.wolfpack", "Wolfpack · control groups"),
            new TutorialImageData("rorgh.willbearer", "Willbearer · patrol & hold"),
            new TutorialImageData("unwritten.skirmisher", "Skirmisher · attack-move")
        }),
        ("Economy and Building", new[]
        {
            "Workers gather Loam from Loam Beds and deposit it at a completed Headquarters. Build a Hearthtap on a Hearthwell to unlock Lumen gathering and advanced units/upgrades.",
            "Keep supply headroom: each supply building adds +8 supply up to the shared 200 cap. Supply, production, tech, and expansion buildings are placed with the green/red footprint preview and blocker reasons.",
            "Selected buildings show their training/research queue; use Cancel Training/Research to refund the last queued item. Building placement also validates flat same-elevation land, water, cliffs, nodes, and existing buildings.",
            "Experiment mode is a solo sandbox with full-map vision, resource grant buttons, and no win/lose condition. Difficulty tiers only change AI decision cadence and budgets, never resources or hidden information."
        }, new[]
        {
            new TutorialImageData("loam_bed", "Loam Bed"),
            new TutorialImageData("hearthwell", "Hearthwell"),
            new TutorialImageData("earthans.artisan", "Artisan · worker"),
            new TutorialImageData("earthans.chancery", "Chancery · headquarters")
        }),
        ("Combat, Abilities, and Races", new[]
        {
            "Earthans: mobile combined arms, relocatable production (Decamp/Encamp), Banner Standards, Great Edicts (Mountain/River/Hearth), Call the Banners, Census/Survey, and Censor EMP Pulse/Veil.",
            "Choir: Living Canopy with Bloom/Mire/Ember Succession, Biomass and Remains, Pack Tactics, Seed charges + HatchBrood, Choristers, and morphs (Wolfpack to Scythe Mantis).",
            "Rorgh: Lattice links/shields, Welcome/Testimony/Perspectives, Procession fields + WarpIn, Integration conversion, Shepherd Forward Procession, and Hymn/Radiance Spire artillery.",
            "Unwritten: Duality Actual/Echo, Transpose/Consolidate, Advance debt/Correction, Observation/Insight/Actualize, Palimpsest Frames, Readings A/B, and Palimpsest Hall Revision rewind."
        }, new[]
        {
            new TutorialImageData("keyart_bg_earthans", "Earthans · Memory", TutorialImageKind.Art, "earthans"),
            new TutorialImageData("keyart_bg_choir", "Choir · Succession", TutorialImageKind.Art, "choir"),
            new TutorialImageData("keyart_bg_rorgh", "Rorgh · Communion", TutorialImageKind.Art, "rorgh"),
            new TutorialImageData("keyart_bg_unwritten", "Unwritten · Possibility", TutorialImageKind.Art, "unwritten")
        }),
        ("Maps, Campaign, and Replays", new[]
        {
            "Skirmish: 1v1, 1v2, custom 1vN (1-8 allied AIs), FFA up to 9 slots, AI vs AI spectator, and Experiment. Six competitive 1v1 maps include water/bridges, cliffs, and multi-tier elevation/ramps, capturable watchtowers, and destructible rocks.",
            "Campaign: 44 Release B missions across Earthans, Choir, Rorgh, Unwritten (10-mission arcs including Act 0 prologues and 05a/05a2/05b/05b2 branches) and the 4-mission Fifth Register finale, with 4 difficulty tiers, mastery commendations, rosters and branch outcomes saved automatically.",
            "Replays: every match records a deterministic .vcreplay command/observation log. The Replay browser loads saved and showcase replays; timeline supports click/drag seek, pause, 1x/2x/4x speed, restart, event markers/cues, and per-player perspective fog (P key).",
            "Accessibility: Setup cycles UI scale (75-150%) and High Contrast; Hotkey Settings rebinds actions to two keys/slots and saves locally. CLI flags --ui-scale, --high-contrast, --no-command-log, --tutorial, --codex, and --replay-perspective are available."
        }, new[]
        {
            new TutorialImageData("keyart_bg_hearthline_default", "The Hearthline", TutorialImageKind.Art),
            new TutorialImageData("bridge_segments", "Bridges & fords"),
            new TutorialImageData("watchtower", "Capturable watchtowers"),
            new TutorialImageData("destructible_rocks", "Destructible rocks")
        }),
        ("The Hearthline and Four Registers", new[]
        {
            "The Hearthline is a ring of nine terraformed worlds around the dying star Hearth. At its centre waits the Long Garden, a precursor archive that can edit four registers of reality: Memory (what persists), Succession (what grows), Communion (what is shared) and Possibility (what could be).",
            "The Curator, caretaker of the Garden, believes the spreading Quiet — places where the future stops branching — can be survived only by pruning all but one civilization. Its Summons is simple: 'One may pass. The rest will be remembered.'",
            "Earthans carry Memory and the ark-fleet River of Stars. Choir carry Succession and the Understory, a consensus AI that tends a multispecies biosphere. Rorgh carry Communion and the Welcome, a chorus of merged minds. Unwritten carry Possibility: escaped drafts from the Margin who learned to edit themselves into reality.",
            "Each people's good and shadow are mirrors: sanctuary can become a walled state, care can override consent, unity can erase difference, and keeping every option open can mean never committing to save anyone. The true ending — the Fifth Register — rewrites the Curator instead of destroying it."
        }, new[]
        {
            new TutorialImageData("the_curator", "The Curator"),
            new TutorialImageData("chancellor_wen_sora", "Chancellor Wen Sora · Earthans", TutorialImageKind.Portrait, "earthans"),
            new TutorialImageData("mother_thistle", "Mother Thistle · Choir", TutorialImageKind.Portrait, "choir"),
            new TutorialImageData("the_first_voice", "The First Voice · Rorgh", TutorialImageKind.Portrait, "rorgh"),
            new TutorialImageData("quill", "Quill · Unwritten", TutorialImageKind.Portrait, "unwritten")
        })
    };
    private static readonly Color[] PlayerPalette =
    {
        new("55d6ff"),
        new("ff7568"),
        new("f5c45b"),
        new("7fe0a5"),
        new("c79bff"),
        new("ff86c8"),
        new("6fa8ff"),
        new("ff9e4f"),
        new("c9ee63")
    };

    private readonly HashSet<int> _selectedUnitIds = new();
    private ControlGroupController _controlGroups = new();
    private int _lastControlGroupRecall = -1;
    private ulong _lastControlGroupRecallMsec;
    private const ulong ControlGroupDoubleTapMs = 450;
    private readonly CameraBookmark?[] _cameraBookmarks = new CameraBookmark?[8];
    private string? _lastOwnUnitClickTypeId;
    private ulong _lastOwnUnitClickMsec;
    private const ulong UnitDoubleClickMs = 400;
    private readonly List<CommandLogEntry> _commandLog = new();
    private const int CommandLogMaxEntries = 50;
    private bool _showCommandLog;
    private ulong _commandLogAutoPeekUntilMs;
    private int _hudSubgroupIndex;
    private string _hudSubgroupSignature = string.Empty;
    private AccessibilitySettings _accessibilitySettings = AccessibilitySettings.Default;
    private string _accessibilitySettingsPath = string.Empty;
    private float _uiScale = 1f;
    private bool _highContrast;
    private readonly List<MinimapPing> _minimapPings = new();
    private readonly Dictionary<int, KnownOwnHealth> _knownOwnHealth = new();
    private readonly HashSet<string> _knownOwnUpgrades = new(StringComparer.Ordinal);
    private readonly HashSet<int> _visibleProjectileIds = new();
    private readonly HashSet<int> _projectileIdsScratch = new();
    private readonly HashSet<int> _alertIdsScratch = new();
    private readonly List<int> _alertRemoveScratch = new();
    private MatchSimulation? _observedMatch;
    private int _lastObservedTick = -1;
    private int _lastObservedPlayerId = -1;
    private bool _hudNeedsRefresh = true;
    private ulong _lastAttackAlertMsec;
    private ulong _lastProjectileImpactCueMsec;
    private const int AttackPingDurationTicks = 60;
    private const int ManualAttackPingDurationTicks = 80;
    private const int UpgradePingDurationTicks = 90;
    private readonly List<HudButton> _buttons = new();
    private bool _commandCardMode;
    private int _commandCardSlot;
    private TargetHint? _targetHint;
    private readonly List<CardCommand> _cardCommands = new();
    private int _commandCardPage;
    private int _commandCardTotal;
    private int _commandCardPageCount = 1;
    private string _commandCardContext = string.Empty;
    private Rect2 _commandCardPrevRect;
    private Rect2 _commandCardNextRect;
    private bool _showHelpDrawer;
    private bool _previewErrorLogged;
    private readonly Dictionary<int, EconomyBot> _bots = new();
    private readonly Dictionary<int, CampaignBot> _campaignBots = new();
    private readonly Dictionary<int, BeliefState> _beliefs = new();
    private readonly List<int> _aiPlayerIds = new();

    private WorldView3D? _world;
    private Control? _worldOverlayClip;
    private WorldOverlayCanvas? _worldOverlayCanvas;
    private CanvasItem? _overlayDrawSurface;
    private AudioService? _audio;
    private MatchLibrary? _library;
    private CampaignCatalog? _campaignCatalog;
    private CampaignProgress? _campaignProgress;
    private string _campaignProgressPath = string.Empty;
    private CampaignMissionDefinition? _activeCampaignMission;
    private CampaignMissionState? _campaignState;
    private CommandDeckView? _commandDeckView;
    private string _workshopInstallRoot = string.Empty;
    private IReadOnlyList<CustomCampaignInfo> _workshopCampaigns = Array.Empty<CustomCampaignInfo>();
    private string _selectedCustomCampaignId = string.Empty;
    private string _customCampaignLocale = "en";
    private LoadedCustomCampaign? _selectedWorkshopCampaign;
    private string _selectedWorkshopCampaignKey = string.Empty;
    private LoadedCustomCampaign? _activeCustomCampaign;
    private CampaignProgress? _activeCustomProgress;
    private string _activeCustomProgressPath = string.Empty;
    private bool _activeMissionIsCustom;
    private string _workshopStatus = string.Empty;
    private int _commandDeckMissionIndex;
    private readonly HashSet<string> _activeTrialIds = new(StringComparer.Ordinal);
    private string _invertedRegisterRace = string.Empty;
    private bool _debugUnlockTrials;
    private bool _showStoryLog;
    private bool _campaignOutcomeRecorded;
    private string? _lastDialogueKey;
    private int _selectedCampaignIndex;
    private string _campaignGroupId = string.Empty;
    private readonly ClientPerformanceTracker _performanceTracker = new();
    private bool _renderBenchmark;
    private int _renderBenchmarkUnits;
    private int _renderBenchmarkWarmupFrames = 180;
    private int _renderBenchmarkMeasureFrames = 360;
    private int _renderBenchmarkFrames;
    private string? _screenshotPath;
    private int _screenshotDelayFrames = 30;
    private double _screenshotWaitSeconds;
    private bool _screenshotSkipStory;
    private string? _renderUnitsDir;
    private bool _captureToolStarted;
    private readonly List<double> _renderBenchmarkFrameMs = new();
    private double _renderBenchmarkLogicMsTotal;
    private bool _showPerformanceOverlay;
    private BotDifficulty _currentBotDifficulty = BotDifficulty.Normal;
    private MatchContent? _content;
    private MovementTable? _table;
    private MovementSettings? _settings;
    private MatchSimulation? _match;
    private EconomyBot? _humanBot;
    private BeliefState? _humanBelief;
    private MatchObservation? _lastObservation;
    private MatchSetupConfig? _currentSetup;
    private int _localPlayerId;
    private string _humanRaceId = "earthans";
    private ScreenMode _screen = ScreenMode.Menu;
    private string _replaysDirectory = string.Empty;
    private string _showcaseReplaysDirectory = string.Empty;
    private readonly List<ReplayBrowserEntry> _replayEntries = new();
    private int _selectedReplayIndex;
    private int _replayPage;
    private string _replayError = string.Empty;
    private ReplayPlayer? _replayPlayer;
    private ReplayDocument? _replayDocument;
    private ReplayVerificationResult? _replayVerification;
    private IReadOnlyList<ReplayEvent> _replayEvents = Array.Empty<ReplayEvent>();
    private ReplayRecorder? _activeRecorder;
    private bool _activeReplaySaved;
    private string _savesDirectory = string.Empty;
    private readonly List<SaveBrowserEntry> _saveEntries = new();
    private int _selectedSaveIndex;
    private int _savePage;
    private string _saveError = string.Empty;
    private SaveBrowserView? _saveBrowserView;
    private const int SavePageSize = 8;
    private bool _replayPaused;
    private int _replaySpeed = 1;
    private double _replayAccumulator;
    private bool _draggingReplayTimeline;
    private int? _replayPerspectivePlayerId;
    private HotkeyActionCatalog? _hotkeyCatalog;
    private HotkeyProfile? _classicHotkeyProfile;
    private HotkeyProfile? _hotkeyProfile;
    private HotkeyResolver? _hotkeyResolver;
    private string _hotkeyProfilePath = string.Empty;
    private int _selectedHotkeyIndex;
    private int _hotkeyPage;
    private string? _capturingHotkeyActionId;
    private int _capturingHotkeySlot = -1;
    private string _settingsError = string.Empty;
    private string _settingsMessage = string.Empty;
    private const int HotkeyPageSize = 12;

    private SkirmishMode _menuMode = SkirmishMode.OneVsOne;
    private int _menuFfaAiCount = 3;
    private int _menuTeamAiCount = 3;
    private int _menuAiVsAiCount = SkirmishPresets.MinAiVsAiCount;
    private readonly BotDifficulty[] _menuAiDifficulties =
        Enumerable.Repeat(BotDifficulty.Normal, SkirmishPresets.MaxAiVsAiCount).ToArray();
    private string _dataRoot = string.Empty;
    private string _assetsRoot = string.Empty;
    private readonly Dictionary<string, Texture2D?> _portraitTextures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _portraitBySpeaker = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _portraitByRace = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _portraitByGameId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _portraitFileById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PortraitVideoMetadata> _portraitVideoById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _portraitVideoTextures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _iconByGameId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _iconFileById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _iconTextures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _textureFileById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _environmentTextures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _scenarioPreviewTextures = new(StringComparer.OrdinalIgnoreCase);
    private MainMenuView? _mainMenuView;
    private SkirmishLobbyView? _skirmishLobbyView;
    private CampaignHubView? _campaignHubView;
    private BattleHudView? _battleHudView;
    private MissionSummaryView? _missionSummaryView;
    private CodexView? _codexView;
    private TechTreeCatalog? _codexCatalog;
    private ReplayBrowserView? _replayBrowserView;
    private SettingsView? _settingsView;
    private UpdateCoordinator? _updates;
    private UpdatePromptState? _lastUpdateState;
    private bool _updateAutoCheckStarted;
    private bool _updateRestartRequested;
    private GameFonts _gameFonts = new();
    private bool _overlayReturnToTitle;
    private int _menuHumanRaceIndex;
    private int _menuFirstAiRaceIndex = 1;
    private string _menuScenarioId = "hearthline_crossing";
    private string _menuError = string.Empty;
    private CodexTab _codexTab = CodexTab.TechTrees;
    private string _codexRaceId = "earthans";
    private string? _codexSelectedId;
    private bool _codexGuided;
    private int _codexGuideIndex;
    private int _codexManualPage;
    private BotDifficulty _menuDifficulty = BotDifficulty.Normal;

    private double _accumulator;
    private double _statusTimer;
    private string _statusMessage = "Left-click units to select. Right-click to move/gather/attack.";
    private long _lastRejectedCommands;
    private bool _paused;
    private bool _outcomeSoundPlayed;
    private bool _autoPlayPlayer0;
    private bool _autoPlayBeforeAiOnly;
    private bool _aiOnlyMatch;
    private bool _attackMovePending;
    private bool _patrolPending;
    private bool _pendingSurvey;
    private string? _pendingWarpUnitTypeId;
    private int? _pendingIntegrateCasterId;
    private int? _pendingDecampBuildingId;
    private int? _pendingAbilityCasterId;
    private string? _pendingAbilityId;
    private int _speedMultiplier = 1;
    private int? _selectedPrimaryBuildingId;
    private readonly HashSet<int> _selectedBuildingIds = new();
    private int? _selectedBuildingId
    {
        get => _selectedPrimaryBuildingId;
        set
        {
            _selectedPrimaryBuildingId = value;
            _selectedBuildingIds.Clear();
            if (value is int buildingId)
            {
                _selectedBuildingIds.Add(buildingId);
            }
        }
    }
    private int? _selectedNodeId;
    private int? _selectedEnemyUnitId;
    private int? _selectedEnemyBuildingId;
    private string? _pendingBuildTypeId;
    private Vector2 _mousePosition;
    private bool _dragSelecting;
    private Vector2 _dragStartScreen;
    private Vector2 _dragCurrentScreen;
    private bool _cameraDragging;
    private Vector2 _lastDragScreen;
    private bool _draggingMinimap;
    private ImageTexture? _minimapTexture;
    private int _minimapTextureTick = -1;
    private TerrainField? _minimapTopographicField;
    private byte[]? _minimapBasePixels;
    private int _minimapBaseWidth;
    private int _minimapBaseHeight;
    private MultiMesh? _minimapDotMultiMesh;
    private Texture2D? _minimapDotTexture;
    private Mesh? _minimapDotMesh;
    private int _minimapDotCapacity;
    private int _minimapDotTick = -1;
    private MatchSimulation? _minimapDotMatch;
    private Rect2 _minimapDotRect;
    private int? _minimapLastViewer;
    private readonly Dictionary<int, (Vec2 Position, float Height)> _overlayUnitGroundCache = new();
    private readonly Dictionary<string, (float Radius, float HeadTop)> _unitOverlayMetricCache = new(StringComparer.Ordinal);
    private MatchSimulation? _unitOverlayCacheMatch;
    private MultiMesh? _projectileOverlayMultiMesh;
    private int _projectileOverlayCapacity;
    private readonly HashSet<int> _visibleEnemyUnitsScratch = new();
    private readonly HashSet<int> _visibleEnemyBuildingsScratch = new();
    private MatchObservation? _visibleEnemyObservation;
    private MatchSimulation? _visibleEnemyMatch;
    private bool _overlayDirty = true;
    private bool _lastOverlayVisible;
    private int _lastOverlayTick = -1;
    private MatchSimulation? _lastOverlayMatch;
    private MatchObservation? _lastOverlayObservation;
    private Vec2 _lastOverlayCameraCenter;
    private float _lastOverlayCellSize;
    private float _lastOverlayYaw;
    private bool[]? _minimapVisibilityScratch;
    private const float TiltProjection = 0.57735027f;
    private float _cellSize = 26f;
    private Vec2 _cameraCenter = new(20f, 12f);

    public override void _Ready()
    {
        var dataRoot = FindDataRoot();
        _dataRoot = dataRoot;
        _assetsRoot = Path.Combine(dataRoot, "assets");
        PreScanEditorArguments(OS.GetCmdlineUserArgs());
        _baseLibrary = MatchLibrary.LoadFromDataRoot(dataRoot);
        _library = _baseLibrary;
        _codexCatalog = TechTreeCatalog.Build(_library.Catalog);
        _campaignCatalog = CampaignCatalog.LoadFromDataRoot(dataRoot, _library.Catalog, _library);
        try
        {
            _coopCampaignCatalog = CoopCampaignCatalog.LoadFromDataRoot(dataRoot, _library.Catalog, _library);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Co-op campaign load failed: {exception.Message}");
            _coopCampaignCatalog = null;
        }

        _campaignProgressPath = ProjectSettings.GlobalizePath("user://campaign_progress.json");
        _coopCampaignProgressPath = ProjectSettings.GlobalizePath("user://coop_campaign_progress.json");
        _workshopInstallRoot = ProjectSettings.GlobalizePath("user://campaigns");
        try { Directory.CreateDirectory(_workshopInstallRoot); } catch { }
        _replaysDirectory = ProjectSettings.GlobalizePath("user://replays");
        _showcaseReplaysDirectory = Path.Combine(dataRoot, "replays");
        _savesDirectory = ProjectSettings.GlobalizePath("user://saves");
        try
        {
            Directory.CreateDirectory(_replaysDirectory);
            Directory.CreateDirectory(_savesDirectory);
        }
        catch
        {
            // Directory creation is retried when opening the replay/save browsers.
        }

        try
        {
            _campaignProgress = CampaignProgressStore.Load(_campaignProgressPath);
        }
        catch
        {
            _campaignProgress = new CampaignProgress();
        }

        try
        {
            _coopCampaignProgress = CampaignProgressStore.Load(_coopCampaignProgressPath);
        }
        catch
        {
            _coopCampaignProgress = new CampaignProgress();
        }

        if (_campaignCatalog is not null &&
            _campaignProgress.LastSelectedMissionId is string lastCampaignMission)
        {
            for (var i = 0; i < _campaignCatalog.Missions.Count; i++)
            {
                if (_campaignCatalog.Missions[i].Id == lastCampaignMission)
                {
                    _selectedCampaignIndex = i;
                    break;
                }
            }
        }
        _table = MovementTable.LoadFromFile(Path.Combine(dataRoot, "terrain", "movement_classes.json"));
        if (_baseLibrary is not null)
        {
            try
            {
                _library = _baseLibrary.LoadCustomMapsFromDirectory(_customMapsDir, _table);
            }
            catch (Exception exception)
            {
                GD.PrintErr($"Custom map load failed: {exception.Message}");
                _library = _baseLibrary;
            }
        }
        _settings = MovementSettings.LoadFromFile(Path.Combine(dataRoot, "movement", "crowd_settings.json"));
        LoadHotkeySettings(dataRoot);
        LoadAccessibilitySettings();
        LoadPortraitManifest();
        RefreshWorkshopCampaigns();
        _world = new WorldView3D(PlayerPalette);
        _world.SetAssetRoot(_assetsRoot);
        AddChild(_world);
        _world.EnsureCreated();
        _world.SetWorldVisible(false);
        if (DisplayServer.GetName() != "headless")
        {
            _audio = new AudioService(_assetsRoot);
            AddChild(_audio);
            _audio.StartMusic();
        }

        _gameFonts = GameFonts.Load(_assetsRoot);
        _updates = new UpdateCoordinator(OS.GetExecutablePath());
        InitializeUiViews();
        InitializeMultiplayer();

        var arguments = OS.GetCmdlineUserArgs();
        var advanceTicks = 0;
        var directStart = false;
        var explicitSetup = false;
        var campaignStart = false;
        var verifyInput = false;
        var verifySettings = false;
        var verifyAssets = false;
        var verifyCampaign = false;
        var verifyPerformance = false;
        var verifyUi = false;
        var verifyUpdates = false;
        var verifyCodex = false;
        var settingsStart = false;
        var tutorialStart = false;
        string? codexArgument = null;
        var lobbyStart = false;
        var campaignHubStart = false;
        string? replayArgument = null;
        string? replayPerspectiveArgument = null;
        var replayBrowserStart = false;
        string? saveArgument = null;
        string? loadArgument = null;
        var saveBrowserStart = false;
        var verifySaves = false;
        var multiplayerStart = false;
        var verifyMultiplayer = false;
        var coopCampaignStart = false;
        var verifyCoopCampaign = false;
        var verifyCinematic = false;
        var verifyStory = false;
        var verifyWitness = false;
        var verifyLivingHearthline = false;
        foreach (var argument in arguments)
        {
            if (argument is "--autoplay" or "--quickstart")
            {
                directStart = true;
                if (argument == "--autoplay")
                {
                    _autoPlayPlayer0 = true;
                }
            }
            else if (argument == "--1v2")
            {
                _menuMode = SkirmishMode.OneVsTwo;
                _menuTeamAiCount = 2;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument.StartsWith("--1v", StringComparison.Ordinal) &&
                     int.TryParse(argument["--1v".Length..], out var oneVsManyAiCount) &&
                     oneVsManyAiCount is >= 1 and <= 8)
            {
                _menuTeamAiCount = oneVsManyAiCount;
                _menuMode = oneVsManyAiCount == 2
                    ? SkirmishMode.OneVsTwo
                    : SkirmishMode.OneVsMany;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument.StartsWith("--team=", StringComparison.Ordinal) &&
                     int.TryParse(argument["--team=".Length..], out var teamAiCount) &&
                     teamAiCount is >= 1 and <= 8)
            {
                _menuTeamAiCount = teamAiCount;
                _menuMode = SkirmishMode.OneVsMany;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument is "--ai-vs-ai" or "--aivsai" or "--ai-only")
            {
                _menuMode = SkirmishMode.AiVsAi;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument.StartsWith("--ai-vs-ai=", StringComparison.Ordinal) &&
                     int.TryParse(argument["--ai-vs-ai=".Length..], out var aiVsAiCount) &&
                     aiVsAiCount is >= SkirmishPresets.MinAiVsAiCount and <= SkirmishPresets.MaxAiVsAiCount)
            {
                _menuMode = SkirmishMode.AiVsAi;
                _menuAiVsAiCount = aiVsAiCount;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument is "--experiment" or "--sandbox")
            {
                _menuMode = SkirmishMode.Experiment;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument == "--ffa" ||
                     argument.StartsWith("--ffa=", StringComparison.Ordinal))
            {
                _menuMode = SkirmishMode.FreeForAll;
                if (argument.StartsWith("--ffa=", StringComparison.Ordinal) &&
                    int.TryParse(argument["--ffa=".Length..], out var aiCount))
                {
                    _menuFfaAiCount = Math.Clamp(aiCount, 2, 8);
                }

                directStart = true;
                explicitSetup = true;
            }
            else if (argument.StartsWith("--race=", StringComparison.Ordinal))
            {
                var raceId = argument["--race=".Length..].ToLowerInvariant();
                var index = Array.IndexOf(RaceOrder, raceId);
                if (index >= 0)
                {
                    _menuHumanRaceIndex = index;
                    explicitSetup = true;
                }
            }
            else if (argument.StartsWith("--ai-race=", StringComparison.Ordinal))
            {
                var raceId = argument["--ai-race=".Length..].ToLowerInvariant();
                var index = Array.IndexOf(RaceOrder, raceId);
                if (index >= 0)
                {
                    _menuFirstAiRaceIndex = index;
                    explicitSetup = true;
                }
            }
            else if (argument.StartsWith("--map=", StringComparison.Ordinal))
            {
                var scenarioId = argument["--map=".Length..];
                if (_library.Scenarios.Any(scenario => scenario.Id == scenarioId))
                {
                    _menuScenarioId = scenarioId;
                    explicitSetup = true;
                }
            }
            else if (argument.StartsWith("--campaign=", StringComparison.Ordinal))
            {
                var target = argument["--campaign=".Length..];
                int index = -1;
                if (_campaignCatalog is not null)
                {
                    index = _campaignCatalog.Missions
                        .Select((mission, i) => (mission, i))
                        .Where(pair => pair.mission.Id == target)
                        .Select(pair => pair.i)
                        .DefaultIfEmpty(int.TryParse(target, out var parsedIndex) ? parsedIndex : -1)
                        .First();
                }

                if (index >= 0)
                {
                    _selectedCampaignIndex = index;
                    campaignStart = true;
                    directStart = true;
                }
            }
            else if (argument.StartsWith("--difficulty=", StringComparison.Ordinal))
            {
                _menuDifficulty = ParseMenuDifficulty(argument["--difficulty=".Length..]);
                Array.Fill(_menuAiDifficulties, _menuDifficulty);
                explicitSetup = true;
                directStart = true;
            }
            else if (argument.StartsWith("--speed=", StringComparison.Ordinal) &&
                     int.TryParse(argument["--speed=".Length..], out var speed) && speed is 1 or 2 or 4)
            {
                _speedMultiplier = speed;
            }
            else if (argument.StartsWith("--advance=", StringComparison.Ordinal) &&
                     int.TryParse(argument["--advance=".Length..], out var ticks) && ticks > 0)
            {
                advanceTicks = ticks;
                directStart = true;
            }
            else if (argument.StartsWith("--replay-perspective=", StringComparison.Ordinal))
            {
                replayPerspectiveArgument = argument["--replay-perspective=".Length..];
            }
            else if (argument.StartsWith("--replay=", StringComparison.Ordinal))
            {
                replayArgument = argument["--replay=".Length..];
                directStart = true;
                explicitSetup = true;
            }
            else if (argument == "--replays")
            {
                replayBrowserStart = true;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument.StartsWith("--save=", StringComparison.Ordinal))
            {
                saveArgument = argument["--save=".Length..];
            }
            else if (argument.StartsWith("--load=", StringComparison.Ordinal))
            {
                loadArgument = argument["--load=".Length..];
                directStart = true;
                explicitSetup = true;
            }
            else if (argument == "--saves")
            {
                saveBrowserStart = true;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument == "--verify-saves")
            {
                verifySaves = true;
                directStart = true;
            }
            else if (argument == "--verify-input")
            {
                verifyInput = true;
                directStart = true;
            }
            else if (argument is "--settings" or "--hotkeys")
            {
                settingsStart = true;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument is "--tutorial" or "--help-guide")
            {
                tutorialStart = true;
                directStart = true;
                explicitSetup = true;
            }
            else if (argument == "--codex")
            {
                codexArgument = string.Empty;
            }
            else if (argument.StartsWith("--codex=", StringComparison.Ordinal))
            {
                codexArgument = argument["--codex=".Length..];
            }
            else if (argument == "--verify-codex")
            {
                verifyCodex = true;
            }
            else if (argument is "--lobby" or "--skirmish-lobby")
            {
                lobbyStart = true;
            }
            else if (argument is "--campaign-menu" or "--campaign-hub")
            {
                campaignHubStart = true;
            }
            else if (argument == "--multiplayer")
            {
                multiplayerStart = true;
            }
            else if (argument == "--verify-multiplayer")
            {
                verifyMultiplayer = true;
            }
            else if (argument == "--coop-campaign")
            {
                coopCampaignStart = true;
            }
            else if (argument == "--verify-coop-campaign")
            {
                verifyCoopCampaign = true;
            }
            else if (argument == "--verify-settings")
            {
                verifySettings = true;
                directStart = true;
            }
            else if (argument == "--verify-assets")
            {
                verifyAssets = true;
                directStart = true;
            }
            else if (argument == "--verify-campaign")
            {
                verifyCampaign = true;
                directStart = true;
            }
            else if (argument == "--verify-performance")
            {
                verifyPerformance = true;
                directStart = true;
            }
            else if (argument == "--verify-ui")
            {
                verifyUi = true;
                directStart = true;
            }
            else if (argument == "--verify-updates")
            {
                verifyUpdates = true;
                directStart = true;
            }
            else if (argument == "--verify-cinematic")
            {
                verifyCinematic = true;
                directStart = true;
            }
            else if (argument == "--verify-story")
            {
                verifyStory = true;
                directStart = true;
            }
            else if (argument == "--verify-witness")
            {
                verifyWitness = true;
                directStart = true;
            }
            else if (argument == "--verify-living-hearthline")
            {
                verifyLivingHearthline = true;
                directStart = true;
            }
            else if (argument == "--editor")
            {
                _editorOpenRequested = true;
                _editorOpenArgument = null;
            }
            else if (argument.StartsWith("--editor=", StringComparison.Ordinal))
            {
                _editorOpenRequested = true;
                var editorTarget = argument["--editor=".Length..];
                _editorOpenArgument = string.IsNullOrWhiteSpace(editorTarget) ? null : editorTarget;
            }
            else if (argument == "--editor-bridge")
            {
                _editorBridgeRequested = true;
                _editorBridgeRequestedPort = -1;
            }
            else if (argument.StartsWith("--editor-bridge=", StringComparison.Ordinal))
            {
                _editorBridgeRequested = true;
                if (int.TryParse(argument["--editor-bridge=".Length..], out var requestedBridgePort))
                {
                    _editorBridgeRequestedPort = Math.Clamp(requestedBridgePort, 0, 65535);
                }
                else
                {
                    _editorBridgeRequestedPort = -1;
                }
            }
            else if (argument == "--verify-editor")
            {
                _verifyEditor = true;
            }
            else if (argument.StartsWith("--custom-maps-dir=", StringComparison.Ordinal))
            {
                var customDir = argument["--custom-maps-dir=".Length..];
                if (!string.IsNullOrWhiteSpace(customDir))
                {
                    _customMapsDir = Path.GetFullPath(customDir);
                    try { Directory.CreateDirectory(_customMapsDir); } catch { }
                }
            }
            else if (argument == "--performance-overlay")
            {
                _showPerformanceOverlay = true;
            }
            else if (argument == "--render-benchmark" ||
                     argument.StartsWith("--render-benchmark=", StringComparison.Ordinal))
            {
                _renderBenchmark = true;
                _renderBenchmarkUnits = 420;
                if (argument.StartsWith("--render-benchmark=", StringComparison.Ordinal) &&
                    int.TryParse(argument["--render-benchmark=".Length..], out var benchmarkUnits))
                {
                    _renderBenchmarkUnits = Math.Clamp(benchmarkUnits, 1, 900);
                }

                directStart = true;
            }
            else if (argument.StartsWith("--screenshot=", StringComparison.Ordinal))
            {
                _screenshotPath = argument["--screenshot=".Length..];
            }
            else if (argument.StartsWith("--screenshot-delay=", StringComparison.Ordinal) &&
                     int.TryParse(argument["--screenshot-delay=".Length..], out var screenshotDelay))
            {
                _screenshotDelayFrames = Math.Clamp(screenshotDelay, 1, 600);
            }
            else if (argument.StartsWith("--screenshot-wait=", StringComparison.Ordinal) &&
                     double.TryParse(argument["--screenshot-wait=".Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var screenshotWait))
            {
                _screenshotWaitSeconds = Math.Clamp(screenshotWait, 0.0, 60.0);
            }
            else if (argument == "--screenshot-skip-story")
            {
                _screenshotSkipStory = true;
            }
            else if (argument.StartsWith("--render-units=", StringComparison.Ordinal))
            {
                _renderUnitsDir = argument["--render-units=".Length..];
            }
            else if (argument.StartsWith("--ui-scale=", StringComparison.Ordinal) &&
                     int.TryParse(argument["--ui-scale=".Length..], out var uiScalePercent))
            {
                _accessibilitySettings = _accessibilitySettings with
                {
                    UiScale = AccessibilitySettings.ClampUiScale(uiScalePercent / 100f)
                };
            }
            else if (argument == "--high-contrast")
            {
                _accessibilitySettings = _accessibilitySettings with { HighContrast = true };
            }
            else if (argument == "--no-command-log")
            {
                _accessibilitySettings = _accessibilitySettings with { ShowCommandLog = false };
            }
        }

        ApplyAccessibilitySettings(resizeWindow: true, save: false);
        EnsureMenuScenario();
        if (_verifyEditor)
        {
            RunEditorSelfTest();
            return;
        }

        if (_editorOpenRequested || _editorBridgeRequested)
        {
            OpenMapEditor(_editorOpenRequested ? _editorOpenArgument : null, blank: _editorOpenRequested && string.IsNullOrWhiteSpace(_editorOpenArgument));
            if (_editorBridgeRequested)
            {
                StartEditorBridge();
            }

            GD.Print($"Vibecraft editor: ok map={_editorSession?.Document.Id ?? "none"} screen={_screen}");
            return;
        }

        if (verifyUpdates)
        {
            RunUpdateSelfTest();
            return;
        }

        if (verifyCodex)
        {
            RunCodexSelfTest();
            return;
        }

        if (codexArgument is not null)
        {
            OpenCodexFromArgument(codexArgument);
            PrintCodexOpenState("codex");
            return;
        }

        if (tutorialStart)
        {
            _codexTab = CodexTab.Manual;
            _codexManualPage = 0;
            OpenCodexScreen();
            GD.Print(
                $"Vibecraft tutorial: ok page={_codexManualPage + 1}/{TutorialPages.Length} " +
                $"title=\"{TutorialPages[_codexManualPage].Title}\"");
            return;
        }

        if (settingsStart)
        {
            OpenSettingsScreen();
            var issueCount = _hotkeyProfile is not null && _hotkeyCatalog is not null
                ? HotkeyProfileValidator.Validate(_hotkeyProfile, _hotkeyCatalog).Count
                : 0;
            GD.Print(
                $"Vibecraft settings: profile={_hotkeyProfile?.Name ?? "none"} " +
                $"actions={_hotkeyCatalog?.Count ?? 0} issues={issueCount}");
            return;
        }

        if (lobbyStart)
        {
            OpenSkirmishLobby();
            GD.Print("Vibecraft lobby: ok");
            return;
        }

        if (campaignHubStart)
        {
            OpenCampaignHub();
            GD.Print("Vibecraft campaign menu: ok");
            return;
        }

        if (multiplayerStart)
        {
            OpenMultiplayerLobby();
            GD.Print($"Vibecraft multiplayer: ok device={_deviceIdentity?.ShortId}");
            return;
        }

        if (verifyMultiplayer)
        {
            RunMultiplayerSelfTest();
            return;
        }

        if (coopCampaignStart)
        {
            OpenCoopCampaignHub();
            var missionCount = _coopCampaignCatalog?.Missions.Count ?? 0;
            var actCount = _coopCampaignCatalog?.Missions
                .Select(mission => mission.ActLabel)
                .Where(act => !string.IsNullOrWhiteSpace(act))
                .Distinct(StringComparer.Ordinal)
                .Count() ?? 0;
            GD.Print($"Vibecraft coop-campaign: ok missions={missionCount} acts={actCount}");
            return;
        }

        if (verifyCoopCampaign)
        {
            RunCoopCampaignSelfTest();
            return;
        }

        if (loadArgument is not null)
        {
            var savePath = ResolveSaveArgument(loadArgument);
            var loadError = string.Empty;
            if (savePath is not null && TryLoadSaveGame(savePath, out loadError))
            {
                var savedTick = _match?.Tick ?? 0;
                for (var i = 0; i < advanceTicks && _screen == ScreenMode.Battle && !IsBattleDecided(); i++)
                {
                    AdvanceOneTick();
                }

                if (verifySaves)
                {
                    RunSaveSelfTest();
                }

                if (!string.IsNullOrWhiteSpace(saveArgument) && _match is not null)
                {
                    if (SaveGameToPath(saveArgument, out var savedDoc, out var saveError))
                    {
                        GD.Print(
                            $"Vibecraft save: ok path={Path.GetFullPath(saveArgument)} title=\"{savedDoc!.Metadata.Title}\" " +
                            $"tick={savedDoc.Metadata.Tick} hash={savedDoc.Metadata.DeterminismHash} " +
                            $"commands={savedDoc.Replay.Commands.Length} checkpoints={savedDoc.Replay.Checkpoints.Length} " +
                            $"observations={savedDoc.Replay.Observations.Length}");
                    }
                    else
                    {
                        GD.Print($"Vibecraft save: error - {saveError}");
                    }
                }

                if (_match is not null)
                {
                    GD.Print(
                        $"Vibecraft load: ok savedTick={savedTick} tick={_match.Tick} " +
                        $"hash={_match.DeterminismHash()} mode={(string.IsNullOrWhiteSpace(_activeCampaignMission?.Id) ? "skirmish" : "campaign")} " +
                        $"campaign={_activeCampaignMission?.Id ?? "none"} players={_match.Players.Count} units={_match.Units.Count} " +
                        $"commands={_activeRecorder?.CommandCount ?? 0}");
                }

                return;
            }

            GD.Print("Vibecraft load: error - " + (savePath is null
                ? $"Save file not found: {loadArgument}"
                : loadError));
            return;
        }

        if (saveBrowserStart)
        {
            _overlayReturnToTitle = true;
            OpenSaveBrowser();
            GD.Print(_saveError.Length > 0
                ? "Vibecraft saves: error - " + _saveError
                : $"Vibecraft saves: {_saveEntries.Count} saved game(s) ready");
            return;
        }

        if (replayArgument is not null || replayBrowserStart)
        {
            if (replayArgument is not null)
            {
                var replayPath = ResolveReplayArgument(replayArgument);
                if (replayPath is not null && LoadReplayViewer(replayPath))
                {
                    if (replayPerspectiveArgument is not null)
                    {
                        if (int.TryParse(replayPerspectiveArgument, out var perspectivePlayerId) &&
                            _replayDocument?.Players.Any(player => player.PlayerId == perspectivePlayerId) == true)
                        {
                            SetReplayPerspective(perspectivePlayerId);
                        }
                        else if (string.Equals(replayPerspectiveArgument, "all", StringComparison.OrdinalIgnoreCase))
                        {
                            SetReplayPerspective(null);
                        }
                    }

                    if (advanceTicks > 0 && _replayPlayer is not null)
                    {
                        SeekReplay(advanceTicks, playCue: false);
                    }

                    if (_replayPlayer is not null && _replayDocument is not null)
                    {
                        GD.Print(
                            $"Vibecraft replay: {Path.GetFileName(replayPath)} title=\"{_replayDocument.Metadata.Title}\" " +
                            $"tick={_replayPlayer.CurrentTick}/{_replayPlayer.TotalTicks} " +
                            $"outcome={_replayDocument.Metadata.Outcome} " +
                            $"verified={_replayVerification?.Ok == true} " +
                            $"perspective={(_replayPerspectivePlayerId is int perspectiveId ? "P" + perspectiveId : "all")} " +
                            $"commands={_replayDocument.Commands.Length} checkpoints={_replayDocument.Checkpoints.Length} " +
                            $"observations={_replayDocument.Observations.Length} events={_replayEvents.Count}");
                    }

                    return;
                }

                _replayError = replayPath is null
                    ? $"Replay file not found: {replayArgument}"
                    : _replayError;
            }

            OpenReplayBrowser();
            GD.Print(_replayError.Length > 0
                ? "Vibecraft replays: error - " + _replayError
                : $"Vibecraft replays: {_replayEntries.Count} saved replay(s) ready");
            return;
        }

        if (directStart)
        {
            if (campaignStart)
            {
                StartCampaignMission(_selectedCampaignIndex, allowLocked: true);
            }
            else if (explicitSetup)
            {
                StartSelectedSkirmish();
            }
            else
            {
                StartDefaultQuickMatch();
            }

            if (_screen == ScreenMode.Battle)
            {
                for (var i = 0; i < advanceTicks && _screen == ScreenMode.Battle && !IsBattleDecided(); i++)
                {
                    AdvanceOneTick();
                }

                if (_aiOnlyMatch && _match is not null)
                {
                    ShowStatus("AI vs AI: all commanders are bots. Tab takes manual control.", 4.0);
                }
                else if (_autoPlayPlayer0 && _match is not null)
                {
                    ShowStatus("Auto-play enabled: AI controls all slots.", 4.0);
                }

                if (verifyInput)
                {
                    RunInputSelfTest();
                }

                if (verifySettings)
                {
                    RunSettingsSelfTest();
                }

                if (verifyAssets)
                {
                    RunAssetSelfTest();
                }

                if (verifyCampaign)
                {
                    RunCampaignSelfTest();
                }

                if (verifyPerformance)
                {
                    RunPerformanceSelfTest();
                }

                if (verifyUi)
                {
                    RunUiSelfTest();
                }

                if (verifyCinematic)
                {
                    RunCinematicSelfTest();
                }

                if (verifyStory)
                {
                    RunStorySelfTest();
                }

                if (verifyWitness)
                {
                    RunWitnessSelfTest();
                }

                if (verifyLivingHearthline)
                {
                    RunLivingHearthlineSelfTest();
                }

                if (verifySaves)
                {
                    RunSaveSelfTest();
                }

                if (!string.IsNullOrWhiteSpace(saveArgument) && _match is not null)
                {
                    if (SaveGameToPath(saveArgument, out var savedDoc, out var saveError))
                    {
                        GD.Print(
                            $"Vibecraft save: ok path={Path.GetFullPath(saveArgument)} title=\"{savedDoc!.Metadata.Title}\" " +
                            $"tick={savedDoc.Metadata.Tick} hash={savedDoc.Metadata.DeterminismHash} " +
                            $"commands={savedDoc.Replay.Commands.Length} checkpoints={savedDoc.Replay.Checkpoints.Length} " +
                            $"observations={savedDoc.Replay.Observations.Length}");
                    }
                    else
                    {
                        GD.Print($"Vibecraft save: error - {saveError}");
                    }
                }

                _lastObservation = _match?.Observe(_localPlayerId);
                BuildHudButtons();
                GetWindow().Title = _match?.IsSandbox == true
                    ? $"Vibecraft - Experiment Mode - {_match!.Scenario.Name}"
                    : _aiOnlyMatch && _match is not null
                        ? $"Vibecraft - AI vs AI - {_match.Scenario.Name}"
                        : $"Vibecraft - {_match!.Scenario.Name} (POC skirmish demo)";
                var match = _match!;
                GD.Print(
                    $"Vibecraft demo: {match.Units.Count} units, {match.Nodes.Count} nodes, " +
                    $"{match.Players.Count} players on {match.Grid.Width}x{match.Grid.Height} map ({match.Catalog.TickRate} Hz)");
                if (_renderBenchmark && _match is not null)
                {
                    SetupRenderBenchmark(_match);
                }
            }
            else
            {
                OpenSkirmishLobby();
                GD.Print("Vibecraft demo: skirmish setup error - " + _menuError);
            }
        }
        else
        {
            OpenTitleScreen();
            GD.Print("Vibecraft demo: title screen ready (no networking; local PvE)");
        }
    }

    public override void _ExitTree()
    {
        _editorBridge?.Dispose();
        _editorBridge = null;
        _updates?.Dispose();
        ShutdownMultiplayer();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (!_captureToolStarted)
        {
            if (!string.IsNullOrWhiteSpace(_screenshotPath))
            {
                _captureToolStarted = true;
                RunScreenshotCapture(_screenshotPath, _screenshotDelayFrames, _screenshotWaitSeconds);
            }
            else if (!string.IsNullOrWhiteSpace(_renderUnitsDir))
            {
                _captureToolStarted = true;
                RunUnitRenderMode(_renderUnitsDir);
            }
        }

        _mousePosition = GetViewport().GetMousePosition();
        PollUpdates();
        PollMultiplayer(delta);
        ProcessMapEditor(delta);
        UpdateCinematicState(delta);
        UpdateScreenViews();
        UpdateEditorPlaytestDebuggerOverlay();
        if (_screen == ScreenMode.MapEditor)
        {
            return;
        }

        if (_screen is ScreenMode.Title or ScreenMode.Menu or ScreenMode.Campaign or ScreenMode.CommandDeck or ScreenMode.Multiplayer or ScreenMode.CoopCampaign or ScreenMode.Results)
        {
            return;
        }

        if (_screen is ScreenMode.Replays or ScreenMode.Saves or ScreenMode.Settings or ScreenMode.Codex)
        {
            return;
        }

        if (_match is null || _content is null)
        {
            return;
        }

        var performanceScope = ClientTimingScope.Start();
        RotateCamera(delta);
        PanCamera(delta);
        if (_statusTimer > 0)
        {
            _statusTimer = Math.Max(0, _statusTimer - delta);
            if (_statusTimer <= 0)
            {
                _statusMessage = "Ready.";
                _hudNeedsRefresh = true;
            }
        }

        if (_replayPlayer is not null)
        {
            if (!_replayPaused && !_replayPlayer.IsAtEnd)
            {
                var replayDt = 1.0 / _match.Catalog.TickRate;
                _replayAccumulator += delta * _replaySpeed;
                var replaySteps = 0;
                while (_replayAccumulator >= replayDt && replaySteps < 16 && !_replayPlayer.IsAtEnd)
                {
                    StepReplayTick();
                    _replayAccumulator -= replayDt;
                    replaySteps++;
                }

                if (_replayAccumulator > replayDt * 4)
                {
                    _replayAccumulator = 0;
                }

                if (_replayPlayer.IsAtEnd)
                {
                    _replayPaused = true;
                    _replayAccumulator = 0;
                }
            }

            _match = _replayPlayer.Simulation;
            _lastObservation = _match.ObserveSpectator();
            _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, delta);
            BuildReplayViewerButtons();
            RequestRedraw();
            _performanceTracker.AddFrame(delta, performanceScope.ElapsedMs);
            return;
        }

        if (IsOnlineMatch)
        {
            StepOnlineBattle(delta);
            if (_screen == ScreenMode.Battle)
            {
                TryShowMissionResults();
            }

            if (_screen == ScreenMode.Results)
            {
                RequestRedraw();
                _performanceTracker.AddFrame(delta, performanceScope.ElapsedMs);
                return;
            }

            PruneSelection();
            _lastObservation = _match!.Observe(_localPlayerId);
            UpdateMatchAlerts();
            UpdateProjectileAudio();
            _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, delta);
            BuildHudButtons();
            UpdateBattleHudView();
            RequestRedraw();
            _performanceTracker.AddFrame(delta, performanceScope.ElapsedMs);
            return;
        }

        if (!_paused && !IsBattleDecided())
        {
            var fixedDt = 1.0 / _match.Catalog.TickRate;
            var playSpeed = _isEditorPlaytest ? _editorPlaytestSpeed : _speedMultiplier;
            _accumulator += delta * playSpeed;
            var steps = 0;
            while (_accumulator >= fixedDt && steps < 16 && !IsBattleDecided())
            {
                AdvanceOneTick();
                _accumulator -= fixedDt;
                steps++;
            }

            if (_accumulator > fixedDt * 4)
            {
                _accumulator = 0;
            }
        }

        if (_screen == ScreenMode.Results)
        {
            RequestRedraw();
            _performanceTracker.AddFrame(delta, performanceScope.ElapsedMs);
            return;
        }

        var observationChanged = _lastObservation is null ||
                                 !ReferenceEquals(_observedMatch, _match) ||
                                 _lastObservedTick != _match.Tick ||
                                 _lastObservedPlayerId != _localPlayerId;
        if (observationChanged)
        {
            PruneSelection();
            _lastObservation = _match.Observe(_localPlayerId);
            _observedMatch = _match;
            _lastObservedTick = _match.Tick;
            _lastObservedPlayerId = _localPlayerId;
            UpdateMatchAlerts();
            UpdateProjectileAudio();
        }

        PlayOutcomeSoundIfNeeded();
        if (TryShowMissionResults())
        {
            RequestRedraw();
            _performanceTracker.AddFrame(delta, performanceScope.ElapsedMs);
            return;
        }

        _world?.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, delta);
        if (observationChanged || _hudNeedsRefresh)
        {
            _hudNeedsRefresh = false;
            BuildHudButtons();
            UpdateBattleHudView();
        }

        RequestRedraw();
        _performanceTracker.AddFrame(delta, performanceScope.ElapsedMs);
        RecordRenderBenchmarkFrame(delta, performanceScope.ElapsedMs);
    }

    private void RecordRenderBenchmarkFrame(double delta, double logicMs)
    {
        if (!_renderBenchmark)
        {
            return;
        }

        _renderBenchmarkFrames++;
        if (_renderBenchmarkFrames <= _renderBenchmarkWarmupFrames)
        {
            return;
        }

        _renderBenchmarkFrameMs.Add(delta * 1000.0);
        _renderBenchmarkLogicMsTotal += logicMs;
        if (_renderBenchmarkFrameMs.Count < _renderBenchmarkMeasureFrames)
        {
            return;
        }

        var samples = _renderBenchmarkFrameMs.Count;
        var sum = 0.0;
        for (var i = 0; i < samples; i++)
        {
            sum += _renderBenchmarkFrameMs[i];
        }

        var averageFrameMs = sum / samples;
        var averageFps = averageFrameMs > 0.0 ? 1000.0 / averageFrameMs : 0.0;
        var sorted = _renderBenchmarkFrameMs.OrderBy(value => value).ToArray();
        var p99Index = Math.Clamp((int)Math.Ceiling(0.99 * sorted.Length) - 1, 0, sorted.Length - 1);
        var p99FrameMs = sorted[p99Index];
        var averageLogicMs = _renderBenchmarkLogicMsTotal / samples;
        var drawCalls = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        var primitives = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        var liveUnits = _match?.Units.Count(unit => unit.IsAlive) ?? 0;
        var liveProjectiles = _match?.Projectiles.Count ?? 0;
        var passed = averageFps >= 60.0;
        GD.Print(
            $"Vibecraft render benchmark: {(passed ? "ok" : "FAILED")} samples={samples} avgFps={averageFps:0.0} " +
            $"frameAvgMs={averageFrameMs:0.00} frameP99Ms={p99FrameMs:0.00} logicAvgMs={averageLogicMs:0.00} " +
            $"liveUnits={liveUnits} liveProjectiles={liveProjectiles} drawCalls={drawCalls:0} primitives={primitives:0} " +
            $"targetFps=60");
        _renderBenchmark = false;
        _renderBenchmarkFrameMs.Clear();
        GetTree().Quit(passed ? 0 : 1);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        _hudNeedsRefresh = true;
        _overlayDirty = true;
        if (_screen == ScreenMode.Results)
        {
            if (@event is InputEventKey resultsKey && resultsKey.Pressed && !resultsKey.Echo)
            {
                HandleResultsKey(resultsKey);
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Title)
        {
            if (@event is InputEventKey titleKey && titleKey.Pressed && !titleKey.Echo &&
                titleKey.Keycode is Key.Enter or Key.KpEnter)
            {
                OpenSkirmishLobby();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Menu)
        {
            if (@event is InputEventKey menuKey && menuKey.Pressed && !menuKey.Echo)
            {
                if (menuKey.Keycode is Key.Enter or Key.KpEnter)
                {
                    StartSelectedSkirmish();
                    GetViewport().SetInputAsHandled();
                }
                else if (menuKey.Keycode == Key.Escape)
                {
                    OpenTitleScreen();
                    GetViewport().SetInputAsHandled();
                }
            }

            return;
        }

        if (_screen == ScreenMode.Campaign)
        {
            if (@event is InputEventKey campaignKey && campaignKey.Pressed && !campaignKey.Echo)
            {
                if (campaignKey.Keycode == Key.Escape)
                {
                    OpenTitleScreen();
                }
                else if (campaignKey.Keycode is Key.Enter or Key.KpEnter)
                {
                    StartCampaignMission(_selectedCampaignIndex);
                }

                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.CommandDeck)
        {
            if (@event is InputEventKey deckKey && deckKey.Pressed && !deckKey.Echo)
            {
                if (deckKey.Keycode == Key.Escape)
                {
                    CloseCommandDeck();
                }
                else if (deckKey.Keycode is Key.Enter or Key.KpEnter)
                {
                    LaunchFromCommandDeck();
                }

                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Multiplayer)
        {
            if (@event is InputEventKey multiplayerKey && multiplayerKey.Pressed && !multiplayerKey.Echo &&
                multiplayerKey.Keycode == Key.Escape)
            {
                OpenTitleScreen();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Replays)
        {
            if (@event is InputEventMouseButton replayMouse &&
                replayMouse.Pressed &&
                replayMouse.ButtonIndex == MouseButton.Left)
            {
                ClickButton(replayMouse.Position);
                GetViewport().SetInputAsHandled();
            }
            else if (@event is InputEventKey replayKey && replayKey.Pressed && !replayKey.Echo)
            {
                if (replayKey.Keycode == Key.Escape)
                {
                    ReturnToSkirmishMenu();
                }
                else if (replayKey.Keycode is Key.Enter or Key.KpEnter)
                {
                    WatchSelectedReplay();
                }
                else if (replayKey.Keycode == Key.R)
                {
                    RefreshReplayEntries();
                    _replayPage = 0;
                    _selectedReplayIndex = 0;
                    _replayError = string.Empty;
                    BuildReplayButtons();
                }

                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Saves)
        {
            if (@event is InputEventMouseButton saveMouse &&
                saveMouse.Pressed &&
                saveMouse.ButtonIndex == MouseButton.Left)
            {
                ClickButton(saveMouse.Position);
                GetViewport().SetInputAsHandled();
            }
            else if (@event is InputEventKey saveKey && saveKey.Pressed && !saveKey.Echo)
            {
                if (saveKey.Keycode == Key.Escape)
                {
                    ReturnFromSaveBrowser();
                }
                else if (saveKey.Keycode is Key.Enter or Key.KpEnter)
                {
                    LoadSelectedSaveGame();
                }
                else if (saveKey.Keycode == Key.R)
                {
                    RefreshSaveEntries();
                    _savePage = 0;
                    _selectedSaveIndex = 0;
                    _saveError = string.Empty;
                    BuildSaveButtons();
                }
                else if (saveKey.Keycode is Key.Up or Key.Left)
                {
                    MoveSaveSelection(-1);
                }
                else if (saveKey.Keycode is Key.Down or Key.Right)
                {
                    MoveSaveSelection(1);
                }

                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Settings)
        {
            if (_capturingHotkeyActionId is not null)
            {
                HandleHotkeyCaptureInput(@event);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (@event is InputEventMouseButton settingsMouse &&
                settingsMouse.Pressed &&
                settingsMouse.ButtonIndex == MouseButton.Left)
            {
                ClickButton(settingsMouse.Position);
                GetViewport().SetInputAsHandled();
            }
            else if (@event is InputEventKey settingsKey && settingsKey.Pressed && !settingsKey.Echo)
            {
                switch (settingsKey.Keycode)
                {
                    case Key.Escape:
                        ReturnToSkirmishMenu();
                        break;
                    case Key.Up:
                        MoveHotkeySelection(-1);
                        break;
                    case Key.Down:
                        MoveHotkeySelection(1);
                        break;
                    case Key.Pageup:
                        ChangeHotkeyPage(-1);
                        break;
                    case Key.Pagedown:
                        ChangeHotkeyPage(1);
                        break;
                    case Key.Enter:
                    case Key.KpEnter:
                        if (_hotkeyCatalog is not null &&
                            _selectedHotkeyIndex >= 0 &&
                            _selectedHotkeyIndex < _hotkeyCatalog.Actions.Count)
                        {
                            StartHotkeyCapture(_hotkeyCatalog.Actions[_selectedHotkeyIndex].Id, 0);
                        }
                        break;
                }

                BuildSettingsButtons();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.Codex)
        {
            if (@event is InputEventKey codexKey && codexKey.Pressed && !codexKey.Echo)
            {
                switch (codexKey.Keycode)
                {
                    case Key.Escape:
                        ReturnToSkirmishMenu();
                        break;
                    case Key.Left:
                    case Key.Pageup:
                        if (_codexTab == CodexTab.Manual)
                        {
                            SetCodexManualPage(_codexManualPage - 1);
                        }
                        else if (_codexTab == CodexTab.TechTrees && _codexGuided)
                        {
                            SetCodexGuideStep(_codexGuideIndex - 1);
                        }
                        break;
                    case Key.Right:
                    case Key.Pagedown:
                    case Key.Enter:
                    case Key.KpEnter:
                        if (_codexTab == CodexTab.Manual)
                        {
                            if (_codexManualPage >= TutorialPages.Length - 1)
                            {
                                ReturnToSkirmishMenu();
                            }
                            else
                            {
                                SetCodexManualPage(_codexManualPage + 1);
                            }
                        }
                        else if (_codexTab == CodexTab.TechTrees && _codexGuided)
                        {
                            var guideCount = _codexCatalog?.Races.TryGetValue(_codexRaceId, out var guideRace) == true ? guideRace.Guide.Count : 0;
                            if (_codexGuideIndex >= guideCount - 1)
                            {
                                SetCodexGuided(false);
                            }
                            else
                            {
                                SetCodexGuideStep(_codexGuideIndex + 1);
                            }
                        }
                        break;
                    default:
                        break;
                }

                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (_screen == ScreenMode.MapEditor)
        {
            HandleEditorInput(@event);
            return;
        }

        if (_match is null || _content is null)
        {
            return;
        }

        if (_replayPlayer is not null)
        {
            HandleReplayViewerInput(@event);
            return;
        }

        if (_gameMenuOpen)
        {
            if (@event is InputEventKey gameMenuKey && gameMenuKey.Pressed && !gameMenuKey.Echo)
            {
                HandleGameMenuKey(gameMenuKey);
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton overlayMouse &&
            overlayMouse.Pressed &&
            overlayMouse.ButtonIndex == MouseButton.Left &&
            TryHandleOverlayClick(overlayMouse.Position))
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_showStoryLog && @event is InputEventMouseButton logMouse && logMouse.Pressed)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_cinematicInputLocked &&
            @event is InputEventMouseButton lockedMouse)
        {
            if (lockedMouse.Pressed &&
                lockedMouse.ButtonIndex == MouseButton.Left &&
                TopBarRect.HasPoint(lockedMouse.Position) &&
                TryClickBattleButton(lockedMouse.Position))
            {
                GetViewport().SetInputAsHandled();
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (_cinematicInputLocked && @event is InputEventMouseMotion)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_draggingMinimap)
            {
                CenterCameraOnMinimap(motion.Position);
                GetViewport().SetInputAsHandled();
            }
            else if (_cameraDragging)
            {
                PanFromDrag(motion.Position);
                GetViewport().SetInputAsHandled();
            }
            else if (_dragSelecting)
            {
                _dragCurrentScreen = ClampToMapView(motion.Position);
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (@event is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left)
            {
                if (mouse.Pressed)
                {
                    HandleLeftPress(mouse.Position, mouse.ShiftPressed, mouse.CtrlPressed);
                }
                else
                {
                    HandleLeftRelease(mouse.Position, mouse.ShiftPressed);
                }

                GetViewport().SetInputAsHandled();
            }
            else if (mouse.ButtonIndex == MouseButton.Right && mouse.Pressed)
            {
                if (mouse.AltPressed && IsOnlineMatch && TrySendTacticalPing(mouse.Position))
                {
                }
                else if (mouse.AltPressed && TryHandleManualAttackPing(mouse.Position))
                {
                }
                else if (MinimapRect().HasPoint(mouse.Position))
                {
                    HandleMinimapRightClick(mouse.Position);
                }
                else if (IsBattlefieldScreenPoint(mouse.Position))
                {
                    HandleRightClick(mouse.Position);
                }

                GetViewport().SetInputAsHandled();
            }
            else if (mouse.ButtonIndex == MouseButton.Middle)
            {
                if (mouse.Pressed)
                {
                    _cameraDragging = true;
                    _lastDragScreen = mouse.Position;
                }
                else
                {
                    _cameraDragging = false;
                }

                GetViewport().SetInputAsHandled();
            }
            else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelUp &&
                     IsBattlefieldScreenPoint(mouse.Position))
            {
                ZoomAt(mouse.Position, 1.15f);
                GetViewport().SetInputAsHandled();
            }
            else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelDown &&
                     IsBattlefieldScreenPoint(mouse.Position))
            {
                ZoomAt(mouse.Position, 1f / 1.15f);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (IsOnlineMatch && _chatInputOpen && HandleOnlineKey(key))
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (TryHandleStoryKey(key))
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_cinematicInputLocked)
            {
                if (IsOnlineMatch &&
                    key.Keycode is Key.Enter or Key.KpEnter &&
                    HandleOnlineKey(key))
                {
                    GetViewport().SetInputAsHandled();
                    return;
                }

                if (IsCinematicAllowedSystemKey(key.Keycode))
                {
                    HandleKey(key);
                }

                GetViewport().SetInputAsHandled();
                return;
            }

            if (!TryHandleResolvedHotkey(key))
            {
                HandleKey(key);
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Draw()
    {
        if (_screen is ScreenMode.Title or ScreenMode.Menu or ScreenMode.Campaign or ScreenMode.CommandDeck or ScreenMode.Multiplayer or ScreenMode.CoopCampaign or ScreenMode.Replays or ScreenMode.Saves or ScreenMode.Settings or ScreenMode.Codex or ScreenMode.MapEditor or ScreenMode.Results)
        {
            return;
        }

        if (_match is null || _content is null)
        {
            return;
        }

        if (_replayPlayer is not null)
        {
            DrawReplayViewer();
            DrawPerformanceOverlay();
            return;
        }

        if (!_storyHudSuppressed)
        {
            DrawMinimap();
            DrawHud();
            DrawTriggerBanner();
            DrawCampaignOverlay();
        }

        DrawCommandErrorLog();
        DrawPerformanceOverlay();
        DrawMultiplayerBattleOverlay();
    }

    private void RequestRedraw()
    {
        QueueRedraw();
        if (_worldOverlayCanvas is null)
        {
            return;
        }

        if (_screen == ScreenMode.MapEditor)
        {
            _worldOverlayCanvas.QueueRedraw();
            return;
        }

        var overlayVisible = _worldOverlayCanvas.IsVisibleInTree();
        if (!overlayVisible)
        {
            _lastOverlayVisible = false;
            return;
        }

        var yaw = _world?.YawDegrees ?? 0f;
        var cameraMoved = _lastOverlayCameraCenter != _cameraCenter ||
                          !Mathf.IsEqualApprox(_lastOverlayCellSize, _cellSize) ||
                          !Mathf.IsEqualApprox(_lastOverlayYaw, yaw);
        var transient = _dragSelecting || _cameraDragging || _targetHint is not null || _minimapPings.Count > 0 ||
                        _pendingWarpUnitTypeId is not null || _pendingBuildTypeId is not null ||
                        _attackMovePending || _patrolPending || _pendingSurvey ||
                        _pendingDecampBuildingId is not null || _pendingIntegrateCasterId is not null ||
                        _pendingAbilityId is not null;
        var stateChanged = !ReferenceEquals(_lastOverlayMatch, _match) ||
                           !ReferenceEquals(_lastOverlayObservation, _lastObservation) ||
                           _lastOverlayTick != (_match?.Tick ?? -1);
        if (_overlayDirty || !_lastOverlayVisible || cameraMoved || transient || stateChanged)
        {
            _overlayDirty = false;
            _lastOverlayVisible = true;
            _lastOverlayMatch = _match;
            _lastOverlayObservation = _lastObservation;
            _lastOverlayTick = _match?.Tick ?? -1;
            _lastOverlayCameraCenter = _cameraCenter;
            _lastOverlayCellSize = _cellSize;
            _lastOverlayYaw = yaw;
            _worldOverlayCanvas.QueueRedraw();
        }
    }

    private void DrawWorldOverlays()
    {
        if (_screen == ScreenMode.MapEditor)
        {
            _overlayDrawSurface = _worldOverlayCanvas;
            try
            {
                DrawEditorOverlays();
            }
            finally
            {
                _overlayDrawSurface = null;
            }

            return;
        }

        if (_match is null || _content is null || _screen != ScreenMode.Battle || _replayPlayer is not null)
        {
            return;
        }

        if (_world?.ShouldSuppressWorldOverlays == true)
        {
            return;
        }

        _overlayDrawSurface = _worldOverlayCanvas;
        try
        {
            DrawBuildingOverlays();
            DrawRallyOverlays();
            DrawUnitOverlays();
            DrawNodeOverlays();
            DrawStandardOverlays();
            DrawProjectileOverlays();
            DrawCampaignRegions();
            DrawAttackPings();
            DrawTargetHint();
            DrawPlacementGhost();
            DrawSelectionBox();
        }
        finally
        {
            _overlayDrawSurface = null;
        }
    }

    private CanvasItem DrawSurface => _overlayDrawSurface ?? this;

    private new void DrawRect(
        Rect2 rect,
        Color color,
        bool filled = true,
        float width = -1f,
        bool antialiased = false) =>
        DrawSurface.DrawRect(rect, color, filled, width, antialiased);

    private new void DrawLine(
        Vector2 from,
        Vector2 to,
        Color color,
        float width = -1f,
        bool antialiased = false) =>
        DrawSurface.DrawLine(from, to, color, width, antialiased);

    private new void DrawMultiline(
        Vector2[] points,
        Color color,
        float width = -1f,
        bool antialiased = false) =>
        DrawSurface.DrawMultiline(points, color, width, antialiased);

    private new void DrawCircle(
        Vector2 position,
        float radius,
        Color color,
        bool filled = true,
        float width = -1f,
        bool antialiased = false) =>
        DrawSurface.DrawCircle(position, radius, color, filled, width, antialiased);

    private new void DrawArc(
        Vector2 center,
        float radius,
        float startAngle,
        float endAngle,
        int pointCount,
        Color color,
        float width = -1f,
        bool antialiased = false) =>
        DrawSurface.DrawArc(center, radius, startAngle, endAngle, pointCount, color, width, antialiased);

    private new void DrawPolyline(
        Vector2[] points,
        Color color,
        float width = -1f,
        bool antialiased = false) =>
        DrawSurface.DrawPolyline(points, color, width, antialiased);

    private new void DrawColoredPolygon(
        Vector2[] points,
        Color color,
        Vector2[]? uvs = null,
        Texture2D? texture = null) =>
        DrawSurface.DrawColoredPolygon(points, color, uvs, texture);

    private new void DrawTextureRect(
        Texture2D texture,
        Rect2 rect,
        bool tile,
        Color? modulate = null,
        bool transpose = false) =>
        DrawSurface.DrawTextureRect(texture, rect, tile, modulate, transpose);

    private void DrawString(
        Font font,
        Vector2 pos,
        string text,
        HorizontalAlignment alignment = HorizontalAlignment.Left,
        float width = -1f,
        int fontSize = 16,
        Color? modulate = null) =>
        DrawSurface.DrawString(font, pos, text, alignment, width, fontSize, modulate);

    private void SelectCampaignGroup(string groupId)
    {
        if (_campaignCatalog is null || _library is null)
        {
            return;
        }

        _campaignGroupId = groupId;
        var progress = _campaignProgress ?? new CampaignProgress();
        var groupMissions = _campaignCatalog.Missions
            .Select((mission, index) => (mission, index))
            .Where(pair => string.Equals(pair.mission.EffectiveGroupId, groupId, StringComparison.Ordinal))
            .ToArray();
        if (groupMissions.Length > 0)
        {
            var preferredIndex = groupMissions[0].index;
            foreach (var pair in groupMissions)
            {
                if (!progress.IsCompleted(pair.mission.Id) && progress.IsUnlocked(_campaignCatalog, pair.mission.Id))
                {
                    preferredIndex = pair.index;
                    break;
                }
            }

            _selectedCampaignIndex = preferredIndex;
        }

        _campaignHubView?.Refresh();
    }

    private IReadOnlyDictionary<string, int>? CurrentCampaignLedgerFlags()
    {
        var progress = _activeMissionIsCustom ? _activeCustomProgress : _campaignProgress;
        if (progress is null)
        {
            return null;
        }

        var flags = progress.BuildCampaignLedgerFlags();
        return flags.Count == 0 ? null : flags;
    }

    private CuratorsTrialSet? BuildCuratorsTrialSet(CampaignCatalog? catalog = null)
    {
        if (_activeTrialIds.Count == 0)
        {
            return null;
        }

        var definitions = catalog is { Trials.Count: > 0 }
            ? catalog.Trials
            : _campaignCatalog is { Trials.Count: > 0 }
                ? _campaignCatalog.Trials
                : CuratorsTrialRuntime.BuiltInTrials;
        var set = CuratorsTrialRuntime.FromIds(_activeTrialIds, definitions, _invertedRegisterRace);
        return set.IsEmpty ? null : set;
    }

    private void StartCampaignMission(int index, bool allowLocked = false)
    {
        if (_campaignCatalog is null || _library is null || index < 0 || index >= _campaignCatalog.Missions.Count)
        {
            return;
        }

        var mission = _campaignCatalog.Missions[index];
        if (!allowLocked && _campaignProgress is not null && !_campaignProgress.IsUnlocked(_campaignCatalog, mission.Id))
        {
            ShowStatus("Locked: complete the required mission or branch path first.", 2.5);
            return;
        }

        _activeMissionIsCustom = false;
        _activeCustomCampaign = null;
        _activeCustomProgress = null;
        _activeCustomProgressPath = string.Empty;

        if (_campaignProgress is not null)
        {
            _campaignProgress.LastSelectedMissionId = mission.Id;
            CampaignProgressStore.Save(_campaignProgressPath, _campaignProgress);
        }

        _commandDeckMissionIndex = index;
        _campaignGroupId = mission.EffectiveGroupId;
        var scenario = _library.GetScenario(mission.ScenarioId);
        var setups = mission.CreatePlayerSetups(scenario);
        if (setups.Length > 0 && _activeTrialIds.Contains(CuratorsTrialRuntime.InvertedRegisterId))
        {
            var invertedTrials = BuildCuratorsTrialSet(_campaignCatalog);
            if (invertedTrials is not null && invertedTrials.IsInvertedRegister)
            {
                var alternateRace = CuratorsTrialRuntime.ResolveInvertedRace(mission.RaceId, invertedTrials.InvertedRaceId);
                setups = setups
                    .Select((setup, i) => i == 0
                        ? CuratorsTrialRuntime.ApplyInvertedSetup(setup, alternateRace)
                        : setup)
                    .ToArray();
            }
        }

        if (setups.Length == 0)
        {
            ShowStatus("Mission could not configure starting players.", 2.5);
            return;
        }

        var missionDifficulty = _campaignProgress is not null &&
                                _campaignProgress.MissionDifficulties.TryGetValue(mission.Id, out var rememberedDifficulty)
            ? rememberedDifficulty
            : CampaignDifficulty.Standard;
        var botDifficulty = mission.AiDifficulty switch
        {
            "easy" => BotDifficulty.Easy,
            "hard" => BotDifficulty.Hard,
            _ => BotDifficulty.Normal
        };
        var participants = setups
            .OrderBy(setup => setup.PlayerId)
            .Select(setup => new SkirmishParticipant(
                setup.PlayerId,
                setup.RaceId,
                setup.StartSlot,
                setup.TeamId,
                IsHuman: setup.PlayerId == 0,
                StartingUnits: setup.StartingUnits,
                StartingLoam: setup.StartingLoam,
                StartingLumen: setup.StartingLumen,
                Difficulty: setup.PlayerId == 0 ? null : botDifficulty))
            .ToArray();

        var doctrines = BuildCampaignDoctrineModifierSet(mission);
        var ledgerFlags = CurrentCampaignLedgerFlags();
        var trials = BuildCuratorsTrialSet(_campaignCatalog);
        StartSkirmish(
            new MatchSetupConfig(scenario, participants),
            mission,
            botDifficulty,
            campaignDifficulty: missionDifficulty,
            campaignDoctrines: doctrines,
            campaignLedgerFlags: ledgerFlags,
            campaignTrials: trials);
        ShowStatus(mission.Briefing, 7.0);
    }

    private void StartCustomCampaignMission(LoadedCustomCampaign campaign, int missionIndex, bool allowLocked = false)
    {
        if (_library is null || campaign.Catalog.Missions.Count == 0)
        {
            return;
        }

        missionIndex = Math.Clamp(missionIndex, 0, campaign.Catalog.Missions.Count - 1);
        var mission = campaign.Catalog.Missions[missionIndex];
        var progress = _activeCustomProgress;
        if (progress is null || !_activeMissionIsCustom ||
            !ReferenceEquals(_activeCustomCampaign, campaign))
        {
            var path = CustomCampaignProgressPath(campaign.Id);
            try
            {
                progress = CampaignProgressStore.Load(path);
            }
            catch
            {
                progress = new CampaignProgress();
            }

            _activeCustomCampaign = campaign;
            _activeCustomProgress = progress;
            _activeCustomProgressPath = path;
            _activeMissionIsCustom = true;
        }

        if (!allowLocked && !progress.IsUnlocked(campaign.Catalog, mission.Id))
        {
            ShowStatus("Locked: complete the previous community mission first.", 2.5);
            return;
        }

        progress.LastSelectedMissionId = mission.Id;
        CampaignProgressStore.Save(_activeCustomProgressPath, progress);
        var scenario = campaign.GetScenarioForMission(mission);
        var setups = mission.CreatePlayerSetups(scenario);
        if (setups.Length == 0)
        {
            ShowStatus("Mission could not configure starting players.", 2.5);
            return;
        }

        var trials = BuildCuratorsTrialSet(campaign.Catalog);
        if (trials is not null && trials.IsInvertedRegister && setups.Length > 0)
        {
            var alternateRace = CuratorsTrialRuntime.ResolveInvertedRace(mission.RaceId, trials.InvertedRaceId);
            setups = setups
                .Select((setup, i) => i == 0 ? CuratorsTrialRuntime.ApplyInvertedSetup(setup, alternateRace) : setup)
                .ToArray();
        }

        _commandDeckMissionIndex = missionIndex;
        _campaignGroupId = mission.EffectiveGroupId;
        var missionDifficulty = progress.MissionDifficulties.TryGetValue(mission.Id, out var rememberedDifficulty)
            ? rememberedDifficulty
            : CampaignDifficulty.Standard;
        var botDifficulty = mission.AiDifficulty switch
        {
            "easy" => BotDifficulty.Easy,
            "hard" => BotDifficulty.Hard,
            _ => BotDifficulty.Normal
        };
        var participants = setups
            .OrderBy(setup => setup.PlayerId)
            .Select(setup => new SkirmishParticipant(
                setup.PlayerId,
                setup.RaceId,
                setup.StartSlot,
                setup.TeamId,
                IsHuman: setup.PlayerId == 0,
                StartingUnits: setup.StartingUnits,
                StartingLoam: setup.StartingLoam,
                StartingLumen: setup.StartingLumen,
                Difficulty: setup.PlayerId == 0 ? null : botDifficulty))
            .ToArray();
        var doctrines = BuildCampaignDoctrineModifierSet(mission, campaign.Catalog, progress);
        var ledgerFlags = progress.BuildCampaignLedgerFlags();
        StartSkirmish(
            new MatchSetupConfig(scenario, participants),
            mission,
            botDifficulty,
            campaignDifficulty: missionDifficulty,
            campaignDoctrines: doctrines,
            campaignLedgerFlags: ledgerFlags.Count == 0 ? null : ledgerFlags,
            campaignTrials: trials);
        ShowStatus(mission.Briefing, 7.0);
    }

    private CampaignDoctrineModifierSet? BuildCampaignDoctrineModifierSet(
        CampaignMissionDefinition mission,
        CampaignCatalog? catalog = null,
        CampaignProgress? progress = null)
    {
        catalog ??= _activeMissionIsCustom ? _activeCustomCampaign?.Catalog : _campaignCatalog;
        progress ??= _activeMissionIsCustom ? _activeCustomProgress : _campaignProgress;
        if (progress is null || catalog is null)
        {
            return null;
        }

        IReadOnlyList<string>? selected = null;
        if (!progress.SelectedDoctrines.TryGetValue(mission.RaceId, out selected) &&
            !progress.SelectedDoctrines.TryGetValue(mission.EffectiveGroupId, out selected))
        {
            progress.SelectedDoctrines.TryGetValue(mission.Id, out selected);
        }

        if (selected is null || selected.Count == 0)
        {
            return null;
        }

        var definitions = catalog.Doctrines.Count > 0
            ? catalog.Doctrines
            : CampaignDoctrineModifiers.BuiltInDoctrines;
        var selections = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var optionId in selected)
        {
            if (string.IsNullOrWhiteSpace(optionId))
            {
                continue;
            }

            foreach (var doctrine in definitions)
            {
                if (doctrine.FindOption(optionId) is not null)
                {
                    selections[doctrine.Id] = optionId;
                    break;
                }
            }
        }

        if (selections.Count == 0)
        {
            return null;
        }

        var built = CampaignDoctrineModifiers.Build(definitions, selections);
        return built.IsEmpty ? null : built;
    }

    private void DrawCampaignOverlay()
    {
        if (_activeCampaignMission is null || _campaignState is null || _match is null)
        {
            return;
        }

        var panelHeight = 48f;
        foreach (var objective in _campaignState.Objectives)
        {
            panelHeight += string.IsNullOrWhiteSpace(objective.Status) ? 20f : 38f;
        }

        var panel = new Rect2(12f, TopBarRect.End.Y + 10f, 430f, panelHeight);
        DrawRect(panel, new Color(0.03f, 0.05f, 0.07f, 0.84f));
        DrawRect(panel, new Color("4f6c86"), false, 1.2f);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(panel.Position.X + 10f, panel.Position.Y + 18f),
            _activeCampaignMission.Name,
            HorizontalAlignment.Left,
            -1,
            14,
            FriendlyAccent);
        var y = panel.Position.Y + 38f;
        foreach (var objective in _campaignState.Objectives)
        {
            var text = $"{(objective.Completed ? "[x]" : "[ ]")} {objective.Definition.Description}";
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(panel.Position.X + 10f, y),
                text,
                HorizontalAlignment.Left,
                panel.Size.X - 20f,
                12,
                objective.Completed ? new Color("9ee493") : TextColor);
            y += 18f;
            if (!string.IsNullOrWhiteSpace(objective.Status))
            {
                var statusText = objective.Status!;
                var statusColor = objective.Completed
                    ? new Color("9ee493")
                    : statusText.StartsWith("Contested", StringComparison.Ordinal) ||
                      statusText.Contains("lost", StringComparison.OrdinalIgnoreCase)
                        ? new Color("ff8d7e")
                        : MutedText;
                DrawString(
                    ThemeDB.FallbackFont,
                    new Vector2(panel.Position.X + 22f, y),
                    statusText,
                    HorizontalAlignment.Left,
                    panel.Size.X - 32f,
                    11,
                    statusColor);
                y += 20f;
            }
        }

        if (_campaignState.CurrentDialogue is { } line &&
            _match.Tick - _campaignState.DialogueStartedTick <= 320)
        {
            var dialogueRect = new Rect2(
                MapViewRect.Position.X + MapViewSize.X / 2f - 380f,
                BottomConsoleRect.Position.Y - 112f,
                760f,
                84f);
            DrawRect(dialogueRect, new Color(0.03f, 0.04f, 0.06f, 0.86f));
            DrawRect(dialogueRect, new Color("8ea6ba"), false, 1.2f);
            var dialoguePortrait = GetPortraitTexture(PortraitIdForSpeaker(line.Speaker));
            var textX = dialogueRect.Position.X + 14f;
            if (dialoguePortrait is not null)
            {
                var portraitRect = new Rect2(dialogueRect.Position.X + 10f, dialogueRect.Position.Y + 6f, 52f, 52f);
                DrawRect(new Rect2(portraitRect.Position - new Vector2(1.5f, 1.5f), portraitRect.Size + new Vector2(3f, 3f)), new Color("0d131b"));
                DrawTextureRect(dialoguePortrait, portraitRect, false, Colors.White);
                DrawRect(portraitRect, FriendlyAccent, false, 1.2f);
                textX = dialogueRect.Position.X + 72f;
            }

            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(textX, dialogueRect.Position.Y + 21f),
                line.Speaker,
                HorizontalAlignment.Left,
                -1,
                13,
                FriendlyAccent);
            DrawWrappedText(
                line.Text,
                new Vector2(textX, dialogueRect.Position.Y + 42f),
                dialogueRect.End.X - textX - 12f,
                14,
                TextColor,
                18f,
                3);
        }

        DrawStoryLog();
    }

    private void DrawStoryLog()
    {
        if (_storyOverlayView is not null)
        {
            return;
        }

        if (!_showStoryLog || _campaignState is null || _campaignState.DialogueHistory.Count == 0)
        {
            return;
        }

        var lines = _campaignState.DialogueHistory.TakeLast(8).ToArray();
        var logRect = new Rect2(14f, TopBarRect.End.Y + 250f, 560f, 32f + lines.Length * 26f);
        DrawRect(logRect, new Color(0.02f, 0.03f, 0.05f, 0.90f));
        DrawRect(logRect, new Color("8ea6ba"), false, 1.2f);
        DrawString(ThemeDB.FallbackFont, new Vector2(logRect.Position.X + 10f, logRect.Position.Y + 18f),
            "STORY LOG (F7)", HorizontalAlignment.Left, -1f, 12, FriendlyAccent);
        var y = logRect.Position.Y + 38f;
        foreach (var line in lines)
        {
            DrawString(ThemeDB.FallbackFont, new Vector2(logRect.Position.X + 10f, y),
                $"{line.Speaker}:", HorizontalAlignment.Left, 150f, 11, StoryLogAccent);
            DrawWrappedText(line.Text, new Vector2(logRect.Position.X + 150f, y),
                logRect.Size.X - 162f, 11, TextColor, 13f, 2);
            y += 26f;
        }
    }

    private static Color StoryLogAccent => new("7fd4c8");

    private void DrawCampaignRegions()
    {
        if (_campaignState is null || _match is null || _lastObservation is null)
        {
            return;
        }

        foreach (var progress in _campaignState.Objectives)
        {
            var definition = progress.Definition;
            if (definition.Region is { } region)
            {
                var zoneColor = definition.Kind switch
                {
                    CampaignObjectiveKind.Capture => progress.Completed
                        ? new Color("9ee493")
                        : progress.Status?.StartsWith("Contested", StringComparison.Ordinal) == true
                            ? new Color("ff7568")
                            : new Color("ffd166"),
                    CampaignObjectiveKind.Escort => progress.Completed
                        ? new Color("9ee493")
                        : new Color("7fe0ff"),
                    _ => new Color("b8c7d8")
                };
                const int segments = 28;
                var perimeter = new Vector2[segments];
                for (var i = 0; i < segments; i++)
                {
                    var angle = MathF.Tau * i / segments;
                    var point = new Vec2(
                        region.Center.X + MathF.Cos(angle) * region.Radius,
                        region.Center.Y + MathF.Sin(angle) * region.Radius);
                    perimeter[i] = WorldToScreen(point, 0.08f);
                }

                if (IsOnScreen(perimeter[0], region.Radius * _cellSize + 40f))
                {
                    DrawColoredPolygon(perimeter, new Color(zoneColor, 0.10f));
                    var outline = new Vector2[segments + 1];
                    Array.Copy(perimeter, outline, segments);
                    outline[segments] = perimeter[0];
                    DrawPolyline(outline, new Color(zoneColor, 0.85f), 2f);
                    var center = WorldToScreen(region.Center, 0.25f);
                    var label = definition.Kind == CampaignObjectiveKind.Capture
                        ? $"CAPTURE - {progress.Status ?? "Awaiting forces"}"
                        : definition.Kind == CampaignObjectiveKind.Escort
                            ? $"ESCORT ZONE - {progress.Status ?? "Awaiting escort"}"
                            : progress.Status ?? definition.Description;
                    DrawCenteredText(center + new Vector2(0f, -6f), label, 11, zoneColor);
                }
            }

            if (definition.Kind == CampaignObjectiveKind.Escort && !progress.Completed)
            {
                foreach (var unitId in _campaignState.GetEscortUnitIds(definition.Id))
                {
                    var unit = _match.Units.FirstOrDefault(candidate =>
                        candidate.Id == unitId && candidate.IsAlive && candidate.OwnerId == _localPlayerId);
                    if (unit is null)
                    {
                        continue;
                    }

                    var groundRadius = UnitGroundRadius(unit);
                    DrawGroundTacticalRing(
                        unit.Body.Position,
                        groundRadius + 0.14f,
                        new Color("7fe0ff"),
                        2.5f);
                    var headTop = WorldToScreen(unit.Body.Position, UnitHeadTopHeight(unit));
                    DrawCenteredText(
                        headTop + new Vector2(0f, -16f),
                        "ESCORT",
                        11,
                        new Color("7fe0ff"));
                }
            }

            if (definition.Kind == CampaignObjectiveKind.Boss &&
                !progress.Completed &&
                definition.UnitTypeId is { } bossType)
            {
                foreach (var unit in _match.Units)
                {
                    if (!unit.IsAlive ||
                        unit.TypeId != bossType ||
                        unit.OwnerId == _localPlayerId ||
                        !_match.ArePlayersHostile(0, unit.OwnerId))
                    {
                        continue;
                    }

                    var groundRadius = UnitGroundRadius(unit);
                    DrawGroundTacticalRing(
                        unit.Body.Position,
                        groundRadius + 0.16f,
                        new Color("ff7568"),
                        2.5f);
                    var headTop = WorldToScreen(unit.Body.Position, UnitHeadTopHeight(unit));
                    DrawCenteredText(
                        headTop + new Vector2(0f, -18f),
                        $"BOSS: {unit.Definition.Name}",
                        11,
                        new Color("ff8d7e"));
                }
            }
        }
    }

    private void DrawWrappedText(
        string text,
        Vector2 position,
        float maxWidth,
        int fontSize,
        Color color,
        float lineHeight,
        int maxLines = 4)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = string.Empty;
        var y = position.Y;
        var lines = 0;
        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            var size = ThemeDB.FallbackFont.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize);
            if (size.X > maxWidth && line.Length > 0)
            {
                DrawString(ThemeDB.FallbackFont, new Vector2(position.X, y), line, HorizontalAlignment.Left, -1, fontSize, color);
                y += lineHeight;
                lines++;
                if (lines >= maxLines)
                {
                    return;
                }

                line = word;
            }
            else
            {
                line = candidate;
            }
        }

        if (line.Length > 0 && lines < maxLines)
        {
            DrawString(ThemeDB.FallbackFont, new Vector2(position.X, y), line, HorizontalAlignment.Left, -1, fontSize, color);
        }
    }

    private void StartDefaultQuickMatch()
    {
        if (_library is null)
        {
            return;
        }

        var scenario = _library.DefaultScenario;
        var startSlots = SkirmishPresets.PickStartSlots(scenario, 2, Random.Shared);
        var participants = new List<SkirmishParticipant>
        {
            new(0, "earthans", startSlots[0], 0, IsHuman: true),
            new(1, "choir", startSlots[1], 1)
        };
        StartSkirmish(new MatchSetupConfig(scenario, participants));
    }

    private void StartSkirmish(
        MatchSetupConfig setup,
        CampaignMissionDefinition? campaignMission = null,
        BotDifficulty? difficultyOverride = null,
        bool editorPlaytest = false,
        CampaignDifficulty? campaignDifficulty = null,
        CampaignDoctrineModifierSet? campaignDoctrines = null,
        IReadOnlyDictionary<string, int>? campaignLedgerFlags = null,
        CuratorsTrialSet? campaignTrials = null)
    {
        if (_library is null || _table is null || _settings is null)
        {
            return;
        }

        _isEditorPlaytest = editorPlaytest;
        ResetGameMenuState();
        _battleWindowTitle = string.Empty;
        FlushActiveReplay();
        _currentSetup = setup;
        _activeCampaignMission = campaignMission;
        _currentBotDifficulty = difficultyOverride ?? _menuDifficulty;
        _content = new MatchContent(_library.Catalog, setup.Scenario);
        var playerSetups = setup.Participants
            .Select(participant =>
            {
                var slotDefinition = setup.Scenario.PlayerSlots
                    .FirstOrDefault(slot => slot.Slot == participant.StartSlot);
                if (slotDefinition is null && editorPlaytest && _editorSession is not null)
                {
                    slotDefinition = _editorSession.Document.PlayerSlots
                        .FirstOrDefault(slot => slot.Slot == participant.StartSlot);
                }

                var spawnHq = slotDefinition?.SpawnDefaultHeadquarters ?? true;
                return new PlayerSetup(
                    participant.PlayerId,
                    participant.RaceId,
                    participant.StartSlot,
                    participant.TeamId,
                    participant.StartingUnits,
                    participant.StartingLoam,
                    participant.StartingLumen,
                    SpawnDefaultHeadquarters: spawnHq);
            })
            .ToArray();
        var sandbox = setup.Participants.Count == 1;
        var matchDifficulty = editorPlaytest
            ? _editorPlaytestDifficulty
            : campaignDifficulty ?? CampaignDifficulty.Standard;
        var matchDoctrines = editorPlaytest ? _editorPlaytestDoctrines : campaignDoctrines;
        var matchLedgerFlags = editorPlaytest ? _editorPlaytestLedger : campaignLedgerFlags;
        var matchTrials = editorPlaytest ? null : campaignTrials;
        var launchMode = editorPlaytest || campaignMission is not null ? "campaign" : null;
        _match = new MatchSimulation(
            _library.Catalog,
            setup.Scenario,
            playerSetups,
            _table,
            _settings,
            sandbox,
            matchDifficulty,
            matchDoctrines,
            matchLedgerFlags,
            launchMode,
            matchTrials);

        var primary = InitializeMatchControllers(setup);
        _localPlayerId = primary.PlayerId;
        var aiOnly = _aiOnlyMatch;
        var humanStart = ResolveScenarioStartCenter(setup.Scenario, primary.StartSlot);

        _accumulator = 0;
        _paused = false;
        _dragSelecting = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        _minimapTexture = null;
        _minimapTextureTick = -1;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;        _pendingWarpUnitTypeId = null;        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
        _pendingBuildTypeId = null;
        _outcomeSoundPlayed = false;
        _coopDebrief = null;
        _campaignOutcomeRecorded = false;
        _lastDialogueKey = null;
        _replayPlayer = null;
        _replayDocument = null;
        _replayVerification = null;
        _replayEvents = Array.Empty<ReplayEvent>();
        _activeRecorder = null;
        _activeReplaySaved = false;
        _replayPaused = false;
        _replayAccumulator = 0;
        _draggingReplayTimeline = false;
        ResetControlGroups();
        ResetCameraBookmarks();
        _lastOwnUnitClickTypeId = null;
        _lastOwnUnitClickMsec = 0;
        _commandLog.Clear();
        _showCommandLog = _accessibilitySettings.ShowCommandLog;
        ClearMatchAlertState();
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _selectedUnitIds.Clear();
        _lastRejectedCommands = _match.RejectedCommands;
        _statusTimer = 0;
        _lastTriggerMessageCount = 0;
        _lastTriggerPingCount = 0;
        _triggerBannerStartTick = -1;
        _triggerBannerText = string.Empty;
        _triggerBannerSpeaker = string.Empty;
        _statusMessage = editorPlaytest
            ? "Editor Playtest — Esc returns to the Map Editor with your undo history intact."
            : sandbox
                ? "Experiment mode: no opponent, full map vision, sandbox resource buttons available."
                : aiOnly
                    ? "AI vs AI: all commanders are bots — full map vision. Space pauses; Esc/M opens the game menu."
                    : "Left-click units to select. Right-click to move/gather/attack. Esc opens the game menu.";

        var workerId = _library.Catalog.GetRace(primary.RaceId).WorkerUnitId;
        foreach (var unit in _match.Units.Where(unit => unit.OwnerId == _localPlayerId && unit.TypeId == workerId))
        {
            _selectedUnitIds.Add(unit.Id);
        }

        var grid = _match.Grid;
        _cellSize = grid.Width <= 44
            ? 40f
            : 22f;
        _cameraCenter = aiOnly
            ? new Vec2(grid.Width * 0.5f, grid.Height * 0.5f)
            : humanStart;
        ClampCamera();

        _screen = ScreenMode.Battle;
        _audio?.PlayMusic("battle");
        _audio?.PlayAmbient(primary.RaceId switch
        {
            "choir" => "ambient_ember",
            "unwritten" => "ambient_margin",
            _ => "ambient"
        });
        _campaignState = campaignMission is null
            ? null
            : new CampaignMissionState(campaignMission, _match);
        _lastObservation = _match.Observe(_localPlayerId);
        if (editorPlaytest)
        {
            _activeRecorder = null;
            _activeReplaySaved = false;
        }
        else
        {
            StartRecordingReplay(setup, campaignMission, playerSetups, sandbox);
        }
        _world?.SetWorldVisible(true);
        _world?.Build(_library.Catalog, _match, setup.Scenario.Grid, spectator: aiOnly, localPlayerId: _localPlayerId);
        _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
        OnMatchStartedCinematic();
        BuildHudButtons();
        UpdateScreenViews();
        UpdateBattleHudView();
        _battleWindowTitle = aiOnly
            ? $"Vibecraft - AI vs AI - {_match!.Scenario.Name}"
            : $"Vibecraft - {_match!.Scenario.Name} (POC skirmish demo)";
        GetWindow().Title = _battleWindowTitle;
        RequestRedraw();
    }

    private SkirmishParticipant InitializeMatchControllers(MatchSetupConfig setup)
    {
        if (_library is null)
        {
            throw new InvalidOperationException("Match library is not loaded.");
        }

        _bots.Clear();
        _campaignBots.Clear();
        _beliefs.Clear();
        _aiPlayerIds.Clear();
        var aiOnly = setup.Participants.Count > 1 &&
                     setup.Participants.All(participant => !participant.IsHuman);
        var wasAiOnly = _aiOnlyMatch;
        _aiOnlyMatch = aiOnly;
        if (aiOnly && !wasAiOnly)
        {
            _autoPlayBeforeAiOnly = _autoPlayPlayer0;
            _autoPlayPlayer0 = true;
        }
        else if (!aiOnly && wasAiOnly)
        {
            _autoPlayPlayer0 = _autoPlayBeforeAiOnly;
        }

        var primary = setup.Participants.FirstOrDefault(participant => participant.IsHuman) ??
                      setup.Participants.OrderBy(participant => participant.PlayerId).First();
        _humanRaceId = primary.RaceId;
        var humanStart = ResolveScenarioStartCenter(setup.Scenario, primary.StartSlot);
        var firstHostile = setup.Participants
            .Where(participant => participant.TeamId != primary.TeamId)
            .OrderBy(participant => participant.PlayerId)
            .FirstOrDefault();

        foreach (var participant in setup.Participants.Where(participant =>
                     !participant.IsHuman && participant.PlayerId != primary.PlayerId))
        {
            if (_isEditorPlaytest &&
                _editorPlaytestControllers.TryGetValue(participant.PlayerId, out var editorController) &&
                editorController is ScenarioSlotController.Scripted or ScenarioSlotController.Human)
            {
                continue;
            }

            _aiPlayerIds.Add(participant.PlayerId);
            if (!_isEditorPlaytest &&
                _activeCampaignMission is not null &&
                participant.TeamId == primary.TeamId)
            {
                _campaignBots[participant.PlayerId] = new CampaignBot(
                    _library.Catalog,
                    setup.Scenario,
                    _activeCampaignMission,
                    BotDifficulty.Normal,
                    pursueBonus: false,
                    playerId: participant.PlayerId);
            }
            else
            {
                _bots[participant.PlayerId] = new EconomyBot(
                    _library.Catalog,
                    setup.Scenario.Grid,
                    humanStart,
                    participant.Difficulty ?? _currentBotDifficulty);
            }

            _beliefs[participant.PlayerId] = new BeliefState();
        }

        _aiPlayerIds.Sort();
        _humanBot = new EconomyBot(
            _library.Catalog,
            setup.Scenario.Grid,
            firstHostile is null
                ? humanStart
                : ResolveScenarioStartCenter(setup.Scenario, firstHostile.StartSlot),
            primary.Difficulty ?? _currentBotDifficulty);
        _humanBelief = new BeliefState();
        return primary;
    }

    private void AdvanceOneTick()
    {
        if (_match is null)
        {
            return;
        }

        var rejectedBefore = _match.RejectedCommands;
        if (_autoPlayPlayer0 && _humanBot is not null && _humanBelief is not null)
        {
            StepBot(0, _humanBot, _humanBelief);
        }

        foreach (var playerId in _aiPlayerIds)
        {
            if (_campaignBots.TryGetValue(playerId, out var campaignBot))
            {
                StepCampaignBot(playerId, campaignBot, _beliefs[playerId]);
            }
            else if (_bots.TryGetValue(playerId, out var bot))
            {
                StepBot(playerId, bot, _beliefs[playerId]);
            }
        }

        _match.Step();
        ProcessTriggerFeedback();
        if (_campaignState?.CurrentDialogue is { } dialogue)
        {
            var dialogueKey = $"{dialogue.Speaker}|{dialogue.Text}|{_campaignState.DialogueStartedTick}";
            if (_lastDialogueKey != dialogueKey)
            {
                _lastDialogueKey = dialogueKey;
                _audio?.PlaySfx("dialog");
            }
        }
        if (_campaignState is { IsDecided: true, IsVictory: true } &&
            _activeCampaignMission is not null &&
            !_campaignOutcomeRecorded)
        {
            var progress = MissionCampaignProgress;
            var progressPath = MissionCampaignProgressPath;
            if (progress is not null && !string.IsNullOrWhiteSpace(progressPath))
            {
                _campaignOutcomeRecorded = true;
                progress.MarkCompleted(_activeCampaignMission.Id);
                var outcomeId = _campaignState.ResolvedOutcome?.Id ?? _match?.ObjectiveTracker?.ResolvedOutcome?.Id;
                progress.RecordOutcome(_activeCampaignMission.Id, outcomeId);
                progress.RecordDifficulty(
                    _activeCampaignMission.Id,
                    _match?.Difficulty ?? CampaignDifficulty.Standard);
                if (_match is not null)
                {
                    foreach (var pair in _match.LedgerFlags.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                    {
                        progress.SetLedgerFlag(pair.Key, pair.Value);
                    }

                    foreach (var trialId in _match.ActiveTrialIds)
                    {
                        progress.RecordCompletedTrial(trialId);
                    }

                    var mastery = _match.ObjectiveTracker?.Mastery ?? _campaignState.Mastery;
                    if (mastery is not null)
                    {
                        progress.RecordMastery(_activeCampaignMission.Id, mastery);
                    }
                }

                progress.LastSelectedMissionId = _activeCampaignMission.Id;
                CampaignProgressStore.Save(progressPath, progress);
            }
        }

        if (_match.RejectedCommands > rejectedBefore)
        {
            var rejected = _match.RejectedCommands - rejectedBefore;
            ShowErrorStatus(
                $"Order rejected x{rejected} - check resources, supply, or target.",
                2.5);
        }

        if (!_activeReplaySaved && _activeRecorder is not null && IsBattleDecided())
        {
            SaveActiveReplay();
        }

        if (_screen == ScreenMode.Battle)
        {
            TryShowMissionResults();
        }
    }

    private void StepBot(int playerId, EconomyBot bot, BeliefState belief)
    {
        if (_match is null)
        {
            return;
        }

        if (_match.Tick % bot.DecisionIntervalTicks != 0)
        {
            return;
        }

        var observation = _match.Observe(playerId);
        BotObservationAdapter.UpdateBelief(belief, observation);
        var context = BotObservationAdapter.CreateContext(observation, belief);
        foreach (var command in bot.Decide(context))
        {
            SubmitLocalCommand(command);
        }
    }

    private void StepCampaignBot(int playerId, CampaignBot bot, BeliefState belief)
    {
        if (_match is null)
        {
            return;
        }

        var observation = _match.Observe(playerId);
        BotObservationAdapter.UpdateBelief(belief, observation);
        var context = BotObservationAdapter.CreateContext(observation, belief);
        var useStory = _match.ObjectiveTracker is not null &&
                       (_match.Scenario.Objectives.Count > 0 || _match.Scenario.Story is not null);
        var commands = useStory
            ? bot.Decide(context, observation.StoryObservation)
            : _campaignState is not null
                ? bot.Decide(context, _campaignState)
                : Array.Empty<PlayerCommand>();
        foreach (var command in commands)
        {
            SubmitLocalCommand(command);
        }
    }

    /// <summary>
    /// Routes a local player command to the authoritative sink: the online host,
    /// the online client, or the offline single-player simulation.
    /// </summary>
    private void SubmitLocalCommand(PlayerCommand command)
    {
        if (command is null)
        {
            return;
        }

        if (_mpHost is not null)
        {
            _mpHost.SubmitLocalCommand(command);
            return;
        }

        if (_mpClient is not null)
        {
            _mpClient.SubmitLocalCommand(command);
            return;
        }

        if (_match is not null)
        {
            _match.Submit(command);
            if (command is AdvanceStoryCommand or SkipStorySequenceCommand or ChooseStoryOptionCommand)
            {
                _pendingImmediateStoryCommand = true;
                if (_isEditorPlaytest)
                {
                    LogEditorPlaytestStoryCommand(command.GetType().Name, command.ToString());
                }
            }
        }
    }

    /// <summary>Accent colour for a player: local, allied (player palette) or hostile.</summary>
    private Color OwnerAccent(int ownerId)
    {
        if (ownerId == _localPlayerId)
        {
            return FriendlyAccent;
        }

        if (_match is not null && !_match.ArePlayersHostile(_localPlayerId, ownerId))
        {
            return ColorForPlayer(ownerId);
        }

        return new Color("ff6b5e");
    }

    private bool IsOnlineMatch => _mpHost is not null || _mpClient is not null;

    private bool IsBattleDecided()
    {
        if (_match is null)
        {
            return true;
        }

        if (_surrendered)
        {
            return true;
        }

        // Online matches only end when the authoritative simulation resolves a
        // winner or draw; an eliminated local player keeps spectating.
        if (IsOnlineMatch)
        {
            return _match.Outcome != MatchOutcome.Ongoing;
        }

        AddButton(
            new Rect2(MapViewRect.End.X - 148f, MapViewRect.Position.Y + 10f, 138f, 26f),
            _showCommandLog ? $"Command Log ({_commandLog.Count})" : $"Log ({_commandLog.Count})",
            ToggleCommandLog,
            highlighted: _showCommandLog);

        if (_match.IsSandbox)
        {
            return false;
        }

        if (_campaignState is not null && _campaignState.IsDecided)
        {
            return true;
        }

        if (_match.Outcome != MatchOutcome.Ongoing)
        {
            return true;
        }

        // AI-only spectator matches keep running until the simulation resolves a
        // winner or draw; player 0 is just another bot and may be eliminated early.
        if (_aiOnlyMatch)
        {
            return false;
        }

        var human = _match.Players.FirstOrDefault(player => player.Id == _localPlayerId);
        return human is null || human.IsEliminated;
    }

    private void StartRecordingReplay(
        MatchSetupConfig setup,
        CampaignMissionDefinition? campaignMission,
        IReadOnlyList<PlayerSetup> playerSetups,
        bool sandbox)
    {
        _activeRecorder = null;
        _activeReplaySaved = false;
        if (_library is null || _match is null)
        {
            return;
        }

        var mode = ReplayModeId(setup, campaignMission);
        var title = campaignMission is not null
            ? campaignMission.Name
            : $"{setup.Scenario.Name} ({mode})";
        var metadata = new ReplayMetadata
        {
            Title = title,
            Mode = mode,
            ScenarioId = setup.Scenario.Id,
            ScenarioName = setup.Scenario.Name,
            Sandbox = sandbox,
            Difficulty = ReplayDifficulty(setup),
            CampaignMissionId = campaignMission?.Id
        };
        var recorder = new ReplayRecorder(
            metadata,
            playerSetups,
            new ReplayRecorderOptions(CheckpointIntervalTicks: 100, ObservationIntervalTicks: 20));
        recorder.AttachTo(_match);
        _activeRecorder = recorder;
    }

    private static string ReplayModeId(MatchSetupConfig setup, CampaignMissionDefinition? campaignMission)
    {
        if (campaignMission is not null)
        {
            return "campaign";
        }

        if (setup.Participants.Count <= 1)
        {
            return "experiment";
        }

        if (setup.Participants.All(participant => !participant.IsHuman))
        {
            return "ai-vs-ai";
        }

        if (setup.Participants.Count > 2 &&
            setup.Participants.Select(participant => participant.TeamId).Distinct().Count() == setup.Participants.Count)
        {
            return "ffa";
        }

        return $"1v{setup.Participants.Count - 1}";
    }

    private string ReplayDifficulty(MatchSetupConfig setup)
    {
        var difficulties = setup.Participants
            .Where(participant => !participant.IsHuman)
            .Select(participant => participant.Difficulty ?? _currentBotDifficulty)
            .Distinct()
            .ToArray();
        return difficulties.Length switch
        {
            0 => _currentBotDifficulty.ToString().ToLowerInvariant(),
            1 => difficulties[0].ToString().ToLowerInvariant(),
            _ => "mixed"
        };
    }

    private void FlushActiveReplay()
    {
        if (_activeRecorder is null || _activeReplaySaved || _match is null)
        {
            return;
        }

        if (!IsBattleDecided() && _activeRecorder.CommandCount == 0)
        {
            _activeRecorder = null;
            _activeReplaySaved = true;
            return;
        }

        SaveActiveReplay();
    }

    private void SaveActiveReplay()
    {
        if (_activeRecorder is null || _match is null)
        {
            return;
        }

        var recorder = _activeRecorder;
        _activeRecorder = null;
        _activeReplaySaved = true;
        try
        {
            var document = recorder.Finish(_match);
            var path = BuildReplayFilePath(document);
            ReplayFile.Save(path, document);
            ShowStatus($"Replay saved: {Path.GetFileName(path)}", 3.0);
        }
        catch (Exception exception)
        {
            ShowStatus($"Replay save failed: {exception.Message}", 3.0);
        }
    }

    private string BuildReplayFilePath(ReplayDocument document)
    {
        if (_replaysDirectory.Length > 0)
        {
            Directory.CreateDirectory(_replaysDirectory);
        }

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        var modeToken = SanitizeReplayToken(document.Metadata.Mode);
        var scenarioToken = SanitizeReplayToken(document.Metadata.ScenarioId);
        if (scenarioToken.StartsWith(modeToken + "-", StringComparison.Ordinal))
        {
            scenarioToken = scenarioToken[(modeToken.Length + 1)..];
        }

        var baseName = $"{stamp}-{modeToken}-{scenarioToken}";
        var path = Path.Combine(_replaysDirectory, baseName + ReplayFormat.FileExtension);
        var suffix = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(_replaysDirectory, $"{baseName}-{suffix}{ReplayFormat.FileExtension}");
            suffix++;
        }

        return path;
    }

    private static string SanitizeReplayToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "match";
        }

        var chars = value
            .ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) ? character : '-')
            .ToArray();
        return new string(chars).Trim('-');
    }

    private static BotDifficulty? ParseSaveDifficulty(string? difficulty)
    {
        if (string.IsNullOrWhiteSpace(difficulty))
        {
            return null;
        }

        return Enum.TryParse<BotDifficulty>(difficulty, ignoreCase: true, out var parsed)
            ? parsed
            : BotDifficulty.Normal;
    }

    private SaveParticipant[] BuildSaveParticipants()
    {
        if (_currentSetup is null)
        {
            return Array.Empty<SaveParticipant>();
        }

        return _currentSetup.Participants
            .OrderBy(participant => participant.PlayerId)
            .Select(participant => new SaveParticipant(
                participant.PlayerId,
                participant.RaceId,
                participant.StartSlot,
                participant.TeamId,
                participant.IsHuman,
                participant.IsHuman
                    ? null
                    : (participant.Difficulty ?? _currentBotDifficulty).ToString(),
                participant.StartingUnits?.ToArray(),
                participant.StartingLoam,
                participant.StartingLumen))
            .ToArray();
    }

    private bool SaveGameToPath(string path, out SaveGameDocument? document, out string error)
    {
        document = null;
        error = string.Empty;
        if (_match is null || _currentSetup is null)
        {
            error = "No active match to save.";
            return false;
        }

        if (_activeRecorder is null)
        {
            error = "Match recorder is not available.";
            return false;
        }

        try
        {
            var participants = BuildSaveParticipants();
            var humanPlayerId = _currentSetup.Participants
                .Where(participant => participant.IsHuman)
                .Select(participant => (int?)participant.PlayerId)
                .FirstOrDefault();
            var saved = SaveGameService.Capture(
                _activeRecorder,
                _match,
                participants,
                humanPlayerId);
            SaveGameFile.Save(path, saved);
            document = saved;
            return true;
        }
        catch (Exception exception) when (
            exception is FormatException or ArgumentException or InvalidOperationException or IOException)
        {
            error = exception.Message;
            return false;
        }
    }

    private void QuickSave()
    {
        if (_match is null || _replayPlayer is not null || _currentSetup is null)
        {
            ShowErrorStatus("No active match to save.", 2.0);
            return;
        }

        var path = Path.Combine(_savesDirectory, "quicksave" + SaveFormat.FileExtension);
        if (!SaveGameToPath(path, out var document, out var error))
        {
            ShowErrorStatus($"Save failed: {error}", 3.0);
            return;
        }

        _audio?.PlaySfx("confirm");
        var time = TimeSpan.FromSeconds(_match.Tick / (float)Math.Max(1, _match.Catalog.TickRate));
        ShowStatus($"Game saved: {Path.GetFileName(path)} ({time:mm\\:ss}, tick {document!.Metadata.Tick}).", 3.0);
    }

    private void TryAutoSaveActiveMatch()
    {
        if (_savesDirectory.Length == 0 ||
            _match is null ||
            _currentSetup is null ||
            _replayPlayer is not null ||
            _surrendered ||
            _isEditorPlaytest ||
            _match.Outcome != MatchOutcome.Ongoing ||
            _campaignState?.IsDecided == true)
        {
            return;
        }

        var path = Path.Combine(_savesDirectory, "autosave" + SaveFormat.FileExtension);
        SaveGameToPath(path, out _, out _);
    }

    private void QuickLoad()
    {
        RefreshSaveEntries();
        var entry = _saveEntries.FirstOrDefault(candidate =>
                        candidate.Document is not null &&
                        string.Equals(Path.GetFileName(candidate.Path), "quicksave" + SaveFormat.FileExtension, StringComparison.OrdinalIgnoreCase)) ??
                    _saveEntries.FirstOrDefault(candidate => candidate.Document is not null);
        if (entry is null)
        {
            ShowErrorStatus("No saved game found.", 2.5);
            return;
        }

        if (!TryLoadSaveGame(entry.Path, out var error))
        {
            ShowErrorStatus($"Load failed: {error}", 3.0);
        }
    }

    private static BotDifficulty ResolveSavedDefaultDifficulty(
        SaveGameDocument document,
        IReadOnlyList<SkirmishParticipant> participants)
    {
        if (Enum.TryParse<BotDifficulty>(document.Metadata.Difficulty, ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return participants
            .Where(participant => !participant.IsHuman)
            .Select(participant => participant.Difficulty ?? BotDifficulty.Normal)
            .FirstOrDefault(BotDifficulty.Normal);
    }

    private bool TryLoadSaveGame(string path, out string error)
    {
        error = string.Empty;
        if (_library is null || _table is null || _settings is null)
        {
            error = "Match data is not loaded.";
            return false;
        }

        try
        {
            var document = SaveGameFile.Load(path);
            CampaignMissionDefinition? campaignMission = null;
            if (!string.IsNullOrWhiteSpace(document.Metadata.CampaignMissionId))
            {
                if (_campaignCatalog is null)
                {
                    throw new FormatException("Campaign catalog is not loaded.");
                }

                campaignMission = _campaignCatalog.Missions.FirstOrDefault(mission =>
                                      string.Equals(mission.Id, document.Metadata.CampaignMissionId, StringComparison.Ordinal)) ??
                                  throw new FormatException(
                                      $"Save references unknown campaign mission '{document.Metadata.CampaignMissionId}'.");
            }

            var restored = SaveGameService.Restore(document, _library, _table, _settings, _campaignCatalog);
            var participants = document.Participants
                .OrderBy(participant => participant.PlayerId)
                .Select(participant => new SkirmishParticipant(
                    participant.PlayerId,
                    participant.RaceId,
                    participant.StartSlot,
                    participant.TeamId,
                    participant.IsHuman,
                    participant.StartingUnits,
                    participant.StartingLoam,
                    participant.StartingLumen,
                    ParseSaveDifficulty(participant.Difficulty)))
                .ToArray();
            if (participants.Length == 0)
            {
                throw new FormatException("Save has no participants.");
            }

            if (_match is not null && _replayPlayer is null && !_isEditorPlaytest && _activeRecorder is not null)
            {
                FlushActiveReplay();
            }

            var setup = new MatchSetupConfig(restored.Simulation.Scenario, participants);
            _currentBotDifficulty = ResolveSavedDefaultDifficulty(document, participants);
            _currentSetup = setup;
            _activeCampaignMission = campaignMission ?? restored.CampaignState?.Mission;
            _content = new MatchContent(_library.Catalog, restored.Simulation.Scenario);
            _match = restored.Simulation;
            _campaignState = restored.CampaignState;
            _activeRecorder = restored.Recorder;
            var primary = InitializeMatchControllers(setup);
            if (_activeCampaignMission is not null && _campaignCatalog is not null)
            {
                for (var i = 0; i < _campaignCatalog.Missions.Count; i++)
                {
                    if (string.Equals(_campaignCatalog.Missions[i].Id, _activeCampaignMission.Id, StringComparison.Ordinal))
                    {
                        _selectedCampaignIndex = i;
                        break;
                    }
                }

                _campaignGroupId = _activeCampaignMission.EffectiveGroupId;
            }

            _accumulator = 0;
            _paused = false;
            _isEditorPlaytest = false;
            ResetGameMenuState();
            _dragSelecting = false;
            _cameraDragging = false;
            _draggingMinimap = false;
            _minimapTexture = null;
            _minimapTextureTick = -1;
            _attackMovePending = false;
            _patrolPending = false;
            _pendingSurvey = false;
            _pendingWarpUnitTypeId = null;
            _pendingIntegrateCasterId = null;
            _pendingDecampBuildingId = null;
            _pendingAbilityCasterId = null;
            _pendingAbilityId = null;
            _pendingBuildTypeId = null;
            _outcomeSoundPlayed = false;
            _coopDebrief = null;
            _campaignOutcomeRecorded = false;
            _lastDialogueKey = null;
            _replayPlayer = null;
            _replayDocument = null;
            _replayVerification = null;
            _replayEvents = Array.Empty<ReplayEvent>();
            _activeReplaySaved = false;
            _replayPaused = false;
            _replayAccumulator = 0;
            _draggingReplayTimeline = false;
            ResetControlGroups();
            ResetCameraBookmarks();
            _lastOwnUnitClickTypeId = null;
            _lastOwnUnitClickMsec = 0;
            _commandLog.Clear();
            _showCommandLog = _accessibilitySettings.ShowCommandLog;
            ClearMatchAlertState();
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            _selectedUnitIds.Clear();
            _localPlayerId = primary.PlayerId;
            _lastRejectedCommands = _match.RejectedCommands;
            _statusTimer = 0;
            if (_library is not null)
            {
                var workerId = _library.Catalog.GetRace(primary.RaceId).WorkerUnitId;
                foreach (var unit in _match.Units.Where(unit => unit.OwnerId == _localPlayerId && unit.TypeId == workerId))
                {
                    _selectedUnitIds.Add(unit.Id);
                }
            }

            var grid = _match.Grid;
            _cellSize = grid.Width <= 44 ? 40f : 22f;
            _cameraCenter = _aiOnlyMatch
                ? new Vec2(grid.Width * 0.5f, grid.Height * 0.5f)
                : ResolveScenarioStartCenter(restored.Simulation.Scenario, primary.StartSlot);
            ClampCamera();
            _overlayReturnToTitle = false;
            _screen = ScreenMode.Battle;
            _world?.SetWorldVisible(true);
            _world?.Build(_library!.Catalog, _match, restored.Simulation.Scenario.Grid, spectator: _aiOnlyMatch);
            _lastObservation = _match.Observe(_localPlayerId);
            _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
            ResetCinematicForMatch(string.Empty, string.Empty);
            UpdateStoryPresentation(0.016, force: true);
            _audio?.PlayMusic("battle");
            _audio?.PlayAmbient(primary.RaceId switch
            {
                "choir" => "ambient_ember",
                "unwritten" => "ambient_margin",
                _ => "ambient"
            });
            BuildHudButtons();
            UpdateScreenViews();
            UpdateBattleHudView();
            var time = TimeSpan.FromSeconds(_match.Tick / (float)Math.Max(1, _match.Catalog.TickRate));
            _statusMessage = $"Game loaded: {Path.GetFileName(path)} ({time:mm\\:ss}, tick {_match.Tick}).";
            _statusTimer = 3.0;
            _battleWindowTitle = _aiOnlyMatch
                ? $"Vibecraft - AI vs AI - {_match.Scenario.Name}"
                : $"Vibecraft - {_match.Scenario.Name} (Loaded save)";
            GetWindow().Title = _battleWindowTitle;
            RequestRedraw();
            return true;
        }
        catch (Exception exception) when (
            exception is FormatException or ArgumentException or InvalidOperationException or
                KeyNotFoundException or IOException)
        {
            error = exception.Message;
            return false;
        }
    }

    private string? ResolveSaveArgument(string argument)
    {
        if (argument.Equals("latest", StringComparison.OrdinalIgnoreCase))
        {
            RefreshSaveEntries();
            return _saveEntries.FirstOrDefault(entry => entry.Document is not null)?.Path;
        }

        if (File.Exists(argument))
        {
            return Path.GetFullPath(argument);
        }

        var inSaveDirectory = Path.Combine(_savesDirectory, argument);
        if (File.Exists(inSaveDirectory))
        {
            return inSaveDirectory;
        }

        if (!argument.EndsWith(SaveFormat.FileExtension, StringComparison.OrdinalIgnoreCase))
        {
            var withExtension = inSaveDirectory + SaveFormat.FileExtension;
            if (File.Exists(withExtension))
            {
                return withExtension;
            }
        }

        return null;
    }

    private void OpenSaveBrowser(bool fromGameMenu = false)
    {
        if (fromGameMenu)
        {
            if (_screen != ScreenMode.Battle || _match is null || _content is null || _replayPlayer is not null)
            {
                return;
            }

            _returnToGameMenuFromSaveBrowser = true;
            _gameMenuConfirmSurrender = false;
            _dragSelecting = false;
            _cameraDragging = false;
            _draggingMinimap = false;
            _screen = ScreenMode.Saves;
            _world?.SetWorldVisible(false);
            _saveError = string.Empty;
            RefreshSaveEntries();
            _selectedSaveIndex = 0;
            _savePage = 0;
            BuildSaveButtons();
            UpdateScreenViews();
            UpdateBattleHudView();
            GetWindow().Title = "Vibecraft - Load Game";
            RequestRedraw();
            return;
        }

        if (_screen == ScreenMode.Battle)
        {
            FlushActiveReplay();
        }

        ResetGameMenuState();
        _battleWindowTitle = string.Empty;
        _screen = ScreenMode.Saves;
        _world?.SetWorldVisible(false);
        _saveError = string.Empty;
        _replayPlayer = null;
        _replayDocument = null;
        _replayVerification = null;
        _replayEvents = Array.Empty<ReplayEvent>();
        _activeRecorder = null;
        _match = null;
        _content = null;
        _activeCampaignMission = null;
        _campaignState = null;
        _lastObservation = null;
        _draggingReplayTimeline = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        _selectedUnitIds.Clear();
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _pendingBuildTypeId = null;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;
        _pendingWarpUnitTypeId = null;
        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
        _statusTimer = 0;
        _commandLog.Clear();
        _lastOwnUnitClickTypeId = null;
        ClearMatchAlertState();
        RefreshSaveEntries();
        _selectedSaveIndex = 0;
        _savePage = 0;
        BuildSaveButtons();
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = "Vibecraft - Load Game";
        RequestRedraw();
    }

    private void RefreshSaveEntries()
    {
        _saveEntries.Clear();
        try
        {
            if (_savesDirectory.Length > 0)
            {
                Directory.CreateDirectory(_savesDirectory);
            }

            if (_savesDirectory.Length > 0 && Directory.Exists(_savesDirectory))
            {
                foreach (var path in Directory.EnumerateFiles(_savesDirectory, "*" + SaveFormat.FileExtension)
                             .OrderByDescending(File.GetLastWriteTimeUtc)
                             .ThenBy(path => path, StringComparer.Ordinal))
                {
                    try
                    {
                        _saveEntries.Add(new SaveBrowserEntry(path, SaveGameFile.Load(path), null));
                    }
                    catch (Exception exception)
                    {
                        _saveEntries.Add(new SaveBrowserEntry(path, null, exception.Message));
                    }
                }
            }
        }
        catch (Exception exception)
        {
            _saveError = $"Could not read save directory: {exception.Message}";
        }

        if (_saveEntries.Count == 0)
        {
            _selectedSaveIndex = 0;
            _savePage = 0;
        }
        else
        {
            _selectedSaveIndex = Math.Clamp(_selectedSaveIndex, 0, _saveEntries.Count - 1);
            var maxPage = (_saveEntries.Count - 1) / SavePageSize;
            _savePage = Math.Clamp(_savePage, 0, maxPage);
        }
    }

    private void BuildSaveButtons()
    {
        _buttons.Clear();
        if (_library is null || _saveBrowserView is null)
        {
            return;
        }

        var pageCount = Math.Max(1, (_saveEntries.Count + SavePageSize - 1) / SavePageSize);
        _savePage = Math.Clamp(_savePage, 0, pageCount - 1);
        _selectedSaveIndex = _saveEntries.Count == 0
            ? 0
            : Math.Clamp(_selectedSaveIndex, 0, _saveEntries.Count - 1);
        _saveBrowserView.Refresh(BuildSaveBrowserViewState());
    }

    private SaveBrowserViewState BuildSaveBrowserViewState()
    {
        var pageCount = Math.Max(1, (_saveEntries.Count + SavePageSize - 1) / SavePageSize);
        var items = new List<SaveBrowserItem>();
        var startIndex = _savePage * SavePageSize;
        for (var row = 0; row < SavePageSize && startIndex + row < _saveEntries.Count; row++)
        {
            var index = startIndex + row;
            var entry = _saveEntries[index];
            string label;
            if (entry.Document is null)
            {
                label = $"[INVALID] {Path.GetFileName(entry.Path)}";
            }
            else
            {
                var metadata = entry.Document.Metadata;
                var elapsed = TimeSpan.FromSeconds(metadata.Tick / (float)Math.Max(1, metadata.TickRate));
                var title = metadata.Title.Length > 28 ? metadata.Title[..27] + "..." : metadata.Title;
                label = $"[{metadata.Mode}] {title} - {elapsed:mm\\:ss} - tick {metadata.Tick}";
            }

            items.Add(new SaveBrowserItem(index, label, entry.Document is not null, index == _selectedSaveIndex));
        }

        SaveBrowserDetail? detail = null;
        if (_selectedSaveIndex >= 0 && _selectedSaveIndex < _saveEntries.Count)
        {
            var entry = _saveEntries[_selectedSaveIndex];
            if (entry.Document is null)
            {
                detail = new SaveBrowserDetail(
                    string.Empty, string.Empty, string.Empty, string.Empty, null,
                    Array.Empty<(string, Color)>(), string.Empty, string.Empty,
                    Path.GetFileName(entry.Path), false, entry.Error ?? "unknown error");
            }
            else
            {
                var document = entry.Document;
                var metadata = document.Metadata;
                var elapsed = TimeSpan.FromSeconds(metadata.Tick / (float)Math.Max(1, metadata.TickRate));
                var players = document.Participants
                    .OrderBy(participant => participant.PlayerId)
                    .Select(participant =>
                    {
                        var race = _library?.Catalog.GetRace(participant.RaceId).Name ?? participant.RaceId;
                        var role = participant.IsHuman
                            ? "Human"
                            : $"AI {participant.Difficulty ?? metadata.Difficulty}";
                        return ($"P{participant.PlayerId} {race} — Team {participant.TeamId} — {role}", ColorForPlayer(participant.PlayerId));
                    })
                    .ToArray();
                detail = new SaveBrowserDetail(
                    metadata.Title,
                    $"{metadata.Mode} — {metadata.ScenarioName} ({metadata.ScenarioId})",
                    $"Saved at {elapsed:mm\\:ss} ({metadata.Tick} ticks @ {metadata.TickRate} Hz) — difficulty {metadata.Difficulty}",
                    $"Saved: {metadata.SavedAtUtc}",
                    metadata.CampaignMissionId is null ? null : $"Campaign mission: {metadata.CampaignMissionId}",
                    players,
                    $"Commands {document.Replay.Commands.Length} — Checkpoints {document.Replay.Checkpoints.Length} — Observation samples {document.Replay.Observations.Length}",
                    $"Saved hash: {metadata.DeterminismHash}",
                    Path.GetFileName(entry.Path),
                    true,
                    null);
            }
        }

        var canLoad = _selectedSaveIndex >= 0 &&
                      _selectedSaveIndex < _saveEntries.Count &&
                      _saveEntries[_selectedSaveIndex].Document is not null;
        return new SaveBrowserViewState(
            items,
            _savePage,
            pageCount,
            _savePage > 0,
            _savePage < pageCount - 1,
            canLoad,
            _saveError,
            detail);
    }

    private void MoveSaveSelection(int delta)
    {
        if (_saveEntries.Count == 0)
        {
            return;
        }

        _selectedSaveIndex = Math.Clamp(_selectedSaveIndex + delta, 0, _saveEntries.Count - 1);
        _savePage = _selectedSaveIndex / SavePageSize;
        BuildSaveButtons();
    }

    private void LoadSelectedSaveGame()
    {
        if (_selectedSaveIndex < 0 || _selectedSaveIndex >= _saveEntries.Count)
        {
            _saveError = "No save selected.";
            BuildSaveButtons();
            return;
        }

        var entry = _saveEntries[_selectedSaveIndex];
        if (entry.Document is null)
        {
            _saveError = entry.Error ?? "Save file is invalid.";
            BuildSaveButtons();
            return;
        }

        if (!TryLoadSaveGame(entry.Path, out var error))
        {
            _saveError = error;
            BuildSaveButtons();
        }
    }

    private void RunSaveSelfTest()
    {
        if (_match is null || _library is null || _table is null || _settings is null)
        {
            GD.Print("Vibecraft save selftest: FAILED (no active match)");
            return;
        }

        var path = Path.Combine(
            Path.GetTempPath(),
            $"vibecraft_save_selftest_{Guid.NewGuid():N}{SaveFormat.FileExtension}");
        var saved = false;
        var loaded = false;
        var hashOk = false;
        var advanced = false;
        var replayOk = false;
        var savedTick = _match.Tick;
        string? failure = null;
        try
        {
            saved = SaveGameToPath(path, out var document, out var error);
            if (!saved)
            {
                failure = error;
            }
            else
            {
                var loadedDocument = SaveGameFile.Load(path);
                loadedDocument.Validate();
                loaded = document is not null &&
                         loadedDocument.Metadata.Tick == _match.Tick &&
                         string.Equals(loadedDocument.Metadata.DeterminismHash, _match.DeterminismHash(), StringComparison.OrdinalIgnoreCase);
                var restored = SaveGameService.Restore(
                    loadedDocument,
                    _library,
                    _table,
                    _settings,
                    _campaignCatalog);
                hashOk = restored.Simulation.Tick == _match.Tick &&
                         string.Equals(
                             restored.Simulation.DeterminismHash(),
                             _match.DeterminismHash(),
                             StringComparison.OrdinalIgnoreCase);
                var before = restored.Simulation.Tick;
                for (var i = 0; i < 20 && restored.Simulation.Outcome == MatchOutcome.Ongoing; i++)
                {
                    restored.Simulation.Step();
                }

                advanced = restored.Simulation.Tick > before;
                var replay = restored.Recorder.Finish(restored.Simulation);
                var verification = ReplayVerifier.Verify(
                    replay,
                    _library,
                    _table,
                    _settings,
                    _campaignCatalog);
                replayOk = verification.Ok;
                if (!replayOk)
                {
                    failure = verification.Message;
                }
            }
        }
        catch (Exception exception)
        {
            failure = exception.Message;
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        var ok = saved && loaded && hashOk && advanced && replayOk;
        GD.Print(
            $"Vibecraft save selftest: {(ok ? "ok" : "FAILED")} tick={savedTick} saved={saved} " +
            $"loaded={loaded} hash={hashOk} advanced={advanced} replay={replayOk}" +
            (string.IsNullOrWhiteSpace(failure) ? string.Empty : $" error={failure}"));
    }

    private string? ResolveReplayArgument(string argument)
    {
        if (argument.Equals("latest", StringComparison.OrdinalIgnoreCase))
        {
            RefreshReplayEntries();
            return _replayEntries.FirstOrDefault(entry => entry.Document is not null)?.Path;
        }

        if (File.Exists(argument))
        {
            return Path.GetFullPath(argument);
        }

        var inReplayDirectory = Path.Combine(_replaysDirectory, argument);
        if (File.Exists(inReplayDirectory))
        {
            return inReplayDirectory;
        }

        var inShowcaseDirectory = Path.Combine(_showcaseReplaysDirectory, argument);
        return File.Exists(inShowcaseDirectory) ? inShowcaseDirectory : null;
    }

    private void RefreshReplayEntries()
    {
        _replayEntries.Clear();
        try
        {
            if (_replaysDirectory.Length > 0)
            {
                Directory.CreateDirectory(_replaysDirectory);
            }

            var paths = new List<string>();
            foreach (var directory in new[] { _replaysDirectory, _showcaseReplaysDirectory })
            {
                if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                {
                    continue;
                }

                paths.AddRange(Directory.EnumerateFiles(directory, "*" + ReplayFormat.FileExtension));
            }

            foreach (var path in paths
                         .Distinct(StringComparer.Ordinal)
                         .OrderByDescending(File.GetLastWriteTimeUtc)
                         .ThenBy(path => path, StringComparer.Ordinal))
            {
                try
                {
                    _replayEntries.Add(new ReplayBrowserEntry(path, ReplayFile.Load(path), null));
                }
                catch (Exception exception)
                {
                    _replayEntries.Add(new ReplayBrowserEntry(path, null, exception.Message));
                }
            }
        }
        catch (Exception exception)
        {
            _replayError = $"Could not read replay directory: {exception.Message}";
        }

        if (_replayEntries.Count == 0)
        {
            _selectedReplayIndex = 0;
            _replayPage = 0;
        }
        else
        {
            _selectedReplayIndex = Math.Clamp(_selectedReplayIndex, 0, _replayEntries.Count - 1);
            var maxPage = (_replayEntries.Count - 1) / ReplayPageSize;
            _replayPage = Math.Clamp(_replayPage, 0, maxPage);
        }
    }

    private void InitializeUiViews()
    {
        var palette = UiPalette.Create(_highContrast);
        _mainMenuView = AddUiView<MainMenuView>("res://UI/MainMenuView.tscn");
        _skirmishLobbyView = AddUiView<SkirmishLobbyView>("res://UI/SkirmishLobbyView.tscn");
        _campaignHubView = AddUiView<CampaignHubView>("res://UI/CampaignHubView.tscn");
        _commandDeckView = AddUiView<CommandDeckView>("res://UI/CommandDeckView.tscn");
        _coopCampaignView = AddUiView<CoopCampaignView>("res://UI/CoopCampaignView.tscn");
        _battleHudView = AddUiView<BattleHudView>("res://UI/BattleHudView.tscn");
        _battleHudView.ZIndex = -5;
        _missionSummaryView = AddUiView<MissionSummaryView>("res://UI/MissionSummaryView.tscn");
        InitializeCinematicUi();

        // Battlefield overlays live between the 3D world (-10) and the HUD (-5), and
        // are clipped to the playfield so health bars and rings cannot draw over the
        // top bar or bottom command console.
        _worldOverlayClip = new Control
        {
            Name = "WorldOverlayClip",
            Position = new Vector2(0f, TopBarRect.End.Y),
            Size = new Vector2(MapViewSize.X, BottomConsoleRect.Position.Y - TopBarRect.End.Y),
            ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = -7,
            Visible = false
        };
        AddChild(_worldOverlayClip);
        _worldOverlayCanvas = new WorldOverlayCanvas
        {
            Name = "WorldOverlayCanvas",
            Position = new Vector2(0f, -TopBarRect.End.Y),
            Size = MapViewSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            DrawOverlays = DrawWorldOverlays
        };
        _worldOverlayClip.AddChild(_worldOverlayCanvas);

        _mainMenuView.Configure(
            palette,
            _gameFonts,
            id => id == "__menu_background__" ? GetEnvironmentTexture("keyart_bg_hearthline_default") : GetEnvironmentTexture(id),
            OpenCampaignHub,
            OpenSkirmishLobby,
            OpenMultiplayerLobby,
            () =>
            {
                _overlayReturnToTitle = true;
                _saveError = string.Empty;
                _audio?.PlaySfx("ui_open");
                OpenSaveBrowser();
            },
            () =>
            {
                _overlayReturnToTitle = true;
                _replayError = string.Empty;
                _audio?.PlaySfx("ui_open");
                OpenReplayBrowser();
            },
            () =>
            {
                _overlayReturnToTitle = true;
                _codexTab = CodexTab.TechTrees;
                _codexGuided = false;
                OpenCodexScreen();
            },
            () =>
            {
                _overlayReturnToTitle = true;
                OpenSettingsScreen();
            },
            () => GetTree().Quit(),
            faction => _audio?.PlaySfx("confirm"),
            () => _updates?.Check(),
            () => _updates?.Install(),
            OpenUpdateReleasePage,
            () => OpenMapEditor());
        if (_updates is not null)
        {
            _mainMenuView.SetUpdateState(_updates.State);
            _lastUpdateState = _updates.State;
        }

        _skirmishLobbyView.Configure(
            palette,
            _gameFonts,
            id => id == "__menu_background__"
                ? GetEnvironmentTexture("keyart_bg_hearthline_default")
                : id.StartsWith("keyart_bg_", StringComparison.OrdinalIgnoreCase)
                    ? GetEnvironmentTexture(id)
                    : GetScenarioPreviewTexture(id),
            OpenTitleScreen,
            mode =>
            {
                _menuMode = mode switch
                {
                    LobbyMode.OneVsOne => SkirmishMode.OneVsOne,
                    LobbyMode.OneVsTwo => SkirmishMode.OneVsTwo,
                    LobbyMode.OneVsMany => SkirmishMode.OneVsMany,
                    LobbyMode.FreeForAll => SkirmishMode.FreeForAll,
                    LobbyMode.AiVsAi => SkirmishMode.AiVsAi,
                    _ => SkirmishMode.Experiment
                };
                if (_menuMode == SkirmishMode.OneVsTwo)
                {
                    _menuTeamAiCount = 2;
                }

                EnsureMenuScenario();
                RefreshLobbyView();
            },
            delta =>
            {
                MenuAiCount += delta;
                EnsureMenuScenario();
                RefreshLobbyView();
            },
            raceId =>
            {
                var index = Array.IndexOf(RaceOrder, raceId);
                if (index >= 0)
                {
                    _menuHumanRaceIndex = index;
                }

                RefreshLobbyView();
            },
            () =>
            {
                _menuFirstAiRaceIndex = (_menuFirstAiRaceIndex + 1) % RaceOrder.Length;
                RefreshLobbyView();
            },
            direction =>
            {
                CycleLobbyMap(direction);
                RefreshLobbyView();
            },
            difficulty =>
            {
                _menuDifficulty = ParseMenuDifficulty(difficulty);
                RefreshLobbyView();
            },
            (aiIndex, difficulty) =>
            {
                SetMenuAiDifficulty(aiIndex, ParseMenuDifficulty(difficulty));
                RefreshLobbyView();
            },
            StartSelectedSkirmish,
            () =>
            {
                _overlayReturnToTitle = false;
                _replayError = string.Empty;
                _audio?.PlaySfx("ui_open");
                OpenReplayBrowser();
            },
            () =>
            {
                _overlayReturnToTitle = false;
                OpenSettingsScreen();
            },
            () =>
            {
                _overlayReturnToTitle = false;
                _codexTab = CodexTab.Manual;
                _codexManualPage = 0;
                OpenCodexScreen();
            },
            CycleUiScale,
            ToggleHighContrast);

        _campaignHubView.Configure(
            palette,
            _gameFonts,
            GetEnvironmentTexture("keyart_bg_hearthline_default"),
            _campaignCatalog ?? throw new InvalidOperationException("Campaign catalog unavailable."),
            _library ?? throw new InvalidOperationException("Match library unavailable."),
            () => _campaignProgress ?? new CampaignProgress(),
            () => _selectedCampaignIndex,
            index =>
            {
                if (_campaignCatalog is null || index < 0 || index >= _campaignCatalog.Missions.Count)
                {
                    return;
                }

                _selectedCampaignIndex = index;
                if (_campaignProgress is not null)
                {
                    _campaignProgress.LastSelectedMissionId = _campaignCatalog.Missions[index].Id;
                }

                _campaignHubView?.Refresh();
            },
            () => _campaignGroupId,
            SelectCampaignGroup,
            index => StartCampaignMission(index),
            OpenTitleScreen,
            mission =>
            {
                var speaker = mission.Dialogue.FirstOrDefault()?.Speaker;
                if (!string.IsNullOrWhiteSpace(speaker))
                {
                    var exact = GetPortraitTexture(PortraitIdForSpeaker(speaker));
                    if (exact is not null)
                    {
                        return exact;
                    }
                }

                return GetPortraitTexture(PortraitIdForRace(mission.RaceId));
            },
            missionId => _campaignProgress is not null &&
                         _campaignProgress.MissionDifficulties.TryGetValue(missionId, out var selectedDifficulty)
                ? selectedDifficulty
                : CampaignDifficulty.Standard,
            (missionId, difficulty) =>
            {
                if (_campaignProgress is null)
                {
                    return;
                }

                _campaignProgress.RecordDifficulty(missionId, difficulty);
                _campaignProgress.LastSelectedMissionId = missionId;
                CampaignProgressStore.Save(_campaignProgressPath, _campaignProgress);
            });
        ConfigureCampaignHubExtras();
        ConfigureCommandDeckView(palette);

        if (_coopCampaignView is not null)
        {
            _coopCampaignView.Configure(
                palette,
                _gameFonts,
                GetEnvironmentTexture("keyart_bg_hearthline_default"),
                new CoopCampaignCallbacks(
                    OnBack: OpenMultiplayerLobby,
                    OnHost: HostCoopCampaignRoom,
                    OnJoin: JoinCoopCampaignRoom,
                    OnLeave: LeaveOnlineRoom,
                    OnStart: StartOnlineMatchFromLobby,
                    OnReady: ready => _mpClient?.SetReady(ready),
                    OnSelectMission: SelectCoopCampaignMission,
                    OnDifficulty: SetCoopCampaignDifficulty,
                    OnAllowAiPartner: allow =>
                    {
                        _mpHost?.SetCoopOptions(allow, null);
                        RefreshCoopCampaignView();
                    },
                    OnCycleCommanderRace: CycleCoopCommanderRace,
                    OnCopyInvite: CopyOnlineInvite,
                    OnChat: text => SendOnlineChat(text)));
        }

        _battleHudView.Configure(palette, _gameFonts);
        _battleHudView.UnitChipClicked += SelectUnitFromHudChip;
        _missionSummaryView.Configure(palette, _gameFonts, HandleMissionSummaryAction);
        InitializeGameMenuUi();
        _codexView = AddUiView<CodexView>("res://UI/CodexView.tscn");
        _codexView.Configure(
            palette,
            _gameFonts,
            _assetsRoot,
            TryGetCodexPortrait,
            GetEntityIconTexture,
            GetEnvironmentTexture,
            SelectCodexTab,
            SelectCodexRace,
            SelectCodexEntry,
            OpenCodexEntryDetails,
            ViewCodexEntryInTree,
            SetCodexGuided,
            SetCodexGuideStep,
            SetCodexManualPage,
            ReturnToSkirmishMenu);
        _replayBrowserView = AddUiView<ReplayBrowserView>("res://UI/ReplayBrowserView.tscn");
        _replayBrowserView.Configure(
            palette,
            _gameFonts,
            index =>
            {
                _selectedReplayIndex = index;
                BuildReplayButtons();
            },
            () =>
            {
                _replayPage = Math.Max(0, _replayPage - 1);
                BuildReplayButtons();
            },
            () =>
            {
                var pageCount = Math.Max(1, (_replayEntries.Count + ReplayPageSize - 1) / ReplayPageSize);
                _replayPage = Math.Min(pageCount - 1, _replayPage + 1);
                BuildReplayButtons();
            },
            WatchSelectedReplay,
            () =>
            {
                _replayError = string.Empty;
                RefreshReplayEntries();
                _replayPage = 0;
                _selectedReplayIndex = 0;
                BuildReplayButtons();
            },
            ReturnToSkirmishMenu);
        _saveBrowserView = AddUiView<SaveBrowserView>("res://UI/SaveBrowserView.tscn");
        _saveBrowserView.Configure(
            palette,
            _gameFonts,
            index =>
            {
                _selectedSaveIndex = index;
                BuildSaveButtons();
            },
            () =>
            {
                _savePage = Math.Max(0, _savePage - 1);
                BuildSaveButtons();
            },
            () =>
            {
                var pageCount = Math.Max(1, (_saveEntries.Count + SavePageSize - 1) / SavePageSize);
                _savePage = Math.Min(pageCount - 1, _savePage + 1);
                BuildSaveButtons();
            },
            LoadSelectedSaveGame,
            () =>
            {
                _saveError = string.Empty;
                RefreshSaveEntries();
                _savePage = 0;
                _selectedSaveIndex = 0;
                BuildSaveButtons();
            },
            ReturnFromSaveBrowser);
        _settingsView = AddUiView<SettingsView>("res://UI/SettingsView.tscn");
        _settingsView.Configure(
            palette,
            _gameFonts,
            index =>
            {
                _selectedHotkeyIndex = index;
                _capturingHotkeyActionId = null;
                _capturingHotkeySlot = -1;
                _settingsError = string.Empty;
                _settingsMessage = string.Empty;
                BuildSettingsButtons();
            },
            () =>
            {
                ChangeHotkeyPage(-1);
                BuildSettingsButtons();
            },
            () =>
            {
                ChangeHotkeyPage(1);
                BuildSettingsButtons();
            },
            (actionId, slot) =>
            {
                StartHotkeyCapture(actionId, slot);
                BuildSettingsButtons();
            },
            (actionId, slot) =>
            {
                ClearHotkeySlot(actionId, slot);
                BuildSettingsButtons();
            },
            () =>
            {
                ResetHotkeyProfile();
                BuildSettingsButtons();
            },
            ReturnToSkirmishMenu);
        ConfigureMapEditorView();
        UpdateScreenViews();
        // Collect transient C# wrappers for created theme resources now while the engine is alive.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private T AddUiView<T>(string scenePath) where T : Control, new()
    {
        T view;
        try
        {
            var scene = GD.Load<PackedScene>(scenePath);
            view = scene is not null ? scene.Instantiate<T>() : new T();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"UI view load fallback for {scenePath}: {exception.Message}");
            view = new T();
        }

        view.Visible = false;
        AddChild(view);
        return view;
    }

    private void OpenTitleScreen()
    {
        _overlayReturnToTitle = false;
        _screen = ScreenMode.Title;
        _world?.SetWorldVisible(false);
        _audio?.PlayMusic("menu");
        _audio?.PlayAmbient("ambient");
        _mainMenuView?.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
        _mainMenuView?.SetCampaignProgress(_campaignProgress?.CompletedMissionIds.Count ?? 0, _campaignCatalog?.Missions.Count ?? 0);
        _mainMenuView?.ShowFaction("hearthline_default");
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = "Vibecraft - The Hearthline";
        RequestRedraw();
        MaybeStartAutomaticUpdateCheck();
    }

    private async void RunScreenshotCapture(string path, int delayFrames, double waitSeconds)
    {
        try
        {
            for (var i = 0; i < delayFrames; i++)
            {
                await ToSignal(RenderingServer.Singleton, "frame_post_draw");
            }

            if (waitSeconds > 0.0)
            {
                var deadline = Time.GetTicksMsec() + (ulong)Math.Ceiling(waitSeconds * 1000.0);
                var lastSkippedSequence = string.Empty;
                while (Time.GetTicksMsec() < deadline)
                {
                    if (_screenshotSkipStory && _match is not null)
                    {
                        if (_match.StoryDirector.ActiveChoice is not null)
                        {
                            OnStorySkipRequested();
                        }
                        else if (_match.StoryDirector.CurrentDialogue is not null)
                        {
                            OnStoryContinueRequested();
                        }
                        else
                        {
                            var activeSequence = _match.StoryDirector.ActiveSequenceIds.FirstOrDefault();
                            if (!string.IsNullOrWhiteSpace(activeSequence) &&
                                !string.Equals(activeSequence, lastSkippedSequence, StringComparison.Ordinal))
                            {
                                lastSkippedSequence = activeSequence;
                                OnStorySkipRequested();
                            }
                        }
                    }

                    await ToSignal(RenderingServer.Singleton, "frame_post_draw");
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                if (_match is not null && _screen == ScreenMode.Battle)
                {
                    _lastObservation = _match.Observe(_localPlayerId);
                    UpdateStoryPresentation(0.016, force: true);
                }

                await ToSignal(RenderingServer.Singleton, "frame_post_draw");
            }

            RenderingServer.ForceDraw();
            var image = GetViewport().GetTexture().GetImage();
            var fullPath = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var error = image.SavePng(fullPath);
            GD.Print(error == Error.Ok
                ? $"Vibecraft screenshot: ok path={fullPath} size={image.GetWidth()}x{image.GetHeight()}"
                : $"Vibecraft screenshot: error - SavePng failed: {error}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Vibecraft screenshot: error - {exception.Message}");
        }

        GetTree().Quit();
    }

    private async void RunUnitRenderMode(string outputDir)
    {
        var rendered = 0;
        var expected = _library?.Catalog.Units.Count ?? 0;
        try
        {
            if (_library is null)
            {
                GD.PrintErr("Vibecraft unit renders: error - catalog unavailable");
                GetTree().Quit(1);
                return;
            }

            var fullDir = Path.GetFullPath(outputDir);
            Directory.CreateDirectory(fullDir);
            var host = new Control
            {
                Name = "UnitRenderHost",
                Position = Vector2.Zero,
                Size = new Vector2(256f, 256f)
            };
            AddChild(host);
            var preview = new CodexModelPreview
            {
                AutoRotate = false,
                Position = Vector2.Zero,
                Size = new Vector2(256f, 256f)
            };
            host.AddChild(preview);
            preview.Configure(_assetsRoot, UiPalette.Create(false));

            foreach (var raceId in RaceOrder)
            {
                if (!_library.Catalog.Races.TryGetValue(raceId, out var race))
                {
                    continue;
                }

                foreach (var unitId in race.UnitIds)
                {
                    if (!preview.ShowModel(unitId, false, CodexView.RaceAccent(raceId)))
                    {
                        GD.PrintErr($"Vibecraft unit render: error - model unavailable for {unitId}");
                        continue;
                    }

                    for (var i = 0; i < 6; i++)
                    {
                        await ToSignal(RenderingServer.Singleton, "frame_post_draw");
                    }

                    var image = preview.CaptureRenderStageImage(256);
                    if (image is null)
                    {
                        GD.PrintErr($"Vibecraft unit render: error - capture failed for {unitId}");
                        continue;
                    }

                    if (image.GetWidth() != 256 || image.GetHeight() != 256)
                    {
                        image.Resize(256, 256, Image.Interpolation.Lanczos);
                    }

                    var file = Path.Combine(fullDir, unitId.Replace('.', '-').ToLowerInvariant() + ".png");
                    var error = image.SavePng(file);
                    if (error != Error.Ok)
                    {
                        GD.PrintErr($"Vibecraft unit render: error - SavePng failed for {unitId}: {error}");
                        continue;
                    }

                    rendered++;
                    GD.Print($"Vibecraft unit render: ok {unitId} -> {file}");
                }
            }

            GD.Print($"Vibecraft unit renders: {(rendered == expected && expected > 0 ? "ok" : "error")} count={rendered}/{expected}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Vibecraft unit renders: error - {exception.Message}");
        }

        GetTree().Quit(rendered == expected && expected > 0 ? 0 : 1);
    }

    private void MaybeStartAutomaticUpdateCheck()
    {
        if (_updateAutoCheckStarted || _updates is null || DisplayServer.GetName() == "headless" ||
            !string.IsNullOrWhiteSpace(_screenshotPath) || !string.IsNullOrWhiteSpace(_renderUnitsDir))
        {
            return;
        }

        _updateAutoCheckStarted = true;
        _updates.Check();
    }

    private void OpenUpdateReleasePage()
    {
        var url = _updates?.State.ReleaseUrl;
        if (string.IsNullOrWhiteSpace(url) ||
            !url.StartsWith("https://github.com/feiteira/Vibecraft/releases", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var result = OS.ShellOpen(url);
        if (result != Error.Ok)
        {
            GD.PrintErr($"Could not open release page '{url}': {result}");
        }
    }

    private void PollUpdates()
    {
        if (_updates is null)
        {
            return;
        }

        var state = _updates.State;
        if (!state.Equals(_lastUpdateState))
        {
            _lastUpdateState = state;
            _mainMenuView?.SetUpdateState(state);
        }

        if (!_updateRestartRequested && _updates.HasPendingLaunch)
        {
            if (_updates.TryLaunchUpdater(out var error))
            {
                _updateRestartRequested = true;
                GD.Print($"Vibecraft update: launched installer for v{state.LatestVersion ?? "?"}; restarting.");
                GetTree().Quit();
            }
            else if (!string.IsNullOrEmpty(error))
            {
                GD.PrintErr($"Vibecraft update: could not start installer: {error}");
            }
        }
    }

    private void OpenSkirmishLobby()
    {
        _overlayReturnToTitle = false;
        _screen = ScreenMode.Menu;
        _world?.SetWorldVisible(false);
        _audio?.PlayMusic("menu");
        _audio?.PlayAmbient("ambient");
        EnsureMenuScenario();
        RefreshLobbyView();
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = "Vibecraft - Skirmish Lobby";
        RequestRedraw();
    }

    private void OpenCampaignHub()
    {
        _overlayReturnToTitle = false;
        _screen = ScreenMode.Campaign;
        _activeMissionIsCustom = false;
        _activeCustomCampaign = null;
        _activeCustomProgress = null;
        _activeCustomProgressPath = string.Empty;
        _world?.SetWorldVisible(false);
        _audio?.PlaySfx("ui_open");
        _audio?.PlayMusic("campaign");
        _campaignHubView?.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = "Vibecraft - Campaign";
        RequestRedraw();
    }

    private void RefreshLobbyView()
    {
        _skirmishLobbyView?.Refresh(BuildLobbyState());
    }

    private LobbyState BuildLobbyState()
    {
        EnsureMenuScenario();
        var scenario = _library?.Scenarios.FirstOrDefault(candidate => candidate.Id == _menuScenarioId) ?? _library?.DefaultScenario;
        var participants = new List<LobbyParticipant>();
        var participantError = string.Empty;
        if (scenario is not null)
        {
            var built = BuildMenuParticipants(scenario, out participantError);
            foreach (var participant in built)
            {
                var raceName = _library?.Catalog.GetRace(participant.RaceId).Name ?? participant.RaceId;
                var teamLabel = _menuMode switch
                {
                    SkirmishMode.FreeForAll => "Free-for-all",
                    SkirmishMode.Experiment => "Experiment",
                    SkirmishMode.AiVsAi => _menuAiVsAiCount <= 2
                        ? participant.TeamId == 0 ? "AI side 1" : "AI side 2"
                        : "Free-for-all",
                    _ => $"Team {participant.TeamId}"
                };
                var difficultyLabel = participant.IsHuman
                    ? string.Empty
                    : (_menuMode == SkirmishMode.AiVsAi
                        ? _menuAiDifficulties[Math.Clamp(participant.PlayerId, 0, _menuAiDifficulties.Length - 1)]
                        : _menuDifficulty).ToString();
                participants.Add(new LobbyParticipant(
                    participant.PlayerId,
                    participant.IsHuman
                        ? "You"
                        : _menuMode == SkirmishMode.AiVsAi
                            ? $"AI {participant.PlayerId + 1}"
                            : $"AI {participant.PlayerId}",
                    participant.RaceId,
                    raceName,
                    participant.TeamId,
                    ColorForPlayer(participant.PlayerId),
                    teamLabel,
                    difficultyLabel));
            }
        }

        var humanRaceId = RaceOrder[_menuHumanRaceIndex % RaceOrder.Length];
        var firstAiRaceId = RaceOrder[_menuFirstAiRaceIndex % RaceOrder.Length];
        var loamNodes = scenario?.Nodes.Count(node => node.Kind == ResourceKind.Loam) ?? 0;
        var lumenNodes = scenario?.Nodes.Count(node => node.Kind == ResourceKind.Lumen) ?? 0;
        var state = new LobbyState(
            _menuMode switch
            {
                SkirmishMode.OneVsOne => LobbyMode.OneVsOne,
                SkirmishMode.OneVsTwo => LobbyMode.OneVsTwo,
                SkirmishMode.OneVsMany => LobbyMode.OneVsMany,
                SkirmishMode.FreeForAll => LobbyMode.FreeForAll,
                SkirmishMode.AiVsAi => LobbyMode.AiVsAi,
                _ => LobbyMode.Experiment
            },
            _menuTeamAiCount,
            _menuFfaAiCount,
            MenuUsesAiCount,
            MenuAiCount,
            MenuAiCountMin,
            MenuAiCountMax,
            TotalMenuSlots,
            humanRaceId,
            _library?.Catalog.GetRace(humanRaceId).Name ?? humanRaceId,
            firstAiRaceId,
            _library?.Catalog.GetRace(firstAiRaceId).Name ?? firstAiRaceId,
            scenario?.Id ?? string.Empty,
            scenario?.Name ?? "No map",
            scenario?.Grid.Width ?? 0,
            scenario?.Grid.Height ?? 0,
            scenario?.MaxPlayers ?? 0,
            loamNodes,
            lumenNodes,
            _menuDifficulty.ToString(),
            participants,
            participantError,
            _menuError,
            Mathf.RoundToInt(_uiScale * 100f),
            _highContrast,
            _campaignCatalog?.Missions.Count ?? 0,
            scenario is not null && GetScenarioPreviewTexture(scenario.Id) is not null);
        return state;
    }

    private void CycleLobbyMap(int direction)
    {
        if (_library is null)
        {
            return;
        }

        EnsureMenuScenario();
        var compatible = _library.Scenarios
            .Where(scenario => scenario.MaxPlayers >= TotalMenuSlots)
            .OrderBy(scenario => scenario.Id, StringComparer.Ordinal)
            .ToArray();
        if (compatible.Length == 0)
        {
            return;
        }

        var index = Array.FindIndex(compatible, scenario => scenario.Id == _menuScenarioId);
        if (index < 0)
        {
            index = 0;
        }

        var step = direction < 0 ? -1 : 1;
        _menuScenarioId = compatible[(index + step + compatible.Length * 2) % compatible.Length].Id;
    }

    private void RefreshUiViewsAfterAccessibilityChange()
    {
        var palette = UiPalette.Create(_highContrast);
        _mainMenuView?.ApplyPalette(palette, _gameFonts);
        _mainMenuView?.SetCampaignProgress(_campaignProgress?.CompletedMissionIds.Count ?? 0, _campaignCatalog?.Missions.Count ?? 0);
        if (_screen == ScreenMode.Campaign)
        {
            _campaignHubView?.ApplyPalette(palette, _gameFonts);
        }

        if (_screen == ScreenMode.CommandDeck)
        {
            _commandDeckView?.ApplyPalette(palette, _gameFonts);
        }

        if (_screen == ScreenMode.Menu)
        {
            RefreshLobbyView();
        }

        _battleHudView?.ApplyPalette(palette, _gameFonts);
        _storyOverlayView?.ApplyPalette(palette, _gameFonts);
        _missionSummaryView?.ApplyPalette(palette, _gameFonts);
        _gameMenuView?.ApplyPalette(palette, _gameFonts);
        _codexView?.ApplyPalette(palette, _gameFonts);
        _replayBrowserView?.ApplyPalette(palette, _gameFonts);
        _saveBrowserView?.ApplyPalette(palette, _gameFonts);
        _settingsView?.ApplyPalette(palette, _gameFonts);
        _mapEditorView?.ApplyPalette(palette, _gameFonts);
        _editorPlaytestDebuggerView?.ApplyPalette(palette, _gameFonts);
    }

    private void UpdateScreenViews()
    {
        var showTitle = _screen == ScreenMode.Title;
        var showLobby = _screen == ScreenMode.Menu;
        var showCampaign = _screen == ScreenMode.Campaign;
        var showCommandDeck = _screen == ScreenMode.CommandDeck;
        var showBattleHud = _screen == ScreenMode.Battle && _replayPlayer is null && !_storyHudSuppressed;
        var showEditor = _screen == ScreenMode.MapEditor;
        if (_mainMenuView is not null) _mainMenuView.Visible = showTitle;
        if (_skirmishLobbyView is not null) _skirmishLobbyView.Visible = showLobby;
        if (_campaignHubView is not null) _campaignHubView.Visible = showCampaign;
        if (_commandDeckView is not null) _commandDeckView.Visible = showCommandDeck;
        if (_multiplayerLobbyView is not null) _multiplayerLobbyView.Visible = _screen == ScreenMode.Multiplayer;
        if (_coopCampaignView is not null) _coopCampaignView.Visible = _screen == ScreenMode.CoopCampaign;
        if (_battleHudView is not null) _battleHudView.Visible = showBattleHud;
        if (_gameMenuView is not null) _gameMenuView.Visible = _screen == ScreenMode.Battle && _gameMenuOpen;
        if (_missionSummaryView is not null) _missionSummaryView.Visible = _screen == ScreenMode.Results;
        if (_mapEditorView is not null) _mapEditorView.Visible = showEditor;
        if (_worldOverlayClip is not null)
        {
            _worldOverlayClip.Visible = showBattleHud || showEditor;
            if (showEditor)
            {
                _worldOverlayClip.Position = Vector2.Zero;
                _worldOverlayClip.Size = MapViewSize;
                if (_worldOverlayCanvas is not null)
                {
                    _worldOverlayCanvas.Position = Vector2.Zero;
                    _worldOverlayCanvas.Size = MapViewSize;
                }
            }
            else if (showBattleHud)
            {
                _worldOverlayClip.Position = new Vector2(0f, TopBarRect.End.Y);
                _worldOverlayClip.Size = new Vector2(MapViewSize.X, BottomConsoleRect.Position.Y - TopBarRect.End.Y);
                if (_worldOverlayCanvas is not null)
                {
                    _worldOverlayCanvas.Position = new Vector2(0f, -TopBarRect.End.Y);
                    _worldOverlayCanvas.Size = MapViewSize;
                }
            }
        }
        if (_codexView is not null) _codexView.Visible = _screen == ScreenMode.Codex;
        if (_replayBrowserView is not null) _replayBrowserView.Visible = _screen == ScreenMode.Replays;
        if (_saveBrowserView is not null) _saveBrowserView.Visible = _screen == ScreenMode.Saves;
        if (_settingsView is not null) _settingsView.Visible = _screen == ScreenMode.Settings;
    }

    private void UpdateBattleHudView()
    {
        if (_battleHudView is null)
        {
            return;
        }

        _battleHudView.UpdateSnapshot(BuildBattleHudSnapshot());
    }

    private BattleHudSnapshot BuildBattleHudSnapshot()
    {
        if (_match is null || _lastObservation is null || _content is null ||
            _screen != ScreenMode.Battle || _replayPlayer is not null)
        {
            return new BattleHudSnapshot(false, _humanRaceId, "", "", "", "", Colors.White, false, "", "", "", "", 1f, "", null, Colors.White);
        }

        var economy = _lastObservation.Economy;
        var race = _humanRaceId;
        string signature;
        Color signatureColor;
        switch (race)
        {
            case "choir":
            {
                var biome = string.IsNullOrEmpty(economy.SuccessionBiomeId) ? "none" : economy.SuccessionBiomeId;
                var pending = string.IsNullOrEmpty(economy.PendingSuccessionBiomeId)
                    ? string.Empty
                    : $" → {economy.PendingSuccessionBiomeId} {MathF.Ceiling(economy.SuccessionTransitionTicks / 20f):0}s";
                signature = $"Biomass {economy.Biomass}  ·  Seeds {economy.SeedCharges}/{economy.SeedChargeCap}  ·  Canopy {biome}{pending}";
                signatureColor = new Color("9fd8c2");
                break;
            }
            case "rorgh":
            {
                var perspectives = (economy.PerspectiveEarthans ? "E" : "-") + (economy.PerspectiveChoir ? "C" : "-") + (economy.PerspectiveUnwritten ? "U" : "-");
                signature = $"Testimony E{economy.TestimonyEarthans} C{economy.TestimonyChoir} U{economy.TestimonyUnwritten}  ·  Perspectives {perspectives}";
                signatureColor = new Color("f0d58a");
                break;
            }
            case "unwritten":
                signature = $"Insight {economy.Insight}  ·  Debt {economy.AdvanceDebtLoam}/{economy.AdvanceDebtLumen} due {economy.AdvanceDueTicks / 20f:0}s  ·  Rev {(economy.RevisionCooldownTicks <= 0 ? "ready" : $"{economy.RevisionCooldownTicks / 20f:0}s")}";
                signatureColor = new Color("9fe8ff");
                break;
            default:
            {
                var edict = string.IsNullOrEmpty(economy.EdictId) ? "none" : economy.EdictId;
                signature = $"Edict {edict}  ·  Banners {(economy.CallBannersCooldownTicks <= 0 ? "ready" : $"{MathF.Ceiling(economy.CallBannersCooldownTicks / 20f):0}s")}  ·  Census {(economy.CensusCooldownTicks <= 0 ? "ready" : $"{MathF.Ceiling(economy.CensusCooldownTicks / 20f):0}s")}";
                signatureColor = new Color("ffd166");
                break;
            }
        }

        var selection = BuildHudSelection();
        return new BattleHudSnapshot(
            true,
            race,
            $"Loam {economy.Loam}",
            $"Lumen {economy.Lumen}",
            $"Supply {economy.SupplyUsed}/{economy.SupplyCap}",
            signature,
            signatureColor,
            selection.Show,
            selection.Title,
            selection.Subtitle,
            selection.Details,
            selection.Queue,
            selection.HpRatio,
            selection.HpText,
            selection.Portrait,
            selection.FrameColor,
            selection.ShowTaskProgress,
            selection.TaskProgressRatio,
            selection.TaskProgressText,
            selection.TaskProgressColor,
            selection.UnitChips,
            selection.SubgroupSummary,
            selection.PortraitVideo,
            _lastObservation.AllowedUnits,
            _lastObservation.AllowedBuildings,
            _lastObservation.AllowedUpgrades,
            _lastObservation.AllowedAddons);
    }

    private sealed record HudSelection(
        bool Show,
        string Title,
        string Subtitle,
        string Details,
        string Queue,
        float HpRatio,
        string HpText,
        Texture2D? Portrait,
        Color FrameColor,
        bool ShowTaskProgress = false,
        float TaskProgressRatio = 0f,
        string TaskProgressText = "",
        Color TaskProgressColor = default,
        IReadOnlyList<BattleHudUnitChip>? UnitChips = null,
        string SubgroupSummary = "",
        PortraitAnimation? PortraitVideo = null);

    private sealed record PortraitVideoMetadata(string File, int Columns, int Rows, int Frames, float Fps);

    private HudSelection BuildHudSelection()
    {
        if (_match is null || _content is null)
        {
            return new HudSelection(false, "", "", "", "", 1f, "", null, Colors.White);
        }

        var tickRate = Math.Max(1, _match.Catalog.TickRate);
        if (_selectedEnemyUnitId is int selectedEnemyUnitId &&
            _match.Units.FirstOrDefault(unit => unit.Id == selectedEnemyUnitId && unit.IsAlive && unit.OwnerId != _localPlayerId) is { } enemyUnit)
        {
            var owner = _match.Players.FirstOrDefault(player => player.Id == enemyUnit.OwnerId);
            var ownerRace = owner is null ? "Enemy" : _match.Catalog.GetRace(owner.RaceId).Name;
            var shield = enemyUnit.MaxShield > 0 ? $" · Shield {enemyUnit.Shield}/{enemyUnit.MaxShield}" : string.Empty;
            return new HudSelection(
                true,
                $"Enemy {enemyUnit.Definition.Name}",
                $"{ownerRace} unit · {enemyUnit.Definition.Role}",
                $"HP {enemyUnit.Hp}/{enemyUnit.MaxHp}{shield} · Armor {_match.GetUnitArmorTotal(enemyUnit)} · {enemyUnit.Definition.MovementClass}",
                string.Empty,
                enemyUnit.MaxHp > 0 ? enemyUnit.Hp / (float)enemyUnit.MaxHp : 0f,
                $"{enemyUnit.Hp}/{enemyUnit.MaxHp}",
                GetEntityPortraitTexture(enemyUnit.Definition.Id, enemyUnit.Definition.RaceId),
                new Color("ff6b5e"),
                PortraitVideo: GetEntityPortraitVideo(enemyUnit.Definition.Id, enemyUnit.Definition.RaceId));
        }

        if (_selectedEnemyBuildingId is int selectedEnemyBuildingId &&
            _match.Buildings.FirstOrDefault(building => building.Id == selectedEnemyBuildingId && building.IsAlive && building.OwnerId != _localPlayerId) is { } enemyBuilding)
        {
            var owner = _match.Players.FirstOrDefault(player => player.Id == enemyBuilding.OwnerId);
            var ownerRace = owner is null ? "Enemy" : _match.Catalog.GetRace(owner.RaceId).Name;
            return new HudSelection(
                true,
                $"Enemy {enemyBuilding.Definition.Name}",
                $"{ownerRace} structure · {enemyBuilding.Definition.Role}",
                $"HP {enemyBuilding.Hp}/{enemyBuilding.MaxHp} · Armor {_match.GetBuildingArmorTotal(enemyBuilding)}",
                string.Empty,
                enemyBuilding.MaxHp > 0 ? enemyBuilding.Hp / (float)enemyBuilding.MaxHp : 0f,
                $"{enemyBuilding.Hp}/{enemyBuilding.MaxHp}",
                GetEntityPortraitTexture(enemyBuilding.Definition.Id, enemyBuilding.Definition.RaceId),
                new Color("ff6b5e"),
                PortraitVideo: GetEntityPortraitVideo(enemyBuilding.Definition.Id, enemyBuilding.Definition.RaceId));
        }

        if (_selectedNodeId is int selectedNodeId &&
            _match.Nodes.FirstOrDefault(node => node.Id == selectedNodeId) is { } selectedNode)
        {
            var nodeName = selectedNode.Kind == ResourceKind.Loam ? "Loam Bed" : "Hearthwell";
            var status = selectedNode.Remaining <= 0
                ? "Depleted"
                : selectedNode.Kind == ResourceKind.Lumen
                    ? _lastObservation?.Nodes.FirstOrDefault(node => node.NodeId == selectedNode.Id)?.HasOwnHearthtap == true
                        ? "Opened by your Hearthtap"
                        : "Needs a completed Hearthtap"
                    : "Gathered by workers";
            var nodeGameId = selectedNode.Kind == ResourceKind.Loam ? "loam_bed" : "hearthwell";
            if (selectedNode.Remaining <= 0)
            {
                nodeGameId += "_depleted";
            }

            return new HudSelection(
                true,
                nodeName,
                $"{selectedNode.Kind} · Hearthline resource node",
                $"{selectedNode.Remaining}/{selectedNode.InitialAmount} remaining · {status}",
                string.Empty,
                selectedNode.InitialAmount > 0 ? selectedNode.Remaining / (float)selectedNode.InitialAmount : 0f,
                $"{selectedNode.Remaining}/{selectedNode.InitialAmount}",
                GetEntityPortraitTexture(nodeGameId, "curator"),
                new Color("d9b45a"),
                PortraitVideo: GetEntityPortraitVideo(nodeGameId, "curator"));
        }

        if (_selectedBuildingId is int buildingId &&
            _match.Buildings.FirstOrDefault(building => building.Id == buildingId) is { } building)
        {
            var observedQueue = _lastObservation?.OwnBuildings.FirstOrDefault(candidate => candidate.BuildingId == building.Id);
            var queueParts = new List<string>();
            var taskShow = false;
            var taskRatio = 0f;
            var taskText = string.Empty;
            var taskColor = new Color("8fe6ff");

            var constructionPaused = !building.IsComplete && !HasActiveBuilder(building);
            if (!building.IsComplete)
            {
                var ratio = Math.Clamp(building.BuildProgressTicks / (float)Math.Max(1, building.BuildTicksRequired), 0f, 1f);
                var remaining = Math.Max(0, building.BuildTicksRequired - building.BuildProgressTicks);
                taskShow = true;
                taskRatio = ratio;
                if (building.IsPowerStalled)
                {
                    taskText = $"Procession power stalled · {ratio * 100f:0}% · restore Relay power to resume warp";
                    taskColor = new Color("ffb347");
                }
                else if (building.IsDraftStalled)
                {
                    taskText = $"Drafting Echo lost · {ratio * 100f:0}% · Resume Construction to re-anchor";
                    taskColor = new Color("ffb347");
                }
                else if (building.ConstructionMode == ConstructionMode.WorkerMutate)
                {
                    taskText = $"Rooting in Canopy · {ratio * 100f:0}% · {remaining / (float)tickRate:0.0}s left";
                    taskColor = new Color("8cffb4");
                }
                else if (building.ConstructionMode == ConstructionMode.AutonomousWarp)
                {
                    taskText = $"Procession warp-in · {ratio * 100f:0}% · {remaining / (float)tickRate:0.0}s left";
                    taskColor = new Color("ffd98a");
                }
                else if (building.ConstructionMode == ConstructionMode.EchoDraft)
                {
                    taskText = $"Echo drafting · {ratio * 100f:0}% · {remaining / (float)tickRate:0.0}s left";
                    taskColor = new Color("8fe6ff");
                }
                else
                {
                    taskText = constructionPaused
                        ? $"Construction paused · {ratio * 100f:0}% · right-click with a worker to resume"
                        : $"Building {building.Definition.Name} · {ratio * 100f:0}% · {remaining / (float)tickRate:0.0}s left";
                    taskColor = new Color("e6b85c");
                }
            }
            else if (!building.IsRelocating && building.AddonId is string addonId && !building.AddonComplete)
            {
                var addon = _content.Catalog.GetAddon(addonId);
                var ratio = Math.Clamp(building.AddonProgressTicks / (float)Math.Max(1, addon.BuildTicks), 0f, 1f);
                var remaining = Math.Max(0, addon.BuildTicks - building.AddonProgressTicks);
                taskShow = true;
                taskRatio = ratio;
                taskText = $"Add-on {addon.Name} · {ratio * 100f:0}% · {remaining / (float)tickRate:0.0}s left";
                taskColor = new Color("e6b85c");
            }

            if (observedQueue is not null)
            {
                if (observedQueue.QueueUnitTypeIds is { Count: > 0 } queuedUnitIds)
                {
                    var unitDefs = queuedUnitIds.Select(id => _content.Catalog.GetUnit(id)).ToArray();
                    var queueList = string.Join(" → ", unitDefs.Take(4).Select(def => def.Name));
                    if (unitDefs.Length > 4)
                    {
                        queueList += $" +{unitDefs.Length - 4}";
                    }

                    var remaining = observedQueue.QueueRemainingTicks;
                    var progress = 0f;
                    var seconds = 0f;
                    if (remaining is { Count: > 0 })
                    {
                        progress = 1f - Math.Clamp(remaining[0] / (float)Math.Max(1, unitDefs[0].TrainTicks), 0f, 1f);
                        seconds = Math.Max(0, remaining[0]) / (float)tickRate;
                    }

                    queueParts.Add($"Queue ({unitDefs.Length}): {queueList}");
                    if (!taskShow && building.IsComplete && !building.IsRelocating)
                    {
                        taskShow = true;
                        taskRatio = progress;
                        taskText = $"Training {unitDefs[0].Name} · {progress * 100f:0}% · {seconds:0.0}s left";
                        taskColor = new Color("8fe6ff");
                    }
                }

                if (observedQueue.ResearchQueueUpgradeIds is { Count: > 0 } queuedUpgradeIds)
                {
                    var upgradeDefs = queuedUpgradeIds.Select(id => _content.Catalog.GetUpgrade(id)).ToArray();
                    var names = string.Join(", ", upgradeDefs.Take(3).Select(def => def.Name));
                    if (upgradeDefs.Length > 3)
                    {
                        names += $" +{upgradeDefs.Length - 3}";
                    }

                    var remaining = observedQueue.ResearchQueueRemainingTicks;
                    var progress = 0f;
                    var seconds = 0f;
                    if (remaining is { Count: > 0 })
                    {
                        progress = 1f - Math.Clamp(remaining[0] / (float)Math.Max(1, upgradeDefs[0].ResearchTicks), 0f, 1f);
                        seconds = Math.Max(0, remaining[0]) / (float)tickRate;
                    }

                    queueParts.Add($"Research: {names} · {progress * 100f:0}%");
                    if (!taskShow && building.IsComplete && !building.IsRelocating)
                    {
                        taskShow = true;
                        taskRatio = progress;
                        taskText = $"Researching {upgradeDefs[0].Name} · {progress * 100f:0}% · {seconds:0.0}s left";
                        taskColor = new Color("8fe6ff");
                    }
                }
            }

            var status = building.IsRelocating
                ? "Relocating — production offline"
                : !building.IsComplete
                    ? building.IsPowerStalled
                        ? $"Power stalled · {Math.Clamp(building.BuildProgressTicks / (float)Math.Max(1, building.BuildTicksRequired), 0f, 1f) * 100f:0}%"
                        : building.IsDraftStalled
                            ? $"Draft stalled · {Math.Clamp(building.BuildProgressTicks / (float)Math.Max(1, building.BuildTicksRequired), 0f, 1f) * 100f:0}%"
                            : constructionPaused
                                ? $"Construction paused · {Math.Clamp(building.BuildProgressTicks / (float)Math.Max(1, building.BuildTicksRequired), 0f, 1f) * 100f:0}%"
                                : $"Under construction · {Math.Clamp(building.BuildProgressTicks / (float)Math.Max(1, building.BuildTicksRequired), 0f, 1f) * 100f:0}%"
                    : building.AddonId is string statusAddonId && !building.AddonComplete
                        ? $"Building add-on · {Math.Clamp(building.AddonProgressTicks / (float)Math.Max(1, _content.Catalog.GetAddon(statusAddonId).BuildTicks), 0f, 1f) * 100f:0}%"
                        : building.QueueCount > 0 && building.ResearchQueueCount > 0
                            ? $"Training ({building.QueueCount}) · Researching ({building.ResearchQueueCount})"
                            : building.QueueCount > 0
                                ? $"Training ({building.QueueCount} queued)"
                                : building.ResearchQueueCount > 0
                                    ? $"Researching ({building.ResearchQueueCount})"
                                    : building.AddonComplete ? "Ready + add-on" : "Ready";

            var buildingRace = _match.Catalog.GetRace(building.Definition.RaceId).Name;
            var selectedBuildingCount = _match.Buildings.Count(candidate =>
                candidate.IsAlive && candidate.OwnerId == _localPlayerId &&
                _selectedBuildingIds.Contains(candidate.Id));
            var buildingTitle = selectedBuildingCount > 1
                ? $"{building.Definition.Name}  (+{selectedBuildingCount - 1} selected)"
                : building.Definition.Name;
            return new HudSelection(
                true,
                buildingTitle,
                $"{buildingRace} · {building.Definition.Role} · Armor {_match.GetBuildingArmorTotal(building)}",
                $"{status} · HP {building.Hp}/{building.MaxHp}",
                string.Join("  ·  ", queueParts),
                building.MaxHp > 0 ? building.Hp / (float)building.MaxHp : 0f,
                $"{building.Hp}/{building.MaxHp}",
                GetEntityPortraitTexture(building.Definition.Id, building.Definition.RaceId),
                FriendlyAccent,
                taskShow,
                taskRatio,
                taskText,
                taskColor,
                PortraitVideo: GetEntityPortraitVideo(building.Definition.Id, building.Definition.RaceId));
        }

        var units = SelectedUnitsAlive();
        if (units.Length == 0)
        {
            return new HudSelection(false, "", "", "", "", 1f, "", null, Colors.White);
        }

        var selectedUnitObjects = units
            .Select(id => _match.Units.FirstOrDefault(unit => unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId))
            .Where(unit => unit is not null)
            .Select(unit => unit!)
            .ToArray();
        if (selectedUnitObjects.Length == 0)
        {
            return new HudSelection(false, "", "", "", "", 1f, "", null, Colors.White);
        }

        var subgroupTypes = selectedUnitObjects
            .Select(unit => unit.TypeId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var subgroupSignature = string.Join(",", subgroupTypes);
        if (!string.Equals(subgroupSignature, _hudSubgroupSignature, StringComparison.Ordinal))
        {
            _hudSubgroupSignature = subgroupSignature;
            _hudSubgroupIndex = 0;
        }

        _hudSubgroupIndex = ((_hudSubgroupIndex % subgroupTypes.Length) + subgroupTypes.Length) % subgroupTypes.Length;
        var activeTypeId = subgroupTypes[_hudSubgroupIndex];
        var activeUnits = selectedUnitObjects.Where(unit => unit.TypeId == activeTypeId).ToArray();
        var primaryUnit = activeUnits.Length > 0 ? activeUnits[0] : selectedUnitObjects[0];
        var subgroupSummary = subgroupTypes.Length > 1
            ? $"{primaryUnit.Definition.Name} ({activeUnits.Length}/{selectedUnitObjects.Length})"
            : string.Empty;
        var groupSummary = string.Join("  ·  ", selectedUnitObjects
            .GroupBy(unit => unit.Definition.Name)
            .OrderByDescending(group => group.Count())
            .Take(4)
            .Select(group => $"{group.Count()}× {group.Key}"));
        var unitChips = new List<BattleHudUnitChip>();
        foreach (var chipUnit in selectedUnitObjects.Take(16))
        {
            var icon = GetEntityIconTexture(chipUnit.Definition.Id) ?? GetEntityPortraitTexture(chipUnit.Definition.Id, chipUnit.Definition.RaceId);
            unitChips.Add(new BattleHudUnitChip(
                chipUnit.Id,
                icon,
                chipUnit.MaxHp > 0 ? chipUnit.Hp / (float)chipUnit.MaxHp : 0f,
                $"{chipUnit.Definition.Name} — HP {chipUnit.Hp}/{chipUnit.MaxHp} · {chipUnit.Order}",
                chipUnit.TypeId == activeTypeId));
        }
        var primaryShield = primaryUnit.MaxShield > 0 ? $" · Shield {primaryUnit.Shield}/{primaryUnit.MaxShield}" : string.Empty;
        var unitTitle = units.Length == 1
            ? primaryUnit.Definition.Name
            : $"{primaryUnit.Definition.Name}  (+{units.Length - 1} selected)";

        var unitTaskShow = false;
        var unitTaskRatio = 0f;
        var unitTaskText = string.Empty;
        var unitTaskColor = new Color("e6b85c");
        var unitQueue = string.Empty;
        if (primaryUnit.Order == UnitOrderKind.Build &&
            primaryUnit.BuildTargetBuildingId is int buildId &&
            _match.Buildings.FirstOrDefault(candidate => candidate.Id == buildId && candidate.IsAlive) is { } built)
        {
            var ratio = Math.Clamp(built.BuildProgressTicks / (float)Math.Max(1, built.BuildTicksRequired), 0f, 1f);
            var remaining = Math.Max(0, built.BuildTicksRequired - built.BuildProgressTicks);
            unitTaskShow = true;
            unitTaskRatio = ratio;
            unitTaskText = $"Building {built.Definition.Name} · {ratio * 100f:0}% · {remaining / (float)tickRate:0.0}s left";
            var builders = units.Count(id => _match.Units.FirstOrDefault(unit => unit.Id == id)?.BuildTargetBuildingId == built.Id);
            if (builders > 1)
            {
                unitQueue = $"{builders} workers building {built.Definition.Name}";
            }
        }
        else if (primaryUnit.Order == UnitOrderKind.Gather &&
                 primaryUnit.GatherNodeId is int gatherNodeId &&
                 _match.Nodes.FirstOrDefault(node => node.Id == gatherNodeId) is { } gatherNode)
        {
            unitQueue = gatherNode.Kind == ResourceKind.Lumen ? "Gathering Lumen" : "Gathering Loam";
        }

        var raceDisplay = _match.Catalog.GetRace(primaryUnit.Definition.RaceId).Name;
        var subgroupLabel = subgroupTypes.Length > 1
            ? $" · Subgroup {_hudSubgroupIndex + 1}/{subgroupTypes.Length}"
            : string.Empty;
        var unitDetails = selectedUnitObjects.Length > 1 && subgroupTypes.Length > 1
            ? $"HP {primaryUnit.Hp}/{primaryUnit.MaxHp}{primaryShield} · Armor {_match.GetUnitArmorTotal(primaryUnit)} · {groupSummary} · Tab cycles subgroup"
            : $"HP {primaryUnit.Hp}/{primaryUnit.MaxHp}{primaryShield} · Armor {_match.GetUnitArmorTotal(primaryUnit)} · {groupSummary}";
        return new HudSelection(
            true,
            unitTitle,
            $"{raceDisplay} · {primaryUnit.Definition.Role} · {primaryUnit.Definition.MovementClass}{subgroupLabel}",
            unitDetails,
            unitQueue,
            primaryUnit.MaxHp > 0 ? primaryUnit.Hp / (float)primaryUnit.MaxHp : 0f,
            $"{primaryUnit.Hp}/{primaryUnit.MaxHp}",
            GetEntityPortraitTexture(primaryUnit.Definition.Id, primaryUnit.Definition.RaceId),
            FriendlyAccent,
            unitTaskShow,
            unitTaskRatio,
            unitTaskText,
            unitTaskColor,
            unitChips,
            subgroupSummary,
            GetEntityPortraitVideo(primaryUnit.Definition.Id, primaryUnit.Definition.RaceId));
    }

    private Texture2D? GetScenarioPreviewTexture(string scenarioId)
    {
        if (_library is null || string.IsNullOrWhiteSpace(scenarioId))
        {
            return null;
        }

        if (_scenarioPreviewTextures.TryGetValue(scenarioId, out var cached))
        {
            return cached;
        }

        var scenario = _library.Scenarios.FirstOrDefault(item => item.Id == scenarioId);
        if (scenario is null)
        {
            return null;
        }

        var field = new TerrainField(scenario.Grid, scenario);
        var image = TopographicMapRenderer.RenderImage(
            field,
            scenario,
            WorldShaders.LookFor(scenario.Biome ?? scenario.Id),
            scale: 4,
            visible: null,
            includeMarkers: true,
            startColors: PlayerPalette);
        var texture = ImageTexture.CreateFromImage(image);
        _scenarioPreviewTextures[scenarioId] = texture;
        return texture;
    }

    private void OpenReplayBrowser()
    {
        if (_screen == ScreenMode.Battle)
        {
            FlushActiveReplay();
        }

        _screen = ScreenMode.Replays;
        _world?.SetWorldVisible(false);
        _replayPlayer = null;
        _replayDocument = null;
        _replayVerification = null;
        _replayEvents = Array.Empty<ReplayEvent>();
        _activeRecorder = null;
        _match = null;
        _content = null;
        _activeCampaignMission = null;
        _campaignState = null;
        _lastObservation = null;
        _draggingReplayTimeline = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        _selectedUnitIds.Clear();
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _pendingBuildTypeId = null;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;
        _pendingWarpUnitTypeId = null;
        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
        _statusTimer = 0;
        _selectedReplayIndex = 0;
        _replayPage = 0;
        _commandLog.Clear();
        _lastOwnUnitClickTypeId = null;
        ClearMatchAlertState();
        RefreshReplayEntries();
        BuildReplayButtons();
        UpdateScreenViews();
        GetWindow().Title = "Vibecraft - Replays";
        RequestRedraw();
    }

    private void ReturnToReplaysBrowser()
    {
        _replayError = string.Empty;
        OpenReplayBrowser();
    }

    private void ReturnToSkirmishMenu()
    {
        if (_screen is ScreenMode.Battle or ScreenMode.Results)
        {
            TryAutoSaveActiveMatch();
            FlushActiveReplay();
        }

        ResetGameMenuState();
        _battleWindowTitle = string.Empty;

        if (_aiOnlyMatch)
        {
            _aiOnlyMatch = false;
            _autoPlayPlayer0 = _autoPlayBeforeAiOnly;
        }

        var returnToTitle = _overlayReturnToTitle;
        _overlayReturnToTitle = false;
        _screen = returnToTitle ? ScreenMode.Title : ScreenMode.Menu;
        _audio?.PlaySfx("ui_close");
        _audio?.PlayMusic("menu");
        _audio?.PlayAmbient("ambient");
        _world?.SetWorldVisible(false);
        _replayPlayer = null;
        _replayDocument = null;
        _replayVerification = null;
        _replayEvents = Array.Empty<ReplayEvent>();
        _activeRecorder = null;
        _match = null;
        _content = null;
        _activeCampaignMission = null;
        _campaignState = null;
        _lastObservation = null;
        _buttons.Clear();
        _selectedUnitIds.Clear();
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _pendingBuildTypeId = null;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;
        _pendingWarpUnitTypeId = null;
        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
        _dragSelecting = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        _draggingReplayTimeline = false;
        _statusTimer = 0;
        _replayError = string.Empty;
        _saveError = string.Empty;
        _settingsError = string.Empty;
        _settingsMessage = string.Empty;
        _capturingHotkeyActionId = null;
        _capturingHotkeySlot = -1;
        ResetControlGroups();
        ResetCameraBookmarks();
        _lastOwnUnitClickTypeId = null;
        _lastOwnUnitClickMsec = 0;
        _commandLog.Clear();
        ClearMatchAlertState();
        EnsureMenuScenario();
        if (_screen == ScreenMode.Title)
        {
            _mainMenuView?.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
            _mainMenuView?.SetCampaignProgress(_campaignProgress?.CompletedMissionIds.Count ?? 0, _campaignCatalog?.Missions.Count ?? 0);
            GetWindow().Title = "Vibecraft - The Hearthline";
        }
        else
        {
            RefreshLobbyView();
            GetWindow().Title = "Vibecraft - Skirmish Lobby";
        }

        UpdateScreenViews();
        RequestRedraw();
    }

    private void WatchSelectedReplay()
    {
        if (_selectedReplayIndex < 0 || _selectedReplayIndex >= _replayEntries.Count)
        {
            _replayError = "No replay selected.";
            return;
        }

        var entry = _replayEntries[_selectedReplayIndex];
        if (entry.Document is null)
        {
            _replayError = entry.Error ?? "Replay file is invalid.";
            return;
        }

        if (!LoadReplayViewer(entry.Path))
        {
            BuildReplayButtons();
        }
    }

    private bool LoadReplayViewer(string path)
    {
        if (_library is null || _table is null || _settings is null)
        {
            _replayError = "Match data is not loaded.";
            return false;
        }

        try
        {
            var document = ReplayFile.Load(path);
            var verification = ReplayVerifier.Verify(
                document,
                _library,
                _table,
                _settings,
                _campaignCatalog);
            var player = new ReplayPlayer(
                document,
                _library,
                _table,
                _settings,
                _campaignCatalog);
            var events = ReplayAnalyzer.BuildEvents(document, _library);

            _replayDocument = document;
            _replayVerification = verification;
            _replayEvents = events;
            _replayPlayer = player;
            _replayPerspectivePlayerId = null;
            _activeRecorder = null;
            _activeReplaySaved = true;
            _activeCampaignMission = null;
            _campaignState = player.CampaignState;
            _currentSetup = null;
            _paused = false;
            _replayPaused = false;
            _replaySpeed = 1;
            _speedMultiplier = 1;
            _autoPlayPlayer0 = false;
            _aiOnlyMatch = false;
            _replayAccumulator = 0;
            _draggingReplayTimeline = false;
            _cameraDragging = false;
            _draggingMinimap = false;
            _outcomeSoundPlayed = true;
            _campaignOutcomeRecorded = true;
            _minimapTexture = null;
            _minimapTextureTick = -1;
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            _pendingBuildTypeId = null;
            _attackMovePending = false;
            _patrolPending = false;
            _pendingSurvey = false;
            _pendingWarpUnitTypeId = null;
            _pendingIntegrateCasterId = null;
            _pendingDecampBuildingId = null;
            _pendingAbilityCasterId = null;
            _pendingAbilityId = null;
            _dragSelecting = false;
            _replayError = string.Empty;

            _match = player.Simulation;
            _content = new MatchContent(_library.Catalog, _match.Scenario);
            var firstPlayer = document.Players.OrderBy(candidate => candidate.PlayerId).First();
            _humanRaceId = firstPlayer.RaceId;
            var grid = _match.Grid;
            _cellSize = grid.Width <= 44 ? 40f : 22f;
            _cameraCenter = _match.Scenario.Starts[0].Center;
            ClampCamera();
            _statusTimer = 0;
            _statusMessage = verification.Ok
                ? "Replay loaded and verified. Use the timeline or Space/J/L to seek."
                : "Replay loaded with verification warnings. Use the timeline or Space/J/L to seek.";
            _lastObservation = _match.ObserveSpectator();
            _screen = ScreenMode.Battle;
            _world?.SetWorldVisible(true);
            _world?.Build(_library.Catalog, _match, _match.Scenario.Grid, spectator: true);
            _world?.SetSpectatorPerspective(null);
            _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
            BuildReplayViewerButtons();
            GetWindow().Title = $"Vibecraft - Replay - {document.Metadata.Title}";
            RequestRedraw();
            return true;
        }
        catch (Exception exception)
        {
            _replayError = $"Could not load replay: {exception.Message}";
            return false;
        }
    }

    private void StepReplayTick()
    {
        if (_replayPlayer is null)
        {
            return;
        }

        var before = _replayPlayer.CurrentTick;
        if (!_replayPlayer.AdvanceOneTick())
        {
            return;
        }

        _match = _replayPlayer.Simulation;
        _campaignState = _replayPlayer.CampaignState;
        _lastObservation = _match.ObserveSpectator();
        PlayReplayCues(before, _replayPlayer.CurrentTick);
    }

    private void SeekReplay(int targetTick, bool playCue = false)
    {
        if (_replayPlayer is null || _library is null)
        {
            return;
        }

        var clamped = Math.Clamp(targetTick, 0, _replayPlayer.TotalTicks);
        var before = _replayPlayer.CurrentTick;
        _replayPlayer.Seek(clamped);
        _match = _replayPlayer.Simulation;
        _campaignState = _replayPlayer.CampaignState;
        _content = new MatchContent(_library.Catalog, _match.Scenario);
        _replayAccumulator = 0;
        _lastObservation = _match.ObserveSpectator();
        _minimapTextureTick = -1;
        _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
        if (playCue && _replayPlayer.CurrentTick > before)
        {
            PlayReplayCues(before, _replayPlayer.CurrentTick);
        }
    }

    private void PlayReplayCues(int fromTickExclusive, int toTickInclusive)
    {
        if (_audio is null || _replayEvents.Count == 0)
        {
            return;
        }

        foreach (var replayEvent in _replayEvents)
        {
            if (replayEvent.Tick <= fromTickExclusive || replayEvent.Tick > toTickInclusive)
            {
                continue;
            }

            var cue = replayEvent.Kind switch
            {
                "ability_cast" => replayEvent.Detail switch
                {
                    "earthans.emp_pulse" => "emp",
                    "rorgh.forward_procession" => "warp",
                    _ => "ability"
                },
                "research_started" => "research",
                "building_constructed" => "build",
                "building_lost" => "build",
                "warp_in" => "warp",
                "revision" => "revision",
                "reading_swap" => "confirm",
                "advance" => "ability",
                "standard_planted" => "standard",
                "edict_changed" => "confirm",
                "rally_point" => "confirm",
                "morph_started" => "morph",
                "succession_changed" => "confirm",
                "player_eliminated" => "error",
                "match_end" => _replayDocument?.Metadata.Outcome == "winner" ? "victory" : "confirm",
                _ => null
            };
            if (cue is not null)
            {
                _audio.PlaySfx(cue);
            }
        }
    }

    private void SetReplayPerspective(int? playerId)
    {
        if (_replayPlayer is null || _match is null)
        {
            return;
        }

        _replayPerspectivePlayerId = playerId;
        _world?.SetSpectatorPerspective(playerId);
        _minimapTextureTick = -1;
        _lastObservation = _match.ObserveSpectator();
        _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
    }

    private void CycleReplayPerspective()
    {
        if (_replayDocument is null)
        {
            return;
        }

        var playerIds = _replayDocument.Players
            .OrderBy(player => player.PlayerId)
            .Select(player => player.PlayerId)
            .ToArray();
        if (playerIds.Length == 0)
        {
            return;
        }

        int? next;
        if (_replayPerspectivePlayerId is not int current)
        {
            next = playerIds[0];
        }
        else
        {
            var index = Array.IndexOf(playerIds, current);
            next = index >= 0 && index + 1 < playerIds.Length
                ? playerIds[index + 1]
                : null;
        }

        SetReplayPerspective(next);
        ShowStatus(next is int viewerId
            ? $"Replay perspective: P{viewerId} fog of war."
            : "Replay perspective: all vision.", 1.8);
    }

    private bool IsReplayPerspectiveVisible(int ownerId, Vec2 position, MatchUnit? unit = null)
    {
        if (_replayPlayer is null || _replayPerspectivePlayerId is not int viewerId)
        {
            return true;
        }

        if (ownerId == viewerId || _match is null)
        {
            return true;
        }

        return unit is not null
            ? _match.IsUnitVisibleTo(viewerId, unit)
            : _match.IsPositionVisibleTo(viewerId, position);
    }

    private string ReplayPerspectiveLabel()
    {
        if (_replayPerspectivePlayerId is not int viewerId || _replayDocument is null)
        {
            return "Perspective: All";
        }

        var player = _replayDocument.Players.FirstOrDefault(candidate => candidate.PlayerId == viewerId);
        var race = player is null || _library is null
            ? string.Empty
            : $" {_library.Catalog.GetRace(player.RaceId).Name}";
        return $"Perspective: P{viewerId}{race}";
    }

    private void ToggleReplayPause()
    {
        if (_replayPlayer is null)
        {
            return;
        }

        if (_replayPlayer.IsAtEnd)
        {
            SeekReplay(0);
            _replayPaused = false;
            _replayAccumulator = 0;
            ShowStatus("Replay restarted.", 1.5);
            return;
        }

        _replayPaused = !_replayPaused;
        if (_replayPaused)
        {
            _replayAccumulator = 0;
        }

        ShowStatus(_replayPaused ? "Replay paused." : "Replay resumed.", 1.5);
    }

    private void RestartReplay()
    {
        if (_replayPlayer is null)
        {
            return;
        }

        SeekReplay(0);
        _replayPaused = false;
        _replayAccumulator = 0;
        ShowStatus("Replay restarted.", 1.5);
    }

    private void CycleReplaySpeed()
    {
        _replaySpeed = _replaySpeed switch { 1 => 2, 2 => 4, _ => 1 };
        ShowStatus($"Replay speed x{_replaySpeed}.", 1.5);
    }

    private static Rect2 ReplayTimelineRect() =>
        new(MapOrigin.X + 100f, MapViewRect.End.Y + 9f, MapViewSize.X - 200f, 8f);

    private static Rect2 ReplayTimelineHitRect() =>
        new(MapOrigin.X, MapViewRect.End.Y, MapViewSize.X, 26f);

    private void SeekReplayFromTimeline(float screenX)
    {
        if (_replayPlayer is null)
        {
            return;
        }

        var rect = ReplayTimelineRect();
        var ratio = Math.Clamp((screenX - rect.Position.X) / rect.Size.X, 0f, 1f);
        SeekReplay((int)MathF.Round(ratio * _replayPlayer.TotalTicks));
    }

    private void HandleReplayViewerInput(InputEvent @event)
    {
        if (_replayPlayer is null)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_draggingReplayTimeline)
            {
                SeekReplayFromTimeline(motion.Position.X);
            }
            else if (_draggingMinimap)
            {
                CenterCameraOnMinimap(motion.Position);
            }
            else if (_cameraDragging)
            {
                PanFromDrag(motion.Position);
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left)
            {
                if (mouse.Pressed)
                {
                    if (ReplayTimelineHitRect().HasPoint(mouse.Position))
                    {
                        _draggingReplayTimeline = true;
                        SeekReplayFromTimeline(mouse.Position.X);
                    }
                    else if (TryClickBattleButton(mouse.Position))
                    {
                    }
                    else if (MinimapRect().HasPoint(mouse.Position))
                    {
                        CenterCameraOnMinimap(mouse.Position);
                    }
                }
                else
                {
                    _draggingReplayTimeline = false;
                }

                GetViewport().SetInputAsHandled();
            }
            else if (mouse.ButtonIndex == MouseButton.Right && mouse.Pressed)
            {
                if (MinimapRect().HasPoint(mouse.Position))
                {
                    CenterCameraOnMinimap(mouse.Position);
                }

                GetViewport().SetInputAsHandled();
            }
            else if (mouse.ButtonIndex == MouseButton.Middle)
            {
                _cameraDragging = mouse.Pressed;
                if (mouse.Pressed)
                {
                    _lastDragScreen = mouse.Position;
                }

                GetViewport().SetInputAsHandled();
            }
            else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelUp &&
                     IsBattlefieldScreenPoint(mouse.Position))
            {
                ZoomAt(mouse.Position, 1.15f);
                GetViewport().SetInputAsHandled();
            }
            else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelDown &&
                     IsBattlefieldScreenPoint(mouse.Position))
            {
                ZoomAt(mouse.Position, 1f / 1.15f);
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            var tickRate = Math.Max(1, _replayDocument?.Metadata.TickRate ?? 20);
            if (key.Keycode == Key.V && key.CtrlPressed)
            {
                CycleWitnessMode();
                GetViewport().SetInputAsHandled();
                return;
            }

            switch (key.Keycode)
            {
                case Key.Space:
                case Key.K:
                    ToggleReplayPause();
                    break;
                case Key.Bracketleft:
                    _replaySpeed = _replaySpeed switch { 4 => 2, 2 => 1, _ => 1 };
                    ShowStatus($"Replay speed x{_replaySpeed}.", 1.5);
                    break;
                case Key.Bracketright:
                    _replaySpeed = _replaySpeed switch { 1 => 2, 2 => 4, _ => 4 };
                    ShowStatus($"Replay speed x{_replaySpeed}.", 1.5);
                    break;
                case Key.J:
                    SeekReplay(_replayPlayer.CurrentTick - tickRate);
                    break;
                case Key.L:
                    SeekReplay(_replayPlayer.CurrentTick + tickRate);
                    break;
                case Key.R:
                case Key.Home:
                    RestartReplay();
                    break;
                case Key.P:
                    CycleReplayPerspective();
                    break;
                case Key.Escape:
                    if (_world?.IsWitnessModeActive == true)
                    {
                        ExitWitnessMode();
                        break;
                    }

                    ReturnToReplaysBrowser();
                    break;
                case Key.M:
                    ReturnToReplaysBrowser();
                    break;
            }

            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildReplayViewerButtons()
    {
        _buttons.Clear();
        if (_replayPlayer is null || _replayDocument is null)
        {
            return;
        }

        var tickRate = Math.Max(1, _replayDocument.Metadata.TickRate);
        var atEnd = _replayPlayer.IsAtEnd;
        AddButton(
            new Rect2(10, 190, 94, 28),
            _replayPaused ? (atEnd ? "Watch Again" : "Resume") : "Pause",
            ToggleReplayPause,
            highlighted: _replayPaused);
        AddButton(
            new Rect2(108, 190, 94, 28),
            $"Speed x{_replaySpeed}",
            CycleReplaySpeed);
        AddButton(
            new Rect2(10, 222, 94, 28),
            "-10s",
            () => SeekReplay(_replayPlayer!.CurrentTick - 10 * tickRate));
        AddButton(
            new Rect2(108, 222, 94, 28),
            "+10s",
            () => SeekReplay(_replayPlayer!.CurrentTick + 10 * tickRate));
        AddButton(
            new Rect2(10, 254, 94, 28),
            "-2s",
            () => SeekReplay(_replayPlayer!.CurrentTick - 2 * tickRate));
        AddButton(
            new Rect2(108, 254, 94, 28),
            "+2s",
            () => SeekReplay(_replayPlayer!.CurrentTick + 2 * tickRate));
        AddButton(
            new Rect2(10, 286, 192, 28),
            "Restart",
            RestartReplay);
        AddButton(
            new Rect2(10, 318, 192, 28),
            "Replay Browser (Esc)",
            ReturnToReplaysBrowser);
        AddButton(
            new Rect2(10, 352, 192, 24),
            ReplayPerspectiveLabel(),
            CycleReplayPerspective,
            tooltip: "Cycle spectator perspective: all vision or per-player fog of war (P key).");
    }

    private void DrawReplayViewer()
    {
        DrawRect(new Rect2(0, 0, MapOrigin.X, 720), new Color("0d131b"));
        DrawRect(new Rect2(0, 0, 1280, MapOrigin.Y), new Color("0d131b"));
        DrawRect(new Rect2(MapViewRect.End.X, 0, 1280 - MapViewRect.End.X, 720), new Color("0d131b"));
        DrawRect(new Rect2(MapOrigin.X, MapViewRect.End.Y, MapViewSize.X, 720 - MapViewRect.End.Y), new Color("0d131b"));
        DrawBuildingOverlays();
        DrawRallyOverlays();
        DrawUnitOverlays();
        DrawNodeOverlays();
        DrawStandardOverlays();
        DrawProjectileOverlays();
        DrawMinimap();
        DrawReplayViewerHud();
        DrawRect(MapViewRect, new Color("7b8b9a"), false, 2f);
    }

    private void DrawReplayViewerHud()
    {
        if (_match is null || _replayPlayer is null || _replayDocument is null)
        {
            return;
        }

        var metadata = _replayDocument.Metadata;
        var tickRate = Math.Max(1, metadata.TickRate);
        var totalTicks = Math.Max(1, _replayPlayer.TotalTicks);
        var elapsed = TimeSpan.FromSeconds(_match.Tick / (float)tickRate);
        var total = TimeSpan.FromSeconds(_replayPlayer.TotalTicks / (float)tickRate);
        DrawRect(new Rect2(0, 0, LeftPanelWidth, 720), PanelColor);
        DrawLine(new Vector2(LeftPanelWidth, 0), new Vector2(LeftPanelWidth, 720), PanelBorder, 1.5f);
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 28), "VIBECRAFT REPLAY", HorizontalAlignment.Left, -1, 18, TextColor);
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 46), _match.Scenario.Name, HorizontalAlignment.Left, -1, 12, MutedText);
        var title = metadata.Title.Length > 30 ? metadata.Title[..29] + "..." : metadata.Title;
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 66), title, HorizontalAlignment.Left, -1, 11, MutedText);

        DrawString(ThemeDB.FallbackFont, new Vector2(12, 94), $"{elapsed:mm\\:ss} / {total:mm\\:ss}", HorizontalAlignment.Left, -1, 19, FriendlyAccent);
        var state = _replayPlayer.IsAtEnd
            ? "ENDED"
            : _replayPaused ? "PAUSED" : $"PLAY x{_replaySpeed}";
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(12, 116),
            $"{state}  {metadata.Mode.ToUpperInvariant()}  {metadata.Outcome.ToUpperInvariant()}",
            HorizontalAlignment.Left,
            -1,
            12,
            _replayPaused ? FriendlyAccent : MutedText);

        var verified = _replayVerification?.Ok == true;
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(12, 138),
            verified ? "Verified: deterministic replay" : "VERIFY WARNING",
            HorizontalAlignment.Left,
            -1,
            12,
            verified ? new Color("9ee493") : new Color("ff8d7e"));
        var hash = metadata.FinalHash.Length > 16 ? metadata.FinalHash[..16] : metadata.FinalHash;
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 156), $"hash {hash}", HorizontalAlignment.Left, -1, 10, MutedText);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(12, 172),
            $"cmd {_replayDocument.Commands.Length}  cp {_replayDocument.Checkpoints.Length}  obs {_replayDocument.Observations.Length}",
            HorizontalAlignment.Left,
            -1,
            11,
            MutedText);

        DrawButtons();

        DrawString(ThemeDB.FallbackFont, new Vector2(12, 398), "PLAYERS", HorizontalAlignment.Left, -1, 11, MutedText);
        var rowY = 418f;
        foreach (var player in _replayDocument.Players.OrderBy(candidate => candidate.PlayerId))
        {
            var live = _match.Players.FirstOrDefault(candidate => candidate.Id == player.PlayerId);
            var race = _match.Catalog.GetRace(player.RaceId).Name;
            var units = _match.Units.Count(unit => unit.IsAlive && unit.OwnerId == player.PlayerId);
            var buildings = _match.Buildings.Count(building => building.IsAlive && building.OwnerId == player.PlayerId);
            var alive = live is not null && !live.IsEliminated;
            DrawCircle(new Vector2(18, rowY - 4f), 4f, alive ? ColorForPlayer(player.PlayerId) : new Color("54606d"));
            var row = alive
                ? $"P{player.PlayerId} {race,-9} T{player.TeamId} {units,2}u/{buildings,2}b"
                : $"P{player.PlayerId} {race,-9} T{player.TeamId} OUT";
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(28, rowY),
                row,
                HorizontalAlignment.Left,
                -1,
                11,
                alive ? TextColor : MutedText);
            rowY += 19f;
        }

        DrawString(ThemeDB.FallbackFont, new Vector2(12, 624), "Space pause  [ ] speed", HorizontalAlignment.Left, -1, 11, MutedText);
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 640), "J / L seek 1s  R restart", HorizontalAlignment.Left, -1, 11, MutedText);
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 656), "P perspective  Click timeline", HorizontalAlignment.Left, -1, 11, MutedText);
        DrawString(ThemeDB.FallbackFont, new Vector2(12, 672), "Esc / M replay browser", HorizontalAlignment.Left, -1, 11, MutedText);

        ReplayEvent? latestEvent = null;
        foreach (var replayEvent in _replayEvents)
        {
            if (replayEvent.Tick <= _match.Tick)
            {
                latestEvent = replayEvent;
            }
        }

        var infoRect = new Rect2(MapViewRect.Position.X + 10f, MapViewRect.Position.Y + 10f, MapViewSize.X - 20f, 42f);
        DrawRect(infoRect, new Color(0.04f, 0.07f, 0.1f, 0.82f));
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(infoRect.Position.X + 10f, infoRect.Position.Y + 17f),
            $"Tick {_match.Tick}/{_replayPlayer.TotalTicks}  ({elapsed:mm\\:ss} / {total:mm\\:ss})  {metadata.Mode}  {metadata.ScenarioName}",
            HorizontalAlignment.Left,
            -1,
            13,
            FriendlyAccent);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(infoRect.Position.X + 10f, infoRect.Position.Y + 35f),
            latestEvent is null ? _statusMessage : $"{latestEvent.Message}  -  {_statusMessage}",
            HorizontalAlignment.Left,
            infoRect.Size.X - 20f,
            12,
            MutedText);

        DrawRect(new Rect2(MapOrigin.X, MapViewRect.End.Y, MapViewSize.X, 26f), PanelColor);
        DrawLine(new Vector2(MapOrigin.X, MapViewRect.End.Y), new Vector2(MapViewRect.End.X, MapViewRect.End.Y), PanelBorder, 1.2f);
        DrawString(ThemeDB.FallbackFont, new Vector2(MapOrigin.X + 12f, MapViewRect.End.Y + 17f), $"{elapsed:mm\\:ss}", HorizontalAlignment.Left, -1, 11, TextColor);
        DrawString(ThemeDB.FallbackFont, new Vector2(MapViewRect.End.X - 86f, MapViewRect.End.Y + 17f), $"{total:mm\\:ss}", HorizontalAlignment.Left, -1, 11, MutedText);
        var track = ReplayTimelineRect();
        DrawRect(new Rect2(track.Position.X, track.Position.Y, track.Size.X, track.Size.Y), new Color("22303f"));
        var progress = Math.Clamp(_replayPlayer.CurrentTick / (float)totalTicks, 0f, 1f);
        if (progress > 0f)
        {
            DrawRect(new Rect2(track.Position.X, track.Position.Y, track.Size.X * progress, track.Size.Y), FriendlyAccent);
        }

        foreach (var replayEvent in _replayEvents)
        {
            if (replayEvent.Kind == "match_start")
            {
                continue;
            }

            var eventX = track.Position.X + track.Size.X * Math.Clamp(replayEvent.Tick / (float)totalTicks, 0f, 1f);
            var eventColor = replayEvent.Kind switch
            {
                "match_end" => new Color("ffffff"),
                "player_eliminated" => new Color("ff7568"),
                _ => new Color("ffb86b")
            };
            DrawLine(new Vector2(eventX, track.Position.Y - 3f), new Vector2(eventX, track.Position.Y + track.Size.Y + 3f), eventColor, 2f);
        }

        var knob = new Vector2(track.Position.X + track.Size.X * progress, track.Position.Y + track.Size.Y / 2f);
        DrawCircle(knob, 6f, FriendlyAccent);
        DrawCircle(knob, 3f, new Color("0d131b"));
    }

    private void BuildReplayButtons()
    {
        _buttons.Clear();
        if (_library is null || _replayBrowserView is null)
        {
            return;
        }

        var pageCount = Math.Max(1, (_replayEntries.Count + ReplayPageSize - 1) / ReplayPageSize);
        _replayPage = Math.Clamp(_replayPage, 0, pageCount - 1);
        _selectedReplayIndex = _replayEntries.Count == 0
            ? 0
            : Math.Clamp(_selectedReplayIndex, 0, _replayEntries.Count - 1);
        _replayBrowserView.Refresh(BuildReplayBrowserViewState());
    }

    private ReplayBrowserViewState BuildReplayBrowserViewState()
    {
        var pageCount = Math.Max(1, (_replayEntries.Count + ReplayPageSize - 1) / ReplayPageSize);
        var items = new List<ReplayBrowserItem>();
        var startIndex = _replayPage * ReplayPageSize;
        for (var row = 0; row < ReplayPageSize && startIndex + row < _replayEntries.Count; row++)
        {
            var index = startIndex + row;
            var entry = _replayEntries[index];
            string label;
            if (entry.Document is null)
            {
                label = $"[INVALID] {Path.GetFileName(entry.Path)}";
            }
            else
            {
                var doc = entry.Document.Metadata;
                var duration = TimeSpan.FromSeconds(doc.FinalTick / (float)Math.Max(1, doc.TickRate));
                var title = doc.Title.Length > 30 ? doc.Title[..29] + "..." : doc.Title;
                label = $"[{doc.Mode}] {title} - {duration:mm\\:ss} - {doc.Outcome}";
            }

            items.Add(new ReplayBrowserItem(index, label, entry.Document is not null, index == _selectedReplayIndex));
        }

        ReplayBrowserDetail? detail = null;
        if (_selectedReplayIndex >= 0 && _selectedReplayIndex < _replayEntries.Count)
        {
            var entry = _replayEntries[_selectedReplayIndex];
            if (entry.Document is null)
            {
                detail = new ReplayBrowserDetail(
                    string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null,
                    Array.Empty<(string, Color)>(), string.Empty, string.Empty,
                    Path.GetFileName(entry.Path), false, entry.Error ?? "unknown error");
            }
            else
            {
                var document = entry.Document;
                var metadata = document.Metadata;
                var duration = TimeSpan.FromSeconds(metadata.FinalTick / (float)Math.Max(1, metadata.TickRate));
                var players = document.Players
                    .OrderBy(player => player.PlayerId)
                    .Select(player =>
                    {
                        var race = _library?.Catalog.GetRace(player.RaceId).Name ?? player.RaceId;
                        return ($"P{player.PlayerId} {race} — Team {player.TeamId}", ColorForPlayer(player.PlayerId));
                    })
                    .ToArray();
                var outcome = $"Outcome: {metadata.Outcome}" +
                              (metadata.WinnerPlayerId is int winnerId
                                  ? $" (player {winnerId} / team {metadata.WinnerTeamId})"
                                  : string.Empty);
                detail = new ReplayBrowserDetail(
                    metadata.Title,
                    $"{metadata.Mode} — {metadata.ScenarioName} ({metadata.ScenarioId})",
                    $"Duration {duration:mm\\:ss} ({metadata.FinalTick} ticks @ {metadata.TickRate} Hz) — difficulty {metadata.Difficulty}",
                    outcome,
                    $"Recorded: {metadata.RecordedAtUtc ?? "unknown"}",
                    metadata.CampaignMissionId is null ? null : $"Campaign mission: {metadata.CampaignMissionId}",
                    players,
                    $"Commands {document.Commands.Length} — Checkpoints {document.Checkpoints.Length} — Observation samples {document.Observations.Length}",
                    $"Final hash: {metadata.FinalHash}",
                    Path.GetFileName(entry.Path),
                    true,
                    null);
            }
        }

        var canWatch = _selectedReplayIndex >= 0 &&
                       _selectedReplayIndex < _replayEntries.Count &&
                       _replayEntries[_selectedReplayIndex].Document is not null;
        return new ReplayBrowserViewState(
            items,
            _replayPage,
            pageCount,
            _replayPage > 0,
            _replayPage < pageCount - 1,
            canWatch,
            _replayError,
            detail);
    }

    private bool IsOwnedUnitAlive(int unitId) =>
        _match is not null &&
        _match.Units.Any(unit => unit.Id == unitId && unit.IsAlive && unit.OwnerId == _localPlayerId);

    private void ResetControlGroups()
    {
        _controlGroups.PruneDead(_ => false);
        _controlGroups.Selection.Clear();
        _lastControlGroupRecall = -1;
        _lastControlGroupRecallMsec = 0;
    }

    private static int ControlGroupNumber(int groupIndex) => groupIndex == 9 ? 0 : groupIndex + 1;

    private void SyncControlGroupSelection()
    {
        _controlGroups.Selection.Select(
            _selectedUnitIds
                .Where(IsOwnedUnitAlive)
                .OrderBy(unitId => unitId));
    }

    private void ClearPendingTargetingModes()
    {
        _pendingBuildTypeId = null;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;
        _pendingWarpUnitTypeId = null;
        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
    }

    private bool CycleSelectedSubgroupIfMultiple()
    {
        if (_match is null)
        {
            return false;
        }

        var types = SelectedUnitsAlive()
            .Select(id => _match.Units.FirstOrDefault(unit => unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId))
            .Where(unit => unit is not null)
            .Select(unit => unit!.TypeId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (types.Length <= 1)
        {
            return false;
        }

        var signature = string.Join(",", types);
        if (!string.Equals(signature, _hudSubgroupSignature, StringComparison.Ordinal))
        {
            _hudSubgroupSignature = signature;
            _hudSubgroupIndex = 0;
        }

        _hudSubgroupIndex = (_hudSubgroupIndex + 1) % types.Length;
        var activeType = types[_hudSubgroupIndex];
        var unit = _match.Units.FirstOrDefault(candidate =>
            candidate.IsAlive && candidate.OwnerId == _localPlayerId && candidate.TypeId == activeType);
        var count = _match.Units.Count(candidate => candidate.IsAlive && candidate.OwnerId == _localPlayerId && candidate.TypeId == activeType);
        var total = SelectedUnitsAlive().Length;
        ShowStatus(
            $"Subgroup {_hudSubgroupIndex + 1}/{types.Length}: {unit?.Definition.Name ?? activeType} ({count}/{total}).",
            1.6);
        BuildHudButtons();
        UpdateBattleHudView();
        RequestRedraw();
        return true;
    }

    private void SelectUnitFromHudChip(int unitId)
    {
        if (_match is null)
        {
            return;
        }

        var unit = _match.Units.FirstOrDefault(candidate =>
            candidate.Id == unitId && candidate.IsAlive && candidate.OwnerId == _localPlayerId);
        if (unit is null)
        {
            return;
        }

        var shift = Input.IsKeyPressed(Key.Shift);
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        ClearPendingTargetingModes();
        if (shift)
        {
            if (!_selectedUnitIds.Add(unitId))
            {
                _selectedUnitIds.Remove(unitId);
            }
        }
        else
        {
            _selectedUnitIds.Clear();
            _selectedUnitIds.Add(unitId);
        }

        _audio?.PlaySfx("select");
        _hudSubgroupSignature = string.Empty;
        _hudSubgroupIndex = 0;
        BuildHudButtons();
        UpdateBattleHudView();
        RequestRedraw();
    }

    private void HandleControlGroupInput(int groupIndex, bool ctrl, bool shift, bool alt)
    {
        if (_match is null || _replayPlayer is not null)
        {
            return;
        }

        var groupNumber = ControlGroupNumber(groupIndex);
        var selectedAlive = _selectedUnitIds.Count(IsOwnedUnitAlive);
        if (ctrl && shift)
        {
            if (selectedAlive == 0)
            {
                ShowStatus("Select units to remove from a control group.", 1.5);
                return;
            }

            SyncControlGroupSelection();
            _controlGroups.RemoveSelectionFromGroup(groupIndex);
            ShowStatus(
                $"Removed {selectedAlive} unit{(selectedAlive == 1 ? string.Empty : "s")} from group {groupNumber} " +
                $"(size {_controlGroups.GetGroupSize(groupIndex)}).",
                1.5);
            return;
        }

        if (ctrl)
        {
            if (selectedAlive == 0)
            {
                ShowStatus("Select units before assigning a control group.", 1.5);
                return;
            }

            SyncControlGroupSelection();
            _controlGroups.CreateFromSelection(groupIndex);
            ShowStatus(
                $"Control group {groupNumber} set ({_controlGroups.GetGroupSize(groupIndex)} units).",
                1.5);
            return;
        }

        if (shift)
        {
            if (selectedAlive == 0)
            {
                ShowStatus("Select units before adding to a control group.", 1.5);
                return;
            }

            SyncControlGroupSelection();
            var before = _controlGroups.GetGroupSize(groupIndex);
            _controlGroups.AddSelectionToGroup(groupIndex);
            var after = _controlGroups.GetGroupSize(groupIndex);
            ShowStatus(
                $"Added {Math.Max(0, after - before)} unit{(after - before == 1 ? string.Empty : "s")} to group {groupNumber} " +
                $"(size {after}).",
                1.5);
            return;
        }

        if (alt)
        {
            if (selectedAlive == 0)
            {
                ShowStatus("Select units before stealing a control group.", 1.5);
                return;
            }

            SyncControlGroupSelection();
            _controlGroups.StealSelectionToGroup(groupIndex);
            ShowStatus(
                $"Stole {selectedAlive} unit{(selectedAlive == 1 ? string.Empty : "s")} into group {groupNumber} " +
                $"(size {_controlGroups.GetGroupSize(groupIndex)}).",
                1.5);
            return;
        }

        var recalled = _controlGroups.RecallGroup(groupIndex, IsOwnedUnitAlive);
        if (recalled.Count == 0)
        {
            _lastControlGroupRecall = -1;
            ShowStatus($"Control group {groupNumber} is empty.", 1.5);
            return;
        }

        _selectedUnitIds.Clear();
        foreach (var unitId in recalled)
        {
            _selectedUnitIds.Add(unitId);
        }

        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        ClearPendingTargetingModes();

        var now = Time.GetTicksMsec();
        var doubleTap = _lastControlGroupRecall == groupIndex &&
                        now >= _lastControlGroupRecallMsec &&
                        now - _lastControlGroupRecallMsec <= ControlGroupDoubleTapMs;
        if (doubleTap)
        {
            var units = recalled
                .Select(id => _match.Units.FirstOrDefault(unit => unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId))
                .Where(unit => unit is not null)
                .Select(unit => unit!)
                .ToArray();
            if (units.Length > 0)
            {
                _cameraCenter = new Vec2(
                    units.Average(unit => unit.Body.Position.X),
                    units.Average(unit => unit.Body.Position.Y));
                ClampCamera();
                _world?.RefreshCamera(_cellSize, _cameraCenter);
                ShowStatus($"Control group {groupNumber} centered ({recalled.Count} units).", 1.5);
            }

            _lastControlGroupRecall = -1;
        }
        else
        {
            _lastControlGroupRecall = groupIndex;
            _lastControlGroupRecallMsec = now;
            ShowStatus($"Control group {groupNumber} recalled ({recalled.Count} units).", 1.5);
        }
    }

    private void RunCodexSelfTest()
    {
        if (_codexView is null || _codexCatalog is null || _library is null)
        {
            GD.Print("Vibecraft codex selftest: FAILED views or catalog unavailable");
            return;
        }

        var model = _codexCatalog;
        var catalog = _library.Catalog;
        var failures = new List<string>();
        var treesOk = 0;
        var guidesOk = 0;
        var previewsOk = 0;
        var headshotsOk = 0;
        var buildingRowsOk = 0;
        var buildingPreviewsOk = 0;
        var buildingHeadshotsOk = 0;
        var openDetailsOk = 0;
        var upgradeRowsOk = 0;
        var crossLinksOk = 0;
        var unitLinkVisualsOk = 0;
        var buildingLinkVisualsOk = 0;
        var upgradeLinkVisualsOk = 0;
        var trainedAtPortraitRows = 0;
        var trainsPortraitRows = 0;
        var researchedAtPortraitRows = 0;

        OpenCodexScreen(CodexTab.TechTrees, "earthans", null, false, 0);
        var initialOk = _screen == ScreenMode.Codex && _codexView.Visible &&
                        _codexView.LastState is { Tabs.Count: 6, Races.Count: 4, Tree.Buildings.Count: 8, Detail.ShowOpenDetails: true } &&
                        !_codexView.ModelPreviewVisible;
        if (!initialOk)
        {
            failures.Add("initial screen state");
        }

        foreach (var raceId in model.RaceOrder)
        {
            OpenCodexScreen(CodexTab.TechTrees, raceId, null, false, 0);
            var race = model.Races[raceId];
            if (_codexView.LastState?.Tree is { Buildings.Count: 8 } treeState)
            {
                var allHaveLore = treeState.Buildings.All(node => model.TryGetEntry(node.Id, out var buildingEntry) && !string.IsNullOrWhiteSpace(buildingEntry.Lore));
                var hasEdges = treeState.Edges.Count > 0;
                if (allHaveLore && hasEdges && _codexView.LastState.Detail is not null)
                {
                    treesOk++;
                }
                else
                {
                    failures.Add($"tree content {raceId}");
                }
            }
            else
            {
                failures.Add($"tree {raceId}");
            }

            var firstBuilding = model.EntriesForRace(raceId, TechTreeEntryKind.Building)[0];
            OpenCodexEntryDetails(firstBuilding.Id);
            if (_codexTab == CodexTab.Buildings && _codexSelectedId == firstBuilding.Id &&
                _codexView.LastState?.Detail is { Show3DRender: true, ModelIsBuilding: true } openedDetail &&
                openedDetail.EntryId == firstBuilding.Id &&
                _codexView.PreviewedModelId == firstBuilding.Id && _codexView.PreviewedModelIsBuilding &&
                _codexView.ModelPreviewVisible && _codexView.ModelPreviewHasModel)
            {
                openDetailsOk++;
            }
            else
            {
                failures.Add($"open building details {raceId}");
            }

            OpenCodexScreen(CodexTab.TechTrees, raceId, null, false, 0);
            SetCodexGuided(true);
            var guideState = _codexView.LastState?.Guide;
            if (guideState is null || guideState.Count != race.Guide.Count || guideState.Count < 5)
            {
                failures.Add($"guide {raceId}");
            }
            else
            {
                var stepsOk = true;
                for (var step = 0; step < guideState.Count; step++)
                {
                    SetCodexGuideStep(step);
                    var state = _codexView.LastState;
                    if (state?.Guide is null || state.Guide.Index != step || state.Guide.Entries.Count == 0 ||
                        state.Tree is null || state.Tree.Buildings.All(node => node.Tone == CodexNodeTone.Dimmed))
                    {
                        stepsOk = false;
                        failures.Add($"guide step {raceId}.{step + 1}");
                        break;
                    }
                }

                if (stepsOk)
                {
                    guidesOk++;
                }
            }

            SetCodexGuided(false);

            SelectCodexTab(CodexTab.Units);
            var unitEntries = model.EntriesForRace(raceId, TechTreeEntryKind.Unit);
            foreach (var unitEntry in unitEntries)
            {
                SelectCodexEntry(unitEntry.Id);
                var state = _codexView.LastState;
                var detailOk = state?.Detail is { Show3DRender: true, ModelIsBuilding: false } detail &&
                               detail.EntryId == unitEntry.Id &&
                               detail.PortraitGameId == unitEntry.Id &&
                               detail.ModelId == unitEntry.Id &&
                               !string.IsNullOrWhiteSpace(detail.Lore) &&
                               state.ListRows.Count == unitEntries.Count;
                if (!detailOk)
                {
                    failures.Add($"unit detail {unitEntry.Id}");
                }

                if (TryGetCodexPortrait(unitEntry.Id) is not null)
                {
                    headshotsOk++;
                }
                else
                {
                    failures.Add($"headshot {unitEntry.Id}");
                }

                if (_codexView.PreviewedModelId == unitEntry.Id && !_codexView.PreviewedModelIsBuilding &&
                    _codexView.ModelPreviewVisible && _codexView.ModelPreviewHasModel &&
                    _codexView.ModelPreviewHasRenderStage)
                {
                    previewsOk++;
                }
                else
                {
                    failures.Add($"preview {unitEntry.Id}");
                }

                var trainedAtGroup = state?.Detail?.LinkGroups.FirstOrDefault(group => group.Title == "Trained at");
                var trainedAtOk = trainedAtGroup is null || (trainedAtGroup.Items.Count > 0 &&
                                  trainedAtGroup.Items.All(item =>
                                      !string.IsNullOrWhiteSpace(item.ImageGameId) &&
                                      TryGetCodexPortrait(item.ImageGameId) is not null));
                if (trainedAtGroup is { Items.Count: > 0 })
                {
                    trainedAtPortraitRows += trainedAtGroup.Items.Count;
                }

                if (trainedAtOk && state?.Detail is { } unitDetail &&
                    (!unitDetail.LinkGroups.Any(group => group.Items.Any(item => item.TargetId is not null)) ||
                     _codexView.RenderedLinkImageCount > 0))
                {
                    unitLinkVisualsOk++;
                }
                else
                {
                    failures.Add($"unit link visuals {unitEntry.Id}");
                }
            }

            if (unitEntries.Count > 0)
            {
                SelectCodexEntry(unitEntries[0].Id);
                ViewCodexEntryInTree(unitEntries[0].Id);
                if (_codexTab == CodexTab.TechTrees && !_codexGuided && _codexSelectedId == unitEntries[0].Id &&
                    _codexView.LastState?.Detail?.EntryId == unitEntries[0].Id && !_codexView.ModelPreviewVisible)
                {
                    crossLinksOk++;
                }
                else
                {
                    failures.Add($"view in tree {raceId}");
                }
            }

            SelectCodexTab(CodexTab.Buildings);
            var buildingEntries = model.EntriesForRace(raceId, TechTreeEntryKind.Building);
            if (_codexView.LastState?.ListRows.Count == buildingEntries.Count &&
                _codexView.LastState.Tree is null)
            {
                var rowsOk = true;
                foreach (var buildingEntry in buildingEntries)
                {
                    SelectCodexEntry(buildingEntry.Id);
                    var state = _codexView.LastState;
                    var detailOk = state?.Detail is { Show3DRender: true, ModelIsBuilding: true } detail &&
                                   detail.EntryId == buildingEntry.Id &&
                                   detail.PortraitGameId == buildingEntry.Id &&
                                   detail.ModelId == buildingEntry.Id &&
                                   !string.IsNullOrWhiteSpace(detail.Lore) &&
                                   state.ListRows.Count == buildingEntries.Count;
                    if (!detailOk)
                    {
                        rowsOk = false;
                        failures.Add($"building detail {buildingEntry.Id}");
                    }

                    if (TryGetCodexPortrait(buildingEntry.Id) is not null)
                    {
                        buildingHeadshotsOk++;
                    }
                    else
                    {
                        failures.Add($"building portrait {buildingEntry.Id}");
                    }

                    if (_codexView.PreviewedModelId == buildingEntry.Id && _codexView.PreviewedModelIsBuilding &&
                        _codexView.ModelPreviewVisible && _codexView.ModelPreviewHasModel &&
                        _codexView.ModelPreviewHasRenderStage)
                    {
                        buildingPreviewsOk++;
                    }
                    else
                    {
                        failures.Add($"building preview {buildingEntry.Id}");
                    }

                    var trainsGroup = state?.Detail?.LinkGroups.FirstOrDefault(group => group.Title == "Trains");
                    var trainsOk = trainsGroup is null || (trainsGroup.Items.Count > 0 &&
                                  trainsGroup.Items.All(item =>
                                      !string.IsNullOrWhiteSpace(item.ImageGameId) &&
                                      TryGetCodexPortrait(item.ImageGameId) is not null));
                    if (trainsGroup is { Items.Count: > 0 })
                    {
                        trainsPortraitRows += trainsGroup.Items.Count;
                    }

                    var researchesGroup = state?.Detail?.LinkGroups.FirstOrDefault(group => group.Title == "Researches");
                    var researchesOk = researchesGroup is null ||
                                       researchesGroup.Items.All(item => !string.IsNullOrWhiteSpace(item.ImageGameId));
                    if (trainsOk && researchesOk &&
                        (!state?.Detail?.LinkGroups.Any(group => group.Items.Any(item => item.TargetId is not null)) == true ||
                         _codexView.RenderedLinkImageCount > 0))
                    {
                        buildingLinkVisualsOk++;
                    }
                    else
                    {
                        failures.Add($"building link visuals {buildingEntry.Id}");
                    }
                }

                if (rowsOk)
                {
                    buildingRowsOk++;
                }
            }
            else
            {
                failures.Add($"building list {raceId}");
            }

            SelectCodexTab(CodexTab.Upgrades);
            var upgradeEntries = model.EntriesForRace(raceId)
                .Where(entry => entry.Kind is TechTreeEntryKind.Upgrade or TechTreeEntryKind.Addon)
                .ToArray();
            if (_codexView.LastState?.ListRows.Count == upgradeEntries.Length)
            {
                var rowsOk = true;
                foreach (var upgradeEntry in upgradeEntries)
                {
                    SelectCodexEntry(upgradeEntry.Id);
                    var state = _codexView.LastState;
                    if (state?.Detail is null || state.Detail.EntryId != upgradeEntry.Id ||
                        string.IsNullOrWhiteSpace(state.Detail.CostLine))
                    {
                        rowsOk = false;
                        failures.Add($"upgrade detail {upgradeEntry.Id}");
                        break;
                    }

                    var researchedAtGroup = state.Detail.LinkGroups.FirstOrDefault(group => group.Title == "Researched at");
                    var researchedAtOk = researchedAtGroup is null || (researchedAtGroup.Items.Count > 0 &&
                                         researchedAtGroup.Items.All(item =>
                                             !string.IsNullOrWhiteSpace(item.ImageGameId) &&
                                             TryGetCodexPortrait(item.ImageGameId) is not null));
                    if (researchedAtGroup is { Items.Count: > 0 })
                    {
                        researchedAtPortraitRows += researchedAtGroup.Items.Count;
                    }

                    var unlocksUnitsGroup = state.Detail.LinkGroups.FirstOrDefault(group => group.Title == "Unlocks units");
                    var unlocksUnitsOk = unlocksUnitsGroup is null || unlocksUnitsGroup.Items.All(item =>
                        !string.IsNullOrWhiteSpace(item.ImageGameId) &&
                        TryGetCodexPortrait(item.ImageGameId) is not null);
                    if (researchedAtOk && unlocksUnitsOk)
                    {
                        upgradeLinkVisualsOk++;
                    }
                    else
                    {
                        rowsOk = false;
                        failures.Add($"upgrade link visuals {upgradeEntry.Id}");
                        break;
                    }
                }

                if (rowsOk)
                {
                    upgradeRowsOk++;
                }
            }
            else
            {
                failures.Add($"upgrade list {raceId}");
            }
        }

        OpenCodexScreen(CodexTab.Manual, null, null, null, 0);
        var manualPages = _codexView.LastState?.ManualPages;
        var manualOk = manualPages is { Count: 5 } &&
                       manualPages[0].Title == "Controls and Camera" &&
                       manualPages[^1].Title == "The Hearthline and Four Registers";
        var manualImagesOk = manualPages is not null && manualPages.All(page =>
            page.Images is { Count: > 0 } &&
            page.Images.All(image => ResolveTutorialImageAsset(image) is not null));
        if (manualOk && manualImagesOk && manualPages is not null)
        {
            for (var pageIndex = 0; pageIndex < manualPages.Count; pageIndex++)
            {
                SetCodexManualPage(pageIndex);
                if (_codexView.LastState is not { } pageState || pageState.ManualPage != pageIndex ||
                    _codexView.RenderedManualImageCount < pageState.ManualPages![pageIndex].Images!.Count)
                {
                    manualImagesOk = false;
                    failures.Add($"manual images {pageIndex}");
                }
            }

            SetCodexManualPage(4);
            manualOk = _codexView.LastState is { ManualPage: 4, Detail: null };
        }

        if (!manualOk)
        {
            failures.Add("manual pages");
        }

        if (!manualImagesOk)
        {
            failures.Add("manual images");
        }

        var loreOk = model.Races.Values.All(race =>
                         !string.IsNullOrWhiteSpace(race.Lore) && !string.IsNullOrWhiteSpace(race.Shadow)) &&
                     model.Entries.Values.Where(entry => entry.Kind is TechTreeEntryKind.Unit or TechTreeEntryKind.Building)
                         .All(entry => entry.Lore.Length >= 40);
        if (!loreOk)
        {
            failures.Add("lore");
        }

        var previewCacheOk = _codexView.ModelPreviewCacheCount == catalog.Units.Count + catalog.Buildings.Count;
        if (!previewCacheOk)
        {
            failures.Add($"preview cache {_codexView.ModelPreviewCacheCount}");
        }

        var previewStageLogical = _codexView.ModelPreviewRenderStageLogicalSize;
        var previewStagePixel = _codexView.ModelPreviewRenderStagePixelSize;
        var previewStageExpected = RenderStage.ExpectedPixelSize(
            _codexView,
            new Vector2(previewStageLogical.X, previewStageLogical.Y));
        var previewStageOk = previewStageLogical.X > 0 && previewStageLogical.Y > 0 &&
                             _codexView.ModelPreviewRenderStageMsaa == RenderStage.Msaa3D &&
                             previewStagePixel == previewStageExpected;
        if (!previewStageOk)
        {
            failures.Add($"preview stage {previewStageLogical} -> {previewStagePixel} (expected {previewStageExpected}) msaa={_codexView.ModelPreviewRenderStageMsaa}");
        }

        _codexView.GetModelPreviewTextureMipmapStats(out var previewTextures, out var previewMipmapped);
        var previewMipmapsOk = previewTextures > 0 && previewMipmapped == previewTextures;
        if (!previewMipmapsOk)
        {
            failures.Add($"preview mipmaps {previewMipmapped}/{previewTextures}");
        }

        var linkVisualsOk = unitLinkVisualsOk == catalog.Units.Count &&
                            buildingLinkVisualsOk == catalog.Buildings.Count &&
                            upgradeLinkVisualsOk > 0 &&
                            trainedAtPortraitRows > 0 && trainsPortraitRows > 0 && researchedAtPortraitRows > 0;
        var ok = failures.Count == 0 && initialOk && manualOk && manualImagesOk && loreOk && previewCacheOk &&
                 previewStageOk && previewMipmapsOk && linkVisualsOk &&
                 treesOk == 4 && guidesOk == 4 && previewsOk == catalog.Units.Count &&
                 headshotsOk == catalog.Units.Count && buildingRowsOk == 4 && upgradeRowsOk == 4 &&
                 buildingPreviewsOk == catalog.Buildings.Count && buildingHeadshotsOk == catalog.Buildings.Count &&
                 openDetailsOk == 4 && crossLinksOk == 4;
        GD.Print(
            $"Vibecraft codex selftest: {(ok ? "ok" : "FAILED")} tabs=6 races=4 trees={treesOk} guides={guidesOk} " +
            $"units={catalog.Units.Count} previews={previewsOk} headshots={headshotsOk} " +
            $"buildings={catalog.Buildings.Count} building_previews={buildingPreviewsOk} building_portraits={buildingHeadshotsOk} " +
            $"open_details={openDetailsOk}/4 upgrade_rows={upgradeRowsOk}/4 manual={manualOk} lore={loreOk} " +
            $"link_portraits={linkVisualsOk} trained_at={trainedAtPortraitRows} trains={trainsPortraitRows} " +
            $"researched_at={researchedAtPortraitRows} manual_images={manualImagesOk} " +
            $"stage={previewStageOk} stage_size={previewStagePixel.X}x{previewStagePixel.Y} msaa={_codexView.ModelPreviewRenderStageMsaa} " +
            $"mipmaps={previewMipmapped}/{previewTextures}");
        foreach (var failure in failures.Take(8))
        {
            GD.Print($"Vibecraft codex selftest issue: {failure}");
        }

        OpenTitleScreen();
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private void RunUpdateSelfTest()
    {
        var fixture = """
        [
          {"tag_name":"nightly","name":"Nightly","draft":false,"prerelease":true,"html_url":"https://github.com/feiteira/Vibecraft/releases/tag/nightly","body":"nightly"},
          {"tag_name":"v1000.0.0","name":"Future nightly","draft":false,"prerelease":true,"html_url":"https://example.invalid","body":""},
          {"tag_name":"v1001.0.0","name":"Draft","draft":true,"prerelease":false,"html_url":"https://example.invalid","body":""},
          {"tag_name":"v999.0.0","name":"Vibecraft 999.0.0","draft":false,"prerelease":false,"html_url":"https://github.com/feiteira/Vibecraft/releases/tag/v999.0.0","body":"Stable release notes","assets":[{"name":"release-manifest.json","browser_download_url":"https://github.com/feiteira/Vibecraft/releases/download/v999.0.0/release-manifest.json","size":128}]}
        ]
        """;
        ReleaseCheckResult? checkResult = null;
        var checkOk = false;
        try
        {
            checkResult = GitHubReleaseClient.EvaluateReleases(fixture, ReplayFormat.GameVersion);
            checkOk = checkResult.Update is not null &&
                      checkResult.Update.VersionLabel == "999.0.0" &&
                      checkResult.Update.TagName == "v999.0.0" &&
                      checkResult.Update.FindAsset("release-manifest.json") is not null;
        }
        catch
        {
            checkOk = false;
        }

        var nightlyIgnored = !GameVersion.TryParseReleaseTag("nightly", out _) &&
                             !GameVersion.TryParseReleaseTag("v0.1.2-nightly", out _) &&
                             GameVersion.TryParse("0.1.10", out var newer) &&
                             GameVersion.TryParse("0.1.9", out var older) &&
                             newer > older &&
                             GameVersion.TryParse("v0.2.0", out var tagged) &&
                             tagged.ToDisplayString() == "0.2.0";
        var sha = new string('a', 64);
        var manifestJson =
            "{\"version\":\"999.0.0\",\"godotTemplateVersion\":\"4.7.2.stable.mono\",\"generatedAtUtc\":\"2026-12-20T00:00:00Z\",\"artifacts\":[" +
            "{\"platform\":\"linux\",\"packageRoot\":\"Vibecraft-999.0.0-linux-x86_64\",\"launcher\":\"Vibecraft.sh\",\"archive\":\"Vibecraft-999.0.0-linux-x86_64.tar.gz\",\"sha256\":\"" + sha + "\",\"bytes\":42}," +
            "{\"platform\":\"windows\",\"packageRoot\":\"Vibecraft-999.0.0-windows-x86_64\",\"launcher\":\"Vibecraft.bat\",\"archive\":\"Vibecraft-999.0.0-windows-x86_64.zip\",\"sha256\":\"" + sha + "\",\"bytes\":43}," +
            "{\"platform\":\"macos\",\"packageRoot\":\"Vibecraft-999.0.0-macos-universal\",\"launcher\":\"Vibecraft.command\",\"archive\":\"Vibecraft-999.0.0-macos-universal.zip\",\"sha256\":\"" + sha + "\",\"bytes\":44}]}";
        var manifestOk = false;
        try
        {
            var manifest = ReleaseManifest.Parse(manifestJson);
            manifestOk = manifest.Version == "999.0.0" &&
                         manifest.Artifacts.Count == 3 &&
                         manifest.FindPlatform("windows")?.Archive == "Vibecraft-999.0.0-windows-x86_64.zip" &&
                         manifest.FindPlatform("macos")?.Bytes == 44;
        }
        catch
        {
            manifestOk = false;
        }

        var cardOk = false;
        if (_mainMenuView is not null)
        {
            OpenTitleScreen();
            _mainMenuView.SetUpdateState(new UpdatePromptState(
                UpdatePromptPhase.Available,
                ReplayFormat.GameVersion,
                "999.0.0",
                "UPDATE AVAILABLE · v999.0.0",
                "Vibecraft 999.0.0 is available on GitHub. Download, verify, and restart in one click.",
                0,
                UpdatePromptAction.Install,
                "UPDATE NOW",
                UpdatePromptAction.OpenRelease,
                "RELEASE NOTES",
                "https://github.com/feiteira/Vibecraft/releases/tag/v999.0.0"));
            cardOk = _mainMenuView.HasUpdateCard &&
                     _mainMenuView.UpdateHeadline.Contains("UPDATE AVAILABLE", StringComparison.Ordinal) &&
                     _mainMenuView.UpdatePrimaryLabel == "UPDATE NOW";
            _mainMenuView.SetUpdateState(_updates?.State ?? UpdatePromptState.Initial(ReplayFormat.GameVersion));
        }

        var ok = checkOk && nightlyIgnored && manifestOk && cardOk;
        GD.Print(
            $"Vibecraft update selftest: {(ok ? "ok" : "FAILED")} version={ReplayFormat.GameVersion} " +
            $"latest={checkResult?.Update?.VersionLabel ?? "none"} nightly_ignored={nightlyIgnored} " +
            $"manifest={manifestOk} card={cardOk}");
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private void RunUiSelfTest()
    {
        if (_mainMenuView is null || _skirmishLobbyView is null || _campaignHubView is null || _battleHudView is null)
        {
            GD.Print("Vibecraft ui selftest: FAILED views unavailable");
            return;
        }

        UpdateBattleHudView();
        var battleHudOk = _battleHudView.IsBuilt && _battleHudView.HasPortraitStage && _battleHudView.HasResourcePill &&
                          _battleHudView.HasResourceGlyphs && _battleHudView.VisibleUnitChipCount >= 6 &&
                          _battleHudView.Visible;

        OpenTitleScreen();
        var titleOk = _screen == ScreenMode.Title && _mainMenuView.Visible && !_skirmishLobbyView.Visible &&
                      !_campaignHubView.Visible && _mainMenuView.HasBackgroundArt && _mainMenuView.FactionButtonCount == 4 &&
                      _mainMenuView.NavButtonCount >= 6;
        _mainMenuView.ShowFaction("earthans");
        var earthansArt = _mainMenuView.CurrentFaction == "earthans" && _mainMenuView.HasBackgroundArt;
        _mainMenuView.PreviewFaction("choir");
        var hoverPreviewOk = _mainMenuView.DisplayedFaction == "choir" && _mainMenuView.CurrentFaction == "earthans";
        _mainMenuView.ClearPreview();
        var hoverRevertOk = _mainMenuView.DisplayedFaction == "earthans" && _mainMenuView.CurrentFaction == "earthans";
        _mainMenuView.ShowFaction("choir");
        var choirArt = _mainMenuView.CurrentFaction == "choir" && _mainMenuView.HasBackgroundArt;
        var factionPreviewOk = earthansArt && choirArt && hoverPreviewOk && hoverRevertOk;

        OpenSkirmishLobby();
        var firstLobbyMap = _menuScenarioId;
        CycleLobbyMap(1);
        var nextLobbyMap = _menuScenarioId;
        CycleLobbyMap(-1);
        var lobbyPrevOk = _menuScenarioId == firstLobbyMap && nextLobbyMap != firstLobbyMap;
        RefreshLobbyView();
        var lobbyOk = _screen == ScreenMode.Menu && _skirmishLobbyView.Visible && !_mainMenuView.Visible &&
                      _skirmishLobbyView.LastState is { } lobbyState &&
                      lobbyState.Mode == LobbyMode.OneVsOne && lobbyState.Participants.Count == 2 &&
                      lobbyState.HasPreviewTexture && _skirmishLobbyView.FactionArtCount == 4 &&
                      _skirmishLobbyView.FactionEmblemStageCount == 4 &&
                      _skirmishLobbyView.FactionEmblemsUseMsaa &&
                      lobbyPrevOk && _skirmishLobbyView.ActionButtonCount >= 20;
        _menuMode = SkirmishMode.AiVsAi;
        _menuAiVsAiCount = SkirmishPresets.MinAiVsAiCount;
        Array.Fill(_menuAiDifficulties, BotDifficulty.Normal);
        RefreshLobbyView();
        var aiVsAiDefaultOk = _skirmishLobbyView.LastState is { } aiLobbyState &&
                              aiLobbyState.Mode == LobbyMode.AiVsAi &&
                              aiLobbyState.Participants.Count == 2 &&
                              aiLobbyState.Participants.All(participant =>
                                  participant.Role.StartsWith("AI", StringComparison.Ordinal)) &&
                              aiLobbyState.TotalSlots == 2 &&
                              aiLobbyState.AiCountMax == SkirmishPresets.MaxAiVsAiCount;
        _menuAiVsAiCount = 4;
        EnsureMenuScenario();
        RefreshLobbyView();
        var aiVsAiMultiOk = _skirmishLobbyView.LastState is { } multiAiLobbyState &&
                            multiAiLobbyState.Mode == LobbyMode.AiVsAi &&
                            multiAiLobbyState.Participants.Count == 4 &&
                            multiAiLobbyState.Participants.All(participant =>
                                participant.Role.StartsWith("AI", StringComparison.Ordinal)) &&
                            multiAiLobbyState.Participants.Select(participant => participant.TeamId).Distinct().Count() == 4 &&
                            multiAiLobbyState.TotalSlots == 4 &&
                            multiAiLobbyState.Participants.All(participant => participant.Difficulty == "Normal");
        SetMenuAiDifficulty(0, BotDifficulty.Easy);
        SetMenuAiDifficulty(1, BotDifficulty.Hard);
        SetMenuAiDifficulty(3, BotDifficulty.Easy);
        RefreshLobbyView();
        var perAiDifficultyOk = _skirmishLobbyView.LastState is { } difficultyLobbyState &&
                                difficultyLobbyState.Participants.Select(participant => participant.Difficulty)
                                    .SequenceEqual(new[] { "Easy", "Hard", "Normal", "Easy" });
        var aiScenario = _library?.Scenarios.FirstOrDefault(candidate => candidate.Id == _menuScenarioId);
        var aiPresetDifficultyOk = false;
        if (aiScenario is not null)
        {
            var builtAiParticipants = BuildMenuParticipants(aiScenario, out var builtAiError);
            aiPresetDifficultyOk = builtAiError.Length == 0 &&
                                   builtAiParticipants.Length == 4 &&
                                   builtAiParticipants.Select(participant => participant.Difficulty)
                                       .SequenceEqual(new BotDifficulty?[]
                                       {
                                           BotDifficulty.Easy,
                                           BotDifficulty.Hard,
                                           BotDifficulty.Normal,
                                           BotDifficulty.Easy
                                       });
        }
        var aiVsAiOk = aiVsAiDefaultOk && aiVsAiMultiOk && perAiDifficultyOk && aiPresetDifficultyOk;
        _menuAiVsAiCount = SkirmishPresets.MinAiVsAiCount;
        Array.Fill(_menuAiDifficulties, BotDifficulty.Normal);
        _menuMode = SkirmishMode.OneVsOne;
        EnsureMenuScenario();
        RefreshLobbyView();

        OpenCampaignHub();
        var groups = _campaignCatalog?.GroupIds.Count ?? 0;
        var expectedGroupMissions = _campaignCatalog?.GetMissionsForGroup(
            string.IsNullOrWhiteSpace(_campaignGroupId) ? "earthans" : _campaignGroupId).Count ?? 0;
        var campaignOk = _screen == ScreenMode.Campaign && _campaignHubView.Visible && !_skirmishLobbyView.Visible &&
                         _campaignCatalog is not null && groups == 5 &&
                         _campaignHubView.NodeOverlapCount == 0 &&
                         _campaignHubView.DifficultyButtonCount == 4 &&
                         _campaignHubView.ButtonCount == groups + expectedGroupMissions + 10;

        OpenTitleScreen();
        var returnTitleOk = _screen == ScreenMode.Title && _mainMenuView.Visible && !_campaignHubView.Visible;
        var ok = battleHudOk && titleOk && factionPreviewOk && lobbyOk && aiVsAiOk &&
                 campaignOk && returnTitleOk;
        GD.Print(
            $"Vibecraft ui selftest: {(ok ? "ok" : "FAILED")} title={titleOk} faction_preview={factionPreviewOk} " +
            $"lobby={lobbyOk} faction_3d={_skirmishLobbyView.FactionEmblemStageCount}/4 " +
            $"faction_msaa={_skirmishLobbyView.FactionEmblemsUseMsaa} ai_vs_ai={aiVsAiOk} campaign={campaignOk} " +
            $"battle_hud={battleHudOk} return={returnTitleOk}");
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private void RunInputSelfTest()
    {
        if (_match is null)
        {
            GD.Print("Vibecraft input selftest: FAILED (no active match)");
            return;
        }

        var originalCenter = _cameraCenter;
        var originalCellSize = _cellSize;
        ResetControlGroups();
        var workers = _match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .Take(2)
            .ToArray();
        if (workers.Length < 2)
        {
            GD.Print("Vibecraft input selftest: FAILED (not enough workers)");
            return;
        }

        var first = workers[0].Id;
        var second = workers[1].Id;
        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(first);
        _selectedUnitIds.Add(second);
        HandleControlGroupInput(0, ctrl: true, shift: false, alt: false);
        var created = _controlGroups.GetGroup(0).SequenceEqual(new[] { first, second });

        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(second);
        HandleControlGroupInput(3, ctrl: false, shift: false, alt: true);
        var stolen = _controlGroups.GetGroup(0).SequenceEqual(new[] { first }) &&
                     _controlGroups.GetGroup(3).SequenceEqual(new[] { second });

        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(first);
        HandleControlGroupInput(3, ctrl: false, shift: true, alt: false);
        var added = _controlGroups.GetGroup(3).SequenceEqual(new[] { second, first });

        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(first);
        HandleControlGroupInput(3, ctrl: true, shift: true, alt: false);
        var removed = _controlGroups.GetGroup(3).SequenceEqual(new[] { second });

        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(first);
        _selectedUnitIds.Add(second);
        HandleControlGroupInput(1, ctrl: true, shift: false, alt: false);
        _selectedUnitIds.Clear();
        _cameraCenter = new Vec2(20f, 12f);
        _world?.RefreshCamera(_cellSize, _cameraCenter);
        var beforeCenter = _cameraCenter;
        _lastControlGroupRecall = -1;
        HandleControlGroupInput(1, ctrl: false, shift: false, alt: false);
        var recalled = _selectedUnitIds.Count == 2 &&
                       _selectedUnitIds.Contains(first) &&
                       _selectedUnitIds.Contains(second);
        HandleControlGroupInput(1, ctrl: false, shift: false, alt: false);
        var centered = Vec2.DistanceSquared(beforeCenter, _cameraCenter) > 0.01f;

        ResetCameraBookmarks();
        _cellSize = 40f;
        _cameraCenter = new Vec2(20f, 12f);
        ClampCamera();
        var savedCenter = _cameraCenter;
        var savedCell = _cellSize;
        var saveHandled = TryExecuteHotkeyAction("camera.save_1");
        _cellSize = 30f;
        _cameraCenter = new Vec2(25f, 15f);
        ClampCamera();
        var gotoHandled = TryExecuteHotkeyAction("camera.goto_1");
        var cameraBookmarksOk = saveHandled &&
                                gotoHandled &&
                                Vec2.DistanceSquared(_cameraCenter, savedCenter) < 0.001f &&
                                MathF.Abs(_cellSize - savedCell) < 0.01f;

        ResetControlGroups();
        var artisanTypeId = workers[0].TypeId;
        var artisans = _match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId && !unit.IsEcho && unit.TypeId == artisanTypeId)
            .OrderBy(unit => unit.Id)
            .ToArray();
        _selectedUnitIds.Clear();
        _lastOwnUnitClickTypeId = null;
        _lastOwnUnitClickMsec = 0;
        SelectOwnUnitOnClick(artisans[0], shift: false);
        var singleSelected = _selectedUnitIds.Count == 1 && _selectedUnitIds.Contains(artisans[0].Id);
        SelectOwnUnitOnClick(artisans[0], shift: false);
        var doubleClickOk = singleSelected &&
                            artisans.Length > 1 &&
                            _selectedUnitIds.Count == artisans.Length &&
                            _selectedUnitIds.Contains(artisans[artisans.Length - 1].Id);

        _commandLog.Clear();
        _showCommandLog = true;
        ShowErrorStatus("selftest command failure");
        var commandLogOk = _commandLog.Count == 1 &&
                           _commandLog[0].IsError &&
                           _commandLog[0].Message.Contains("selftest", StringComparison.Ordinal);

        _minimapPings.Clear();
        AddOrRefreshMinimapPing(new Vec2(10f, 10f), MinimapPingKind.Attack, AttackPingDurationTicks);
        AddOrRefreshMinimapPing(new Vec2(10.5f, 10.2f), MinimapPingKind.Attack, AttackPingDurationTicks);
        AddOrRefreshMinimapPing(new Vec2(12f, 12f), MinimapPingKind.Upgrade, UpgradePingDurationTicks);
        var minimapPingsOk = _minimapPings.Count == 2 &&
                             _minimapPings.Count(ping => ping.Kind == MinimapPingKind.Attack) == 1 &&
                             _minimapPings.Any(ping => ping.Kind == MinimapPingKind.Upgrade);

        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(first);
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _lastObservation = _match.Observe(_localPlayerId);
        BuildHudButtons();
        var attackButton = _buttons.FirstOrDefault(button =>
            button.Label.StartsWith("Attack", StringComparison.Ordinal));
        var attackButtonOk = attackButton is not null && attackButton.Enabled;
        var hqDefinition = _content?.Catalog.GetBuildingsForRace(_humanRaceId)
            .FirstOrDefault(building => building.Role == BuildingRole.Headquarters);
        var hqBuildButton = hqDefinition is null
            ? null
            : _buttons.FirstOrDefault(button =>
                button.Label == $"Build {hqDefinition.Name} ({hqDefinition.Loam})");
        var hqBuildButtonOk = hqBuildButton is not null &&
                              hqBuildButton.Tooltip?.Contains("Expansion base", StringComparison.Ordinal) == true;
        if (attackButton is not null)
        {
            attackButton.OnPressed();
        }

        var attackModeOk = _attackMovePending;
        ClearPendingTargetingModes();

        var gridCenter = new Vec2(_match.Grid.Width / 2f, _match.Grid.Height / 2f);
        var enemyUnit = _match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId != _localPlayerId)
            .OrderBy(unit => Vec2.DistanceSquared(unit.Body.Position, gridCenter))
            .ThenBy(unit => unit.Id)
            .FirstOrDefault();
        var enemySelectionOk = false;
        if (enemyUnit is not null)
        {
            _selectedUnitIds.Clear();
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _lastObservation = _match.ObserveSpectator();
            _cellSize = 40f;
            _cameraCenter = enemyUnit.Body.Position;
            ClampCamera();
            _world?.RefreshCamera(_cellSize, _cameraCenter);
            var enemyScreen = WorldToScreen(enemyUnit.Body.Position, UnitHeadTopHeight(enemyUnit));
            HandleLeftClick(enemyScreen, shift: false);
            enemySelectionOk = _selectedEnemyUnitId == enemyUnit.Id;
        }

        var ownBuilding = _match.Buildings
            .Where(building => building.IsAlive && building.OwnerId == _localPlayerId)
            .OrderBy(building => building.Id)
            .FirstOrDefault();
        var buildingSelectionOk = false;
        var buildingMetricsOk = false;
        if (ownBuilding is not null)
        {
            _selectedUnitIds.Clear();
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _lastObservation = _match.Observe(_localPlayerId);
            _cellSize = 40f;
            _cameraCenter = ownBuilding.Position;
            ClampCamera();
            _world?.RefreshCamera(_cellSize, _cameraCenter);
            var buildingScreen = WorldToScreen(ownBuilding.Position, BuildingTopHeight(ownBuilding));
            HandleLeftClick(buildingScreen, shift: false);
            buildingSelectionOk = _selectedBuildingId == ownBuilding.Id;
            buildingMetricsOk = BuildingTopHeight(ownBuilding) >= 1.2f &&
                                BuildingGroundRadius(ownBuilding) >= ownBuilding.Radius * 1.05f;
        }

        var ctrlBuildingSelectOk = false;
        if (ownBuilding is not null)
        {
            _selectedUnitIds.Clear();
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _lastObservation = _match.Observe(_localPlayerId);
            _cellSize = 40f;
            _cameraCenter = ownBuilding.Position;
            ClampCamera();
            _world?.RefreshCamera(_cellSize, _cameraCenter);
            var ctrlBuildingScreen = WorldToScreen(ownBuilding.Position, BuildingTopHeight(ownBuilding));
            _cameraDragging = false;
            _dragSelecting = false;
            HandleLeftPress(ctrlBuildingScreen, shift: false, ctrl: true);
            var matchingOnScreen = _match.Buildings.Count(candidate =>
                candidate.IsAlive && candidate.OwnerId == _localPlayerId &&
                candidate.TypeId == ownBuilding.TypeId &&
                IsOwnBuildingVisibleOnScreen(candidate));
            ctrlBuildingSelectOk =
                _selectedPrimaryBuildingId == ownBuilding.Id &&
                _selectedBuildingIds.Contains(ownBuilding.Id) &&
                _selectedBuildingIds.Count == matchingOnScreen &&
                !_cameraDragging && !_dragSelecting;
        }

        var hudVideoOk = false;
        if (ownBuilding is not null)
        {
            UpdateBattleHudView();
            hudVideoOk = _battleHudView is not null &&
                         _battleHudView.HasAnimatedPortrait &&
                         _battleHudView.CurrentPortraitVideoFrame >= 0;
        }

        var nodeSelectionOk = false;
        if (ownBuilding is not null)
        {
            var nearbyNode = _match.Nodes
                .OrderBy(node => Vec2.DistanceSquared(node.Position, ownBuilding.Position))
                .ThenBy(node => node.Id)
                .FirstOrDefault();
            if (nearbyNode is not null)
            {
                _selectedUnitIds.Clear();
                _selectedEnemyUnitId = null;
                _selectedEnemyBuildingId = null;
                _selectedBuildingId = null;
                _selectedNodeId = null;
                _lastObservation = _match.Observe(_localPlayerId);
                _cellSize = 40f;
                _cameraCenter = ownBuilding.Position;
                ClampCamera();
                _world?.RefreshCamera(_cellSize, _cameraCenter);
                var nodeScreen = WorldToScreen(nearbyNode.Position, 0.3f);
                HandleLeftClick(nodeScreen, shift: false);
                nodeSelectionOk = _selectedNodeId == nearbyNode.Id;
            }
        }

        var allLoamSelectable = true;
        foreach (var loamNode in _match.Nodes.Where(node => node.Kind == ResourceKind.Loam))
        {
            _selectedUnitIds.Clear();
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _lastObservation = _match.Observe(_localPlayerId);
            _cellSize = 40f;
            _cameraCenter = loamNode.Position;
            ClampCamera();
            _world?.RefreshCamera(_cellSize, _cameraCenter);
            var loamScreen = WorldToScreen(loamNode.Position, 0.3f);
            HandleLeftClick(loamScreen, shift: false);
            if (_selectedNodeId != loamNode.Id || _selectedBuildingId is not null)
            {
                allLoamSelectable = false;
                break;
            }
        }

        _lastObservation = _match.Observe(_localPlayerId);
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedUnitIds.Clear();

        var grid = _match.Grid;
        _cellSize = MaxCellSize;
        _cameraCenter = new Vec2(grid.Width, grid.Height);
        ClampCamera();
        _world?.RefreshCamera(_cellSize, _cameraCenter);
        var bottomRightReached =
            Vec2.Distance(_cameraCenter, new Vec2(grid.Width, grid.Height)) < 0.01f &&
            IsBattlefieldScreenPoint(WorldToScreen(new Vec2(grid.Width, grid.Height), 0.02f));
        _cameraCenter = new Vec2(0f, 0f);
        ClampCamera();
        _world?.RefreshCamera(_cellSize, _cameraCenter);
        var topLeftReached =
            _cameraCenter.Length < 0.01f &&
            IsBattlefieldScreenPoint(WorldToScreen(new Vec2(0f, 0f), 0.02f));
        _cellSize = MinCellSize;
        _cameraCenter = new Vec2(0f, 0f);
        ClampCamera();
        var centeredWhenFit =
            Vec2.Distance(_cameraCenter, new Vec2(grid.Width / 2f, grid.Height / 2f)) < 0.01f;
        var cameraEdgesOk = bottomRightReached && topLeftReached && centeredWhenFit;

        var overlayClipOk = _worldOverlayClip is { Visible: true, ClipContents: true } overlayClip &&
                            _worldOverlayCanvas is { Visible: true } overlayCanvas &&
                            _battleHudView is { } battleHud &&
                            overlayClip.ZIndex > WorldView3D.RenderStageZIndex &&
                            overlayClip.ZIndex < battleHud.ZIndex &&
                            Mathf.IsEqualApprox(overlayClip.Position.Y, TopBarRect.End.Y) &&
                            Mathf.IsEqualApprox(overlayClip.Position.Y + overlayClip.Size.Y, BottomConsoleRect.Position.Y) &&
                            Mathf.IsEqualApprox(overlayCanvas.Position.Y, -TopBarRect.End.Y) &&
                            overlayCanvas.Size == MapViewSize;
        var resultsScreenOk = false;
        if (_missionSummaryView is not null && _battleHudView is not null)
        {
            var originalScreen = _screen;
            var originalTitle = GetWindow().Title;
            var shown = TryShowMissionResults(force: true);
            var summaryState = _missionSummaryView.CurrentState;
            var rowsOk = summaryState is not null &&
                         summaryState.Rows.Any(row => row.Label == "APM") &&
                         summaryState.Rows.Any(row => row.Label == "Commands Accepted") &&
                         summaryState.Rows.Any(row => row.Label == "Commands Rejected") &&
                         summaryState.Rows.Any(row => row.Label == "Loam Gathered") &&
                         summaryState.Rows.Any(row => row.Label == "Lumen Gathered") &&
                         summaryState.Rows.Any(row => row.Label == "Workers Trained") &&
                         summaryState.Rows.Any(row => row.Label == "Units Trained") &&
                         summaryState.Rows.Any(row => row.Label == "Buildings Completed");
            var columnsOk = summaryState is not null &&
                            summaryState.Columns.Count == _match.Players.Count &&
                            summaryState.Columns.Any(column => column.IsLocal);
            var screenOk = shown &&
                           _screen == ScreenMode.Results &&
                           _missionSummaryView.Visible &&
                           !_battleHudView.Visible &&
                           _missionSummaryView.ActiveTabName == "summary";
            HandleResultsKey(new InputEventKey { Keycode = Key.Tab, Pressed = true });
            var tabForwardOk = _missionSummaryView.ActiveTabName == "comparison";
            HandleResultsKey(new InputEventKey { Keycode = Key.Tab, Pressed = true });
            var tabBackOk = _missionSummaryView.ActiveTabName == "summary";
            var buttonsOk = summaryState is not null &&
                            _missionSummaryView.ButtonCount == summaryState.Actions.Count + 2 &&
                            summaryState.Actions.Any(action => action.Primary) &&
                            !string.IsNullOrWhiteSpace(summaryState.DefaultActionId);
            resultsScreenOk = _missionSummaryView.IsBuilt && rowsOk && columnsOk && screenOk &&
                              tabForwardOk && tabBackOk && buttonsOk;
            _screen = originalScreen;
            _world?.SetWorldVisible(true);
            UpdateScreenViews();
            GetWindow().Title = originalTitle;
            RequestRedraw();
        }

        var gameMenuOk = false;
        if (_gameMenuView is not null)
        {
            var originalPaused = _paused;
            OpenGameMenu();
            var menuOpenOk = _gameMenuOpen && _paused && _gameMenuView.Visible &&
                             _gameMenuView.Title == "GAME PAUSED" && _gameMenuView.ActionButtonCount >= 6;
            HandleGameMenuAction("surrender");
            var confirmOk = _gameMenuConfirmSurrender && _gameMenuView.ConfirmingSurrender &&
                            _gameMenuView.ActionButtonCount == 2;
            HandleGameMenuAction("cancel_surrender");
            var cancelOk = !_gameMenuConfirmSurrender && !_gameMenuView.ConfirmingSurrender;
            CloseGameMenu(resume: true);
            var menuCloseOk = !_gameMenuOpen && !_paused && !_gameMenuView.Visible;
            gameMenuOk = menuOpenOk && confirmOk && cancelOk && menuCloseOk;
            _paused = originalPaused;
            UpdateScreenViews();
            RequestRedraw();
        }

        var ok = created && stolen && added && removed && recalled && centered &&
                 cameraBookmarksOk && doubleClickOk && commandLogOk && minimapPingsOk &&
                 attackButtonOk && attackModeOk && hqBuildButtonOk && enemySelectionOk &&
                 buildingSelectionOk && ctrlBuildingSelectOk && buildingMetricsOk && nodeSelectionOk && hudVideoOk &&
                 allLoamSelectable && overlayClipOk && cameraEdgesOk && resultsScreenOk && gameMenuOk;
        GD.Print(
            $"Vibecraft input selftest: {(ok ? "ok" : "FAILED")} " +
            $"create={created} steal={stolen} add={added} remove={removed} recall={recalled} " +
            $"double-tap-center={centered} camera-bookmarks={cameraBookmarksOk} camera-edges={cameraEdgesOk} " +
            $"double-click-type={doubleClickOk} command-log={commandLogOk} minimap-pings={minimapPingsOk} " +
            $"attack-button={attackButtonOk && attackModeOk} hq-build-button={hqBuildButtonOk} enemy-select={enemySelectionOk} " +
            $"building-select={buildingSelectionOk} building-ctrl-select={ctrlBuildingSelectOk} building-overlay-metrics={buildingMetricsOk} node-select={nodeSelectionOk} " +
            $"all-loam-select={allLoamSelectable} hud-headshot-video={hudVideoOk} overlay-clip={overlayClipOk} " +
            $"mission-results={resultsScreenOk} game-menu={gameMenuOk}");
        ResetControlGroups();
        ResetCameraBookmarks();
        _lastOwnUnitClickTypeId = null;
        _commandLog.Clear();
        _minimapPings.Clear();
        _cellSize = originalCellSize;
        _cameraCenter = originalCenter;
        ClampCamera();
        _world?.RefreshCamera(_cellSize, _cameraCenter);
    }

    private void LoadPortraitManifest()
    {
        _portraitBySpeaker.Clear();
        _portraitByRace.Clear();
        _portraitByGameId.Clear();
        _portraitFileById.Clear();
        _portraitVideoById.Clear();
        _portraitVideoTextures.Clear();
        _iconByGameId.Clear();
        _iconFileById.Clear();
        _textureFileById.Clear();
        _portraitTextures.Clear();
        _iconTextures.Clear();
        _environmentTextures.Clear();
        var manifestPath = Path.Combine(_assetsRoot, "manifest.json");
        try
        {
            if (File.Exists(manifestPath))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
                if (document.RootElement.TryGetProperty("portraits", out var portraits) &&
                    portraits.ValueKind == JsonValueKind.Array)
                {
                    foreach (var portrait in portraits.EnumerateArray())
                    {
                        if (!portrait.TryGetProperty("id", out var idElement) ||
                            idElement.ValueKind != JsonValueKind.String)
                        {
                            continue;
                        }

                        var id = idElement.GetString() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(id))
                        {
                            continue;
                        }

                        var file = portrait.TryGetProperty("file", out var fileElement) && fileElement.ValueKind == JsonValueKind.String
                            ? fileElement.GetString() ?? string.Empty
                            : $"portraits/{id}.png";
                        _portraitFileById[id] = file;
                        if (portrait.TryGetProperty("video", out var videoElement) &&
                            videoElement.ValueKind == JsonValueKind.Object &&
                            videoElement.TryGetProperty("file", out var videoFileElement) &&
                            videoFileElement.ValueKind == JsonValueKind.String &&
                            !string.IsNullOrWhiteSpace(videoFileElement.GetString()))
                        {
                            var columns = videoElement.TryGetProperty("columns", out var columnsElement) && columnsElement.TryGetInt32(out var columnsValue)
                                ? Math.Max(1, columnsValue)
                                : 16;
                            var rows = videoElement.TryGetProperty("rows", out var rowsElement) && rowsElement.TryGetInt32(out var rowsValue)
                                ? Math.Max(1, rowsValue)
                                : 12;
                            var frames = videoElement.TryGetProperty("frames", out var framesElement) && framesElement.TryGetInt32(out var framesValue)
                                ? Math.Max(1, framesValue)
                                : columns * rows;
                            var fps = videoElement.TryGetProperty("fps", out var fpsElement) && fpsElement.TryGetDouble(out var fpsValue)
                                ? (float)Math.Max(0.1, fpsValue)
                                : 24f;
                            _portraitVideoById[id] = new PortraitVideoMetadata(
                                videoFileElement.GetString()!,
                                columns,
                                rows,
                                Math.Min(frames, columns * rows),
                                fps);
                        }

                        var kind = portrait.TryGetProperty("kind", out var kindElement) && kindElement.ValueKind == JsonValueKind.String
                            ? kindElement.GetString()
                            : null;
                        var gameId = portrait.TryGetProperty("gameId", out var gameIdElement) && gameIdElement.ValueKind == JsonValueKind.String
                            ? gameIdElement.GetString()
                            : null;
                        if (!string.IsNullOrWhiteSpace(gameId) && kind is ("unit" or "building" or "addon" or "resource" or "prop"))
                        {
                            _portraitByGameId[gameId!] = id;
                        }

                        if (portrait.TryGetProperty("race", out var raceElement) &&
                            raceElement.ValueKind == JsonValueKind.String &&
                            (kind is null or "faction"))
                        {
                            _portraitByRace[raceElement.GetString() ?? string.Empty] = id;
                        }

                        if (portrait.TryGetProperty("speaker", out var singleSpeaker) &&
                            singleSpeaker.ValueKind == JsonValueKind.String &&
                            !string.IsNullOrWhiteSpace(singleSpeaker.GetString()))
                        {
                            _portraitBySpeaker[singleSpeaker.GetString()!] = id;
                        }

                        if (portrait.TryGetProperty("speakers", out var speakers) &&
                            speakers.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var speaker in speakers.EnumerateArray())
                            {
                                if (speaker.ValueKind == JsonValueKind.String &&
                                    !string.IsNullOrWhiteSpace(speaker.GetString()))
                                {
                                    _portraitBySpeaker[speaker.GetString()!] = id;
                                }
                            }
                        }
                    }
                }

                if (document.RootElement.TryGetProperty("icons", out var icons) &&
                    icons.ValueKind == JsonValueKind.Array)
                {
                    foreach (var icon in icons.EnumerateArray())
                    {
                        if (!icon.TryGetProperty("id", out var idElement) || idElement.ValueKind != JsonValueKind.String ||
                            !icon.TryGetProperty("file", out var fileElement) || fileElement.ValueKind != JsonValueKind.String)
                        {
                            continue;
                        }

                        var id = idElement.GetString() ?? string.Empty;
                        var file = fileElement.GetString() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(file))
                        {
                            continue;
                        }

                        _iconFileById[id] = file;
                        if (icon.TryGetProperty("gameId", out var gameIdElement) && gameIdElement.ValueKind == JsonValueKind.String &&
                            !string.IsNullOrWhiteSpace(gameIdElement.GetString()))
                        {
                            _iconByGameId[gameIdElement.GetString()!] = id;
                        }
                    }
                }

                if (document.RootElement.TryGetProperty("textures", out var textures) &&
                    textures.ValueKind == JsonValueKind.Array)
                {
                    foreach (var texture in textures.EnumerateArray())
                    {
                        if (!texture.TryGetProperty("id", out var idElement) || idElement.ValueKind != JsonValueKind.String ||
                            !texture.TryGetProperty("file", out var fileElement) || fileElement.ValueKind != JsonValueKind.String)
                        {
                            continue;
                        }

                        var id = idElement.GetString() ?? string.Empty;
                        var file = fileElement.GetString() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(file))
                        {
                            _textureFileById[id] = file;
                        }
                    }
                }
            }
        }
        catch
        {
            // Fall back to the built-in mapping below.
        }

        if (_portraitByRace.Count == 0)
        {
            foreach (var race in RaceOrder)
            {
                _portraitByRace[race] = race;
            }
        }

        _portraitByRace["curator"] = "curator";
        foreach (var (speaker, portraitId) in new[]
                 {
                     ("Chancellor Wen Sora", "earthans"),
                     ("General Han Rui", "earthans"),
                     ("Archivist Ye", "earthans"),
                     ("Sable-of-Nine-Flights", "choir"),
                     ("Mother Thistle", "choir"),
                     ("the Understory", "choir"),
                     ("the First Voice", "rorgh"),
                     ("Cantor Ilun", "rorgh"),
                     ("the Overchorus", "rorgh"),
                     ("Quill", "unwritten"),
                     ("the Redactor", "unwritten"),
                     ("the Draughtsman", "unwritten"),
                     ("the Curator", "curator")
                 })
        {
            _portraitBySpeaker.TryAdd(speaker, portraitId);
        }
    }

    private static string PortraitIdForRace(string raceId) => raceId switch
    {
        "earthans" or "choir" or "rorgh" or "unwritten" => raceId,
        _ => "curator"
    };

    private string? PortraitIdForSpeaker(string speaker)
    {
        if (_portraitBySpeaker.TryGetValue(speaker, out var portraitId))
        {
            return portraitId;
        }

        if (speaker.Contains("Curator", StringComparison.OrdinalIgnoreCase))
        {
            return "curator";
        }

        if (speaker.Contains("Wen Sora", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Han Rui", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Ye", StringComparison.OrdinalIgnoreCase))
        {
            return "earthans";
        }

        if (speaker.Contains("Sable", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Thistle", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Understory", StringComparison.OrdinalIgnoreCase))
        {
            return "choir";
        }

        if (speaker.Contains("First Voice", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Cantor", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Overchorus", StringComparison.OrdinalIgnoreCase))
        {
            return "rorgh";
        }

        if (speaker.Contains("Quill", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Redactor", StringComparison.OrdinalIgnoreCase) ||
            speaker.Contains("Draughtsman", StringComparison.OrdinalIgnoreCase))
        {
            return "unwritten";
        }

        return null;
    }

    private Texture2D? GetPortraitTexture(string? portraitId)
    {
        if (string.IsNullOrWhiteSpace(portraitId))
        {
            return null;
        }

        if (_portraitTextures.TryGetValue(portraitId, out var cached))
        {
            return cached;
        }

        var relativeFile = _portraitFileById.TryGetValue(portraitId, out var manifestFile)
            ? manifestFile
            : Path.Combine("portraits", portraitId + ".png");
        var texture = LoadTextureFile(relativeFile);
        _portraitTextures[portraitId] = texture;
        return texture;
    }

    private Texture2D? LoadTextureFile(string relativeFile)
    {
        if (string.IsNullOrWhiteSpace(relativeFile))
        {
            return null;
        }

        var path = Path.Combine(_assetsRoot, relativeFile.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var image = Image.LoadFromFile(path);
            if (image is not null && !image.IsEmpty())
            {
                return ImageTexture.CreateFromImage(image);
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private bool TryResolvePortraitIdForGameId(string gameId, out string portraitId)
    {
        if (!string.IsNullOrWhiteSpace(gameId) && _portraitByGameId.TryGetValue(gameId, out portraitId!))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(gameId) &&
            gameId.EndsWith("_depleted", StringComparison.Ordinal) &&
            _portraitByGameId.TryGetValue(gameId[..^"_depleted".Length], out portraitId!))
        {
            return true;
        }

        portraitId = string.Empty;
        return false;
    }

    private Texture2D? GetEntityPortraitTexture(string gameId, string? raceId = null)
    {
        if (TryResolvePortraitIdForGameId(gameId, out var portraitId))
        {
            var exact = GetPortraitTexture(portraitId);
            if (exact is not null)
            {
                return exact;
            }
        }

        return GetPortraitTexture(PortraitIdForRace(raceId ?? string.Empty));
    }

    private PortraitAnimation? GetEntityPortraitVideo(string gameId, string? raceId = null)
    {
        if (!TryResolvePortraitIdForGameId(gameId, out var portraitId) ||
            !_portraitVideoById.TryGetValue(portraitId, out var metadata))
        {
            return null;
        }

        if (!_portraitVideoTextures.TryGetValue(portraitId, out var atlas))
        {
            atlas = LoadTextureFile(metadata.File);
            _portraitVideoTextures[portraitId] = atlas;
        }

        return atlas is null
            ? null
            : new PortraitAnimation(atlas, metadata.Columns, metadata.Rows, metadata.Frames, metadata.Fps);
    }

    private Texture2D? GetEntityIconTexture(string gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId) || !_iconByGameId.TryGetValue(gameId, out var iconId))
        {
            return null;
        }

        if (_iconTextures.TryGetValue(iconId, out var cached))
        {
            return cached;
        }

        var texture = _iconFileById.TryGetValue(iconId, out var file) ? LoadTextureFile(file) : null;
        _iconTextures[iconId] = texture;
        return texture;
    }

    private Texture2D? GetEnvironmentTexture(string id)
    {
        if (!_textureFileById.TryGetValue(id, out var file))
        {
            return null;
        }

        if (_environmentTextures.TryGetValue(id, out var cached))
        {
            return cached;
        }

        var texture = LoadTextureFile(file);
        _environmentTextures[id] = texture;
        return texture;
    }

    private void RunAssetSelfTest()
    {
        var modelCount = _world?.PreloadKnownImportedModels() ?? 0;
        var audioProbe = new AudioService(_assetsRoot);
        var sfxCount = audioProbe.ImportedSfxCount;
        var musicCount = audioProbe.ImportedMusicCount;
        audioProbe.Free();

        var portraitIds = new[] { "earthans", "choir", "rorgh", "unwritten", "curator" };
        var portraitCount = portraitIds.Count(id => GetPortraitTexture(id) is not null);
        var entityPortraitIds = _portraitByGameId.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var entityPortraitsOk = entityPortraitIds.Length >= 4 &&
                                entityPortraitIds.All(id => GetPortraitTexture(id) is not null);
        var characterPortraitIds = _portraitFileById
            .Where(pair => pair.Value.StartsWith("portraits/characters/", StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Key)
            .ToArray();
        var characterPortraitsOk = characterPortraitIds.Length >= 13 &&
                                   characterPortraitIds.All(id => GetPortraitTexture(id) is not null);
        var portraitVideoIds = _portraitVideoById.Keys.ToArray();
        var portraitVideosLoaded = 0;
        var portraitVideosOk = true;
        foreach (var portraitVideoId in portraitVideoIds)
        {
            var video = _portraitVideoById[portraitVideoId];
            using var atlasTexture = LoadTextureFile(video.File);
            if (video.Columns <= 0 || video.Rows <= 0 || video.Frames <= 0 || video.Frames > video.Columns * video.Rows ||
                video.Fps <= 0f || atlasTexture is null)
            {
                portraitVideosOk = false;
                continue;
            }

            portraitVideosLoaded++;
        }

        var iconsOk = _iconFileById.Count >= 4 &&
                      _iconFileById.Keys.All(id => _iconFileById.TryGetValue(id, out var file) && LoadTextureFile(file) is not null);
        var texturesOk = _textureFileById.Count >= 5 &&
                         _textureFileById.Keys.All(id => GetEnvironmentTexture(id) is not null);
        var speakersOk = PortraitIdForSpeaker("General Han Rui") == "general_han_rui" &&
                         PortraitIdForSpeaker("Sable-of-Nine-Flights") == "sable_of_nine_flights" &&
                         PortraitIdForSpeaker("the First Voice") == "the_first_voice" &&
                         PortraitIdForSpeaker("Quill") == "quill" &&
                         PortraitIdForSpeaker("the Curator") == "the_curator";
        var animatedModelCount = _world?.AnimatedModelCount ?? 0;
        var animationsOk = modelCount >= 80 && animatedModelCount == modelCount;
        var worldStageLogical = _world?.RenderStageLogicalSize ?? Vector2I.Zero;
        var worldStagePixel = _world?.RenderStagePixelSize ?? Vector2I.Zero;
        var worldStageExpected = _world is not null
            ? RenderStage.ExpectedPixelSize(_world, new Vector2(worldStageLogical.X, worldStageLogical.Y))
            : Vector2I.Zero;
        var worldStageOk = _world is not null &&
                           worldStageLogical == new Vector2I(1280, 720) &&
                           _world.RenderStageMsaa == RenderStage.Msaa3D &&
                           worldStagePixel == worldStageExpected;
        int modelTextures = 0;
        int modelMipmapped = 0;
        _world?.GetImportedModelTextureMipmapStats(out modelTextures, out modelMipmapped);
        var modelMipmapsOk = modelTextures > 0 && modelMipmapped == modelTextures;
        var ok = modelCount >= 80 && sfxCount >= 26 && musicCount >= 7 && portraitCount == portraitIds.Length &&
                 entityPortraitsOk && characterPortraitsOk && portraitVideosOk && iconsOk && texturesOk && speakersOk &&
                 animationsOk && worldStageOk && modelMipmapsOk;
        GD.Print(
            $"Vibecraft assets selftest: {(ok ? "ok" : "FAILED")} models={modelCount} animations={animatedModelCount}/{modelCount} " +
            $"sfx={sfxCount} music={musicCount} portraits={portraitCount}/{portraitIds.Length} " +
            $"entity_portraits={entityPortraitIds.Length} characters={characterPortraitIds.Length} " +
            $"portrait_videos={portraitVideosLoaded}/{portraitVideoIds.Length} " +
            $"icons={_iconFileById.Count} textures={_textureFileById.Count} speakers={speakersOk} " +
            $"world_stage={worldStageOk} world_stage_size={worldStagePixel.X}x{worldStagePixel.Y} " +
            $"world_msaa={(_world?.RenderStageMsaa ?? Viewport.Msaa.Disabled)} world_mipmaps={modelMipmapped}/{modelTextures}");
    }

    private void DrawPerformanceOverlay()
    {
        if (!_showPerformanceOverlay || _match is null)
        {
            return;
        }

        var snapshot = _performanceTracker.Snapshot(ClientPerformanceThresholds.Default);
        if (snapshot.Samples == 0)
        {
            return;
        }

        var width = 344f;
        var panel = new Rect2(MapViewRect.End.X - width - 10f, BottomConsoleRect.Position.Y - 78f, width, 68f);
        DrawRect(panel, new Color(0.03f, 0.05f, 0.07f, 0.88f));
        DrawRect(panel, snapshot.Passed ? new Color("4f6c86") : new Color("ff8d7e"), false, 1.2f);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(panel.Position.X + 10f, panel.Position.Y + 18f),
            $"PERF {snapshot.AverageFps:0.0} FPS  frame avg {snapshot.AverageFrameMs:0.0} p99 {snapshot.P99FrameMs:0.0} ms",
            HorizontalAlignment.Left,
            -1,
            11,
            snapshot.Passed ? FriendlyAccent : new Color("ff8d7e"));
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(panel.Position.X + 10f, panel.Position.Y + 36f),
            $"logic avg {snapshot.AverageLogicMs:0.00} p99 {snapshot.P99LogicMs:0.00} max {snapshot.MaxLogicMs:0.00} ms",
            HorizontalAlignment.Left,
            -1,
            11,
            TextColor);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(panel.Position.X + 10f, panel.Position.Y + 54f),
            $"samples {snapshot.Samples}  thresholds {(snapshot.Passed ? "ok" : "slow")}  F3 toggle",
            HorizontalAlignment.Left,
            -1,
            10,
            snapshot.Passed ? MutedText : new Color("ff8d7e"));
    }

    private void SetupRenderBenchmark(MatchSimulation match)
    {
        var players = match.Players.OrderBy(player => player.Id).ToArray();
        var spawned = 0;
        for (var i = 0; i < players.Length; i++)
        {
            var count = _renderBenchmarkUnits / players.Length + (i < _renderBenchmarkUnits % players.Length ? 1 : 0);
            spawned += BenchmarkArmySpawner.SpawnArmy(match, players[i].Id, count, 4242 + i * 101);
        }

        var center = new Vec2(match.Grid.Width * 0.5f, match.Grid.Height * 0.5f);
        foreach (var player in players)
        {
            var ids = match.Units
                .Where(unit => unit.IsAlive && unit.OwnerId == player.Id && !unit.Definition.IsWorker)
                .OrderBy(unit => unit.Id)
                .Select(unit => unit.Id)
                .ToArray();
            for (var offset = 0; offset < ids.Length; offset += 36)
            {
                SubmitLocalCommand(new AttackMoveCommand(player.Id, ids.Skip(offset).Take(36).ToArray(), center));
            }
        }

        _cellSize = 14f;
        _cameraCenter = center;
        ClampCamera();
        _lastObservation = match.Observe(_localPlayerId);
        _world?.UpdateView(match, _lastObservation, _cellSize, _cameraCenter, 0);
        _renderBenchmarkFrames = 0;
        _renderBenchmarkFrameMs.Clear();
        _renderBenchmarkLogicMsTotal = 0.0;
        GD.Print($"Vibecraft render benchmark: started units={match.Units.Count(unit => unit.IsAlive)} spawned={spawned} warmupFrames={_renderBenchmarkWarmupFrames} measureFrames={_renderBenchmarkMeasureFrames}");
    }

    private void RunPerformanceSelfTest()
    {
        var thresholds = ClientPerformanceThresholds.Default;
        if (_match is null || _world is null || _library is null)
        {
            GD.Print("Vibecraft performance selftest: FAILED match/world unavailable");
            return;
        }

        var rejectingTracker = new ClientPerformanceTracker();
        for (var i = 0; i < 12; i++)
        {
            rejectingTracker.AddFrame(0.1, 55.0);
        }

        var rejected = rejectingTracker.Snapshot(thresholds);
        var thresholdEnforcementOk = !rejected.Passed && rejected.ThresholdFailure is not null;

        var beforeIds = _match.Units.Select(unit => unit.Id).ToHashSet();
        var targetNewUnits = 420;
        var players = _match.Players.OrderBy(player => player.Id).ToArray();
        var spawned = 0;
        for (var i = 0; i < players.Length; i++)
        {
            var count = targetNewUnits / players.Length + (i < targetNewUnits % players.Length ? 1 : 0);
            spawned += BenchmarkArmySpawner.SpawnArmy(_match, players[i].Id, count, 4242 + i * 101);
        }

        var newUnitIds = _match.Units
            .Where(unit => unit.IsAlive && !beforeIds.Contains(unit.Id))
            .Select(unit => unit.Id)
            .ToHashSet();
        var center = new Vec2(_match.Grid.Width * 0.5f, _match.Grid.Height * 0.5f);
        foreach (var player in players)
        {
            var ids = _match.Units
                .Where(unit => unit.IsAlive &&
                               unit.OwnerId == player.Id &&
                               !unit.Definition.IsWorker &&
                               newUnitIds.Contains(unit.Id))
                .OrderBy(unit => unit.Id)
                .Select(unit => unit.Id)
                .ToArray();
            for (var offset = 0; offset < ids.Length; offset += 36)
            {
                SubmitLocalCommand(new AttackMoveCommand(player.Id, ids.Skip(offset).Take(36).ToArray(), center));
            }
        }

        const int samples = 90;
        const double stepDt = 1.0 / 30.0;
        for (var warmup = 0; warmup < 12; warmup++)
        {
            _match.Step();
            _campaignState?.Update();
            _lastObservation = _match.Observe(_localPlayerId);
            _world.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, stepDt);
            BuildHudButtons();
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var tracker = new ClientPerformanceTracker();
        var simTotalMs = 0.0;
        var viewTotalMs = 0.0;
        var hudTotalMs = 0.0;
        for (var i = 0; i < samples; i++)
        {
            var scope = ClientTimingScope.Start();
            var simScope = ClientTimingScope.Start();
            _match.Step();
            _campaignState?.Update();
            simTotalMs += simScope.ElapsedMs;
            _lastObservation = _match.Observe(_localPlayerId);
            var viewScope = ClientTimingScope.Start();
            _world.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, stepDt);
            viewTotalMs += viewScope.ElapsedMs;
            var hudScope = ClientTimingScope.Start();
            BuildHudButtons();
            hudTotalMs += hudScope.ElapsedMs;
            var logicMs = scope.ElapsedMs;
            var frameSeconds = Math.Max(1.0 / 60.0, logicMs / 1000.0);
            tracker.AddFrame(frameSeconds, logicMs);
        }

        var snapshot = tracker.Snapshot(thresholds);
        var liveUnits = _match.Units.Count(unit => unit.IsAlive);
        var ok = thresholdEnforcementOk &&
                 snapshot.Passed &&
                 spawned >= 400 &&
                 liveUnits >= 400;
        GD.Print(
            $"Vibecraft performance selftest: {(ok ? "ok" : "FAILED")} " +
            $"samples={snapshot.Samples} units={liveUnits} spawned={spawned} " +
            $"fps={snapshot.AverageFps.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"frameAvgMs={snapshot.AverageFrameMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"frameP99Ms={snapshot.P99FrameMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"logicAvgMs={snapshot.AverageLogicMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"logicP99Ms={snapshot.P99LogicMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"logicMaxMs={snapshot.MaxLogicMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"simAvgMs={(simTotalMs / samples).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"viewAvgMs={(viewTotalMs / samples).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"hudAvgMs={(hudTotalMs / samples).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} " +
            $"thresholds={thresholdEnforcementOk} passed={snapshot.Passed}");
    }

    private void RunCampaignSelfTest()
    {
        if (_campaignCatalog is null || _library is null)
        {
            GD.Print("Vibecraft campaign selftest: FAILED catalog unavailable");
            return;
        }

        var catalog = _campaignCatalog;
        var groups = catalog.GroupIds;
        var perRaceOk = RaceOrder.All(race =>
        {
            var missions = catalog.GetMissionsForRace(race);
            return missions.Count == 10 &&
                   missions.Select(mission => mission.Id.Split('.')[1]).SequenceEqual(
                       new[] { "00", "01", "02", "03", "04", "05a", "05a2", "05b", "05b2", "06" });
        });
        var finaleMissions = catalog.GetMissionsForGroup("finale");
        var finaleOk = finaleMissions.Count == 4 &&
                       finaleMissions.Select(mission => mission.Id).SequenceEqual(
                           new[] { "finale.00", "finale.01", "finale.02", "finale.03" }) &&
                       finaleMissions[0].RequiredMissionIds.Count == 4 &&
                       finaleMissions[0].RequiredMissionIds.Contains("earthans.06") &&
                       finaleMissions[0].RequiredMissionIds.Contains("choir.06") &&
                       finaleMissions[0].RequiredMissionIds.Contains("rorgh.06") &&
                       finaleMissions[0].RequiredMissionIds.Contains("unwritten.06") &&
                       finaleMissions[1].RequiredMissionIds.Contains("finale.00") &&
                       finaleMissions[2].RequiredMissionIds.Contains("finale.01") &&
                       finaleMissions[3].RequiredMissionIds.Contains("finale.02");

        var branchOk = true;
        foreach (var race in RaceOrder)
        {
            var branchPoint = catalog.GetMission($"{race}.04");
            var branchA = catalog.GetMission($"{race}.05a");
            var branchA2 = catalog.GetMission($"{race}.05a2");
            var branchB = catalog.GetMission($"{race}.05b");
            var branchB2 = catalog.GetMission($"{race}.05b2");
            var ending = catalog.GetMission($"{race}.06");
            branchOk &= branchPoint.MissionOutcomes.Count == 2 &&
                        branchPoint.MissionOutcomes[0].NextMissionId == branchA.Id &&
                        branchPoint.MissionOutcomes[1].NextMissionId == branchB.Id &&
                        branchPoint.MissionOutcomes[0].RequiresObjectiveIds.Count > 0 &&
                        branchPoint.MissionOutcomes[1].RequiresObjectiveIds.Count == 0 &&
                        branchA.MissionOutcomes.Count >= 1 &&
                        branchA.MissionOutcomes.All(outcome => outcome.NextMissionId == branchA2.Id) &&
                        branchA2.MissionOutcomes.Count >= 1 &&
                        branchA2.MissionOutcomes.All(outcome => outcome.NextMissionId == ending.Id) &&
                        branchB.MissionOutcomes.Count >= 1 &&
                        branchB.MissionOutcomes.All(outcome => outcome.NextMissionId == branchB2.Id) &&
                        branchB2.MissionOutcomes.Count >= 1 &&
                        branchB2.MissionOutcomes.All(outcome => outcome.NextMissionId == ending.Id) &&
                        ending.MissionOutcomes.Count == 2 &&
                        ending.MissionOutcomes.All(outcome => outcome.NextMissionId is null) &&
                        ending.MissionOutcomes[0].RequiresObjectiveIds.Count > 0 &&
                        ending.MissionOutcomes[1].RequiresObjectiveIds.Count == 0;
        }

        branchOk &= finaleMissions.All(mission => mission.MissionOutcomes.Count >= 2) &&
                    finaleMissions[0].MissionOutcomes.All(outcome => outcome.NextMissionId == "finale.01") &&
                    finaleMissions[1].MissionOutcomes.All(outcome => outcome.NextMissionId == "finale.02") &&
                    finaleMissions[2].MissionOutcomes.All(outcome => outcome.NextMissionId == "finale.03") &&
                    finaleMissions[3].MissionOutcomes.Count == 3 &&
                    finaleMissions[3].MissionOutcomes.All(outcome => outcome.NextMissionId is null) &&
                    finaleMissions[3].MissionOutcomes[0].Id == "fifth_register" &&
                    finaleMissions[3].MissionOutcomes[1].Id == "unfinished_accord" &&
                    finaleMissions[3].MissionOutcomes[2].Id == "costly_dawn";

        var progress = new CampaignProgress();
        var prologueUnlockOk = progress.IsUnlocked(catalog, "earthans.00") &&
                               progress.IsUnlocked(catalog, "choir.00") &&
                               progress.IsUnlocked(catalog, "rorgh.00") &&
                               progress.IsUnlocked(catalog, "unwritten.00") &&
                               !progress.IsUnlocked(catalog, "earthans.01") &&
                               !progress.IsUnlocked(catalog, "finale.00");
        foreach (var missionId in new[] { "earthans.00", "earthans.01", "earthans.02", "earthans.03", "earthans.04" })
        {
            progress.MarkCompleted(missionId);
        }

        progress.RecordOutcome("earthans.04", "open_sanctuary");
        var branchUnlockOk = prologueUnlockOk &&
                             progress.IsUnlocked(catalog, "earthans.05a") &&
                             !progress.IsUnlocked(catalog, "earthans.05b") &&
                             !progress.IsUnlocked(catalog, "earthans.06") &&
                             progress.GetNextMissionId(catalog, "earthans.04") == "earthans.05a";
        progress.MarkCompleted("earthans.05a");
        progress.RecordOutcome("earthans.05a", "open_gate_complete");
        branchUnlockOk &= progress.IsUnlocked(catalog, "earthans.05a2") &&
                          !progress.IsUnlocked(catalog, "earthans.06") &&
                          progress.GetNextMissionId(catalog, "earthans.05a") == "earthans.05a2";
        progress.MarkCompleted("earthans.05a2");
        progress.RecordOutcome("earthans.05a2", "long_table_kept");
        branchUnlockOk &= progress.IsUnlocked(catalog, "earthans.06") &&
                          progress.GetNextMissionId(catalog, "earthans.05a2") == "earthans.06";
        progress.MarkCompleted("earthans.06");
        progress.RecordOutcome("earthans.06", "sanctuary_restored");
        branchUnlockOk &= progress.GetNextMissionId(catalog, "earthans.06") is null;

        var alternate = new CampaignProgress();
        foreach (var race in RaceOrder)
        {
            foreach (var suffix in new[] { "00", "01", "02", "03" })
            {
                alternate.MarkCompleted($"{race}.{suffix}");
            }
        }

        alternate.MarkCompleted("earthans.04");
        alternate.RecordOutcome("earthans.04", "protectorate_line");
        branchUnlockOk &= alternate.IsUnlocked(catalog, "earthans.05b") &&
                          !alternate.IsUnlocked(catalog, "earthans.05a");

        foreach (var race in RaceOrder)
        {
            foreach (var suffix in new[] { "00", "01", "02", "03", "04", "05a", "05a2", "06" })
            {
                if (race == "earthans" && suffix is "00" or "01" or "02" or "03" or "04" or "05a" or "06")
                {
                    continue;
                }

                progress.MarkCompleted($"{race}.{suffix}");
            }
        }

        progress.RecordOutcome("earthans.05a", "open_gate_complete");
        var finaleOkProgress = progress.IsUnlocked(catalog, "finale.00") &&
                               !progress.IsUnlocked(catalog, "finale.01") &&
                               !progress.IsUnlocked(catalog, "finale.02");
        progress.MarkCompleted("finale.00");
        progress.RecordOutcome("finale.00", "refusal_honored");
        finaleOkProgress &= progress.IsUnlocked(catalog, "finale.01") &&
                            progress.GetNextMissionId(catalog, "finale.00") == "finale.01";
        progress.MarkCompleted("finale.01");
        progress.RecordOutcome("finale.01", "registers_aligned");
        finaleOkProgress &= progress.IsUnlocked(catalog, "finale.02") &&
                            progress.GetNextMissionId(catalog, "finale.01") == "finale.02";
        progress.MarkCompleted("finale.02");
        progress.RecordOutcome("finale.02", "page_aligned");
        finaleOkProgress &= progress.IsUnlocked(catalog, "finale.03");
        progress.MarkCompleted("finale.03");
        progress.RecordOutcome("finale.03", "fifth_register");
        finaleOkProgress &= progress.GetNextMissionId(catalog, "finale.03") is null;

        var savedGroupId = _campaignGroupId;
        var savedSelection = _selectedCampaignIndex;
        var savedProgress = _campaignProgress;
        var uiGroupsOk = true;
        var layoutOk = true;
        var rosterPreviewOk = true;
        try
        {
            _campaignProgress = progress;
            foreach (var groupId in groups)
            {
                var groupMissions = catalog.GetMissionsForGroup(groupId);
                _campaignGroupId = groupId;
                _selectedCampaignIndex = catalog.Missions
                    .Select((mission, index) => (mission, index))
                    .First(pair => pair.mission.Id == groupMissions[0].Id)
                    .index;
                _campaignHubView?.Refresh();
                layoutOk &= _campaignHubView is not null &&
                            _campaignHubView.NodeOverlapCount == 0 &&
                            _campaignHubView.DifficultyButtonCount == 4 &&
                            _campaignHubView.ButtonCount == groups.Count + groupMissions.Count + 10;
                rosterPreviewOk &= _campaignHubView is not null &&
                                   !string.IsNullOrWhiteSpace(_campaignHubView.RosterPreviewSummary) &&
                                   !string.IsNullOrWhiteSpace(_campaignHubView.SelectedDifficultyName);
                uiGroupsOk &= groupMissions.Count > 0;
            }

            var previewProgress = new CampaignProgress();
            previewProgress.MarkCompleted("earthans.00");
            previewProgress.RecordDifficulty("earthans.01", CampaignDifficulty.Veteran);
            previewProgress.MissionMastery["earthans.01"] = new MissionMasteryRecord(
                Ideal: true,
                Unbroken: true,
                SwiftDraft: true,
                BestTicks: 1234);
            _campaignProgress = previewProgress;
            var earthans01Index = FindCampaignMissionIndex("earthans.01");
            if (earthans01Index >= 0)
            {
                _campaignGroupId = "earthans";
                _selectedCampaignIndex = earthans01Index;
                _campaignHubView?.Refresh();
                var previewOk = _campaignHubView is not null &&
                                _campaignHubView.SelectedDifficultyName == "Veteran" &&
                                _campaignHubView.MasterySummary.Contains("Register Ideal ★", StringComparison.Ordinal) &&
                                _campaignHubView.MasterySummary.Contains("Unbroken ★", StringComparison.Ordinal) &&
                                _campaignHubView.MasterySummary.Contains("Swift Draft ★", StringComparison.Ordinal) &&
                                _campaignHubView.MasterySummary.Contains("Best", StringComparison.Ordinal) &&
                                _campaignHubView.RosterPreviewSummary.Contains("units", StringComparison.Ordinal) &&
                                !string.IsNullOrWhiteSpace(_campaignHubView.NewUnlocksSummary) &&
                                _campaignHubView.NewUnlocksSummary != "Cumulative roster — no new unlocks";
                rosterPreviewOk &= previewOk;
                layoutOk &= _campaignHubView is not null && _campaignHubView.NodeOverlapCount == 0;
            }
            else
            {
                rosterPreviewOk = false;
            }
        }
        finally
        {
            _campaignProgress = savedProgress;
            _campaignGroupId = savedGroupId;
            _selectedCampaignIndex = savedSelection;
            _campaignHubView?.Refresh();
        }

        var ok = catalog.Missions.Count == 44 &&
                 groups.Count == 5 &&
                 perRaceOk &&
                 finaleOk &&
                 branchOk &&
                 branchUnlockOk &&
                 finaleOkProgress &&
                 uiGroupsOk &&
                 layoutOk &&
                 rosterPreviewOk;
        GD.Print(
            $"Vibecraft campaign selftest: {(ok ? "ok" : "FAILED")} missions={catalog.Missions.Count} " +
            $"groups={groups.Count} per-race={perRaceOk} finale={finaleOk} branches={branchOk} " +
            $"outcomes={branchUnlockOk && finaleOkProgress} layout={layoutOk} " +
            $"difficulty_mastery_roster={rosterPreviewOk} ui-groups={uiGroupsOk}");
    }

    private void LoadAccessibilitySettings()
    {
        _accessibilitySettingsPath = ProjectSettings.GlobalizePath("user://accessibility.json");
        try
        {
            _accessibilitySettings = AccessibilitySettings.LoadFromFile(_accessibilitySettingsPath);
        }
        catch
        {
            _accessibilitySettings = AccessibilitySettings.Default;
        }
    }

    private void SaveAccessibilitySettings()
    {
        if (_accessibilitySettingsPath.Length == 0)
        {
            return;
        }

        try
        {
            _accessibilitySettings = _accessibilitySettings with
            {
                UiScale = _uiScale,
                HighContrast = _highContrast,
                ShowCommandLog = _showCommandLog
            };
            _accessibilitySettings.SaveToFile(_accessibilitySettingsPath);
        }
        catch
        {
            // Settings persistence must never break gameplay.
        }
    }

    private Vector2I ScaledWindowSize() => new(
        Math.Max(960, (int)MathF.Round(1280f * _uiScale)),
        Math.Max(540, (int)MathF.Round(720f * _uiScale)));

    private void ApplyAccessibilitySettings(bool resizeWindow, bool save)
    {
        _accessibilitySettings = _accessibilitySettings.Normalize();
        _uiScale = AccessibilitySettings.ClampUiScale(_accessibilitySettings.UiScale);
        _highContrast = _accessibilitySettings.HighContrast;
        _showCommandLog = _accessibilitySettings.ShowCommandLog;
        ApplyAccessibilityPalette(_highContrast);
        _world?.SetAccessibilitySettings(_accessibilitySettings);
        if (resizeWindow && DisplayServer.GetName() != "headless")
        {
            GetWindow().Size = ScaledWindowSize();
        }

        if (save)
        {
            SaveAccessibilitySettings();
        }
    }

    private static void ApplyAccessibilityPalette(bool highContrast)
    {
        if (highContrast)
        {
            PanelColor = Colors.Black;
            PanelBorder = Colors.White;
            TextColor = Colors.White;
            MutedText = new Color("d9e2ec");
            FriendlyAccent = new Color("ffff66");
        }
        else
        {
            PanelColor = new Color("121922");
            PanelBorder = new Color("2b3948");
            TextColor = new Color("e7edf5");
            MutedText = new Color("93a4b8");
            FriendlyAccent = new Color("ffd166");
        }
    }

    private void CycleUiScale()
    {
        _accessibilitySettings = _accessibilitySettings with
        {
            UiScale = AccessibilitySettings.NextUiScale(_uiScale),
            HighContrast = _highContrast,
            ShowCommandLog = _showCommandLog
        };
        ApplyAccessibilitySettings(resizeWindow: true, save: true);
        RefreshUiViewsAfterAccessibilityChange();
    }

    private void ToggleHighContrast()
    {
        _accessibilitySettings = _accessibilitySettings with
        {
            HighContrast = !_highContrast,
            UiScale = _uiScale,
            ShowCommandLog = _showCommandLog
        };
        ApplyAccessibilitySettings(resizeWindow: false, save: true);
        RefreshUiViewsAfterAccessibilityChange();
    }

    private void ToggleCommandLog()
    {
        _showCommandLog = !_showCommandLog;
        SaveAccessibilitySettings();
        ShowStatus(_showCommandLog ? "Command log shown." : "Command log hidden.", 1.5);
    }

    private void LoadHotkeySettings(string dataRoot)
    {
        _hotkeyCatalog = HotkeyActionCatalog.LoadFromFile(Path.Combine(dataRoot, "input", "hotkey_actions.json"));
        _classicHotkeyProfile = HotkeyProfile.LoadFromFile(
            Path.Combine(dataRoot, "input", "hotkey_profiles", "classic.json"));
        _hotkeyProfilePath = ProjectSettings.GlobalizePath("user://hotkey_profile.json");
        _settingsError = string.Empty;
        _settingsMessage = string.Empty;
        _hotkeyProfile = null;
        if (File.Exists(_hotkeyProfilePath))
        {
            try
            {
                var loaded = HotkeyProfile.LoadFromFile(_hotkeyProfilePath);
                var issues = HotkeyProfileValidator.Validate(loaded, _hotkeyCatalog);
                if (issues.Any(issue => issue.Severity == HotkeyIssueSeverity.Error))
                {
                    _settingsError = "Saved hotkey profile had validation errors; loaded Classic instead.";
                }
                else
                {
                    _hotkeyProfile = loaded;
                }
            }
            catch (Exception exception)
            {
                _settingsError = $"Could not load saved hotkey profile ({exception.Message}); loaded Classic instead.";
            }
        }

        if (_hotkeyProfile is null)
        {
            _hotkeyProfile = _classicHotkeyProfile.Clone("custom", "Custom");
        }

        RebuildHotkeyResolver();
    }

    private void RebuildHotkeyResolver()
    {
        _hotkeyResolver = _hotkeyProfile is not null && _hotkeyCatalog is not null
            ? HotkeyResolver.Compile(_hotkeyProfile, _hotkeyCatalog)
            : null;
    }

    private IReadOnlyList<HotkeyValidationIssue> HotkeySettingsIssues() =>
        _hotkeyProfile is not null && _hotkeyCatalog is not null
            ? HotkeyProfileValidator.Validate(_hotkeyProfile, _hotkeyCatalog)
            : Array.Empty<HotkeyValidationIssue>();

    private void SaveHotkeyProfile()
    {
        if (_hotkeyProfile is null || _hotkeyProfilePath.Length == 0)
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(_hotkeyProfilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            _hotkeyProfile.SaveToFile(_hotkeyProfilePath);
        }
        catch (Exception exception)
        {
            _settingsError = $"Could not save hotkeys: {exception.Message}";
        }
    }

    private void OpenCodexScreen(
        CodexTab? tab = null,
        string? raceId = null,
        string? entryId = null,
        bool? guided = null,
        int? manualPage = null)
    {
        if (_codexCatalog is null)
        {
            return;
        }

        _audio?.PlaySfx("ui_open");
        _screen = ScreenMode.Codex;
        _world?.SetWorldVisible(false);
        if (tab is CodexTab requestedTab)
        {
            _codexTab = requestedTab;
        }

        if (!string.IsNullOrWhiteSpace(raceId) && _codexCatalog.Races.ContainsKey(raceId))
        {
            if (!string.Equals(_codexRaceId, raceId, StringComparison.Ordinal))
            {
                _codexSelectedId = null;
                _codexGuideIndex = 0;
            }

            _codexRaceId = raceId;
        }

        if (!_codexCatalog.Races.ContainsKey(_codexRaceId))
        {
            _codexRaceId = _codexCatalog.RaceOrder[0];
        }

        if (guided is bool guidedValue)
        {
            _codexGuided = guidedValue;
            _codexGuideIndex = 0;
        }

        if (manualPage is int requestedPage)
        {
            _codexManualPage = Math.Clamp(requestedPage, 0, TutorialPages.Length - 1);
        }

        if (!string.IsNullOrWhiteSpace(entryId) && _codexCatalog.TryGetEntry(entryId, out var entry))
        {
            _codexRaceId = entry.RaceId;
            _codexSelectedId = entry.Id;
        }
        else if (!string.IsNullOrWhiteSpace(raceId))
        {
            _codexSelectedId = null;
        }

        EnsureCodexSelection();
        RefreshCodexView();
        UpdateScreenViews();
        GetWindow().Title = "Vibecraft - Help & Codex";
        RequestRedraw();
    }

    private static bool TryParseCodexTab(string token, out CodexTab tab, out bool guided)
    {
        guided = false;
        switch (token)
        {
            case "tree":
            case "tech":
            case "techtree":
                tab = CodexTab.TechTrees;
                return true;
            case "guide":
            case "guided":
            case "guidedpath":
                tab = CodexTab.TechTrees;
                guided = true;
                return true;
            case "units":
            case "unit":
                tab = CodexTab.Units;
                return true;
            case "buildings":
            case "building":
                tab = CodexTab.Buildings;
                return true;
            case "upgrades":
            case "upgrade":
            case "addons":
            case "addon":
                tab = CodexTab.Upgrades;
                return true;
            case "manual":
            case "tutorial":
            case "help":
            case "lore":
                tab = CodexTab.Manual;
                return true;
            case "campaign":
            case "chronicle":
            case "campaign_chronicle":
            case "hinge":
                tab = CodexTab.Campaign;
                return true;
            default:
                tab = CodexTab.TechTrees;
                return false;
        }
    }

    private void OpenCodexFromArgument(string spec)
    {
        CodexTab? tab = null;
        string? race = null;
        string? entry = null;
        var guided = false;
        const int manualPage = 0;
        var parts = spec.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var index = 0;
        if (parts.Length > 0)
        {
            var first = parts[0].ToLowerInvariant();
            if (_codexCatalog?.Races.ContainsKey(first) == true)
            {
                race = first;
                index = 1;
            }
            else if (TryParseCodexTab(first, out var firstTab, out var firstGuided))
            {
                tab = firstTab;
                guided = firstGuided;
                index = 1;
            }
        }

        if (index < parts.Length)
        {
            var token = parts[index];
            if (TryParseCodexTab(token.ToLowerInvariant(), out var parsedTab, out var parsedGuided))
            {
                tab = parsedTab;
                guided = parsedGuided;
                index++;
            }
            else if (_codexCatalog?.TryGetEntry(token, out var directEntry) == true)
            {
                entry = directEntry.Id;
                race = directEntry.RaceId;
                tab ??= TabForKind(directEntry.Kind);
                index++;
            }
        }

        if (index < parts.Length)
        {
            entry = parts[index];
        }

        if (!string.IsNullOrWhiteSpace(entry) && _codexCatalog?.TryGetEntry(entry, out var resolved) == true)
        {
            race = resolved.RaceId;
            tab ??= TabForKind(resolved.Kind);
        }
        else
        {
            entry = null;
        }

        OpenCodexScreen(tab ?? CodexTab.TechTrees, race, entry, guided, manualPage);
    }

    private void PrintCodexOpenState(string prefix)
    {
        var guideCount = _codexCatalog?.Races.TryGetValue(_codexRaceId, out var race) == true ? race.Guide.Count : 0;
        GD.Print(
            $"Vibecraft {prefix}: ok tab={_codexTab} race={_codexRaceId} entry={_codexSelectedId ?? "none"} " +
            $"guided={_codexGuided} guide={_codexGuideIndex + 1}/{guideCount} manual={_codexManualPage + 1}/{TutorialPages.Length}");
    }

    private void SelectCodexTab(CodexTab tab)
    {
        if (_codexTab == tab)
        {
            RefreshCodexView();
            return;
        }

        _codexTab = tab;
        if (tab == CodexTab.Manual)
        {
            _codexManualPage = Math.Clamp(_codexManualPage, 0, TutorialPages.Length - 1);
        }
        else if (tab != CodexTab.Campaign)
        {
            EnsureCodexSelection();
        }

        RefreshCodexView();
    }

    private void SelectCodexRace(string raceId)
    {
        if (_codexCatalog is null || !_codexCatalog.Races.ContainsKey(raceId))
        {
            return;
        }

        if (!string.Equals(_codexRaceId, raceId, StringComparison.Ordinal))
        {
            _codexRaceId = raceId;
            _codexSelectedId = null;
            _codexGuideIndex = 0;
        }

        EnsureCodexSelection();
        RefreshCodexView();
    }

    private void SelectCodexEntry(string entryId)
    {
        if (_codexCatalog is null || !_codexCatalog.TryGetEntry(entryId, out var entry))
        {
            return;
        }

        _codexRaceId = entry.RaceId;
        _codexSelectedId = entry.Id;
        _codexGuided = false;
        if (_codexTab is not (CodexTab.TechTrees or CodexTab.Manual or CodexTab.Campaign))
        {
            _codexTab = TabForKind(entry.Kind);
        }

        RefreshCodexView();
    }

    private void OpenCodexEntryDetails(string entryId)
    {
        if (_codexCatalog is null || !_codexCatalog.TryGetEntry(entryId, out var entry))
        {
            return;
        }

        _codexRaceId = entry.RaceId;
        _codexSelectedId = entry.Id;
        _codexGuided = false;
        _codexTab = TabForKind(entry.Kind);
        RefreshCodexView();
    }

    private void ViewCodexEntryInTree(string entryId)
    {
        if (_codexCatalog is null || !_codexCatalog.TryGetEntry(entryId, out var entry))
        {
            return;
        }

        _codexRaceId = entry.RaceId;
        _codexSelectedId = entry.Id;
        _codexGuided = false;
        _codexTab = CodexTab.TechTrees;
        RefreshCodexView();
    }

    private void SetCodexGuided(bool guided)
    {
        _codexGuided = guided;
        if (guided)
        {
            var guideCount = _codexCatalog?.Races.TryGetValue(_codexRaceId, out var race) == true ? race.Guide.Count : 0;
            _codexGuideIndex = Math.Clamp(_codexGuideIndex, 0, Math.Max(0, guideCount - 1));
        }

        RefreshCodexView();
    }

    private void SetCodexGuideStep(int index)
    {
        var guideCount = _codexCatalog?.Races.TryGetValue(_codexRaceId, out var race) == true ? race.Guide.Count : 0;
        if (guideCount <= 0)
        {
            return;
        }

        _codexGuideIndex = Math.Clamp(index, 0, guideCount - 1);
        _codexGuided = true;
        RefreshCodexView();
    }

    private void SetCodexManualPage(int page)
    {
        _codexManualPage = Math.Clamp(page, 0, TutorialPages.Length - 1);
        RefreshCodexView();
    }

    private static CodexTab TabForKind(TechTreeEntryKind kind) => kind switch
    {
        TechTreeEntryKind.Building => CodexTab.Buildings,
        TechTreeEntryKind.Unit => CodexTab.Units,
        TechTreeEntryKind.Ability => CodexTab.Units,
        _ => CodexTab.Upgrades
    };

    private void EnsureCodexSelection()
    {
        if (_codexCatalog is null || _codexTab is CodexTab.Manual or CodexTab.Campaign)
        {
            return;
        }

        if (!_codexCatalog.Races.ContainsKey(_codexRaceId))
        {
            _codexRaceId = _codexCatalog.RaceOrder[0];
        }

        if (_codexSelectedId is not null &&
            _codexCatalog.TryGetEntry(_codexSelectedId, out var existing) &&
            existing.RaceId == _codexRaceId &&
            CodexEntryMatchesTab(existing, _codexTab))
        {
            return;
        }

        _codexSelectedId = DefaultCodexEntry(_codexRaceId, _codexTab);
    }

    private bool CodexEntryMatchesTab(TechTreeEntry entry, CodexTab tab) => tab switch
    {
        CodexTab.TechTrees => true,
        CodexTab.Units => entry.Kind is TechTreeEntryKind.Unit or TechTreeEntryKind.Ability,
        CodexTab.Buildings => entry.Kind == TechTreeEntryKind.Building,
        CodexTab.Upgrades => entry.Kind is TechTreeEntryKind.Upgrade or TechTreeEntryKind.Addon,
        _ => false
    };

    private string? DefaultCodexEntry(string raceId, CodexTab tab)
    {
        if (_codexCatalog is null)
        {
            return null;
        }

        var entries = _codexCatalog.EntriesForRace(raceId);
        return tab switch
        {
            CodexTab.TechTrees => entries.FirstOrDefault(entry => entry.Kind == TechTreeEntryKind.Building)?.Id,
            CodexTab.Units => entries.FirstOrDefault(entry => entry.Kind == TechTreeEntryKind.Unit)?.Id,
            CodexTab.Buildings => entries.FirstOrDefault(entry => entry.Kind == TechTreeEntryKind.Building)?.Id,
            CodexTab.Upgrades => entries.FirstOrDefault(entry => entry.Kind == TechTreeEntryKind.Upgrade)?.Id
                                 ?? entries.FirstOrDefault(entry => entry.Kind == TechTreeEntryKind.Addon)?.Id,
            _ => null
        };
    }

    private void RefreshCodexView()
    {
        if (_codexView is null || _codexCatalog is null)
        {
            return;
        }

        _codexView.Refresh(BuildCodexViewState());
        if (_screen == ScreenMode.Codex)
        {
            GetWindow().Title = "Vibecraft - Help & Codex";
        }
    }

    private CodexViewState BuildCodexViewState()
    {
        var model = _codexCatalog!;
        var catalog = _library!.Catalog;
        var race = model.Races[_codexRaceId];
        var tabs = new[]
        {
            new CodexTabItem(CodexTab.TechTrees, "TECH TREES", _codexTab == CodexTab.TechTrees),
            new CodexTabItem(CodexTab.Units, "UNITS", _codexTab == CodexTab.Units),
            new CodexTabItem(CodexTab.Buildings, "BUILDINGS", _codexTab == CodexTab.Buildings),
            new CodexTabItem(CodexTab.Upgrades, "UPGRADES & ADD-ONS", _codexTab == CodexTab.Upgrades),
            new CodexTabItem(CodexTab.Manual, "FIELD MANUAL", _codexTab == CodexTab.Manual),
            new CodexTabItem(CodexTab.Campaign, "CAMPAIGN CHRONICLE", _codexTab == CodexTab.Campaign)
        };
        var raceItems = model.RaceOrder
            .Select(id =>
            {
                var info = model.Races[id];
                return new CodexRaceItem(id, info.Name, info.Register, CodexView.RaceAccent(id), id == _codexRaceId);
            })
            .ToArray();
        var summary = $"{model.RaceOrder.Count} RACES · {catalog.Units.Count} UNITS · {catalog.Buildings.Count} BUILDINGS · " +
                      $"{catalog.Upgrades.Count} UPGRADES · {catalog.Addons.Count} ADD-ONS · {catalog.Abilities.Count} ABILITIES";

        CodexTreeState? tree = null;
        CodexGuideState? guide = null;
        CodexDetailState? detail = null;
        CodexCampaignChronicleState? chronicle = null;
        string listTitle = string.Empty;
        IReadOnlyList<CodexListRow> listRows = Array.Empty<CodexListRow>();
        if (_codexTab == CodexTab.TechTrees && _codexCatalog is not null)
        {
            var selected = _codexSelectedId is not null && model.TryGetEntry(_codexSelectedId, out var selectedEntry)
                ? selectedEntry
                : null;
            tree = BuildCodexTreeState(race, selected);
            if (_codexGuided && race.Guide.Count > 0)
            {
                _codexGuideIndex = Math.Clamp(_codexGuideIndex, 0, race.Guide.Count - 1);
                guide = BuildCodexGuideState(race, _codexGuideIndex);
            }
            else if (selected is not null)
            {
                detail = BuildCodexDetailState(selected, showViewInTree: false);
            }
        }
        else if (_codexTab == CodexTab.Campaign)
        {
            chronicle = BuildCodexCampaignChronicleState();
        }
        else if (_codexTab != CodexTab.Manual)
        {
            var entries = _codexTab switch
            {
                CodexTab.Units => model.EntriesForRace(_codexRaceId, TechTreeEntryKind.Unit),
                CodexTab.Buildings => model.EntriesForRace(_codexRaceId, TechTreeEntryKind.Building),
                _ => model.EntriesForRace(_codexRaceId)
                    .Where(entry => entry.Kind is TechTreeEntryKind.Upgrade or TechTreeEntryKind.Addon)
                    .ToArray()
            };
            listRows = entries
                .Select(entry => new CodexListRow(
                    entry.Id,
                    entry.Name,
                    _codexTab == CodexTab.Upgrades
                        ? (entry.Kind == TechTreeEntryKind.Addon ? "Add-on" : "Upgrade")
                        : entry.Role,
                    entry.Id,
                    entry.Id == _codexSelectedId))
                .ToArray();
            listTitle = _codexTab switch
            {
                CodexTab.Units => $"Units · {race.Name} ({entries.Count})",
                CodexTab.Buildings => $"Buildings · {race.Name} ({entries.Count})",
                _ => $"Upgrades & add-ons · {race.Name} ({entries.Count})"
            };
            if (_codexSelectedId is not null && model.TryGetEntry(_codexSelectedId, out var selectedEntry))
            {
                detail = BuildCodexDetailState(selectedEntry, showViewInTree: true);
            }
        }

        IReadOnlyList<TutorialPageData>? manualPages = null;
        if (_codexTab == CodexTab.Manual)
        {
            manualPages = TutorialPages.Select(page => new TutorialPageData(page.Title, page.Lines, page.Images)).ToArray();
            _codexManualPage = Math.Clamp(_codexManualPage, 0, manualPages.Count - 1);
        }

        var title = _codexTab switch
        {
            CodexTab.TechTrees => $"{race.Name} Tech Tree",
            CodexTab.Units => $"{race.Name} Units",
            CodexTab.Buildings => $"{race.Name} Buildings",
            CodexTab.Upgrades => $"{race.Name} Upgrades",
            CodexTab.Campaign => "Campaign Chronicle",
            _ => "Field Manual"
        };

        return new CodexViewState(
            _codexTab,
            title,
            summary,
            tabs,
            raceItems,
            _codexTab != CodexTab.Manual && _codexTab != CodexTab.Campaign,
            $"{race.Name} · {race.Epithet} · Register of {race.Register}",
            race.Playstyle,
            race.Lore,
            _codexTab == CodexTab.TechTrees,
            _codexGuided,
            tree,
            guide,
            listTitle,
            listRows,
            detail,
            manualPages,
            _codexManualPage,
            chronicle);
    }

    private CodexTreeState BuildCodexTreeState(CodexRaceInfo race, TechTreeEntry? selected)
    {
        var model = _codexCatalog!;
        var catalog = _library!.Catalog;
        var selectedIds = new HashSet<string>(StringComparer.Ordinal);
        var prerequisiteIds = new HashSet<string>(StringComparer.Ordinal);
        var unlockIds = new HashSet<string>(StringComparer.Ordinal);

        if (_codexGuided && race.Guide.Count > 0)
        {
            var step = race.Guide[Math.Clamp(_codexGuideIndex, 0, race.Guide.Count - 1)];
            foreach (var entryId in step.EntryIds)
            {
                selectedIds.Add(entryId);
                foreach (var prerequisite in model.PrerequisiteClosure(entryId))
                {
                    prerequisiteIds.Add(prerequisite);
                }
            }
        }
        else if (selected is not null)
        {
            selectedIds.Add(selected.Id);
            foreach (var prerequisite in model.PrerequisiteClosure(selected.Id))
            {
                prerequisiteIds.Add(prerequisite);
            }

            foreach (var unlock in model.UnlockClosure(selected.Id))
            {
                unlockIds.Add(unlock);
            }
        }

        foreach (var id in selectedIds)
        {
            prerequisiteIds.Remove(id);
            unlockIds.Remove(id);
        }

        foreach (var id in prerequisiteIds)
        {
            unlockIds.Remove(id);
        }

        var hasHighlight = selectedIds.Count > 0 || prerequisiteIds.Count > 0 || unlockIds.Count > 0;
        CodexNodeTone ToneFor(string id)
        {
            if (selectedIds.Contains(id))
            {
                return CodexNodeTone.Selected;
            }

            if (prerequisiteIds.Contains(id))
            {
                return CodexNodeTone.Prerequisite;
            }

            if (unlockIds.Contains(id))
            {
                return CodexNodeTone.Unlock;
            }

            return hasHighlight ? CodexNodeTone.Dimmed : CodexNodeTone.Normal;
        }

        var buildings = model.EntriesForRace(race.Id, TechTreeEntryKind.Building)
            .Select(entry => catalog.GetBuilding(entry.Id))
            .ToArray();
        var rowsByColumn = new Dictionary<int, int>();
        var nodes = new List<CodexTreeBuildingNode>();
        var buildingIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in buildings)
        {
            buildingIds.Add(building.Id);
            var column = model.BuildingDepth(building.Id);
            rowsByColumn.TryGetValue(column, out var row);
            rowsByColumn[column] = row + 1;
            var entry = model.Entries[building.Id];
            var counts = $"{building.Trains.Count} units · {building.Researches.Count} research";
            if (building.Addons.Count > 0)
            {
                counts += $" · {building.Addons.Count} add-ons";
            }

            nodes.Add(new CodexTreeBuildingNode(
                building.Id,
                building.Name,
                entry.Role,
                FormatCost(building.Loam, building.Lumen),
                counts,
                building.Id,
                column,
                row,
                ToneFor(building.Id)));
        }

        var highlighted = new HashSet<string>(selectedIds.Concat(prerequisiteIds).Concat(unlockIds), StringComparer.Ordinal);
        var edges = model.Edges
            .Where(edge => edge.Kind == TechTreeEdgeKind.BuildingPrerequisite &&
                           buildingIds.Contains(edge.FromId) &&
                           buildingIds.Contains(edge.ToId))
            .Select(edge => new CodexTreeEdgeState(edge.FromId, edge.ToId,
                highlighted.Contains(edge.FromId) && highlighted.Contains(edge.ToId)))
            .ToArray();

        return new CodexTreeState(race.Name, race.Epithet, nodes, edges, _codexGuided);
    }

    private CodexGuideState BuildCodexGuideState(CodexRaceInfo race, int index)
    {
        var step = race.Guide[index];
        var entries = step.EntryIds
            .Select(id =>
            {
                _codexCatalog!.TryGetEntry(id, out var entry);
                return new CodexLinkItem(entry?.Name ?? id, id, entry is null ? string.Empty : KindShort(entry.Kind),
                    ImageGameId: id);
            })
            .ToArray();
        return new CodexGuideState(
            index,
            race.Guide.Count,
            step.Stage,
            step.Title,
            step.Instruction,
            step.Why,
            step.Optional,
            index > 0,
            index < race.Guide.Count - 1,
            entries);
    }

    private CodexDetailState BuildCodexDetailState(TechTreeEntry entry, bool showViewInTree)
    {
        var catalog = _library!.Catalog;
        var model = _codexCatalog!;
        var tickRate = Math.Max(1, catalog.TickRate);
        var raceLore = model.Races.TryGetValue(entry.RaceId, out var race) ? race.Lore : null;
        var lore = string.IsNullOrWhiteSpace(entry.Lore) ? null : entry.Lore;

        IReadOnlyList<CodexFactChip> chips;
        IReadOnlyList<string> notes;
        var linkGroups = new List<CodexLinkGroup>();
        string? portraitGameId = null;
        string? iconGameId = entry.Id;
        var show3DRender = false;
        var modelIsBuilding = false;
        string? modelId = null;
        string costLine = string.Empty;
        string timingLine = string.Empty;
        var kindLabel = KindShort(entry.Kind);

        CodexLinkItem[] Links(IEnumerable<TechTreeEdge> edges, bool incoming, string subLabel = "")
        {
            return edges.Select(edge =>
            {
                var targetId = incoming ? edge.FromId : edge.ToId;
                var target = model.TryGetEntry(targetId, out var targetEntry) ? targetEntry : null;
                return new CodexLinkItem(target?.Name ?? targetId, targetId, subLabel, ImageGameId: targetId);
            }).ToArray();
        }

        switch (entry.Kind)
        {
            case TechTreeEntryKind.Unit:
            {
                var unit = catalog.GetUnit(entry.Id);
                kindLabel = "Unit";
                portraitGameId = unit.Id;
                show3DRender = true;
                modelIsBuilding = false;
                modelId = unit.Id;
                var chipList = new List<CodexFactChip>
                {
                    new("HP", unit.MaxHp.ToString()),
                    new("ATK", unit.BonusDamage > 0 && unit.BonusVs is not null
                        ? $"{unit.AttackDamage}+{unit.BonusDamage} vs {unit.BonusVs}"
                        : unit.AttackDamage.ToString()),
                    new("ARM", unit.Shields > 0 ? $"{unit.Armor} + {unit.Shields} sh" : unit.Armor.ToString()),
                    new("SUPPLY", unit.Supply.ToString()),
                    new("VISION", unit.Vision.ToString("0.#"))
                };
                chips = chipList;
                var noteList = new List<string>
                {
                    $"Combat: range {unit.AttackRange:0.#}, cooldown {FormatSeconds(unit.AttackCooldownTicks, tickRate)}, speed {unit.Speed:0.#}, radius {unit.Radius:0.##}.",
                    $"Tags: {string.Join(", ", unit.Tags)} · Movement: {unit.MovementClass} · Train time {FormatSeconds(unit.TrainTicks, tickRate)}."
                };
                if (unit.BonusDamage > 0 && unit.BonusVs is not null)
                {
                    noteList.Add($"Bonus damage: +{unit.BonusDamage} versus {unit.BonusVs}.");
                }

                if (unit.IsDetector)
                {
                    noteList.Add("Detector: reveals hidden enemy units within vision range.");
                }

                if (unit.TransportCapacity > 0)
                {
                    noteList.Add($"Transport capacity: {unit.TransportCapacity}.");
                }

                if (!string.IsNullOrWhiteSpace(unit.WaterTraits.Summary))
                {
                    noteList.Add($"Water: {unit.WaterTraits.Summary}");
                }

                if (unit.RaceId == "unwritten" && !unit.IsWorker)
                {
                    noteList.Add("Readings: A Draft (baseline) / B Margin (+2 attack, +1 vision, -1 armor); swap out of combat. The Echo mirrors the Actual.");
                }

                if (unit.Hatchable)
                {
                    noteList.Add("Hatchable: can be spawned from Choir seed charges with HatchBrood.");
                }

                if (unit.Warpable)
                {
                    noteList.Add("Warpable: can arrive through a Rorgh Procession field.");
                }

                notes = noteList;
                costLine = $"Cost {FormatCost(unit.Loam, unit.Lumen)} · Train {FormatSeconds(unit.TrainTicks, tickRate)}";
                timingLine = $"{unit.Role} · {unit.MovementClass}";
                linkGroups.Add(new CodexLinkGroup("Trained at", Links(model.Incoming(unit.Id).Where(edge => edge.Kind == TechTreeEdgeKind.Trains), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Requires upgrade", Links(model.Incoming(unit.Id).Where(edge => edge.Kind == TechTreeEdgeKind.UpgradeUnlocks), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Abilities", model.Outgoing(unit.Id)
                    .Where(edge => edge.Kind == TechTreeEdgeKind.GrantsAbility)
                    .Select(edge =>
                    {
                        var ability = catalog.GetAbility(edge.ToId);
                        return new CodexLinkItem(ability.Name, ability.Id, $"{FormatSeconds(ability.CooldownTicks, tickRate)} cooldown",
                            ImageGameId: ability.Id);
                    })
                    .ToArray()));
                linkGroups.Add(new CodexLinkGroup("Morphs into", Links(model.Outgoing(unit.Id).Where(edge => edge.Kind == TechTreeEdgeKind.MorphsInto), incoming: false)));
                linkGroups.Add(new CodexLinkGroup("Morphs from", Links(model.Incoming(unit.Id).Where(edge => edge.Kind == TechTreeEdgeKind.MorphsInto), incoming: true)));
                break;
            }
            case TechTreeEntryKind.Building:
            {
                var building = catalog.GetBuilding(entry.Id);
                kindLabel = "Building";
                portraitGameId = building.Id;
                show3DRender = true;
                modelIsBuilding = true;
                modelId = building.Id;
                var chipList = new List<CodexFactChip>
                {
                    new("HP", building.MaxHp.ToString()),
                    new("ARM", building.Armor.ToString()),
                    new("VISION", building.Vision.ToString()),
                    new("RADIUS", building.Radius.ToString("0.##"))
                };
                if (building.SupplyProvided > 0)
                {
                    chipList.Add(new("SUPPLY", $"+{building.SupplyProvided}"));
                }

                chips = chipList;
                var noteList = new List<string>();
                if (building.RequiresBuildingId is string requiredBuilding)
                {
                    noteList.Add($"Requires a completed {EntryName(requiredBuilding)}.");
                }

                if (building.SupplyProvided > 0)
                {
                    noteList.Add($"Supply: +{building.SupplyProvided} (shared cap {catalog.MaxSupply}).");
                }

                if (building.DropOff)
                {
                    noteList.Add("Drop-off point for Loam and Lumen.");
                }

                if (building.Role == BuildingRole.Headquarters)
                {
                    noteList.Add("Expansion base: additional headquarters extend supply, drop-off and worker production.");
                }

                if (building.Role == BuildingRole.Hearthtap)
                {
                    noteList.Add("Must be placed on a free Hearthwell to extract Lumen.");
                }

                if (building.AuraRadius > 0f)
                {
                    var parts = new List<string>();
                    if (building.AuraArmorBonus != 0) parts.Add($"+{building.AuraArmorBonus} armor");
                    if (building.AuraAttackBonus != 0) parts.Add($"+{building.AuraAttackBonus} attack");
                    if (building.AuraVisionBonus > 0.0) parts.Add($"+{building.AuraVisionBonus:0.#} vision");
                    if (parts.Count == 0) parts.Add("support aura");
                    noteList.Add($"Aura: {building.AuraName} (radius {building.AuraRadius:0.#}, {string.Join(", ", parts)}).");
                }

                if (building.CanopyRadius > 0f)
                {
                    noteList.Add($"Living Canopy radius: {building.CanopyRadius:0.#}.");
                }

                if (building.ProcessionRadius > 0f)
                {
                    noteList.Add($"Procession field radius: {building.ProcessionRadius:0.#}.");
                }

                if (building.FrameRadius > 0f)
                {
                    noteList.Add($"Palimpsest Frame radius: {building.FrameRadius:0.#}.");
                }

                if (building.CanDecamp)
                {
                    noteList.Add("Can Decamp and relocate to a new position.");
                }

                notes = noteList;
                costLine = $"Cost {FormatCost(building.Loam, building.Lumen)} · Build {FormatSeconds(building.BuildTicks, tickRate)}";
                timingLine = building.Role switch
                {
                    BuildingRole.Headquarters => "Headquarters · expansion base · drop-off",
                    BuildingRole.Production => "Production building",
                    BuildingRole.Supply => "Supply building",
                    BuildingRole.Hearthtap => "Lumen extractor",
                    _ => "Tech building"
                };
                linkGroups.Add(new CodexLinkGroup("Requires", Links(model.Incoming(building.Id).Where(edge => edge.Kind == TechTreeEdgeKind.BuildingPrerequisite), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Trains", model.Outgoing(building.Id)
                    .Where(edge => edge.Kind == TechTreeEdgeKind.Trains)
                    .Select(edge =>
                    {
                        var unit = catalog.GetUnit(edge.ToId);
                        return new CodexLinkItem(unit.Name, unit.Id, unit.Role, ImageGameId: unit.Id);
                    })
                    .ToArray()));
                linkGroups.Add(new CodexLinkGroup("Researches", model.Outgoing(building.Id)
                    .Where(edge => edge.Kind == TechTreeEdgeKind.Researches)
                    .Select(edge =>
                    {
                        var upgrade = catalog.GetUpgrade(edge.ToId);
                        return new CodexLinkItem(upgrade.Name, upgrade.Id, FormatCost(upgrade.Loam, upgrade.Lumen),
                            ImageGameId: upgrade.Id);
                    })
                    .ToArray()));
                linkGroups.Add(new CodexLinkGroup("Add-ons", Links(model.Outgoing(building.Id).Where(edge => edge.Kind == TechTreeEdgeKind.AttachesAddon), incoming: false)));
                break;
            }
            case TechTreeEntryKind.Upgrade:
            {
                var upgrade = catalog.GetUpgrade(entry.Id);
                kindLabel = "Upgrade";
                portraitGameId = null;
                chips = UpgradeEffectChips(upgrade);
                var noteList = new List<string>();
                if (!string.IsNullOrWhiteSpace(upgrade.Description))
                {
                    noteList.Add(upgrade.Description);
                }

                if (upgrade.RequiresUpgradeId is string requiredUpgrade)
                {
                    noteList.Add($"Requires completed upgrade: {EntryName(requiredUpgrade)}.");
                }

                if (upgrade.RequiredAddonId is string requiredAddon)
                {
                    noteList.Add($"Requires completed add-on: {EntryName(requiredAddon)}.");
                }

                notes = noteList;
                costLine = $"Cost {FormatCost(upgrade.Loam, upgrade.Lumen)} · Research {FormatSeconds(upgrade.ResearchTicks, tickRate)}";
                timingLine = $"Researched at {EntryName(upgrade.BuildingId)}";
                linkGroups.Add(new CodexLinkGroup("Researched at", Links(model.Incoming(upgrade.Id).Where(edge => edge.Kind == TechTreeEdgeKind.Researches), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Requires upgrade", Links(model.Incoming(upgrade.Id).Where(edge => edge.Kind == TechTreeEdgeKind.UpgradePrerequisite), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Requires add-on", Links(model.Incoming(upgrade.Id).Where(edge => edge.Kind == TechTreeEdgeKind.AddonPrerequisite), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Unlocks units", model.Outgoing(upgrade.Id)
                    .Where(edge => edge.Kind == TechTreeEdgeKind.UpgradeUnlocks)
                    .Select(edge =>
                    {
                        var unit = catalog.GetUnit(edge.ToId);
                        return new CodexLinkItem(unit.Name, unit.Id, unit.Role, ImageGameId: unit.Id);
                    })
                    .ToArray()));
                linkGroups.Add(new CodexLinkGroup("Required for", Links(model.Outgoing(upgrade.Id).Where(edge => edge.Kind == TechTreeEdgeKind.UpgradePrerequisite), incoming: false)));
                break;
            }
            case TechTreeEntryKind.Addon:
            {
                var addon = catalog.GetAddon(entry.Id);
                kindLabel = "Add-on";
                portraitGameId = addon.Id;
                chips = AddonEffectChips(addon, tickRate);
                var noteList = new List<string> { addon.Description };
                if (!string.IsNullOrWhiteSpace(addon.AttachesToBuildingId))
                {
                    noteList.Add($"Attaches to {EntryName(addon.AttachesToBuildingId)}. Add-on HP {addon.MaxHp}.");
                }

                notes = noteList;
                costLine = $"Cost {FormatCost(addon.Loam, addon.Lumen)} · Build {FormatSeconds(addon.BuildTicks, tickRate)}";
                timingLine = "Building add-on";
                linkGroups.Add(new CodexLinkGroup("Attaches to", Links(model.Incoming(addon.Id).Where(edge => edge.Kind == TechTreeEdgeKind.AttachesAddon), incoming: true)));
                linkGroups.Add(new CodexLinkGroup("Unlocks research", Links(model.Outgoing(addon.Id).Where(edge => edge.Kind == TechTreeEdgeKind.AddonPrerequisite), incoming: false)));
                break;
            }
            default:
            {
                var ability = catalog.GetAbility(entry.Id);
                kindLabel = "Ability";
                portraitGameId = null;
                chips = new[]
                {
                    new CodexFactChip("COOLDOWN", FormatSeconds(ability.CooldownTicks, tickRate)),
                    new CodexFactChip("RANGE", ability.Range.ToString("0.#")),
                    new CodexFactChip("AMOUNT", ability.Amount.ToString()),
                    new CodexFactChip("TARGET", TargetModeLabel(ability.TargetMode))
                };
                var noteList = new List<string> { ability.Description };
                if (ability.ChannelTicks > 0)
                {
                    noteList.Add($"Channeled for {FormatSeconds(ability.ChannelTicks, tickRate)}" +
                                 (ability.InterruptOnDamage ? "; interrupted by damage or new orders." : "."));
                }

                if (ability.StatusEffectId is string statusId && catalog.StatusEffects.TryGetValue(statusId, out var status))
                {
                    noteList.Add($"Status: {status.Name} — {status.Description}");
                }

                notes = noteList;
                costLine = $"Cooldown {FormatSeconds(ability.CooldownTicks, tickRate)}";
                timingLine = $"Effect: {ability.Effect} · Amount {ability.Amount} · Radius {ability.Radius:0.#}";
                linkGroups.Add(new CodexLinkGroup("Granted by", Links(model.Incoming(ability.Id).Where(edge => edge.Kind == TechTreeEdgeKind.GrantsAbility), incoming: true)));
                break;
            }
        }

        return new CodexDetailState(
            entry.Id,
            kindLabel,
            entry.Name,
            $"{model.Races[entry.RaceId].Name} · {entry.Role}",
            entry.RaceId,
            portraitGameId,
            iconGameId,
            show3DRender,
            modelIsBuilding,
            modelId,
            costLine,
            timingLine,
            lore,
            raceLore,
            chips,
            linkGroups.Where(group => group.Items.Count > 0).ToArray(),
            notes,
            showViewInTree,
            !showViewInTree,
            BuildCodexUnlockBadge(entry),
            BuildCodexLedgerNotes(entry),
            BuildActiveCustomCodexLore(entry));
    }

    private string EntryName(string id) =>
        _codexCatalog is not null && _codexCatalog.TryGetEntry(id, out var entry) ? entry.Name : id;

    private Texture2D? ResolveTutorialImageAsset(TutorialImageData image) => image.Kind switch
    {
        TutorialImageKind.Art => GetEnvironmentTexture(image.Id),
        TutorialImageKind.Icon => GetEntityIconTexture(image.Id),
        _ => TryGetCodexPortrait(image.Id)
    };

    private Texture2D? TryGetCodexPortrait(string gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            return null;
        }

        if (_portraitByGameId.TryGetValue(gameId, out var portraitId))
        {
            return GetPortraitTexture(portraitId);
        }

        // Also allow direct portrait IDs (race, character and legacy portraits) for
        // Field Manual illustrations and any non-entity codex references.
        var direct = GetPortraitTexture(gameId);
        if (direct is not null)
        {
            return direct;
        }

        return _activeCustomCampaign is not null
            ? TryGetCustomPortraitTexture(_activeCustomCampaign, gameId)
            : null;
    }

    private static string KindShort(TechTreeEntryKind kind) => kind switch
    {
        TechTreeEntryKind.Building => "Building",
        TechTreeEntryKind.Unit => "Unit",
        TechTreeEntryKind.Upgrade => "Upgrade",
        TechTreeEntryKind.Addon => "Add-on",
        _ => "Ability"
    };

    private static string FormatCost(int loam, int lumen) =>
        lumen > 0 ? $"{loam} Loam + {lumen} Lumen" : $"{loam} Loam";

    private static string FormatSeconds(int ticks, int tickRate) =>
        $"{ticks / (float)Math.Max(1, tickRate):0.#}s";

    private static string TargetModeLabel(AbilityTargetMode mode) => mode switch
    {
        AbilityTargetMode.Self => "Self",
        AbilityTargetMode.FriendlyUnit => "Friendly unit",
        AbilityTargetMode.EnemyUnit => "Enemy unit",
        AbilityTargetMode.AlliedArea => "Allied area",
        AbilityTargetMode.HostileArea => "Hostile area",
        _ => mode.ToString()
    };

    private static IReadOnlyList<CodexFactChip> UpgradeEffectChips(UpgradeDefinition upgrade)
    {
        var chips = new List<CodexFactChip>();
        void AddInt(string label, int value, string suffix = "")
        {
            if (value != 0)
            {
                chips.Add(new CodexFactChip(label, $"{(value > 0 ? "+" : string.Empty)}{value}{suffix}"));
            }
        }

        void AddDouble(string label, double value, string suffix = "")
        {
            if (Math.Abs(value) > 0.0001)
            {
                chips.Add(new CodexFactChip(label, $"{(value > 0 ? "+" : string.Empty)}{value:0.#}{suffix}"));
            }
        }

        AddInt("ATTACK", upgrade.AttackBonus);
        AddInt("ARMOR", upgrade.ArmorBonus);
        AddDouble("VISION", upgrade.VisionBonus);
        AddInt("STANDARD HP", upgrade.StandardHpBonus);
        AddInt("AURA R", upgrade.StandardAuraRadiusBonus);
        if (upgrade.EdictCooldownReductionTicks != 0)
        {
            chips.Add(new CodexFactChip("EDICT CD", $"-{upgrade.EdictCooldownReductionTicks / 20f:0.#}s"));
        }

        if (upgrade.CensusSurveyCooldownReductionTicks != 0)
        {
            chips.Add(new CodexFactChip("CENSUS CD", $"-{upgrade.CensusSurveyCooldownReductionTicks / 20f:0.#}s"));
        }

        AddInt("TRAIN SPEED", upgrade.ProductionSpeedBonusPercent, "%");
        AddInt("PACK CAP", upgrade.PackTacticsCapBonus);
        AddInt("SEED CAP", upgrade.SeedChargeCapBonus);
        if (upgrade.SeedRegenReductionTicks != 0)
        {
            chips.Add(new CodexFactChip("SEED REGEN", $"-{upgrade.SeedRegenReductionTicks / 20f:0.#}s"));
        }

        AddInt("SUCCESSION", upgrade.SuccessionCostReduction);
        if (upgrade.SuccessionTransitionReductionTicks != 0)
        {
            chips.Add(new CodexFactChip("SUCCESSION TIME", $"-{upgrade.SuccessionTransitionReductionTicks / 20f:0.#}s"));
        }

        AddInt("LATTICE ARMOR", upgrade.LatticeArmorBonus);
        AddDouble("LATTICE R", upgrade.LatticeRadiusBonus);
        if (upgrade.WelcomeDurationBonusTicks != 0)
        {
            chips.Add(new CodexFactChip("WELCOME", $"+{upgrade.WelcomeDurationBonusTicks / 20f:0.#}s"));
        }

        AddInt("TESTIMONY", upgrade.TestimonyBonus);
        AddInt("INSIGHT", upgrade.InsightBonus);
        if (upgrade.EchoReformReductionTicks != 0)
        {
            chips.Add(new CodexFactChip("ECHO REFORM", $"-{upgrade.EchoReformReductionTicks / 20f:0.#}s"));
        }

        AddInt("MAX DEBT", upgrade.MaxDebtBonus);
        AddInt("ADVANCE FEE", upgrade.AdvanceSurchargeReductionPercent, "%");
        AddDouble("FRAME R", upgrade.FrameRadiusBonus);
        if (chips.Count == 0)
        {
            chips.Add(new CodexFactChip("EFFECT", "Special"));
        }

        return chips;
    }

    private static IReadOnlyList<CodexFactChip> AddonEffectChips(AddonDefinition addon, int tickRate)
    {
        var chips = new List<CodexFactChip>
        {
            new("ADD-ON HP", addon.MaxHp.ToString()),
            new("BUILD", FormatSeconds(addon.BuildTicks, tickRate))
        };
        if (addon.ProductionSpeedBonusPercent != 0)
        {
            chips.Add(new CodexFactChip("TRAIN SPEED", $"+{addon.ProductionSpeedBonusPercent}%"));
        }

        if (addon.ProductionSpeedBonusPercent == 0)
        {
            chips.Add(new CodexFactChip("ROLE", "Tech research"));
        }

        return chips;
    }

    private void OpenSettingsScreen()
    {
        _audio?.PlaySfx("ui_open");
        _screen = ScreenMode.Settings;
        _world?.SetWorldVisible(false);
        _capturingHotkeyActionId = null;
        _capturingHotkeySlot = -1;
        _settingsError = string.Empty;
        _settingsMessage = string.Empty;
        var count = _hotkeyCatalog?.Actions.Count ?? 0;
        _selectedHotkeyIndex = count == 0 ? 0 : Math.Clamp(_selectedHotkeyIndex, 0, count - 1);
        _hotkeyPage = _selectedHotkeyIndex / HotkeyPageSize;
        BuildSettingsButtons();
        UpdateScreenViews();
        GetWindow().Title = "Vibecraft - Hotkey Settings";
        RequestRedraw();
    }

    private void StartHotkeyCapture(string actionId, int slot)
    {
        if (_hotkeyProfile is null || _hotkeyCatalog is null || !_hotkeyCatalog.TryGetAction(actionId, out var action))
        {
            return;
        }

        var bindings = _hotkeyProfile.GetBindingStrings(actionId);
        if (slot == 1 && bindings.Count < 1)
        {
            _settingsError = "Set slot 1 before adding a second binding.";
            _settingsMessage = string.Empty;
            return;
        }

        _capturingHotkeyActionId = actionId;
        _capturingHotkeySlot = slot;
        _settingsError = string.Empty;
        _settingsMessage = $"Press a key or mouse button for [{action.Name}] slot {slot + 1}. Esc cancels.";
        BuildSettingsButtons();
    }

    private void CancelHotkeyCapture(string? message = null)
    {
        _capturingHotkeyActionId = null;
        _capturingHotkeySlot = -1;
        if (message is not null)
        {
            _settingsMessage = message;
        }

        BuildSettingsButtons();
    }

    private void ClearHotkeySlot(string actionId, int slot)
    {
        if (_hotkeyProfile is null || _hotkeyCatalog is null)
        {
            return;
        }

        var result = HotkeyProfileEditor.TryClearBinding(_hotkeyProfile, _hotkeyCatalog, actionId, slot);
        if (!result.Success)
        {
            _settingsError = result.Error ?? "Could not clear binding.";
            _settingsMessage = string.Empty;
            return;
        }

        _hotkeyProfile = result.Profile;
        RebuildHotkeyResolver();
        SaveHotkeyProfile();
        _settingsError = string.Empty;
        var action = _hotkeyCatalog.GetAction(actionId);
        _settingsMessage = $"Cleared [{action.Name}] slot {slot + 1}.";
        BuildSettingsButtons();
    }

    private void ResetHotkeyProfile()
    {
        if (_hotkeyCatalog is null || _classicHotkeyProfile is null)
        {
            return;
        }

        var result = HotkeyProfileEditor.ResetFrom(_classicHotkeyProfile, "custom", "Custom");
        if (!result.Success)
        {
            _settingsError = result.Error ?? "Could not reset hotkeys.";
            return;
        }

        _hotkeyProfile = result.Profile;
        RebuildHotkeyResolver();
        SaveHotkeyProfile();
        _settingsError = string.Empty;
        _settingsMessage = "Reset to the Classic hotkey profile.";
        CancelHotkeyCapture();
        BuildSettingsButtons();
    }

    private bool TryApplyCapturedHotkey(string rawBinding)
    {
        if (_hotkeyProfile is null || _hotkeyCatalog is null || _capturingHotkeyActionId is null)
        {
            return false;
        }

        var actionId = _capturingHotkeyActionId;
        var slot = _capturingHotkeySlot;
        var result = HotkeyProfileEditor.TrySetBinding(_hotkeyProfile, _hotkeyCatalog, actionId, slot, rawBinding);
        if (!result.Success)
        {
            _settingsError = result.Error ?? $"Could not bind '{rawBinding}'.";
            _settingsMessage = string.Empty;
            CancelHotkeyCapture();
            return false;
        }

        _hotkeyProfile = result.Profile;
        RebuildHotkeyResolver();
        SaveHotkeyProfile();
        _settingsError = string.Empty;
        var action = _hotkeyCatalog.GetAction(actionId);
        _settingsMessage = $"Bound [{action.Name}] slot {slot + 1} to {rawBinding}.";
        CancelHotkeyCapture();
        BuildSettingsButtons();
        return true;
    }

    private void MoveHotkeySelection(int delta)
    {
        if (_hotkeyCatalog is null || _hotkeyCatalog.Actions.Count == 0)
        {
            return;
        }

        _selectedHotkeyIndex = Math.Clamp(
            _selectedHotkeyIndex + delta,
            0,
            _hotkeyCatalog.Actions.Count - 1);
        _hotkeyPage = _selectedHotkeyIndex / HotkeyPageSize;
        _settingsError = string.Empty;
        _settingsMessage = string.Empty;
        _capturingHotkeyActionId = null;
        _capturingHotkeySlot = -1;
        BuildSettingsButtons();
    }

    private void ChangeHotkeyPage(int delta)
    {
        if (_hotkeyCatalog is null || _hotkeyCatalog.Actions.Count == 0)
        {
            return;
        }

        var pageCount = Math.Max(1, (_hotkeyCatalog.Actions.Count + HotkeyPageSize - 1) / HotkeyPageSize);
        _hotkeyPage = Math.Clamp(_hotkeyPage + delta, 0, pageCount - 1);
        _selectedHotkeyIndex = Math.Clamp(
            _hotkeyPage * HotkeyPageSize,
            0,
            _hotkeyCatalog.Actions.Count - 1);
        _settingsError = string.Empty;
        _settingsMessage = string.Empty;
        _capturingHotkeyActionId = null;
        _capturingHotkeySlot = -1;
        BuildSettingsButtons();
    }

    private void HandleHotkeyCaptureInput(InputEvent @event)
    {
        if (_capturingHotkeyActionId is null)
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                CancelHotkeyCapture("Rebinding cancelled.");
                return;
            }

            if (key.Keycode is Key.Ctrl or Key.Shift or Key.Alt or Key.Meta)
            {
                return;
            }

            if (!TryGetBindingFromKeyEvent(key, out var binding))
            {
                _settingsError = $"Key '{key.Keycode}' cannot be bound.";
                _settingsMessage = string.Empty;
                CancelHotkeyCapture();
                return;
            }

            TryApplyCapturedHotkey(binding.ToString());
            return;
        }

        if (@event is InputEventMouseButton mouse && mouse.Pressed)
        {
            var code = MouseButtonToCanonical(mouse.ButtonIndex);
            if (code is null)
            {
                _settingsError = $"Mouse button '{mouse.ButtonIndex}' cannot be bound.";
                _settingsMessage = string.Empty;
                CancelHotkeyCapture();
                return;
            }

            var modifiers = ModifiersFromEvent(mouse.CtrlPressed, mouse.ShiftPressed, mouse.AltPressed, mouse.MetaPressed);
            var binding = new KeyBinding(code, modifiers);
            TryApplyCapturedHotkey(binding.ToString());
        }
    }

    private static KeyModifiers ModifiersFromEvent(bool ctrl, bool shift, bool alt, bool meta)
    {
        var modifiers = KeyModifiers.None;
        if (ctrl)
        {
            modifiers |= KeyModifiers.Ctrl;
        }

        if (shift)
        {
            modifiers |= KeyModifiers.Shift;
        }

        if (alt)
        {
            modifiers |= KeyModifiers.Alt;
        }

        if (meta)
        {
            modifiers |= KeyModifiers.Meta;
        }

        return modifiers;
    }

    private static bool TryGetBindingFromKeyEvent(InputEventKey key, out KeyBinding binding)
    {
        binding = default;
        var code = KeyCodeToCanonical(key.Keycode);
        if (code is null)
        {
            return false;
        }

        try
        {
            binding = new KeyBinding(
                code,
                ModifiersFromEvent(key.CtrlPressed, key.ShiftPressed, key.AltPressed, key.MetaPressed));
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string? MouseButtonToCanonical(MouseButton button) => button switch
    {
        MouseButton.Left => "Mouse1",
        MouseButton.Right => "Mouse2",
        MouseButton.Middle => "Mouse3",
        MouseButton.WheelUp => "WheelUp",
        MouseButton.WheelDown => "WheelDown",
        _ => null
    };

    private static string? KeyCodeToCanonical(Key keycode)
    {
        if (keycode >= Key.A && keycode <= Key.Z)
        {
            return ((char)('A' + (keycode - Key.A))).ToString();
        }

        if (keycode >= Key.Key0 && keycode <= Key.Key9)
        {
            return ((char)('0' + (keycode - Key.Key0))).ToString();
        }

        if (keycode >= Key.F1 && keycode <= Key.F24)
        {
            return $"F{keycode - Key.F1 + 1}";
        }

        if (keycode >= Key.Kp0 && keycode <= Key.Kp9)
        {
            return $"Numpad{keycode - Key.Kp0}";
        }

        return keycode switch
        {
            Key.Left => "ArrowLeft",
            Key.Right => "ArrowRight",
            Key.Up => "ArrowUp",
            Key.Down => "ArrowDown",
            Key.Pageup => "PageUp",
            Key.Pagedown => "PageDown",
            Key.Bracketleft => "BracketLeft",
            Key.Bracketright => "BracketRight",
            Key.Quoteleft => "Backquote",
            Key.Apostrophe => "Quote",
            Key.Comma => "Comma",
            Key.Period => "Period",
            Key.Slash => "Slash",
            Key.Semicolon => "Semicolon",
            Key.Equal => "Equal",
            Key.Minus => "Minus",
            Key.Backslash => "Backslash",
            Key.Space => "Space",
            Key.Tab => "Tab",
            Key.Enter => "Enter",
            Key.Escape => "Escape",
            Key.Backspace => "Backspace",
            Key.Delete => "Delete",
            Key.Insert => "Insert",
            Key.Home => "Home",
            Key.End => "End",
            Key.KpEnter => "NumpadEnter",
            Key.KpAdd => "NumpadAdd",
            Key.KpSubtract => "NumpadSubtract",
            Key.KpMultiply => "NumpadMultiply",
            Key.KpDivide => "NumpadDivide",
            Key.KpPeriod => "NumpadDecimal",
            _ => null
        };
    }

    private bool TryHandleResolvedHotkey(InputEventKey key)
    {
        if (_hotkeyResolver is null || _match is null || _replayPlayer is not null)
        {
            return false;
        }

        if (!TryGetBindingFromKeyEvent(key, out var binding) ||
            !_hotkeyResolver.TryGetAction(binding, out var actionId))
        {
            return false;
        }

        return TryExecuteHotkeyAction(actionId);
    }

    private bool TryExecuteHotkeyAction(string actionId)
    {
        if (_match is null || _replayPlayer is not null)
        {
            return false;
        }

        if (TryParseControlGroupAction(actionId, out var groupIndex, out var ctrl, out var shift, out var alt))
        {
            HandleControlGroupInput(groupIndex, ctrl, shift, alt);
            return true;
        }

        if (actionId.StartsWith("camera.save_", StringComparison.Ordinal) &&
            int.TryParse(actionId["camera.save_".Length..], out var saveIndex) &&
            saveIndex is >= 1 and <= 8)
        {
            SaveCameraBookmark(saveIndex - 1);
            return true;
        }

        if (actionId.StartsWith("camera.goto_", StringComparison.Ordinal) &&
            int.TryParse(actionId["camera.goto_".Length..], out var gotoIndex) &&
            gotoIndex is >= 1 and <= 8)
        {
            GotoCameraBookmark(gotoIndex - 1);
            return true;
        }

        switch (actionId)
        {
            case "order.attack_move":
                BeginAttackMoveMode();
                return true;
            case "order.hold_position":
                IssueHoldPosition();
                return true;
            case "order.patrol":
                BeginPatrolMode();
                return true;
            case "order.stop":
                IssueStopOrder();
                return true;
            case "selection.army":
                SelectAllArmy();
                return true;
            case "selection.idle_worker":
                SelectNextIdleWorker();
                return true;
            case "ui.menu":
                if (_gameMenuOpen)
                {
                    CloseGameMenu(resume: false);
                }
                else
                {
                    OpenGameMenu();
                }

                return true;
            default:
                return false;
        }
    }

    private void ResetCameraBookmarks()
    {
        Array.Clear(_cameraBookmarks, 0, _cameraBookmarks.Length);
    }

    private void SaveCameraBookmark(int index)
    {
        if (_match is null || index < 0 || index >= _cameraBookmarks.Length)
        {
            return;
        }

        _cameraBookmarks[index] = new CameraBookmark(_cameraCenter, _cellSize);
        _audio?.PlaySfx("camera");
        ShowStatus($"Camera location {index + 1} saved.", 1.5);
    }

    private void GotoCameraBookmark(int index)
    {
        if (_match is null || index < 0 || index >= _cameraBookmarks.Length)
        {
            return;
        }

        if (_cameraBookmarks[index] is not { } bookmark)
        {
            ShowErrorStatus($"Camera location {index + 1} is not saved.", 1.5);
            return;
        }

        _cellSize = Math.Clamp(bookmark.CellSize, MinCellSize, MaxCellSize);
        _cameraCenter = bookmark.Center;
        ClampCamera();
        _world?.RefreshCamera(_cellSize, _cameraCenter);
        _audio?.PlaySfx("camera");
        ShowStatus($"Jumped to camera location {index + 1}.", 1.5);
    }

    private static bool TryParseControlGroupAction(
        string actionId,
        out int groupIndex,
        out bool ctrl,
        out bool shift,
        out bool alt)
    {
        groupIndex = -1;
        ctrl = false;
        shift = false;
        alt = false;
        if (!actionId.StartsWith("group.", StringComparison.Ordinal))
        {
            return false;
        }

        var rest = actionId["group.".Length..];
        var separator = rest.LastIndexOf('_');
        if (separator <= 0 ||
            !int.TryParse(rest[(separator + 1)..], out var groupNumber) ||
            groupNumber < 1 ||
            groupNumber > ControlGroupController.DefaultGroupCount)
        {
            return false;
        }

        groupIndex = groupNumber == 10 ? 9 : groupNumber - 1;
        switch (rest[..separator])
        {
            case "recall":
                return true;
            case "create":
                ctrl = true;
                return true;
            case "add":
                shift = true;
                return true;
            case "steal":
                alt = true;
                return true;
            case "remove":
                ctrl = true;
                shift = true;
                return true;
            default:
                return false;
        }
    }

    private void BeginAttackMoveMode()
    {
        if (_selectedUnitIds.Count == 0)
        {
            return;
        }

        ClearPendingTargetingModes();
        _attackMovePending = true;
        ShowStatus("Attack-move: left-click a target or location. (Esc cancels)");
    }

    private void IssueHoldPosition()
    {
        var units = SelectedUnitsAlive();
        if (units.Length == 0)
        {
            return;
        }

        SubmitLocalCommand(new HoldUnitsCommand(_localPlayerId, units));
        ClearPendingTargetingModes();
        ShowStatus("Hold position.", 1.5);
    }

    private void BeginPatrolMode()
    {
        if (_selectedUnitIds.Count == 0)
        {
            return;
        }

        ClearPendingTargetingModes();
        _patrolPending = true;
        ShowStatus("Patrol: left-click a target point. (Esc cancels)");
    }

    private void IssueStopOrder()
    {
        var units = SelectedUnitsAlive();
        if (units.Length == 0)
        {
            return;
        }

        SubmitLocalCommand(new StopUnitsCommand(_localPlayerId, units));
        ClearPendingTargetingModes();
        ShowStatus("Stop order.", 1.5);
    }

    private void SelectAllArmy()
    {
        if (_match is null)
        {
            return;
        }

        var army = _match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId && !unit.IsEcho && !unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .Select(unit => unit.Id)
            .ToArray();
        if (army.Length == 0)
        {
            ShowStatus("No army units available.", 1.5);
            return;
        }

        _selectedUnitIds.Clear();
        foreach (var id in army)
        {
            _selectedUnitIds.Add(id);
        }

        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        ClearPendingTargetingModes();
        ShowStatus($"Selected all army ({army.Length} units).", 1.5);
    }

    private void SelectNextIdleWorker()
    {
        if (_match is null)
        {
            return;
        }

        var idleWorkers = _match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId && unit.Definition.IsWorker && unit.IsIdle)
            .OrderBy(unit => unit.Id)
            .ToArray();
        if (idleWorkers.Length == 0)
        {
            ShowStatus("No idle workers.", 1.5);
            return;
        }

        var currentIndex = Array.FindIndex(idleWorkers, unit => _selectedUnitIds.Contains(unit.Id));
        var next = idleWorkers[(currentIndex + 1 + idleWorkers.Length) % idleWorkers.Length];
        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(next.Id);
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        ClearPendingTargetingModes();
        ShowStatus($"Selected idle {next.Definition.Name}.", 1.5);
    }

    private void BuildSettingsButtons()
    {
        _buttons.Clear();
        if (_settingsView is null || _hotkeyCatalog is null || _hotkeyProfile is null)
        {
            return;
        }

        var actions = _hotkeyCatalog.Actions;
        var pageCount = Math.Max(1, (actions.Count + HotkeyPageSize - 1) / HotkeyPageSize);
        _hotkeyPage = Math.Clamp(_hotkeyPage, 0, pageCount - 1);
        _selectedHotkeyIndex = actions.Count == 0 ? 0 : Math.Clamp(_selectedHotkeyIndex, 0, actions.Count - 1);
        _settingsView.Refresh(BuildSettingsViewState(actions, pageCount));
    }

    private SettingsViewState BuildSettingsViewState(
        IReadOnlyList<HotkeyAction> actions,
        int pageCount)
    {
        var issues = HotkeySettingsIssues();
        var errorCount = issues.Count(issue => issue.Severity == HotkeyIssueSeverity.Error);
        var rows = new List<HotkeyActionRow>();
        var startIndex = _hotkeyPage * HotkeyPageSize;
        for (var row = 0; row < HotkeyPageSize && startIndex + row < actions.Count; row++)
        {
            var index = startIndex + row;
            var action = actions[index];
            var bindings = _hotkeyProfile!.GetBindingStrings(action.Id);
            var bindingLabel = bindings.Count == 0 ? "(unbound)" : string.Join(" / ", bindings);
            rows.Add(new HotkeyActionRow(index, $"{action.Name}  [{bindingLabel}]", _selectedHotkeyIndex == index));
        }

        string? selectedActionId = null;
        string? selectedName = null;
        string? selectedMeta = null;
        string? selectedDescription = null;
        string? slot1Label = null;
        string? slot2Label = null;
        var capturingSlot1 = false;
        var capturingSlot2 = false;
        var canClear1 = false;
        var canClear2 = false;
        var canBind2 = false;
        var detailIssues = new List<HotkeyIssueLine>();
        if (actions.Count > 0 && _selectedHotkeyIndex >= 0 && _selectedHotkeyIndex < actions.Count)
        {
            var selected = actions[_selectedHotkeyIndex];
            var bindings = _hotkeyProfile!.GetBindingStrings(selected.Id);
            selectedActionId = selected.Id;
            selectedName = selected.Name;
            selectedMeta = $"{selected.Category}  —  conflict group: {selected.ConflictGroup}  —  {selected.Id}";
            selectedDescription = string.IsNullOrWhiteSpace(selected.Description) ? "No description." : selected.Description;
            slot1Label = bindings.Count > 0 ? bindings[0] : "(unbound)";
            slot2Label = bindings.Count > 1 ? bindings[1] : "(empty)";
            capturingSlot1 = _capturingHotkeyActionId == selected.Id && _capturingHotkeySlot == 0;
            capturingSlot2 = _capturingHotkeyActionId == selected.Id && _capturingHotkeySlot == 1;
            canClear1 = bindings.Count > 0;
            canClear2 = bindings.Count > 1;
            canBind2 = bindings.Count > 0;
            foreach (var issue in issues.Where(issue => issue.ActionId == selected.Id || issue.ActionId is null).Take(5))
            {
                var color = issue.Severity == HotkeyIssueSeverity.Error ? new Color("ff8d7e") : new Color("f0d58a");
                detailIssues.Add(new HotkeyIssueLine($"[{issue.Severity}] {issue.Code}: {issue.Message}", color));
            }
        }

        return new SettingsViewState(
            _hotkeyProfile!.Name,
            actions.Count,
            errorCount,
            issues.Count - errorCount,
            rows,
            _hotkeyPage,
            pageCount,
            _hotkeyPage > 0,
            _hotkeyPage < pageCount - 1,
            selectedActionId,
            selectedName,
            selectedMeta,
            selectedDescription,
            slot1Label,
            slot2Label,
            capturingSlot1,
            capturingSlot2,
            canClear1,
            canClear2,
            canBind2,
            detailIssues,
            string.IsNullOrWhiteSpace(_settingsError) ? null : _settingsError,
            string.IsNullOrWhiteSpace(_settingsMessage) ? null : _settingsMessage,
            _capturingHotkeyActionId is not null);
    }

    private void DrawSettingsScreen()
    {
        if (_hotkeyCatalog is null || _hotkeyProfile is null)
        {
            return;
        }

        DrawRect(new Rect2(0, 0, 1280, 720), new Color("0a1017"));
        DrawRect(new Rect2(0, 0, 1280, 6), FriendlyAccent);
        DrawString(ThemeDB.FallbackFont, new Vector2(60, 86), "HOTKEY SETTINGS", HorizontalAlignment.Left, -1, 42, TextColor);
        var issues = HotkeySettingsIssues();
        var errorCount = issues.Count(issue => issue.Severity == HotkeyIssueSeverity.Error);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(62, 116),
            $"Profile: {_hotkeyProfile.Name} - {_hotkeyCatalog.Count} actions - saved to user://hotkey_profile.json - " +
            $"{errorCount} error(s), {issues.Count - errorCount} warning(s)",
            HorizontalAlignment.Left,
            -1,
            14,
            MutedText);

        DrawButtons();

        var pageCount = Math.Max(1, (_hotkeyCatalog.Actions.Count + HotkeyPageSize - 1) / HotkeyPageSize);
        if (pageCount > 1)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(166, 586),
                $"Page {_hotkeyPage + 1}/{pageCount}",
                HorizontalAlignment.Left,
                -1,
                13,
                MutedText);
        }

        var panel = new Rect2(620, 138, 600, 540);
        DrawRect(panel, PanelColor);
        DrawRect(panel, PanelBorder, false, 1.5f);

        if (_hotkeyCatalog.Actions.Count > 0 &&
            _selectedHotkeyIndex >= 0 &&
            _selectedHotkeyIndex < _hotkeyCatalog.Actions.Count)
        {
            var action = _hotkeyCatalog.Actions[_selectedHotkeyIndex];
            DrawString(ThemeDB.FallbackFont, new Vector2(644, 178), action.Name, HorizontalAlignment.Left, 552, 20, FriendlyAccent);
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(644, 200),
                $"{action.Category}  -  conflict group: {action.ConflictGroup}  -  {action.Id}",
                HorizontalAlignment.Left,
                552,
                12,
                MutedText);
            DrawWrappedText(
                string.IsNullOrWhiteSpace(action.Description) ? "No description." : action.Description,
                new Vector2(644, 222),
                552f,
                13,
                TextColor,
                17f,
                3);
            DrawString(ThemeDB.FallbackFont, new Vector2(644, 288), "Bindings (two slots; click a slot, then press a key or mouse button)", HorizontalAlignment.Left, 552, 12, MutedText);

            var issuesForAction = issues
                .Where(issue => issue.ActionId == action.Id || issue.ActionId is null)
                .Take(5)
                .ToArray();
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(644, 424),
                "Validation",
                HorizontalAlignment.Left,
                -1,
                13,
                FriendlyAccent);
            if (issuesForAction.Length == 0)
            {
                DrawString(ThemeDB.FallbackFont, new Vector2(644, 444), "No issues for this action.", HorizontalAlignment.Left, 552, 12, new Color("9ee493"));
            }
            else
            {
                var issueY = 444f;
                foreach (var issue in issuesForAction)
                {
                    var color = issue.Severity == HotkeyIssueSeverity.Error ? new Color("ff8d7e") : new Color("f0d58a");
                    var text = $"[{issue.Severity}] {issue.Code}: {issue.Message}";
                    DrawString(ThemeDB.FallbackFont, new Vector2(644, issueY), text, HorizontalAlignment.Left, 556, 11, color);
                    issueY += 17f;
                }
            }

            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(644, 638),
                $"Bindings apply immediately in battle (control groups, camera bookmarks, attack-move, hold, patrol, stop, select army/idle worker).",
                HorizontalAlignment.Left,
                552,
                11,
                MutedText);
        }

        if (_settingsError.Length > 0)
        {
            DrawString(ThemeDB.FallbackFont, new Vector2(60, 596), _settingsError, HorizontalAlignment.Left, 540, 12, new Color("ff8d7e"));
        }
        else if (_settingsMessage.Length > 0)
        {
            DrawString(ThemeDB.FallbackFont, new Vector2(60, 596), _settingsMessage, HorizontalAlignment.Left, 540, 12, _capturingHotkeyActionId is not null ? FriendlyAccent : new Color("9ee493"));
        }
        else if (_capturingHotkeyActionId is not null)
        {
            DrawString(ThemeDB.FallbackFont, new Vector2(60, 596), "Press a key or mouse button... (Esc cancels)", HorizontalAlignment.Left, 540, 12, FriendlyAccent);
        }

        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(60, 690),
            "LMB select / bind  Up/Down select action  PgUp/PgDn page  Enter bind slot 1  Esc back",
            HorizontalAlignment.Left,
            -1,
            12,
            MutedText);
    }

    private void RunSettingsSelfTest()
    {
        if (_hotkeyCatalog is null || _classicHotkeyProfile is null)
        {
            GD.Print("Vibecraft settings selftest: FAILED (hotkey catalog not loaded)");
            return;
        }

        var classic = _classicHotkeyProfile;
        var rebind = HotkeyProfileEditor.TrySetBinding(classic, _hotkeyCatalog, "order.attack_move", 0, "Q");
        var resolver = HotkeyResolver.Compile(rebind.Profile, _hotkeyCatalog);
        var rebindOk = rebind.Success &&
                       resolver.TryGetAction("Q", out var reboundAction) &&
                       reboundAction == "order.attack_move" &&
                       !resolver.TryGetAction("A", out _);
        var conflict = HotkeyProfileEditor.TrySetBinding(rebind.Profile, _hotkeyCatalog, "order.patrol", 0, "Q");
        var conflictOk = !conflict.Success && (conflict.Error?.Contains("order.attack_move", StringComparison.Ordinal) ?? false);
        var reserved = HotkeyProfileEditor.TrySetBinding(rebind.Profile, _hotkeyCatalog, "order.patrol", 0, "Alt+F4");
        var reservedOk = !reserved.Success && (reserved.Error?.Contains("reserved", StringComparison.OrdinalIgnoreCase) ?? false);

        var second = HotkeyProfileEditor.TrySetBinding(rebind.Profile, _hotkeyCatalog, "order.hold_position", 1, "J");
        var secondResolver = HotkeyResolver.Compile(second.Profile, _hotkeyCatalog);
        var secondOk = second.Success &&
                       secondResolver.TryGetAction("J", out var secondAction) &&
                       secondAction == "order.hold_position";
        var savePath = Path.Combine(Path.GetTempPath(), $"vibecraft_hotkey_selftest_{Guid.NewGuid():N}.json");
        var saveLoadOk = false;
        try
        {
            second.Profile.SaveToFile(savePath);
            var loaded = HotkeyProfile.LoadFromFile(savePath);
            var loadedResolver = HotkeyResolver.Compile(loaded, _hotkeyCatalog);
            saveLoadOk = loaded.ToJson() == second.Profile.ToJson() &&
                         loadedResolver.TryGetAction("Q", out var loadedAction) &&
                         loadedAction == "order.attack_move";
        }
        catch
        {
            saveLoadOk = false;
        }
        finally
        {
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }
        }

        var reset = HotkeyProfileEditor.ResetFrom(classic, "custom", "Custom");
        var resetOk = reset.Success &&
                      reset.Profile.GetBindingStrings("order.attack_move").SequenceEqual(new[] { "A" });
        var keyMapOk = KeyCodeToCanonical(Key.A) == "A" &&
                       KeyCodeToCanonical(Key.Key1) == "1" &&
                       KeyCodeToCanonical(Key.Left) == "ArrowLeft" &&
                       MouseButtonToCanonical(MouseButton.Left) == "Mouse1";

        var originalAccessibilitySettings = _accessibilitySettings;
        var originalShowCommandLog = _showCommandLog;
        var accessibilityPath = Path.Combine(Path.GetTempPath(), $"vibecraft_access_selftest_{Guid.NewGuid():N}.json");
        var accessibilityRoundTrip = false;
        try
        {
            var candidate = new AccessibilitySettings
            {
                UiScale = 1.25f,
                HighContrast = true,
                ShowCommandLog = false
            };
            candidate.SaveToFile(accessibilityPath);
            accessibilityRoundTrip = AccessibilitySettings.LoadFromFile(accessibilityPath) == candidate;
        }
        catch
        {
            accessibilityRoundTrip = false;
        }
        finally
        {
            if (File.Exists(accessibilityPath))
            {
                File.Delete(accessibilityPath);
            }
        }

        _accessibilitySettings = new AccessibilitySettings
        {
            UiScale = 1.25f,
            HighContrast = true,
            ShowCommandLog = false
        };
        ApplyAccessibilitySettings(resizeWindow: false, save: false);
        var accessibilityOk = accessibilityRoundTrip &&
                              MathF.Abs(_uiScale - 1.25f) < 0.001f &&
                              _highContrast &&
                              !_showCommandLog &&
                              ScaledWindowSize() == new Vector2I(1600, 900) &&
                              PanelColor == Colors.Black &&
                              PanelBorder == Colors.White &&
                              TextColor == Colors.White &&
                              FriendlyAccent == new Color("ffff66");
        _accessibilitySettings = originalAccessibilitySettings with { ShowCommandLog = originalShowCommandLog };
        ApplyAccessibilitySettings(resizeWindow: false, save: false);

        var ok = rebindOk && conflictOk && reservedOk && secondOk && saveLoadOk && resetOk && keyMapOk && accessibilityOk;
        GD.Print(
            $"Vibecraft settings selftest: {(ok ? "ok" : "FAILED")} " +
            $"rebind={rebindOk} conflict={conflictOk} reserved={reservedOk} second-slot={secondOk} " +
            $"save-load={saveLoadOk} reset={resetOk} keymap={keyMapOk} accessibility={accessibilityOk}");
    }

    private void HandleKey(InputEventKey key)
    {
        if (IsOnlineMatch && HandleOnlineKey(key))
        {
            return;
        }

        if (_isEditorPlaytest && key.Keycode == Key.Escape)
        {
            ReturnToEditorFromPlaytest();
            return;
        }

        var keycode = key.Keycode;
        switch (keycode)
        {
            case Key.Space:
                _paused = !_paused;
                ShowStatus(_paused ? "Paused." : "Resumed.", 1.5);
                break;
            case Key.F3:
                if (_isEditorPlaytest)
                {
                    _editorPlaytestDebuggerVisible = !_editorPlaytestDebuggerVisible;
                    _editorPlaytestDebuggerView?.SetDebuggerVisible(_editorPlaytestDebuggerVisible);
                    UpdateEditorPlaytestDebuggerOverlay();
                    ShowStatus(_editorPlaytestDebuggerVisible
                        ? "Live Story Debugger ON."
                        : "Live Story Debugger OFF.", 1.5);
                }
                else
                {
                    _showPerformanceOverlay = !_showPerformanceOverlay;
                    ShowStatus(_showPerformanceOverlay ? "Performance overlay on." : "Performance overlay off.", 1.5);
                }

                break;
            case Key.F5:
                QuickSave();
                break;
            case Key.F9:
                QuickLoad();
                break;
            case Key.Bracketleft:
                if (_isEditorPlaytest)
                {
                    CycleEditorPlaytestSpeed(-1);
                }
                else
                {
                    _speedMultiplier = _speedMultiplier switch { 4 => 2, 2 => 1, _ => 1 };
                    ShowStatus($"Game speed x{_speedMultiplier}.", 1.5);
                }
                break;
            case Key.Bracketright:
                if (_isEditorPlaytest)
                {
                    CycleEditorPlaytestSpeed(1);
                }
                else
                {
                    _speedMultiplier = _speedMultiplier switch { 1 => 2, 2 => 4, _ => 4 };
                    ShowStatus($"Game speed x{_speedMultiplier}.", 1.5);
                }
                break;
            case Key.R:
                if (_currentSetup is not null)
                {
                    var retryMission = _activeCampaignMission;
                    StartSkirmish(
                        _currentSetup,
                        retryMission,
                        _currentBotDifficulty,
                        campaignDifficulty: _match?.Difficulty ?? CampaignDifficulty.Standard,
                        campaignDoctrines: retryMission is null ? null : BuildCampaignDoctrineModifierSet(retryMission),
                        campaignLedgerFlags: CurrentCampaignLedgerFlags(),
                        campaignTrials: retryMission is null ? null : BuildCuratorsTrialSet());
                    ShowStatus("New match started.", 2.0);
                }
                break;
            case Key.L:
                var selectedForLoad = SelectedUnitsAlive()
                    .Select(id => _match!.Units.FirstOrDefault(unit => unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId))
                    .Where(unit => unit is not null)
                    .Select(unit => unit!)
                    .ToArray();
                var selectedTransport = selectedForLoad
                    .Where(unit => unit.Definition.TransportCapacity > 0)
                    .OrderBy(unit => unit.Id)
                    .FirstOrDefault();
                var selectedPassengers = selectedForLoad
                    .Where(unit => unit.Id != selectedTransport?.Id && unit.Definition.TransportCapacity == 0)
                    .Select(unit => unit.Id)
                    .ToArray();
                if (selectedTransport is not null && selectedPassengers.Length > 0)
                {
                    SubmitLocalCommand(new LoadTransportCommand(_localPlayerId, selectedTransport.Id, selectedPassengers));
                    ShowStatus("Load transport.", 1.5);
                }
                else
                {
                    ShowStatus("Select a transport and at least one passenger.", 1.8);
                }
                break;
            case Key.U:
                var loadedTransports = SelectedUnitsAlive()
                    .Select(id => _match!.Units.FirstOrDefault(unit =>
                        unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId && unit.Cargo.Count > 0))
                    .Where(unit => unit is not null)
                    .Select(unit => unit!)
                    .ToArray();
                if (loadedTransports.Length > 0)
                {
                    foreach (var transport in loadedTransports)
                    {
                        SubmitLocalCommand(new UnloadTransportCommand(_localPlayerId, transport.Id));
                    }

                    ShowStatus("Unload transport.", 1.5);
                }
                else
                {
                    ShowStatus("Select a loaded transport.", 1.5);
                }
                break;
            case Key.Tab:
                if (CycleSelectedSubgroupIfMultiple())
                {
                    break;
                }

                _autoPlayPlayer0 = !_autoPlayPlayer0;
                _pendingBuildTypeId = null;
                _attackMovePending = false;
                var raceName = _library is null ? _humanRaceId : _library.Catalog.GetRace(_humanRaceId).Name;
                ShowStatus(
                    _autoPlayPlayer0
                        ? _aiOnlyMatch
                            ? "AI vs AI: all commanders are bots."
                            : "Auto-play ON: AI controls all slots."
                        : $"Auto-play OFF: you control {raceName}.",
                    2.5);
                break;
            case Key.F7:
                ToggleStoryLog();
                break;
            case Key.F8:
                ToggleCommandLog();
                break;
            case Key.F10:
                _showHelpDrawer = !_showHelpDrawer;
                ShowStatus(_showHelpDrawer ? "Quick reference shown." : "Quick reference hidden.", 1.2);
                break;
            case Key.Delete:
            case Key.Backspace:
                if (_match is not null &&
                    _selectedBuildingId is int cancelBuildingId &&
                    _match.Buildings.FirstOrDefault(building =>
                        building.Id == cancelBuildingId && building.IsAlive &&
                        building.OwnerId == _localPlayerId && !building.IsComplete) is { } incompleteBuilding)
                {
                    SubmitLocalCommand(new CancelBuildCommand(_localPlayerId, incompleteBuilding.Id));
                    _audio?.PlaySfx("confirm");
                    ShowStatus($"Cancelled construction of {incompleteBuilding.Definition.Name}; 75% refunded.", 2.0);
                }

                break;
            case Key.M:
                OpenGameMenu();
                break;
            case Key.Escape:
                if (ExitWitnessMode())
                {
                    break;
                }

                if (_pendingBuildTypeId is not null || _attackMovePending || _patrolPending || _pendingSurvey ||
                    _pendingDecampBuildingId is not null || _pendingAbilityId is not null ||
                    _pendingWarpUnitTypeId is not null || _pendingIntegrateCasterId is not null)
                {
                    _pendingBuildTypeId = null;
                    _attackMovePending = false;
                    _patrolPending = false;
                    _pendingSurvey = false;                    _pendingWarpUnitTypeId = null;                    _pendingIntegrateCasterId = null;
                    _pendingDecampBuildingId = null;
                    _pendingAbilityCasterId = null;
                    _pendingAbilityId = null;
                    ShowStatus("Cancelled.", 1.5);
                }
                else
                {
                    OpenGameMenu();
                }
                break;
        }
    }

    private int TotalMenuSlots => _menuMode switch
    {
        SkirmishMode.OneVsOne => 2,
        SkirmishMode.AiVsAi => Math.Clamp(_menuAiVsAiCount, SkirmishPresets.MinAiVsAiCount, SkirmishPresets.MaxAiVsAiCount),
        SkirmishMode.OneVsTwo => 3,
        SkirmishMode.OneVsMany => 1 + Math.Clamp(_menuTeamAiCount, 1, 8),
        SkirmishMode.Experiment => 1,
        _ => 1 + Math.Clamp(_menuFfaAiCount, 2, 8)
    };

    private bool MenuUsesAiCount => _menuMode is SkirmishMode.FreeForAll or SkirmishMode.OneVsMany or SkirmishMode.AiVsAi;

    private int MenuAiCount
    {
        get => _menuMode switch
        {
            SkirmishMode.FreeForAll => _menuFfaAiCount,
            SkirmishMode.AiVsAi => _menuAiVsAiCount,
            _ => _menuTeamAiCount
        };
        set
        {
            if (_menuMode == SkirmishMode.FreeForAll)
            {
                _menuFfaAiCount = Math.Clamp(value, 2, 8);
            }
            else if (_menuMode == SkirmishMode.AiVsAi)
            {
                _menuAiVsAiCount = Math.Clamp(
                    value,
                    SkirmishPresets.MinAiVsAiCount,
                    SkirmishPresets.MaxAiVsAiCount);
            }
            else if (_menuMode == SkirmishMode.OneVsMany)
            {
                _menuTeamAiCount = Math.Clamp(value, 1, 8);
            }
        }
    }

    private int MenuAiCountMin => _menuMode is SkirmishMode.FreeForAll or SkirmishMode.AiVsAi ? 2 : 1;

    private int MenuAiCountMax => _menuMode == SkirmishMode.AiVsAi
        ? SkirmishPresets.MaxAiVsAiCount
        : SkirmishPresets.MaxAlliedAiCount;

    private static BotDifficulty ParseMenuDifficulty(string? difficulty)
    {
        return difficulty?.Trim().ToLowerInvariant() switch
        {
            "easy" => BotDifficulty.Easy,
            "hard" => BotDifficulty.Hard,
            _ => BotDifficulty.Normal
        };
    }

    private void SetMenuAiDifficulty(int aiIndex, BotDifficulty difficulty)
    {
        if (aiIndex >= 0 && aiIndex < _menuAiDifficulties.Length)
        {
            _menuAiDifficulties[aiIndex] = difficulty;
        }
    }

    private void EnsureMenuScenario()
    {
        if (_library is null)
        {
            return;
        }

        var total = TotalMenuSlots;
        var compatible = _library.Scenarios
            .Where(scenario => scenario.MaxPlayers >= total)
            .OrderBy(scenario => scenario.Id, StringComparer.Ordinal)
            .ToArray();
        if (compatible.Length == 0)
        {
            _menuError = $"No map supports {total} slots.";
            return;
        }

        if (compatible.Any(scenario => scenario.Id == _menuScenarioId))
        {
            _menuError = string.Empty;
            return;
        }

        var preferred = total <= 2
            ? compatible.FirstOrDefault(scenario => scenario.Id == "hearthline_crossing")
            : compatible.FirstOrDefault(scenario => scenario.Id == "ninefold_basin");
        _menuScenarioId = (preferred ?? compatible[0]).Id;
        _menuError = string.Empty;
    }

    private SkirmishParticipant[] BuildMenuParticipants(MatchScenario scenario, out string error)
    {
        if (_menuMode == SkirmishMode.AiVsAi)
        {
            var firstAiRaceIndex = _menuHumanRaceIndex;
            var nextAiRaceIndex = _menuFirstAiRaceIndex;
            try
            {
                error = string.Empty;
                return SkirmishPresets.AiVsAi(
                    scenario,
                    _menuAiVsAiCount,
                    index => index == 0
                        ? RaceOrder[firstAiRaceIndex % RaceOrder.Length]
                        : RaceOrder[(nextAiRaceIndex + index - 1 + RaceOrder.Length * 4) % RaceOrder.Length],
                    index => _menuAiDifficulties[Math.Clamp(index, 0, _menuAiDifficulties.Length - 1)],
                    Random.Shared);
            }
            catch (ArgumentException exception)
            {
                error = exception.Message;
                return Array.Empty<SkirmishParticipant>();
            }
        }

        if (_menuMode == SkirmishMode.OneVsMany)
        {
            var humanRace = RaceOrder[_menuHumanRaceIndex % RaceOrder.Length];
            var firstAiRaceIndex = _menuFirstAiRaceIndex;
            try
            {
                error = string.Empty;
                return SkirmishPresets.OneVsMany(
                    scenario,
                    _menuTeamAiCount,
                    humanRace,
                    RaceOrder[firstAiRaceIndex % RaceOrder.Length],
                    slot => RaceOrder[(firstAiRaceIndex + slot - 1 + RaceOrder.Length * 4) % RaceOrder.Length],
                    random: Random.Shared);
            }
            catch (ArgumentException exception)
            {
                error = exception.Message;
                return Array.Empty<SkirmishParticipant>();
            }
        }

        var total = TotalMenuSlots;
        var availableStarts = scenario.Starts.OrderBy(start => start.Slot).Take(total).ToArray();
        if (availableStarts.Length < total)
        {
            error = $"{scenario.Name} only has {availableStarts.Length} start slots; {total} are needed.";
            return Array.Empty<SkirmishParticipant>();
        }

        var startSlots = SkirmishPresets.PickStartSlots(scenario, total, Random.Shared);
        var participants = new List<SkirmishParticipant>(total)
        {
            new(
                0,
                RaceOrder[_menuHumanRaceIndex % RaceOrder.Length],
                startSlots[0],
                0,
                IsHuman: true)
        };
        for (var slot = 1; slot < total; slot++)
        {
            var race = RaceOrder[(_menuFirstAiRaceIndex + slot - 1 + RaceOrder.Length * 4) % RaceOrder.Length];
            var team = _menuMode == SkirmishMode.FreeForAll ? slot : 1;
            participants.Add(new SkirmishParticipant(slot, race, startSlots[slot], team));
        }

        error = string.Empty;
        return participants.ToArray();
    }

    private void StartSelectedSkirmish()
    {
        if (_library is null)
        {
            return;
        }

        EnsureMenuScenario();
        if (_menuError.Length > 0)
        {
            return;
        }

        var scenario = _library.GetScenario(_menuScenarioId);
        var participants = BuildMenuParticipants(scenario, out var error);
        if (error.Length > 0)
        {
            _menuError = error;
            RefreshLobbyView();
            return;
        }

        _menuError = string.Empty;
        StartSkirmish(new MatchSetupConfig(scenario, participants));
    }

    private void ClickButton(Vector2 position)
    {
        foreach (var button in _buttons)
        {
            if (!button.Rect.HasPoint(position))
            {
                continue;
            }

            if (button.Enabled)
            {
                button.OnPressed();
            }
            else
            {
                _menuError = button.DisabledHint ?? "Unavailable.";
            }

            return;
        }
    }

    private void RotateCamera(double delta)
    {
        if (_world is null || _match is null || _cinematicInputLocked || _gameMenuOpen)
        {
            return;
        }

        var rotate = 0f;
        if (Input.IsKeyPressed(Key.Q))
        {
            rotate -= 1f;
        }

        if (Input.IsKeyPressed(Key.E))
        {
            rotate += 1f;
        }

        if (MathF.Abs(rotate) > 0f)
        {
            _world.RotateYaw(rotate * 85f * (float)delta);
        }
    }

    private void PanCamera(double delta)
    {
        if (_match is null || _screen != ScreenMode.Battle || _gameMenuOpen)
        {
            return;
        }

        var direction = Vector2.Zero;
        if (Input.IsKeyPressed(Key.Left))
        {
            direction.X -= 1f;
        }

        if (Input.IsKeyPressed(Key.Right))
        {
            direction.X += 1f;
        }

        if (Input.IsKeyPressed(Key.Up))
        {
            direction.Y -= 1f;
        }

        if (Input.IsKeyPressed(Key.Down))
        {
            direction.Y += 1f;
        }

        if (direction == Vector2.Zero)
        {
            return;
        }

        if (ExitWitnessMode())
        {
            // Edge-pan always snaps back to tactical orthographic navigation.
        }

        if (_cinematicInputLocked)
        {
            return;
        }

        var speedPixels = 640f * (float)delta;
        if (_world is not null &&
            _world.TryScreenToWorld(MapViewCenter, out var centerWorld) &&
            _world.TryScreenToWorld(MapViewCenter + direction * 80f, out var movedWorld))
        {
            var perPixel = new Vec2((movedWorld.X - centerWorld.X) / 80f, (movedWorld.Y - centerWorld.Y) / 80f);
            var pan = perPixel * speedPixels;
            _cameraCenter = new Vec2(_cameraCenter.X + pan.X, _cameraCenter.Y + pan.Y);
        }
        else
        {
            var pan = direction * (float)(16.0 * delta);
            _cameraCenter = new Vec2(_cameraCenter.X + pan.X, _cameraCenter.Y + pan.Y);
        }

        ClampCamera();
    }

    private void ZoomAt(Vector2 screen, float factor)
    {
        if (_match is null)
        {
            return;
        }

        var before = Vec2.Zero;
        var hasBefore = _world is not null && TryScreenToWorld(screen, out before);
        var oldCellSize = _cellSize;
        _cellSize = Math.Clamp(_cellSize * factor, MinCellSize, MaxCellSize);
        if (hasBefore && _world is not null)
        {
            _world.RefreshCamera(_cellSize, _cameraCenter);
            if (TryScreenToWorld(screen, out var after))
            {
                _cameraCenter = new Vec2(
                    _cameraCenter.X + before.X - after.X,
                    _cameraCenter.Y + before.Y - after.Y);
                ClampCamera();
                return;
            }
        }

        var offsetX = screen.X - MapViewCenter.X;
        var offsetY = screen.Y - MapViewCenter.Y;
        var worldX = _cameraCenter.X + offsetX / oldCellSize;
        var worldY = _cameraCenter.Y + offsetY / (oldCellSize * TiltProjection);
        _cameraCenter = new Vec2(
            worldX - offsetX / _cellSize,
            worldY - offsetY / (_cellSize * TiltProjection));
        ClampCamera();
    }

    private void ClampCamera()
    {
        if (_match is null)
        {
            return;
        }

        var grid = _match.Grid;
        var yaw = (_world?.YawDegrees ?? WorldView3D.DefaultYawDegrees) * MathF.PI / 180f;
        var absCos = MathF.Abs(MathF.Cos(yaw));
        var absSin = MathF.Abs(MathF.Sin(yaw));

        // The 3D camera is rotated by yaw and tilted by TiltProjection, so the screen
        // footprint of the map is not the unrotated grid rectangle. Lock the camera
        // centered only when the whole rotated map actually fits in the visible
        // playfield between the HUD bars; otherwise let the camera center reach every
        // point of the map, including its edges and corners, when zoomed in.
        var projectedHalfWidth = 0.5f * _cellSize * (absCos * grid.Width + absSin * grid.Height);
        var projectedHalfHeight =
            0.5f * _cellSize * TiltProjection * (absSin * grid.Width + absCos * grid.Height);
        var visibleHalfWidth = MapViewSize.X * 0.5f;
        var visibleHalfHeight = MathF.Min(
            MapViewCenter.Y - TopBarRect.End.Y,
            BottomConsoleRect.Position.Y - MapViewCenter.Y);
        if (projectedHalfWidth <= visibleHalfWidth &&
            projectedHalfHeight <= visibleHalfHeight)
        {
            _cameraCenter = new Vec2(grid.Width / 2f, grid.Height / 2f);
            return;
        }

        _cameraCenter = new Vec2(
            Math.Clamp(_cameraCenter.X, 0f, grid.Width),
            Math.Clamp(_cameraCenter.Y, 0f, grid.Height));
    }

    private bool TryClickBattleButton(Vector2 position)
    {
        foreach (var button in _buttons)
        {
            if (!button.Rect.HasPoint(position))
            {
                continue;
            }

            if (button.Enabled)
            {
                button.OnPressed();
            }
            else
            {
                _audio?.PlaySfx("error");
                ShowErrorStatus(button.DisabledHint ?? "Unavailable.", 2.0);
            }

            return true;
        }

        return false;
    }

    private void HandleLeftPress(Vector2 position, bool shift, bool ctrl)
    {
        if (_cinematicInputLocked)
        {
            return;
        }

        if (_commandCardPageCount > 1)
        {
            if (_commandCardPrevRect.HasPoint(position))
            {
                _commandCardPage = (_commandCardPage - 1 + _commandCardPageCount) % _commandCardPageCount;
                _audio?.PlaySfx("click");
                BuildHudButtons();
                return;
            }

            if (_commandCardNextRect.HasPoint(position))
            {
                _commandCardPage = (_commandCardPage + 1) % _commandCardPageCount;
                _audio?.PlaySfx("click");
                BuildHudButtons();
                return;
            }
        }

        if (TryClickBattleButton(position))
        {
            return;
        }

        if (MinimapRect().HasPoint(position))
        {
            _draggingMinimap = true;
            CenterCameraOnMinimap(position);
            return;
        }

        if (!IsBattlefieldScreenPoint(position))
        {
            if (!shift)
            {
                _selectedUnitIds.Clear();
                _selectedBuildingId = null;
            }

            return;
        }

        if (_pendingBuildTypeId is not null || _attackMovePending || _patrolPending ||
            _pendingSurvey || _pendingWarpUnitTypeId is not null || _pendingIntegrateCasterId is not null ||
            _pendingDecampBuildingId is not null || _pendingAbilityId is not null)
        {
            HandleLeftClick(position, shift);
            return;
        }

        if (ctrl && HitOwnUnitAtScreen(position) is { } ctrlUnit)
        {
            SelectAllOfType(ctrlUnit, shift);
            return;
        }

        if (ctrl && HitOwnBuildingAtScreen(position) is { } ctrlBuilding)
        {
            SelectAllBuildingsOfTypeOnScreen(ctrlBuilding, shift);
            return;
        }

        if (ctrl)
        {
            _cameraDragging = true;
            _lastDragScreen = position;
            return;
        }

        _dragSelecting = true;
        _dragStartScreen = position;
        _dragCurrentScreen = position;
    }

    private void HandleLeftRelease(Vector2 position, bool shift)
    {
        if (_cinematicInputLocked)
        {
            return;
        }

        if (_draggingMinimap)
        {
            _draggingMinimap = false;
            return;
        }

        if (_cameraDragging)
        {
            _cameraDragging = false;
            return;
        }

        if (!_dragSelecting)
        {
            return;
        }

        _dragCurrentScreen = ClampToMapView(position);
        FinishSelectionDrag(shift);
    }

    private void SelectOwnUnitOnClick(MatchUnit ownUnit, bool shift)
    {
        if (_match is null)
        {
            return;
        }

        var now = Time.GetTicksMsec();
        var doubleClick = _lastOwnUnitClickTypeId == ownUnit.TypeId &&
                          now >= _lastOwnUnitClickMsec &&
                          now - _lastOwnUnitClickMsec <= UnitDoubleClickMs;
        if (doubleClick)
        {
            _lastOwnUnitClickTypeId = null;
            SelectAllOfType(ownUnit, shift);
            return;
        }

        _lastOwnUnitClickTypeId = ownUnit.TypeId;
        _lastOwnUnitClickMsec = now;
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        if (!shift)
        {
            _selectedUnitIds.Clear();
            _selectedUnitIds.Add(ownUnit.Id);
        }
        else if (_selectedUnitIds.Contains(ownUnit.Id))
        {
            _selectedUnitIds.Remove(ownUnit.Id);
        }
        else
        {
            _selectedUnitIds.Add(ownUnit.Id);
        }
    }

    private void SelectAllOfType(MatchUnit unit, bool additive)
    {
        if (_match is null)
        {
            return;
        }

        var matching = _match.Units
            .Where(candidate => candidate.IsAlive && candidate.OwnerId == _localPlayerId && !candidate.IsEcho && candidate.TypeId == unit.TypeId)
            .Select(candidate => candidate.Id)
            .ToArray();
        if (!additive)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = null;
        }

        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        foreach (var id in matching)
        {
            _selectedUnitIds.Add(id);
        }

        ShowStatus($"Selected {matching.Length} {unit.Definition.Name}.", 1.5);
    }

    private bool IsOwnBuildingVisibleOnScreen(MatchBuilding building)
    {
        var top = WorldToScreen(building.Position, BuildingTopHeight(building));
        var ground = WorldToScreen(building.Position, 0.02f);
        return IsOnScreen(top) || IsOnScreen(ground);
    }

    private void SelectAllBuildingsOfTypeOnScreen(MatchBuilding building, bool additive)
    {
        if (_match is null)
        {
            return;
        }

        var matching = _match.Buildings
            .Where(candidate =>
                candidate.IsAlive &&
                candidate.OwnerId == _localPlayerId &&
                candidate.TypeId == building.TypeId &&
                IsOwnBuildingVisibleOnScreen(candidate))
            .OrderBy(candidate => candidate.Id)
            .ToArray();
        if (matching.Length == 0)
        {
            return;
        }

        _selectedUnitIds.Clear();
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        if (!additive)
        {
            _selectedBuildingIds.Clear();
        }

        foreach (var candidate in matching)
        {
            _selectedBuildingIds.Add(candidate.Id);
        }

        _selectedPrimaryBuildingId = building.Id;
        var plural = matching.Length == 1 ? string.Empty : "s";
        ShowStatus($"Selected {matching.Length} {building.Definition.Name}{plural} on screen.", 1.5);
    }

    private void FinishSelectionDrag(bool shift)
    {
        var start = _dragStartScreen;
        var end = _dragCurrentScreen;
        _dragSelecting = false;
        if (start.DistanceTo(end) < 8f)
        {
            HandleLeftClick(start, shift);
            return;
        }

        var topLeft = new Vector2(MathF.Min(start.X, end.X), MathF.Min(start.Y, end.Y));
        var size = new Vector2(MathF.Abs(end.X - start.X), MathF.Abs(end.Y - start.Y));
        var rect = new Rect2(topLeft, size);
        if (!shift)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
        }

        if (_match is not null)
        {
            foreach (var unit in _match.Units)
            {
                if (!unit.IsAlive || unit.OwnerId != _localPlayerId || unit.IsEcho)
                {
                    continue;
                }

                var screen = WorldToScreen(unit.Body.Position);
                if (rect.HasPoint(screen))
                {
                    _selectedUnitIds.Add(unit.Id);
                }
            }
        }

        if (_selectedUnitIds.Count > 0)
        {
            _selectedBuildingId = null;
            _selectedNodeId = null;
            ShowStatus($"Selected {_selectedUnitIds.Count} unit{(_selectedUnitIds.Count == 1 ? "" : "s")}.", 1.5);
        }
    }

    private static Vector2 ClampToMapView(Vector2 position) => new(
        Math.Clamp(position.X, MapViewRect.Position.X, MapViewRect.End.X),
        Math.Clamp(position.Y, MapViewRect.Position.Y, MapViewRect.End.Y));

    private void PanFromDrag(Vector2 screen)
    {
        var previous = _lastDragScreen;
        _lastDragScreen = screen;
        if (_world is not null &&
            _world.TryScreenToWorld(previous, out var before) &&
            _world.TryScreenToWorld(screen, out var after))
        {
            _cameraCenter = new Vec2(
                _cameraCenter.X - (after.X - before.X),
                _cameraCenter.Y - (after.Y - before.Y));
        }
        else
        {
            var delta = screen - previous;
            _cameraCenter = new Vec2(
                _cameraCenter.X - delta.X / _cellSize,
                _cameraCenter.Y - delta.Y / (_cellSize * TiltProjection));
        }

        ClampCamera();
    }

    private Rect2 MinimapRect()
    {
        if (_match is null)
        {
            return default;
        }

        var grid = _match.Grid;
        const float maxWidth = 204f;
        const float maxHeight = 132f;
        var aspect = grid.Width / (float)grid.Height;
        var width = maxWidth;
        var height = width / aspect;
        if (height > maxHeight)
        {
            height = maxHeight;
            width = height * aspect;
        }

        return new Rect2(
            MinimapPanelRect.Position.X + (MinimapPanelRect.Size.X - width) / 2f,
            MinimapPanelRect.Position.Y + 26f + (MinimapPanelRect.Size.Y - 32f - height) / 2f,
            width,
            height);
    }

    private static bool IsBattlefieldScreenPoint(Vector2 point) =>
        MapViewRect.HasPoint(point) && !TopBarRect.HasPoint(point) && !BottomConsoleRect.HasPoint(point);

    private bool TryMinimapToWorld(Vector2 screen, out Vec2 world)
    {
        world = Vec2.Zero;
        if (_match is null)
        {
            return false;
        }

        var rect = MinimapRect();
        if (!rect.HasPoint(screen))
        {
            return false;
        }

        var nx = Math.Clamp((screen.X - rect.Position.X) / rect.Size.X, 0f, 1f);
        var ny = Math.Clamp((screen.Y - rect.Position.Y) / rect.Size.Y, 0f, 1f);
        world = new Vec2(nx * _match.Grid.Width, ny * _match.Grid.Height);
        return true;
    }

    private Vector2 WorldToMinimap(Rect2 rect, Vec2 world)
    {
        if (_match is null)
        {
            return rect.Position;
        }

        return rect.Position + new Vector2(
            Math.Clamp(world.X / _match.Grid.Width, 0f, 1f) * rect.Size.X,
            Math.Clamp(world.Y / _match.Grid.Height, 0f, 1f) * rect.Size.Y);
    }

    private void CenterCameraOnMinimap(Vector2 screen)
    {
        if (_cinematicInputLocked)
        {
            return;
        }

        ExitWitnessMode();
        if (!TryMinimapToWorld(screen, out var world))
        {
            return;
        }

        _cameraCenter = world;
        ClampCamera();
    }

    private void HandleMinimapRightClick(Vector2 screen)
    {
        if (_match is null || _cinematicInputLocked)
        {
            return;
        }

        if (_pendingBuildTypeId is not null || _attackMovePending || _patrolPending || _pendingSurvey ||
            _pendingDecampBuildingId is not null || _pendingAbilityId is not null ||
            _pendingWarpUnitTypeId is not null || _pendingIntegrateCasterId is not null)
        {
            _pendingBuildTypeId = null;
            _attackMovePending = false;
            _patrolPending = false;
            _pendingSurvey = false;            _pendingWarpUnitTypeId = null;            _pendingIntegrateCasterId = null;
            _pendingDecampBuildingId = null;
            _pendingAbilityCasterId = null;
            _pendingAbilityId = null;
            ShowStatus("Cancelled.", 1.5);
            return;
        }

        var units = SelectedUnitsAlive();
        if (units.Length == 0)
        {
            if (!TryMinimapToWorld(screen, out var rallyWorld))
            {
                return;
            }

            if (_selectedBuildingId is int selectedBuildingId &&
                _match.Buildings.FirstOrDefault(building =>
                    building.Id == selectedBuildingId && building.IsAlive && building.OwnerId == _localPlayerId) is { } selectedBuilding)
            {
                SubmitLocalCommand(new RallyPointCommand(_localPlayerId, selectedBuildingId, rallyWorld));
                _audio?.PlaySfx("confirm");
                ShowTargetHint(rallyWorld, 0.05f, 0.55f, "RALLY", new Color("d9b45a"));
                ShowStatus($"Rally point set for {selectedBuilding.Definition.Name}.", 1.5);
                return;
            }

            ShowStatus("Select units first.", 1.5);
            return;
        }

        if (!TryMinimapToWorld(screen, out var world))
        {
            return;
        }

        SubmitLocalCommand(new MoveUnitsCommand(_localPlayerId, units, world));
        _audio?.PlaySfx("order_move");
        ShowTargetHint(world, 0.05f, 0.45f, "MOVE", new Color("9fe8ff"));
        ShowStatus("Move order (minimap).", 1.5);
    }

    private void DrawSelectionBox()
    {
        if (!_dragSelecting)
        {
            return;
        }

        var start = ClampToMapView(_dragStartScreen);
        var end = ClampToMapView(_dragCurrentScreen);
        if (start.DistanceTo(end) < 8f)
        {
            return;
        }

        var topLeft = new Vector2(MathF.Min(start.X, end.X), MathF.Min(start.Y, end.Y));
        var size = new Vector2(MathF.Abs(end.X - start.X), MathF.Abs(end.Y - start.Y));
        var rect = new Rect2(topLeft, size);
        DrawRect(rect, new Color(1f, 1f, 1f, 0.08f));
        DrawRect(rect, FriendlyAccent, false, 1.5f);
    }

    private void ClearMatchAlertState()
    {
        _minimapPings.Clear();
        _knownOwnHealth.Clear();
        _knownOwnUpgrades.Clear();
        _visibleProjectileIds.Clear();
        _lastAttackAlertMsec = 0;
        _lastProjectileImpactCueMsec = 0;
    }

    private void UpdateProjectileAudio()
    {
        if (_match is null || _audio is null || _replayPlayer is not null)
        {
            _visibleProjectileIds.Clear();
            return;
        }

        var currentIds = _projectileIdsScratch;
        currentIds.Clear();
        foreach (var projectile in _match.Projectiles)
        {
            if (projectile.OwnerId != _localPlayerId && !IsPositionVisibleToViewer(projectile.Position))
            {
                continue;
            }

            currentIds.Add(projectile.Id);
        }

        if (_visibleProjectileIds.Count > 0 && currentIds.Count < _visibleProjectileIds.Count)
        {
            var now = Time.GetTicksMsec();
            if (now >= _lastProjectileImpactCueMsec + 90)
            {
                _lastProjectileImpactCueMsec = now;
                _audio.PlaySfx("order_attack");
            }
        }

        _visibleProjectileIds.Clear();
        foreach (var id in currentIds)
        {
            _visibleProjectileIds.Add(id);
        }
    }

    private void UpdateMatchAlerts()
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        var tick = _match.Tick;
        _minimapPings.RemoveAll(ping => ping.ExpiresAtTick <= tick);
        var currentIds = _alertIdsScratch;
        currentIds.Clear();
        foreach (var unit in _lastObservation.OwnUnits)
        {
            currentIds.Add(unit.UnitId);
            ObserveOwnHealth(unit.UnitId, unit.Position, unit.Hp);
        }

        foreach (var building in _lastObservation.OwnBuildings)
        {
            currentIds.Add(building.BuildingId);
            ObserveOwnHealth(building.BuildingId, building.Position, building.Hp);
        }

        _alertRemoveScratch.Clear();
        foreach (var pair in _knownOwnHealth)
        {
            if (!currentIds.Contains(pair.Key))
            {
                _alertRemoveScratch.Add(pair.Key);
            }
        }

        foreach (var id in _alertRemoveScratch)
        {
            var stillExists = _match.Units.Any(unit => unit.Id == id && unit.IsAlive) ||
                              _match.Buildings.Any(building => building.Id == id && building.IsAlive);
            if (!stillExists)
            {
                AddOrRefreshMinimapPing(_knownOwnHealth[id].Position, MinimapPingKind.Attack, AttackPingDurationTicks);
                PlayAttackAlert();
            }

            _knownOwnHealth.Remove(id);
        }

        var human = _match.Players.FirstOrDefault(player => player.Id == _localPlayerId);
        if (human is null)
        {
            return;
        }

        foreach (var upgradeId in human.Upgrades.OrderBy(id => id, StringComparer.Ordinal))
        {
            if (!_knownOwnUpgrades.Add(upgradeId))
            {
                continue;
            }

            var position = FindUpgradePingPosition(upgradeId);
            AddOrRefreshMinimapPing(position, MinimapPingKind.Upgrade, UpgradePingDurationTicks);
            _audio?.PlaySfx("upgrade");
            var upgradeName = _content is not null && _content.Catalog.Upgrades.TryGetValue(upgradeId, out var upgrade)
                ? upgrade.Name
                : upgradeId;
            ShowStatus($"Upgrade complete: {upgradeName}.", 2.5);
        }
    }

    private void ObserveOwnHealth(int entityId, Vec2 position, int hp)
    {
        if (_knownOwnHealth.TryGetValue(entityId, out var previous))
        {
            if (hp < previous.Hp)
            {
                AddOrRefreshMinimapPing(position, MinimapPingKind.Attack, AttackPingDurationTicks);
                PlayAttackAlert();
            }

            _knownOwnHealth[entityId] = new KnownOwnHealth(position, hp);
        }
        else
        {
            _knownOwnHealth[entityId] = new KnownOwnHealth(position, hp);
        }
    }

    private void PlayAttackAlert()
    {
        var now = Time.GetTicksMsec();
        if (now >= _lastAttackAlertMsec && now - _lastAttackAlertMsec < 900)
        {
            return;
        }

        _lastAttackAlertMsec = now;
        _audio?.PlaySfx("under_attack");
        ShowStatus("Under attack! Alt+RMB places an attack ping.", 1.8);
    }

    private Vec2 FindUpgradePingPosition(string upgradeId)
    {
        if (_match is not null &&
            _content is not null &&
            _content.Catalog.Upgrades.TryGetValue(upgradeId, out var upgrade))
        {
            var building = _match.Buildings
                .Where(candidate => candidate.IsAlive && candidate.OwnerId == _localPlayerId && candidate.TypeId == upgrade.BuildingId)
                .OrderBy(candidate => candidate.Id)
                .FirstOrDefault();
            if (building is not null)
            {
                return building.Position;
            }
        }

        var headquarters = _match?.Buildings
            .Where(building => building.IsAlive && building.OwnerId == _localPlayerId && building.Definition.Role == BuildingRole.Headquarters)
            .OrderBy(building => building.Id)
            .FirstOrDefault();
        return headquarters?.Position ?? _cameraCenter;
    }

    private void AddOrRefreshMinimapPing(Vec2 position, MinimapPingKind kind, int durationTicks)
    {
        var tick = _match?.Tick ?? 0;
        var expires = tick + durationTicks;
        if (kind != MinimapPingKind.Upgrade)
        {
            for (var i = 0; i < _minimapPings.Count; i++)
            {
                var existing = _minimapPings[i];
                if (existing.Kind == kind && Vec2.DistanceSquared(existing.Position, position) <= 16f)
                {
                    _minimapPings[i] = new MinimapPing(position, kind, expires, durationTicks);
                    return;
                }
            }
        }

        _minimapPings.Add(new MinimapPing(position, kind, expires, durationTicks));
        if (_minimapPings.Count > 16)
        {
            _minimapPings.RemoveAt(0);
        }
    }

    private void AddManualAttackPing(Vec2 world)
    {
        AddOrRefreshMinimapPing(world, MinimapPingKind.ManualAttack, ManualAttackPingDurationTicks);
        _audio?.PlaySfx("ping");
        ShowStatus("Attack ping!", 1.5);
    }

    private bool TryHandleManualAttackPing(Vector2 screen)
    {
        if (_match is null || _replayPlayer is not null)
        {
            return false;
        }

        if (MinimapRect().HasPoint(screen))
        {
            if (!TryMinimapToWorld(screen, out var minimapWorld))
            {
                return false;
            }

            AddManualAttackPing(minimapWorld);
            return true;
        }

        if (IsBattlefieldScreenPoint(screen) && TryScreenToWorld(screen, out var world))
        {
            AddManualAttackPing(world);
            return true;
        }

        return false;
    }

    private static Color PingColor(MinimapPingKind kind) => kind switch
    {
        MinimapPingKind.Attack => new Color("ff6b5e"),
        MinimapPingKind.ManualAttack => new Color("ffd166"),
        MinimapPingKind.Upgrade => new Color("7fe0ff"),
        _ => Colors.White
    };

    private void DrawDiamondMarker(Vector2 center, float radius, Color color)
    {
        var points = new[]
        {
            center + new Vector2(0f, -radius),
            center + new Vector2(radius, 0f),
            center + new Vector2(0f, radius),
            center + new Vector2(-radius, 0f)
        };
        DrawColoredPolygon(points, new Color(color, 0.35f));
        DrawPolyline(new[] { points[0], points[1], points[2], points[3], points[0] }, color, 1.5f);
    }

    private void DrawAttackPings()
    {
        if (_match is null || _replayPlayer is not null || _minimapPings.Count == 0)
        {
            return;
        }

        foreach (var ping in _minimapPings)
        {
            var remaining = ping.ExpiresAtTick - _match.Tick;
            if (remaining <= 0)
            {
                continue;
            }

            var progress = 1f - Math.Clamp(remaining / (float)Math.Max(1, ping.DurationTicks), 0f, 1f);
            var color = PingColor(ping.Kind);
            var center = WorldToScreen(ping.Position, 0.3f);
            if (!IsOnScreen(center, 72f))
            {
                continue;
            }

            var radius = 12f + 30f * progress;
            DrawArc(center, radius, 0f, MathF.Tau, 28, new Color(color, 1f - progress * 0.7f), 2.5f);
            DrawArc(center, radius * 0.55f, 0f, MathF.Tau, 20, new Color(color, 0.7f - progress * 0.45f), 2f);
            if (ping.Kind == MinimapPingKind.Upgrade)
            {
                DrawDiamondMarker(center, 7f, color);
            }
            else
            {
                DrawLine(center - new Vector2(5f, 0f), center + new Vector2(5f, 0f), color, 2f);
                DrawLine(center - new Vector2(0f, 5f), center + new Vector2(0f, 5f), color, 2f);
            }

            var label = ping.Kind == MinimapPingKind.Upgrade ? "UPGRADE" : "ATTACK";
            DrawCenteredText(center + new Vector2(0f, -radius - 8f), label, 12, color);
        }
    }

    private void DrawMinimap()
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        var rect = MinimapRect();
        if (rect.Size.X <= 0f)
        {
            return;
        }

        UpdateMinimapTexture();
        DrawRect(new Rect2(rect.Position - new Vector2(3f, 3f), rect.Size + new Vector2(6f, 6f)), new Color(0.03f, 0.05f, 0.07f, 0.92f));
        DrawRect(rect, new Color("0d141c"));
        if (_minimapTexture is not null)
        {
            DrawTextureRect(_minimapTexture, rect, false, Colors.White);
        }

        var visibleBuildings = VisibleEnemyIds(isBuilding: true);
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || (_match.ArePlayersHostile(_localPlayerId, building.OwnerId) && !visibleBuildings.Contains(building.Id)))
            {
                continue;
            }

            var point = WorldToMinimap(rect, building.Position);
            DrawRect(new Rect2(point - new Vector2(2f, 2f), new Vector2(4f, 4f)), ColorForPlayer(building.OwnerId));
        }

        UpdateMinimapDots(rect);
        if (_minimapDotMultiMesh is not null && _minimapDotTexture is not null)
        {
            DrawSurface.DrawMultimesh(_minimapDotMultiMesh, _minimapDotTexture);
        }

        var grid = _match.Grid;
        var observedBuildings = _lastObservation.OwnBuildings.ToDictionary(candidate => candidate.BuildingId);
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || building.OwnerId != _localPlayerId)
            {
                continue;
            }

            var upgradeCapable = building.Definition.Role == BuildingRole.Tech ||
                                 building.Definition.Researches.Count > 0 ||
                                 building.Definition.Addons.Count > 0;
            if (!upgradeCapable)
            {
                continue;
            }

            var point = WorldToMinimap(rect, building.Position);
            DrawDiamondMarker(point + new Vector2(0f, -4.5f), 2.7f, new Color("7fe0ff"));
            if (observedBuildings.TryGetValue(building.Id, out var observedBuilding) &&
                observedBuilding.ResearchQueueCount > 0)
            {
                var pulse = 5.2f + MathF.Sin((float)Time.GetTicksMsec() * 0.006f) * 1.1f;
                DrawArc(point, pulse, 0f, MathF.Tau, 16, new Color("7fe0ff"), 1.6f);
            }

            if (building.AddonId is not null && !building.AddonComplete)
            {
                DrawArc(point, 5f, 0f, MathF.Tau, 16, new Color("ffd166"), 1.6f);
            }
        }

        foreach (var ping in _minimapPings)
        {
            var remaining = ping.ExpiresAtTick - _match.Tick;
            if (remaining <= 0)
            {
                continue;
            }

            var progress = 1f - Math.Clamp(remaining / (float)Math.Max(1, ping.DurationTicks), 0f, 1f);
            var color = PingColor(ping.Kind);
            var point = WorldToMinimap(rect, ping.Position);
            var radius = 3.5f + 9f * progress;
            DrawArc(point, radius, 0f, MathF.Tau, 18, new Color(color, 1f - progress * 0.75f), 2.2f);
            DrawCircle(point, 2.2f, color);
            if (ping.Kind == MinimapPingKind.Upgrade)
            {
                DrawDiamondMarker(point, 4.5f, color);
            }
        }

        if (_world is not null &&
            _world.TryScreenToWorld(MapViewRect.Position + new Vector2(2f, 2f), out var viewTopLeft) &&
            _world.TryScreenToWorld(new Vector2(MapViewRect.End.X - 2f, MapViewRect.Position.Y + 2f), out var viewTopRight) &&
            _world.TryScreenToWorld(MapViewRect.End - new Vector2(2f, 2f), out var viewBottomRight) &&
            _world.TryScreenToWorld(new Vector2(MapViewRect.Position.X + 2f, MapViewRect.End.Y - 2f), out var viewBottomLeft))
        {
            var cameraOutline = new[]
            {
                WorldToMinimap(rect, viewTopLeft),
                WorldToMinimap(rect, viewTopRight),
                WorldToMinimap(rect, viewBottomRight),
                WorldToMinimap(rect, viewBottomLeft),
                WorldToMinimap(rect, viewTopLeft)
            };
            DrawPolyline(cameraOutline, new Color(1f, 1f, 1f, 0.86f), 1.2f);
        }
        else
        {
            var halfWidth = MapViewSize.X / (2f * _cellSize);
            var halfHeight = MapViewSize.Y / (2f * _cellSize * TiltProjection);
            var minX = Math.Clamp(_cameraCenter.X - halfWidth, 0f, grid.Width);
            var maxX = Math.Clamp(_cameraCenter.X + halfWidth, 0f, grid.Width);
            var minY = Math.Clamp(_cameraCenter.Y - halfHeight, 0f, grid.Height);
            var maxY = Math.Clamp(_cameraCenter.Y + halfHeight, 0f, grid.Height);
            var cameraTopLeft = WorldToMinimap(rect, new Vec2(minX, minY));
            var cameraBottomRight = WorldToMinimap(rect, new Vec2(maxX, maxY));
            DrawRect(
                new Rect2(cameraTopLeft, cameraBottomRight - cameraTopLeft),
                new Color(1f, 1f, 1f, 0.86f),
                false,
                1.2f);
        }

        DrawRect(rect, new Color("8ea6ba"), false, 1.4f);
    }

    private void UpdateMinimapTexture()
    {
        if (_match is null)
        {
            return;
        }

        var field = _world?.TerrainField;
        if (field is null)
        {
            return;
        }

        const int scale = 4;
        var scenario = _match.Scenario;
        var look = _world!.CurrentBiome;
        var needsBase = _minimapTopographicField != field ||
                        _minimapBasePixels is null ||
                        _minimapBaseWidth != field.Width * scale;
        int? viewerId = null;
        if (_replayPlayer is null)
        {
            if (!_match.IsSandbox && !_aiOnlyMatch)
            {
                viewerId = 0;
            }
        }
        else
        {
            viewerId = _replayPerspectivePlayerId;
        }

        if (!needsBase && _minimapTexture is not null && _minimapLastViewer == viewerId)
        {
            if (viewerId is null)
            {
                return;
            }

            if (_minimapTextureTick >= 0 && _match.Tick - _minimapTextureTick < 2)
            {
                return;
            }
        }

        if (needsBase)
        {
            _minimapTopographicField = field;
            _minimapBasePixels = field.BuildTopographicBasePixels(
                look,
                scenario,
                scale,
                includeMarkers: false,
                startColors: null);
            _minimapBaseWidth = field.Width * scale;
            _minimapBaseHeight = field.Height * scale;
            _minimapLastViewer = null;
        }

        var grid = _match.Grid;
        var pixels = (byte[])_minimapBasePixels!.Clone();
        if (viewerId is int viewer && _match.Players.Any(player => player.Id == viewer))
        {
            var cellCount = grid.Width * grid.Height;
            if (_minimapVisibilityScratch is null || _minimapVisibilityScratch.Length < cellCount)
            {
                _minimapVisibilityScratch = new bool[cellCount];
            }

            _match.CopyVisibilityTo(viewer, _minimapVisibilityScratch);
            for (var gy = 0; gy < grid.Height; gy++)
            {
                for (var gx = 0; gx < grid.Width; gx++)
                {
                    if (_minimapVisibilityScratch[gy * grid.Width + gx])
                    {
                        continue;
                    }

                    for (var dy = 0; dy < scale; dy++)
                    {
                        var py = gy * scale + dy;
                        var rowOffset = py * _minimapBaseWidth * 4;
                        for (var dx = 0; dx < scale; dx++)
                        {
                            var idx = rowOffset + (gx * scale + dx) * 4;
                            pixels[idx] = (byte)(pixels[idx] * 0.42f);
                            pixels[idx + 1] = (byte)(pixels[idx + 1] * 0.46f);
                            pixels[idx + 2] = (byte)(pixels[idx + 2] * 0.52f);
                        }
                    }
                }
            }
        }
        else if (viewerId is not null)
        {
            for (var i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = (byte)(pixels[i] * 0.42f);
                pixels[i + 1] = (byte)(pixels[i + 1] * 0.46f);
                pixels[i + 2] = (byte)(pixels[i + 2] * 0.52f);
            }
        }

        var image = Image.CreateFromData(
            _minimapBaseWidth,
            _minimapBaseHeight,
            false,
            Image.Format.Rgba8,
            pixels);
        if (_minimapTexture is null ||
            _minimapTexture.GetWidth() != _minimapBaseWidth ||
            _minimapTexture.GetHeight() != _minimapBaseHeight)
        {
            _minimapTexture = ImageTexture.CreateFromImage(image);
        }
        else
        {
            _minimapTexture.Update(image);
        }

        _minimapLastViewer = viewerId;
        _minimapTextureTick = _match.Tick;
    }

    private void EnsureOverlayDotTexture()
    {
        if (_minimapDotTexture is not null)
        {
            return;
        }

        const int dotSize = 16;
        var dotPixels = new byte[dotSize * dotSize * 4];
        for (var y = 0; y < dotSize; y++)
        {
            for (var x = 0; x < dotSize; x++)
            {
                var dx = x + 0.5f - dotSize * 0.5f;
                var dy = y + 0.5f - dotSize * 0.5f;
                var distance = MathF.Sqrt(dx * dx + dy * dy);
                var coverage = Math.Clamp((dotSize * 0.5f - 0.5f) - distance + 0.5f, 0f, 1f);
                var offset = (y * dotSize + x) * 4;
                dotPixels[offset] = 255;
                dotPixels[offset + 1] = 255;
                dotPixels[offset + 2] = 255;
                dotPixels[offset + 3] = (byte)Math.Clamp((int)MathF.Round(coverage * 255f), 0, 255);
            }
        }

        var dotImage = Image.CreateFromData(dotSize, dotSize, false, Image.Format.Rgba8, dotPixels);
        _minimapDotTexture = ImageTexture.CreateFromImage(dotImage);
    }

    private void UpdateMinimapDots(Rect2 rect)
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        if (ReferenceEquals(_minimapDotMatch, _match) &&
            _minimapDotTick == _match.Tick &&
            _minimapDotRect == rect)
        {
            return;
        }

        var visibleUnits = VisibleEnemyIds(isBuilding: false);
        var count = 0;
        foreach (var node in _match.Nodes)
        {
            if (node.Remaining > 0)
            {
                count++;
            }
        }

        foreach (var unit in _match.Units)
        {
            if (unit.IsAlive &&
                (!_match.ArePlayersHostile(_localPlayerId, unit.OwnerId) || visibleUnits.Contains(unit.Id)))
            {
                count++;
            }
        }

        if (_minimapDotMesh is null || _minimapDotTexture is null)
        {
            _minimapDotMesh = new QuadMesh { Size = new Vector2(1f, 1f) };
            EnsureOverlayDotTexture();
            _minimapDotCapacity = 0;
        }

        if (count > _minimapDotCapacity || _minimapDotMultiMesh is null)
        {
            _minimapDotCapacity = Math.Max(count, Math.Max(64, _minimapDotCapacity * 2));
            _minimapDotMultiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
                UseColors = true,
                Mesh = _minimapDotMesh,
                InstanceCount = _minimapDotCapacity,
                VisibleInstanceCount = 0
            };
        }

        var slot = 0;
        var gridWidth = _match.Grid.Width;
        var gridHeight = _match.Grid.Height;
        foreach (var node in _match.Nodes)
        {
            if (node.Remaining <= 0)
            {
                continue;
            }

            var point = rect.Position + new Vector2(
                Math.Clamp(node.Position.X / gridWidth, 0f, 1f) * rect.Size.X,
                Math.Clamp(node.Position.Y / gridHeight, 0f, 1f) * rect.Size.Y);
            var size = 3.4f;
            _minimapDotMultiMesh.SetInstanceTransform2D(slot, new Transform2D(new Vector2(size, 0f), new Vector2(0f, size), point));
            _minimapDotMultiMesh.SetInstanceColor(slot, node.Kind == ResourceKind.Loam ? new Color("a7c97a") : new Color("ffe39a"));
            slot++;
        }

        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive ||
                (_match.ArePlayersHostile(_localPlayerId, unit.OwnerId) && !visibleUnits.Contains(unit.Id)))
            {
                continue;
            }

            var point = rect.Position + new Vector2(
                Math.Clamp(unit.Body.Position.X / gridWidth, 0f, 1f) * rect.Size.X,
                Math.Clamp(unit.Body.Position.Y / gridHeight, 0f, 1f) * rect.Size.Y);
            var size = 2.7f;
            _minimapDotMultiMesh.SetInstanceTransform2D(slot, new Transform2D(new Vector2(size, 0f), new Vector2(0f, size), point));
            _minimapDotMultiMesh.SetInstanceColor(slot, ColorForPlayer(unit.OwnerId));
            slot++;
        }

        _minimapDotMultiMesh.VisibleInstanceCount = slot;
        _minimapDotTick = _match.Tick;
        _minimapDotMatch = _match;
        _minimapDotRect = rect;
    }

    private void HandleLeftClick(Vector2 position, bool shift)
    {
        if (_match is null || _content is null || _cinematicInputLocked)
        {
            return;
        }

        foreach (var button in _buttons)
        {
            if (!button.Rect.HasPoint(position))
            {
                continue;
            }

            if (button.Enabled)
            {
                button.OnPressed();
            }
            else
            {
                ShowStatus(button.DisabledHint ?? "Unavailable.", 2.0);
            }

            return;
        }

        if (!TryScreenToWorld(position, out var world))
        {
            return;
        }

        if (_pendingSurvey)
        {
            _pendingSurvey = false;            _pendingWarpUnitTypeId = null;            _pendingIntegrateCasterId = null;
            SubmitLocalCommand(new SurveyCommand(_localPlayerId, world));
            _audio?.PlaySfx("ability");
            _world?.SpawnPulse(world, new Color("9fe8ff"), 6f, 0.9f);
            ShowStatus("Survey scan launched.", 1.5);
            return;
        }

        if (_pendingDecampBuildingId is int decampId)
        {
            _pendingDecampBuildingId = null;
            SubmitLocalCommand(new DecampBuildingCommand(_localPlayerId, decampId, world));
            _audio?.PlaySfx("confirm");
            ShowStatus("Decamping: equipment is on the move.", 1.5);
            return;
        }

        if (_pendingWarpUnitTypeId is string warpUnitTypeId)
        {
            _pendingWarpUnitTypeId = null;
            SubmitLocalCommand(new WarpInCommand(_localPlayerId, warpUnitTypeId, world));
            _audio?.PlaySfx("warp");
            _world?.SpawnPortal(world, new Color("ffe6a3"), 2.2f, 0.8f);
            ShowStatus("Warp-in portal opened.", 1.5);
            return;
        }

        if (_pendingIntegrateCasterId is int integrateCasterId)
        {
            _pendingIntegrateCasterId = null;
            var integrateTarget = HitVisibleEnemyUnitAtScreen(position);
            if (integrateTarget is null)
            {
                ShowStatus("Left-click a visible enemy unit. (Esc cancels)", 1.5);
                return;
            }

            SubmitLocalCommand(new IntegrateUnitCommand(_localPlayerId, integrateCasterId, integrateTarget.Id));
            _audio?.PlaySfx("ability");
            ShowStatus("Channeling Integration...", 1.5);
            return;
        }

        if (_pendingAbilityId is not null)
        {
            CastPendingAbility(position, world);
            return;
        }

        if (_patrolPending)
        {
            var patrolUnits = SelectedUnitsAlive();
            _patrolPending = false;
            if (patrolUnits.Length == 0)
            {
                ShowStatus("Select units first.", 1.5);
                return;
            }

            SubmitLocalCommand(new PatrolUnitsCommand(_localPlayerId, patrolUnits, world));
            ShowStatus("Patrol order.", 1.5);
            return;
        }

        if (_pendingBuildTypeId is not null)
        {
            PlacePendingBuilding(world);
            return;
        }

        if (_attackMovePending)
        {
            var units = SelectedUnitsAlive();
            if (units.Length == 0)
            {
                ShowStatus("Select units first.", 1.5);
                _attackMovePending = false;
                return;
            }

            var enemyId = HitVisibleEnemyAtScreen(position);
            if (enemyId is int targetEntityId)
            {
                SubmitLocalCommand(new AttackCommand(_localPlayerId, units, targetEntityId));
                _audio?.PlaySfx("order_attack");
                ShowStatus("Attack order.", 1.5);
            }
            else
            {
                SubmitLocalCommand(new AttackMoveCommand(_localPlayerId, units, world));
                _audio?.PlaySfx("order_attack");
                ShowStatus("Attack-move order.", 1.5);
            }

            _attackMovePending = false;
            return;
        }

        var pick = PickSelectableAtScreen(position);
        if (pick.Kind == SelectablePickKind.OwnUnit && pick.Unit is not null)
        {
            SelectOwnUnitOnClick(pick.Unit, shift);
            return;
        }

        if (pick.Kind == SelectablePickKind.OwnBuilding && pick.Building is not null)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = pick.Building.Id;
            _selectedNodeId = null;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            return;
        }

        if (pick.Kind == SelectablePickKind.EnemyUnit && pick.Unit is not null)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _selectedEnemyBuildingId = null;
            _selectedEnemyUnitId = pick.Unit.Id;
            var shieldText = pick.Unit.MaxShield > 0 ? $"  Shield {pick.Unit.Shield}/{pick.Unit.MaxShield}" : string.Empty;
            ShowStatus($"Enemy {pick.Unit.Definition.Name}: HP {pick.Unit.Hp}/{pick.Unit.MaxHp}{shieldText}", 2.5);
            return;
        }

        if (pick.Kind == SelectablePickKind.EnemyBuilding && pick.Building is not null)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = pick.Building.Id;
            ShowStatus($"Enemy {pick.Building.Definition.Name}: HP {pick.Building.Hp}/{pick.Building.MaxHp}", 2.5);
            return;
        }

        if (pick.Kind == SelectablePickKind.ResourceNode && pick.Node is not null)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = pick.Node.Id;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
            ShowStatus(
                pick.Node.Remaining > 0
                    ? $"{(pick.Node.Kind == ResourceKind.Loam ? "Loam Bed" : "Hearthwell")}: {pick.Node.Remaining}/{pick.Node.InitialAmount} remaining."
                    : "Depleted resource node.",
                2.0);
            return;
        }

        if (!shift)
        {
            _selectedUnitIds.Clear();
            _selectedBuildingId = null;
            _selectedNodeId = null;
            _selectedEnemyUnitId = null;
            _selectedEnemyBuildingId = null;
        }
    }

    private void HandleRightClick(Vector2 position)
    {
        if (_match is null || _cinematicInputLocked)
        {
            return;
        }

        if (_pendingBuildTypeId is not null || _attackMovePending || _patrolPending || _pendingSurvey ||
            _pendingDecampBuildingId is not null || _pendingAbilityId is not null ||
            _pendingWarpUnitTypeId is not null || _pendingIntegrateCasterId is not null)
        {
            _pendingBuildTypeId = null;
            _attackMovePending = false;
            _patrolPending = false;
            _pendingSurvey = false;            _pendingWarpUnitTypeId = null;            _pendingIntegrateCasterId = null;
            _pendingDecampBuildingId = null;
            _pendingAbilityCasterId = null;
            _pendingAbilityId = null;
            ShowStatus("Cancelled.", 1.5);
            return;
        }

        if (!TryScreenToWorld(position, out var world))
        {
            return;
        }

        var units = SelectedUnitsAlive();
        if (units.Length == 0)
        {
            if (_selectedBuildingId is int selectedBuildingId &&
                _match.Buildings.FirstOrDefault(building =>
                    building.Id == selectedBuildingId && building.IsAlive && building.OwnerId == _localPlayerId) is { } selectedBuilding)
            {
                SubmitLocalCommand(new RallyPointCommand(_localPlayerId, selectedBuildingId, world));
                _audio?.PlaySfx("confirm");
                ShowTargetHint(world, 0.05f, 0.55f, "RALLY", new Color("d9b45a"));
                ShowStatus($"Rally point set for {selectedBuilding.Definition.Name}.", 1.5);
                return;
            }

            ShowStatus("Select units first.", 1.5);
            return;
        }

        var workerIds = units
            .Where(id => _match.Units.Any(unit => unit.Id == id && unit.Definition.IsWorker))
            .ToArray();
        var pick = PickRightClickTargetAtScreen(position, workerIds.Length > 0);
        if (pick.Kind == RightClickPickKind.EnemyUnit && pick.Unit is not null)
        {
            var enemyUnit = pick.Unit;
            SubmitLocalCommand(new AttackCommand(_localPlayerId, units, enemyUnit.Id));
            _audio?.PlaySfx("order_attack");
            ShowTargetHint(
                enemyUnit.Body.Position,
                UnitHeadTopHeight(enemyUnit) + 0.15f,
                UnitGroundRadius(enemyUnit),
                $"ATTACK  {enemyUnit.Definition.Name}",
                new Color("ff6b5e"));
            ShowStatus("Attack order.", 1.5);
            return;
        }

        if (pick.Kind == RightClickPickKind.EnemyBuilding && pick.Building is not null)
        {
            var enemyBuilding = pick.Building;
            SubmitLocalCommand(new AttackCommand(_localPlayerId, units, enemyBuilding.Id));
            _audio?.PlaySfx("order_attack");
            ShowTargetHint(
                enemyBuilding.Position,
                BuildingTopHeight(enemyBuilding),
                BuildingGroundRadius(enemyBuilding),
                $"ATTACK  {enemyBuilding.Definition.Name}",
                new Color("ff6b5e"));
            ShowStatus("Attack order.", 1.5);
            return;
        }

        if (pick.Kind == RightClickPickKind.Destructible && pick.Destructible is not null)
        {
            var destructible = pick.Destructible;
            SubmitLocalCommand(new AttackCommand(_localPlayerId, units, destructible.Id));
            _audio?.PlaySfx("order_attack");
            ShowTargetHint(
                destructible.Position,
                destructible.Radius * 1.25f + 0.18f,
                destructible.Radius * 1.15f + 0.04f,
                "ATTACK  Obstacle",
                new Color("ff6b5e"));
            ShowStatus("Attack obstacle.", 1.5);
            return;
        }

        if (pick.Kind == RightClickPickKind.ResumeBuild && pick.Building is not null)
        {
            var building = pick.Building;
            SubmitLocalCommand(new ResumeBuildCommand(_localPlayerId, workerIds, building.Id));
            _audio?.PlaySfx("build");
            ShowTargetHint(
                building.Position,
                BuildingTopHeight(building),
                BuildingGroundRadius(building),
                $"RESUME  {building.Definition.Name}",
                new Color("e6b85c"));
            ShowStatus($"Resuming construction: {building.Definition.Name}.", 1.5);
            return;
        }

        if (pick.Kind == RightClickPickKind.Gather && pick.Node is not null)
        {
            var node = pick.Node;
            if (node.Remaining <= 0)
            {
                ShowTargetHint(node.Position, 0.25f, 0.55f, "DEPLETED", new Color("ff8d7e"), 600);
                ShowStatus("That resource node is depleted.", 2.0);
                return;
            }

            if (node.Kind == ResourceKind.Lumen)
            {
                var observed = _lastObservation?.Nodes.FirstOrDefault(candidate => candidate.NodeId == node.Id);
                if (observed is null || !observed.HasOwnHearthtap)
                {
                    ShowTargetHint(node.Position, 0.25f, 0.55f, "NEEDS HEARTHTAP", new Color("ff8d7e"), 700);
                    ShowStatus("Build a Hearthtap on that Hearthwell to gather Lumen.", 2.5);
                    return;
                }
            }

            SubmitLocalCommand(new GatherCommand(_localPlayerId, workerIds, node.Id));
            _audio?.PlaySfx("gather");
            ShowTargetHint(
                node.Position,
                0.25f,
                0.55f,
                node.Kind == ResourceKind.Loam ? "GATHER  Loam Bed" : "GATHER  Hearthwell",
                node.Kind == ResourceKind.Loam ? new Color("b9e07a") : new Color("ffe08a"));
            ShowStatus("Gather order.", 1.5);
            return;
        }

        SubmitLocalCommand(new MoveUnitsCommand(_localPlayerId, units, world));
        _audio?.PlaySfx("order_move");
        ShowTargetHint(world, 0.05f, 0.45f, "MOVE", new Color("9fe8ff"));
        ShowStatus("Move order.", 1.5);
    }

    private void PlacePendingBuilding(Vec2 world)
    {
        if (_match is null || _content is null || _pendingBuildTypeId is null)
        {
            return;
        }

        var workers = SelectedWorkerIdsAlive();
        if (workers.Length == 0)
        {
            _pendingBuildTypeId = null;
            ShowErrorStatus("Build requires a selected worker.", 2.0);
            return;
        }

        var definition = _content.Catalog.GetBuilding(_pendingBuildTypeId);
        var placement = _match.CheckBuildingPlacement(0, definition.Id, world);
        if (!placement.Valid)
        {
            _audio?.PlaySfx("error");
            ShowErrorStatus(placement.Reason ?? "Cannot place there.", 2.5);
            return;
        }

        var target = placement.Target;
        SubmitLocalCommand(new BuildCommand(_localPlayerId, workers, definition.Id, target));
        _audio?.PlaySfx("build");
        _world?.SpawnPulse(target, PlayerPalette[0], MathF.Max(1.2f, definition.Radius * 1.5f), 0.45f);
        _pendingBuildTypeId = null;
        ShowStatus($"Build order: {definition.Name}.", 1.5);
    }

    private void BeginBuild(string buildingTypeId)
    {
        if (_content is null || SelectedWorkerIdsAlive().Length == 0)
        {
            ShowErrorStatus("Select a worker first.", 1.5);
            return;
        }

        var definition = _content.Catalog.GetBuilding(buildingTypeId);
        _pendingBuildTypeId = buildingTypeId;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;        _pendingWarpUnitTypeId = null;        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
        ShowStatus(
            definition.Role == BuildingRole.Hearthtap
                ? $"Left-click a free Hearthwell to place {definition.Name}. (Esc cancels)"
                : $"Left-click land to place {definition.Name}. (Esc cancels)");
    }

    private static string AbilitySfx(AbilityDefinition ability) => ability.Id switch
    {
        "earthans.emp_pulse" => "emp",
        "rorgh.forward_procession" => "warp",
        _ => "ability"
    };

    private void TryStartAbility(MatchUnit caster, AbilityDefinition ability)
    {
        if (_match is null)
        {
            return;
        }

        if (caster.GetAbilityCooldownRemaining(ability.Id) > 0)
        {
            ShowStatus($"{ability.Name} is on cooldown.", 1.5);
            return;
        }

        if (ability.TargetMode is AbilityTargetMode.Self or AbilityTargetMode.AlliedArea or AbilityTargetMode.HostileArea)
        {
            SubmitLocalCommand(new CastAbilityCommand(_localPlayerId, caster.Id, ability.Id));
            _audio?.PlaySfx(AbilitySfx(ability));
            _world?.SpawnPulse(
                caster.Body.Position,
                ability.Effect == AbilityEffectKind.Reveal ? new Color("9fe8ff") : PlayerPalette[0],
                ability.Radius > 0f ? ability.Radius : 2.4f);
            ShowStatus($"Casting {ability.Name}.", 1.5);
            return;
        }

        _pendingAbilityCasterId = caster.Id;
        _pendingAbilityId = ability.Id;
        _pendingBuildTypeId = null;
        _attackMovePending = false;
        _patrolPending = false;
        _pendingSurvey = false;        _pendingWarpUnitTypeId = null;        _pendingIntegrateCasterId = null;
        _pendingDecampBuildingId = null;
        ShowStatus(
            ability.TargetMode == AbilityTargetMode.FriendlyUnit
                ? $"{ability.Name}: left-click a friendly unit. (Esc cancels)"
                : $"{ability.Name}: left-click a visible enemy unit. (Esc cancels)");
    }

    private void CastPendingAbility(Vector2 screen, Vec2 world)
    {
        if (_match is null || _content is null || _pendingAbilityId is null || _pendingAbilityCasterId is null)
        {
            return;
        }

        var ability = _content.Catalog.GetAbility(_pendingAbilityId);
        var caster = _match.Units.FirstOrDefault(unit =>
            unit.Id == _pendingAbilityCasterId && unit.IsAlive && unit.OwnerId == _localPlayerId);
        if (caster is null || caster.GetAbilityCooldownRemaining(ability.Id) > 0)
        {
            _pendingAbilityCasterId = null;
            _pendingAbilityId = null;
            ShowStatus("Ability unavailable.", 1.5);
            return;
        }

        var targetId = -1;
        if (ability.TargetMode == AbilityTargetMode.FriendlyUnit)
        {
            var friendly = HitOwnUnitAtScreen(screen);
            if (friendly is null)
            {
                ShowStatus("Left-click a friendly unit (Esc cancels).", 1.5);
                return;
            }

            targetId = friendly.Id;
        }
        else if (ability.TargetMode == AbilityTargetMode.EnemyUnit)
        {
            var enemy = HitVisibleEnemyUnitAtScreen(screen);
            if (enemy is null)
            {
                ShowStatus("Left-click a visible enemy unit (Esc cancels).", 1.5);
                return;
            }

            targetId = enemy.Id;
        }

        SubmitLocalCommand(new CastAbilityCommand(_localPlayerId, caster.Id, ability.Id, targetId));
        _audio?.PlaySfx(AbilitySfx(ability));
        _world?.SpawnPulse(caster.Body.Position, PlayerPalette[0], 2.2f, 0.5f);
        _pendingAbilityCasterId = null;
        _pendingAbilityId = null;
        ShowStatus($"Cast {ability.Name}.", 1.5);
    }

    private void TryQueueTrain(int buildingId, UnitDefinition unit)
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        var economy = _lastObservation.Economy;
        if (!HasUnitRequirement(unit) && unit.RequiresUpgradeId is not null)
        {
            var requiredName = _content?.Catalog.GetUpgrade(unit.RequiresUpgradeId).Name ?? unit.RequiresUpgradeId;
            ShowErrorStatus($"Requires {requiredName} first.", 2.0);
            return;
        }

        if (economy.Loam < unit.Loam || economy.Lumen < unit.Lumen)
        {
            ShowErrorStatus($"Not enough resources for {unit.Name} ({unit.Loam}/{unit.Lumen}).", 2.0);
            return;
        }

        if (economy.SupplyUsed + unit.Supply > economy.SupplyCap)
        {
            ShowErrorStatus("Supply cap reached - build a Supply Depot.", 2.0);
            return;
        }

        SubmitLocalCommand(new TrainUnitCommand(_localPlayerId, buildingId, unit.Id));
        _audio?.PlaySfx("trained");
        ShowStatus($"Queued {unit.Name}.", 1.5);
    }

    private void PruneSelection()
    {
        if (_match is null)
        {
            return;
        }

        var ownUnitIds = _match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId)
            .Select(unit => unit.Id)
            .ToHashSet();
        _selectedUnitIds.RemoveWhere(id => !ownUnitIds.Contains(id));
        _controlGroups.PruneDead(IsOwnedUnitAlive);
        _selectedBuildingIds.RemoveWhere(buildingId =>
            !_match.Buildings.Any(building =>
                building.IsAlive && building.OwnerId == _localPlayerId && building.Id == buildingId));
        if (_selectedPrimaryBuildingId is int primaryBuildingId &&
            !_selectedBuildingIds.Contains(primaryBuildingId))
        {
            _selectedPrimaryBuildingId = _selectedBuildingIds.Count > 0
                ? _selectedBuildingIds.Min()
                : null;
        }

        if (_selectedNodeId is int nodeId && !_match.Nodes.Any(node => node.Id == nodeId))
        {
            _selectedNodeId = null;
        }

        if (_selectedEnemyUnitId is int enemyUnitId &&
            !IsEnemyVisibleToViewer(enemyUnitId, isBuilding: false))
        {
            _selectedEnemyUnitId = null;
        }

        if (_selectedEnemyBuildingId is int enemyBuildingId &&
            !IsEnemyVisibleToViewer(enemyBuildingId, isBuilding: true))
        {
            _selectedEnemyBuildingId = null;
        }

        if (_pendingBuildTypeId is not null && SelectedWorkerIdsAlive().Length == 0)
        {
            _pendingBuildTypeId = null;
        }

        if (_pendingAbilityCasterId is int pendingCaster &&
            !_match.Units.Any(unit => unit.Id == pendingCaster && unit.IsAlive && unit.OwnerId == _localPlayerId))
        {
            _pendingAbilityCasterId = null;
            _pendingAbilityId = null;
        }
    }

    private int[] SelectedUnitsAlive()
    {
        if (_match is null)
        {
            return Array.Empty<int>();
        }

        return _selectedUnitIds
            .Where(id => _match.Units.Any(unit => unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId))
            .OrderBy(id => id)
            .ToArray();
    }

    private int[] SelectedWorkerIdsAlive()
    {
        if (_match is null)
        {
            return Array.Empty<int>();
        }

        return _selectedUnitIds
            .Where(id => _match.Units.Any(unit =>
                unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId && unit.Definition.IsWorker))
            .OrderBy(id => id)
            .ToArray();
    }

    private float EntityScreenDistance(Vec2 position, Vector2 screen, float topHeight)
    {
        var best = float.PositiveInfinity;
        const int samples = 4;
        for (var i = 0; i <= samples; i++)
        {
            var height = topHeight * (i / (float)samples);
            var distance = screen.DistanceTo(WorldToScreen(position, height));
            if (distance < best)
            {
                best = distance;
            }
        }

        return best;
    }

    private float ScreenSegmentDistance(Vec2 position, float bottomHeight, float topHeight, Vector2 screen)
    {
        var a = WorldToScreen(position, bottomHeight);
        var b = WorldToScreen(position, topHeight);
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        if (lengthSquared < 0.0001f)
        {
            return screen.DistanceTo(a);
        }

        var t = Math.Clamp((screen - a).Dot(ab) / lengthSquared, 0f, 1f);
        return screen.DistanceTo(a + ab * t);
    }

    private EntityScreenHit UnitScreenHit(MatchUnit unit, Vector2 screen)
    {
        var distance = ScreenSegmentDistance(
            unit.Body.Position,
            0.02f,
            UnitHeadTopHeight(unit) + 0.08f,
            screen);
        var threshold = MathF.Max(UnitGroundRadius(unit) * _cellSize * 1.12f, 16f);
        return new EntityScreenHit(distance, threshold);
    }

    private EntityScreenHit BuildingScreenHit(MatchBuilding building, Vector2 screen)
    {
        var topHeight = BuildingTopHeight(building) + 0.08f;
        if (!PointInBuildingSilhouette(building, topHeight, screen))
        {
            return new EntityScreenHit(float.PositiveInfinity, 1f);
        }

        var distance = ScreenSegmentDistance(building.Position, 0.02f, topHeight, screen);
        var threshold = MathF.Max(BuildingGroundRadius(building) * _cellSize, 24f);
        return new EntityScreenHit(distance, threshold);
    }

    private bool PointInBuildingSilhouette(MatchBuilding building, float topHeight, Vector2 screen)
    {
        const int ringSamples = 8;
        var footprint = BuildingGroundRadius(building);
        var baseRadius = MathF.Max(building.Radius * 1.08f, footprint * 0.58f);
        var midRadius = footprint * 0.90f;
        var topRadius = footprint * 0.84f;
        var points = new List<Vector2>(ringSamples * 3);
        foreach (var (height, radius) in new[]
                 {
                     (0.02f, baseRadius),
                     (topHeight * 0.5f, midRadius),
                     (topHeight, topRadius)
                 })
        {
            for (var i = 0; i < ringSamples; i++)
            {
                var angle = MathF.Tau * i / ringSamples;
                var offset = new Vec2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
                points.Add(WorldToScreen(building.Position + offset, height));
            }
        }

        var hull = ComputeConvexHull(points);
        if (hull.Count < 3)
        {
            return false;
        }

        var inside = false;
        for (var i = 0; i < hull.Count; i++)
        {
            var a = hull[i];
            var b = hull[(i + 1) % hull.Count];
            if ((a.Y > screen.Y) == (b.Y > screen.Y))
            {
                continue;
            }

            var x = (b.X - a.X) * (screen.Y - a.Y) / (b.Y - a.Y) + a.X;
            if (screen.X < x)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static List<Vector2> ComputeConvexHull(List<Vector2> points)
    {
        points.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        static float Cross(Vector2 o, Vector2 a, Vector2 b) =>
            (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

        var lower = new List<Vector2>();
        foreach (var point in points)
        {
            while (lower.Count >= 2 && Cross(lower[^2], lower[^1], point) <= 0.01f)
            {
                lower.RemoveAt(lower.Count - 1);
            }

            lower.Add(point);
        }

        var upper = new List<Vector2>();
        for (var i = points.Count - 1; i >= 0; i--)
        {
            var point = points[i];
            while (upper.Count >= 2 && Cross(upper[^2], upper[^1], point) <= 0.01f)
            {
                upper.RemoveAt(upper.Count - 1);
            }

            upper.Add(point);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        lower.AddRange(upper);
        return lower;
    }

    private EntityScreenHit ResourceNodeScreenHit(ResourceNode node, Vector2 screen)
    {
        var topHeight = node.Kind == ResourceKind.Loam ? 0.62f : 0.86f;
        var distance = ScreenSegmentDistance(node.Position, 0.04f, topHeight, screen);
        var threshold = MathF.Max(_cellSize * (node.Kind == ResourceKind.Loam ? 0.76f : 0.66f), 20f);
        return new EntityScreenHit(distance, threshold);
    }

    private EntityScreenHit DestructibleScreenHit(MatchDestructible destructible, Vector2 screen)
    {
        var distance = ScreenSegmentDistance(
            destructible.Position,
            0.04f,
            destructible.Radius * 1.25f + 0.18f,
            screen);
        var threshold = MathF.Max((destructible.Radius * 1.15f + 0.04f) * _cellSize, 20f);
        return new EntityScreenHit(distance, threshold);
    }

    private SelectableScreenPick PickSelectableAtScreen(Vector2 screen)
    {
        var pick = SelectableScreenPick.None;
        if (_match is null)
        {
            return pick;
        }

        var bestScore = float.PositiveInfinity;
        void Consider(SelectablePickKind kind, MatchUnit? unit, MatchBuilding? building, ResourceNode? node, EntityScreenHit hit, float bias)
        {
            if (hit.Distance > hit.Threshold)
            {
                return;
            }

            var score = hit.Distance / hit.Threshold * bias;
            if (score < bestScore)
            {
                bestScore = score;
                pick = new SelectableScreenPick(kind, unit, building, node);
            }
        }

        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive || unit.OwnerId != _localPlayerId || unit.IsEcho)
            {
                continue;
            }

            Consider(SelectablePickKind.OwnUnit, unit, null, null, UnitScreenHit(unit, screen), 0.80f);
        }

        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || building.OwnerId != _localPlayerId)
            {
                continue;
            }

            Consider(SelectablePickKind.OwnBuilding, null, building, null, BuildingScreenHit(building, screen), 1f);
        }

        if (_lastObservation is not null)
        {
            var visibleUnits = VisibleEnemyIds(isBuilding: false);
            foreach (var unit in _match.Units)
            {
                if (!unit.IsAlive || unit.OwnerId == _localPlayerId || !visibleUnits.Contains(unit.Id))
                {
                    continue;
                }

                Consider(SelectablePickKind.EnemyUnit, unit, null, null, UnitScreenHit(unit, screen), 0.82f);
            }

            var visibleBuildings = VisibleEnemyIds(isBuilding: true);
            foreach (var building in _match.Buildings)
            {
                if (!building.IsAlive || building.OwnerId == _localPlayerId || !visibleBuildings.Contains(building.Id))
                {
                    continue;
                }

                Consider(SelectablePickKind.EnemyBuilding, null, building, null, BuildingScreenHit(building, screen), 1f);
            }
        }

        foreach (var node in _match.Nodes)
        {
            Consider(SelectablePickKind.ResourceNode, null, null, node, ResourceNodeScreenHit(node, screen), 0.88f);
        }

        return pick;
    }

    private RightClickScreenPick PickRightClickTargetAtScreen(Vector2 screen, bool hasWorkers)
    {
        var pick = RightClickScreenPick.None;
        if (_match is null)
        {
            return pick;
        }

        var bestScore = float.PositiveInfinity;
        void Consider(
            RightClickPickKind kind,
            MatchUnit? unit,
            MatchBuilding? building,
            MatchDestructible? destructible,
            ResourceNode? node,
            EntityScreenHit hit,
            float bias)
        {
            if (hit.Distance > hit.Threshold)
            {
                return;
            }

            var score = hit.Distance / hit.Threshold * bias;
            if (score < bestScore)
            {
                bestScore = score;
                pick = new RightClickScreenPick(kind, unit, building, destructible, node);
            }
        }

        if (_lastObservation is not null)
        {
            var visibleUnits = VisibleEnemyIds(isBuilding: false);
            foreach (var unit in _match.Units)
            {
                if (!unit.IsAlive || unit.OwnerId == _localPlayerId || !visibleUnits.Contains(unit.Id))
                {
                    continue;
                }

                Consider(RightClickPickKind.EnemyUnit, unit, null, null, null, UnitScreenHit(unit, screen), 0.80f);
            }

            var visibleBuildings = VisibleEnemyIds(isBuilding: true);
            foreach (var building in _match.Buildings)
            {
                if (!building.IsAlive || building.OwnerId == _localPlayerId || !visibleBuildings.Contains(building.Id))
                {
                    continue;
                }

                Consider(RightClickPickKind.EnemyBuilding, null, building, null, null, BuildingScreenHit(building, screen), 1.0f);
            }
        }

        foreach (var destructible in _match.Destructibles)
        {
            if (!destructible.IsAlive || !IsPositionVisibleToViewer(destructible.Position))
            {
                continue;
            }

            Consider(
                RightClickPickKind.Destructible,
                null,
                null,
                destructible,
                null,
                DestructibleScreenHit(destructible, screen),
                0.95f);
        }

        if (hasWorkers)
        {
            foreach (var building in _match.Buildings)
            {
                if (!building.IsAlive || building.OwnerId != _localPlayerId || building.IsComplete)
                {
                    continue;
                }

                Consider(
                    RightClickPickKind.ResumeBuild,
                    null,
                    building,
                    null,
                    null,
                    BuildingScreenHit(building, screen),
                    0.84f);
            }

            foreach (var node in _match.Nodes)
            {
                if (node.ExtractorBuildingId is int extractorId &&
                    _match.Buildings.Any(building =>
                        building.Id == extractorId &&
                        building.IsAlive &&
                        building.OwnerId == _localPlayerId &&
                        !building.IsComplete))
                {
                    continue;
                }

                Consider(
                    RightClickPickKind.Gather,
                    null,
                    null,
                    null,
                    node,
                    ResourceNodeScreenHit(node, screen),
                    0.90f);
            }
        }

        return pick;
    }

    private MatchUnit? HitOwnUnitAtScreen(Vector2 screen)
    {
        if (_match is null)
        {
            return null;
        }

        MatchUnit? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive || unit.OwnerId != _localPlayerId || unit.IsEcho)
            {
                continue;
            }

            var hit = UnitScreenHit(unit, screen);
            if (hit.Distance <= hit.Threshold && hit.Distance < bestDistance)
            {
                bestDistance = hit.Distance;
                best = unit;
            }
        }

        return best;
    }

    private MatchBuilding? HitOwnBuildingAtScreen(Vector2 screen)
    {
        if (_match is null)
        {
            return null;
        }

        MatchBuilding? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || building.OwnerId != _localPlayerId)
            {
                continue;
            }

            var hit = BuildingScreenHit(building, screen);
            if (hit.Distance <= hit.Threshold && hit.Distance < bestDistance)
            {
                bestDistance = hit.Distance;
                best = building;
            }
        }

        return best;
    }

    private MatchUnit? HitVisibleEnemyUnitAtScreen(Vector2 screen)
    {
        if (_match is null || _lastObservation is null)
        {
            return null;
        }

        var visibleIds = VisibleEnemyIds(isBuilding: false);
        MatchUnit? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive || unit.OwnerId == _localPlayerId || !visibleIds.Contains(unit.Id))
            {
                continue;
            }

            var hit = UnitScreenHit(unit, screen);
            if (hit.Distance <= hit.Threshold && hit.Distance < bestDistance)
            {
                bestDistance = hit.Distance;
                best = unit;
            }
        }

        return best;
    }

    private MatchBuilding? HitVisibleEnemyBuildingAtScreen(Vector2 screen)
    {
        if (_match is null || _lastObservation is null)
        {
            return null;
        }

        var visibleIds = VisibleEnemyIds(isBuilding: true);
        MatchBuilding? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || building.OwnerId == _localPlayerId || !visibleIds.Contains(building.Id))
            {
                continue;
            }

            var hit = BuildingScreenHit(building, screen);
            if (hit.Distance <= hit.Threshold && hit.Distance < bestDistance)
            {
                bestDistance = hit.Distance;
                best = building;
            }
        }

        return best;
    }

    private int? HitVisibleEnemyAtScreen(Vector2 screen)
    {
        if (_match is null || _lastObservation is null)
        {
            return null;
        }

        int? bestId = null;
        var bestScore = float.PositiveInfinity;
        var visibleUnits = VisibleEnemyIds(isBuilding: false);
        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive || unit.OwnerId == _localPlayerId || !visibleUnits.Contains(unit.Id))
            {
                continue;
            }

            var hit = UnitScreenHit(unit, screen);
            if (hit.Distance > hit.Threshold)
            {
                continue;
            }

            var score = hit.Distance / hit.Threshold * 0.82f;
            if (score < bestScore)
            {
                bestScore = score;
                bestId = unit.Id;
            }
        }

        var visibleBuildings = VisibleEnemyIds(isBuilding: true);
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || building.OwnerId == _localPlayerId || !visibleBuildings.Contains(building.Id))
            {
                continue;
            }

            var hit = BuildingScreenHit(building, screen);
            if (hit.Distance > hit.Threshold)
            {
                continue;
            }

            var score = hit.Distance / hit.Threshold * 1.0f;
            if (score < bestScore)
            {
                bestScore = score;
                bestId = building.Id;
            }
        }

        return bestId;
    }

    private float UnitHeadTopHeight(MatchUnit unit)
    {
        if (_world is not null)
        {
            return _world.UnitHeadTopHeight(unit);
        }

        return unit.Definition.MovementClass switch
        {
            MovementClass.Air => 0.62f + 1.05f,
            MovementClass.Hover => 0.20f + 0.85f,
            MovementClass.Aquatic => 0.50f,
            MovementClass.Wading => 1.10f,
            _ => 1.25f
        };
    }

    private float UnitGroundRadius(MatchUnit unit)
    {
        if (_world is not null)
        {
            return _world.UnitGroundRadius(unit);
        }

        return MathF.Max(unit.Definition.Radius * 1.15f, unit.Definition.Radius * 1.45f * 1.05f) + 0.04f;
    }

    private float BuildingTopHeight(MatchBuilding building)
    {
        if (_world is not null)
        {
            return _world.BuildingTopHeight(building);
        }

        return BuildingVisualHeight(building.Definition.Role) + 0.75f;
    }

    private float BuildingGroundRadius(MatchBuilding building)
    {
        if (_world is not null)
        {
            return _world.BuildingGroundRadius(building);
        }

        return building.Radius * 1.18f + 0.05f;
    }

    private static float BuildingVisualHeight(BuildingRole role) => role switch
    {
        BuildingRole.Headquarters => 0.85f,
        BuildingRole.Production => 0.62f,
        BuildingRole.Supply => 0.38f,
        BuildingRole.Hearthtap => 0.48f,
        _ => 0.50f
    };

    private ResourceNode? HitResourceNodeAtScreen(Vector2 screen)
    {
        if (_match is null)
        {
            return null;
        }

        ResourceNode? best = null;
        var bestDistance = float.PositiveInfinity;
        foreach (var node in _match.Nodes)
        {
            var hit = ResourceNodeScreenHit(node, screen);
            if (hit.Distance <= hit.Threshold && hit.Distance < bestDistance)
            {
                bestDistance = hit.Distance;
                best = node;
            }
        }

        return best;
    }

    private bool TryScreenToWorld(Vector2 screen, out Vec2 world)
    {
        if (_match is null || !IsBattlefieldScreenPoint(screen))
        {
            world = Vec2.Zero;
            return false;
        }

        if (_world is not null && _world.TryScreenToTerrain(screen, out world))
        {
            return true;
        }

        world = new Vec2(
            _cameraCenter.X + (screen.X - MapViewCenter.X) / _cellSize,
            _cameraCenter.Y + (screen.Y - MapViewCenter.Y) / _cellSize);
        return true;
    }

    private Rect2 MapRect() => MapViewRect;

    private Vector2 WorldToScreen(Vec2 world, float height = 0f)
    {
        if (_world is not null)
        {
            return _world.WorldToScreen(world, height);
        }

        return MapViewCenter + new Vector2(
            (world.X - _cameraCenter.X) * _cellSize,
            (world.Y - _cameraCenter.Y) * _cellSize);
    }

    private bool IsPositionVisibleToViewer(Vec2 position) =>
        _aiOnlyMatch || (_match is not null && _match.IsPositionVisibleTo(0, position));

    private bool IsEnemyVisibleToViewer(int entityId, bool isBuilding)
    {
        if (_aiOnlyMatch && _match is not null)
        {
            return isBuilding
                ? _match.Buildings.Any(building =>
                    building.Id == entityId && building.IsAlive && building.OwnerId != _localPlayerId)
                : _match.Units.Any(unit =>
                    unit.Id == entityId && unit.IsAlive && unit.OwnerId != _localPlayerId);
        }

        return _lastObservation?.VisibleEnemies.Any(enemy =>
            enemy.EntityId == entityId && enemy.IsBuilding == isBuilding) == true;
    }

    private HashSet<int> VisibleEnemyIds(bool isBuilding)
    {
        if (_match is not null &&
            ReferenceEquals(_visibleEnemyMatch, _match) &&
            ReferenceEquals(_visibleEnemyObservation, _lastObservation))
        {
            return isBuilding ? _visibleEnemyBuildingsScratch : _visibleEnemyUnitsScratch;
        }

        _visibleEnemyMatch = _match;
        _visibleEnemyObservation = _lastObservation;
        _visibleEnemyUnitsScratch.Clear();
        _visibleEnemyBuildingsScratch.Clear();
        if (_match is null || _lastObservation is null)
        {
            return isBuilding ? _visibleEnemyBuildingsScratch : _visibleEnemyUnitsScratch;
        }

        if (_aiOnlyMatch)
        {
            foreach (var unit in _match.Units)
            {
                if (unit.IsAlive && unit.OwnerId != _localPlayerId)
                {
                    _visibleEnemyUnitsScratch.Add(unit.Id);
                }
            }

            foreach (var building in _match.Buildings)
            {
                if (building.IsAlive && building.OwnerId != _localPlayerId)
                {
                    _visibleEnemyBuildingsScratch.Add(building.Id);
                }
            }
        }
        else
        {
            foreach (var enemy in _lastObservation.VisibleEnemies)
            {
                if (enemy.IsBuilding)
                {
                    _visibleEnemyBuildingsScratch.Add(enemy.EntityId);
                }
                else
                {
                    _visibleEnemyUnitsScratch.Add(enemy.EntityId);
                }
            }
        }

        return isBuilding ? _visibleEnemyBuildingsScratch : _visibleEnemyUnitsScratch;
    }

    private static Color ColorForPlayer(int playerId) =>
        PlayerPalette[Math.Abs(playerId) % PlayerPalette.Length];

    private static bool IsOnScreen(Vector2 point, float margin = 0f) =>
        point.X >= MapViewRect.Position.X - margin &&
        point.Y >= MapViewRect.Position.Y - margin &&
        point.X <= MapViewRect.End.X + margin &&
        point.Y <= MapViewRect.End.Y + margin;

    private static string BiomeDisplayName(string? biomeId) => biomeId switch
    {
        "bloom" => "Bloom",
        "mire" => "Mire",
        "ember" => "Ember",
        _ => "none"
    };

    private static Color BiomeColor(string? biomeId) => biomeId switch
    {
        "bloom" => new Color("9fe870"),
        "mire" => new Color("6fd6c8"),
        "ember" => new Color("ff9b54"),
        _ => new Color("7ed69a")
    };

    private void ShowStatus(string message, double seconds = 3.0)
    {
        _statusMessage = message;
        _statusTimer = seconds;
    }

    private void LogCommandEvent(string message, bool isError = true)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _commandLog.Add(new CommandLogEntry(
            _match?.Tick ?? 0,
            TimeSpan.FromSeconds((_match?.Tick ?? 0) / (float)Math.Max(1, _match?.Catalog.TickRate ?? 20)),
            message,
            isError));
        if (_commandLog.Count > CommandLogMaxEntries)
        {
            _commandLog.RemoveRange(0, _commandLog.Count - CommandLogMaxEntries);
        }

        if (isError)
        {
            _commandLogAutoPeekUntilMs = Time.GetTicksMsec() + 3200;
        }
    }

    private void ShowErrorStatus(string message, double seconds = 2.5)
    {
        LogCommandEvent(message, isError: true);
        ShowStatus(message, seconds);
    }

    private void BuildHudButtons()
    {
        _buttons.Clear();
        _commandCardMode = false;
        _commandCardSlot = 0;
        _cardCommands.Clear();
        _commandCardTotal = 0;
        _commandCardPageCount = 1;
        _commandCardPrevRect = default;
        _commandCardNextRect = default;
        if (_match is null || _content is null)
        {
            return;
        }

        var context = string.Join(",", _selectedUnitIds.OrderBy(id => id)) +
                      "|" + (_selectedBuildingId?.ToString() ?? string.Empty) +
                      "|" + string.Join(",", _selectedBuildingIds.OrderBy(id => id)) +
                      "|" + (_selectedNodeId?.ToString() ?? string.Empty) +
                      "|" + (_selectedEnemyUnitId?.ToString() ?? string.Empty) +
                      "|" + (_selectedEnemyBuildingId?.ToString() ?? string.Empty) +
                      "|" + (_pendingAbilityId ?? string.Empty) +
                      "|" + (_pendingBuildTypeId ?? string.Empty) +
                      "|" + (_pendingSurvey ? "1" : "0") +
                      "|" + (_pendingDecampBuildingId?.ToString() ?? string.Empty) +
                      "|" + (_pendingIntegrateCasterId?.ToString() ?? string.Empty) +
                      "|" + (_pendingWarpUnitTypeId ?? string.Empty) +
                      "|" + (_attackMovePending ? "1" : "0") +
                      "|" + (_patrolPending ? "1" : "0");
        if (!string.Equals(context, _commandCardContext, StringComparison.Ordinal))
        {
            _commandCardContext = context;
            _commandCardPage = 0;
        }

        if (_isEditorPlaytest)
        {
            AddButton(
                new Rect2(12, 10, 200, 30),
                "RETURN TO EDITOR (Esc)",
                ReturnToEditorFromPlaytest,
                highlighted: true,
                tooltip: "Return to the Map Editor with your session and undo history intact (Esc).");
        }
        else
        {
            AddButton(
                new Rect2(12, 10, 104, 30),
                "Menu (Esc)",
                OpenGameMenu,
                tooltip: "Open the game menu — Resume, Save, Load, Surrender, Return to Main (Esc / M).");
        }

        var speedButtonX = _isEditorPlaytest ? 220f : 122f;
        AddButton(
            new Rect2(speedButtonX, 10, 94, 30),
            $"Speed x{_speedMultiplier}",
            () =>
            {
                _speedMultiplier = _speedMultiplier switch { 1 => 2, 2 => 4, _ => 1 };
                ShowStatus($"Game speed x{_speedMultiplier}.", 1.5);
            },
            tooltip: "Cycle game speed 1x / 2x / 4x ([ / ]).");
        AddButton(
            new Rect2(speedButtonX + 100f, 10, 152, 30),
            _aiOnlyMatch
                ? _autoPlayPlayer0 ? "AI vs AI: ON" : "Manual (Tab)"
                : _autoPlayPlayer0 ? "Watch AI: ON" : "Watch AI (Tab)",
            () =>
            {
                _autoPlayPlayer0 = !_autoPlayPlayer0;
                _pendingBuildTypeId = null;
                _attackMovePending = false;
                var raceName = _library is null ? _humanRaceId : _library.Catalog.GetRace(_humanRaceId).Name;
                ShowStatus(
                    _autoPlayPlayer0
                        ? _aiOnlyMatch
                            ? "AI vs AI: all commanders are bots."
                            : "Auto-play ON: AI controls all slots."
                        : $"Auto-play OFF: you control {raceName}.",
                    2.0);
            },
            tooltip: "Toggle AI control of your slot (Tab).");

        if (_match.IsSandbox)
        {
            AddButton(
                new Rect2(12, 82, 190, 26),
                "Sandbox: +1000 Loam",
                () =>
                {
                    SubmitLocalCommand(new SandboxGrantCommand(_localPlayerId, 1000, 0));
                    _audio?.PlaySfx("confirm");
                    ShowStatus("Sandbox granted 1000 Loam.", 1.5);
                });
            AddButton(
                new Rect2(208, 82, 190, 26),
                "Sandbox: +500 Lumen",
                () =>
                {
                    SubmitLocalCommand(new SandboxGrantCommand(_localPlayerId, 0, 500));
                    _audio?.PlaySfx("confirm");
                    ShowStatus("Sandbox granted 500 Lumen.", 1.5);
                });
        }

        _commandCardMode = true;
        _commandCardSlot = 0;
        var selectedUnits = SelectedUnitsAlive();
        var actionY = 264f;
        if (selectedUnits.Length > 0)
        {
            AddButton(
                new Rect2(10, actionY, 94, 24),
                _attackMovePending ? "Attack (armed)" : "Attack (A)",
                BeginAttackMoveMode,
                highlighted: _attackMovePending,
                tooltip: "Attack (A) - left-click an enemy to attack it, or the ground to attack-move. Units also auto-acquire enemies in range.");
            AddButton(
                new Rect2(108, actionY, 94, 24),
                "Stop (S)",
                IssueStopOrder,
                tooltip: "Stop (S) - halt current movement and clear active orders.");
            AddButton(
                new Rect2(10, actionY + 26f, 94, 24),
                "Hold (H)",
                IssueHoldPosition,
                tooltip: "Hold (H) - stay in place and fire at enemies in range.");
            AddButton(
                new Rect2(108, actionY + 26f, 94, 24),
                _patrolPending ? "Patrol (armed)" : "Patrol (P)",
                BeginPatrolMode,
                highlighted: _patrolPending,
                tooltip: "Patrol (P) - left-click a destination to patrol between the current position and that point.");
            actionY += 58f;
        }

        if (_selectedBuildingId is int buildingId &&
            _match.Buildings.FirstOrDefault(building =>
                building.Id == buildingId && building.IsAlive && building.OwnerId == _localPlayerId) is { } selected)
        {
            var observedSelectedBuilding = _lastObservation?.OwnBuildings
                .FirstOrDefault(candidate => candidate.BuildingId == selected.Id);
            if (selected.IsComplete && observedSelectedBuilding is not null)
            {
                var queuedUnitIds = observedSelectedBuilding.QueueUnitTypeIds ?? Array.Empty<string>();
                var queuedResearchIds = observedSelectedBuilding.ResearchQueueUpgradeIds ?? Array.Empty<string>();
                if (queuedUnitIds.Count > 0)
                {
                    var lastUnitId = queuedUnitIds[queuedUnitIds.Count - 1];
                    var queuedUnitName = _content.Catalog.GetUnit(lastUnitId).Name;
                    var queueCount = queuedUnitIds.Count;
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        $"Cancel {queuedUnitName} ({queueCount} queued)",
                        () =>
                        {
                            SubmitLocalCommand(new CancelTrainingCommand(_localPlayerId, selected.Id));
                            _audio?.PlaySfx("confirm");
                            ShowStatus($"Cancelled {queuedUnitName}; refunded.", 1.5);
                        });
                    actionY += 26f;
                }

                if (queuedResearchIds.Count > 0)
                {
                    var lastUpgradeId = queuedResearchIds[queuedResearchIds.Count - 1];
                    var queuedUpgradeName = _content.Catalog.GetUpgrade(lastUpgradeId).Name;
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        $"Cancel research: {queuedUpgradeName}",
                        () =>
                        {
                            SubmitLocalCommand(new CancelResearchCommand(_localPlayerId, selected.Id));
                            _audio?.PlaySfx("confirm");
                            ShowStatus($"Cancelled research {queuedUpgradeName}; refunded.", 1.5);
                        });
                    actionY += 26f;
                }
            }

            if (!selected.IsComplete)
            {
                AddButton(
                    new Rect2(10, actionY, 192, 24),
                    "Cancel Construction (Del)",
                    () =>
                    {
                        SubmitLocalCommand(new CancelBuildCommand(_localPlayerId, selected.Id));
                        _audio?.PlaySfx("confirm");
                        ShowStatus($"Cancelled construction of {selected.Definition.Name}; 75% refunded.", 1.8);
                    },
                    true,
                    tooltip: "Cancel this incomplete construction for a 75% Loam/Lumen refund (Delete). Restores a consumed Choir Forager and frees a bound Hearthwell.");
                actionY += 26f;
            }

            if (!selected.IsComplete && !HasActiveBuilder(selected))
            {
                var canResume = FindNearestResumeWorker(selected.Position) is not null;
                AddButton(
                    new Rect2(10, actionY, 192, 24),
                    "Resume Construction",
                    () =>
                    {
                        var worker = FindNearestResumeWorker(selected.Position);
                        if (worker is null)
                        {
                            ShowStatus("No worker available to resume construction.", 1.5);
                            return;
                        }

                        SubmitLocalCommand(new ResumeBuildCommand(_localPlayerId, new[] { worker.Id }, selected.Id));
                        _audio?.PlaySfx("build");
                        ShowTargetHint(
                            selected.Position,
                            BuildingTopHeight(selected),
                            BuildingGroundRadius(selected),
                            $"RESUME  {selected.Definition.Name}",
                            new Color("e6b85c"));
                        ShowStatus($"Resuming construction: {selected.Definition.Name}.", 1.5);
                    },
                    canResume,
                    "No worker available to resume construction.",
                    tooltip: "Send the nearest worker to resume construction. You can also select workers and right-click the unfinished building.");
                actionY += 26f;
            }

            if (_humanRaceId == "unwritten" &&
                (!selected.IsComplete || selected.QueueCount > 0 || selected.ResearchQueueCount > 0) &&
                _match.Players.FirstOrDefault(player => player.Id == _localPlayerId) is { } advancePlayer)
            {
                var locked = advancePlayer.AdvanceLockTicks > 0;
                var lockSeconds = (int)MathF.Ceiling(advancePlayer.AdvanceLockTicks / (float)_match.Catalog.TickRate);
                AddButton(
                    new Rect2(10, actionY, 192, 24),
                    locked ? $"Advance locked ({lockSeconds}s)" : "Advance (25% Debt)",
                    () =>
                    {
                        SubmitLocalCommand(new AdvanceCommand(_localPlayerId, selected.Id));
                        _audio?.PlaySfx("ability");
                        _world?.SpawnPulse(selected.Position, new Color("9fe8ff"), MathF.Max(1.4f, selected.Radius * 1.5f), 0.5f);
                        ShowStatus("Advance invoked - surcharge due as public Debt in 60s.", 2.0);
                    },
                    !locked,
                    "Advance is locked by a recent Correction.");
                actionY += 26f;
            }

            if (selected.IsComplete)
            {
                if (selected.Definition.Role == BuildingRole.Headquarters)
                {
                    AddTrainButton(ref actionY, selected, _content.Catalog.GetUnit(_content.Catalog.GetRace(_humanRaceId).WorkerUnitId));
                }
                else if (selected.Definition.Role == BuildingRole.Production)
                {
                    foreach (var unitId in selected.Definition.Trains)
                    {
                        AddTrainButton(ref actionY, selected, _content.Catalog.GetUnit(unitId));
                    }
                }

                if (selected.IsRelocating)
                {
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        "Encamp Here",
                        () =>
                        {
                            SubmitLocalCommand(new EncampBuildingCommand(_localPlayerId, selected.Id));
                            _audio?.PlaySfx("confirm");
                            ShowStatus("Encamping.", 1.5);
                        },
                        true);
                    actionY += 26f;
                }
                else if (selected.Definition.CanDecamp &&
                         selected.QueueCount == 0 &&
                         selected.ResearchQueueCount == 0 &&
                         (selected.AddonId is null || selected.AddonComplete))
                {
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        "Decamp / Relocate",
                        () =>
                        {
                            _pendingDecampBuildingId = selected.Id;
                            _pendingBuildTypeId = null;
                            _attackMovePending = false;
                            _patrolPending = false;
                            _pendingSurvey = false;                            _pendingWarpUnitTypeId = null;                            _pendingIntegrateCasterId = null;
                            _pendingAbilityCasterId = null;
                            _pendingAbilityId = null;
                            ShowStatus("Decamp: left-click destination land. (Esc cancels)");
                        },
                        true);
                    actionY += 26f;
                }

                foreach (var upgradeId in selected.Definition.Researches)
                {
                    AddResearchButton(ref actionY, selected, _content.Catalog.GetUpgrade(upgradeId));
                }

                if (selected.AddonId is null)
                {
                    foreach (var addonId in selected.Definition.Addons)
                    {
                        AddAddonButton(ref actionY, selected, _content.Catalog.GetAddon(addonId));
                    }
                }

                if (selected.Definition.Role == BuildingRole.Headquarters &&
                    _humanRaceId == "earthans" &&
                    _match.Players.FirstOrDefault(player => player.Id == _localPlayerId) is { } humanPlayer)
                {
                    foreach (var edict in new[]
                             {
                                 ("mountain", "Mountain"),
                                 ("river", "River"),
                                 ("hearth", "Hearth")
                             })
                    {
                        var active = humanPlayer.EdictId == edict.Item1;
                        var onCooldown = humanPlayer.EdictCooldownTicks > 0;
                        AddButton(
                            new Rect2(10, actionY, 192, 24),
                            active ? $"Edict: {edict.Item2} (active)" : $"Edict: {edict.Item2}",
                            () =>
                            {
                                SubmitLocalCommand(new SetEdictCommand(_localPlayerId, edict.Item1));
                                _audio?.PlaySfx("confirm");
                                ShowStatus($"Edict set: {edict.Item2}.", 1.5);
                            },
                            !active && !onCooldown,
                            active ? "Edict already active." : "Edict switch on cooldown.",
                            tooltip: TooltipForEdict(edict.Item1, active, humanPlayer.EdictCooldownTicks));
                        actionY += 26f;
                    }

                    var bannersReady = humanPlayer.CallBannersCooldownTicks <= 0;
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        bannersReady ? "Call the Banners" : "Banners (cooldown)",
                        () =>
                        {
                            SubmitLocalCommand(new CallBannersCommand(_localPlayerId));
                            _audio?.PlaySfx("standard");
                            ShowStatus("Call the Banners!", 1.5);
                        },
                        bannersReady,
                        "Call the Banners is on cooldown.",
                        tooltip: TooltipForCallBanners(humanPlayer.CallBannersCooldownTicks));
                    actionY += 26f;

                    var censusReady = humanPlayer.CensusCooldownTicks <= 0 &&
                                      _lastObservation is not null &&
                                      _lastObservation.Economy.Loam >= 50 &&
                                      _lastObservation.Economy.SupplyUsed < _lastObservation.Economy.SupplyCap;
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        humanPlayer.CensusCooldownTicks <= 0 ? "Census (50)" : "Census (cooldown)",
                        () =>
                        {
                            SubmitLocalCommand(new CensusCommand(_localPlayerId));
                            _audio?.PlaySfx("confirm");
                            ShowStatus("Census: temporary Artisan summoned.", 1.5);
                        },
                        censusReady,
                        humanPlayer.CensusCooldownTicks > 0
                            ? "Census is on cooldown."
                            : "Need 50 Loam and free supply.",
                        tooltip: TooltipForCensus(humanPlayer.CensusCooldownTicks));
                    actionY += 26f;

                    var surveyReady = humanPlayer.SurveyCooldownTicks <= 0;
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        surveyReady ? "Survey (click map)" : "Survey (cooldown)",
                        () =>
                        {
                            _pendingSurvey = true;
                            _pendingBuildTypeId = null;
                            _attackMovePending = false;
                            _patrolPending = false;
                            _pendingDecampBuildingId = null;
                            _pendingWarpUnitTypeId = null;
                            _pendingIntegrateCasterId = null;
                            _pendingAbilityCasterId = null;
                            _pendingAbilityId = null;
                            ShowStatus("Survey: left-click a point to scan. (Esc cancels)");
                        },
                        surveyReady,
                        "Survey is on cooldown.",
                        tooltip: TooltipForSurvey(humanPlayer.SurveyCooldownTicks));
                    actionY += 26f;
                }

                if (selected.Definition.Role == BuildingRole.Headquarters &&
                    _humanRaceId == "choir" &&
                    _lastObservation is not null &&
                    _match.Players.FirstOrDefault(player => player.Id == _localPlayerId) is { } choirPlayer)
                {
                    var choirEconomy = _lastObservation.Economy;
                    foreach (var hatchUnit in _content.Catalog.Units.Values
                                 .Where(unit => unit.RaceId == "choir" && unit.Hatchable)
                                 .OrderBy(unit => unit.Id, StringComparer.Ordinal))
                    {
                        var rosterAllowed = IsRosterItemAllowed("units", hatchUnit.Id);
                        var canHatch = rosterAllowed &&
                                       choirEconomy.SeedCharges > 0 &&
                                       choirEconomy.Loam >= hatchUnit.Loam &&
                                       choirEconomy.Lumen >= hatchUnit.Lumen &&
                                       choirEconomy.SupplyUsed + hatchUnit.Supply <= choirEconomy.SupplyCap;
                        var label = choirEconomy.SeedCharges > 0
                            ? $"Hatch {hatchUnit.Name} (seed {hatchUnit.Loam}/{hatchUnit.Lumen})"
                            : $"Hatch {hatchUnit.Name} (no seed)";
                        AddButton(
                            new Rect2(10, actionY, 192, 24),
                            label,
                            () =>
                            {
                                SubmitLocalCommand(new HatchBroodCommand(_localPlayerId, hatchUnit.Id));
                                _audio?.PlaySfx("trained");
                                ShowStatus($"Hatching {hatchUnit.Name}.", 1.5);
                            },
                            canHatch,
                            !rosterAllowed
                                ? "Not available in this mission."
                                : choirEconomy.SeedCharges <= 0
                                    ? "No Seed charges ready - wait for the Hearthroot or train Choristers."
                                    : $"Need resources or supply for {hatchUnit.Name}.");
                        actionY += 26f;
                    }
                }

                if (selected.Definition.Id == "choir.hearttree" &&
                    _humanRaceId == "choir" &&
                    _lastObservation is not null &&
                    _match.Players.FirstOrDefault(player => player.Id == _localPlayerId) is { } successionPlayer)
                {
                    var choirEconomy = _lastObservation.Economy;
                    var successionCost = _match.GetSuccessionCost(0);
                    var transitioning = successionPlayer.PendingSuccessionBiomeId is not null;
                    foreach (var biome in new[] { "bloom", "mire", "ember" })
                    {
                        var active = successionPlayer.SuccessionBiomeId == biome;
                        var pending = successionPlayer.PendingSuccessionBiomeId == biome;
                        var display = BiomeDisplayName(biome);
                        var ready = !active && !transitioning && choirEconomy.Biomass >= successionCost;
                        var label = active
                            ? $"Canopy: {display} (active)"
                            : pending
                                ? $"Canopy: {display} (taking root)"
                                : $"Succession: {display} ({successionCost} Biomass)";
                        AddButton(
                            new Rect2(10, actionY, 192, 24),
                            label,
                            () =>
                            {
                                SubmitLocalCommand(new SetSuccessionCommand(_localPlayerId, biome));
                                _audio?.PlaySfx("ability");
                                _world?.SpawnPulse(
                                    selected.Position,
                                    BiomeColor(biome),
                                    selected.Definition.CanopyRadius > 0f ? selected.Definition.CanopyRadius : 4f,
                                    0.9f);
                                ShowStatus($"Succession: {display} is taking root.", 1.5);
                            },
                            ready,
                            active
                                ? "This biome is already active."
                                : transitioning
                                    ? "A Succession transition is already underway."
                                    : $"Need {successionCost} Biomass.");
                        actionY += 26f;
                    }
                }

                if (selected.Definition.Id == "rorgh.procession_gate" &&
                    _humanRaceId == "rorgh" &&
                    _lastObservation is not null &&
                    _match.Players.FirstOrDefault(player => player.Id == _localPlayerId) is { } warpPlayer)
                {
                    var warpEconomy = _lastObservation.Economy;
                    foreach (var warpUnit in _content.Catalog.Units.Values
                                 .Where(unit => unit.RaceId == "rorgh" && unit.Warpable)
                                 .OrderBy(unit => unit.Id, StringComparer.Ordinal))
                    {
                        var rosterAllowed = IsRosterItemAllowed("units", warpUnit.Id);
                        var warpReady = rosterAllowed &&
                                        warpPlayer.WarpCooldownTicks <= 0 &&
                                        warpEconomy.Loam >= warpUnit.Loam &&
                                        warpEconomy.Lumen >= warpUnit.Lumen &&
                                        warpEconomy.SupplyUsed + warpUnit.Supply <= warpEconomy.SupplyCap;
                        var warpLabel = warpPlayer.WarpCooldownTicks > 0
                            ? $"Warp {warpUnit.Name} ({MathF.Ceiling(warpPlayer.WarpCooldownTicks / (float)_match.Catalog.TickRate)}s)"
                            : $"Warp {warpUnit.Name} ({warpUnit.Loam}/{warpUnit.Lumen})";
                        AddButton(
                            new Rect2(10, actionY, 192, 24),
                            warpLabel,
                            () =>
                            {
                                _pendingWarpUnitTypeId = warpUnit.Id;
                                _pendingBuildTypeId = null;
                                _attackMovePending = false;
                                _patrolPending = false;
                                _pendingSurvey = false;
                                _pendingDecampBuildingId = null;
                                _pendingIntegrateCasterId = null;
                                _pendingAbilityCasterId = null;
                                _pendingAbilityId = null;
                                ShowStatus($"Warp {warpUnit.Name}: left-click inside a Procession field. (Esc cancels)");
                            },
                            warpReady,
                            !rosterAllowed
                                ? "Not available in this mission."
                                : warpPlayer.WarpCooldownTicks > 0
                                    ? "Warp-in is recharging."
                                    : $"Need resources or supply for {warpUnit.Name}.");
                        actionY += 26f;
                    }
                }

                if (selected.Definition.Id == "unwritten.palimpsest_hall" &&
                    _humanRaceId == "unwritten" &&
                    _lastObservation is not null &&
                    _match.Players.FirstOrDefault(player => player.Id == _localPlayerId) is { } revisionPlayer)
                {
                    var revisionCooldown = revisionPlayer.RevisionCooldownTicks;
                    var revisionReady = revisionCooldown <= 0 && revisionPlayer.Insight >= 5;
                    var revisionLabel = revisionCooldown > 0
                        ? $"Revision ({MathF.Ceiling(revisionCooldown / (float)_match.Catalog.TickRate)}s)"
                        : "Revision (5 Insight)";
                    AddButton(
                        new Rect2(10, actionY, 192, 24),
                        revisionLabel,
                        () =>
                        {
                            SubmitLocalCommand(new RevisionCommand(_localPlayerId, selected.Id));
                            _audio?.PlaySfx("revision");
                            _world?.SpawnPulse(
                                selected.Position,
                                new Color("8fe6ff"),
                                selected.Definition.FrameRadius > 0f ? selected.Definition.FrameRadius : 7f,
                                0.9f);
                            ShowStatus("Revision: local 2s rewind invoked.", 1.8);
                        },
                        revisionReady,
                        revisionCooldown > 0
                            ? "Revision is recharging."
                            : "Need 5 Insight to invoke Revision.",
                        tooltip: "Revision - spend 5 Insight to rewind own Unwritten units near this Palimpsest Hall to where they were 2 seconds ago (30s cooldown).");
                    actionY += 26f;
                }
            }
        }

        if (SelectedWorkerIdsAlive().Length > 0 && _pendingBuildTypeId is null && !_attackMovePending && !_patrolPending)
        {
            foreach (var building in _content.Catalog.GetBuildingsForRace(_humanRaceId))
            {
                var economy = _lastObservation?.Economy;
                var rosterAllowed = IsRosterItemAllowed("buildings", building.Id);
                var affordable = economy is not null &&
                                 rosterAllowed &&
                                 economy.Loam >= building.Loam &&
                                 economy.Lumen >= building.Lumen;
                var missingPrerequisite = building.RequiresBuildingId is string requiredBuilding &&
                    !_match.Buildings.Any(candidate =>
                        candidate.OwnerId == _localPlayerId &&
                        candidate.IsAlive &&
                        candidate.IsComplete &&
                        candidate.TypeId == requiredBuilding);
                AddButton(
                    new Rect2(10, actionY, 192, 28),
                    $"Build {building.Name} ({building.Loam})",
                    () => BeginBuild(building.Id),
                    affordable && !missingPrerequisite,
                    !rosterAllowed
                        ? "Not available in this mission."
                        : missingPrerequisite
                            ? $"Requires completed {_content.Catalog.GetBuilding(building.RequiresBuildingId!).Name}."
                            : affordable ? null : $"Not enough Loam for {building.Name}.",
                    tooltip: rosterAllowed ? TooltipForBuilding(building) : TooltipForBuilding(building) + "\nLOCKED: Not available in this mission.",
                    iconGameId: building.Id);
                actionY += 32f;
            }
        }

        var abilityIds = selectedUnits
            .Select(id => _match.Units.FirstOrDefault(unit => unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId))
            .Where(unit => unit is not null)
            .SelectMany(unit => unit!.Definition.Abilities)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        foreach (var abilityId in abilityIds)
        {
            var ability = _content.Catalog.GetAbility(abilityId);
            var casters = selectedUnits
                .Select(id => _match.Units.FirstOrDefault(unit =>
                    unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId &&
                    unit.Definition.Abilities.Contains(abilityId, StringComparer.Ordinal)))
                .Where(unit => unit is not null)
                .Select(unit => unit!)
                .ToArray();
            var readyCaster = casters.FirstOrDefault(unit => unit.GetAbilityCooldownRemaining(abilityId) == 0);
            var minCooldown = casters.Length == 0
                ? 0
                : casters.Min(unit => unit.GetAbilityCooldownRemaining(abilityId));
            var seconds = (int)MathF.Ceiling(minCooldown / (float)_match.Catalog.TickRate);
            var label = readyCaster is not null ? ability.Name : $"{ability.Name} ({seconds}s)";
            AddButton(
                new Rect2(10, actionY, 192, 28),
                label,
                () =>
                {
                    var caster = casters.FirstOrDefault(unit => unit.IsAlive && unit.GetAbilityCooldownRemaining(abilityId) == 0);
                    if (caster is not null)
                    {
                        TryStartAbility(caster, ability);
                    }
                    else
                    {
                        ShowStatus($"{ability.Name} is on cooldown.", 1.5);
                    }
                },
                readyCaster is not null,
                readyCaster is null ? $"{ability.Name} is on cooldown." : null,
                tooltip: TooltipForAbility(ability, minCooldown),
                progress: readyCaster is null && ability.CooldownTicks > 0
                    ? 1f - Math.Clamp(minCooldown / (float)ability.CooldownTicks, 0f, 1f)
                    : -1f,
                iconGameId: ability.Id);
            actionY += 32f;
        }

        foreach (var morph in _content.Catalog.Morphs.Values
                     .Where(candidate => candidate.RaceId == _humanRaceId)
                     .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var candidates = selectedUnits
                .Select(id => _match.Units.FirstOrDefault(unit =>
                    unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId && unit.TypeId == morph.FromUnitId))
                .Where(unit => unit is not null)
                .Select(unit => unit!)
                .ToArray();
            if (candidates.Length == 0)
            {
                continue;
            }

            var economy = _lastObservation?.Economy;
            var rosterAllowed = IsRosterItemAllowed("units", morph.ToUnitId) || IsRosterItemAllowed("upgrades", morph.Id);
            var affordable = economy is not null &&
                             rosterAllowed &&
                             economy.Loam >= morph.Loam &&
                             economy.Lumen >= morph.Lumen &&
                             (morph.RequiresUpgradeId is null || _match.HasUpgrade(0, morph.RequiresUpgradeId));
            AddButton(
                new Rect2(10, actionY, 192, 28),
                $"Morph: {morph.Name} ({morph.Loam}/{morph.Lumen})",
                () =>
                {
                    var candidate = candidates.FirstOrDefault(unit =>
                        unit.IsAlive && unit.Order != UnitOrderKind.Morph);
                    if (candidate is not null)
                    {
                        SubmitLocalCommand(new MorphUnitCommand(_localPlayerId, candidate.Id, morph.Id));
                        _audio?.PlaySfx("morph");
                        ShowStatus($"Morphing: {morph.Name}.", 1.5);
                    }
                    else
                    {
                        ShowStatus("Unit is already morphing.", 1.5);
                    }
                },
                affordable,
                !rosterAllowed
                    ? "Not available in this mission."
                    : $"Not enough resources or prerequisites for {morph.Name}.");
            actionY += 32f;
        }

        var standardGuard = selectedUnits
            .Select(id => _match.Units.FirstOrDefault(unit =>
                unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId && unit.TypeId == "earthans.banner_guard"))
            .Where(unit => unit is not null)
            .Select(unit => unit!)
            .OrderBy(unit => unit.StandardCooldownTicks)
            .ThenBy(unit => unit.Id)
            .FirstOrDefault();
        if (standardGuard is not null)
        {
            var standardReady = standardGuard.StandardCooldownTicks <= 0 &&
                                !_match.Standards.Any(standard =>
                                    standard.IsAlive && standard.SourceUnitId == standardGuard.Id);
            var seconds = (int)MathF.Ceiling(standardGuard.StandardCooldownTicks / (float)_match.Catalog.TickRate);
            AddButton(
                new Rect2(10, actionY, 192, 28),
                standardReady ? "Plant Standard" : $"Standard ({seconds}s)",
                () =>
                {
                    SubmitLocalCommand(new PlantStandardCommand(_localPlayerId, standardGuard.Id));
                    _audio?.PlaySfx("standard");
                    _world?.SpawnPulse(standardGuard.Body.Position, new Color("d9b45a"), 4f, 0.7f);
                    ShowStatus("Standard planted.", 1.5);
                },
                standardReady,
                "Standard cooldown or standard already active.");
            actionY += 32f;
        }

        var integrateCaster = selectedUnits
            .Select(id => _match.Units.FirstOrDefault(unit =>
                unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId &&
                unit.TypeId is "rorgh.cantor" or "rorgh.shepherd"))
            .Where(unit => unit is not null)
            .Select(unit => unit!)
            .OrderBy(unit => unit.Id)
            .FirstOrDefault();
        if (integrateCaster is not null)
        {
            AddButton(
                new Rect2(10, actionY, 192, 28),
                "Integrate (Welcomed enemy)",
                () =>
                {
                    _pendingIntegrateCasterId = integrateCaster.Id;
                    _pendingBuildTypeId = null;
                    _attackMovePending = false;
                    _patrolPending = false;
                    _pendingSurvey = false;
                    _pendingDecampBuildingId = null;
                    _pendingWarpUnitTypeId = null;
                    _pendingAbilityCasterId = null;
                    _pendingAbilityId = null;
                    ShowStatus("Integration: left-click a weakened Welcomed non-Massive enemy unit. (Esc cancels)");
                });
            actionY += 32f;
        }

        var dualityUnit = selectedUnits
            .Select(id => _match.Units.FirstOrDefault(unit =>
                unit.Id == id && unit.IsAlive && unit.OwnerId == _localPlayerId &&
                !unit.IsEcho && unit.Definition.RaceId == "unwritten" && !unit.Definition.IsWorker))
            .Where(unit => unit is not null)
            .Select(unit => unit!)
            .OrderBy(unit => _match.GetEcho(unit) is null ? 1 : 0)
            .ThenBy(unit => unit.Id)
            .FirstOrDefault();
        if (dualityUnit is not null && _match.GetEcho(dualityUnit) is { } dualityEcho)
        {
            var transposeReady = dualityUnit.TransposeCooldownTicks <= 0;
            var transposeSeconds = (int)MathF.Ceiling(dualityUnit.TransposeCooldownTicks / (float)_match.Catalog.TickRate);
            AddButton(
                new Rect2(10, actionY, 192, 28),
                transposeReady ? "Transpose Echo" : $"Transpose ({transposeSeconds}s)",
                () =>
                {
                    SubmitLocalCommand(new TransposeEchoCommand(_localPlayerId, dualityUnit.Id));
                    _audio?.PlaySfx("ability");
                    _world?.SpawnPulse(dualityUnit.Body.Position, new Color("9fe8ff"), 1.6f, 0.45f);
                    _world?.SpawnPulse(dualityEcho.Body.Position, new Color("ffb4a8"), 1.6f, 0.45f);
                    ShowStatus("Transpose: Actual and Echo swapped positions.", 1.5);
                },
                transposeReady,
                "Transpose is on cooldown.");
            actionY += 32f;
            AddButton(
                new Rect2(10, actionY, 192, 28),
                "Consolidate Echo",
                () =>
                {
                    SubmitLocalCommand(new ConsolidateEchoCommand(_localPlayerId, dualityUnit.Id));
                    _audio?.PlaySfx("confirm");
                    _world?.SpawnPulse(dualityUnit.Body.Position, new Color("ffe08a"), 2.2f, 0.6f);
                    ShowStatus("Consolidated: Echo merged for heal and attack surge.", 1.5);
                });
            actionY += 32f;
        }

        if (dualityUnit is not null)
        {
            var readingA = dualityUnit.Reading == UnitReading.A;
            var readingLabel = readingA ? "Reading: Draft (A)" : "Reading: Margin (B)";
            var nextLabel = readingA ? "Margin (B)" : "Draft (A)";
            var readingReady = _match.CanSwapReading(0, dualityUnit);
            AddButton(
                new Rect2(10, actionY, 192, 28),
                readingLabel,
                () =>
                {
                    SubmitLocalCommand(new SwapReadingCommand(_localPlayerId, dualityUnit.Id));
                    _audio?.PlaySfx("ability");
                    _world?.SpawnPulse(dualityUnit.Body.Position, new Color("e7dcc0"), 1.4f, 0.45f);
                    ShowStatus($"Reading swapped to {nextLabel}.", 1.5);
                },
                readingReady,
                "Readings can only be swapped out of combat and off cooldown.",
                tooltip: "Readings A/B - Draft (A) is the baseline loadout; Margin (B) grants +2 attack and +1 vision at -1 armor. Swap only out of combat (4s).");
            actionY += 32f;
        }

        FlushCommandCard();
    }

    private void FlushCommandCard()
    {
        if (!_commandCardMode)
        {
            return;
        }

        var perPage = BattleHudView.CommandGridColumns * BattleHudView.CommandGridRows;
        _commandCardTotal = _cardCommands.Count;
        _commandCardPageCount = Math.Max(1, (_commandCardTotal + perPage - 1) / perPage);
        _commandCardPage = Math.Clamp(_commandCardPage, 0, _commandCardPageCount - 1);
        var start = _commandCardPage * perPage;
        for (var slot = 0; slot < perPage && start + slot < _cardCommands.Count; slot++)
        {
            var command = _cardCommands[start + slot];
            _buttons.Add(new HudButton(
                BattleHudView.CommandCellRect(slot),
                command.Label,
                command.OnPressed,
                command.Enabled,
                command.DisabledHint,
                command.Highlighted,
                command.Tooltip,
                command.Progress,
                command.IconGameId,
                command.Badge));
        }
    }

    private void AddTrainButton(ref float y, MatchBuilding building, UnitDefinition unit)
    {
        var economy = _lastObservation?.Economy;
        var rosterAllowed = IsRosterItemAllowed("units", unit.Id);
        var hasRequirement = HasUnitRequirement(unit);
        var affordable = economy is not null &&
                         rosterAllowed &&
                         hasRequirement &&
                         economy.Loam >= unit.Loam &&
                         economy.Lumen >= unit.Lumen &&
                         economy.SupplyUsed + unit.Supply <= economy.SupplyCap;
        var label = $"{unit.Name} ({unit.Loam}/{unit.Lumen})";
        var observedBuilding = _lastObservation?.OwnBuildings
            .FirstOrDefault(candidate => candidate.BuildingId == building.Id);
        var queuedUnits = observedBuilding?.QueueUnitTypeIds;
        var queuedCount = queuedUnits?.Count(id => id == unit.Id) ?? 0;
        var trainingProgress = -1f;
        if (queuedUnits is { Count: > 0 } &&
            queuedUnits[0] == unit.Id &&
            observedBuilding?.QueueRemainingTicks is { Count: > 0 } trainingRemaining)
        {
            trainingProgress = 1f - Math.Clamp(
                trainingRemaining[0] / (float)Math.Max(1, unit.TrainTicks),
                0f,
                1f);
        }

        AddButton(
            new Rect2(10, y, 192, 24),
            label,
            () => TryQueueTrain(building.Id, unit),
            affordable,
            !rosterAllowed
                ? "Not available in this mission."
                : economy is null
                    ? null
                    : !hasRequirement && unit.RequiresUpgradeId is not null && _content is not null
                        ? $"Requires {_content.Catalog.GetUpgrade(unit.RequiresUpgradeId).Name}."
                        : economy.SupplyUsed + unit.Supply > economy.SupplyCap
                            ? "Supply cap reached - build a Supply Depot."
                            : $"Not enough resources for {unit.Name}.",
            highlighted: queuedCount > 0,
            tooltip: rosterAllowed ? TooltipForUnit(unit) : TooltipForUnit(unit) + "\nLOCKED: Not available in this mission.",
            progress: trainingProgress,
            iconGameId: unit.Id,
            badge: queuedCount > 0 ? $"×{queuedCount}" : null);
        y += 26f;
    }

    private void AddResearchButton(ref float y, MatchBuilding building, UpgradeDefinition upgrade)
    {
        var economy = _lastObservation?.Economy;
        var rosterAllowed = IsRosterItemAllowed("upgrades", upgrade.Id);
        var researched = _match is not null && _match.HasUpgrade(0, upgrade.Id);
        var pending = _match is not null && _match.IsUpgradePending(0, upgrade.Id);
        var missingRequirement = upgrade.RequiresUpgradeId is not null &&
                                 _content is not null &&
                                 _match is not null &&
                                 !_match.HasUpgrade(0, upgrade.RequiresUpgradeId);
        var missingAddon = upgrade.RequiredAddonId is not null &&
                           (building.AddonId != upgrade.RequiredAddonId || !building.AddonComplete);
        var affordable = economy is not null &&
                         rosterAllowed &&
                         economy.Loam >= upgrade.Loam &&
                         economy.Lumen >= upgrade.Lumen &&
                         !researched &&
                         !pending &&
                         !missingRequirement &&
                         !missingAddon;
        var label = researched
            ? $"{upgrade.Name} (done)"
            : pending
                ? $"{upgrade.Name} (researching)"
                : $"{upgrade.Name} ({upgrade.Loam}/{upgrade.Lumen})";
        var researchProgress = -1f;
        if (pending)
        {
            var observedBuilding = _lastObservation?.OwnBuildings.FirstOrDefault(candidate => candidate.BuildingId == building.Id);
            var queuedUpgrades = observedBuilding?.ResearchQueueUpgradeIds;
            var remainingTicks = observedBuilding?.ResearchQueueRemainingTicks;
            if (queuedUpgrades is not null && remainingTicks is not null)
            {
                for (var i = 0; i < queuedUpgrades.Count && i < remainingTicks.Count; i++)
                {
                    if (queuedUpgrades[i] == upgrade.Id)
                    {
                        researchProgress = 1f - Math.Clamp(
                            remainingTicks[i] / (float)Math.Max(1, upgrade.ResearchTicks),
                            0f,
                            1f);
                        break;
                    }
                }
            }
        }

        AddButton(
            new Rect2(10, y, 192, 24),
            label,
            () => TryResearch(building.Id, upgrade),
            affordable,
            !rosterAllowed
                ? "Not available in this mission."
                : researched
                    ? "Already researched."
                    : pending
                        ? "Already being researched."
                        : missingRequirement && _content is not null && upgrade.RequiresUpgradeId is not null
                            ? $"Requires {_content.Catalog.GetUpgrade(upgrade.RequiresUpgradeId).Name}."
                            : missingAddon && _content is not null && upgrade.RequiredAddonId is not null
                                ? $"Requires completed {_content.Catalog.GetAddon(upgrade.RequiredAddonId).Name}."
                                : $"Not enough resources for {upgrade.Name}.",
            highlighted: pending,
            tooltip: rosterAllowed ? TooltipForUpgrade(upgrade) : TooltipForUpgrade(upgrade) + "\nLOCKED: Not available in this mission.",
            progress: researchProgress,
            iconGameId: upgrade.Id);
        y += 26f;
    }

    private void TryResearch(int buildingId, UpgradeDefinition upgrade)
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        var economy = _lastObservation.Economy;
        if (upgrade.RequiresUpgradeId is not null && !_match.HasUpgrade(0, upgrade.RequiresUpgradeId))
        {
            var requiredName = _content?.Catalog.GetUpgrade(upgrade.RequiresUpgradeId).Name ?? upgrade.RequiresUpgradeId;
            ShowErrorStatus($"Requires {requiredName} first.", 2.0);
            return;
        }

        var building = _match.Buildings.FirstOrDefault(candidate =>
            candidate.IsAlive && candidate.OwnerId == _localPlayerId && candidate.Id == buildingId);
        if (upgrade.RequiredAddonId is not null &&
            (building is null || building.AddonId != upgrade.RequiredAddonId || !building.AddonComplete))
        {
            var addonName = _content?.Catalog.GetAddon(upgrade.RequiredAddonId).Name ?? upgrade.RequiredAddonId;
            ShowErrorStatus($"Requires completed {addonName} at this building.", 2.0);
            return;
        }

        if (economy.Loam < upgrade.Loam || economy.Lumen < upgrade.Lumen)
        {
            ShowErrorStatus($"Not enough resources for {upgrade.Name} ({upgrade.Loam}/{upgrade.Lumen}).", 2.0);
            return;
        }

        SubmitLocalCommand(new ResearchUpgradeCommand(_localPlayerId, buildingId, upgrade.Id));
        _audio?.PlaySfx("research");
        ShowStatus($"Researching {upgrade.Name}.", 1.5);
    }

    private void AddAddonButton(ref float y, MatchBuilding building, AddonDefinition addon)
    {
        var economy = _lastObservation?.Economy;
        var rosterAllowed = IsRosterItemAllowed("addons", addon.Id);
        var affordable = economy is not null &&
                         rosterAllowed &&
                         economy.Loam >= addon.Loam &&
                         economy.Lumen >= addon.Lumen;
        var buildingAddon = building.AddonId == addon.Id && !building.AddonComplete;
        var addonProgress = buildingAddon
            ? Math.Clamp(building.AddonProgressTicks / (float)Math.Max(1, addon.BuildTicks), 0f, 1f)
            : -1f;
        AddButton(
            new Rect2(10, y, 192, 24),
            $"{addon.Name} ({addon.Loam}/{addon.Lumen})",
            () =>
            {
                SubmitLocalCommand(new BuildAddonCommand(_localPlayerId, building.Id, addon.Id));
                _audio?.PlaySfx("build");
                ShowStatus($"Building add-on: {addon.Name}.", 1.5);
            },
            affordable && !buildingAddon && building.AddonId is null,
            !rosterAllowed
                ? "Not available in this mission."
                : buildingAddon
                    ? $"Building {addon.Name}: {addonProgress * 100f:0}%."
                    : building.AddonId is not null
                        ? "This building already has an add-on."
                        : $"Not enough resources for {addon.Name}.",
            highlighted: buildingAddon,
            tooltip: rosterAllowed ? TooltipForAddon(addon) : TooltipForAddon(addon) + "\nLOCKED: Not available in this mission.",
            progress: addonProgress,
            iconGameId: addon.Id,
            badge: buildingAddon ? $"{addonProgress * 100f:0}%" : null);
        y += 26f;
    }

    private string FormatHotkeyTooltipSeconds(int ticks) =>
        $"{(ticks / (float)Math.Max(1, _match?.Catalog.TickRate ?? 20)):0.#}s";

    private string TooltipForBuilding(BuildingDefinition building)
    {
        var lines = new List<string>
        {
            $"{building.Name} - {building.Role}",
            $"Cost: {building.Loam} Loam / {building.Lumen} Lumen | Build: {FormatHotkeyTooltipSeconds(building.BuildTicks)}",
            $"HP {building.MaxHp} | Armor {building.Armor} | Vision {building.Vision:0.#}"
        };
        if (building.RequiresBuildingId is not null && _content is not null)
        {
            lines.Add("Requires completed: " + _content.Catalog.GetBuilding(building.RequiresBuildingId).Name);
        }

        if (building.SupplyProvided > 0)
        {
            lines.Add($"Supply: +{building.SupplyProvided}");
        }

        if (building.DropOff)
        {
            lines.Add("Drop-off point for Loam and Lumen.");
        }

        if (building.Role == BuildingRole.Headquarters)
        {
            lines.Add("Expansion base: build additional headquarters to extend supply, drop-off, and worker production.");
        }

        if (building.Trains.Count > 0 && _content is not null)
        {
            lines.Add("Trains: " + string.Join(", ", building.Trains.Select(id => _content.Catalog.GetUnit(id).Name)));
        }

        if (building.Researches.Count > 0 && _content is not null)
        {
            lines.Add("Researches: " + string.Join(", ", building.Researches.Select(id => _content.Catalog.GetUpgrade(id).Name)));
        }

        if (building.Addons.Count > 0 && _content is not null)
        {
            lines.Add("Add-ons: " + string.Join(", ", building.Addons.Select(id => _content.Catalog.GetAddon(id).Name)));
        }

        if (building.AuraRadius > 0f)
        {
            var auraParts = new List<string>();
            if (building.AuraArmorBonus != 0) auraParts.Add($"+{building.AuraArmorBonus} armor");
            if (building.AuraAttackBonus != 0) auraParts.Add($"+{building.AuraAttackBonus} attack");
            if (building.AuraVisionBonus > 0.0) auraParts.Add($"+{building.AuraVisionBonus:0.#} vision");
            if (auraParts.Count == 0) auraParts.Add("support aura");
            lines.Add($"Aura: {building.AuraName} (radius {building.AuraRadius:0.#}, {string.Join(", ", auraParts)})");
        }

        if (building.CanopyRadius > 0f)
        {
            lines.Add($"Canopy radius: {building.CanopyRadius:0.#}");
        }

        if (building.ProcessionRadius > 0f)
        {
            lines.Add($"Procession field radius: {building.ProcessionRadius:0.#}");
        }

        if (building.FrameRadius > 0f)
        {
            lines.Add($"Palimpsest Frame radius: {building.FrameRadius:0.#}");
        }

        return string.Join("\n", lines);
    }

    private string TooltipForUnit(UnitDefinition unit)
    {
        var lines = new List<string>
        {
            $"{unit.Name} - {unit.Role}",
            $"Cost: {unit.Loam} Loam / {unit.Lumen} Lumen | Supply {unit.Supply} | Train {FormatHotkeyTooltipSeconds(unit.TrainTicks)}",
            $"HP {unit.MaxHp} | Attack {unit.AttackDamage} | Armor {unit.Armor} | Range {unit.AttackRange:0.#}",
            $"Movement: {unit.MovementClass} | Vision {unit.Vision:0.#} | Speed {unit.Speed:0.#}"
        };
        if (unit.Shields > 0)
        {
            lines.Add($"Shields: {unit.Shields}");
        }

        if (unit.Abilities.Count > 0 && _content is not null)
        {
            lines.Add("Abilities: " + string.Join(", ", unit.Abilities.Select(id => _content.Catalog.GetAbility(id).Name)));
        }

        if (unit.RequiresUpgradeId is not null && _content is not null)
        {
            lines.Add("Requires: " + _content.Catalog.GetUpgrade(unit.RequiresUpgradeId).Name);
        }

        if (!string.IsNullOrWhiteSpace(unit.WaterTraits.Summary))
        {
            lines.Add($"Water: {unit.WaterTraits.Summary}");
        }

        if (unit.RaceId == "unwritten" && !unit.IsWorker)
        {
            lines.Add("Readings: A Draft (baseline) / B Margin (+2 attack, +1 vision, -1 armor); swap out of combat.");
        }

        return string.Join("\n", lines);
    }

    private string TooltipForUpgrade(UpgradeDefinition upgrade)
    {
        var lines = new List<string>
        {
            $"{upgrade.Name} - {upgrade.Description}",
            $"Cost: {upgrade.Loam} Loam / {upgrade.Lumen} Lumen | Research: {FormatHotkeyTooltipSeconds(upgrade.ResearchTicks)}"
        };
        if (upgrade.RequiresUpgradeId is not null && _content is not null)
        {
            lines.Add("Requires: " + _content.Catalog.GetUpgrade(upgrade.RequiresUpgradeId).Name);
        }

        if (upgrade.RequiredAddonId is not null && _content is not null)
        {
            lines.Add("Requires add-on: " + _content.Catalog.GetAddon(upgrade.RequiredAddonId).Name);
        }

        return string.Join("\n", lines);
    }

    private static string TooltipForAbility(AbilityDefinition ability, int cooldownRemaining)
    {
        var lines = new List<string>
        {
            $"{ability.Name} - {ability.Description}",
            $"Cooldown: {ability.CooldownTicks / 20f:0.#}s | Range: {ability.Range:0.#} | Amount: {ability.Amount}",
            $"Target: {ability.TargetMode} | Effect: {ability.Effect}"
        };
        if (cooldownRemaining > 0)
        {
            lines.Add($"On cooldown: {cooldownRemaining / 20f:0.#}s remaining");
        }

        return string.Join("\n", lines);
    }

    private static string TooltipForEdict(string edictId, bool active, int cooldownTicks)
    {
        var (name, effect) = edictId switch
        {
            "mountain" => ("Mountain", "+1 armor for all Earthans units and structures."),
            "river" => ("River", "+15% movement speed for Earthans units and +15% faster Decamp relocation."),
            _ => ("Hearth", "Earthans workers harvest 1 tick faster per resource unit.")
        };
        var lines = new List<string>
        {
            $"Great Edict: {name} - {effect}",
            "Keep one Great Edict active at the Chancery; switching Edicts starts a 10s cooldown (Court Mandate: 5s)."
        };
        if (active)
        {
            lines.Add("Active now.");
        }
        if (cooldownTicks > 0)
        {
            lines.Add($"Switch cooldown: {cooldownTicks / 20f:0.#}s remaining.");
        }

        return string.Join("\n", lines);
    }

    private static string TooltipForCallBanners(int cooldownTicks)
    {
        var lines = new List<string>
        {
            "Call the Banners - turns up to 8 own Artisans into Militia for 25s (+8 attack, +1 armor, +1 vision, +15% speed).",
            "Cooldown: 60s."
        };
        if (cooldownTicks > 0)
        {
            lines.Add($"Ready in {cooldownTicks / 20f:0.#}s.");
        }

        return string.Join("\n", lines);
    }

    private static string TooltipForCensus(int cooldownTicks)
    {
        var lines = new List<string>
        {
            "Census - spend 50 Loam to summon a temporary Artisan for 25s; requires free supply.",
            "Cooldown: 40s (Court Mandate: 30s)."
        };
        if (cooldownTicks > 0)
        {
            lines.Add($"Ready in {cooldownTicks / 20f:0.#}s.");
        }

        return string.Join("\n", lines);
    }

    private static string TooltipForSurvey(int cooldownTicks)
    {
        var lines = new List<string>
        {
            "Survey - reveal a 6-tile radius around the target point for 5s.",
            "Cooldown: 20s (Court Mandate: 10s)."
        };
        if (cooldownTicks > 0)
        {
            lines.Add($"Ready in {cooldownTicks / 20f:0.#}s.");
        }

        return string.Join("\n", lines);
    }

    private static string TooltipForAddon(AddonDefinition addon) =>
        $"{addon.Name} - {addon.Description}\nCost: {addon.Loam} Loam / {addon.Lumen} Lumen | Build: {addon.BuildTicks / 20f:0.#}s";

    private bool HasUnitRequirement(UnitDefinition unit) =>
        unit.RequiresUpgradeId is null ||
        (_match is not null && _match.HasUpgrade(0, unit.RequiresUpgradeId));

    private bool HasActiveBuilder(MatchBuilding building) =>
        _match is not null &&
        _match.Units.Any(unit =>
            unit.IsAlive &&
            unit.OwnerId == _localPlayerId &&
            unit.Order == UnitOrderKind.Build &&
            unit.BuildTargetBuildingId == building.Id);

    private MatchUnit? FindNearestResumeWorker(Vec2 position)
    {
        if (_match is null)
        {
            return null;
        }

        return _match.Units
            .Where(unit =>
                unit.IsAlive &&
                unit.OwnerId == _localPlayerId &&
                !unit.IsEcho &&
                unit.Definition.IsWorker)
            .OrderBy(unit => unit.Order switch
            {
                UnitOrderKind.Idle => 0,
                UnitOrderKind.Gather => 1,
                _ => 2
            })
            .ThenBy(unit => Vec2.DistanceSquared(unit.Body.Position, position))
            .ThenBy(unit => unit.Id)
            .FirstOrDefault();
    }

    private void AddButton(
        Rect2 rect,
        string label,
        Action onPressed,
        bool enabled = true,
        string? disabledHint = null,
        bool highlighted = false,
        string? tooltip = null,
        float progress = -1f,
        string? iconGameId = null,
        string? badge = null)
    {
        Action wrapped = () =>
        {
            _audio?.PlaySfx("click");
            onPressed();
        };
        if (_commandCardMode)
        {
            _commandCardSlot++;
            _cardCommands.Add(new CardCommand(
                label,
                wrapped,
                enabled,
                disabledHint,
                highlighted,
                tooltip,
                progress,
                iconGameId,
                badge));
            return;
        }

        _buttons.Add(new HudButton(
            rect,
            label,
            wrapped,
            enabled,
            disabledHint,
            highlighted,
            tooltip,
            progress,
            iconGameId,
            badge));
    }

    private void DrawRallyOverlays()
    {
        if (_match is null || _selectedBuildingId is not int buildingId)
        {
            return;
        }

        var building = _match.Buildings.FirstOrDefault(candidate =>
            candidate.Id == buildingId &&
            candidate.IsAlive &&
            candidate.OwnerId == _localPlayerId);
        if (building?.RallyPoint is not Vec2 rally)
        {
            return;
        }

        var start = WorldToScreen(building.Position, BuildingTopHeight(building));
        var end = WorldToScreen(rally, 0.05f);
        if (!IsOnScreen(start, 48f) && !IsOnScreen(end, 48f))
        {
            return;
        }

        DrawLine(start, end, new Color(FriendlyAccent, 0.55f), 1.5f, true);
        DrawCircle(end, 5f, new Color(FriendlyAccent, 0.85f));
        DrawArc(end, 9f, 0f, MathF.Tau, 24, FriendlyAccent, 2f);
        var poleTop = end + new Vector2(0f, -14f);
        DrawLine(end, poleTop, FriendlyAccent, 2f);
        DrawColoredPolygon(
            new[] { poleTop, poleTop + new Vector2(11f, 3f), poleTop + new Vector2(0f, 7f) },
            FriendlyAccent);
    }

    private void DrawBuildingOverlays()
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        var visibleIds = VisibleEnemyIds(isBuilding: true);
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive ||
                (_match.ArePlayersHostile(_localPlayerId, building.OwnerId) && !visibleIds.Contains(building.Id)) ||
                !IsReplayPerspectiveVisible(building.OwnerId, building.Position))
            {
                continue;
            }

            var selected = building.OwnerId == _localPlayerId
                ? _selectedBuildingIds.Contains(building.Id)
                : _selectedEnemyBuildingId == building.Id;
            var progress = building.IsComplete
                ? 1f
                : building.BuildTicksRequired <= 0
                    ? 0f
                    : Math.Clamp((float)building.BuildProgressTicks / building.BuildTicksRequired, 0f, 1f);
            var groundRadius = BuildingGroundRadius(building);
            var fullTopHeight = BuildingTopHeight(building);
            var topHeight = building.IsComplete
                ? fullTopHeight
                : MathF.Max(0.35f, fullTopHeight * MathF.Max(0.22f, 0.25f + 0.75f * progress));
            var top = WorldToScreen(building.Position, topHeight);
            var groundCenter = WorldToScreen(building.Position, 0.02f);
            if (!IsOnScreen(groundCenter, groundRadius * _cellSize + 24f) && !IsOnScreen(top, 32f))
            {
                continue;
            }

            if (selected)
            {
                DrawGroundTacticalRing(
                    building.Position,
                    groundRadius,
                    OwnerAccent(building.OwnerId),
                    2.4f);
            }

            var barWidth = Math.Clamp(groundRadius * 2f * _cellSize * 0.62f, 30f, 68f);
            var barTop = top + new Vector2(0f, -10f);
            if (!building.IsComplete)
            {
                var barPos = barTop + new Vector2(-barWidth / 2f, 0f);
                var buildColor = OwnerAccent(building.OwnerId).Lightened(0.06f);
                DrawRect(new Rect2(barPos, new Vector2(barWidth, 5f)), new Color(0f, 0f, 0f, 0.72f));
                DrawRect(new Rect2(barPos, new Vector2(barWidth * progress, 5f)), buildColor);
                var constructionLabel = building.OwnerId == _localPlayerId && !HasActiveBuilder(building)
                    ? $"{building.Definition.Name} {progress * 100f:0}% (paused)"
                    : $"{building.Definition.Name} {progress * 100f:0}%";
                DrawCenteredText(
                    new Vector2(barTop.X, barPos.Y - 4f),
                    constructionLabel,
                    10,
                    buildColor.Lightened(0.12f));
            }
            else
            {
                if (building.Hp < building.MaxHp || selected)
                {
                    DrawHealthBar(barTop, barWidth, building.Hp, building.MaxHp);
                }

                if (building.OwnerId == _localPlayerId &&
                    _lastObservation?.OwnBuildings.FirstOrDefault(candidate => candidate.BuildingId == building.Id) is { } observedBuilding)
                {
                    string? activity = null;
                    var activityProgress = 0f;
                    var activityColor = new Color("8fe6ff");
                    if (!building.IsRelocating && building.AddonId is string addonId && !building.AddonComplete)
                    {
                        var addon = _content!.Catalog.GetAddon(addonId);
                        activityProgress = Math.Clamp(building.AddonProgressTicks / (float)Math.Max(1, addon.BuildTicks), 0f, 1f);
                        activity = $"Add-on {addon.Name} {activityProgress * 100f:0}%";
                        activityColor = new Color("e6b85c");
                    }
                    else if (observedBuilding.QueueUnitTypeIds is { Count: > 0 } queuedUnits)
                    {
                        var frontUnit = _content!.Catalog.GetUnit(queuedUnits[0]);
                        if (observedBuilding.QueueRemainingTicks is { Count: > 0 } unitRemaining)
                        {
                            activityProgress = 1f - Math.Clamp(
                                unitRemaining[0] / (float)Math.Max(1, frontUnit.TrainTicks),
                                0f,
                                1f);
                        }

                        activity = queuedUnits.Count > 1
                            ? $"Training {frontUnit.Name} {activityProgress * 100f:0}% (+{queuedUnits.Count - 1})"
                            : $"Training {frontUnit.Name} {activityProgress * 100f:0}%";
                    }
                    else if (observedBuilding.ResearchQueueUpgradeIds is { Count: > 0 } queuedUpgrades)
                    {
                        var frontUpgrade = _content!.Catalog.GetUpgrade(queuedUpgrades[0]);
                        if (observedBuilding.ResearchQueueRemainingTicks is { Count: > 0 } researchRemaining)
                        {
                            activityProgress = 1f - Math.Clamp(
                                researchRemaining[0] / (float)Math.Max(1, frontUpgrade.ResearchTicks),
                                0f,
                                1f);
                        }

                        activity = $"Research {frontUpgrade.Name} {activityProgress * 100f:0}%";
                    }

                    if (activity is not null)
                    {
                        var activityWidth = MathF.Max(barWidth, 44f);
                        var activityPos = barTop + new Vector2(-activityWidth / 2f, -12f);
                        DrawRect(new Rect2(activityPos, new Vector2(activityWidth, 4f)), new Color(0f, 0f, 0f, 0.68f));
                        DrawRect(new Rect2(activityPos, new Vector2(activityWidth * activityProgress, 4f)), activityColor);
                        DrawCenteredText(
                            new Vector2(barTop.X, activityPos.Y - 4f),
                            activity,
                            10,
                            activityColor.Lightened(0.15f));
                    }
                }
            }
        }

        foreach (var destructible in _match.Destructibles)
        {
            if (!destructible.IsAlive || destructible.Hp >= destructible.MaxHp)
            {
                continue;
            }

            if (_replayPlayer is not null && !IsPositionVisibleToViewer(destructible.Position))
            {
                continue;
            }

            var top = WorldToScreen(destructible.Position, destructible.Radius * 1.25f + 0.18f);
            var ground = WorldToScreen(destructible.Position, 0.02f);
            if (!IsOnScreen(top, 18f) && !IsOnScreen(ground, destructible.Radius * _cellSize + 24f))
            {
                continue;
            }

            DrawGroundTacticalRing(
                destructible.Position,
                destructible.Radius * 1.12f + 0.04f,
                new Color("ff8d7e"),
                2f);
            DrawHealthBar(
                top,
                Math.Clamp(destructible.Radius * _cellSize * 1.4f, 20f, 40f),
                destructible.Hp,
                destructible.MaxHp);
        }
    }

    private void DrawGroundTacticalRing(
        Vec2 worldPosition,
        float worldRadius,
        Color color,
        float width = 2.4f,
        float? groundHeight = null)
    {
        if (worldRadius <= 0.01f)
        {
            return;
        }

        var height = groundHeight ?? (_world?.TerrainHeightAtPosition(worldPosition) ?? 0f);
        Vector2 Project(Vec2 world)
        {
            return _world is not null
                ? _world.ProjectWorldToScreen(world, height, 0.01f)
                : WorldToScreen(world, 0.01f);
        }

        const int segments = 32;
        var outline = new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            var offset = new Vec2(MathF.Cos(angle) * worldRadius, MathF.Sin(angle) * worldRadius);
            outline[i] = Project(worldPosition + offset);
        }

        DrawColoredPolygon(outline, new Color(color, 0.10f));

        var outlineClosed = new Vector2[segments + 1];
        Array.Copy(outline, outlineClosed, segments);
        outlineClosed[segments] = outline[0];
        DrawPolyline(outlineClosed, color, width);

        var innerRadius = worldRadius * 0.94f;
        var inner = new Vector2[segments + 1];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            inner[i] = Project(worldPosition + new Vec2(MathF.Cos(angle) * innerRadius, MathF.Sin(angle) * innerRadius));
        }

        inner[segments] = inner[0];
        DrawPolyline(inner, new Color(color, 0.42f), MathF.Max(1f, width * 0.5f));

        const int markerCount = 8;
        var markerLines = new Vector2[markerCount * 2];
        var chevronLines = new Vector2[markerCount * 4];
        for (var i = 0; i < markerCount; i++)
        {
            var angle = MathF.PI * 0.25f + i * MathF.Tau / markerCount;
            var dir = new Vec2(MathF.Cos(angle), MathF.Sin(angle));
            var perp = new Vec2(-dir.Y, dir.X);
            var innerPoint = Project(worldPosition + dir * (worldRadius * 0.86f));
            var outerPoint = Project(worldPosition + dir * (worldRadius * 1.12f));
            markerLines[i * 2] = innerPoint;
            markerLines[i * 2 + 1] = outerPoint;
            var chevronBack = worldPosition + dir * (worldRadius * 0.98f);
            var chevronLeft = Project(chevronBack + perp * (worldRadius * 0.11f));
            var chevronRight = Project(chevronBack - perp * (worldRadius * 0.11f));
            chevronLines[i * 4] = outerPoint;
            chevronLines[i * 4 + 1] = chevronLeft;
            chevronLines[i * 4 + 2] = outerPoint;
            chevronLines[i * 4 + 3] = chevronRight;
        }

        DrawMultiline(markerLines, color, width * 0.85f);
        DrawMultiline(chevronLines, new Color(color, 0.85f), width * 0.7f);
    }

    private void DrawUnitOverlays()
    {
        if (_match is null || _lastObservation is null)
        {
            return;
        }

        if (!ReferenceEquals(_unitOverlayCacheMatch, _match))
        {
            _unitOverlayCacheMatch = _match;
            _overlayUnitGroundCache.Clear();
            _unitOverlayMetricCache.Clear();
        }

        var visibleIds = VisibleEnemyIds(isBuilding: false);
        var replayActive = _replayPlayer is not null;
        var world = _world;
        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive ||
                (_match.ArePlayersHostile(_localPlayerId, unit.OwnerId) && !visibleIds.Contains(unit.Id)) ||
                (replayActive && !IsReplayPerspectiveVisible(unit.OwnerId, unit.Body.Position, unit)))
            {
                continue;
            }

            if (!_unitOverlayMetricCache.TryGetValue(unit.TypeId, out var overlayMetrics))
            {
                overlayMetrics = (UnitGroundRadius(unit), UnitHeadTopHeight(unit));
                _unitOverlayMetricCache[unit.TypeId] = overlayMetrics;
            }

            float unitGround;
            if (_overlayUnitGroundCache.TryGetValue(unit.Id, out var cachedGround) &&
                cachedGround.Position == unit.Body.Position)
            {
                unitGround = cachedGround.Height;
            }
            else
            {
                unitGround = world?.TerrainHeightAtPosition(unit.Body.Position) ?? 0f;
                _overlayUnitGroundCache[unit.Id] = (unit.Body.Position, unitGround);
            }

            Vector2 groundCenter;
            Vector2 headTop;
            if (world is not null)
            {
                groundCenter = world.ProjectWorldToScreen(unit.Body.Position, unitGround, 0.02f);
                headTop = world.ProjectWorldToScreen(unit.Body.Position, unitGround, overlayMetrics.HeadTop);
            }
            else
            {
                groundCenter = WorldToScreen(unit.Body.Position, 0.02f);
                headTop = WorldToScreen(unit.Body.Position, overlayMetrics.HeadTop);
            }

            var groundRadius = overlayMetrics.Radius;
            var ringRadiusPx = MathF.Max(groundRadius * _cellSize, 4.5f);
            if (!IsOnScreen(groundCenter, ringRadiusPx + 12f) && !IsOnScreen(headTop, ringRadiusPx + 18f))
            {
                continue;
            }

            var selected = unit.OwnerId == _localPlayerId
                ? _selectedUnitIds.Contains(unit.Id)
                : _selectedEnemyUnitId == unit.Id;
            if (selected)
            {
                DrawGroundTacticalRing(
                    unit.Body.Position,
                    groundRadius,
                    OwnerAccent(unit.OwnerId),
                    2.4f,
                    unitGround);
            }

            var barWidth = Math.Clamp(groundRadius * 2f * _cellSize * 0.95f, 18f, 44f);
            var barTop = headTop + new Vector2(0f, -8f);
            if (unit.MaxShield > 0)
            {
                DrawShieldBar(barTop - new Vector2(0f, 6f), barWidth, unit.Shield, unit.MaxShield);
            }

            if (unit.Hp < unit.MaxHp || unit.MaxShield > 0 || selected)
            {
                DrawHealthBar(barTop, barWidth, unit.Hp, unit.MaxHp);
            }

            if (unit.Order == UnitOrderKind.Channel && unit.ChannelTotalTicks > 0)
            {
                var progress = 1f - Math.Clamp(unit.ChannelTicksRemaining / (float)unit.ChannelTotalTicks, 0f, 1f);
                var channelColor = new Color("9fe8ff");
                var bodyCenter = world is not null
                    ? world.ProjectWorldToScreen(unit.Body.Position, unitGround, MathF.Max(0.25f, overlayMetrics.HeadTop * 0.5f))
                    : WorldToScreen(unit.Body.Position, MathF.Max(0.25f, overlayMetrics.HeadTop * 0.5f));
                var channelRadius = MathF.Max(ringRadiusPx + 6f, 9f);
                DrawArc(bodyCenter, channelRadius, 0f, MathF.Tau, 24, new Color(channelColor, 0.28f), 1.4f);
                DrawArc(
                    bodyCenter,
                    channelRadius,
                    -MathF.PI / 2f,
                    -MathF.PI / 2f + MathF.Tau * progress,
                    24,
                    channelColor,
                    2.6f);
            }
        }
    }

    private void DrawStandardOverlays()
    {
        if (_match is null)
        {
            return;
        }

        foreach (var standard in _match.Standards)
        {
            if (!standard.IsAlive ||
                (_replayPlayer is null && standard.OwnerId != _localPlayerId && !IsPositionVisibleToViewer(standard.Position)) ||
                !IsReplayPerspectiveVisible(standard.OwnerId, standard.Position))
            {
                continue;
            }

            var center = WorldToScreen(standard.Position, 1.78f);
            var ground = WorldToScreen(standard.Position, 0.02f);
            if (!IsOnScreen(center, 18f) && !IsOnScreen(ground, 24f))
            {
                continue;
            }

            var color = ColorForPlayer(standard.OwnerId);
            DrawGroundTacticalRing(standard.Position, 0.5f, color, 2f);
            var diamond = new[]
            {
                center + new Vector2(0f, -8f),
                center + new Vector2(6f, 0f),
                center + new Vector2(0f, 8f),
                center + new Vector2(-6f, 0f)
            };
            DrawColoredPolygon(diamond, new Color(color, 0.8f));
            DrawPolyline(new[] { diamond[0], diamond[1], diamond[2], diamond[3], diamond[0] }, FriendlyAccent, 1.5f);
            DrawHealthBar(center + new Vector2(0f, -12f), 24f, standard.Hp, standard.MaxHp);
        }
    }

    private void DrawNodeOverlays()
    {
        if (_match is null || _selectedNodeId is not int nodeId)
        {
            return;
        }

        var node = _match.Nodes.FirstOrDefault(candidate => candidate.Id == nodeId);
        if (node is null)
        {
            return;
        }

        var color = node.Remaining > 0 ? FriendlyAccent : new Color("8b93a0");
        var groundRadius = node.Kind == ResourceKind.Loam ? 0.58f : 0.52f;
        DrawGroundTacticalRing(node.Position, groundRadius, color, 2.2f);
        var label = $"{(node.Kind == ResourceKind.Loam ? "Loam" : "Lumen")} {node.Remaining}/{node.InitialAmount}";
        var labelAnchor = WorldToScreen(node.Position, node.Kind == ResourceKind.Loam ? 0.78f : 0.72f);
        DrawCenteredText(labelAnchor, label, 13, color);
    }

    private void DrawProjectileOverlays()
    {
        if (_match is null)
        {
            return;
        }

        var projectileCount = _match.Projectiles.Count;
        if (projectileCount == 0)
        {
            if (_projectileOverlayMultiMesh is not null)
            {
                _projectileOverlayMultiMesh.VisibleInstanceCount = 0;
            }

            return;
        }

        EnsureOverlayDotTexture();
        if (_minimapDotMesh is null || _minimapDotTexture is null)
        {
            return;
        }

        var capacityNeeded = projectileCount * 2;
        if (_projectileOverlayMultiMesh is null || capacityNeeded > _projectileOverlayCapacity)
        {
            _projectileOverlayCapacity = Math.Max(capacityNeeded, Math.Max(64, _projectileOverlayCapacity * 2));
            _projectileOverlayMultiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform2D,
                UseColors = true,
                Mesh = _minimapDotMesh,
                InstanceCount = _projectileOverlayCapacity,
                VisibleInstanceCount = 0
            };
        }

        var slot = 0;
        var world = _world;
        foreach (var projectile in _match.Projectiles)
        {
            if (_replayPlayer is null && projectile.OwnerId != _localPlayerId && !IsPositionVisibleToViewer(projectile.Position))
            {
                continue;
            }

            var center = world is not null
                ? world.ProjectWorldToScreen(
                    projectile.Position,
                    world.TerrainHeightAtPosition(projectile.Position),
                    0.55f)
                : WorldToScreen(projectile.Position, 0.55f);
            if (!IsOnScreen(center, 8f))
            {
                continue;
            }

            var color = ColorForPlayer(projectile.OwnerId);
            _projectileOverlayMultiMesh.SetInstanceTransform2D(slot, new Transform2D(new Vector2(9f, 0f), new Vector2(0f, 9f), center));
            _projectileOverlayMultiMesh.SetInstanceColor(slot, new Color(color, 0.28f));
            slot++;
            _projectileOverlayMultiMesh.SetInstanceTransform2D(slot, new Transform2D(new Vector2(4.4f, 0f), new Vector2(0f, 4.4f), center));
            _projectileOverlayMultiMesh.SetInstanceColor(slot, color.Lightened(0.45f));
            slot++;
        }

        _projectileOverlayMultiMesh.VisibleInstanceCount = slot;
        if (slot > 0)
        {
            DrawSurface.DrawMultimesh(_projectileOverlayMultiMesh, _minimapDotTexture);
        }
    }

    private void DrawHealthBar(Vector2 centerTop, float width, int hp, int maxHp)
    {
        var ratio = maxHp <= 0 ? 0f : Math.Clamp((float)hp / maxHp, 0f, 1f);
        var rect = new Rect2(centerTop - new Vector2(width / 2f, 0f), new Vector2(width, 4f));
        DrawRect(rect, new Color(0f, 0f, 0f, 0.7f));
        var color = ratio > 0.55f ? new Color("65d67a") : ratio > 0.25f ? new Color("f0c353") : new Color("e85a4f");
        DrawRect(new Rect2(rect.Position, new Vector2(width * ratio, 4f)), color);
    }

    private void DrawShieldBar(Vector2 centerTop, float width, int shield, int maxShield)
    {
        var ratio = maxShield <= 0 ? 0f : Math.Clamp((float)shield / maxShield, 0f, 1f);
        var rect = new Rect2(centerTop - new Vector2(width / 2f, 0f), new Vector2(width, 3f));
        DrawRect(rect, new Color(0f, 0f, 0f, 0.65f));
        DrawRect(new Rect2(rect.Position, new Vector2(width * ratio, 3f)), new Color("66d9ff"));
    }

    private void DrawPlacementGhost()
    {
        if (_match is null || _content is null)
        {
            return;
        }

        if (_pendingWarpUnitTypeId is null && _pendingBuildTypeId is null &&
            !_attackMovePending && !_patrolPending && !_pendingSurvey &&
            _pendingDecampBuildingId is null && _pendingIntegrateCasterId is null &&
            _pendingAbilityId is null)
        {
            return;
        }

        if (!TryScreenToWorld(_mousePosition, out var world))
        {
            return;
        }

        if (_pendingWarpUnitTypeId is not null)
        {
            var valid = _match.IsInProcessionField(0, world);
            var color = valid ? new Color("ffe6a3") : new Color("ff8d7e");
            var center = WorldToScreen(world);
            var radius = 0.7f * _cellSize;
            DrawCircle(center, radius, new Color(color, 0.16f));
            DrawArc(center, radius, 0f, MathF.Tau, 28, color, 2f);
            DrawCenteredText(center + new Vector2(0f, -radius - 12f), valid ? "Warp In" : "Needs Procession field", 13, color);
            return;
        }

        if (_pendingBuildTypeId is not null)
        {
            var definition = _content.Catalog.GetBuilding(_pendingBuildTypeId);
            var placement = _match.CheckBuildingPlacement(_localPlayerId, _pendingBuildTypeId, world);
            var center = WorldToScreen(placement.Target);
            var radius = definition.Radius * _cellSize;
            var color = placement.Valid ? new Color("8fe08a") : new Color("ff7568");
            var placementNote = string.Empty;
            if (definition.RequiresCanopy || definition.ConstructionMode is ConstructionMode.WorkerMutate or ConstructionMode.CanopySeed)
            {
                var inCanopy = _match.IsInOwnCanopy(_localPlayerId, placement.Target);
                color = placement.Valid ? (inCanopy ? new Color("8cffb4") : new Color("ffd166")) : new Color("ff7568");
                placementNote = inCanopy ? "Living Canopy rooted" : "Needs Living Canopy";
                DrawPlacementFieldOverlay(placement.Target, FindOwnFieldRadius(CanopyFieldRadius), color, drawGrid: false, "CANOPY");
            }
            else if (definition.RequiresProcessionPower || definition.ConstructionMode == ConstructionMode.AutonomousWarp)
            {
                var inPower = _match.IsInProcessionField(_localPlayerId, placement.Target);
                color = placement.Valid ? (inPower ? new Color("ffe29a") : new Color("ffb347")) : new Color("ff7568");
                placementNote = inPower ? "Procession Grid powered" : "Needs Procession Power";
                DrawPlacementFieldOverlay(placement.Target, FindOwnFieldRadius(ProcessionFieldRadius), color, drawGrid: true, "PROCESSION GRID");
            }
            else if (definition.ConstructionMode is ConstructionMode.EchoDraft or ConstructionMode.FrameRemote)
            {
                var inFrame = _match.IsInOwnFrame(_localPlayerId, placement.Target);
                color = placement.Valid ? (inFrame ? new Color("8fe6ff") : new Color("b8c7d8")) : new Color("ff7568");
                placementNote = inFrame ? "Frame bonus +20% drafting speed" : "Outside Frame · standard drafting";
                DrawPlacementFieldOverlay(placement.Target, FindOwnFieldRadius(FrameFieldRadius), color, drawGrid: true, "PALIMPSEST FRAME");
            }

            DrawCircle(center, radius, new Color(color, 0.18f));
            DrawArc(center, radius, 0f, MathF.Tau, 32, color, 2.5f);
            if (!placement.Valid)
            {
                var cross = radius * 0.55f;
                DrawLine(center - new Vector2(cross, cross), center + new Vector2(cross, cross), color, 2f);
                DrawLine(center + new Vector2(cross, -cross), center - new Vector2(cross, -cross), color, 2f);
            }

            var label = placement.Valid
                ? string.IsNullOrEmpty(placementNote) ? definition.Name : $"{definition.Name} · {placementNote}"
                : $"Blocked: {placement.Reason ?? "cannot place here"}";
            DrawCenteredText(center + new Vector2(0f, -radius - 12f), label, 13, color);
        }
        else if (_attackMovePending || _patrolPending || _pendingSurvey ||
                 _pendingDecampBuildingId is not null || _pendingIntegrateCasterId is not null ||
                 _pendingAbilityId is not null)
        {
            var center = WorldToScreen(world);
            DrawArc(center, 10f, 0f, MathF.Tau, 20, FriendlyAccent, 2f);
            DrawLine(center - new Vector2(14f, 0f), center + new Vector2(14f, 0f), FriendlyAccent, 1.5f);
            DrawLine(center - new Vector2(0f, 14f), center + new Vector2(0f, 14f), FriendlyAccent, 1.5f);
        }
    }

    private float CanopyFieldRadius(BuildingDefinition definition) => definition.CanopyRadius;

    private float ProcessionFieldRadius(BuildingDefinition definition) => definition.ProcessionRadius;

    private float FrameFieldRadius(BuildingDefinition definition) => definition.FrameRadius;

    private float FindOwnFieldRadius(Func<BuildingDefinition, float> selector)
    {
        if (_match is null)
        {
            return 7f;
        }

        var best = 0f;
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive || building.OwnerId != _localPlayerId || !building.IsComplete)
            {
                continue;
            }

            best = MathF.Max(best, selector(building.Definition));
        }

        if (_lastObservation is not null)
        {
            foreach (var field in _lastObservation.OwnProcessionFields ?? Array.Empty<ObservedProcessionField>())
            {
                if (field.OwnerId == _localPlayerId)
                {
                    best = MathF.Max(best, field.Radius);
                }
            }
        }

        return best > 0.5f ? best : 7f;
    }

    private void DrawPlacementFieldOverlay(
        Vec2 target,
        float fieldRadius,
        Color color,
        bool drawGrid,
        string caption)
    {
        var segments = 40;
        var ring = new Vector2[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            var offset = new Vec2(MathF.Cos(angle) * fieldRadius, MathF.Sin(angle) * fieldRadius);
            ring[i] = WorldToScreen(target + offset, 0.02f);
        }

        DrawPolyline(ring, new Color(color, 0.55f), 1.5f);
        if (drawGrid)
        {
            var cell = MathF.Max(1f, MathF.Round(fieldRadius / 4f));
            for (var d = -fieldRadius; d <= fieldRadius + 0.001f; d += cell)
            {
                if (MathF.Abs(d) > fieldRadius)
                {
                    break;
                }

                var half = MathF.Sqrt(MathF.Max(0f, fieldRadius * fieldRadius - d * d));
                DrawLine(
                    WorldToScreen(new Vec2(target.X + d, target.Y - half), 0.02f),
                    WorldToScreen(new Vec2(target.X + d, target.Y + half), 0.02f),
                    new Color(color, 0.18f),
                    1f);
                DrawLine(
                    WorldToScreen(new Vec2(target.X - half, target.Y + d), 0.02f),
                    WorldToScreen(new Vec2(target.X + half, target.Y + d), 0.02f),
                    new Color(color, 0.18f),
                    1f);
            }
        }

        var captionPos = WorldToScreen(new Vec2(target.X, target.Y + fieldRadius), 0.02f);
        DrawCenteredText(captionPos + new Vector2(0f, 12f), caption, 10, new Color(color, 0.82f));
    }

    private void DrawHud()
    {
        if (_match is null || _content is null || _lastObservation is null)
        {
            return;
        }

        var seconds = _match.Tick / (float)_match.Catalog.TickRate;
        var time = TimeSpan.FromSeconds(seconds);
        var speedLabel = _paused ? "PAUSED" : $"x{_speedMultiplier}";
        var aliveCount = _match.Players.Count(player => !player.IsEliminated);
        var raceName = _content.Catalog.GetRace(_humanRaceId).Name;
        var controlTag = _aiOnlyMatch ? (_autoPlayPlayer0 ? "AI vs AI" : "MANUAL") : (_autoPlayPlayer0 ? "AUTO" : "HUMAN");
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(634, 25),
            $"{raceName}  ·  {time:mm\\:ss} {speedLabel} {controlTag} {aliveCount}/{_match.Players.Count}{(_match.IsSandbox ? " EXP" : "")}  ·  F10 Help",
            HorizontalAlignment.Left,
            258,
            11,
            _paused ? FriendlyAccent : MutedText);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(634, 45),
            _statusMessage,
            HorizontalAlignment.Left,
            258,
            10,
            _statusTimer > 0 ? FriendlyAccent : MutedText);

        if (!_gameMenuOpen)
        {
            DrawButtons();
            DrawCommandCardPager();
        }

        if (_showHelpDrawer)
        {
            DrawHelpDrawer();
        }
    }

    private void DrawCommandCardPager()
    {
        _commandCardPrevRect = default;
        _commandCardNextRect = default;
        var perPage = BattleHudView.CommandGridColumns * BattleHudView.CommandGridRows;
        if (_commandCardTotal <= perPage || _commandCardPageCount <= 1)
        {
            return;
        }

        var panel = BattleHudView.CommandPanelRect;
        var y = panel.Position.Y + 4f;
        _commandCardNextRect = new Rect2(panel.End.X - 30f, y, 22f, 16f);
        _commandCardPrevRect = new Rect2(panel.End.X - 100f, y, 22f, 16f);
        var fill = new Color(0.07f, 0.10f, 0.14f, 0.92f);
        var border = new Color("4c5b6b");
        DrawRect(_commandCardPrevRect, fill);
        DrawRect(_commandCardPrevRect, border, false, 1f);
        DrawRect(_commandCardNextRect, fill);
        DrawRect(_commandCardNextRect, border, false, 1f);
        DrawCenteredText(
            _commandCardPrevRect.Position + _commandCardPrevRect.Size / 2f,
            "‹",
            11,
            TextColor);
        DrawCenteredText(
            _commandCardNextRect.Position + _commandCardNextRect.Size / 2f,
            "›",
            11,
            TextColor);
        var middle = (_commandCardPrevRect.End.X + _commandCardNextRect.Position.X) * 0.5f;
        DrawCenteredText(
            new Vector2(middle, y + 11.5f),
            $"{_commandCardPage + 1}/{_commandCardPageCount}",
            10,
            TextColor);
    }

    private void ShowTargetHint(
        Vec2 worldPosition,
        float height,
        float radius,
        string label,
        Color color,
        ulong durationMs = 650)
    {
        _targetHint = new TargetHint(worldPosition, height, radius, label, color, Time.GetTicksMsec(), durationMs);
        _world?.SpawnPulse(
            worldPosition,
            color,
            MathF.Max(0.85f, radius * 1.1f),
            0.32f);
    }

    private void DrawTargetHint()
    {
        if (_targetHint is null)
        {
            return;
        }

        var now = Time.GetTicksMsec();
        var elapsed = now >= _targetHint.StartMs ? now - _targetHint.StartMs : 0;
        if (elapsed >= _targetHint.DurationMs)
        {
            _targetHint = null;
            return;
        }

        var groundCenter = WorldToScreen(_targetHint.Position, 0.02f);
        var labelCenter = WorldToScreen(_targetHint.Position, _targetHint.Height);
        if (!IsOnScreen(groundCenter, 160f) && !IsOnScreen(labelCenter, 160f))
        {
            return;
        }

        var progress = Math.Clamp(elapsed / (float)_targetHint.DurationMs, 0f, 1f);
        var scale = 1.18f - 0.18f * progress;
        var alpha = 1f - progress * progress;
        var color = new Color(_targetHint.Color, alpha);
        var ringRadius = MathF.Max(_targetHint.Radius * 1.12f, 0.34f) * scale;

        const int segments = 32;
        var ring = new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            var offset = new Vec2(MathF.Cos(angle) * ringRadius, MathF.Sin(angle) * ringRadius);
            ring[i] = WorldToScreen(_targetHint.Position + offset, 0.01f);
        }

        DrawColoredPolygon(ring, new Color(_targetHint.Color, alpha * 0.10f));
        var outline = new Vector2[segments + 1];
        Array.Copy(ring, outline, segments);
        outline[segments] = ring[0];
        DrawPolyline(outline, color, 2.8f);

        var innerRadius = ringRadius * 0.88f;
        var inner = new Vector2[segments + 1];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            var offset = new Vec2(MathF.Cos(angle) * innerRadius, MathF.Sin(angle) * innerRadius);
            inner[i] = WorldToScreen(_targetHint.Position + offset, 0.01f);
        }

        inner[segments] = inner[0];
        DrawPolyline(inner, new Color(_targetHint.Color, alpha * 0.46f), 1.2f);
        for (var i = 0; i < 4; i++)
        {
            var angle = MathF.PI * 0.25f + i * MathF.PI * 0.5f;
            var dir = new Vec2(MathF.Cos(angle), MathF.Sin(angle));
            var perp = new Vec2(-dir.Y, dir.X);
            var innerPoint = WorldToScreen(_targetHint.Position + dir * (ringRadius * 0.90f), 0.01f);
            var outerPoint = WorldToScreen(_targetHint.Position + dir * (ringRadius * 1.14f), 0.01f);
            var leftPoint = WorldToScreen(_targetHint.Position + dir * (ringRadius * 1.03f) + perp * (ringRadius * 0.10f), 0.01f);
            var rightPoint = WorldToScreen(_targetHint.Position + dir * (ringRadius * 1.03f) - perp * (ringRadius * 0.10f), 0.01f);
            DrawLine(innerPoint, outerPoint, color, 2.4f);
            DrawLine(outerPoint, leftPoint, new Color(_targetHint.Color, alpha * 0.85f), 1.8f);
            DrawLine(outerPoint, rightPoint, new Color(_targetHint.Color, alpha * 0.85f), 1.8f);
        }

        var dotAlpha = Math.Clamp(1f - progress * 1.5f, 0f, 1f);
        if (dotAlpha > 0.01f)
        {
            DrawCircle(groundCenter, 3.5f, new Color(_targetHint.Color, dotAlpha * 0.85f));
        }

        if (string.IsNullOrEmpty(_targetHint.Label))
        {
            return;
        }

        const int fontSize = 10;
        var textSize = ThemeDB.FallbackFont.GetStringSize(_targetHint.Label, HorizontalAlignment.Left, -1, fontSize);
        var badgeWidth = textSize.X + 14f;
        var badgeHeight = 16f;
        var badgeX = Math.Clamp(labelCenter.X - badgeWidth * 0.5f, 8f, 1280f - badgeWidth - 8f);
        var badgeY = labelCenter.Y - badgeHeight - 8f;
        badgeY = Math.Clamp(badgeY, BattleHudView.TopBarRect.End.Y + 6f, BattleHudView.BottomConsoleRect.Position.Y - badgeHeight - 6f);
        var badgeRect = new Rect2(badgeX, badgeY, badgeWidth, badgeHeight);
        DrawRect(badgeRect, new Color(0.03f, 0.045f, 0.065f, 0.86f * alpha));
        DrawRect(badgeRect, new Color(_targetHint.Color, 0.75f * alpha), false, 1f);
        DrawCenteredText(
            new Vector2(badgeRect.Position.X + badgeRect.Size.X * 0.5f, badgeRect.Position.Y + 12f),
            _targetHint.Label,
            fontSize,
            new Color(_targetHint.Color.Lightened(0.28f), alpha));
    }

    private void DrawHelpDrawer()
    {
        var panel = new Rect2(12, BottomConsoleRect.Position.Y - 236f, 440, 226f);
        DrawRect(panel, new Color(0.025f, 0.038f, 0.055f, 0.95f));
        DrawRect(panel, new Color(FriendlyAccent, 0.65f), false, 1.2f);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(panel.Position.X + 14, panel.Position.Y + 22),
            "QUICK REFERENCE  —  F10 hides",
            HorizontalAlignment.Left,
            -1,
            12,
            FriendlyAccent);
        var lines = new[]
        {
            "LMB select / drag-box  ·  Shift add  ·  Ctrl+LMB select type (buildings on screen)  ·  double-click all type",
            "RMB move / gather / attack / rally  ·  A attack-move  ·  H hold  ·  P patrol  ·  S stop",
            "1–0 groups (Ctrl create, Shift add, Alt steal, Ctrl+Shift remove; double-tap centers)",
            "Ctrl+Shift+F1–F8 save camera  ·  Shift+F1–F8 jump  ·  Q/E rotate  ·  Wheel zoom",
            "Space pause  ·  [ ] speed  ·  Tab AI  ·  R restart  ·  Esc/M menu (Save/Load/Surrender/Return)",
            "F5 quick save  ·  F9 quick load  ·  F1 idle worker  ·  F2 army",
            "F8 command log  ·  F3 performance overlay  ·  L/U cargo"
        };
        var y = panel.Position.Y + 46f;
        foreach (var line in lines)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(panel.Position.X + 14, y),
                line,
                HorizontalAlignment.Left,
                panel.Size.X - 28f,
                11,
                TextColor);
            y += 24f;
        }
    }

    private static string[] CompactCommandLines(string label)
    {
        var text = label.Trim();
        if (text.StartsWith("Build ", StringComparison.Ordinal))
        {
            text = text[6..];
        }

        if (text.StartsWith("Morph: ", StringComparison.Ordinal))
        {
            text = text[7..];
        }

        if (text.StartsWith("Research: ", StringComparison.Ordinal))
        {
            text = text[10..];
        }

        var paren = text.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0)
        {
            text = text[..paren];
        }

        if (text.Length <= 9)
        {
            return new[] { text };
        }

        var space = text.LastIndexOf(' ');
        if (space > 0 && space <= 10)
        {
            return new[] { text[..space], text[(space + 1)..] };
        }

        return new[] { text.Length > 12 ? text[..11] + "…" : text };
    }

    private void DrawButtons()
    {
        foreach (var button in _buttons)
        {
            var hovered = button.Rect.HasPoint(_mousePosition);
            var compact = button.Rect.Position.Y >= BottomConsoleRect.Position.Y && button.Rect.Size.X <= 100f && button.Rect.Size.Y <= 50f;
            if (compact)
            {
                if (hovered && button.Enabled)
                {
                    DrawRect(button.Rect, new Color(0.45f, 0.38f, 0.22f, 0.28f));
                }

                if (button.Highlighted)
                {
                    DrawRect(button.Rect, FriendlyAccent, false, 1.8f);
                }

                var labelColor = button.Enabled ? TextColor : new Color(0.45f, 0.49f, 0.55f, 0.78f);
                var labelLines = CompactCommandLines(button.Label);
                var icon = button.IconGameId is not null ? GetEntityIconTexture(button.IconGameId) : null;
                if (icon is not null)
                {
                    var iconRect = new Rect2(button.Rect.Position + new Vector2(4f, 8f), new Vector2(28f, 28f));
                    DrawRect(iconRect, new Color(0f, 0f, 0f, 0.35f));
                    DrawTextureRect(icon, iconRect, false, button.Enabled ? Colors.White : new Color(0.55f, 0.58f, 0.62f, 0.8f));
                    var textX = button.Rect.Position.X + 35f;
                    var textWidth = button.Rect.Size.X - 38f;
                    if (labelLines.Length >= 2)
                    {
                        DrawString(
                            ThemeDB.FallbackFont,
                            new Vector2(textX, button.Rect.Position.Y + 15f),
                            labelLines[0],
                            HorizontalAlignment.Left,
                            textWidth,
                            7,
                            labelColor);
                        DrawString(
                            ThemeDB.FallbackFont,
                            new Vector2(textX, button.Rect.Position.Y + 24f),
                            labelLines[1],
                            HorizontalAlignment.Left,
                            textWidth,
                            7,
                            labelColor);
                        DrawString(
                            ThemeDB.FallbackFont,
                            new Vector2(textX, button.Rect.Position.Y + 35f),
                            button.Enabled ? "READY" : "LOCKED",
                            HorizontalAlignment.Left,
                            textWidth,
                            6,
                            button.Enabled ? new Color(FriendlyAccent, 0.7f) : new Color(1f, 0.5f, 0.45f, 0.55f));
                    }
                    else
                    {
                        DrawString(
                            ThemeDB.FallbackFont,
                            new Vector2(textX, button.Rect.Position.Y + 20f),
                            labelLines[0],
                            HorizontalAlignment.Left,
                            textWidth,
                            8,
                            labelColor);
                        DrawString(
                            ThemeDB.FallbackFont,
                            new Vector2(textX, button.Rect.Position.Y + 33f),
                            button.Enabled ? "READY" : "LOCKED",
                            HorizontalAlignment.Left,
                            textWidth,
                            6,
                            button.Enabled ? new Color(FriendlyAccent, 0.7f) : new Color(1f, 0.5f, 0.45f, 0.55f));
                    }
                }
                else
                {
                    var y = button.Rect.Position.Y + (labelLines.Length >= 2 ? 18f : 25f);
                    foreach (var line in labelLines)
                    {
                        DrawString(
                            ThemeDB.FallbackFont,
                            new Vector2(button.Rect.Position.X + 4f, y),
                            line,
                            HorizontalAlignment.Left,
                            button.Rect.Size.X - 8f,
                            8,
                            labelColor);
                        y += 10f;
                    }
                }

                if (!string.IsNullOrEmpty(button.Badge))
                {
                    var badgeWidth = MathF.Max(16f, button.Badge.Length * 6.5f + 6f);
                    var badgeRect = new Rect2(
                        button.Rect.End.X - badgeWidth - 2f,
                        button.Rect.Position.Y + 2.5f,
                        badgeWidth,
                        10f);
                    DrawRect(badgeRect, new Color(0.04f, 0.06f, 0.085f, 0.92f));
                    DrawRect(badgeRect, new Color(FriendlyAccent, 0.7f), false, 1f);
                    DrawCenteredText(
                        badgeRect.Position + new Vector2(badgeRect.Size.X * 0.5f, 9f),
                        button.Badge,
                        7,
                        FriendlyAccent);
                }

                if (button.Progress >= 0f)
                {
                    var progressBar = new Rect2(button.Rect.Position.X + 3f, button.Rect.End.Y - 4f, button.Rect.Size.X - 6f, 3f);
                    DrawRect(progressBar, new Color(0f, 0f, 0f, 0.6f));
                    DrawRect(
                        new Rect2(progressBar.Position, new Vector2(progressBar.Size.X * Math.Clamp(button.Progress, 0f, 1f), progressBar.Size.Y)),
                        button.Enabled ? FriendlyAccent : new Color("687585"));
                }

                continue;
            }

            var fill = button.Enabled
                ? button.Highlighted
                    ? hovered ? new Color("4b3d23") : new Color("3a301c")
                    : hovered ? new Color("263546") : new Color("17222f")
                : new Color("101720");
            var border = button.Enabled
                ? button.Highlighted ? new Color("e6b85c") : hovered ? new Color("c9a45c") : new Color("46586a")
                : new Color("28323d");
            DrawRect(button.Rect, fill);
            DrawRect(button.Rect, border, false, button.Highlighted ? 2f : 1.2f);
            var fontSize = button.Rect.Size.Y >= 44f ? 16 : button.Rect.Size.Y <= 30f ? 10 : 12;
            var textColor = button.Enabled ? new Color("f2eadb") : new Color("687585");
            var centered = button.Rect.Size.Y <= 32f;
            DrawString(
                ThemeDB.FallbackFont,
                button.Rect.Position + new Vector2(
                    centered ? 0f : 8f,
                    button.Rect.Size.Y >= 44f ? 30f : button.Rect.Size.Y <= 30f ? 20f : 19f),
                button.Label,
                centered ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                button.Rect.Size.X - (centered ? 0f : 12f),
                fontSize,
                textColor);
            if (button.Progress >= 0f)
            {
                var progressBar = new Rect2(button.Rect.Position.X + 5f, button.Rect.End.Y - 5f, button.Rect.Size.X - 10f, 3f);
                DrawRect(progressBar, new Color(0f, 0f, 0f, 0.55f));
                DrawRect(
                    new Rect2(
                        progressBar.Position,
                        new Vector2(progressBar.Size.X * Math.Clamp(button.Progress, 0f, 1f), progressBar.Size.Y)),
                    button.Enabled ? FriendlyAccent : new Color("687585"));
            }
        }

        var tooltipButton = _buttons.FirstOrDefault(button =>
            button.Tooltip is not null && button.Rect.HasPoint(_mousePosition));
        if (tooltipButton?.Tooltip is { } tooltip)
        {
            DrawTooltip(tooltip, tooltipButton.Rect);
        }
    }

    private void DrawTooltip(string text, Rect2 anchor)
    {
        const float width = 310f;
        const int fontSize = 12;
        const float lineHeight = 16f;
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var line = string.Empty;
            foreach (var word in words)
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                var candidateWidth = ThemeDB.FallbackFont.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X;
                if (candidateWidth > width - 20f && line.Length > 0)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = candidate;
                }
            }

            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }

        if (lines.Count == 0)
        {
            return;
        }

        var height = lines.Count * lineHeight + 16f;
        var x = Math.Clamp(anchor.End.X + 8f, 8f, 1280f - width - 8f);
        if (anchor.Position.Y > 480f)
        {
            x = Math.Clamp(anchor.Position.X - width - 8f, 8f, 1280f - width - 8f);
        }
        var y = Math.Clamp(anchor.Position.Y > 360f ? anchor.Position.Y - height - 8f : anchor.Position.Y - 4f,
            8f, 720f - height - 8f);
        var rect = new Rect2(x, y, width, height);
        DrawRect(rect, new Color(0.03f, 0.05f, 0.07f, 0.96f));
        DrawRect(rect, new Color("6f8ca6"), false, 1.2f);
        for (var i = 0; i < lines.Count; i++)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(x + 10f, y + 19f + i * lineHeight),
                lines[i],
                HorizontalAlignment.Left,
                width - 20f,
                fontSize,
                TextColor);
        }
    }

    private void DrawCommandErrorLog()
    {
        if (_match is null || _replayPlayer is not null || _content is null)
        {
            return;
        }

        var manual = _showCommandLog;
        var autoPeek = !manual && _commandLog.Count > 0 && Time.GetTicksMsec() <= _commandLogAutoPeekUntilMs;
        if (!manual && !autoPeek)
        {
            return;
        }

        var entries = manual ? _commandLog.TakeLast(5).ToArray() : _commandLog.TakeLast(2).ToArray();
        var width = 360f;
        var height = 30f + (entries.Length == 0 ? 20f : entries.Length * 18f + 8f);
        var panel = new Rect2(MapViewRect.End.X - width - 10f, TopBarRect.End.Y + 10f, width, height);
        DrawRect(panel, new Color(0.03f, 0.05f, 0.07f, 0.88f));
        DrawRect(panel, new Color("4f6c86"), false, 1.2f);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(panel.Position.X + 10f, panel.Position.Y + 19f),
            manual
                ? $"COMMAND LOG ({_commandLog.Count}) - F8 hide"
                : $"COMMAND ALERT - F8 full log ({_commandLog.Count})",
            HorizontalAlignment.Left,
            -1,
            12,
            FriendlyAccent);
        if (entries.Length == 0)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(panel.Position.X + 10f, panel.Position.Y + 40f),
                "No command errors logged.",
                HorizontalAlignment.Left,
                width - 20f,
                11,
                MutedText);
            return;
        }

        var lineY = panel.Position.Y + 39f;
        foreach (var entry in entries)
        {
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(panel.Position.X + 10f, lineY),
                $"[{entry.Time:mm\\:ss}] {entry.Message}",
                HorizontalAlignment.Left,
                width - 20f,
                11,
                entry.IsError ? new Color("ffb3a8") : MutedText);
            lineY += 18f;
        }
    }

    private bool IsCampaignResultsContext() =>
        _coopDebrief is not null || _activeCampaignMission is not null || _campaignState is not null;

    private bool IsCoopResultsContext() =>
        _coopDebrief is not null ||
        _activeCampaignMission?.IsCoop == true ||
        _campaignState?.Mission.IsCoop == true;

    private bool IsCurrentResultVictory()
    {
        if (_surrendered)
        {
            return false;
        }

        if (_coopDebrief is not null)
        {
            return _coopDebrief.IsVictory;
        }

        if (_campaignState is not null)
        {
            return _campaignState.IsVictory;
        }

        if (_match is null)
        {
            return false;
        }

        var local = _match.Players.FirstOrDefault(player => player.Id == _localPlayerId);
        return _match.Outcome == MatchOutcome.Winner &&
               local is not null &&
               _match.WinnerTeamId == local.TeamId;
    }

    private void PlayOutcomeSoundIfNeeded()
    {
        if (_outcomeSoundPlayed || _match is null)
        {
            return;
        }

        if (!_surrendered &&
            _coopDebrief is null &&
            _campaignState?.IsDecided != true &&
            _match.Outcome == MatchOutcome.Ongoing)
        {
            return;
        }

        _outcomeSoundPlayed = true;
        var won = !_surrendered && IsCurrentResultVictory();
        _audio?.PlaySfx(won ? "victory" : "defeat");
        if (won)
        {
            _audio?.PlayMusic("victory");
        }
    }

    private bool TryShowMissionResults(bool force = false)
    {
        if (_screen != ScreenMode.Battle ||
            _match is null ||
            _content is null ||
            _replayPlayer is not null ||
            _isEditorPlaytest)
        {
            return false;
        }

        if (!force && !IsBattleDecided())
        {
            return false;
        }

        if (_missionSummaryView is null)
        {
            return false;
        }

        PlayOutcomeSoundIfNeeded();
        var state = BuildMissionSummaryState();
        _screen = ScreenMode.Results;
        _world?.SetWorldVisible(false);
        _accumulator = 0;
        _paused = false;
        _gameMenuOpen = false;
        _gameMenuConfirmSurrender = false;
        _returnToGameMenuFromSaveBrowser = false;
        _dragSelecting = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        _buttons.Clear();
        ClearPendingTargetingModes();
        _missionSummaryView.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
        _missionSummaryView.Show(state);
        UpdateScreenViews();
        RequestRedraw();
        GetWindow().Title = "Vibecraft - Mission Report";
        return true;
    }

    private void RefreshMissionSummary()
    {
        if (_screen != ScreenMode.Results ||
            _match is null ||
            _content is null ||
            _missionSummaryView is null)
        {
            return;
        }

        _missionSummaryView.Refresh(BuildMissionSummaryState());
        RequestRedraw();
    }

    private void ClearActiveBattleForNavigation()
    {
        if (_screen is ScreenMode.Battle or ScreenMode.Results)
        {
            FlushActiveReplay();
        }

        ResetGameMenuState();
        _battleWindowTitle = string.Empty;
        _world?.SetWorldVisible(false);
        _replayPlayer = null;
        _replayDocument = null;
        _replayVerification = null;
        _replayEvents = Array.Empty<ReplayEvent>();
        _activeRecorder = null;
        _match = null;
        _content = null;
        _activeCampaignMission = null;
        _campaignState = null;
        _activeMissionIsCustom = false;
        _activeCustomCampaign = null;
        _activeCustomProgress = null;
        _activeCustomProgressPath = string.Empty;
        _coopDebrief = null;
        _lastObservation = null;
        _buttons.Clear();
        _selectedUnitIds.Clear();
        _selectedPrimaryBuildingId = null;
        _selectedBuildingIds.Clear();
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        ClearPendingTargetingModes();
        _dragSelecting = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        _draggingReplayTimeline = false;
        _statusTimer = 0;
        _paused = false;
        _accumulator = 0;
        _triggerBannerStartTick = -1;
        _lastTriggerMessageCount = 0;
        _lastTriggerPingCount = 0;
        _minimapPings.Clear();
        _commandLog.Clear();
        _lastOwnUnitClickTypeId = null;
        _lastOwnUnitClickMsec = 0;
        ClearMatchAlertState();
        ResetControlGroups();
        ResetCameraBookmarks();
    }

    private int FindCampaignMissionIndex(string? missionId)
    {
        if (_campaignCatalog is null || string.IsNullOrWhiteSpace(missionId))
        {
            return -1;
        }

        for (var index = 0; index < _campaignCatalog.Missions.Count; index++)
        {
            if (string.Equals(_campaignCatalog.Missions[index].Id, missionId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private void OpenCampaignHubFromResults()
    {
        var wasCustom = _activeMissionIsCustom;
        var customId = _activeCustomCampaign?.Id ?? _selectedCustomCampaignId;
        var mission = _activeCampaignMission ?? _campaignState?.Mission;
        if (mission is not null && !wasCustom)
        {
            _campaignGroupId = mission.EffectiveGroupId;
            var index = FindCampaignMissionIndex(mission.Id);
            if (index >= 0)
            {
                _selectedCampaignIndex = index;
            }
        }

        ClearActiveBattleForNavigation();
        _audio?.PlaySfx("ui_close");
        OpenCampaignHub();
        if (wasCustom)
        {
            _selectedCustomCampaignId = customId;
            _campaignHubView?.SetActiveTab("workshop");
        }
        else
        {
            _campaignHubView?.SetActiveTab("campaign");
        }

        _campaignHubView?.Refresh();
    }

    private void HandleMissionSummaryAction(string actionId)
    {
        if (_screen != ScreenMode.Results)
        {
            return;
        }

        switch (actionId)
        {
            case "campaign_next":
            {
                if (_activeMissionIsCustom)
                {
                    if (_activeCustomCampaign is null || _activeCustomProgress is null || _activeCampaignMission is null)
                    {
                        return;
                    }

                    var nextMissionId = _activeCustomProgress.GetNextMissionId(_activeCustomCampaign.Catalog, _activeCampaignMission.Id);
                    if (string.IsNullOrWhiteSpace(nextMissionId) ||
                        !_activeCustomProgress.IsUnlocked(_activeCustomCampaign.Catalog, nextMissionId))
                    {
                        return;
                    }

                    var nextIndex = FindMissionIndexInCatalog(_activeCustomCampaign.Catalog, nextMissionId);
                    if (nextIndex >= 0)
                    {
                        _audio?.PlaySfx("confirm");
                        StartCustomCampaignMission(_activeCustomCampaign, nextIndex);
                    }

                    break;
                }

                if (_campaignCatalog is null || _campaignProgress is null || _activeCampaignMission is null)
                {
                    return;
                }

                var builtInNextMissionId = _campaignProgress.GetNextMissionId(_campaignCatalog, _activeCampaignMission.Id);
                if (string.IsNullOrWhiteSpace(builtInNextMissionId) ||
                    !_campaignProgress.IsUnlocked(_campaignCatalog, builtInNextMissionId))
                {
                    return;
                }

                var nextIndexBuiltIn = FindCampaignMissionIndex(builtInNextMissionId);
                if (nextIndexBuiltIn >= 0)
                {
                    _audio?.PlaySfx("confirm");
                    StartCampaignMission(nextIndexBuiltIn);
                }

                break;
            }
            case "campaign_replay":
            {
                var missionId = _activeCampaignMission?.Id ?? _campaignState?.Mission.Id;
                if (_activeMissionIsCustom && _activeCustomCampaign is not null)
                {
                    var customIndex = FindMissionIndexInCatalog(_activeCustomCampaign.Catalog, missionId);
                    if (customIndex >= 0)
                    {
                        _audio?.PlaySfx("confirm");
                        StartCustomCampaignMission(_activeCustomCampaign, customIndex);
                    }

                    break;
                }

                var index = FindCampaignMissionIndex(missionId);
                if (index >= 0)
                {
                    _audio?.PlaySfx("confirm");
                    StartCampaignMission(index);
                }

                break;
            }
            case "campaign_deck":
                OpenCommandDeckFromResults();
                break;
            case "campaign_menu":
                OpenCampaignHubFromResults();
                break;
            case "coop_next":
            {
                var nextMissionId = _coopDebrief?.NextMissionId ?? _campaignState?.ResolvedOutcome?.NextMissionId;
                if (!string.IsNullOrWhiteSpace(nextMissionId))
                {
                    _activeCoopMissionId = nextMissionId;
                }

                if (_mpHost is not null)
                {
                    _mpHost.ReturnToLobbyForNextMission(nextMissionId);
                    _activeCoopMissionId = _mpHost.Lobby.Settings.CoopMissionId ?? _activeCoopMissionId;
                }

                ClearActiveBattleForNavigation();
                _audio?.PlaySfx("confirm");
                _screen = ScreenMode.CoopCampaign;
                OpenCoopCampaignHub();
                break;
            }
            case "coop_replay":
            {
                var missionId = _coopDebrief?.MissionId ??
                                _activeCampaignMission?.Id ??
                                _campaignState?.Mission.Id ??
                                _activeCoopMissionId;
                if (!string.IsNullOrWhiteSpace(missionId))
                {
                    _activeCoopMissionId = missionId;
                }

                if (_mpHost is not null)
                {
                    _mpHost.ReturnToLobbyForNextMission(missionId);
                    _activeCoopMissionId = _mpHost.Lobby.Settings.CoopMissionId ?? _activeCoopMissionId;
                }

                ClearActiveBattleForNavigation();
                _audio?.PlaySfx("confirm");
                _screen = ScreenMode.CoopCampaign;
                OpenCoopCampaignHub();
                break;
            }
            case "coop_hub":
                _coopDebrief = null;
                _mpHost?.ReturnToLobbyForNextMission(null);
                ClearActiveBattleForNavigation();
                _audio?.PlaySfx("ui_close");
                _screen = ScreenMode.CoopCampaign;
                OpenCoopCampaignHub();
                break;
            case "online_lobby":
                _audio?.PlaySfx("ui_close");
                SaveOnlineReplay();
                LeaveOnlineRoom();
                ClearActiveBattleForNavigation();
                OpenMultiplayerLobby();
                break;
            case "skirmish_rematch":
            {
                if (_currentSetup is null)
                {
                    ReturnToSkirmishMenu();
                    break;
                }

                _audio?.PlaySfx("confirm");
                StartSkirmish(_currentSetup, null, _currentBotDifficulty);
                ShowStatus("New match started.", 2.0);
                break;
            }
            case "skirmish_lobby":
                _audio?.PlaySfx("ui_close");
                ReturnToSkirmishMenu();
                break;
        }
    }

    private void HandleResultsKey(InputEventKey key)
    {
        if (_screen != ScreenMode.Results || _missionSummaryView is null)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Tab:
            case Key.Right:
            case Key.Pagedown:
            case Key.D:
                _audio?.PlaySfx("click");
                _missionSummaryView.CycleTab(1);
                break;
            case Key.Left:
            case Key.Pageup:
            case Key.A:
                _audio?.PlaySfx("click");
                _missionSummaryView.CycleTab(-1);
                break;
            case Key.Key1:
                _audio?.PlaySfx("click");
                _missionSummaryView.SelectTab(0);
                break;
            case Key.Key2:
                _audio?.PlaySfx("click");
                _missionSummaryView.SelectTab(1);
                break;
            case Key.Enter:
            case Key.KpEnter:
                _audio?.PlaySfx("confirm");
                _missionSummaryView.ActivateDefaultAction();
                break;
            case Key.R:
                if (IsCoopResultsContext())
                {
                    HandleMissionSummaryAction("coop_replay");
                }
                else if (IsCampaignResultsContext())
                {
                    HandleMissionSummaryAction("campaign_replay");
                }
                else if (!IsOnlineMatch)
                {
                    HandleMissionSummaryAction("skirmish_rematch");
                }

                break;
            case Key.M:
            case Key.Escape:
                if (IsCoopResultsContext())
                {
                    HandleMissionSummaryAction("coop_hub");
                }
                else if (IsCampaignResultsContext())
                {
                    HandleMissionSummaryAction("campaign_menu");
                }
                else if (IsOnlineMatch)
                {
                    HandleMissionSummaryAction("online_lobby");
                }
                else
                {
                    HandleMissionSummaryAction("skirmish_lobby");
                }

                break;
        }
    }

    private MissionSummaryState BuildMissionSummaryState()
    {
        var match = _match ?? throw new InvalidOperationException("No active match for mission summary.");
        var wasSurrendered = _surrendered;
        var isCampaign = IsCampaignResultsContext();
        var isCoop = IsCoopResultsContext();
        var isOnline = IsOnlineMatch;
        var mission = _activeCampaignMission ?? _campaignState?.Mission;
        if (mission is null && _coopDebrief is not null && _coopCampaignCatalog is not null)
        {
            mission = _coopCampaignCatalog.Catalog.Missions.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, _coopDebrief.MissionId, StringComparison.Ordinal));
        }

        var outcomeName = _coopDebrief?.OutcomeName ?? _campaignState?.ResolvedOutcome?.Name;
        var outcomeDescription = _coopDebrief?.OutcomeDescription ?? _campaignState?.ResolvedOutcome?.Description;
        var campaignDecided = _coopDebrief is not null || _campaignState?.IsDecided == true;
        var localPlayer = match.Players.FirstOrDefault(player => player.Id == _localPlayerId);
        var localTeamWon = !wasSurrendered &&
                           match.Outcome == MatchOutcome.Winner &&
                           localPlayer is not null &&
                           match.WinnerTeamId == localPlayer.TeamId;
        var won = wasSurrendered
            ? false
            : isCampaign
                ? campaignDecided ? IsCurrentResultVictory() : localTeamWon
                : _aiOnlyMatch
                    ? match.Outcome == MatchOutcome.Winner
                    : localTeamWon;
        var draw = !wasSurrendered && !isCampaign && match.Outcome == MatchOutcome.Draw;
        var durationSeconds = match.Tick / (double)Math.Max(1, match.Catalog.TickRate);
        var durationText = FormatMatchDuration(match.Tick, match.Catalog.TickRate);
        var teamCount = match.Players.Select(player => player.TeamId).Distinct().Count();
        var modeLabel = isCampaign
            ? isCoop ? "Co-op Campaign" : "Campaign"
            : isOnline
                ? "Online Match"
                : match.IsSandbox
                    ? "Experiment"
                    : _aiOnlyMatch
                        ? "AI vs AI"
                        : teamCount == match.Players.Count && match.Players.Count > 2
                            ? "Free-for-All"
                            : match.Players.Count > 2
                                ? $"Skirmish {match.Players.Count - 1}v1"
                                : "Skirmish";
        var kicker = isCampaign
            ? isCoop ? "THE TWO-VOICE REGISTER · CHAPTER REPORT" : "HEARTHLINE CAMPAIGN · MISSION REPORT"
            : isOnline ? "ONLINE MATCH · AFTER-ACTION REPORT" : "BATTLEFIELD · AFTER-ACTION REPORT";
        var title = isCampaign
            ? won ? "MISSION COMPLETE" : "MISSION FAILED"
            : draw ? "DRAW" : _aiOnlyMatch ? "AI VICTORY" : won ? "VICTORY" : "DEFEAT";
        var titleColor = isCampaign
            ? won ? new Color("9EE493") : new Color("FF8D7E")
            : draw ? new Color("F4EBDD") : _aiOnlyMatch ? new Color("F7D68A") : won ? new Color("9EE493") : new Color("FF8D7E");

        string subtitle;
        if (wasSurrendered)
        {
            if (isCampaign)
            {
                var missionName = mission?.Name ?? "Campaign mission";
                subtitle = $"{missionName} — Surrendered";
            }
            else
            {
                subtitle = "You surrendered the match.";
            }
        }
        else if (isCampaign)
        {
            var missionName = mission?.Name ?? "Campaign mission";
            subtitle = string.IsNullOrWhiteSpace(outcomeName) ? missionName : $"{missionName} — {outcomeName}";
        }
        else if (match.Outcome == MatchOutcome.Winner && match.WinnerTeamId is int winningTeam)
        {
            var winningPlayers = match.Players
                .Where(player => !player.IsEliminated && player.TeamId == winningTeam)
                .OrderBy(player => player.Id)
                .ToArray();
            if (winningPlayers.Length == 0)
            {
                winningPlayers = match.Players
                    .Where(player => player.TeamId == winningTeam)
                    .OrderBy(player => player.Id)
                    .ToArray();
            }

            if (_aiOnlyMatch)
            {
                var aiLabels = winningPlayers
                    .Select(player => $"AI {player.Id + 1} ({match.Catalog.GetRace(player.RaceId).Name})")
                    .ToArray();
                subtitle = $"{string.Join(" + ", aiLabels)} prevails";
            }
            else
            {
                var winners = winningPlayers
                    .Select(player => match.Catalog.GetRace(player.RaceId).Name)
                    .Distinct()
                    .ToArray();
                subtitle = won
                    ? $"{string.Join(" + ", winners)} prevails"
                    : $"Winning team: {string.Join(" + ", winners)}";
            }
        }
        else if (draw)
        {
            subtitle = "Both sides eliminated";
        }
        else if (_aiOnlyMatch)
        {
            subtitle = "The simulation has ended";
        }
        else
        {
            var remaining = match.Players.Count(player => !player.IsEliminated);
            subtitle = $"You were eliminated — {remaining} player{(remaining == 1 ? "" : "s")} remain";
        }

        CampaignMissionDefinition? nextMission = null;
        string? nextMissionId = null;
        if (isCampaign && won)
        {
            if (isCoop)
            {
                nextMissionId = _coopDebrief?.NextMissionId ?? _campaignState?.ResolvedOutcome?.NextMissionId;
                if (!string.IsNullOrWhiteSpace(nextMissionId) && _coopCampaignCatalog is not null)
                {
                    nextMission = _coopCampaignCatalog.Catalog.Missions.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, nextMissionId, StringComparison.Ordinal));
                }
            }
            else if (mission is not null && MissionCampaignCatalog is not null && MissionCampaignProgress is not null)
            {
                var missionCatalog = MissionCampaignCatalog;
                var missionProgress = MissionCampaignProgress;
                nextMissionId = missionProgress.GetNextMissionId(missionCatalog, mission.Id);
                if (!string.IsNullOrWhiteSpace(nextMissionId) &&
                    missionProgress.IsUnlocked(missionCatalog, nextMissionId))
                {
                    nextMission = missionCatalog.Missions.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, nextMissionId, StringComparison.Ordinal));
                }
            }
        }

        string summaryNote;
        if (isCampaign)
        {
            if (won)
            {
                summaryNote = nextMission is not null
                    ? $"Progress saved. Next mission unlocked: {nextMission.Name}."
                    : "Progress saved. This campaign arc is complete.";
            }
            else
            {
                summaryNote = "No progress recorded. Retry the mission or return to the campaign menu.";
            }
        }
        else if (isOnline)
        {
            summaryNote = _onlineReplaySaved ? "Online replay saved automatically." : "Online match complete.";
        }
        else
        {
            summaryNote = wasSurrendered
                ? _activeReplaySaved ? "Surrendered — replay saved automatically." : "Match ended by surrender."
                : _activeReplaySaved ? "Replay saved automatically." : "Match complete.";
        }

        var sections = new List<MissionSummarySection>();
        if (isCampaign)
        {
            var outcomeLines = new List<string>();
            if (!string.IsNullOrWhiteSpace(outcomeName))
            {
                outcomeLines.Add($"Outcome recorded: {outcomeName}");
            }

            if (!string.IsNullOrWhiteSpace(outcomeDescription))
            {
                outcomeLines.Add(outcomeDescription);
            }

            if (won && nextMission is not null)
            {
                outcomeLines.Add($"Next mission unlocked: {nextMission.Name}");
            }
            else if (won)
            {
                outcomeLines.Add("No further chapters remain in this arc.");
            }

            if (wasSurrendered)
            {
                outcomeLines.Add("You surrendered the battle.");
            }

            if (!won)
            {
                outcomeLines.Add("The mission ended before its primary objectives were secured.");
            }

            if (outcomeLines.Count == 0)
            {
                outcomeLines.Add(won ? "Primary objectives complete." : "Primary objectives failed.");
            }

            sections.Add(new MissionSummarySection(
                "Outcome",
                outcomeLines,
                won ? new Color("9EE493") : new Color("FF8D7E")));
            if (mission is not null)
            {
                var missionLines = new List<string>();
                if (!string.IsNullOrWhiteSpace(mission.ActLabel))
                {
                    missionLines.Add($"Theatre: {mission.ActLabel}");
                }

                if (!string.IsNullOrWhiteSpace(mission.LevelKind))
                {
                    missionLines.Add($"Operation: {mission.LevelKind}");
                }

                if (!string.IsNullOrWhiteSpace(mission.Briefing))
                {
                    missionLines.Add(mission.Briefing);
                }

                if (missionLines.Count > 0)
                {
                    sections.Add(new MissionSummarySection("Mission", missionLines));
                }
            }

            sections.Add(new MissionSummarySection("Battle", new[]
            {
                $"Map: {match.Scenario.Name} ({match.Grid.Width}×{match.Grid.Height})",
                $"Mode: {modeLabel}",
                $"Duration: {durationText}",
                $"Commanders: {match.Players.Count}"
            }));
        }
        else
        {
            sections.Add(new MissionSummarySection("Outcome", new[]
            {
                $"Result: {title}",
                $"Mode: {modeLabel}",
                $"Map: {match.Scenario.Name} ({match.Grid.Width}×{match.Grid.Height})",
                $"Duration: {durationText}",
                $"Commanders: {match.Players.Count}",
                summaryNote
            }, titleColor));
        }

        var objectives = new List<MissionSummaryObjective>();
        if (_campaignState is not null)
        {
            foreach (var objective in _campaignState.Objectives)
            {
                var status = objective.Status ?? string.Empty;
                if (string.IsNullOrWhiteSpace(status) && objective.Goal > 0)
                {
                    status = $"{objective.Progress}/{objective.Goal}";
                }

                objectives.Add(new MissionSummaryObjective(
                    objective.Definition.Description,
                    objective.Completed ? "Completed" : "Incomplete",
                    status,
                    objective.Completed,
                    objective.Definition.Primary));
            }
        }

        var setupParticipants = _currentSetup?.Participants ?? Array.Empty<SkirmishParticipant>();
        var metrics = new List<PlayerSummaryMetrics>();
        var columns = new List<MissionSummaryColumn>();
        foreach (var player in match.Players.OrderBy(candidate => candidate.Id))
        {
            var isLocal = player.Id == _localPlayerId && !_aiOnlyMatch;
            var participant = setupParticipants.FirstOrDefault(candidate => candidate.PlayerId == player.Id);
            var knownBot = _aiOnlyMatch || (participant is not null && !participant.IsHuman);
            var onlineName = _onlinePlayerNames.TryGetValue(player.Id, out var storedName) ? storedName : null;
            var label = isLocal
                ? "You"
                : !string.IsNullOrWhiteSpace(onlineName)
                    ? onlineName!
                    : knownBot
                        ? $"AI {player.Id + 1}"
                        : $"P{player.Id + 1}";
            var teamText = teamCount > 1 ? $"TEAM {player.TeamId + 1}" : "SOLO";
            var relation = _aiOnlyMatch || (knownBot && !isLocal)
                ? "AI"
                : isLocal
                    ? "YOU"
                    : match.ArePlayersHostile(_localPlayerId, player.Id) ? "OPPONENT" : "ALLY";
            var roleLine = player.IsEliminated ? $"{teamText} · OUT" : $"{teamText} · {relation}";
            var isWinner = !wasSurrendered &&
                           (isCampaign
                               ? won &&
                                 (player.Id == _localPlayerId ||
                                  _campaignState?.AlliedPlayerIds.Contains(player.Id) == true ||
                                  (isCoop && !match.ArePlayersHostile(_localPlayerId, player.Id)))
                               : match.Outcome == MatchOutcome.Winner &&
                                 match.WinnerTeamId is int winningTeamId &&
                                 player.TeamId == winningTeamId);
            var apm = durationSeconds > 0
                ? player.CommandsAccepted * 60.0 / durationSeconds
                : 0.0;
            var totalGathered = player.LoamGathered + player.LumenGathered;
            var unitsAlive = match.Units.Count(unit =>
                unit.IsAlive && unit.OwnerId == player.Id && !unit.IsEcho);
            var workersAlive = match.Units.Count(unit =>
                unit.IsAlive && unit.OwnerId == player.Id && !unit.IsEcho && unit.Definition.IsWorker);
            var buildingsAlive = match.Buildings.Count(building =>
                building.IsAlive && building.OwnerId == player.Id);
            metrics.Add(new PlayerSummaryMetrics(
                player,
                label,
                apm,
                totalGathered,
                unitsAlive,
                workersAlive,
                buildingsAlive,
                match.GetSupplyUsed(player.Id),
                match.GetSupplyCap(player.Id)));
            columns.Add(new MissionSummaryColumn(
                label,
                match.Catalog.GetRace(player.RaceId).Name,
                roleLine,
                ColorForPlayer(player.Id),
                isLocal,
                isWinner));
        }

        var rows = new List<MissionSummaryRow>();
        void AddRow(string label, Func<PlayerSummaryMetrics, string> format, Func<PlayerSummaryMetrics, double>? rank = null)
        {
            var scores = rank is null ? null : metrics.Select(rank).ToArray();
            var best = scores is { Length: > 0 } ? scores.Max() : 0.0;
            var cells = new List<MissionSummaryCell>(metrics.Count);
            for (var index = 0; index < metrics.Count; index++)
            {
                var highlight = scores is not null &&
                                metrics.Count > 1 &&
                                best > 0.0 &&
                                Math.Abs(scores[index] - best) < 1e-6;
                cells.Add(new MissionSummaryCell(format(metrics[index]), highlight));
            }

            rows.Add(new MissionSummaryRow(label, cells));
        }

        AddRow("APM", item => item.Apm.ToString("0.0", CultureInfo.InvariantCulture), item => item.Apm);
        AddRow("Commands Accepted", item => item.Player.CommandsAccepted.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.CommandsAccepted);
        AddRow("Commands Rejected", item => item.Player.CommandsRejected.ToString("N0", CultureInfo.InvariantCulture));
        AddRow("Loam Gathered", item => item.Player.LoamGathered.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.LoamGathered);
        AddRow("Lumen Gathered", item => item.Player.LumenGathered.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.LumenGathered);
        AddRow("Total Resources", item => item.TotalGathered.ToString("N0", CultureInfo.InvariantCulture), item => item.TotalGathered);
        AddRow("Workers Trained", item => item.Player.WorkersTrained.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.WorkersTrained);
        AddRow("Units Trained", item => item.Player.UnitsTrained.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.UnitsTrained);
        AddRow("Units Lost", item => item.Player.UnitsLost.ToString("N0", CultureInfo.InvariantCulture));
        AddRow("Buildings Completed", item => item.Player.BuildingsCompleted.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.BuildingsCompleted);
        AddRow("Buildings Lost", item => item.Player.BuildingsLost.ToString("N0", CultureInfo.InvariantCulture));
        AddRow("Units Alive", item => item.UnitsAlive.ToString("N0", CultureInfo.InvariantCulture));
        AddRow("Supply Used / Cap", item => $"{item.SupplyUsed}/{item.SupplyCap}");
        AddRow("Upgrades Researched", item => item.Player.Upgrades.Count.ToString("N0", CultureInfo.InvariantCulture), item => item.Player.Upgrades.Count);

        var highlights = new List<string>();
        if (isCampaign && _campaignState is not null)
        {
            var totalObjectives = _campaignState.Objectives.Count;
            var completedObjectives = _campaignState.Objectives.Count(objective => objective.Completed);
            var bonusObjectives = _campaignState.Objectives.Count(objective =>
                objective.Completed && !objective.Definition.Primary);
            if (totalObjectives > 0)
            {
                highlights.Add(bonusObjectives > 0
                    ? $"Objectives: {completedObjectives}/{totalObjectives} complete ({bonusObjectives} bonus)"
                    : $"Objectives: {completedObjectives}/{totalObjectives} complete");
            }

            if (!string.IsNullOrWhiteSpace(outcomeName))
            {
                highlights.Add($"Branch outcome: {outcomeName}");
            }
        }

        if (metrics.Count > 0)
        {
            var apmLeader = metrics.OrderByDescending(item => item.Apm).ThenBy(item => item.Player.Id).First();
            if (apmLeader.Apm > 0.0)
            {
                highlights.Add($"Fastest command pace: {apmLeader.Label} ({apmLeader.Apm.ToString("0.0", CultureInfo.InvariantCulture)} APM)");
            }

            var economyLeader = metrics.OrderByDescending(item => item.TotalGathered).ThenBy(item => item.Player.Id).First();
            if (economyLeader.TotalGathered > 0)
            {
                highlights.Add($"Top economy: {economyLeader.Label} ({economyLeader.TotalGathered.ToString("N0", CultureInfo.InvariantCulture)} resources)");
            }

            var trainedLeader = metrics.OrderByDescending(item => item.Player.UnitsTrained).ThenBy(item => item.Player.Id).First();
            if (trainedLeader.Player.UnitsTrained > 0)
            {
                highlights.Add($"Largest army trained: {trainedLeader.Label} ({trainedLeader.Player.UnitsTrained} units)");
            }

            var builderLeader = metrics.OrderByDescending(item => item.Player.BuildingsCompleted).ThenBy(item => item.Player.Id).First();
            if (builderLeader.Player.BuildingsCompleted > 0)
            {
                highlights.Add($"Most structures completed: {builderLeader.Label} ({builderLeader.Player.BuildingsCompleted})");
            }
        }

        var actions = new List<MissionSummaryButton>();
        string defaultActionId;
        string keyHint;
        if (isCampaign && isCoop)
        {
            if (won && nextMission is not null)
            {
                actions.Add(new MissionSummaryButton("coop_next", "Next Chapter", Primary: true, Tooltip: "Advance the room to the next chapter."));
                actions.Add(new MissionSummaryButton("coop_replay", "Replay Chapter", Tooltip: "Return to the co-op hub with this chapter selected."));
                actions.Add(new MissionSummaryButton("coop_hub", "Return to Co-op Hub"));
                defaultActionId = "coop_next";
                keyHint = "Tab / ← → tabs · Enter Next Chapter · R Replay · M Hub";
            }
            else if (won)
            {
                actions.Add(new MissionSummaryButton("coop_hub", "Return to Co-op Hub", Primary: true));
                actions.Add(new MissionSummaryButton("coop_replay", "Replay Chapter"));
                defaultActionId = "coop_hub";
                keyHint = "Tab / ← → tabs · Enter Co-op Hub · R Replay";
            }
            else
            {
                actions.Add(new MissionSummaryButton("coop_replay", "Retry Chapter", Primary: true));
                actions.Add(new MissionSummaryButton("coop_hub", "Return to Co-op Hub"));
                defaultActionId = "coop_replay";
                keyHint = "Tab / ← → tabs · Enter Retry Chapter · M Co-op Hub";
            }
        }
        else if (isCampaign)
        {
            if (won && nextMission is not null)
            {
                actions.Add(new MissionSummaryButton("campaign_next", "Next Mission", Primary: true, Tooltip: "Deploy to the next unlocked mission."));
                actions.Add(new MissionSummaryButton("campaign_deck", "Command Deck", Tooltip: "Open the Command Deck for conversations, doctrines and Curator's Trials."));
                actions.Add(new MissionSummaryButton("campaign_replay", "Replay Mission", Tooltip: "Replay the current mission."));
                actions.Add(new MissionSummaryButton("campaign_menu", "Campaign Menu", Tooltip: "Return to the campaign hub."));
                defaultActionId = "campaign_next";
                keyHint = "Tab / ← → tabs · Enter Next Mission · R Replay · M Campaign";
            }
            else if (won)
            {
                actions.Add(new MissionSummaryButton("campaign_menu", "Campaign Menu", Primary: true));
                actions.Add(new MissionSummaryButton("campaign_deck", "Command Deck", Tooltip: "Open the Command Deck."));
                actions.Add(new MissionSummaryButton("campaign_replay", "Replay Mission"));
                defaultActionId = "campaign_menu";
                keyHint = "Tab / ← → tabs · Enter Campaign Menu · R Replay";
            }
            else
            {
                actions.Add(new MissionSummaryButton("campaign_replay", "Retry Mission", Primary: true));
                actions.Add(new MissionSummaryButton("campaign_deck", "Command Deck", Tooltip: "Open the Command Deck before retrying."));
                actions.Add(new MissionSummaryButton("campaign_menu", "Campaign Menu"));
                defaultActionId = "campaign_replay";
                keyHint = "Tab / ← → tabs · Enter Retry Mission · M Campaign Menu";
            }
        }
        else if (isOnline)
        {
            actions.Add(new MissionSummaryButton("online_lobby", "Return to Lobby", Primary: true));
            defaultActionId = "online_lobby";
            keyHint = "Tab / ← → tabs · Enter Return to Lobby";
        }
        else if (_currentSetup is not null)
        {
            actions.Add(new MissionSummaryButton(
                "skirmish_rematch",
                _aiOnlyMatch ? "Rematch" : "Play Again",
                Primary: true,
                Tooltip: "Start a fresh match with the same setup."));
            actions.Add(new MissionSummaryButton("skirmish_lobby", "Skirmish Lobby"));
            defaultActionId = "skirmish_rematch";
            keyHint = "Tab / ← → tabs · Enter Play Again · R Rematch · M Lobby";
        }
        else
        {
            actions.Add(new MissionSummaryButton("skirmish_lobby", "Skirmish Lobby", Primary: true));
            defaultActionId = "skirmish_lobby";
            keyHint = "Tab / ← → tabs · Enter Skirmish Lobby";
        }

        Texture2D? backdrop = null;
        if (mission is not null)
        {
            backdrop = GetEnvironmentTexture($"keyart_bg_{mission.RaceId}") ??
                       GetEnvironmentTexture("keyart_bg_hearthline_default");
        }

        backdrop ??= GetScenarioPreviewTexture(match.Scenario.Id) ??
                     GetEnvironmentTexture("keyart_bg_hearthline_default");

        return new MissionSummaryState(
            kicker,
            title,
            titleColor,
            subtitle,
            outcomeDescription ?? string.Empty,
            modeLabel,
            match.Scenario.Name,
            durationText,
            summaryNote,
            backdrop,
            sections,
            objectives,
            columns,
            rows,
            highlights,
            actions,
            defaultActionId,
            keyHint);
    }

    private static string FormatMatchDuration(int tick, int tickRate)
    {
        var seconds = Math.Max(0, tick) / (double)Math.Max(1, tickRate);
        var time = TimeSpan.FromSeconds(seconds);
        return time.TotalHours >= 1
            ? time.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : $"{(int)time.TotalMinutes:00}:{time.Seconds:00}";
    }

    private sealed record PlayerSummaryMetrics(
        MatchPlayer Player,
        string Label,
        double Apm,
        int TotalGathered,
        int UnitsAlive,
        int WorkersAlive,
        int BuildingsAlive,
        int SupplyUsed,
        int SupplyCap);

    private void DrawCenteredText(Vector2 center, string text, int fontSize, Color color)
    {
        var size = ThemeDB.FallbackFont.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        DrawString(
            ThemeDB.FallbackFont,
            center - new Vector2(size.X / 2f, 0f),
            text,
            HorizontalAlignment.Left,
            -1,
            fontSize,
            color);
    }

    private static string FindDataRoot()
    {
        var starts = new List<string>();
        var resPath = ProjectSettings.GlobalizePath("res://");
        if (!string.IsNullOrWhiteSpace(resPath))
        {
            starts.Add(resPath);
        }

        var executablePath = OS.GetExecutablePath();
        if (!string.IsNullOrWhiteSpace(executablePath))
        {
            var executableDirectory = Path.GetDirectoryName(executablePath);
            if (!string.IsNullOrWhiteSpace(executableDirectory))
            {
                starts.Add(executableDirectory);
            }
        }

        if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
        {
            starts.Add(AppContext.BaseDirectory);
        }

        starts.Add(Directory.GetCurrentDirectory());
        foreach (var start in starts)
        {
            DirectoryInfo? directory;
            try
            {
                directory = new DirectoryInfo(start);
            }
            catch (Exception)
            {
                continue;
            }

            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, "data");
                if (File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not find the Vibecraft data directory next to the exported game or above the client project.");
    }

    private sealed record HudButton(
        Rect2 Rect,
        string Label,
        Action OnPressed,
        bool Enabled = true,
        string? DisabledHint = null,
        bool Highlighted = false,
        string? Tooltip = null,
        float Progress = -1f,
        string? IconGameId = null,
        string? Badge = null);

    private sealed record CardCommand(
        string Label,
        Action OnPressed,
        bool Enabled,
        string? DisabledHint,
        bool Highlighted,
        string? Tooltip,
        float Progress,
        string? IconGameId,
        string? Badge);

    private sealed record TargetHint(
        Vec2 Position,
        float Height,
        float Radius,
        string Label,
        Color Color,
        ulong StartMs,
        ulong DurationMs);

    private enum SelectablePickKind
    {
        None,
        OwnUnit,
        OwnBuilding,
        EnemyUnit,
        EnemyBuilding,
        ResourceNode
    }

    private readonly record struct SelectableScreenPick(
        SelectablePickKind Kind,
        MatchUnit? Unit,
        MatchBuilding? Building,
        ResourceNode? Node)
    {
        public static SelectableScreenPick None { get; } = new(SelectablePickKind.None, null, null, null);
    }

    private readonly record struct EntityScreenHit(float Distance, float Threshold);

    private enum RightClickPickKind
    {
        None,
        EnemyUnit,
        EnemyBuilding,
        Destructible,
        ResumeBuild,
        Gather
    }

    private readonly record struct RightClickScreenPick(
        RightClickPickKind Kind,
        MatchUnit? Unit,
        MatchBuilding? Building,
        MatchDestructible? Destructible,
        ResourceNode? Node)
    {
        public static RightClickScreenPick None { get; } = new(RightClickPickKind.None, null, null, null, null);
    }

    private enum ScreenMode
    {
        Title,
        Menu,
        Campaign,
        CommandDeck,
        Multiplayer,
        CoopCampaign,
        Replays,
        Saves,
        Settings,
        Codex,
        MapEditor,
        Battle,
        Results
    }

    private enum SkirmishMode
    {
        OneVsOne,
        OneVsTwo,
        OneVsMany,
        FreeForAll,
        AiVsAi,
        Experiment
    }

    private sealed record MatchSetupConfig(
        MatchScenario Scenario,
        IReadOnlyList<SkirmishParticipant> Participants);

    private sealed record ReplayBrowserEntry(
        string Path,
        ReplayDocument? Document,
        string? Error);

    private sealed record SaveBrowserEntry(
        string Path,
        SaveGameDocument? Document,
        string? Error);

    private sealed record CameraBookmark(Vec2 Center, float CellSize);

    private sealed record CommandLogEntry(
        int Tick,
        TimeSpan Time,
        string Message,
        bool IsError);

    private sealed record KnownOwnHealth(Vec2 Position, int Hp);

    private sealed record MinimapPing(Vec2 Position, MinimapPingKind Kind, int ExpiresAtTick, int DurationTicks);

    private enum MinimapPingKind
    {
        Attack,
        ManualAttack,
        Upgrade
    }

    private const int ReplayPageSize = 8;
}
