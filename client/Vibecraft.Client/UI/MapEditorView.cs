using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client.UI;

public enum EditorToolTab
{
    Terrain,
    Elevation,
    Objects,
    Entities,
    Areas,
    Triggers,
    MapPlayers
}

public enum TerrainBrushMode
{
    Brush,
    Rect,
    Line,
    Fill
}

public enum EditorObjectTool
{
    Select,
    StartSlot,
    LoamNode,
    LumenNode,
    StampMainBase,
    StampExpansion,
    Watchtower,
    Destructible,
    Eraser
}

public enum EditorEntityKind
{
    Unit,
    Building
}

public enum EditorSelectionKind
{
    None,
    Start,
    Node,
    Watchtower,
    Destructible,
    PreplacedUnit,
    PreplacedBuilding,
    Area,
    BaseSite
}

public sealed record EditorSelection(
    EditorSelectionKind Kind,
    string Key = "",
    int Index = -1)
{
    public static EditorSelection None { get; } = new(EditorSelectionKind.None);
}

public sealed record NewMapRequest(
    string Id,
    string Name,
    int Width,
    int Height,
    string Biome,
    MapSymmetryMode Symmetry,
    bool AutoStampBases);

[Flags]
public enum MapEditorChangeKind
{
    None = 0,
    Terrain = 1 << 0,
    Objects = 1 << 1,
    Entities = 1 << 2,
    Areas = 1 << 3,
    Triggers = 1 << 4,
    TriggersSoft = 1 << 5,
    Players = 1 << 6,
    Metadata = 1 << 7,
    History = 1 << 8,
    Selection = 1 << 9,
    Resize = 1 << 10,
    Camera = 1 << 11,
    Open = 1 << 12,
    Story = 1 << 13,
    Objectives = 1 << 14,
    Sequences = 1 << 15,
    CameraShots = 1 << 16,
    Barks = 1 << 17,
    Props = 1 << 18,
    QuietZones = 1 << 19,
    Roster = 1 << 20,
    Manifest = 1 << 21,
    All = ~0
}

public partial class MapEditorView : Control
{
    public static readonly string[] BiomeIds =
    {
        "origin_land",
        "heartgrove",
        "chorus_sanctum",
        "thin_margin",
        "hearthline_meadow",
        "drowned_terrace",
        "highland_canal",
        "glass_flats",
        "ember_basin",
        "ninefold_sanctum"
    };

    private static readonly string[] BiomeNames =
    {
        "Origin Land (Earthans)",
        "Heartgrove (Choir)",
        "Chorus Sanctum (Rorgh)",
        "Thin Margin (Unwritten)",
        "Hearthline Meadow (legacy)",
        "Drowned Terrace (legacy)",
        "Highland Canal (legacy)",
        "Glass Flats (legacy)",
        "Ember Basin (legacy)",
        "Ninefold Sanctum"
    };

    private static readonly string[] RaceIds = { "earthans", "choir", "rorgh", "unwritten" };
    private static readonly string[] RaceNames = { "Earthans", "Choir", "Rorgh", "Unwritten" };
    private static readonly string[] TerrainNames = { "Land", "Shallow", "Deep", "Bridge", "Cliff" };
    private static readonly TerrainKind[] TerrainKinds =
    {
        TerrainKind.Land,
        TerrainKind.ShallowWater,
        TerrainKind.DeepWater,
        TerrainKind.Bridge,
        TerrainKind.Cliff
    };

    private static readonly string[] ConditionKindNames =
    {
        "Unit In Area",
        "Building In Area",
        "Elapsed Ticks",
        "Unit Count",
        "Building Count",
        "Player Resources",
        "Watchtower Controlled",
        "Destructible Destroyed",
        "Variable Compare",
        "Trigger Fired",
        "Objective State",
        "Story Sequence Finished",
        "Unit Health % Below",
        "Unit Dead",
        "Story Choice Selected",
        "Campaign Flag Compare",
        "Difficulty Compare",
        "Quiet Zone State"
    };

    private static readonly string[] TaskKindNames =
    {
        "Attack-Move Units",
        "Move Units",
        "Patrol Units",
        "Hold Units",
        "Stop Units",
        "Spawn Units",
        "Spawn Building",
        "Remove Units",
        "Grant Resources",
        "Show Message",
        "Ping Minimap",
        "Reveal Area",
        "Set Variable",
        "Set Trigger Enabled",
        "End Match",
        "Play Story Sequence",
        "Show Dialogue",
        "Show Story Choice",
        "Play Bark",
        "Camera Shot",
        "End Camera Shot",
        "Letterbox",
        "Fade Screen",
        "Set HUD Visible",
        "Play Audio",
        "Set Music Mood",
        "Set Atmosphere",
        "Spawn VFX Cue",
        "Lock Input",
        "Unlock Input",
        "Add Objective",
        "Complete Objective",
        "Fail Objective",
        "Update Objective Counter",
        "Choreograph Units",
        "Set AI Paused",
        "Unlock Roster",
        "Set Campaign Flag",
        "Modify Terrain",
        "Set Quiet Zone"
    };

    private static readonly string[] OperatorTokens = { ">=", ">", "==", "!=", "<=", "<" };
    private static readonly string[] ControllerNames = { "Default", "Human", "AI", "Scripted" };
    private static readonly string[] AreaColorSwatches =
    {
        "#55d6ff",
        "#f5c45b",
        "#ff7568",
        "#7fe0a5",
        "#c79bff",
        "#ff86c8"
    };

    private static readonly Color[] MinimapStartColors =
    {
        new("55d6ff"), new("ff7568"), new("f5c45b"), new("7fe0a5"),
        new("c79bff"), new("ff86c8"), new("6fa8ff"), new("ff9e4f"), new("c9ee63")
    };

    private static readonly string[] OwnerTokens = BuildOwnerTokens();

    private static string[] BuildOwnerTokens()
    {
        var tokens = new List<string> { "any", "player", "ally", "enemy" };
        for (var i = 0; i <= 8; i++)
        {
            tokens.Add($"slot:{i}");
        }

        for (var i = 0; i <= 8; i++)
        {
            tokens.Add($"team:{i}");
        }

        return tokens.ToArray();
    }

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private MatchCatalog? _catalog;
    private string _customMapsDir = string.Empty;
    private MapEditorSession? _session;
    private MapValidationReport? _validation;
    private IReadOnlyList<MapCatalogEntry> _entries = Array.Empty<MapCatalogEntry>();
    private EditorSelection _selection = EditorSelection.None;
    private bool _bridgeRunning;
    private int _bridgePort;
    private bool _built;

    // Top toolbar controls.
    private Button? _undoButton;
    private Button? _redoButton;
    private Button? _symmetryButton;
    private Button? _gridButton;
    private Button? _elevButton;
    private Button? _areasOverlayButton;
    private Button? _triggersOverlayButton;
    private Button? _validateButton;
    private Button? _mcpButton;
    private Label? _statusLabel;
    private Label? _titleLabel;

    // Docks.
    private VBoxContainer? _leftContent;
    private ScrollContainer? _leftScroll;
    private VBoxContainer? _rightBox;
    private VBoxContainer? _inspectorHost;
    private VBoxContainer? _validationHost;
    private EditorMinimapControl? _minimap;
    private Control? _modalLayer;
    private PanelContainer? _modalPanel;

    // Editor tool state.
    private EditorToolTab _activeTab = EditorToolTab.Terrain;
    private TerrainKind _terrainKind = TerrainKind.Land;
    private TerrainBrushMode _terrainMode = TerrainBrushMode.Brush;
    private int _terrainRadius = 1;
    private ElevationEditOp _elevationOp = ElevationEditOp.SetTier;
    private byte _elevationTier = 1;
    private int _elevationRadius = 1;
    private EditorObjectTool _objectTool = EditorObjectTool.Select;
    private int _objectSlot;
    private int _nodeAmount = 900;
    private double _towerVision = 10.0;
    private int _rockHp = 240;
    private int _entityOwnerSlot;
    private int _entityRaceFilter;
    private EditorEntityKind _entityKind = EditorEntityKind.Unit;
    private string? _selectedEntityType;
    private string _entityTag = string.Empty;
    private string _entityInitialOrder = "idle";
    private MapAreaShape _areaDrawShape = MapAreaShape.Rect;
    private string? _selectedTriggerId;
    private bool _showGrid = true;
    private bool _showElevation = true;
    private bool _showAreas = true;
    private bool _showTriggers = true;
    private bool _validationExpanded = true;
    private string _statusText = "Map Editor ready.";

    // Modal state.
    private string _modalKind = string.Empty;
    private MapCategory _openCategory = MapCategory.Skirmish;
    private string _openSearch = string.Empty;
    private int _newWidth = 40;
    private int _newHeight = 24;
    private string _newBiome = "hearthline_meadow";
    private MapSymmetryMode _newSymmetry = MapSymmetryMode.None;
    private bool _newAutoStampBases = true;

    // Callbacks into Main.MapEditor.cs.
    public Action? OnNewRequested { get; set; }
    public Action? OnOpenRequested { get; set; }
    public Action? OnSaveRequested { get; set; }
    public Action? OnSaveAsRequested { get; set; }
    public Action? OnUndoRequested { get; set; }
    public Action? OnRedoRequested { get; set; }
    public Action? OnPlaytestRequested { get; set; }
    public Action? OnMenuRequested { get; set; }
    public Action? OnBridgeToggleRequested { get; set; }
    public Action<MapEditorChangeKind>? OnDocumentMutated { get; set; }
    public Action? OnStateChanged { get; set; }
    public Action<EditorSelection>? OnSelectionChanged { get; set; }
    public Action<Vec2>? OnFocusWorld { get; set; }
    public Action<Action<string>>? OnBeginAreaPick { get; set; }
    public Action<MapCatalogEntry>? OnOpenCatalogEntry { get; set; }
    public Action<NewMapRequest>? OnNewMapConfirmed { get; set; }
    public Action<string>? OnSaveAsConfirmed { get; set; }
    public Action<string>? OnStatusMessage { get; set; }

    // Public tool state read by Main.MapEditor.cs.
    public EditorToolTab ActiveLeftTab => _activeTab;
    public TerrainKind TerrainKind => _terrainKind;
    public TerrainBrushMode TerrainMode => _terrainMode;
    public int TerrainRadius => _terrainRadius;
    public ElevationEditOp ElevationOp => _elevationOp;
    public byte ElevationTier => _elevationTier;
    public int ElevationRadius => _elevationRadius;
    public EditorObjectTool ObjectTool => _objectTool;
    public int ObjectSlot => _objectSlot;
    public int NodeAmount => _nodeAmount;
    public double TowerVision => _towerVision;
    public int RockHp => _rockHp;
    public int EntityOwnerSlot => _entityOwnerSlot;
    public int EntityRaceFilter => _entityRaceFilter;
    public EditorEntityKind EntityKind => _entityKind;
    public string? SelectedEntityType => _selectedEntityType;
    public string EntityTag => _entityTag;
    public string EntityInitialOrder => _entityInitialOrder;
    public MapAreaShape AreaDrawShape => _areaDrawShape;
    public string? SelectedTriggerId => _selectedTriggerId;
    public string? SelectedAreaId => _selection.Kind == EditorSelectionKind.Area ? _selection.Key : null;
    public bool ShowGrid => _showGrid;
    public bool ShowElevation => _showElevation;
    public bool ShowAreas => _showAreas;
    public bool ShowTriggers => _showTriggers;
    public bool ValidationExpanded => _validationExpanded;
    public bool IsModalOpen => _modalLayer?.Visible == true;
    public bool IsTextInputFocused => GetViewport()?.GuiGetFocusOwner() is LineEdit or TextEdit;
    public bool BridgeRunning => _bridgeRunning;
    public int BridgePort => _bridgePort;
    public EditorMinimapControl? Minimap => _minimap;

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        MatchCatalog catalog,
        string customMapsDir)
    {
        _palette = palette;
        _fonts = fonts;
        _catalog = catalog;
        _customMapsDir = customMapsDir;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = false;
        _built = true;
        BuildShell();
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (!_built)
        {
            return;
        }

        var wasModal = IsModalOpen;
        var modalKind = _modalKind;
        BuildShell();
        if (wasModal && modalKind.Length > 0)
        {
            if (modalKind == "open")
            {
                ShowOpenModal();
            }
            else if (modalKind == "new")
            {
                ShowNewMapModal();
            }
            else if (modalKind == "saveas")
            {
                ShowSaveAsModal();
            }
        }

        if (_session is not null && _validation is not null)
        {
            Refresh(_session, _validation, _entries, _selection, _bridgeRunning, _bridgePort);
        }
    }

    public void Refresh(
        MapEditorSession session,
        MapValidationReport validation,
        IReadOnlyList<MapCatalogEntry> entries,
        EditorSelection selection,
        bool bridgeRunning,
        int bridgePort,
        bool rebuildMinimap = true,
        bool rebuildLeft = true)
    {
        _session = session;
        _validation = validation;
        _entries = entries;
        _selection = selection;
        _bridgeRunning = bridgeRunning;
        _bridgePort = bridgePort;
        if (!_built)
        {
            return;
        }

        if (rebuildMinimap)
        {
            _minimap?.UpdateDocument(session.Document);
        }

        RefreshToolbar();
        if (rebuildLeft)
        {
            RefreshLeftDock();
        }

        RefreshRightDock();
        RefreshStoryBottomDrawer();
        if (_statusLabel is not null)
        {
            _statusLabel.Text = _statusText;
        }
    }

    public void SetActiveToolTab(EditorToolTab tab)
    {
        _activeTab = tab;
        if (_built)
        {
            RefreshLeftDock();
        }
    }

    public void SetStatus(string message)
    {
        _statusText = message;
        if (_statusLabel is not null)
        {
            _statusLabel.Text = message;
        }
    }

    public void SetAreaPickPending(bool pending)
    {
        if (_statusLabel is not null)
        {
            _statusLabel.Text = pending ? "PICK AREA: click an area on the map (Esc cancels)." : _statusText;
        }
    }

    public void UpdateCameraBounds(Rect2? worldRect)
    {
        if (_minimap is not null)
        {
            _minimap.CameraBounds = worldRect;
            _minimap.QueueRedraw();
        }
    }

    public void SetSelection(EditorSelection selection)
    {
        _selection = selection;
        if (_built)
        {
            RefreshRightDock();
            RefreshLeftDock();
        }
    }

    public void CloseModal()
    {
        if (_modalLayer is null)
        {
            return;
        }

        _modalLayer.Visible = false;
        _modalKind = string.Empty;
        HearthlineUi.ClearChildren(_modalPanel!);
    }

    public void ShowOpenModal()
    {
        if (!_built)
        {
            return;
        }

        _modalKind = "open";
        BuildModalShell("OPEN MAP", 920, 600);
        var shellBox = (VBoxContainer)_modalPanel!.GetChild(0);
        _modalPaneHost = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _modalPaneHost.AddThemeConstantOverride("separation", 6);
        shellBox.AddChild(_modalPaneHost);
        RefreshOpenModal();
    }

    public void ShowNewMapModal()
    {
        if (!_built)
        {
            return;
        }

        _modalKind = "new";
        BuildModalShell("NEW MAP", 520, 420);
        var box = (VBoxContainer)_modalPanel!.GetChild(0);
        box.AddChild(Section("MAP IDENTITY"));

        var idEdit = MakeLineEdit("new_map", _ => { }, "map_id");
        box.AddChild(LabeledRow("ID", idEdit, ref _newMapIdEdit));
        var nameEdit = MakeLineEdit("New Map", _ => { }, "New Map");
        box.AddChild(LabeledRow("Name", nameEdit, ref _newMapNameEdit));

        var widthSpin = MakeSpin(24, 128, 1, _newWidth, value => _newWidth = (int)value);
        box.AddChild(LabeledRow("Width", widthSpin));
        var heightSpin = MakeSpin(24, 128, 1, _newHeight, value => _newHeight = (int)value);
        box.AddChild(LabeledRow("Height", heightSpin));

        var biomeOption = MakeOption(BiomeNames, Array.IndexOf(BiomeIds, _newBiome), index =>
        {
            _newBiome = BiomeIds[Math.Clamp(index, 0, BiomeIds.Length - 1)];
        });
        box.AddChild(LabeledRow("Biome", biomeOption));

        var symmetryOption = MakeOption(
            new[] { "None", "180°", "90°", "Mirror X", "Mirror Y" },
            (int)_newSymmetry,
            index => _newSymmetry = (MapSymmetryMode)Math.Clamp(index, 0, 4));
        box.AddChild(LabeledRow("Symmetry", symmetryOption));

        var autoStamp = MakeCheck("Auto-Stamp 2P Main Bases", _newAutoStampBases, value => _newAutoStampBases = value);
        box.AddChild(autoStamp);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        var create = HearthlineUi.Button(_palette, _fonts, "CREATE MAP", () =>
        {
            var id = SanitizeMapId(_newMapIdEdit?.Text ?? "new_map");
            var name = string.IsNullOrWhiteSpace(_newMapNameEdit?.Text) ? id : _newMapNameEdit!.Text.Trim();
            _newWidth = Math.Clamp(_newWidth, 24, 128);
            _newHeight = Math.Clamp(_newHeight, 24, 128);
            CloseModal();
            OnNewMapConfirmed?.Invoke(new NewMapRequest(
                id,
                name,
                _newWidth,
                _newHeight,
                _newBiome,
                _newSymmetry,
                _newAutoStampBases));
        }, primary: true, fontSize: 12, displayFont: true);
        create.CustomMinimumSize = new Vector2(180, 34);
        buttons.AddChild(create);
        var cancel = HearthlineUi.Button(_palette, _fonts, "CANCEL", CloseModal, fontSize: 12);
        cancel.CustomMinimumSize = new Vector2(120, 34);
        buttons.AddChild(cancel);
        box.AddChild(buttons);
    }

    private LineEdit? _newMapIdEdit;
    private LineEdit? _newMapNameEdit;

    public void ShowSaveAsModal()
    {
        if (!_built || _session is null)
        {
            return;
        }

        _modalKind = "saveas";
        BuildModalShell("SAVE MAP AS", 620, 220);
        var box = (VBoxContainer)_modalPanel!.GetChild(0);
        box.AddChild(Section("DESTINATION (.vcmap.json)"));
        var defaultPath = Path.Combine(_customMapsDir, $"{_session.Document.Id}.vcmap.json");
        var pathEdit = MakeLineEdit(defaultPath, _ => { }, "C:/maps/my_map.vcmap.json");
        box.AddChild(pathEdit);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        var save = HearthlineUi.Button(_palette, _fonts, "SAVE", () =>
        {
            var path = string.IsNullOrWhiteSpace(pathEdit.Text) ? defaultPath : pathEdit.Text.Trim();
            CloseModal();
            OnSaveAsConfirmed?.Invoke(path);
        }, primary: true, fontSize: 12, displayFont: true);
        save.CustomMinimumSize = new Vector2(140, 34);
        buttons.AddChild(save);
        var cancel = HearthlineUi.Button(_palette, _fonts, "CANCEL", CloseModal, fontSize: 12);
        cancel.CustomMinimumSize = new Vector2(120, 34);
        buttons.AddChild(cancel);
        box.AddChild(buttons);
    }

    private void BuildModalShell(string titleText, int width, int height)
    {
        if (_modalLayer is null || _modalPanel is null)
        {
            return;
        }

        _modalLayer.Visible = true;
        HearthlineUi.ClearChildren(_modalPanel);
        _modalPanel.Position = new Vector2((1280f - width) / 2f, MathF.Max(24f, (720f - height) / 2f));
        _modalPanel.Size = new Vector2(width, height);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _modalPanel.AddChild(box);
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        var title = HearthlineUi.Label(_palette, _fonts, titleText, 20, _palette.GoldBright, display: true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        var close = MakeButton("X", CloseModal, fontSize: 11);
        close.CustomMinimumSize = new Vector2(34, 28);
        header.AddChild(close);
        box.AddChild(header);
        box.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.35f), 0, 0, 100, 1f));
    }

    private void RefreshOpenModal()
    {
        if (_modalPaneHost is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_modalPaneHost);
        var counts = new Dictionary<MapCategory, int>
        {
            [MapCategory.Skirmish] = 0,
            [MapCategory.Campaign] = 0,
            [MapCategory.Coop] = 0,
            [MapCategory.Custom] = 0
        };
        foreach (var entry in _entries)
        {
            if (counts.ContainsKey(entry.Category))
            {
                counts[entry.Category]++;
            }
        }

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 4);
        foreach (var (category, label) in new[]
                 {
                     (MapCategory.Skirmish, "SKIRMISH"),
                     (MapCategory.Campaign, "CAMPAIGN"),
                     (MapCategory.Coop, "CO-OP"),
                     (MapCategory.Custom, "CUSTOM")
                 })
        {
            var tab = MakeButton($"{label} ({counts[category]})", () =>
            {
                _openCategory = category;
                RefreshOpenModal();
            }, selected: _openCategory == category, fontSize: 10);
            tab.CustomMinimumSize = new Vector2(152, 28);
            tabs.AddChild(tab);
        }

        _modalPaneHost.AddChild(tabs);
        var searchRow = new HBoxContainer();
        searchRow.AddThemeConstantOverride("separation", 6);
        var search = MakeLineEdit(_openSearch, value =>
        {
            _openSearch = value;
            RefreshOpenModal();
        }, "Search maps by id, name, biome...");
        search.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        searchRow.AddChild(search);
        _modalPaneHost.AddChild(searchRow);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 430),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _modalPaneHost.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);
        var query = _openSearch.Trim();
        var filtered = _entries
            .Where(entry => entry.Category == _openCategory)
            .Where(entry => query.Length == 0 ||
                            entry.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            (entry.Biome ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.Id, StringComparer.Ordinal)
            .ToArray();
        if (filtered.Length == 0)
        {
            list.AddChild(HearthlineUi.Label(_palette, _fonts, "No maps match this filter.", 12, _palette.Muted));
        }

        foreach (var entry in filtered)
        {
            var captured = entry;
            var label = $"{entry.Name}   ·   {entry.Id}   ·   {entry.Width}×{entry.Height}   ·   " +
                        $"{entry.Biome ?? "default"}   ·   triggers {entry.TriggerCount}" +
                        (entry.IsReadOnly ? "   ·   built-in" : "   ·   custom");
            var button = MakeButton(label, () =>
            {
                CloseModal();
                OnOpenCatalogEntry?.Invoke(captured);
            }, fontSize: 11);
            button.CustomMinimumSize = new Vector2(0, 32);
            button.Alignment = HorizontalAlignment.Left;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.TooltipText = entry.FilePath;
            list.AddChild(button);
        }
    }

    private VBoxContainer? _modalPaneHost;

    // ---------------------------------------------------------------------
    // Shell construction
    // ---------------------------------------------------------------------

    private void BuildShell()
    {
        HearthlineUi.ClearChildren(this);
        _undoButton = null;
        _redoButton = null;
        _symmetryButton = null;
        _gridButton = null;
        _elevButton = null;
        _areasOverlayButton = null;
        _triggersOverlayButton = null;
        _validateButton = null;
        _mcpButton = null;
        _statusLabel = null;
        _titleLabel = null;
        _leftContent = null;
        _leftScroll = null;
        _rightBox = null;
        _inspectorHost = null;
        _validationHost = null;
        _minimap = null;
        _modalLayer = null;
        _modalPanel = null;
        _modalPaneHost = null;
        ResetStoryStudioShellReferences();

        // Top toolbar (48px tall, stops mouse input).
        var topPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.96f), new Color(_palette.PanelBorder, 0.95f), 1, 0);
        SetPanelMargins(topPanel, 0, 0, 0, 0);
        topPanel.Position = Vector2.Zero;
        topPanel.Size = new Vector2(1280, 48);
        topPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(topPanel);

        var topRow = new HBoxContainer { Position = new Vector2(6, 6), Size = new Vector2(1268, 36) };
        topRow.AddThemeConstantOverride("separation", 4);
        topPanel.AddChild(topRow);
        _topRow = topRow;

        topRow.AddChild(TopButton("NEW", () => OnNewRequested?.Invoke(), 44));
        topRow.AddChild(TopButton("OPEN", () => OnOpenRequested?.Invoke(), 48));
        topRow.AddChild(TopButton("SAVE", () => OnSaveRequested?.Invoke(), 46));
        topRow.AddChild(TopButton("SAVE AS", () => OnSaveAsRequested?.Invoke(), 60));
        _undoButton = TopButton("UNDO", () => OnUndoRequested?.Invoke(), 48);
        topRow.AddChild(_undoButton);
        _redoButton = TopButton("REDO", () => OnRedoRequested?.Invoke(), 48);
        topRow.AddChild(_redoButton);
        _symmetryButton = TopButton("SYM: OFF", CycleSymmetry, 86);
        topRow.AddChild(_symmetryButton);
        _gridButton = TopButton("GRID", () => ToggleOverlay(0), 46);
        topRow.AddChild(_gridButton);
        _elevButton = TopButton("ELEV", () => ToggleOverlay(1), 46);
        topRow.AddChild(_elevButton);
        _areasOverlayButton = TopButton("AREAS", () => ToggleOverlay(2), 52);
        topRow.AddChild(_areasOverlayButton);
        _triggersOverlayButton = TopButton("TRIGGERS", () => ToggleOverlay(3), 64);
        topRow.AddChild(_triggersOverlayButton);
        _storyButton = TopButton("STORY", () => SetStoryStudioMode(!_storyStudioMode), 58);
        topRow.AddChild(_storyButton);
        _validateButton = TopButton("VALIDATE", () =>
        {
            _validationExpanded = !_validationExpanded;
            RefreshRightDock();
        }, 130);
        topRow.AddChild(_validateButton);
        _mcpButton = TopButton("MCP: OFF", () => OnBridgeToggleRequested?.Invoke(), 88);
        topRow.AddChild(_mcpButton);
        var playtest = TopButton("PLAYTEST", () => OnPlaytestRequested?.Invoke(), 76, primary: true);
        topRow.AddChild(playtest);
        topRow.AddChild(TopButton("MENU", () => OnMenuRequested?.Invoke(), 48));

        // Left tool dock (268px wide).
        var leftPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.94f), new Color(_palette.PanelBorder, 0.9f), 1, 0);
        SetPanelMargins(leftPanel, 0, 0, 0, 0);
        leftPanel.Position = new Vector2(0, 48);
        leftPanel.Size = new Vector2(268, 672);
        leftPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(leftPanel);
        _leftPanel = leftPanel;
        _leftScroll = new ScrollContainer
        {
            Position = Vector2.Zero,
            Size = new Vector2(268, 672),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = MouseFilterEnum.Stop
        };
        leftPanel.AddChild(_leftScroll);
        _leftContent = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(254, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _leftContent.AddThemeConstantOverride("separation", 4);
        _leftScroll.AddChild(_leftContent);

        // Right dock (220px wide).
        var rightPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.94f), new Color(_palette.PanelBorder, 0.9f), 1, 0);
        SetPanelMargins(rightPanel, 0, 0, 0, 0);
        rightPanel.Position = new Vector2(1060, 48);
        rightPanel.Size = new Vector2(220, 672);
        rightPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(rightPanel);
        _rightPanel = rightPanel;
        var rightScroll = new ScrollContainer
        {
            Position = Vector2.Zero,
            Size = new Vector2(220, 672),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = MouseFilterEnum.Stop
        };
        rightPanel.AddChild(rightScroll);
        _rightScroll = rightScroll;
        _rightBox = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(206, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _rightBox.AddThemeConstantOverride("separation", 6);
        rightScroll.AddChild(_rightBox);
        _minimap = new EditorMinimapControl
        {
            CustomMinimumSize = new Vector2(196, 140),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Stop
        };
        _minimap.OnFocusWorld = world => OnFocusWorld?.Invoke(world);
        _rightBox.AddChild(_minimap);
        _inspectorHost = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _inspectorHost.AddThemeConstantOverride("separation", 4);
        _rightBox.AddChild(_inspectorHost);
        _validationHost = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _validationHost.AddThemeConstantOverride("separation", 3);
        _rightBox.AddChild(_validationHost);

        // Bottom Timeline / Visual Narrative Node Graph drawer (Story Studio only).
        _bottomPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.95f), new Color(_palette.PanelBorder, 0.92f), 1, 0);
        SetPanelMargins(_bottomPanel, 0, 0, 0, 0);
        _bottomPanel.Position = new Vector2(220, 540);
        _bottomPanel.Size = new Vector2(820, 180);
        _bottomPanel.MouseFilter = MouseFilterEnum.Stop;
        _bottomPanel.Visible = false;
        AddChild(_bottomPanel);
        var bottomBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        bottomBox.AddThemeConstantOverride("separation", 2);
        _bottomPanel.AddChild(bottomBox);
        _bottomHeader = new HBoxContainer { CustomMinimumSize = new Vector2(0, 24) };
        _bottomHeader.AddThemeConstantOverride("separation", 4);
        bottomBox.AddChild(_bottomHeader);
        _bottomHost = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        bottomBox.AddChild(_bottomHost);
        _bottomScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _bottomContent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _bottomContent.AddThemeConstantOverride("separation", 4);
        _bottomScroll.AddChild(_bottomContent);
        _bottomHost.AddChild(_bottomScroll);

        _statusLabel = HearthlineUi.Label(_palette, _fonts, _statusText, 11, _palette.GoldBright);
        _statusLabel.Position = new Vector2(282, 54);
        _statusLabel.Size = new Vector2(760, 20);
        _statusLabel.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
        _statusLabel.AddThemeConstantOverride("shadow_offset_x", 1);
        _statusLabel.AddThemeConstantOverride("shadow_offset_y", 1);
        _statusLabel.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_statusLabel);

        _modalLayer = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Stop,
            Visible = false
        };
        AddChild(_modalLayer);
        _modalPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.99f), new Color(_palette.Gold, 0.65f), 2, 10);
        SetPanelMargins(_modalPanel, 16, 12, 16, 12);
        _modalLayer.AddChild(_modalPanel);

        ApplyWorkspaceLayout();
        if (_session is not null && _validation is not null)
        {
            Refresh(_session, _validation, _entries, _selection, _bridgeRunning, _bridgePort, rebuildMinimap: true, rebuildLeft: true);
        }
    }

    private void SetPanelMargins(PanelContainer panel, int left, int top, int right, int bottom)
    {
        if (panel.GetThemeStylebox("panel") is StyleBoxFlat style)
        {
            style.ContentMarginLeft = left;
            style.ContentMarginTop = top;
            style.ContentMarginRight = right;
            style.ContentMarginBottom = bottom;
        }
    }

    private Button TopButton(string text, Action onPressed, int width, bool primary = false, bool danger = false, bool selected = false)
    {
        var button = HearthlineUi.Button(_palette, _fonts, text, onPressed, primary, danger, 10, false, selected);
        button.CustomMinimumSize = new Vector2(width, 32);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.TooltipText = text;
        TightenButton(button);
        return button;
    }

    private void TightenButton(Button button)
    {
        foreach (var styleName in new[] { "normal", "hover", "pressed", "disabled" })
        {
            if (button.GetThemeStylebox(styleName) is StyleBoxFlat style)
            {
                style.ContentMarginLeft = 4;
                style.ContentMarginRight = 4;
                style.ContentMarginTop = 2;
                style.ContentMarginBottom = 2;
            }
        }
    }

    private void RestyleButton(Button button, bool selected = false, bool primary = false, bool danger = false)
    {
        HearthlineUi.StyleButton(button, _palette, _fonts, primary, danger, 10, false, selected);
        TightenButton(button);
    }

    private void RefreshToolbar()
    {
        if (_session is null)
        {
            return;
        }

        if (_undoButton is not null)
        {
            _undoButton.Disabled = !_session.CanUndo;
            RestyleButton(_undoButton);
        }

        if (_redoButton is not null)
        {
            _redoButton.Disabled = !_session.CanRedo;
            RestyleButton(_redoButton);
        }

        if (_symmetryButton is not null)
        {
            _symmetryButton.Text = $"SYM: {SymmetryLabel(_session.Symmetry)}";
            RestyleButton(_symmetryButton);
        }

        if (_gridButton is not null) { RestyleButton(_gridButton, selected: _showGrid); }
        if (_elevButton is not null) { RestyleButton(_elevButton, selected: _showElevation); }
        if (_areasOverlayButton is not null) { RestyleButton(_areasOverlayButton, selected: _showAreas); }
        if (_triggersOverlayButton is not null) { RestyleButton(_triggersOverlayButton, selected: _showTriggers); }

        if (_validateButton is not null)
        {
            var errors = _validation?.ErrorCount ?? 0;
            var warnings = _validation?.WarningCount ?? 0;
            _validateButton.Text = _validation is null
                ? "VALIDATE"
                : errors > 0
                    ? $"{errors} ERR / {warnings} WARN"
                    : warnings > 0
                        ? $"OK / {warnings} WARN"
                        : "OK";
            RestyleButton(_validateButton, selected: errors == 0 && warnings == 0, danger: errors > 0);
            _validateButton.AddThemeColorOverride(
                "font_color",
                errors > 0 ? _palette.Danger : warnings > 0 ? _palette.GoldBright : _palette.Jade);
        }

        if (_mcpButton is not null)
        {
            _mcpButton.Text = _bridgeRunning ? $"MCP: :{_bridgePort}" : "MCP: OFF";
            RestyleButton(_mcpButton, selected: _bridgeRunning);
        }

        if (_storyButton is not null)
        {
            _storyButton.Text = _storyStudioMode ? "STORY ●" : "STORY";
            RestyleButton(_storyButton, selected: _storyStudioMode);
        }
    }

    private static string SymmetryLabel(MapSymmetryMode mode) => mode switch
    {
        MapSymmetryMode.Rotational180 => "180°",
        MapSymmetryMode.Rotational90 => "90°",
        MapSymmetryMode.MirrorX => "MIR-X",
        MapSymmetryMode.MirrorY => "MIR-Y",
        _ => "OFF"
    };

    private void CycleSymmetry()
    {
        if (_session is null)
        {
            return;
        }

        _session.Symmetry = _session.Symmetry switch
        {
            MapSymmetryMode.None => MapSymmetryMode.Rotational180,
            MapSymmetryMode.Rotational180 => MapSymmetryMode.Rotational90,
            MapSymmetryMode.Rotational90 => MapSymmetryMode.MirrorX,
            MapSymmetryMode.MirrorX => MapSymmetryMode.MirrorY,
            _ => MapSymmetryMode.None
        };
        OnStatusMessage?.Invoke($"Symmetry: {_session.Symmetry}");
        NotifyDocument(MapEditorChangeKind.Metadata);
    }

    private void ToggleOverlay(int which)
    {
        switch (which)
        {
            case 0: _showGrid = !_showGrid; break;
            case 1: _showElevation = !_showElevation; break;
            case 2: _showAreas = !_showAreas; break;
            default: _showTriggers = !_showTriggers; break;
        }

        RefreshToolbar();
        OnStateChanged?.Invoke();
    }

    private void NotifyDocument(MapEditorChangeKind kind)
    {
        if (_session is not null)
        {
            if (_validation is null)
            {
                // Main recomputes validation before refreshing the view.
            }
        }

        OnDocumentMutated?.Invoke(kind);
    }

    // ---------------------------------------------------------------------
    // Common control helpers
    // ---------------------------------------------------------------------

    private Label Section(string text) =>
        HearthlineUi.Label(_palette, _fonts, text, 10, _palette.Gold, mono: true);

    private Label Hint(string text) =>
        HearthlineUi.Label(_palette, _fonts, text, 9, _palette.Muted, wrap: true);

    private Button MakeButton(
        string text,
        Action onPressed,
        bool selected = false,
        bool primary = false,
        bool danger = false,
        int fontSize = 10)
    {
        var button = HearthlineUi.Button(_palette, _fonts, text, onPressed, primary, danger, fontSize, false, selected);
        TightenButton(button);
        return button;
    }

    private HBoxContainer LabeledRow(string label, Control control, ref LineEdit? editSlot)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        var labelControl = HearthlineUi.Label(_palette, _fonts, label, 10, _palette.Muted);
        labelControl.CustomMinimumSize = new Vector2(64, 0);
        row.AddChild(labelControl);
        control.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(control);
        if (control is LineEdit lineEdit)
        {
            editSlot = lineEdit;
        }

        return row;
    }

    private HBoxContainer LabeledRow(string label, Control control)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        var labelControl = HearthlineUi.Label(_palette, _fonts, label, 10, _palette.Muted);
        labelControl.CustomMinimumSize = new Vector2(64, 0);
        row.AddChild(labelControl);
        control.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(control);
        return row;
    }

    private LineEdit MakeLineEdit(string initial, Action<string> commit, string placeholder = "")
    {
        var edit = new LineEdit
        {
            Text = initial,
            PlaceholderText = placeholder,
            CustomMinimumSize = new Vector2(0, 24),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        if (_fonts.Body is not null)
        {
            edit.AddThemeFontOverride("font", _fonts.Body);
        }

        edit.AddThemeFontSizeOverride("font_size", 11);
        edit.AddThemeColorOverride("font_color", _palette.Text);
        edit.AddThemeStyleboxOverride(
            "normal",
            HearthlineUi.PanelStyle(_palette, new Color(0.04f, 0.065f, 0.095f, 0.96f), new Color(_palette.PanelBorder, 0.9f), 1, 4));
        var last = initial;
        void TryCommit()
        {
            if (string.Equals(edit.Text, last, StringComparison.Ordinal))
            {
                return;
            }

            last = edit.Text;
            commit(last);
        }

        edit.TextSubmitted += _ => TryCommit();
        edit.FocusExited += TryCommit;
        return edit;
    }

    private SpinBox MakeSpin(double min, double max, double step, double value, Action<double> onChanged)
    {
        var spin = new SpinBox
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            Value = Math.Clamp(value, min, max),
            Rounded = step >= 1,
            CustomMinimumSize = new Vector2(70, 24),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        if (_fonts.Body is not null)
        {
            spin.AddThemeFontOverride("font", _fonts.Body);
        }

        spin.AddThemeFontSizeOverride("font_size", 11);
        spin.ValueChanged += amount => onChanged(amount);
        return spin;
    }

    private OptionButton MakeOption(string[] items, int selected, Action<int> onSelected)
    {
        var option = new OptionButton
        {
            CustomMinimumSize = new Vector2(0, 24),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true
        };
        foreach (var item in items)
        {
            option.AddItem(item);
        }

        if (selected >= 0 && selected < items.Length)
        {
            option.Selected = selected;
        }

        if (_fonts.Body is not null)
        {
            option.AddThemeFontOverride("font", _fonts.Body);
        }

        option.AddThemeFontSizeOverride("font_size", 11);
        option.AddThemeColorOverride("font_color", _palette.Text);
        option.AddThemeColorOverride("font_hover_color", _palette.GoldBright);
        option.AddThemeColorOverride("font_pressed_color", _palette.GoldBright);
        option.AddThemeStyleboxOverride(
            "normal",
            HearthlineUi.PanelStyle(_palette, new Color(0.045f, 0.07f, 0.10f, 0.96f), new Color(_palette.PanelBorder, 0.85f), 1, 4));
        option.AddThemeStyleboxOverride(
            "hover",
            HearthlineUi.PanelStyle(_palette, new Color(0.08f, 0.12f, 0.16f, 0.98f), _palette.GoldBright, 1, 4));
        option.AddThemeStyleboxOverride(
            "pressed",
            HearthlineUi.PanelStyle(_palette, new Color(0.10f, 0.15f, 0.20f, 1f), _palette.GoldBright, 1, 4));
        option.ItemSelected += index => onSelected((int)index);
        return option;
    }

    private CheckBox MakeCheck(string text, bool pressed, Action<bool> onToggled)
    {
        var check = new CheckBox
        {
            Text = text,
            ButtonPressed = pressed,
            CustomMinimumSize = new Vector2(0, 22)
        };
        if (_fonts.Body is not null)
        {
            check.AddThemeFontOverride("font", _fonts.Body);
        }

        check.AddThemeFontSizeOverride("font_size", 10);
        check.AddThemeColorOverride("font_color", _palette.Text);
        check.AddThemeColorOverride("font_pressed_color", _palette.GoldBright);
        check.AddThemeColorOverride("font_hover_color", _palette.GoldBright);
        check.Toggled += value => onToggled(value);
        return check;
    }

    private PanelContainer CardPanel()
    {
        var panel = HearthlineUi.Panel(
            _palette,
            new Color(0.055f, 0.08f, 0.11f, 0.92f),
            new Color(_palette.PanelBorder, 0.7f),
            1,
            5);
        SetPanelMargins(panel, 5, 5, 5, 5);
        return panel;
    }

    private GridContainer ButtonGrid(int columns)
    {
        var grid = new GridContainer { Columns = columns, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        return grid;
    }

    private Button GridButton(string text, Action action, bool selected = false, int height = 26, bool danger = false)
    {
        var button = MakeButton(text, action, selected, danger: danger, fontSize: 10);
        button.CustomMinimumSize = new Vector2(0, height);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    // ---------------------------------------------------------------------
    // Left tool dock
    // ---------------------------------------------------------------------

    private void RefreshLeftDock()
    {
        if (_leftContent is null || _session is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_leftContent);
        if (_storyStudioMode)
        {
            RefreshStoryLeftDock();
            return;
        }

        var tabGrid = ButtonGrid(4);
        _leftContent.AddChild(Section("TOOLS"));
        foreach (var (tab, label) in new[]
                 {
                     (EditorToolTab.Terrain, "Terrain"),
                     (EditorToolTab.Elevation, "Elevation"),
                     (EditorToolTab.Objects, "Objects"),
                     (EditorToolTab.Entities, "Entities"),
                     (EditorToolTab.Areas, "Areas"),
                     (EditorToolTab.Triggers, "Triggers"),
                     (EditorToolTab.MapPlayers, "Map & Players")
                 })
        {
            var captured = tab;
            tabGrid.AddChild(GridButton(label, () =>
            {
                _activeTab = captured;
                RefreshLeftDock();
                OnStateChanged?.Invoke();
            }, _activeTab == captured, 26));
        }

        _leftContent.AddChild(tabGrid);
        _leftContent.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.75f), 0, 0, 240, 1f));

        switch (_activeTab)
        {
            case EditorToolTab.Terrain:
                BuildTerrainTab(_leftContent);
                break;
            case EditorToolTab.Elevation:
                BuildElevationTab(_leftContent);
                break;
            case EditorToolTab.Objects:
                BuildObjectsTab(_leftContent);
                break;
            case EditorToolTab.Entities:
                BuildEntitiesTab(_leftContent);
                break;
            case EditorToolTab.Areas:
                BuildAreasTab(_leftContent);
                break;
            case EditorToolTab.Triggers:
                BuildTriggersTab(_leftContent);
                break;
            case EditorToolTab.MapPlayers:
                BuildMapPlayersTab(_leftContent);
                break;
        }
    }

    private void BuildTerrainTab(VBoxContainer root)
    {
        root.AddChild(Section("TERRAIN KIND"));
        var kinds = ButtonGrid(2);
        for (var i = 0; i < TerrainKinds.Length; i++)
        {
            var kind = TerrainKinds[i];
            kinds.AddChild(GridButton(TerrainNames[i], () =>
            {
                _terrainKind = kind;
                RefreshLeftDock();
            }, _terrainKind == kind));
        }

        root.AddChild(kinds);
        root.AddChild(Section("BRUSH MODE"));
        var modes = ButtonGrid(4);
        foreach (var (mode, label) in new[]
                 {
                     (TerrainBrushMode.Brush, "Brush"),
                     (TerrainBrushMode.Rect, "Rect"),
                     (TerrainBrushMode.Line, "Line"),
                     (TerrainBrushMode.Fill, "Fill")
                 })
        {
            var captured = mode;
            modes.AddChild(GridButton(label, () =>
            {
                _terrainMode = captured;
                RefreshLeftDock();
            }, _terrainMode == captured));
        }

        root.AddChild(modes);
        root.AddChild(Section("BRUSH RADIUS"));
        root.AddChild(MakeSpin(1, 5, 1, _terrainRadius, value => _terrainRadius = (int)value));
        root.AddChild(Hint("Left-click/drag to paint on the 3D map. Rect/Line drag endpoints; Fill flood-fills matching terrain."));
    }

    private void BuildElevationTab(VBoxContainer root)
    {
        root.AddChild(Section("ELEVATION TIER / OP"));
        var ops = ButtonGrid(2);
        for (byte tier = 0; tier <= 3; tier++)
        {
            var capturedTier = tier;
            ops.AddChild(GridButton($"Tier {tier}", () =>
            {
                _elevationOp = ElevationEditOp.SetTier;
                _elevationTier = capturedTier;
                RefreshLeftDock();
            }, _elevationOp == ElevationEditOp.SetTier && _elevationTier == tier));
        }

        foreach (var (op, label) in new[]
                 {
                     (ElevationEditOp.Raise, "Raise +1"),
                     (ElevationEditOp.Lower, "Lower -1"),
                     (ElevationEditOp.SetRamp, "Ramp (r)"),
                     (ElevationEditOp.ClearRamp, "Clear Ramp")
                 })
        {
            var captured = op;
            ops.AddChild(GridButton(label, () =>
            {
                _elevationOp = captured;
                RefreshLeftDock();
            }, _elevationOp == captured));
        }

        root.AddChild(ops);
        root.AddChild(Section("BRUSH RADIUS"));
        root.AddChild(MakeSpin(1, 4, 1, _elevationRadius, value => _elevationRadius = (int)value));
        root.AddChild(Hint("Elevation edits only apply to Land cells. Ramps connect tiers differing by 1."));
    }

    private void BuildObjectsTab(VBoxContainer root)
    {
        root.AddChild(Section("OBJECT TOOL"));
        var tools = ButtonGrid(2);
        foreach (var (tool, label) in new[]
                 {
                     (EditorObjectTool.Select, "Select / Move"),
                     (EditorObjectTool.LoamNode, "Loam Bed"),
                     (EditorObjectTool.LumenNode, "Hearthwell"),
                     (EditorObjectTool.StampMainBase, "Stamp Main Base"),
                     (EditorObjectTool.StampExpansion, "Stamp Expansion"),
                     (EditorObjectTool.Watchtower, "Watchtower"),
                     (EditorObjectTool.Destructible, "Destructible Rock"),
                     (EditorObjectTool.Eraser, "Eraser"),
                     (EditorObjectTool.StartSlot, "Start Slot")
                 })
        {
            var captured = tool;
            tools.AddChild(GridButton(label, () =>
            {
                _objectTool = captured;
                RefreshLeftDock();
                OnStateChanged?.Invoke();
            }, _objectTool == captured));
        }

        root.AddChild(tools);
        root.AddChild(Section("START SLOT"));
        root.AddChild(MakeSpin(0, 8, 1, _objectSlot, value => _objectSlot = (int)value));
        root.AddChild(Section("NODE AMOUNT / TOWER VISION / ROCK HP"));
        root.AddChild(MakeSpin(100, 5000, 100, _nodeAmount, value => _nodeAmount = (int)value));
        root.AddChild(MakeSpin(2, 30, 1, _towerVision, value => _towerVision = value));
        root.AddChild(MakeSpin(50, 2000, 25, _rockHp, value => _rockHp = (int)value));
        root.AddChild(Hint("Select/Move drags selected starts, nodes, towers, rocks, units, buildings and areas."));
    }

    private void BuildEntitiesTab(VBoxContainer root)
    {
        root.AddChild(Section("OWNER SLOT"));
        root.AddChild(MakeSpin(0, 8, 1, _entityOwnerSlot, value => _entityOwnerSlot = (int)value));
        root.AddChild(Section("RACE FILTER"));
        root.AddChild(MakeOption(
            new[] { "All Races", "Earthans", "Choir", "Rorgh", "Unwritten" },
            _entityRaceFilter,
            index =>
            {
                _entityRaceFilter = (int)index;
                _selectedEntityType = null;
                RefreshLeftDock();
            }));

        root.AddChild(Section("ENTITY KIND"));
        var kindRow = ButtonGrid(2);
        kindRow.AddChild(GridButton("Unit", () =>
        {
            _entityKind = EditorEntityKind.Unit;
            _selectedEntityType = null;
            RefreshLeftDock();
        }, _entityKind == EditorEntityKind.Unit));
        kindRow.AddChild(GridButton("Building", () =>
        {
            _entityKind = EditorEntityKind.Building;
            _selectedEntityType = null;
            RefreshLeftDock();
        }, _entityKind == EditorEntityKind.Building));
        root.AddChild(kindRow);

        root.AddChild(Section(_entityKind == EditorEntityKind.Unit ? "UNITS" : "BUILDINGS"));
        var listScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 240),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        root.AddChild(listScroll);
        var listBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        listBox.AddThemeConstantOverride("separation", 3);
        listScroll.AddChild(listBox);
        if (_catalog is not null)
        {
            var raceFilterId = _entityRaceFilter > 0 && _entityRaceFilter <= RaceIds.Length
                ? RaceIds[_entityRaceFilter - 1]
                : null;
            var items = _entityKind == EditorEntityKind.Unit
                ? _catalog.Units.Values
                    .Where(unit => raceFilterId is null || unit.RaceId == raceFilterId)
                    .OrderBy(unit => unit.RaceId, StringComparer.Ordinal)
                    .ThenBy(unit => unit.Id, StringComparer.Ordinal)
                    .Select(unit => (unit.Id, unit.Name, unit.RaceId))
                : _catalog.Buildings.Values
                    .Where(building => raceFilterId is null || building.RaceId == raceFilterId)
                    .OrderBy(building => building.RaceId, StringComparer.Ordinal)
                    .ThenBy(building => building.Id, StringComparer.Ordinal)
                    .Select(building => (building.Id, building.Name, building.RaceId));
            foreach (var (id, name, race) in items)
            {
                var captured = id;
                var button = MakeButton($"{name}  ·  {id}", () =>
                {
                    _selectedEntityType = captured;
                    RefreshLeftDock();
                    OnStateChanged?.Invoke();
                }, selected: _selectedEntityType == captured, fontSize: 9);
                button.CustomMinimumSize = new Vector2(0, 26);
                button.Alignment = HorizontalAlignment.Left;
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                button.TooltipText = $"{name} ({race})";
                listBox.AddChild(button);
            }
        }

        root.AddChild(Section("TAG / INITIAL ORDER"));
        root.AddChild(MakeLineEdit(_entityTag, value => _entityTag = value, "trigger selector tag (optional)"));
        root.AddChild(MakeOption(
            new[] { "Idle", "Hold" },
            _entityInitialOrder == "hold" ? 1 : 0,
            index => _entityInitialOrder = index == 1 ? "hold" : "idle"));
        root.AddChild(Hint(_selectedEntityType is null
            ? "Pick an entity, then left-click the 3D map to place it."
            : $"Left-click the 3D map to place {_selectedEntityType} for slot {_entityOwnerSlot}."));
    }

    private void BuildAreasTab(VBoxContainer root)
    {
        root.AddChild(Section("DRAW AREA SHAPE"));
        var shapeRow = ButtonGrid(2);
        shapeRow.AddChild(GridButton("Rect", () => { _areaDrawShape = MapAreaShape.Rect; RefreshLeftDock(); }, _areaDrawShape == MapAreaShape.Rect));
        shapeRow.AddChild(GridButton("Circle", () => { _areaDrawShape = MapAreaShape.Circle; RefreshLeftDock(); }, _areaDrawShape == MapAreaShape.Circle));
        root.AddChild(shapeRow);
        root.AddChild(Hint("Drag on the map to draw a new rect or circle area."));

        root.AddChild(Section("AREAS"));
        var doc = _session!.Document;
        if (doc.Areas.Count == 0)
        {
            root.AddChild(Hint("No areas yet."));
        }

        foreach (var area in doc.Areas)
        {
            var captured = area;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            var select = MakeButton(
                $"{area.Name}  [{area.Id}]",
                () =>
                {
                    OnSelectionChanged?.Invoke(new EditorSelection(EditorSelectionKind.Area, captured.Id));
                    OnFocusWorld?.Invoke(captured.TargetPoint);
                },
                selected: _selection.Kind == EditorSelectionKind.Area && _selection.Key == area.Id,
                fontSize: 10);
            select.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            select.CustomMinimumSize = new Vector2(0, 26);
            select.Alignment = HorizontalAlignment.Left;
            row.AddChild(select);
            var delete = MakeButton("×", () =>
            {
                _session.RemoveArea(captured.Id);
                if (_selection.Kind == EditorSelectionKind.Area && _selection.Key == captured.Id)
                {
                    OnSelectionChanged?.Invoke(EditorSelection.None);
                }

                NotifyDocument(MapEditorChangeKind.Areas | MapEditorChangeKind.Objects);
            }, danger: true, fontSize: 11);
            delete.CustomMinimumSize = new Vector2(26, 26);
            row.AddChild(delete);
            root.AddChild(row);
        }

        var selectedArea = doc.Areas.FirstOrDefault(area =>
            _selection.Kind == EditorSelectionKind.Area && area.Id == _selection.Key);
        root.AddChild(Section("SELECTED AREA"));
        if (selectedArea is null)
        {
            root.AddChild(Hint("Select an area in the list or on the map to rename, recolor and edit its coordinates."));
            return;
        }

        var current = selectedArea;
        var nameEdit = MakeLineEdit(current.Name, value =>
        {
            var area = _session.Document.Areas.FirstOrDefault(item => item.Id == current.Id);
            if (area is not null)
            {
                _session.UpsertArea(area with { Name = value });
                NotifyDocument(MapEditorChangeKind.Areas | MapEditorChangeKind.TriggersSoft);
            }
        }, "Area name");
        root.AddChild(LabeledRow("Name", nameEdit));
        root.AddChild(Section("COLOR"));
        var swatches = new HBoxContainer();
        swatches.AddThemeConstantOverride("separation", 4);
        foreach (var swatch in AreaColorSwatches)
        {
            var colorValue = swatch;
            var swatchButton = MakeButton(" ", () =>
            {
                var area = _session.Document.Areas.FirstOrDefault(item => item.Id == current.Id);
                if (area is not null)
                {
                    _session.UpsertArea(area with { Color = colorValue });
                    NotifyDocument(MapEditorChangeKind.Areas);
                }
            }, selected: string.Equals(current.Color, colorValue, StringComparison.OrdinalIgnoreCase), fontSize: 8);
            swatchButton.CustomMinimumSize = new Vector2(28, 24);
            try
            {
                swatchButton.AddThemeColorOverride("font_color", new Color(colorValue));
            }
            catch
            {
                // Ignore malformed legacy colors.
            }

            swatches.AddChild(swatchButton);
        }

        root.AddChild(swatches);
        if (current.Shape == MapAreaShape.Rect)
        {
            root.AddChild(LabeledRow("Min X", MakeSpin(0, _session.Document.Width, 0.5, current.Min.X, value => UpdateSelectedArea(a => a with { Min = new Vec2((float)value, a.Min.Y), Shape = MapAreaShape.Rect }))));
            root.AddChild(LabeledRow("Min Y", MakeSpin(0, _session.Document.Height, 0.5, current.Min.Y, value => UpdateSelectedArea(a => a with { Min = new Vec2(a.Min.X, (float)value), Shape = MapAreaShape.Rect }))));
            root.AddChild(LabeledRow("Max X", MakeSpin(0, _session.Document.Width, 0.5, current.Max.X, value => UpdateSelectedArea(a => a with { Max = new Vec2((float)value, a.Max.Y), Shape = MapAreaShape.Rect }))));
            root.AddChild(LabeledRow("Max Y", MakeSpin(0, _session.Document.Height, 0.5, current.Max.Y, value => UpdateSelectedArea(a => a with { Max = new Vec2(a.Max.X, (float)value), Shape = MapAreaShape.Rect }))));
        }
        else
        {
            root.AddChild(LabeledRow("Center X", MakeSpin(0, _session.Document.Width, 0.5, current.Center.X, value => UpdateSelectedArea(a => a with { Center = new Vec2((float)value, a.Center.Y), Shape = MapAreaShape.Circle }))));
            root.AddChild(LabeledRow("Center Y", MakeSpin(0, _session.Document.Height, 0.5, current.Center.Y, value => UpdateSelectedArea(a => a with { Center = new Vec2(a.Center.X, (float)value), Shape = MapAreaShape.Circle }))));
            root.AddChild(LabeledRow("Radius", MakeSpin(0.5, 64, 0.5, current.Radius, value => UpdateSelectedArea(a => a with { Radius = (float)value, Shape = MapAreaShape.Circle }))));
        }

        var deleteSelected = MakeButton("DELETE AREA", () =>
        {
            _session.RemoveArea(current.Id);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Areas | MapEditorChangeKind.Objects);
        }, danger: true, fontSize: 10);
        deleteSelected.CustomMinimumSize = new Vector2(0, 28);
        root.AddChild(deleteSelected);
    }

    private void UpdateSelectedArea(Func<MapAreaDefinition, MapAreaDefinition> update)
    {
        if (_session is null || _selection.Kind != EditorSelectionKind.Area)
        {
            return;
        }

        var area = _session.Document.Areas.FirstOrDefault(item => item.Id == _selection.Key);
        if (area is null)
        {
            return;
        }

        var updated = update(area);
        if (updated.Shape == MapAreaShape.Rect && (updated.Min.X == updated.Max.X || updated.Min.Y == updated.Max.Y))
        {
            return;
        }

        _session.UpsertArea(updated);
        NotifyDocument(MapEditorChangeKind.Areas | MapEditorChangeKind.TriggersSoft);
    }

    private void BuildTriggersTab(VBoxContainer root)
    {
        var doc = _session!.Document;
        root.AddChild(Section("TRIGGERS (CONDITIONS & TASKS)"));
        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 4);
        actionRow.AddChild(GridButton("+ NEW", AddNewTrigger, height: 26));
        actionRow.AddChild(GridButton("DUP", DuplicateSelectedTrigger, height: 26));
        actionRow.AddChild(GridButton("DEL", DeleteSelectedTrigger, danger: true, height: 26));
        actionRow.AddChild(GridButton("▲", () => MoveSelectedTrigger(-1), height: 26));
        actionRow.AddChild(GridButton("▼", () => MoveSelectedTrigger(1), height: 26));
        root.AddChild(actionRow);

        if (doc.Triggers.Count == 0)
        {
            root.AddChild(Hint("No triggers yet. Click + NEW to create one."));
        }

        var selectedTrigger = doc.Triggers.FirstOrDefault(trigger => trigger.Id == _selectedTriggerId);
        if (selectedTrigger is null && doc.Triggers.Count > 0)
        {
            _selectedTriggerId = doc.Triggers[0].Id;
            selectedTrigger = doc.Triggers[0];
        }

        foreach (var trigger in doc.Triggers)
        {
            var captured = trigger;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            var button = MakeButton(
                $"{(trigger.Enabled ? "●" : "○")} {trigger.Name}  [{trigger.Id}]",
                () =>
                {
                    _selectedTriggerId = captured.Id;
                    RefreshLeftDock();
                    OnStateChanged?.Invoke();
                },
                selected: _selectedTriggerId == trigger.Id,
                fontSize: 10);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(0, 26);
            button.Alignment = HorizontalAlignment.Left;
            row.AddChild(button);
            var enabled = MakeCheck(string.Empty, trigger.Enabled, value =>
            {
                MutateTrigger(captured.Id, item => item with { Enabled = value }, soft: false);
            });
            enabled.CustomMinimumSize = new Vector2(24, 24);
            enabled.TooltipText = "Enable / disable trigger";
            row.AddChild(enabled);
            root.AddChild(row);
        }

        if (selectedTrigger is null)
        {
            return;
        }

        var currentId = selectedTrigger.Id;
        root.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.75f), 0, 0, 240, 1f));
        root.AddChild(Section("SELECTED TRIGGER"));
        var nameEdit = MakeLineEdit(selectedTrigger.Name, value =>
        {
            MutateTrigger(currentId, item => item with { Name = value }, soft: false);
        }, "Trigger name");
        root.AddChild(LabeledRow("Name", nameEdit));
        root.AddChild(MakeCheck("Repeatable", selectedTrigger.Repeatable, value =>
        {
            MutateTrigger(currentId, item => item with { Repeatable = value }, soft: true);
        }));
        root.AddChild(LabeledRow("Cooldown", MakeSpin(0, 10000, 1, selectedTrigger.CooldownTicks, value =>
        {
            MutateTrigger(currentId, item => item with { CooldownTicks = (int)value }, soft: true);
        })));
        root.AddChild(LabeledRow("Max Execs", MakeSpin(0, 999, 1, selectedTrigger.MaxExecutions, value =>
        {
            MutateTrigger(currentId, item => item with { MaxExecutions = (int)value }, soft: true);
        })));
        root.AddChild(LabeledRow("Logic", MakeOption(
            new[] { "ALL (AND)", "ANY (OR)" },
            selectedTrigger.ConditionLogic == TriggerConditionLogic.Any ? 1 : 0,
            index => MutateTrigger(currentId, item => item with
            {
                ConditionLogic = index == 1 ? TriggerConditionLogic.Any : TriggerConditionLogic.All
            }, soft: true))));

        root.AddChild(Section("CONDITIONS"));
        var addCondition = MakeButton("+ ADD CONDITION", () =>
        {
            var trigger = _session.Document.Triggers.FirstOrDefault(item => item.Id == currentId);
            if (trigger is null)
            {
                return;
            }

            var conditions = trigger.ConditionList.ToList();
            conditions.Add(new TriggerConditionDefinition(
                TriggerConditionKind.UnitInArea,
                Owner: "player",
                AreaId: _session.Document.Areas.FirstOrDefault()?.Id,
                Operator: ComparisonOperator.GreaterOrEqual,
                Count: 1));
            _session.UpsertTrigger(trigger with { Conditions = conditions });
            NotifyDocument(MapEditorChangeKind.Triggers);
        }, fontSize: 10);
        addCondition.CustomMinimumSize = new Vector2(0, 26);
        root.AddChild(addCondition);

        var conditionList = selectedTrigger.ConditionList;
        for (var i = 0; i < conditionList.Count; i++)
        {
            root.AddChild(BuildConditionCard(currentId, i, conditionList[i]));
        }

        root.AddChild(Section("TASKS"));
        var addTask = MakeButton("+ ADD TASK", () =>
        {
            var trigger = _session.Document.Triggers.FirstOrDefault(item => item.Id == currentId);
            if (trigger is null)
            {
                return;
            }

            var tasks = trigger.TaskList.ToList();
            tasks.Add(new TriggerTaskDefinition(
                TriggerTaskKind.ShowMessage,
                Owner: "any",
                Speaker: "Scout Report",
                Text: "Trigger fired!"));
            _session.UpsertTrigger(trigger with { Tasks = tasks });
            NotifyDocument(MapEditorChangeKind.Triggers);
        }, fontSize: 10);
        addTask.CustomMinimumSize = new Vector2(0, 26);
        root.AddChild(addTask);

        var taskList = selectedTrigger.TaskList;
        for (var i = 0; i < taskList.Count; i++)
        {
            root.AddChild(BuildTaskCard(currentId, i, taskList[i]));
        }
    }

    private PanelContainer BuildConditionCardLegacy(string triggerId, int index, TriggerConditionDefinition condition)
    {
        var panel = CardPanel();
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        panel.AddChild(box);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 4);
        var kind = MakeOption(
            ConditionKindNames,
            (int)condition.Kind,
            selected => MutateCondition(triggerId, index, c => c with
            {
                Kind = (TriggerConditionKind)Math.Clamp(selected, 0, ConditionKindNames.Length - 1)
            }, soft: false));
        head.AddChild(kind);
        var remove = MakeButton("×", () =>
        {
            RemoveCondition(triggerId, index);
        }, danger: true, fontSize: 11);
        remove.CustomMinimumSize = new Vector2(24, 24);
        head.AddChild(remove);
        box.AddChild(head);

        var ownerRow = new HBoxContainer();
        ownerRow.AddThemeConstantOverride("separation", 4);
        var ownerIndex = Math.Max(0, Array.IndexOf(OwnerTokens, condition.Owner));
        ownerRow.AddChild(MakeOption(OwnerTokens, ownerIndex, selected =>
            MutateCondition(triggerId, index, c => c with { Owner = OwnerTokens[Math.Clamp(selected, 0, OwnerTokens.Length - 1)] }, soft: true)));
        var operatorIndex = Math.Clamp((int)condition.Operator, 0, OperatorTokens.Length - 1);
        ownerRow.AddChild(MakeOption(OperatorTokens, operatorIndex, selected =>
            MutateCondition(triggerId, index, c => c with { Operator = (ComparisonOperator)Math.Clamp(selected, 0, 5) }, soft: true)));
        box.AddChild(ownerRow);

        var areaIds = _session!.Document.Areas.Select(area => area.Id).ToArray();
        var areaItems = new[] { "(no area)" }.Concat(areaIds).ToArray();
        var areaIndex = condition.AreaId is not null ? Array.IndexOf(areaItems, condition.AreaId) : 0;
        var areaRow = new HBoxContainer();
        areaRow.AddThemeConstantOverride("separation", 4);
        areaRow.AddChild(MakeOption(areaItems, Math.Max(0, areaIndex), selected =>
        {
            var id = selected <= 0 ? null : areaItems[Math.Clamp(selected, 0, areaItems.Length - 1)];
            MutateCondition(triggerId, index, c => c with { AreaId = id }, soft: true);
        }));
        var pick = MakeButton("PICK", () =>
        {
            BeginAreaPick(areaId =>
                MutateCondition(triggerId, index, c => c with { AreaId = areaId }, soft: false));
        }, fontSize: 9);
        pick.CustomMinimumSize = new Vector2(42, 24);
        areaRow.AddChild(pick);
        box.AddChild(areaRow);

        var typeInitial = condition.Kind switch
        {
            TriggerConditionKind.UnitInArea or TriggerConditionKind.UnitCount => condition.UnitTypeId ?? string.Empty,
            TriggerConditionKind.BuildingInArea or TriggerConditionKind.BuildingCount => condition.BuildingTypeId ?? string.Empty,
            TriggerConditionKind.VariableCompare => condition.VariableName ?? string.Empty,
            TriggerConditionKind.WatchtowerControlled or TriggerConditionKind.DestructibleDestroyed or TriggerConditionKind.TriggerFired => condition.TargetId ?? string.Empty,
            _ => condition.Tag ?? string.Empty
        };
        var typeEdit = MakeLineEdit(typeInitial, value =>
        {
            MutateCondition(triggerId, index, c => c.Kind switch
            {
                TriggerConditionKind.UnitInArea or TriggerConditionKind.UnitCount => c with { UnitTypeId = NullIfEmpty(value) },
                TriggerConditionKind.BuildingInArea or TriggerConditionKind.BuildingCount => c with { BuildingTypeId = NullIfEmpty(value) },
                TriggerConditionKind.VariableCompare => c with { VariableName = NullIfEmpty(value) },
                TriggerConditionKind.WatchtowerControlled or TriggerConditionKind.DestructibleDestroyed or TriggerConditionKind.TriggerFired => c with { TargetId = NullIfEmpty(value) },
                _ => c with { Tag = NullIfEmpty(value) }
            }, soft: true);
        }, "Unit/Building/Variable/Target ID");
        box.AddChild(typeEdit);

        var valueRow = new HBoxContainer();
        valueRow.AddThemeConstantOverride("separation", 4);
        double value = condition.Kind switch
        {
            TriggerConditionKind.ElapsedTicks => condition.Ticks,
            TriggerConditionKind.PlayerResources => condition.Amount,
            TriggerConditionKind.VariableCompare => condition.Value,
            _ => condition.Count
        };
        var valueSpin = MakeSpin(-10000, 100000, 1, value, amount =>
        {
            MutateCondition(triggerId, index, c => c.Kind switch
            {
                TriggerConditionKind.ElapsedTicks => c with { Ticks = (int)amount },
                TriggerConditionKind.PlayerResources => c with { Amount = (int)amount },
                TriggerConditionKind.VariableCompare => c with { Value = (int)amount },
                _ => c with { Count = (int)amount }
            }, soft: true);
        });
        valueRow.AddChild(valueSpin);
        valueRow.AddChild(MakeCheck("NOT", condition.Negate, valueChecked =>
            MutateCondition(triggerId, index, c => c with { Negate = valueChecked }, soft: true)));
        box.AddChild(valueRow);
        return panel;
    }

    private PanelContainer BuildTaskCardLegacy(string triggerId, int index, TriggerTaskDefinition task)
    {
        var panel = CardPanel();
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 3);
        panel.AddChild(box);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 4);
        head.AddChild(MakeOption(
            TaskKindNames,
            (int)task.Kind,
            selected => MutateTask(triggerId, index, t => t with
            {
                Kind = (TriggerTaskKind)Math.Clamp(selected, 0, TaskKindNames.Length - 1)
            }, soft: false)));
        var remove = MakeButton("×", () => RemoveTask(triggerId, index), danger: true, fontSize: 11);
        remove.CustomMinimumSize = new Vector2(24, 24);
        head.AddChild(remove);
        box.AddChild(head);

        var ownerIndex = Math.Max(0, Array.IndexOf(OwnerTokens, task.Owner));
        box.AddChild(MakeOption(OwnerTokens, ownerIndex, selected =>
            MutateTask(triggerId, index, t => t with { Owner = OwnerTokens[Math.Clamp(selected, 0, OwnerTokens.Length - 1)] }, soft: true)));

        var areaIds = _session!.Document.Areas.Select(area => area.Id).ToArray();
        var areaItems = new[] { "(no area)" }.Concat(areaIds).ToArray();
        box.AddChild(BuildAreaPickerRow("Src", areaItems, task.SourceAreaId, id =>
            MutateTask(triggerId, index, t => t with { SourceAreaId = id }, soft: false)));
        box.AddChild(BuildAreaPickerRow("Tgt", areaItems, task.TargetAreaId, id =>
            MutateTask(triggerId, index, t => t with { TargetAreaId = id }, soft: false)));

        var typeInitial = task.Kind switch
        {
            TriggerTaskKind.SpawnUnits or TriggerTaskKind.RemoveUnits or TriggerTaskKind.OrderUnitsAttackMove or
                TriggerTaskKind.OrderUnitsMove or TriggerTaskKind.OrderUnitsPatrol or TriggerTaskKind.OrderUnitsHold or
                TriggerTaskKind.OrderUnitsStop => task.UnitTypeId ?? string.Empty,
            TriggerTaskKind.SpawnBuilding => task.BuildingTypeId ?? string.Empty,
            TriggerTaskKind.SetVariable => task.VariableName ?? string.Empty,
            TriggerTaskKind.SetTriggerEnabled => task.TargetTriggerId ?? string.Empty,
            _ => task.Tag ?? string.Empty
        };
        box.AddChild(MakeLineEdit(typeInitial, value =>
        {
            MutateTask(triggerId, index, t => t.Kind switch
            {
                TriggerTaskKind.SpawnUnits or TriggerTaskKind.RemoveUnits or TriggerTaskKind.OrderUnitsAttackMove or
                    TriggerTaskKind.OrderUnitsMove or TriggerTaskKind.OrderUnitsPatrol or TriggerTaskKind.OrderUnitsHold or
                    TriggerTaskKind.OrderUnitsStop => t with { UnitTypeId = NullIfEmpty(value) },
                TriggerTaskKind.SpawnBuilding => t with { BuildingTypeId = NullIfEmpty(value) },
                TriggerTaskKind.SetVariable => t with { VariableName = NullIfEmpty(value) },
                TriggerTaskKind.SetTriggerEnabled => t with { TargetTriggerId = NullIfEmpty(value) },
                _ => t with { Tag = NullIfEmpty(value) }
            }, soft: true);
        }, "Unit/Building Type"));

        var numericRow = new HBoxContainer();
        numericRow.AddThemeConstantOverride("separation", 4);
        numericRow.AddChild(MakeSpin(1, 100, 1, task.Count, amount =>
            MutateTask(triggerId, index, t => t with { Count = (int)amount }, soft: true)));
        numericRow.AddChild(MakeSpin(0, 5000, 10, task.LockTicks, amount =>
            MutateTask(triggerId, index, t => t with { LockTicks = (int)amount }, soft: true)));
        box.AddChild(numericRow);

        box.AddChild(MakeLineEdit(task.Speaker ?? string.Empty, value =>
            MutateTask(triggerId, index, t => t with { Speaker = NullIfEmpty(value) }, soft: true), "Speaker"));
        box.AddChild(MakeLineEdit(task.Text ?? string.Empty, value =>
            MutateTask(triggerId, index, t => t with { Text = NullIfEmpty(value) }, soft: true), "Text"));
        return panel;
    }

    private HBoxContainer BuildAreaPickerRow(string label, string[] areaItems, string? currentAreaId, Action<string?> commit)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        var labelControl = HearthlineUi.Label(_palette, _fonts, label, 9, _palette.Muted);
        labelControl.CustomMinimumSize = new Vector2(24, 0);
        row.AddChild(labelControl);
        var selected = currentAreaId is not null ? Array.IndexOf(areaItems, currentAreaId) : 0;
        row.AddChild(MakeOption(areaItems, Math.Max(0, selected), index =>
        {
            var id = index <= 0 ? null : areaItems[Math.Clamp((int)index, 0, areaItems.Length - 1)];
            commit(id);
        }));
        var pick = MakeButton("PICK", () => BeginAreaPick(id => commit(id)), fontSize: 9);
        pick.CustomMinimumSize = new Vector2(42, 24);
        row.AddChild(pick);
        return row;
    }

    private void BeginAreaPick(Action<string> assign)
    {
        if (OnBeginAreaPick is null)
        {
            OnStatusMessage?.Invoke("Area pick is not available.");
            return;
        }

        OnBeginAreaPick(assign);
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void MutateTrigger(string triggerId, Func<MapTriggerDefinition, MapTriggerDefinition> update, bool soft)
    {
        if (_session is null)
        {
            return;
        }

        var trigger = _session.Document.Triggers.FirstOrDefault(item => item.Id == triggerId);
        if (trigger is null)
        {
            return;
        }

        _session.UpsertTrigger(update(trigger));
        NotifyDocument(soft ? MapEditorChangeKind.TriggersSoft : MapEditorChangeKind.Triggers);
    }

    private void MutateCondition(
        string triggerId,
        int index,
        Func<TriggerConditionDefinition, TriggerConditionDefinition> update,
        bool soft)
    {
        MutateTrigger(triggerId, trigger =>
        {
            var list = trigger.ConditionList.ToList();
            if (index < 0 || index >= list.Count)
            {
                return trigger;
            }

            list[index] = update(list[index]);
            return trigger with { Conditions = list };
        }, soft);
    }

    private void MutateTask(
        string triggerId,
        int index,
        Func<TriggerTaskDefinition, TriggerTaskDefinition> update,
        bool soft)
    {
        MutateTrigger(triggerId, trigger =>
        {
            var list = trigger.TaskList.ToList();
            if (index < 0 || index >= list.Count)
            {
                return trigger;
            }

            list[index] = update(list[index]);
            return trigger with { Tasks = list };
        }, soft);
    }

    private void RemoveCondition(string triggerId, int index)
    {
        if (_session is null)
        {
            return;
        }

        var trigger = _session.Document.Triggers.FirstOrDefault(item => item.Id == triggerId);
        if (trigger is null || index < 0 || index >= trigger.ConditionList.Count)
        {
            return;
        }

        var list = trigger.ConditionList.ToList();
        list.RemoveAt(index);
        _session.UpsertTrigger(trigger with { Conditions = list });
        NotifyDocument(MapEditorChangeKind.Triggers);
    }

    private void RemoveTask(string triggerId, int index)
    {
        if (_session is null)
        {
            return;
        }

        var trigger = _session.Document.Triggers.FirstOrDefault(item => item.Id == triggerId);
        if (trigger is null || index < 0 || index >= trigger.TaskList.Count)
        {
            return;
        }

        var list = trigger.TaskList.ToList();
        list.RemoveAt(index);
        _session.UpsertTrigger(trigger with { Tasks = list });
        NotifyDocument(MapEditorChangeKind.Triggers);
    }

    private string NextTriggerId(string baseId)
    {
        var doc = _session!.Document;
        var candidate = baseId;
        var suffix = 1;
        var existing = doc.Triggers.Select(trigger => trigger.Id).ToHashSet(StringComparer.Ordinal);
        while (existing.Contains(candidate))
        {
            candidate = $"{baseId}_{suffix++}";
        }

        return candidate;
    }

    private void AddNewTrigger()
    {
        if (_session is null)
        {
            return;
        }

        var id = NextTriggerId("trigger_1");
        var areaId = _session.Document.Areas.FirstOrDefault()?.Id;
        var trigger = new MapTriggerDefinition(
            id,
            "New Trigger",
            Enabled: true,
            Repeatable: false,
            CooldownTicks: 0,
            MaxExecutions: 1,
            ConditionLogic: TriggerConditionLogic.All,
            Conditions: new[]
            {
                new TriggerConditionDefinition(
                    TriggerConditionKind.UnitInArea,
                    Owner: "player",
                    AreaId: areaId,
                    Operator: ComparisonOperator.GreaterOrEqual,
                    Count: 1)
            },
            Tasks: new[]
            {
                new TriggerTaskDefinition(
                    TriggerTaskKind.ShowMessage,
                    Owner: "any",
                    Speaker: "Scout Report",
                    Text: "Trigger fired!")
            });
        _session.UpsertTrigger(trigger);
        _selectedTriggerId = id;
        NotifyDocument(MapEditorChangeKind.Triggers);
    }

    private void DuplicateSelectedTrigger()
    {
        if (_session is null || _selectedTriggerId is null)
        {
            return;
        }

        var source = _session.Document.Triggers.FirstOrDefault(item => item.Id == _selectedTriggerId);
        if (source is null)
        {
            return;
        }

        var id = NextTriggerId($"{source.Id}_copy");
        var copy = source with { Id = id, Name = $"{source.Name} Copy" };
        _session.UpsertTrigger(copy);
        _selectedTriggerId = id;
        NotifyDocument(MapEditorChangeKind.Triggers);
    }

    private void DeleteSelectedTrigger()
    {
        if (_session is null || _selectedTriggerId is null)
        {
            return;
        }

        _session.RemoveTrigger(_selectedTriggerId);
        _selectedTriggerId = _session.Document.Triggers.FirstOrDefault()?.Id;
        NotifyDocument(MapEditorChangeKind.Triggers);
    }

    private void MoveSelectedTrigger(int delta)
    {
        if (_session is null || _selectedTriggerId is null)
        {
            return;
        }

        var index = _session.Document.Triggers.FindIndex(item => item.Id == _selectedTriggerId);
        if (index < 0)
        {
            return;
        }

        _session.ReorderTrigger(_selectedTriggerId, index + delta);
        NotifyDocument(MapEditorChangeKind.Triggers);
    }

    private void BuildMapPlayersTab(VBoxContainer root)
    {
        var doc = _session!.Document;
        root.AddChild(Section("MAP IDENTITY"));
        root.AddChild(LabeledRow("Map ID", MakeLineEdit(doc.Id, value =>
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _session.SetMetadata(id: value.Trim());
                NotifyDocument(MapEditorChangeKind.Metadata);
            }
        }, "map_id")));
        root.AddChild(LabeledRow("Name", MakeLineEdit(doc.Name, value =>
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                _session.SetMetadata(name: value.Trim());
                NotifyDocument(MapEditorChangeKind.Metadata);
            }
        }, "Map name")));
        root.AddChild(LabeledRow("Author", MakeLineEdit(doc.Metadata?.Author ?? string.Empty, value =>
        {
            _session.SetMetadata(author: NullIfEmpty(value));
            NotifyDocument(MapEditorChangeKind.Metadata);
        }, "Author")));
        root.AddChild(LabeledRow("Layout", MakeLineEdit(doc.Metadata?.Layout ?? "custom", value =>
        {
            _session.SetMetadata(layout: NullIfEmpty(value));
            NotifyDocument(MapEditorChangeKind.Metadata);
        }, "custom / campaign / competitive")));
        root.AddChild(Section("DESCRIPTION"));
        root.AddChild(MakeLineEdit(doc.Metadata?.Description ?? string.Empty, value =>
        {
            _session.SetMetadata(description: NullIfEmpty(value));
            NotifyDocument(MapEditorChangeKind.Metadata);
        }, "Map description / briefing"));

        root.AddChild(Section("BIOME (LIVE 3D SWAP)"));
        var biomeIndex = Array.IndexOf(BiomeIds, doc.Biome);
        root.AddChild(MakeOption(BiomeNames, biomeIndex >= 0 ? biomeIndex : 0, selected =>
        {
            var biome = BiomeIds[Math.Clamp((int)selected, 0, BiomeIds.Length - 1)];
            _session.SetBiome(biome);
            NotifyDocument(MapEditorChangeKind.Metadata | MapEditorChangeKind.Terrain);
        }));

        root.AddChild(Section("DIMENSIONS"));
        var widthSpin = MakeSpin(16, 128, 1, doc.Width, _ => { });
        var heightSpin = MakeSpin(16, 128, 1, doc.Height, _ => { });
        root.AddChild(LabeledRow("Width", widthSpin));
        root.AddChild(LabeledRow("Height", heightSpin));
        var resize = MakeButton("RESIZE MAP", () =>
        {
            var width = (int)Math.Clamp(widthSpin.Value, 16, 128);
            var height = (int)Math.Clamp(heightSpin.Value, 16, 128);
            _session.Resize(width, height);
            NotifyDocument(MapEditorChangeKind.Resize | MapEditorChangeKind.Terrain | MapEditorChangeKind.Objects);
        }, fontSize: 10);
        resize.CustomMinimumSize = new Vector2(0, 28);
        root.AddChild(resize);

        root.AddChild(Section("PLAYER SLOTS (0..8)"));
        for (var slot = 0; slot <= 8; slot++)
        {
            var capturedSlot = slot;
            var definition = doc.PlayerSlots.FirstOrDefault(item => item.Slot == slot);
            var raceId = definition?.DefaultRace ?? RaceIds[slot % RaceIds.Length];
            var raceIndex = Math.Max(0, Array.IndexOf(RaceIds, raceId));
            var team = definition?.TeamId ?? slot;
            var controller = definition?.Controller ?? ScenarioSlotController.Default;
            var startingLoam = definition?.StartingLoam ?? 200;
            var startingLumen = definition?.StartingLumen ?? 0;
            var spawnHq = definition?.SpawnDefaultHeadquarters ?? true;
            var card = CardPanel();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 3);
            card.AddChild(box);
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Slot {slot}", 10, _palette.GoldBright, mono: true));

            string? currentRace = raceId;
            int currentTeam = team;
            var currentController = controller;
            int currentLoam = startingLoam;
            int currentLumen = startingLumen;
            var currentSpawnHq = spawnHq;
            void CommitSlot()
            {
                _session.ConfigurePlayerSlot(new ScenarioPlayerSlotDefinition(
                    capturedSlot,
                    currentRace,
                    currentTeam,
                    currentController,
                    currentLoam,
                    currentLumen,
                    currentSpawnHq));
                NotifyDocument(MapEditorChangeKind.Players | MapEditorChangeKind.Objects);
            }

            box.AddChild(LabeledRow("Race", MakeOption(RaceNames, raceIndex, index =>
            {
                currentRace = RaceIds[Math.Clamp(index, 0, RaceIds.Length - 1)];
                CommitSlot();
            })));
            box.AddChild(LabeledRow("Team", MakeSpin(0, 8, 1, team, value =>
            {
                currentTeam = (int)value;
                CommitSlot();
            })));
            box.AddChild(LabeledRow("Control", MakeOption(ControllerNames, (int)controller, index =>
            {
                currentController = (ScenarioSlotController)Math.Clamp(index, 0, 3);
                CommitSlot();
            })));
            var resources = new HBoxContainer();
            resources.AddThemeConstantOverride("separation", 4);
            resources.AddChild(MakeSpin(0, 20000, 50, startingLoam, value =>
            {
                currentLoam = (int)value;
                CommitSlot();
            }));
            resources.AddChild(MakeSpin(0, 20000, 50, startingLumen, value =>
            {
                currentLumen = (int)value;
                CommitSlot();
            }));
            box.AddChild(resources);
            box.AddChild(MakeCheck("Spawn HQ / starting workers", spawnHq, value =>
            {
                currentSpawnHq = value;
                CommitSlot();
            }));
            root.AddChild(card);
        }
    }

    // ---------------------------------------------------------------------
    // Right dock: minimap, inspector, validation
    // ---------------------------------------------------------------------

    private void RefreshRightDock()
    {
        if (_inspectorHost is null || _validationHost is null || _session is null)
        {
            return;
        }

        if (_storyStudioMode)
        {
            RefreshStoryInspector();
            RefreshValidation();
            return;
        }

        RefreshInspector();
        RefreshValidation();
    }

    private void RefreshInspector()
    {
        if (_inspectorHost is null || _session is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_inspectorHost);
        _inspectorHost.AddChild(Section("INSPECTOR"));
        var doc = _session.Document;
        switch (_selection.Kind)
        {
            case EditorSelectionKind.Start:
                BuildStartInspector(doc);
                break;
            case EditorSelectionKind.Node:
                BuildNodeInspector(doc);
                break;
            case EditorSelectionKind.Watchtower:
                BuildWatchtowerInspector(doc);
                break;
            case EditorSelectionKind.Destructible:
                BuildDestructibleInspector(doc);
                break;
            case EditorSelectionKind.PreplacedUnit:
                BuildUnitInspector(doc);
                break;
            case EditorSelectionKind.PreplacedBuilding:
                BuildBuildingInspector(doc);
                break;
            case EditorSelectionKind.Area:
            {
                var area = doc.Areas.FirstOrDefault(item => item.Id == _selection.Key);
                if (area is null)
                {
                    _inspectorHost.AddChild(Hint("Selected area no longer exists."));
                    return;
                }

                _inspectorHost.AddChild(HearthlineUi.Label(_palette, _fonts, area.Name, 12, _palette.Text, wrap: true));
                _inspectorHost.AddChild(Hint($"id: {area.Id}\nshape: {area.Shape}\ncolor: {area.Color}"));
                if (area.Shape == MapAreaShape.Rect)
                {
                    _inspectorHost.AddChild(Hint($"min: {area.Min.X:0.0}, {area.Min.Y:0.0}\nmax: {area.Max.X:0.0}, {area.Max.Y:0.0}"));
                }
                else
                {
                    _inspectorHost.AddChild(Hint($"center: {area.Center.X:0.0}, {area.Center.Y:0.0}\nradius: {area.Radius:0.0}"));
                }

                AddInspectorDelete("DELETE AREA", () =>
                {
                    _session.RemoveArea(area.Id);
                    OnSelectionChanged?.Invoke(EditorSelection.None);
                    NotifyDocument(MapEditorChangeKind.Areas | MapEditorChangeKind.Objects);
                });
                break;
            }
            case EditorSelectionKind.BaseSite:
                _inspectorHost.AddChild(Hint("Base site pad. Use Eraser to remove adjacent nodes or stamp another base."));
                break;
            default:
                _inspectorHost.AddChild(Hint("Select a start, node, tower, rock, unit, building or area to inspect it."));
                break;
        }
    }

    private void AddInspectorDelete(string label, Action action)
    {
        var delete = MakeButton(label, action, danger: true, fontSize: 10);
        delete.CustomMinimumSize = new Vector2(0, 26);
        _inspectorHost!.AddChild(delete);
    }

    private void BuildStartInspector(MapDocument doc)
    {
        var start = doc.Starts.FirstOrDefault(item => item.Slot == _selection.Index);
        if (start is null)
        {
            _inspectorHost!.AddChild(Hint("Selected start no longer exists."));
            return;
        }

        _inspectorHost!.AddChild(HearthlineUi.Label(_palette, _fonts, $"Start P{start.Slot}", 12, _palette.Text));
        var x = MakeSpin(0, doc.Width, 0.25, start.Center.X, _ => { });
        var y = MakeSpin(0, doc.Height, 0.25, start.Center.Y, _ => { });
        _inspectorHost.AddChild(LabeledRow("X", x));
        _inspectorHost.AddChild(LabeledRow("Y", y));
        var apply = MakeButton("APPLY", () =>
        {
            _session!.UpsertStart(start.Slot, new Vec2((float)x.Value, (float)y.Value));
            NotifyDocument(MapEditorChangeKind.Objects);
        }, fontSize: 10);
        _inspectorHost.AddChild(apply);
        AddInspectorDelete("DELETE START", () =>
        {
            _session!.RemoveStart(start.Slot);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Objects);
        });
    }

    private void BuildNodeInspector(MapDocument doc)
    {
        if (_selection.Index < 0 || _selection.Index >= doc.Nodes.Count)
        {
            _inspectorHost!.AddChild(Hint("Selected node no longer exists."));
            return;
        }

        var node = doc.Nodes[_selection.Index];
        _inspectorHost!.AddChild(HearthlineUi.Label(
            _palette,
            _fonts,
            node.Kind == ResourceKind.Loam ? "Loam Bed" : "Hearthwell",
            12,
            _palette.Text));
        var x = MakeSpin(0, doc.Width, 0.25, node.Position.X, _ => { });
        var y = MakeSpin(0, doc.Height, 0.25, node.Position.Y, _ => { });
        var amount = MakeSpin(100, 5000, 100, node.Amount, _ => { });
        _inspectorHost.AddChild(LabeledRow("X", x));
        _inspectorHost.AddChild(LabeledRow("Y", y));
        _inspectorHost.AddChild(LabeledRow("Amount", amount));
        var apply = MakeButton("APPLY", () =>
        {
            _session!.UpsertResourceNode(
                _selection.Index,
                node.Kind,
                new Vec2((float)x.Value, (float)y.Value),
                (int)amount.Value,
                applySymmetry: false);
            NotifyDocument(MapEditorChangeKind.Objects);
        }, fontSize: 10);
        _inspectorHost.AddChild(apply);
        AddInspectorDelete("DELETE NODE", () =>
        {
            _session!.RemoveResourceNode(_selection.Index);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Objects);
        });
    }

    private void BuildWatchtowerInspector(MapDocument doc)
    {
        var tower = doc.Watchtowers.FirstOrDefault(item => item.Id == _selection.Key);
        if (tower is null)
        {
            _inspectorHost!.AddChild(Hint("Selected watchtower no longer exists."));
            return;
        }

        _inspectorHost!.AddChild(HearthlineUi.Label(_palette, _fonts, $"Watchtower {tower.Id}", 12, _palette.Text, wrap: true));
        var x = MakeSpin(0, doc.Width, 0.25, tower.Position.X, _ => { });
        var y = MakeSpin(0, doc.Height, 0.25, tower.Position.Y, _ => { });
        var vision = MakeSpin(2, 30, 1, tower.Vision, _ => { });
        var capture = MakeSpin(0.5, 12, 0.25, tower.CaptureRadius, _ => { });
        _inspectorHost.AddChild(LabeledRow("X", x));
        _inspectorHost.AddChild(LabeledRow("Y", y));
        _inspectorHost.AddChild(LabeledRow("Vision", vision));
        _inspectorHost.AddChild(LabeledRow("Capture", capture));
        var apply = MakeButton("APPLY", () =>
        {
            _session!.UpsertWatchtower(tower.Id, new Vec2((float)x.Value, (float)y.Value), vision.Value, (float)capture.Value);
            NotifyDocument(MapEditorChangeKind.Objects);
        }, fontSize: 10);
        _inspectorHost.AddChild(apply);
        AddInspectorDelete("DELETE TOWER", () =>
        {
            _session!.RemoveWatchtower(tower.Id);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Objects);
        });
    }

    private void BuildDestructibleInspector(MapDocument doc)
    {
        var rock = doc.Destructibles.FirstOrDefault(item => item.Id == _selection.Key);
        if (rock is null)
        {
            _inspectorHost!.AddChild(Hint("Selected destructible no longer exists."));
            return;
        }

        _inspectorHost!.AddChild(HearthlineUi.Label(_palette, _fonts, $"Destructible {rock.Id}", 12, _palette.Text, wrap: true));
        var x = MakeSpin(0, doc.Width, 0.25, rock.Position.X, _ => { });
        var y = MakeSpin(0, doc.Height, 0.25, rock.Position.Y, _ => { });
        var radius = MakeSpin(0.1, 4, 0.05, rock.Radius, _ => { });
        var hp = MakeSpin(25, 5000, 25, rock.MaxHp, _ => { });
        _inspectorHost.AddChild(LabeledRow("X", x));
        _inspectorHost.AddChild(LabeledRow("Y", y));
        _inspectorHost.AddChild(LabeledRow("Radius", radius));
        _inspectorHost.AddChild(LabeledRow("HP", hp));
        var apply = MakeButton("APPLY", () =>
        {
            _session!.UpsertDestructible(rock.Id, new Vec2((float)x.Value, (float)y.Value), (float)radius.Value, (int)hp.Value);
            NotifyDocument(MapEditorChangeKind.Objects);
        }, fontSize: 10);
        _inspectorHost.AddChild(apply);
        AddInspectorDelete("DELETE ROCK", () =>
        {
            _session!.RemoveDestructible(rock.Id);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Objects);
        });
    }

    private void BuildUnitInspector(MapDocument doc)
    {
        var unit = doc.PreplacedUnits.FirstOrDefault(item => item.Id == _selection.Key);
        if (unit is null)
        {
            _inspectorHost!.AddChild(Hint("Selected unit no longer exists."));
            return;
        }

        _inspectorHost!.AddChild(HearthlineUi.Label(_palette, _fonts, $"Unit {unit.Id}", 12, _palette.Text, wrap: true));
        _inspectorHost.AddChild(Hint($"type: {unit.UnitTypeId}\nowner: slot {unit.OwnerSlot}"));
        var x = MakeSpin(0, doc.Width, 0.25, unit.Position.X, _ => { });
        var y = MakeSpin(0, doc.Height, 0.25, unit.Position.Y, _ => { });
        var tag = MakeLineEdit(unit.Tag ?? string.Empty, _ => { }, "tag");
        var order = MakeOption(new[] { "Idle", "Hold" }, unit.InitialOrder == "hold" ? 1 : 0, _ => { });
        _inspectorHost.AddChild(LabeledRow("X", x));
        _inspectorHost.AddChild(LabeledRow("Y", y));
        _inspectorHost.AddChild(LabeledRow("Tag", tag));
        _inspectorHost.AddChild(LabeledRow("Order", order));
        var apply = MakeButton("APPLY", () =>
        {
            _session!.UpsertPreplacedUnit(
                unit.Id,
                unit.OwnerSlot,
                unit.UnitTypeId,
                new Vec2((float)x.Value, (float)y.Value),
                NullIfEmpty(tag.Text),
                order.Selected == 1 ? "hold" : "idle");
            NotifyDocument(MapEditorChangeKind.Entities | MapEditorChangeKind.Objects);
        }, fontSize: 10);
        _inspectorHost.AddChild(apply);
        AddInspectorDelete("DELETE UNIT", () =>
        {
            _session!.RemovePreplacedUnit(unit.Id);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Entities | MapEditorChangeKind.Objects);
        });
    }

    private void BuildBuildingInspector(MapDocument doc)
    {
        var building = doc.PreplacedBuildings.FirstOrDefault(item => item.Id == _selection.Key);
        if (building is null)
        {
            _inspectorHost!.AddChild(Hint("Selected building no longer exists."));
            return;
        }

        _inspectorHost!.AddChild(HearthlineUi.Label(_palette, _fonts, $"Building {building.Id}", 12, _palette.Text, wrap: true));
        _inspectorHost.AddChild(Hint($"type: {building.BuildingTypeId}\nowner: slot {building.OwnerSlot}"));
        var x = MakeSpin(0, doc.Width, 0.25, building.Position.X, _ => { });
        var y = MakeSpin(0, doc.Height, 0.25, building.Position.Y, _ => { });
        var tag = MakeLineEdit(building.Tag ?? string.Empty, _ => { }, "tag");
        var complete = MakeCheck("Complete", building.IsComplete, _ => { });
        _inspectorHost.AddChild(LabeledRow("X", x));
        _inspectorHost.AddChild(LabeledRow("Y", y));
        _inspectorHost.AddChild(LabeledRow("Tag", tag));
        _inspectorHost.AddChild(complete);
        var apply = MakeButton("APPLY", () =>
        {
            _session!.UpsertPreplacedBuilding(
                building.Id,
                building.OwnerSlot,
                building.BuildingTypeId,
                new Vec2((float)x.Value, (float)y.Value),
                complete.ButtonPressed,
                NullIfEmpty(tag.Text));
            NotifyDocument(MapEditorChangeKind.Entities | MapEditorChangeKind.Objects);
        }, fontSize: 10);
        _inspectorHost.AddChild(apply);
        AddInspectorDelete("DELETE BUILDING", () =>
        {
            _session!.RemovePreplacedBuilding(building.Id);
            OnSelectionChanged?.Invoke(EditorSelection.None);
            NotifyDocument(MapEditorChangeKind.Entities | MapEditorChangeKind.Objects);
        });
    }

    private void RefreshValidation()
    {
        if (_validationHost is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_validationHost);
        var errors = _validation?.ErrorCount ?? 0;
        var warnings = _validation?.WarningCount ?? 0;
        var header = MakeButton(
            $"{(_validationExpanded ? "▼" : "▶")} VALIDATION  {errors}E / {warnings}W",
            () =>
            {
                _validationExpanded = !_validationExpanded;
                RefreshValidation();
            },
            selected: errors == 0 && warnings == 0,
            danger: errors > 0,
            fontSize: 10);
        header.CustomMinimumSize = new Vector2(0, 26);
        header.Alignment = HorizontalAlignment.Left;
        _validationHost.AddChild(header);
        if (!_validationExpanded || _validation is null)
        {
            return;
        }

        if (_validation.Issues.Count == 0)
        {
            _validationHost.AddChild(Hint("No validation issues."));
            return;
        }

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 160),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _validationHost.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 3);
        scroll.AddChild(list);
        for (var issueIndex = 0; issueIndex < _validation.Issues.Count; issueIndex++)
        {
            var captured = _validation.Issues[issueIndex];
            var capturedIndex = issueIndex;
            var isError = captured.Severity == MapValidationSeverity.Error;
            var label = $"{(isError ? "E" : "W")} {captured.Code}: {captured.Message}";
            var button = MakeButton(label, () =>
            {
                if (_storyStudioMode)
                {
                    _storySelection = new StorySelection(StorySelectionKind.ValidationIssue, captured.Code, capturedIndex);
                    RefreshRightDock();
                }

                if (captured.FocusPoint is Vec2 focus)
                {
                    OnFocusWorld?.Invoke(focus);
                }
            }, danger: isError, fontSize: 9);
            button.CustomMinimumSize = new Vector2(0, 30);
            button.Alignment = HorizontalAlignment.Left;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.TooltipText = captured.Message;
            list.AddChild(button);
        }
    }

    private static string SanitizeMapId(string value)
    {
        var trimmed = value.Trim().ToLowerInvariant();
        var builder = new System.Text.StringBuilder();
        foreach (var ch in trimmed)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
            {
                builder.Append(ch);
            }
            else if (ch is ' ' or '/')
            {
                builder.Append('_');
            }
        }

        return builder.Length == 0 ? "new_map" : builder.ToString();
    }
}

/// <summary>
/// Live 4x topographic minimap for the map editor. Click or drag to pan the 3D camera,
/// with translucent area outlines and a white camera frustum rectangle overlay.
/// </summary>
public partial class EditorMinimapControl : Control
{
    private static readonly Color[] StartColors =
    {
        new("55d6ff"), new("ff7568"), new("f5c45b"), new("7fe0a5"),
        new("c79bff"), new("ff86c8"), new("6fa8ff"), new("ff9e4f"), new("c9ee63")
    };

    private ImageTexture? _texture;
    private MapDocument? _document;
    private bool _dragging;

    public Action<Vec2>? OnFocusWorld { get; set; }

    public Rect2? CameraBounds { get; set; }

    public void UpdateDocument(MapDocument document)
    {
        _document = document;
        try
        {
            var scenario = document.ToScenario();
            var field = new TerrainField(document.BuildGrid(), scenario);
            var look = WorldShaders.LookFor(document.Biome ?? document.Id);
            var image = TopographicMapRenderer.RenderImage(
                field,
                scenario,
                look,
                4,
                visible: null,
                includeMarkers: true,
                startColors: StartColors);
            _texture = ImageTexture.CreateFromImage(image);
        }
        catch
        {
            _texture = null;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color("0d141c"));
        if (_document is null || _texture is null)
        {
            return;
        }

        var fit = FitRect(size, _document.Width, _document.Height);
        DrawTextureRect(_texture, fit, false, Colors.White);
        foreach (var area in _document.Areas)
        {
            var color = ParseColor(area.Color);
            if (area.Shape == MapAreaShape.Rect)
            {
                var a = WorldToLocal(area.Min, fit, _document);
                var b = WorldToLocal(area.Max, fit, _document);
                var rect = new Rect2(a, b - a).Abs();
                DrawRect(rect, new Color(color, 0.16f));
                DrawRect(rect, new Color(color, 0.95f), false, 1.2f);
            }
            else
            {
                var center = WorldToLocal(area.Center, fit, _document);
                var radiusX = area.Radius * fit.Size.X / Math.Max(1, _document.Width);
                var radiusY = area.Radius * fit.Size.Y / Math.Max(1, _document.Height);
                var points = new Vector2[28];
                for (var i = 0; i < points.Length; i++)
                {
                    var angle = i * MathF.Tau / points.Length;
                    points[i] = center + new Vector2(MathF.Cos(angle) * radiusX, MathF.Sin(angle) * radiusY);
                }

                DrawColoredPolygon(points, new Color(color, 0.16f));
                DrawPolyline(points.Append(points[0]).ToArray(), new Color(color, 0.95f), 1.2f);
            }
        }

        if (CameraBounds is Rect2 bounds && _document is not null)
        {
            var a = WorldToLocal(new Vec2(bounds.Position.X, bounds.Position.Y), fit, _document);
            var b = WorldToLocal(new Vec2(bounds.End.X, bounds.End.Y), fit, _document);
            var rect = new Rect2(a, b - a).Abs();
            DrawRect(rect, new Color(1f, 1f, 1f, 0.9f), false, 1.4f);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
        {
            _dragging = button.Pressed;
            if (button.Pressed)
            {
                PanTo(button.Position);
            }

            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion motion && _dragging)
        {
            PanTo(motion.Position);
            AcceptEvent();
        }
    }

    private void PanTo(Vector2 local)
    {
        if (_document is null)
        {
            return;
        }

        var fit = FitRect(Size, _document.Width, _document.Height);
        if (fit.Size.X <= 0f || fit.Size.Y <= 0f)
        {
            return;
        }

        var normalized = (local - fit.Position) / fit.Size;
        var x = Math.Clamp(normalized.X, 0f, 1f) * _document.Width;
        var y = Math.Clamp(normalized.Y, 0f, 1f) * _document.Height;
        OnFocusWorld?.Invoke(new Vec2(x, y));
    }

    private static Rect2 FitRect(Vector2 available, int mapWidth, int mapHeight)
    {
        if (mapWidth <= 0 || mapHeight <= 0)
        {
            return new Rect2(Vector2.Zero, available);
        }

        var scale = MathF.Min(available.X / mapWidth, available.Y / mapHeight);
        var width = mapWidth * scale;
        var height = mapHeight * scale;
        return new Rect2((available.X - width) * 0.5f, (available.Y - height) * 0.5f, width, height);
    }

    private static Vector2 WorldToLocal(Vec2 world, Rect2 fit, MapDocument document) =>
        fit.Position + new Vector2(
            world.X / Math.Max(1, document.Width) * fit.Size.X,
            world.Y / Math.Max(1, document.Height) * fit.Size.Y);

    private static Color ParseColor(string value)
    {
        try
        {
            return Color.FromHtml(value);
        }
        catch
        {
            return new Color("55d6ff");
        }
    }
}
