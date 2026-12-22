using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;
using Vibecraft.Ai.Bot;
using Vibecraft.Ai.Matches;
using Vibecraft.Client.UI;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;
using EditorSelection = Vibecraft.Client.UI.EditorSelection;

namespace Vibecraft.Client;

/// <summary>
/// In-game 3D Map Editor orchestration: session lifecycle, input/tool handling,
/// editor overlays, live MCP bridge draining, Playtest launch/return, CLI flags and
/// the headless --verify-editor self-test.
/// </summary>
public partial class Main
{
    private sealed class EditorDragState
    {
        public EditorSelection Selection { get; init; } = EditorSelection.None;
        public Vec2 StartWorld { get; init; }
        public Vec2 OriginalPosition { get; init; }
        public MapAreaDefinition? OriginalArea { get; init; }
        public EditorAreaHandle Handle { get; init; } = EditorAreaHandle.Move;
    }

    private enum EditorAreaHandle
    {
        Move,
        Min,
        Max,
        CircleEdge
    }

    private MapEditorSession? _editorSession;
    private MapEditorView? _mapEditorView;
    private bool _mapEditorViewConfigured;
    private EditorBridgeServer? _editorBridge;
    private MatchLibrary? _baseLibrary;

    private string _customMapsDir = string.Empty;
    private bool _editorOpenRequested;
    private string? _editorOpenArgument;
    private bool _editorBridgeRequested;
    private int _editorBridgeRequestedPort = -1;
    private bool _verifyEditor;

    private bool _isEditorPlaytest;
    private readonly Dictionary<int, ScenarioSlotController> _editorPlaytestControllers = new();
    private float _editorPlaytestReturnCellSize = 30f;
    private Vec2 _editorPlaytestReturnCameraCenter = new(20f, 12f);

    private EditorSelection _editorSelection = EditorSelection.None;
    private float _editorCellSize = 30f;
    private Vec2 _editorCameraCenter = new(20f, 12f);
    private MapValidationReport? _editorValidation;
    private bool _editorHoverValid;
    private Vec2 _editorHoverWorld;
    private GridPos _editorHoverCell;
    private bool _editorPainting;
    private GridPos _editorStrokeStart;
    private GridPos _editorStrokeCurrent;
    private Vec2 _editorStrokeStartWorld;
    private bool _editorAreaDrawing;
    private Vec2 _editorAreaStartWorld;
    private bool _editorPanning;
    private EditorDragState? _editorDrag;
    private Action<string>? _editorAreaPickCallback;
    private GridPos _editorLastPaintedCell = new(-9999, -9999);

    private string _triggerBannerSpeaker = string.Empty;
    private string _triggerBannerText = string.Empty;
    private int _triggerBannerStartTick = -1;
    private int _triggerBannerDuration = 240;
    private int _lastTriggerMessageCount;
    private int _lastTriggerPingCount;

    // ---------------------------------------------------------------------
    // Startup / CLI flags / custom maps
    // ---------------------------------------------------------------------

    private void PreScanEditorArguments(string[] arguments)
    {
        var directory = ProjectSettings.GlobalizePath("user://maps");
        for (var i = 0; i < arguments.Length; i++)
        {
            var argument = arguments[i];
            if (argument.StartsWith("--custom-maps-dir=", StringComparison.Ordinal))
            {
                var value = argument["--custom-maps-dir=".Length..].Trim();
                if (value.Length > 0)
                {
                    directory = value;
                }
            }
            else if (argument == "--custom-maps-dir" && i + 1 < arguments.Length)
            {
                var value = arguments[i + 1].Trim();
                if (value.Length > 0)
                {
                    directory = value;
                }

                i++;
            }
        }

        try
        {
            _customMapsDir = Path.GetFullPath(directory);
            Directory.CreateDirectory(_customMapsDir);
        }
        catch
        {
            _customMapsDir = ProjectSettings.GlobalizePath("user://maps");
        }
    }

    private void ReloadCustomMapLibrary()
    {
        if (_baseLibrary is null || _table is null || string.IsNullOrWhiteSpace(_customMapsDir))
        {
            return;
        }

        try
        {
            _library = _baseLibrary.LoadCustomMapsFromDirectory(_customMapsDir, _table);
            _scenarioPreviewTextures.Clear();
            if (_screen == ScreenMode.Menu)
            {
                RefreshLobbyView();
            }
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Custom map load failed: {exception.Message}");
        }
    }

    private void ConfigureMapEditorView()
    {
        if (_mapEditorView is null)
        {
            _mapEditorView = AddUiView<MapEditorView>("res://UI/MapEditorView.tscn");
        }

        if (_mapEditorViewConfigured)
        {
            return;
        }

        if (_library is null)
        {
            return;
        }

        _mapEditorView.Configure(
            UiPalette.Create(_highContrast),
            _gameFonts,
            _library.Catalog,
            _customMapsDir);
        _mapEditorView.OnNewRequested = () => _mapEditorView?.ShowNewMapModal();
        _mapEditorView.OnOpenRequested = OpenEditorMapModal;
        _mapEditorView.OnSaveRequested = () => SaveEditorMap(saveAs: false);
        _mapEditorView.OnSaveAsRequested = () => _mapEditorView?.ShowSaveAsModal();
        _mapEditorView.OnUndoRequested = EditorUndo;
        _mapEditorView.OnRedoRequested = EditorRedo;
        _mapEditorView.OnPlaytestRequested = StartEditorPlaytest;
        _mapEditorView.OnMenuRequested = ExitEditorToMenu;
        _mapEditorView.OnBridgeToggleRequested = () =>
        {
            if (_editorBridge is { IsRunning: true })
            {
                StopEditorBridge();
                RefreshEditorUi();
            }
            else
            {
                StartEditorBridge();
                RefreshEditorUi();
            }
        };
        _mapEditorView.OnDocumentMutated = HandleEditorDocumentMutation;
        _mapEditorView.OnStateChanged = () =>
        {
            _worldOverlayCanvas?.QueueRedraw();
            RequestRedraw();
        };
        _mapEditorView.OnSelectionChanged = selection =>
        {
            _editorSelection = selection;
            RefreshEditorUi();
        };
        _mapEditorView.OnFocusWorld = FocusEditorCamera;
        _mapEditorView.OnBeginAreaPick = BeginEditorAreaPick;
        _mapEditorView.OnOpenCatalogEntry = entry => LoadEditorMapPath(entry.FilePath);
        _mapEditorView.OnNewMapConfirmed = CreateNewEditorMap;
        _mapEditorView.OnSaveAsConfirmed = SaveEditorMapAs;
        _mapEditorView.OnStatusMessage = ShowEditorStatus;
        ConfigureStoryStudioIntegration();
        _mapEditorViewConfigured = true;
    }

    private void EnsureEditorView()
    {
        if (_mapEditorView is null)
        {
            ConfigureMapEditorView();
        }
        else if (!_mapEditorViewConfigured)
        {
            ConfigureMapEditorView();
        }
    }

    private void ShowEditorStatus(string message)
    {
        _mapEditorView?.SetStatus(message);
        if (_editorBridge is { IsRunning: true })
        {
            // Keep the status line useful while a bridge session is active.
        }
    }

    // ---------------------------------------------------------------------
    // Screen lifecycle
    // ---------------------------------------------------------------------

    private void OpenMapEditor(string? target = null, bool blank = false)
    {
        EnsureEditorView();
        if (_library is null || _table is null)
        {
            return;
        }

        if (_editorSession is null)
        {
            _editorSession = new MapEditorSession();
            if (string.IsNullOrWhiteSpace(target))
            {
                _editorSession.NewMap("untitled_map", "Untitled Map", 40, 24, "hearthline_meadow", MapSymmetryMode.None);
                blank = false;
            }
        }

        if (!string.IsNullOrWhiteSpace(target))
        {
            if (TryResolveEditorMapPath(target!, out var path))
            {
                if (!LoadEditorMapPath(path, fixCamera: true, activateScreen: false))
                {
                    _editorSession.NewMap("untitled_map", "Untitled Map", 40, 24, "hearthline_meadow", MapSymmetryMode.None);
                }
            }
            else
            {
                ShowEditorStatus($"Map '{target}' was not found; opened a blank map.");
                _editorSession.NewMap("untitled_map", "Untitled Map", 40, 24, "hearthline_meadow", MapSymmetryMode.None);
            }
        }
        else if (blank && _editorSession.SourcePath is null && _editorSession.Document.Starts.Count == 0)
        {
            _editorSession.NewMap("untitled_map", "Untitled Map", 40, 24, "hearthline_meadow", MapSymmetryMode.None);
        }
        else if (_editorSession.Document.Width <= 0 || _editorSession.Document.Cells.Length == 0)
        {
            _editorSession.NewMap("untitled_map", "Untitled Map", 40, 24, "hearthline_meadow", MapSymmetryMode.None);
        }

        _editorSelection = EditorSelection.None;
        ActivateEditorScreen(rebuildTerrain: true, refreshUi: true, recenterCamera: true);
    }

    private bool TryResolveEditorMapPath(string target, out string path)
    {
        path = string.Empty;
        var trimmed = target.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        if (File.Exists(trimmed))
        {
            path = Path.GetFullPath(trimmed);
            return true;
        }

        if (Path.IsPathRooted(trimmed))
        {
            return false;
        }

        foreach (var candidate in new[]
                 {
                     Path.Combine(_customMapsDir, trimmed),
                     Path.Combine(_customMapsDir, trimmed + ".vcmap.json"),
                     Path.Combine(_customMapsDir, trimmed + ".json"),
                     Path.Combine(_dataRoot, trimmed),
                     Path.Combine(_dataRoot, "match", "scenarios", trimmed),
                     Path.Combine(_dataRoot, "match", "scenarios", trimmed + ".json"),
                     Path.Combine(_dataRoot, "campaign", "coop_scenarios", trimmed + ".json")
                 })
        {
            if (File.Exists(candidate))
            {
                path = Path.GetFullPath(candidate);
                return true;
            }
        }

        var entry = MapCatalogDiscovery.Discover(_dataRoot, _customMapsDir)
            .FirstOrDefault(candidate => string.Equals(candidate.Id, trimmed, StringComparison.OrdinalIgnoreCase));
        if (entry is not null && File.Exists(entry.FilePath))
        {
            path = Path.GetFullPath(entry.FilePath);
            return true;
        }

        return false;
    }

    private bool LoadEditorMapPath(string path, bool fixCamera = true, bool activateScreen = true)
    {
        if (_editorSession is null)
        {
            _editorSession = new MapEditorSession();
        }

        try
        {
            _editorSession.LoadFromFile(path, _dataRoot);
            _editorSelection = EditorSelection.None;
            if (activateScreen)
            {
                ActivateEditorScreen(rebuildTerrain: true, refreshUi: true, recenterCamera: fixCamera);
            }

            ShowEditorStatus($"Opened {Path.GetFileName(path)} ({_editorSession.Document.Width}×{_editorSession.Document.Height}, {_editorSession.Document.Biome}).");
            return true;
        }
        catch (Exception exception)
        {
            ShowEditorStatus($"Open failed: {exception.Message}");
            return false;
        }
    }

    private void ActivateEditorScreen(bool rebuildTerrain, bool refreshUi, bool recenterCamera = false)
    {
        if (_editorSession is null || _library is null)
        {
            return;
        }

        _screen = ScreenMode.MapEditor;
        _isEditorPlaytest = false;
        _overlayReturnToTitle = false;
        var document = _editorSession.Document;
        if (recenterCamera)
        {
            _editorCameraCenter = new Vec2(document.Width * 0.5f, document.Height * 0.5f);
            _editorCellSize = Math.Clamp(
                720f / Math.Max(24, Math.Max(document.Width, document.Height)),
                12f,
                40f);
        }

        _world?.SetWorldVisible(true);
        if (rebuildTerrain)
        {
            _world?.BuildForEditor(_library.Catalog, document);
        }
        else
        {
            _world?.SyncEditorObjects(document);
        }

        _world?.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        _audio?.PlayMusic("menu");
        UpdateScreenViews();
        if (_mapEditorView is not null)
        {
            _mapEditorView.Visible = true;
        }

        if (refreshUi)
        {
            RefreshEditorUi();
        }

        GetWindow().Title = $"Vibecraft - Map Editor - {document.Name}";
        UpdateEditorMinimapBounds();
        _worldOverlayCanvas?.QueueRedraw();
        RequestRedraw();
    }

    private void ExitEditorToMenu()
    {
        StopEditorBridge();
        _isEditorPlaytest = false;
        _screen = ScreenMode.Title;
        _world?.SetWorldVisible(false);
        UpdateScreenViews();
        _mainMenuView?.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
        _mainMenuView?.SetCampaignProgress(
            _campaignProgress?.CompletedMissionIds.Count ?? 0,
            _campaignCatalog?.Missions.Count ?? 0);
        GetWindow().Title = "Vibecraft - The Hearthline";
        RequestRedraw();
    }

    private void RefreshEditorUi(bool rebuildLeft = true, bool rebuildMinimap = true)
    {
        if (_editorSession is null || _library is null || _table is null || _mapEditorView is null)
        {
            return;
        }

        ClampEditorSelection();
        _editorValidation = _editorSession.Validate(_library.Catalog, _table);
        var entries = MapCatalogDiscovery.Discover(_dataRoot, _customMapsDir);
        _mapEditorView.Refresh(
            _editorSession,
            _editorValidation,
            entries,
            _editorSelection,
            _editorBridge?.IsRunning == true,
            _editorBridge?.Port ?? 0,
            rebuildMinimap,
            rebuildLeft);
    }

    private void HandleEditorDocumentMutation(MapEditorChangeKind kind)
    {
        if (_editorSession is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        var onlySoft = (kind & MapEditorChangeKind.TriggersSoft) != 0 &&
                       (kind & ~MapEditorChangeKind.TriggersSoft) == 0;
        var rebuildTerrain = (kind & (MapEditorChangeKind.Terrain | MapEditorChangeKind.Metadata |
                                      MapEditorChangeKind.Resize | MapEditorChangeKind.History |
                                      MapEditorChangeKind.Open | MapEditorChangeKind.Props |
                                      MapEditorChangeKind.QuietZones)) != 0;
        var syncObjects = rebuildTerrain ||
                          (kind & (MapEditorChangeKind.Objects | MapEditorChangeKind.Entities |
                                   MapEditorChangeKind.Areas | MapEditorChangeKind.Resize |
                                   MapEditorChangeKind.History | MapEditorChangeKind.Open |
                                   MapEditorChangeKind.Players | MapEditorChangeKind.Story |
                                   MapEditorChangeKind.Roster)) != 0;
        if (rebuildTerrain)
        {
            _world?.RebuildTerrainForEditor(doc, includeDressing: true);
        }

        if (syncObjects)
        {
            _world?.SyncEditorObjects(doc);
        }

        _world?.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        var rebuildMinimap = !onlySoft &&
                             (kind & (MapEditorChangeKind.Terrain | MapEditorChangeKind.Objects |
                                      MapEditorChangeKind.Entities | MapEditorChangeKind.Areas |
                                      MapEditorChangeKind.Metadata | MapEditorChangeKind.Resize |
                                      MapEditorChangeKind.History | MapEditorChangeKind.Open |
                                      MapEditorChangeKind.Props | MapEditorChangeKind.QuietZones)) != 0;
        RefreshEditorUi(rebuildLeft: !onlySoft || kind == MapEditorChangeKind.None, rebuildMinimap: rebuildMinimap);
        if ((kind & MapEditorChangeKind.Metadata) != 0 && _mapEditorView is not null)
        {
            GetWindow().Title = $"Vibecraft - Map Editor - {doc.Name}";
        }

        UpdateEditorMinimapBounds();
        _worldOverlayCanvas?.QueueRedraw();
        RequestRedraw();
    }

    private void ClampEditorSelection()
    {
        if (_editorSession is null || _editorSelection.Kind == EditorSelectionKind.None)
        {
            return;
        }

        var doc = _editorSession.Document;
        var valid = _editorSelection.Kind switch
        {
            EditorSelectionKind.Start => doc.Starts.Any(start => start.Slot == _editorSelection.Index),
            EditorSelectionKind.Node => _editorSelection.Index >= 0 && _editorSelection.Index < doc.Nodes.Count,
            EditorSelectionKind.Watchtower => doc.Watchtowers.Any(tower => tower.Id == _editorSelection.Key),
            EditorSelectionKind.Destructible => doc.Destructibles.Any(rock => rock.Id == _editorSelection.Key),
            EditorSelectionKind.PreplacedUnit => doc.PreplacedUnits.Any(unit => unit.Id == _editorSelection.Key),
            EditorSelectionKind.PreplacedBuilding => doc.PreplacedBuildings.Any(building => building.Id == _editorSelection.Key),
            EditorSelectionKind.Area => doc.Areas.Any(area => area.Id == _editorSelection.Key),
            EditorSelectionKind.BaseSite => true,
            _ => true
        };
        if (!valid)
        {
            _editorSelection = EditorSelection.None;
        }
    }

    private void SetEditorSelection(EditorSelection selection)
    {
        _editorSelection = selection;
        RefreshEditorUi(rebuildLeft: false, rebuildMinimap: false);
        _worldOverlayCanvas?.QueueRedraw();
    }

    private void DeleteSelectedEditorObject()
    {
        if (_editorSession is null || _editorSelection.Kind == EditorSelectionKind.None)
        {
            return;
        }

        var selection = _editorSelection;
        var changed = MapEditorChangeKind.Objects;
        switch (selection.Kind)
        {
            case EditorSelectionKind.Start:
                _editorSession.RemoveStart(selection.Index);
                changed |= MapEditorChangeKind.Entities;
                break;
            case EditorSelectionKind.Node:
                _editorSession.RemoveResourceNode(selection.Index);
                break;
            case EditorSelectionKind.Watchtower:
                _editorSession.RemoveWatchtower(selection.Key);
                break;
            case EditorSelectionKind.Destructible:
                _editorSession.RemoveDestructible(selection.Key);
                break;
            case EditorSelectionKind.PreplacedUnit:
                _editorSession.RemovePreplacedUnit(selection.Key);
                changed |= MapEditorChangeKind.Entities;
                break;
            case EditorSelectionKind.PreplacedBuilding:
                _editorSession.RemovePreplacedBuilding(selection.Key);
                changed |= MapEditorChangeKind.Entities;
                break;
            case EditorSelectionKind.Area:
                _editorSession.RemoveArea(selection.Key);
                changed |= MapEditorChangeKind.Areas;
                break;
            default:
                return;
        }

        _editorSelection = EditorSelection.None;
        HandleEditorDocumentMutation(changed);
        ShowEditorStatus("Deleted selection.");
    }

    private void EditorUndo()
    {
        if (_editorSession is null || !_editorSession.Undo())
        {
            return;
        }

        HandleEditorDocumentMutation(MapEditorChangeKind.History);
        ShowEditorStatus("Undo.");
    }

    private void EditorRedo()
    {
        if (_editorSession is null || !_editorSession.Redo())
        {
            return;
        }

        HandleEditorDocumentMutation(MapEditorChangeKind.History);
        ShowEditorStatus("Redo.");
    }

    private void OpenEditorMapModal()
    {
        RefreshEditorUi(rebuildLeft: false, rebuildMinimap: false);
        _mapEditorView?.ShowOpenModal();
    }

    private void SaveEditorMap(bool saveAs)
    {
        if (_editorSession is null)
        {
            return;
        }

        if (saveAs)
        {
            _mapEditorView?.ShowSaveAsModal();
            return;
        }

        var document = _editorSession.Document;
        var target = _editorSession.SourcePath;
        var sourceIsCustom = !string.IsNullOrWhiteSpace(target) && IsUnderDirectory(target!, _customMapsDir);
        var sourceIsBuiltIn = !string.IsNullOrWhiteSpace(target) && IsUnderDirectory(target!, _dataRoot);
        if (string.IsNullOrWhiteSpace(target) || (!sourceIsCustom && sourceIsBuiltIn))
        {
            var id = string.IsNullOrWhiteSpace(document.Id) ? "untitled_map" : SanitizeFileName(document.Id);
            target = Path.Combine(_customMapsDir, $"{id}.vcmap.json");
        }

        SaveEditorToPath(target!, markStatus: true);
    }

    private void SaveEditorMapAs(string path)
    {
        if (_editorSession is null || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var trimmed = path.Trim();
        if (!trimmed.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            trimmed += ".vcmap.json";
        }

        SaveEditorToPath(Path.GetFullPath(trimmed), markStatus: true);
    }

    private void SaveEditorToPath(string path, bool markStatus)
    {
        if (_editorSession is null)
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var saved = _editorSession.Save(path);
            ReloadCustomMapLibrary();
            RefreshEditorUi();
            if (markStatus)
            {
                ShowEditorStatus($"Saved {saved}");
            }
        }
        catch (Exception exception)
        {
            ShowEditorStatus($"Save failed: {exception.Message}");
        }
    }

    private static bool IsUnderDirectory(string path, string directory)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            var fullDirectory = Path.GetFullPath(directory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            return fullPath.StartsWith(fullDirectory, OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static string SanitizeFileName(string value)
    {
        var builder = new StringBuilder();
        foreach (var ch in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch) || ch is '_' or '-')
            {
                builder.Append(ch);
            }
            else if (ch is ' ' or '/')
            {
                builder.Append('_');
            }
        }

        return builder.Length == 0 ? "untitled_map" : builder.ToString();
    }

    private void CreateNewEditorMap(NewMapRequest request)
    {
        if (_editorSession is null)
        {
            _editorSession = new MapEditorSession();
        }

        try
        {
            _editorSession.NewMap(
                request.Id,
                request.Name,
                Math.Clamp(request.Width, 16, 128),
                Math.Clamp(request.Height, 16, 128),
                request.Biome,
                request.Symmetry);
            if (request.AutoStampBases)
            {
                var width = _editorSession.Document.Width;
                var height = _editorSession.Document.Height;
                var y = height * 0.5f;
                var left = MathF.Max(6f, width * 0.22f);
                var right = MathF.Max(left + 8f, width - left);
                _editorSession.StampBase(new Vec2(left, y), true, 0f, 8, 2, addStartSlot: true, applySymmetry: false);
                _editorSession.StampBase(new Vec2(MathF.Min(right, width - 6f), y), true, 180f, 8, 2, addStartSlot: true, applySymmetry: false);
            }

            _editorSelection = EditorSelection.None;
            _editorCameraCenter = new Vec2(_editorSession.Document.Width * 0.5f, _editorSession.Document.Height * 0.5f);
            _editorCellSize = Math.Clamp(
                720f / Math.Max(24, Math.Max(_editorSession.Document.Width, _editorSession.Document.Height)),
                12f,
                40f);
            ActivateEditorScreen(rebuildTerrain: true, refreshUi: true, recenterCamera: false);
            ShowEditorStatus($"Created '{request.Name}' ({request.Width}×{request.Height}, {request.Biome}).");
        }
        catch (Exception exception)
        {
            ShowEditorStatus($"New map failed: {exception.Message}");
        }
    }

    // ---------------------------------------------------------------------
    // Process / input
    // ---------------------------------------------------------------------

    private void ProcessMapEditor(double delta)
    {
        DrainEditorBridgeRequests();
        if (_screen != ScreenMode.MapEditor || _editorSession is null || _world is null)
        {
            return;
        }

        if (_mapEditorView is not null &&
            !_editorDirectorMode &&
            !_editorPreviewActive &&
            !_mapEditorView.IsTextInputFocused &&
            !_mapEditorView.IsModalOpen &&
            !Input.IsKeyPressed(Key.Ctrl) &&
            !Input.IsKeyPressed(Key.Meta))
        {
            if (Input.IsKeyPressed(Key.Q))
            {
                _world.RotateYaw(-85f * (float)delta);
            }

            if (Input.IsKeyPressed(Key.E))
            {
                _world.RotateYaw(85f * (float)delta);
            }

            var pan = Vector2.Zero;
            if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A))
            {
                pan.X -= 1f;
            }

            if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D))
            {
                pan.X += 1f;
            }

            if (Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.W))
            {
                pan.Y -= 1f;
            }

            if (Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S))
            {
                pan.Y += 1f;
            }

            if (pan.LengthSquared() > 0f)
            {
                pan = pan.Normalized() * (float)(420.0 * delta);
                _editorCameraCenter += ScreenDeltaToWorldDelta(pan);
                ClampEditorCamera();
            }

            if (Input.IsKeyPressed(Key.Equal) || Input.IsKeyPressed(Key.KpAdd))
            {
                _editorCellSize = Math.Clamp(_editorCellSize * (1f + 1.4f * (float)delta), 8f, 64f);
            }

            if (Input.IsKeyPressed(Key.Minus) || Input.IsKeyPressed(Key.KpSubtract))
            {
                _editorCellSize = Math.Clamp(_editorCellSize / (1f + 1.4f * (float)delta), 8f, 64f);
            }
        }

        ClampEditorCamera();
        _world.UpdateEditorView(_editorCellSize, _editorCameraCenter, delta);
        ProcessEditorDirectorCamera(delta);
        ProcessEditorStoryPreview(delta);
        ProcessEditorAtmospherePreview(delta);
        UpdateEditorMinimapBounds();
        _worldOverlayCanvas?.QueueRedraw();
    }

    private void ClampEditorCamera()
    {
        if (_editorSession is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        _editorCameraCenter = new Vec2(
            Math.Clamp(_editorCameraCenter.X, 0f, MathF.Max(1f, doc.Width)),
            Math.Clamp(_editorCameraCenter.Y, 0f, MathF.Max(1f, doc.Height)));
    }

    private void FocusEditorCamera(Vec2 world)
    {
        if (_editorSession is null)
        {
            return;
        }

        _editorCameraCenter = world;
        ClampEditorCamera();
        _world?.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        UpdateEditorMinimapBounds();
        _worldOverlayCanvas?.QueueRedraw();
        RequestRedraw();
    }

    private void UpdateEditorMinimapBounds()
    {
        if (_mapEditorView?.Minimap is null || _editorSession is null || _world is null)
        {
            return;
        }

        if (_world.TryScreenToWorld(new Vector2(270f, 56f), out var topLeft) &&
            _world.TryScreenToWorld(new Vector2(1056f, 712f), out var bottomRight))
        {
            var min = new Vec2(MathF.Min(topLeft.X, bottomRight.X), MathF.Min(topLeft.Y, bottomRight.Y));
            var max = new Vec2(MathF.Max(topLeft.X, bottomRight.X), MathF.Max(topLeft.Y, bottomRight.Y));
            _mapEditorView.Minimap.CameraBounds = new Rect2(
                min.X,
                min.Y,
                max.X - min.X,
                max.Y - min.Y);
            _mapEditorView.Minimap.QueueRedraw();
        }
    }

    private Vec2 ScreenDeltaToWorldDelta(Vector2 screenDelta)
    {
        if (_world is null)
        {
            return new Vec2(screenDelta.X / MathF.Max(1f, _editorCellSize), screenDelta.Y / MathF.Max(1f, _editorCellSize));
        }

        var anchor = new Vector2(640f, 360f);
        if (_world.TryScreenToWorld(anchor, out var before) &&
            _world.TryScreenToWorld(anchor + screenDelta, out var after))
        {
            return after - before;
        }

        return new Vec2(screenDelta.X / MathF.Max(1f, _editorCellSize), screenDelta.Y / MathF.Max(1f, _editorCellSize));
    }

    private void ZoomEditorAt(Vector2 screen, float factor)
    {
        if (_editorSession is null || _world is null)
        {
            return;
        }

        if (!TryEditorScreenToWorld(screen, out var before))
        {
            _editorCellSize = Math.Clamp(_editorCellSize * factor, 8f, 64f);
            return;
        }

        _editorCellSize = Math.Clamp(_editorCellSize * factor, 8f, 64f);
        _world.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        if (TryEditorScreenToWorld(screen, out var after))
        {
            _editorCameraCenter += before - after;
            ClampEditorCamera();
        }

        _world.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        UpdateEditorMinimapBounds();
        _worldOverlayCanvas?.QueueRedraw();
    }

    private void HandleEditorInput(InputEvent @event)
    {
        if (_editorSession is null || _mapEditorView is null)
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_mapEditorView.IsModalOpen)
                {
                    _mapEditorView.CloseModal();
                }
                else if (_editorPreviewActive)
                {
                    StopEditorCameraPreview();
                    ShowEditorStatus("Preview stopped — editor camera restored.");
                }
                else if (_editorDirectorMode)
                {
                    SetEditorDirectorMode(false);
                }
                else if (_mapEditorView.WorldTool != StoryWorldTool.None)
                {
                    _mapEditorView.SetWorldTool(StoryWorldTool.None);
                    ShowEditorStatus("Story world placement cancelled.");
                }
                else if (_editorAreaPickCallback is not null)
                {
                    _editorAreaPickCallback = null;
                    _mapEditorView.SetAreaPickPending(false);
                    ShowEditorStatus("Area pick cancelled.");
                }
                else if (_editorPainting || _editorDrag is not null || _editorAreaDrawing)
                {
                    CancelEditorInteraction();
                }
                else if (_editorSelection.Kind != EditorSelectionKind.None)
                {
                    SetEditorSelection(EditorSelection.None);
                }

                GetViewport().SetInputAsHandled();
                return;
            }

            if (_mapEditorView.IsTextInputFocused || _mapEditorView.IsModalOpen)
            {
                return;
            }

            if (_mapEditorView.HandleStoryStudioKey(key))
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_editorDirectorMode || _editorPreviewActive)
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.CtrlPressed)
            {
                switch (key.Keycode)
                {
                    case Key.Z:
                        if (key.ShiftPressed)
                        {
                            EditorRedo();
                        }
                        else
                        {
                            EditorUndo();
                        }

                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.Y:
                        EditorRedo();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.S:
                        if (key.ShiftPressed)
                        {
                            _mapEditorView.ShowSaveAsModal();
                        }
                        else
                        {
                            SaveEditorMap(saveAs: false);
                        }

                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.N:
                        _mapEditorView.ShowNewMapModal();
                        GetViewport().SetInputAsHandled();
                        return;
                    case Key.O:
                        OpenEditorMapModal();
                        GetViewport().SetInputAsHandled();
                        return;
                }
            }

            if (key.Keycode == Key.Delete)
            {
                DeleteSelectedEditorObject();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode == Key.F5)
            {
                StartEditorPlaytest();
                GetViewport().SetInputAsHandled();
                return;
            }

        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_editorDirectorMode)
            {
                if (_editorDirectorDragging)
                {
                    _editorDirectorYawDeg -= motion.Relative.X * 0.18f;
                    _editorDirectorPitchDeg = Math.Clamp(_editorDirectorPitchDeg - motion.Relative.Y * 0.18f, -85f, 80f);
                    _editorDirectorYawDeg = Mathf.PosMod(_editorDirectorYawDeg, 360f);
                    ApplyEditorDirectorCamera();
                }

                _worldOverlayCanvas?.QueueRedraw();
                return;
            }

            if (_editorPreviewActive)
            {
                return;
            }

            if (!TryEditorScreenToWorld(motion.Position, out var world))
            {
                return;
            }

            UpdateEditorHover(world);
            if (_editorPanning)
            {
                _editorCameraCenter += ScreenDeltaToWorldDelta(motion.Relative);
                ClampEditorCamera();
                UpdateEditorMinimapBounds();
                _worldOverlayCanvas?.QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            }

            var cell = GridGeometry.CellOf(world);
            if (_editorPainting)
            {
                _editorStrokeCurrent = cell;
                if ((_editorSession.Document.Width > 0) && _mapEditorView.ActiveLeftTab == EditorToolTab.Terrain &&
                    _mapEditorView.TerrainMode == TerrainBrushMode.Brush)
                {
                    if (cell != _editorLastPaintedCell)
                    {
                        _editorLastPaintedCell = cell;
                        _editorSession.PaintTerrainBrush(cell, _mapEditorView.TerrainRadius, _mapEditorView.TerrainKind);
                        LiveRefreshEditorTerrain();
                    }
                }
                else if (_editorSession.Document.Width > 0 && _mapEditorView.ActiveLeftTab == EditorToolTab.Elevation &&
                         _editorPainting)
                {
                    if (cell != _editorLastPaintedCell)
                    {
                        _editorLastPaintedCell = cell;
                        var cells = CircleCells(cell, _mapEditorView.ElevationRadius);
                        _editorSession.PaintElevation(cells, _mapEditorView.ElevationOp, _mapEditorView.ElevationTier);
                        LiveRefreshEditorTerrain();
                    }
                }

                _worldOverlayCanvas?.QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_editorAreaDrawing)
            {
                _editorHoverWorld = ClampToDocument(world);
                _worldOverlayCanvas?.QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_editorDrag is not null)
            {
                UpdateEditorDrag(ClampToDocument(world));
                GetViewport().SetInputAsHandled();
                return;
            }

            _worldOverlayCanvas?.QueueRedraw();
            return;
        }

        if (@event is InputEventMouseButton mouse)
        {
            if (_editorDirectorMode)
            {
                if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && mouse.Pressed)
                {
                    _editorDirectorFov = CameraDirector.ClampFov(_editorDirectorFov + (mouse.ButtonIndex == MouseButton.WheelUp ? 2.5f : -2.5f));
                    ApplyEditorDirectorCamera();
                }
                else if (mouse.ButtonIndex == MouseButton.Right)
                {
                    _editorDirectorDragging = mouse.Pressed;
                }

                GetViewport().SetInputAsHandled();
                return;
            }

            if (_editorPreviewActive)
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && mouse.Pressed &&
                IsEditorMapPoint(mouse.Position))
            {
                ZoomEditorAt(mouse.Position, mouse.ButtonIndex == MouseButton.WheelUp ? 1.15f : 1f / 1.15f);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (mouse.ButtonIndex is MouseButton.Right or MouseButton.Middle)
            {
                _editorPanning = mouse.Pressed;
                GetViewport().SetInputAsHandled();
                return;
            }

            if (mouse.ButtonIndex != MouseButton.Left || !IsEditorMapPoint(mouse.Position))
            {
                return;
            }

            if (!TryEditorScreenToWorld(mouse.Position, out var world))
            {
                return;
            }

            UpdateEditorHover(world);
            if (mouse.Pressed)
            {
                HandleEditorLeftPress(world);
            }
            else
            {
                HandleEditorLeftRelease(world);
            }

            GetViewport().SetInputAsHandled();
        }
    }

    private bool IsEditorMapPoint(Vector2 screen)
    {
        if (_mapEditorView is not null && _mapEditorView.IsModalOpen)
        {
            return false;
        }

        if (_mapEditorView is not null && _mapEditorView.StoryStudioMode)
        {
            var left = _mapEditorView.ActiveLeftWidth;
            var right = 1280f - _mapEditorView.ActiveRightWidth;
            var bottom = 720f - _mapEditorView.ActiveBottomHeight;
            return screen.X >= left && screen.X <= right && screen.Y >= 50f && screen.Y <= bottom;
        }

        return screen.X >= 268f && screen.X <= 1060f && screen.Y >= 50f && screen.Y <= 716f;
    }

    private bool TryEditorScreenToWorld(Vector2 screen, out Vec2 world)
    {
        world = Vec2.Zero;
        if (_world is null)
        {
            return false;
        }

        if (_world.TryScreenToTerrain(screen, out world))
        {
            return true;
        }

        return _world.TryScreenToWorld(screen, out world);
    }

    private void UpdateEditorHover(Vec2 world)
    {
        if (_editorSession is null)
        {
            return;
        }

        _editorHoverValid = true;
        _editorHoverWorld = world;
        var cell = GridGeometry.CellOf(world);
        var doc = _editorSession.Document;
        _editorHoverCell = new GridPos(
            Math.Clamp(cell.X, 0, Math.Max(0, doc.Width - 1)),
            Math.Clamp(cell.Y, 0, Math.Max(0, doc.Height - 1)));
    }

    private Vec2 ClampToDocument(Vec2 world)
    {
        if (_editorSession is null)
        {
            return world;
        }

        return new Vec2(
            Math.Clamp(world.X, 0f, _editorSession.Document.Width),
            Math.Clamp(world.Y, 0f, _editorSession.Document.Height));
    }

    private void HandleEditorLeftPress(Vec2 world)
    {
        if (_editorSession is null || _mapEditorView is null)
        {
            return;
        }

        if (_mapEditorView.StoryStudioMode && _mapEditorView.WorldTool != StoryWorldTool.None)
        {
            var point = ClampToDocument(world);
            if (_mapEditorView.WorldTool == StoryWorldTool.PlaceProp)
            {
                var id = NextUniqueDocumentId("prop", _editorSession.Document.Props.Select(prop => prop.Id));
                _editorSession.UpsertNarrativeProp(new MapPropDefinition(
                    id,
                    "memory_monolith",
                    point,
                    0f,
                    1f,
                    false,
                    null,
                    id,
                    "#f5c45b"));
                _mapEditorView.SetWorldTool(StoryWorldTool.None);
                _mapEditorView.SelectStoryItem(StorySelectionKind.Prop, id);
                HandleEditorDocumentMutation(MapEditorChangeKind.Props | MapEditorChangeKind.Story);
                ShowEditorStatus($"Placed narrative prop '{id}' at ({point.X:0.0}, {point.Y:0.0}).");
            }
            else if (_mapEditorView.WorldTool == StoryWorldTool.PlaceQuietZone)
            {
                var id = NextUniqueDocumentId("quiet", _editorSession.Document.QuietZones.Select(zone => zone.Id));
                _editorSession.UpsertQuietZone(new QuietZoneDefinition(
                    id,
                    "Quiet Zone",
                    MapAreaShape.Circle,
                    point,
                    Vec2.Zero,
                    Vec2.Zero,
                    4f,
                    true,
                    QuietZoneEffect.SlowAndMute,
                    0.5f,
                    0f,
                    6f));
                _mapEditorView.SetWorldTool(StoryWorldTool.None);
                _mapEditorView.SelectStoryItem(StorySelectionKind.QuietZone, id);
                HandleEditorDocumentMutation(MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story);
                ShowEditorStatus($"Placed Quiet zone '{id}' at ({point.X:0.0}, {point.Y:0.0}).");
            }

            return;
        }

        if (_editorAreaPickCallback is Action<string> pick)
        {
            var area = _editorSession.Document.Areas
                .OrderByDescending(candidate => candidate.Shape == MapAreaShape.Circle ? candidate.Radius : (candidate.Max.X - candidate.Min.X) * (candidate.Max.Y - candidate.Min.Y))
                .FirstOrDefault(candidate => candidate.Contains(world)) ??
                _editorSession.Document.Areas
                    .OrderBy(candidate => Vec2.DistanceSquared(candidate.TargetPoint, world))
                    .FirstOrDefault();
            if (area is not null)
            {
                _editorAreaPickCallback = null;
                _mapEditorView.SetAreaPickPending(false);
                pick(area.Id);
                ShowEditorStatus($"Picked area {area.Id}.");
            }
            else
            {
                ShowEditorStatus("No area found at that point. Click inside an area, or press Esc to cancel.");
            }

            return;
        }

        switch (_mapEditorView.ActiveLeftTab)
        {
            case EditorToolTab.Terrain:
            {
                var cell = GridGeometry.CellOf(world);
                if (_mapEditorView.TerrainMode == TerrainBrushMode.Fill)
                {
                    _editorSession.FloodFillTerrain(cell, _mapEditorView.TerrainKind);
                    HandleEditorDocumentMutation(MapEditorChangeKind.Terrain);
                    return;
                }

                _editorSession.BeginStroke();
                _editorPainting = true;
                _editorStrokeStart = cell;
                _editorStrokeCurrent = cell;
                _editorStrokeStartWorld = world;
                _editorLastPaintedCell = new GridPos(-9999, -9999);
                if (_mapEditorView.TerrainMode == TerrainBrushMode.Brush)
                {
                    _editorSession.PaintTerrainBrush(cell, _mapEditorView.TerrainRadius, _mapEditorView.TerrainKind);
                    _editorLastPaintedCell = cell;
                    LiveRefreshEditorTerrain();
                }

                _worldOverlayCanvas?.QueueRedraw();
                break;
            }
            case EditorToolTab.Elevation:
            {
                var cell = GridGeometry.CellOf(world);
                _editorSession.BeginStroke();
                _editorPainting = true;
                _editorStrokeStart = cell;
                _editorStrokeCurrent = cell;
                _editorStrokeStartWorld = world;
                _editorLastPaintedCell = new GridPos(-9999, -9999);
                var cells = CircleCells(cell, _mapEditorView.ElevationRadius);
                _editorSession.PaintElevation(cells, _mapEditorView.ElevationOp, _mapEditorView.ElevationTier);
                _editorLastPaintedCell = cell;
                LiveRefreshEditorTerrain();
                break;
            }
            case EditorToolTab.Objects:
                HandleEditorObjectPress(world);
                break;
            case EditorToolTab.Entities:
                PlaceEditorEntity(world);
                break;
            case EditorToolTab.Areas:
                _editorAreaDrawing = true;
                _editorAreaStartWorld = ClampToDocument(world);
                _editorHoverWorld = _editorAreaStartWorld;
                _worldOverlayCanvas?.QueueRedraw();
                break;
        }
    }

    private void HandleEditorLeftRelease(Vec2 world)
    {
        if (_editorSession is null || _mapEditorView is null)
        {
            return;
        }

        if (_editorPainting)
        {
            var cell = GridGeometry.CellOf(world);
            _editorStrokeCurrent = cell;
            var tab = _mapEditorView.ActiveLeftTab;
            if (tab == EditorToolTab.Terrain)
            {
                switch (_mapEditorView.TerrainMode)
                {
                    case TerrainBrushMode.Rect:
                        _editorSession.PaintTerrainRect(_editorStrokeStart, cell, _mapEditorView.TerrainKind);
                        break;
                    case TerrainBrushMode.Line:
                        _editorSession.PaintTerrainLine(_editorStrokeStart, cell, _mapEditorView.TerrainRadius, _mapEditorView.TerrainKind);
                        break;
                }
            }
            else if (tab == EditorToolTab.Elevation)
            {
                var cells = new List<GridPos>();
                if (_editorHoverWorld != default && Vec2.Distance(_editorHoverWorld, _editorStrokeStartWorld) > 0.001f &&
                    _editorStrokeStart != cell && _mapEditorView.ElevationOp == ElevationEditOp.SetTier &&
                    false)
                {
                    // Rect/line elevation strokes are handled as a swept circle below.
                }

                cells.AddRange(LineCells(_editorStrokeStart, cell, Math.Max(0, _mapEditorView.ElevationRadius - 1)));
                _editorSession.PaintElevation(cells, _mapEditorView.ElevationOp, _mapEditorView.ElevationTier);
            }

            _editorSession.EndStroke();
            _editorPainting = false;
            _editorLastPaintedCell = new GridPos(-9999, -9999);
            HandleEditorDocumentMutation(MapEditorChangeKind.Terrain);
            return;
        }

        if (_editorAreaDrawing)
        {
            _editorAreaDrawing = false;
            CreateAreaFromDrag(ClampToDocument(_editorAreaStartWorld), ClampToDocument(world));
            _worldOverlayCanvas?.QueueRedraw();
            return;
        }

        if (_editorDrag is not null)
        {
            var selection = _editorDrag.Selection;
            _editorDrag = null;
            _editorSession.EndStroke();
            HandleEditorDocumentMutation(selection.Kind == EditorSelectionKind.Area
                ? MapEditorChangeKind.Areas | MapEditorChangeKind.Objects
                : MapEditorChangeKind.Objects | MapEditorChangeKind.Entities);
        }
    }

    private void CancelEditorInteraction()
    {
        if (_editorSession is null)
        {
            return;
        }

        if (_editorPainting)
        {
            _editorPainting = false;
            _editorSession.EndStroke();
            _editorLastPaintedCell = new GridPos(-9999, -9999);
            HandleEditorDocumentMutation(MapEditorChangeKind.Terrain);
        }

        if (_editorAreaDrawing)
        {
            _editorAreaDrawing = false;
            _worldOverlayCanvas?.QueueRedraw();
        }

        if (_editorDrag is not null)
        {
            _editorDrag = null;
            _editorSession.EndStroke();
            HandleEditorDocumentMutation(MapEditorChangeKind.Objects);
        }

        ShowEditorStatus("Cancelled.");
    }

    private void LiveRefreshEditorTerrain()
    {
        if (_editorSession is null)
        {
            return;
        }

        _world?.RebuildTerrainForEditor(_editorSession.Document, includeDressing: false);
        _world?.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        _worldOverlayCanvas?.QueueRedraw();
    }

    private static List<GridPos> CircleCells(GridPos center, int radius)
    {
        var cells = new List<GridPos>();
        var r = Math.Max(0, radius);
        for (var y = center.Y - r; y <= center.Y + r; y++)
        {
            for (var x = center.X - r; x <= center.X + r; x++)
            {
                var dx = x - center.X;
                var dy = y - center.Y;
                if (r == 0 || dx * dx + dy * dy <= r * r)
                {
                    cells.Add(new GridPos(x, y));
                }
            }
        }

        return cells;
    }

    private static List<GridPos> LineCells(GridPos from, GridPos to, int brushRadius)
    {
        var cells = new HashSet<GridPos>();
        var x0 = from.X;
        var y0 = from.Y;
        var x1 = to.X;
        var y1 = to.Y;
        var dx = Math.Abs(x1 - x0);
        var dy = Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx - dy;
        while (true)
        {
            foreach (var cell in CircleCells(new GridPos(x0, y0), brushRadius))
            {
                cells.Add(cell);
            }

            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            var e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }

        return cells.ToList();
    }

    private void HandleEditorObjectPress(Vec2 world)
    {
        if (_editorSession is null || _mapEditorView is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        var tool = _mapEditorView.ObjectTool;
        if (tool == EditorObjectTool.Eraser)
        {
            var hit = HitTestEditor(world);
            if (hit.Kind == EditorSelectionKind.None)
            {
                ShowEditorStatus("Nothing to erase at that point.");
                return;
            }

            _editorSelection = hit;
            DeleteSelectedEditorObject();
            return;
        }

        if (tool == EditorObjectTool.Select)
        {
            var hit = HitTestEditor(world);
            if (hit.Kind == EditorSelectionKind.Area)
            {
                var area = doc.Areas.FirstOrDefault(candidate => candidate.Id == hit.Key);
                if (area is not null && TryHitAreaHandle(world, area, out var handle))
                {
                    BeginEditorDrag(hit, world, area, handle);
                    return;
                }
            }

            SetEditorSelection(hit);
            if (hit.Kind is EditorSelectionKind.Start or EditorSelectionKind.Node or
                EditorSelectionKind.Watchtower or EditorSelectionKind.Destructible or
                EditorSelectionKind.PreplacedUnit or EditorSelectionKind.PreplacedBuilding or
                EditorSelectionKind.Area)
            {
                var area = hit.Kind == EditorSelectionKind.Area
                    ? doc.Areas.FirstOrDefault(candidate => candidate.Id == hit.Key)
                    : null;
                BeginEditorDrag(hit, world, area, EditorAreaHandle.Move);
            }

            return;
        }

        switch (tool)
        {
            case EditorObjectTool.StartSlot:
                _editorSession.UpsertStart(_mapEditorView.ObjectSlot, ClampToDocument(world));
                HandleEditorDocumentMutation(MapEditorChangeKind.Objects | MapEditorChangeKind.Entities);
                ShowEditorStatus($"Start slot {_mapEditorView.ObjectSlot} placed.");
                break;
            case EditorObjectTool.LoamNode:
                _editorSession.UpsertResourceNode(null, ResourceKind.Loam, ClampToDocument(world), _mapEditorView.NodeAmount);
                HandleEditorDocumentMutation(MapEditorChangeKind.Objects);
                break;
            case EditorObjectTool.LumenNode:
                _editorSession.UpsertResourceNode(null, ResourceKind.Lumen, ClampToDocument(world), _mapEditorView.NodeAmount);
                HandleEditorDocumentMutation(MapEditorChangeKind.Objects);
                break;
            case EditorObjectTool.StampMainBase:
                _editorSession.StampBase(ClampToDocument(world), true, 0f, 8, 2, addStartSlot: false, applySymmetry: true);
                HandleEditorDocumentMutation(MapEditorChangeKind.Terrain | MapEditorChangeKind.Objects);
                ShowEditorStatus("Main base stamped.");
                break;
            case EditorObjectTool.StampExpansion:
                _editorSession.StampBase(ClampToDocument(world), false, 0f, 8, 2, addStartSlot: false, applySymmetry: true);
                HandleEditorDocumentMutation(MapEditorChangeKind.Terrain | MapEditorChangeKind.Objects);
                ShowEditorStatus("Expansion stamped.");
                break;
            case EditorObjectTool.Watchtower:
            {
                var id = NextUniqueId("watchtower", doc.Watchtowers.Select(tower => tower.Id));
                _editorSession.UpsertWatchtower(id, ClampToDocument(world), _mapEditorView.TowerVision, 3f);
                HandleEditorDocumentMutation(MapEditorChangeKind.Objects);
                break;
            }
            case EditorObjectTool.Destructible:
            {
                var id = NextUniqueId("rock", doc.Destructibles.Select(rock => rock.Id));
                _editorSession.UpsertDestructible(id, ClampToDocument(world), 0.55f, _mapEditorView.RockHp);
                HandleEditorDocumentMutation(MapEditorChangeKind.Objects);
                break;
            }
        }
    }

    private void PlaceEditorEntity(Vec2 world)
    {
        if (_editorSession is null || _mapEditorView is null)
        {
            return;
        }

        var type = _mapEditorView.SelectedEntityType;
        if (string.IsNullOrWhiteSpace(type))
        {
            ShowEditorStatus("Select an entity in the Units & Buildings tab first.");
            return;
        }

        var doc = _editorSession.Document;
        var tag = string.IsNullOrWhiteSpace(_mapEditorView.EntityTag) ? null : _mapEditorView.EntityTag.Trim();
        if (_mapEditorView.EntityKind == EditorEntityKind.Unit)
        {
            var id = NextUniqueId("unit", doc.PreplacedUnits.Select(unit => unit.Id));
            _editorSession.UpsertPreplacedUnit(
                id,
                _mapEditorView.EntityOwnerSlot,
                type!,
                ClampToDocument(world),
                tag,
                _mapEditorView.EntityInitialOrder);
        }
        else
        {
            var id = NextUniqueId("building", doc.PreplacedBuildings.Select(building => building.Id));
            _editorSession.UpsertPreplacedBuilding(
                id,
                _mapEditorView.EntityOwnerSlot,
                type!,
                ClampToDocument(world),
                true,
                tag);
        }

        HandleEditorDocumentMutation(MapEditorChangeKind.Entities | MapEditorChangeKind.Objects);
        ShowEditorStatus($"Placed {type} for slot {_mapEditorView.EntityOwnerSlot}.");
    }

    private static string NextUniqueId(string prefix, IEnumerable<string> existing)
    {
        var set = existing.ToHashSet(StringComparer.Ordinal);
        for (var i = 1; i < 100000; i++)
        {
            var candidate = $"{prefix}_{i}";
            if (!set.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{prefix}_{Guid.NewGuid():N}";
    }

    private EditorSelection HitTestEditor(Vec2 world)
    {
        if (_editorSession is null)
        {
            return EditorSelection.None;
        }

        var doc = _editorSession.Document;
        foreach (var unit in doc.PreplacedUnits)
        {
            if (Vec2.DistanceSquared(unit.Position, world) <= 1.1f * 1.1f)
            {
                return new EditorSelection(EditorSelectionKind.PreplacedUnit, unit.Id);
            }
        }

        foreach (var building in doc.PreplacedBuildings)
        {
            if (Vec2.DistanceSquared(building.Position, world) <= 1.8f * 1.8f)
            {
                return new EditorSelection(EditorSelectionKind.PreplacedBuilding, building.Id);
            }
        }

        foreach (var start in doc.Starts)
        {
            if (Vec2.DistanceSquared(start.Center, world) <= 1.1f * 1.1f)
            {
                return new EditorSelection(EditorSelectionKind.Start, start.Slot.ToString(), start.Slot);
            }
        }

        foreach (var tower in doc.Watchtowers)
        {
            if (Vec2.DistanceSquared(tower.Position, world) <= 1.3f * 1.3f)
            {
                return new EditorSelection(EditorSelectionKind.Watchtower, tower.Id);
            }
        }

        foreach (var rock in doc.Destructibles)
        {
            var radius = MathF.Max(0.9f, rock.Radius * 1.5f);
            if (Vec2.DistanceSquared(rock.Position, world) <= radius * radius)
            {
                return new EditorSelection(EditorSelectionKind.Destructible, rock.Id);
            }
        }

        for (var i = doc.Nodes.Count - 1; i >= 0; i--)
        {
            if (Vec2.DistanceSquared(doc.Nodes[i].Position, world) <= 0.95f * 0.95f)
            {
                return new EditorSelection(EditorSelectionKind.Node, i.ToString(), i);
            }
        }

        var area = doc.Areas.LastOrDefault(candidate => candidate.Contains(world));
        if (area is not null)
        {
            return new EditorSelection(EditorSelectionKind.Area, area.Id);
        }

        return EditorSelection.None;
    }

    private static bool TryHitAreaHandle(Vec2 world, MapAreaDefinition area, out EditorAreaHandle handle)
    {
        handle = EditorAreaHandle.Move;
        if (area.Shape == MapAreaShape.Rect)
        {
            if (Vec2.DistanceSquared(world, area.Min) <= 0.85f * 0.85f)
            {
                handle = EditorAreaHandle.Min;
                return true;
            }

            if (Vec2.DistanceSquared(world, area.Max) <= 0.85f * 0.85f)
            {
                handle = EditorAreaHandle.Max;
                return true;
            }
        }
        else
        {
            var distance = Vec2.Distance(world, area.Center);
            if (MathF.Abs(distance - area.Radius) <= 0.85f && distance >= area.Radius * 0.35f)
            {
                handle = EditorAreaHandle.CircleEdge;
                return true;
            }
        }

        return area.Contains(world);
    }

    private void BeginEditorDrag(EditorSelection selection, Vec2 startWorld, MapAreaDefinition? area, EditorAreaHandle handle)
    {
        if (_editorSession is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        Vec2 original;
        switch (selection.Kind)
        {
            case EditorSelectionKind.Start:
                original = doc.Starts.FirstOrDefault(start => start.Slot == selection.Index)?.Center ?? startWorld;
                break;
            case EditorSelectionKind.Node:
                original = selection.Index >= 0 && selection.Index < doc.Nodes.Count
                    ? doc.Nodes[selection.Index].Position
                    : startWorld;
                break;
            case EditorSelectionKind.Watchtower:
                original = doc.Watchtowers.FirstOrDefault(tower => tower.Id == selection.Key)?.Position ?? startWorld;
                break;
            case EditorSelectionKind.Destructible:
                original = doc.Destructibles.FirstOrDefault(rock => rock.Id == selection.Key)?.Position ?? startWorld;
                break;
            case EditorSelectionKind.PreplacedUnit:
                original = doc.PreplacedUnits.FirstOrDefault(unit => unit.Id == selection.Key)?.Position ?? startWorld;
                break;
            case EditorSelectionKind.PreplacedBuilding:
                original = doc.PreplacedBuildings.FirstOrDefault(building => building.Id == selection.Key)?.Position ?? startWorld;
                break;
            case EditorSelectionKind.Area:
                original = area?.TargetPoint ?? startWorld;
                break;
            default:
                return;
        }

        _editorSession.BeginStroke();
        _editorDrag = new EditorDragState
        {
            Selection = selection,
            StartWorld = startWorld,
            OriginalPosition = original,
            OriginalArea = area,
            Handle = handle
        };
    }

    private void UpdateEditorDrag(Vec2 world)
    {
        if (_editorSession is null || _editorDrag is null)
        {
            return;
        }

        var drag = _editorDrag;
        var doc = _editorSession.Document;
        var delta = world - drag.StartWorld;
        var moved = ClampToDocument(drag.OriginalPosition + delta);
        switch (drag.Selection.Kind)
        {
            case EditorSelectionKind.Start:
                _editorSession.UpsertStart(drag.Selection.Index, moved);
                break;
            case EditorSelectionKind.Node:
                if (drag.Selection.Index >= 0 && drag.Selection.Index < doc.Nodes.Count)
                {
                    var node = doc.Nodes[drag.Selection.Index];
                    _editorSession.UpsertResourceNode(drag.Selection.Index, node.Kind, moved, node.Amount, applySymmetry: false);
                }
                break;
            case EditorSelectionKind.Watchtower:
            {
                var tower = doc.Watchtowers.FirstOrDefault(candidate => candidate.Id == drag.Selection.Key);
                if (tower is not null)
                {
                    _editorSession.UpsertWatchtower(tower.Id, moved, tower.Vision, tower.CaptureRadius);
                }
                break;
            }
            case EditorSelectionKind.Destructible:
            {
                var rock = doc.Destructibles.FirstOrDefault(candidate => candidate.Id == drag.Selection.Key);
                if (rock is not null)
                {
                    _editorSession.UpsertDestructible(rock.Id, moved, rock.Radius, rock.MaxHp);
                }
                break;
            }
            case EditorSelectionKind.PreplacedUnit:
            {
                var unit = doc.PreplacedUnits.FirstOrDefault(candidate => candidate.Id == drag.Selection.Key);
                if (unit is not null)
                {
                    _editorSession.UpsertPreplacedUnit(unit with { Position = moved });
                }
                break;
            }
            case EditorSelectionKind.PreplacedBuilding:
            {
                var building = doc.PreplacedBuildings.FirstOrDefault(candidate => candidate.Id == drag.Selection.Key);
                if (building is not null)
                {
                    _editorSession.UpsertPreplacedBuilding(building with { Position = moved });
                }
                break;
            }
            case EditorSelectionKind.Area:
            {
                var area = drag.OriginalArea is null
                    ? doc.Areas.FirstOrDefault(candidate => candidate.Id == drag.Selection.Key)
                    : drag.OriginalArea;
                if (area is not null)
                {
                    var updated = ApplyAreaDrag(area, drag, world, delta);
                    _editorSession.UpsertArea(updated);
                }
                break;
            }
        }

        _world?.SyncEditorObjects(doc);
        _worldOverlayCanvas?.QueueRedraw();
        RequestRedraw();
    }

    private static MapAreaDefinition ApplyAreaDrag(MapAreaDefinition original, EditorDragState drag, Vec2 world, Vec2 delta)
    {
        if (original.Shape == MapAreaShape.Rect)
        {
            if (drag.Handle == EditorAreaHandle.Min)
            {
                var min = world;
                var max = original.Max;
                if (min.X > max.X - 0.5f) min = new Vec2(max.X - 0.5f, min.Y);
                if (min.Y > max.Y - 0.5f) min = new Vec2(min.X, max.Y - 0.5f);
                return original with { Min = min, Max = max };
            }

            if (drag.Handle == EditorAreaHandle.Max)
            {
                var min = original.Min;
                var max = world;
                if (max.X < min.X + 0.5f) max = new Vec2(min.X + 0.5f, max.Y);
                if (max.Y < min.Y + 0.5f) max = new Vec2(max.X, min.Y + 0.5f);
                return original with { Min = min, Max = max };
            }

            return original with
            {
                Min = new Vec2(original.Min.X + delta.X, original.Min.Y + delta.Y),
                Max = new Vec2(original.Max.X + delta.X, original.Max.Y + delta.Y)
            };
        }

        if (drag.Handle == EditorAreaHandle.CircleEdge)
        {
            var radius = MathF.Max(0.5f, Vec2.Distance(world, original.Center));
            return original with { Radius = radius };
        }

        return original with
        {
            Center = new Vec2(original.Center.X + delta.X, original.Center.Y + delta.Y)
        };
    }

    private void CreateAreaFromDrag(Vec2 start, Vec2 end)
    {
        if (_editorSession is null || _mapEditorView is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        var id = NextUniqueId("area", doc.Areas.Select(area => area.Id));
        var name = $"Area {doc.Areas.Count + 1}";
        MapAreaDefinition area;
        if (_mapEditorView.AreaDrawShape == MapAreaShape.Rect)
        {
            var min = new Vec2(MathF.Min(start.X, end.X), MathF.Min(start.Y, end.Y));
            var max = new Vec2(MathF.Max(start.X, end.X), MathF.Max(start.Y, end.Y));
            if (max.X - min.X < 1f)
            {
                min = new Vec2(min.X, min.Y);
                max = new Vec2(max.X + 1f, max.Y);
            }

            if (max.Y - min.Y < 1f)
            {
                max = new Vec2(max.X, max.Y + 1f);
            }

            area = new MapAreaDefinition(
                id,
                name,
                MapAreaShape.Rect,
                min,
                max,
                Vec2.Zero,
                0f,
                EditorPaletteColor(doc.Areas.Count));
        }
        else
        {
            var center = new Vec2((start.X + end.X) * 0.5f, (start.Y + end.Y) * 0.5f);
            var radius = MathF.Max(0.75f, Vec2.Distance(start, end) * 0.5f);
            area = new MapAreaDefinition(
                id,
                name,
                MapAreaShape.Circle,
                Vec2.Zero,
                Vec2.Zero,
                center,
                radius,
                EditorPaletteColor(doc.Areas.Count));
        }

        _editorSession.UpsertArea(area);
        _editorSelection = new EditorSelection(EditorSelectionKind.Area, area.Id);
        HandleEditorDocumentMutation(MapEditorChangeKind.Areas | MapEditorChangeKind.Objects);
        ShowEditorStatus($"Created area {area.Name} [{area.Id}].");
    }

    private static string EditorPaletteColor(int index)
    {
        var colors = new[] { "#55d6ff", "#f5c45b", "#ff7568", "#7fe0a5", "#c79bff", "#ff86c8" };
        return colors[Math.Abs(index) % colors.Length];
    }

    private void BeginEditorAreaPick(Action<string> assign)
    {
        _editorAreaPickCallback = assign;
        _mapEditorView?.SetAreaPickPending(true);
    }

    // ---------------------------------------------------------------------
    // Live MCP bridge integration
    // ---------------------------------------------------------------------

    private void StartEditorBridge()
    {
        if (_editorBridge is { IsRunning: true } || _editorSession is null)
        {
            return;
        }

        try
        {
            var port = _editorBridgeRequestedPort >= 0 ? _editorBridgeRequestedPort : EditorBridgeServer.DefaultPort;
            var server = new EditorBridgeServer(_dataRoot, _customMapsDir, port, _editorSession);
            server.ControlHandler = HandleEditorBridgeControl;
            server.Start();
            _editorBridge = server;
            ShowEditorStatus($"MCP live bridge listening on 127.0.0.1:{server.Port}");
        }
        catch (Exception exception)
        {
            _editorBridge?.Dispose();
            _editorBridge = null;
            ShowEditorStatus($"MCP bridge failed: {exception.Message}");
        }
    }

    private void StopEditorBridge()
    {
        if (_editorBridge is null)
        {
            return;
        }

        _editorBridge.Dispose();
        _editorBridge = null;
        ShowEditorStatus("MCP bridge stopped.");
    }

    private void DrainEditorBridgeRequests()
    {
        if (_editorBridge is null)
        {
            return;
        }

        _editorBridge.DrainQueue((toolName, isError) =>
        {
            if (!isError)
            {
                ApplyEditorBridgeToolResult(toolName);
            }
        });
    }

    private void ApplyEditorBridgeToolResult(string toolName)
    {
        if (_editorSession is null)
        {
            return;
        }

        var kind = EditorChangeForMcpTool(toolName);
        if (kind == MapEditorChangeKind.None)
        {
            if (_screen == ScreenMode.MapEditor)
            {
                RefreshEditorUi(rebuildLeft: false, rebuildMinimap: false);
            }

            return;
        }

        if ((kind & MapEditorChangeKind.Open) != 0)
        {
            _editorSelection = EditorSelection.None;
            _editorCameraCenter = new Vec2(_editorSession.Document.Width * 0.5f, _editorSession.Document.Height * 0.5f);
            _editorCellSize = Math.Clamp(
                720f / Math.Max(24, Math.Max(_editorSession.Document.Width, _editorSession.Document.Height)),
                12f,
                40f);
        }

        if (_screen != ScreenMode.MapEditor)
        {
            ActivateEditorScreen(rebuildTerrain: true, refreshUi: true, recenterCamera: false);
        }
        else
        {
            HandleEditorDocumentMutation(kind);
        }

        ShowEditorStatus($"MCP: {toolName} applied.");
    }

    private static MapEditorChangeKind EditorChangeForMcpTool(string toolName) => toolName switch
    {
        "new_map" or "open_map" => MapEditorChangeKind.Open,
        "save_map" => MapEditorChangeKind.None,
        "undo" or "redo" => MapEditorChangeKind.History,
        "paint_terrain" or "paint_elevation" => MapEditorChangeKind.Terrain,
        "set_biome_and_metadata" => MapEditorChangeKind.Metadata | MapEditorChangeKind.Terrain | MapEditorChangeKind.Objects,
        "stamp_base" => MapEditorChangeKind.Terrain | MapEditorChangeKind.Objects,
        "upsert_start" or "remove_start" or "upsert_resource_node" or "remove_resource_node" or
            "upsert_watchtower" or "remove_watchtower" or "upsert_destructible" or "remove_destructible" =>
            MapEditorChangeKind.Objects,
        "place_unit" or "remove_unit" => MapEditorChangeKind.Entities | MapEditorChangeKind.Objects | MapEditorChangeKind.Roster | MapEditorChangeKind.Story,
        "place_building" or "remove_building" => MapEditorChangeKind.Entities | MapEditorChangeKind.Objects,
        "configure_players" => MapEditorChangeKind.Players | MapEditorChangeKind.Objects | MapEditorChangeKind.Roster,
        "upsert_area" or "remove_area" => MapEditorChangeKind.Areas | MapEditorChangeKind.Objects,
        "upsert_trigger" or "remove_trigger" => MapEditorChangeKind.Triggers,
        "set_mission_story" => MapEditorChangeKind.Story,
        "set_player_roster" => MapEditorChangeKind.Roster | MapEditorChangeKind.Players | MapEditorChangeKind.Story,
        "upsert_objective" or "remove_objective" => MapEditorChangeKind.Objectives | MapEditorChangeKind.Story,
        "upsert_camera_shot" or "remove_camera_shot" => MapEditorChangeKind.CameraShots | MapEditorChangeKind.Story,
        "upsert_story_sequence" or "remove_story_sequence" => MapEditorChangeKind.Sequences | MapEditorChangeKind.Story,
        "upsert_story_bark" or "remove_story_bark" => MapEditorChangeKind.Barks | MapEditorChangeKind.Story,
        "upsert_narrative_prop" or "remove_narrative_prop" => MapEditorChangeKind.Props | MapEditorChangeKind.Story,
        "upsert_quiet_zone" or "remove_quiet_zone" => MapEditorChangeKind.QuietZones | MapEditorChangeKind.Story,
        "upsert_campaign_manifest" or "upsert_intermission" or "upsert_doctrine" or "export_campaign_pack" =>
            MapEditorChangeKind.Manifest | MapEditorChangeKind.Story,
        "import_campaign_pack" => MapEditorChangeKind.Open | MapEditorChangeKind.Manifest | MapEditorChangeKind.Story,
        "get_story" or "get_player_roster" or "list_objectives" or "list_camera_shots" or
            "list_story_sequences" or "list_story_barks" or "list_maps" or "get_map_summary" or
            "get_terrain_region" or "list_catalog" or "validate_map" or "simulate_playtest" or
            "bridge_control" or "validate_campaign" or "capture_shot_preview" or "simulate_branch_matrix" or
            "analyze_mission_pacing" or "audit_campaign_continuity" or "generate_storyboard_report" =>
            MapEditorChangeKind.None,
        _ => MapEditorChangeKind.None
    };

    private JsonNode? HandleEditorBridgeControl(string action, JsonElement parameters)
    {
        var result = new JsonObject
        {
            ["ok"] = true,
            ["action"] = action
        };
        double? GetDouble(string name) =>
            parameters.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.Number
                ? element.GetDouble()
                : null;
        string? GetString(string name) =>
            parameters.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : null;
        int? GetInt(string name) =>
            parameters.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.Number &&
            element.TryGetInt32(out var value)
                ? value
                : null;

        switch (action)
        {
            case "focus_camera":
            {
                if (GetDouble("x") is double px)
                {
                    _editorCameraCenter = new Vec2((float)px, _editorCameraCenter.Y);
                }

                if (GetDouble("y") is double py)
                {
                    _editorCameraCenter = new Vec2(_editorCameraCenter.X, (float)py);
                }

                if (GetDouble("zoom") is double zoomValue && zoomValue > 0)
                {
                    _editorCellSize = Math.Clamp((float)zoomValue, 8f, 64f);
                }

                ClampEditorCamera();
                _world?.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
                UpdateEditorMinimapBounds();
                _worldOverlayCanvas?.QueueRedraw();
                result["x"] = _editorCameraCenter.X;
                result["y"] = _editorCameraCenter.Y;
                result["zoom"] = _editorCellSize;
                break;
            }
            case "start_playtest":
                StartEditorPlaytest();
                result["screen"] = _screen.ToString();
                result["playtest"] = _isEditorPlaytest;
                break;
            case "stop_playtest":
                if (_isEditorPlaytest)
                {
                    ReturnToEditorFromPlaytest();
                }

                result["screen"] = _screen.ToString();
                result["playtest"] = _isEditorPlaytest;
                break;
            case "preview_camera_shot":
            case "scrub_sequence_tick":
            case "preview_unit_pov":
            {
                var shotId = GetString("shotId");
                var sampleT = (float)Math.Clamp(GetDouble("sampleT") ?? 0.0, 0.0, 1.0);
                if (action == "preview_unit_pov")
                {
                    var unitId = GetString("unitId") ?? GetInt("unitId")?.ToString(CultureInfo.InvariantCulture);
                    var doc = _editorSession?.Document;
                    var unit = doc?.PreplacedUnits.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, unitId, StringComparison.Ordinal) ||
                        string.Equals(candidate.Tag, unitId, StringComparison.Ordinal) ||
                        string.Equals(candidate.UnitTypeId, unitId, StringComparison.Ordinal)) ??
                               doc?.PreplacedUnits.FirstOrDefault();
                    if (unit is null)
                    {
                        result["ok"] = false;
                        result["error"] = "No pre-placed unit available for preview_unit_pov.";
                        break;
                    }

                    var povShot = doc!.CameraShots.FirstOrDefault(candidate => candidate.Mode == CameraShotMode.UnitPov) ??
                                  new CameraShotDefinition(
                                      "__bridge_unit_pov",
                                      "Unit PoV",
                                      CameraShotMode.UnitPov,
                                      Target: new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: unit.Id),
                                      EyeHeightRatio: 0.82f,
                                      ForwardOffset: 0.06f,
                                      Fov: 70f,
                                      DurationTicks: 160,
                                      Follow: true);
                    if (povShot.Target is null)
                    {
                        povShot = povShot with { Target = new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: unit.Id) };
                    }

                    var outcome = PreviewEditorCameraShotDefinition(povShot, sampleT, persistent: true);
                    result["ok"] = outcome.Ok;
                    result["shotId"] = outcome.ShotId;
                    result["unitId"] = unit.Id;
                    result["sampleT"] = outcome.SampleT;
                    result["mode"] = outcome.Mode;
                    result["terrainClearance"] = outcome.TerrainClearance;
                    result["selfExcluded"] = outcome.SelfExcluded;
                    result["targetVisible"] = outcome.TargetVisible;
                    if (outcome.Error is not null)
                    {
                        result["error"] = outcome.Error;
                    }

                    break;
                }

                if (action == "scrub_sequence_tick")
                {
                    var sequenceId = GetString("sequenceId") ??
                                     (_editorSession?.Document.StorySequences.FirstOrDefault()?.Id);
                    if (string.IsNullOrWhiteSpace(sequenceId))
                    {
                        result["ok"] = false;
                        result["error"] = _match is not null && _isEditorPlaytest
                            ? "Active playtest has no authored sequences."
                            : "No story sequence available.";
                        break;
                    }

                    var tick = Math.Max(0, GetInt("tick") ?? 0);
                    _mapEditorView?.SetStoryPlayheadTick(tick);
                    if (_screen == ScreenMode.MapEditor)
                    {
                        ApplyEditorSequencePreview(sequenceId!, tick, live: false);
                    }

                    result["sequenceId"] = sequenceId;
                    result["tick"] = tick;
                    result["playtest"] = _isEditorPlaytest;
                    break;
                }

                if (string.IsNullOrWhiteSpace(shotId))
                {
                    result["ok"] = false;
                    result["error"] = "preview_camera_shot requires 'shotId'.";
                    break;
                }

                var shotOutcome = PreviewEditorCameraShot(shotId!, sampleT, persistent: sampleT <= 0.0001f);
                result["ok"] = shotOutcome.Ok;
                result["shotId"] = shotOutcome.ShotId;
                result["sampleT"] = shotOutcome.SampleT;
                result["mode"] = shotOutcome.Mode;
                result["terrainClearance"] = shotOutcome.TerrainClearance;
                result["selfExcluded"] = shotOutcome.SelfExcluded;
                result["targetVisible"] = shotOutcome.TargetVisible;
                if (shotOutcome.Error is not null)
                {
                    result["error"] = shotOutcome.Error;
                }

                break;
            }
            case "play_selected_sequence":
            {
                string? sequenceId = GetString("sequenceId");
                if (string.IsNullOrWhiteSpace(sequenceId) && _mapEditorView is not null)
                {
                    sequenceId = _mapEditorView.SelectedStoryItem.Kind is StorySelectionKind.Sequence or StorySelectionKind.SequenceStep
                        ? _mapEditorView.SelectedStoryItem.Key
                        : null;
                }

                sequenceId ??= _editorSession?.Document.StorySequences.FirstOrDefault()?.Id;
                if (string.IsNullOrWhiteSpace(sequenceId))
                {
                    result["ok"] = false;
                    result["error"] = "No story sequence available.";
                    break;
                }

                if (_isEditorPlaytest && _match is not null)
                {
                    PlaytestJumpToSequence(sequenceId);
                }
                else if (_screen == ScreenMode.MapEditor)
                {
                    ApplyEditorSequencePreview(sequenceId!, 0, live: true);
                }

                result["sequenceId"] = sequenceId;
                result["playtest"] = _isEditorPlaytest;
                break;
            }
            case "stop_preview":
                StopEditorCameraPreview();
                result["stopped"] = true;
                break;
            case "preview_atmosphere":
            {
                var biome = GetString("biome") ?? GetString("atmosphere") ?? _editorSession?.Document.Biome ?? "hearthline_meadow";
                var quiet = (float)Math.Clamp(GetDouble("quietIntensity") ?? 0.5, 0.0, 1.0);
                PreviewEditorAtmosphere(biome, quiet);
                result["biome"] = biome;
                result["quietIntensity"] = quiet;
                break;
            }
            case "capture_shot_preview":
            {
                var shotId = GetString("shotId");
                if (string.IsNullOrWhiteSpace(shotId))
                {
                    result["ok"] = false;
                    result["error"] = "capture_shot_preview requires 'shotId'.";
                    break;
                }

                var sampleT = (float)Math.Clamp(GetDouble("sampleT") ?? 0.5, 0.0, 1.0);
                var outputPath = GetString("outputPath");
                var outcome = PreviewEditorCameraShot(shotId!, sampleT, persistent: false, capture: true, outputPath: outputPath);
                result["ok"] = outcome.Ok;
                result["path"] = outcome.Path;
                result["pngPath"] = outcome.Path;
                result["outputPath"] = outcome.Path;
                result["shotId"] = outcome.ShotId;
                result["sampleT"] = outcome.SampleT;
                result["mode"] = outcome.Mode;
                result["terrainClearance"] = outcome.TerrainClearance;
                result["selfExcluded"] = outcome.SelfExcluded;
                result["targetVisible"] = outcome.TargetVisible;
                result["diagnostics"] = new JsonObject
                {
                    ["shotId"] = outcome.ShotId,
                    ["sampleT"] = outcome.SampleT,
                    ["mode"] = outcome.Mode,
                    ["terrainClearance"] = outcome.TerrainClearance,
                    ["selfExcluded"] = outcome.SelfExcluded,
                    ["targetVisible"] = outcome.TargetVisible
                };
                result["clipping"] = new JsonObject
                {
                    ["terrainClearance"] = outcome.TerrainClearance,
                    ["clipped"] = outcome.TerrainClearance < 0f
                };
                result["visibility"] = new JsonObject
                {
                    ["targetVisible"] = outcome.TargetVisible,
                    ["selfExcluded"] = outcome.SelfExcluded
                };
                if (outcome.Error is not null)
                {
                    result["error"] = outcome.Error;
                }

                break;
            }
        }

        return result;
    }

    // ---------------------------------------------------------------------
    // Editor Playtest workflow
    // ---------------------------------------------------------------------

    // ---------------------------------------------------------------------
    // Editor Playtest workflow
    // ---------------------------------------------------------------------

    private string ResolveEditorSlotRace(MapDocument document, int slot, ScenarioPlayerSlotDefinition? definition)
    {
        if (!string.IsNullOrWhiteSpace(definition?.DefaultRace))
        {
            return definition!.DefaultRace!;
        }

        if (_library is not null)
        {
            foreach (var unit in document.PreplacedUnits)
            {
                if (unit.OwnerSlot == slot && _library.Catalog.Units.TryGetValue(unit.UnitTypeId, out var unitDefinition))
                {
                    return unitDefinition.RaceId;
                }
            }

            foreach (var building in document.PreplacedBuildings)
            {
                if (building.OwnerSlot == slot && _library.Catalog.Buildings.TryGetValue(building.BuildingTypeId, out var buildingDefinition))
                {
                    return buildingDefinition.RaceId;
                }
            }
        }

        return "earthans";
    }

    private void StartEditorPlaytest() => StartEditorPlaytest((EditorPlaytestOptions?)null);

    private void StartEditorPlaytest(EditorPlaytestOptions? options)
    {
        if (_editorSession is null || _library is null || _table is null || _settings is null)
        {
            return;
        }

        if (_editorDirectorMode)
        {
            SetEditorDirectorMode(false);
        }

        StopEditorCameraPreview();
        _editorValidation = _editorSession.Validate(_library.Catalog, _table);
        if (_editorValidation.ErrorCount > 0)
        {
            _mapEditorView?.SetStatus($"Playtest blocked: {_editorValidation.ErrorCount} validation error(s).");
            RefreshEditorUi();
            return;
        }

        var document = _editorSession.Document;
        MatchScenario scenario;
        try
        {
            scenario = document.ToScenario(relaxEmptyStartNodeChecks: false);
        }
        catch (Exception exception)
        {
            ShowEditorStatus($"Playtest failed: {exception.Message}");
            return;
        }

        var slotDefinitions = document.PlayerSlots
            .GroupBy(slot => slot.Slot)
            .ToDictionary(group => group.Key, group => group.First());
        var slotIds = scenario.Starts.OrderBy(start => start.Slot).Select(start => start.Slot).ToList();
        if (slotIds.Count == 0)
        {
            var discovered = new HashSet<int>();
            foreach (var slot in document.PlayerSlots)
            {
                discovered.Add(slot.Slot);
            }

            foreach (var unit in document.PreplacedUnits)
            {
                discovered.Add(unit.OwnerSlot);
            }

            foreach (var building in document.PreplacedBuildings)
            {
                discovered.Add(building.OwnerSlot);
            }

            if (discovered.Count == 0)
            {
                discovered.Add(0);
            }

            slotIds.AddRange(discovered.OrderBy(slot => slot));
        }

        if (slotIds.Count == 0)
        {
            ShowEditorStatus("Playtest requires at least one player slot.");
            return;
        }

        var humanSlot = slotIds.Contains(0)
            ? 0
            : slotIds.FirstOrDefault(slot =>
                slotDefinitions.TryGetValue(slot, out var definition) &&
                definition.Controller == ScenarioSlotController.Human,
                slotIds[0]);
        _editorPlaytestControllers.Clear();
        var participants = new List<SkirmishParticipant>();
        var storyResources = document.Story?.StartingResources;
        foreach (var slot in slotIds)
        {
            slotDefinitions.TryGetValue(slot, out var definition);
            var race = ResolveEditorSlotRace(document, slot, definition);
            var controller = definition?.Controller ?? ScenarioSlotController.Default;
            _editorPlaytestControllers[slot] = controller;
            var startingLoam = definition?.StartingLoam;
            var startingLumen = definition?.StartingLumen;
            if (storyResources is not null)
            {
                if (startingLoam is null && (definition is null || slot == 0))
                {
                    startingLoam = storyResources.Loam;
                }

                if (startingLumen is null && (definition is null || slot == 0))
                {
                    startingLumen = storyResources.Lumen;
                }
            }

            participants.Add(new SkirmishParticipant(
                slot,
                race,
                slot,
                definition?.TeamId ?? slot,
                IsHuman: slot == humanSlot,
                StartingUnits: null,
                StartingLoam: startingLoam,
                StartingLumen: startingLumen));
        }

        _editorPlaytestDifficulty = options?.Difficulty ?? CampaignDifficulty.Standard;
        _editorPlaytestLedger = options?.LedgerFlags;
        _editorPlaytestDoctrines = options?.Doctrines;
        _editorPlaytestStartSequenceId = options?.StartSequenceId;
        _editorPlaytestStoryMode = document.HasV3Content || document.Story is not null;
        _editorPlaytestStoryCommands.Clear();
        _editorPlaytestRecorder = null;
        _editorPlaytestSpeed = 1f;
        _editorPlaytestDebuggerVisible = false;
        _paused = false;
        _editorPlaytestReturnCellSize = _editorCellSize;
        _editorPlaytestReturnCameraCenter = _editorCameraCenter;
        try
        {
            _isEditorPlaytest = true;
            StartSkirmish(new MatchSetupConfig(scenario, participants), editorPlaytest: true);
            if (_screen != ScreenMode.Battle || _match is null)
            {
                _isEditorPlaytest = false;
                ShowEditorStatus("Playtest could not start.");
                return;
            }

            if (!string.IsNullOrWhiteSpace(_editorPlaytestStartSequenceId))
            {
                LogEditorPlaytestStoryCommand("start_sequence", _editorPlaytestStartSequenceId);
                _match.StoryDirector.StartSequence(_editorPlaytestStartSequenceId!);
                _lastObservation = _match.Observe(_localPlayerId);
                _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
            }

            TryAttachEditorPlaytestRecorder(participants, document, options);
            _statusMessage = _editorPlaytestStoryMode
                ? "Story Playtest — F3 Live Story Debugger, Esc returns to Map Editor with session & undo history intact."
                : "Editor Playtest — Esc returns to the Map Editor with your undo history intact.";
            _statusTimer = 5.0;
            UpdateEditorPlaytestDebuggerOverlay();
        }
        catch (Exception exception)
        {
            _isEditorPlaytest = false;
            _screen = ScreenMode.MapEditor;
            ShowEditorStatus($"Playtest failed: {exception.Message}");
            RefreshEditorUi();
        }
    }

    private void TryAttachEditorPlaytestRecorder(
        IReadOnlyList<SkirmishParticipant> participants,
        MapDocument document,
        EditorPlaytestOptions? options)
    {
        if (_match is null)
        {
            return;
        }

        try
        {
            var setups = participants
                .Select(participant => new PlayerSetup(
                    participant.PlayerId,
                    participant.RaceId,
                    participant.StartSlot,
                    participant.TeamId,
                    participant.StartingUnits,
                    participant.StartingLoam,
                    participant.StartingLumen))
                .ToArray();
            var difficulty = options?.Difficulty ?? CampaignDifficulty.Standard;
            var metadata = new ReplayMetadata
            {
                Title = $"{document.Name} (Story Studio Playtest)",
                Mode = "editor-story",
                ScenarioId = document.Id,
                ScenarioName = document.Name,
                TickRate = _match.Catalog.TickRate,
                Sandbox = participants.Count == 1,
                Difficulty = difficulty.ToString().ToLowerInvariant(),
                CampaignDifficulty = difficulty.ToString().ToLowerInvariant(),
                InitialLedgerFlags = options?.LedgerFlags?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
            };
            var recorder = new ReplayRecorder(
                metadata,
                setups,
                new ReplayRecorderOptions(CheckpointIntervalTicks: 50, ObservationIntervalTicks: 20));
            recorder.AttachTo(_match);
            _editorPlaytestRecorder = recorder;
        }
        catch
        {
            _editorPlaytestRecorder = null;
        }
    }

    private void ReturnToEditorFromPlaytest()
    {
        if (_editorSession is null)
        {
            return;
        }

        _isEditorPlaytest = false;
        _editorPlaytestControllers.Clear();
        _editorPlaytestStoryMode = false;
        _editorPlaytestSpeed = 1f;
        _editorPlaytestDebuggerVisible = false;
        _editorPlaytestDoctrines = null;
        _editorPlaytestLedger = null;
        _editorPlaytestStartSequenceId = null;
        _editorPlaytestRecorder = null;
        _editorPlaytestStoryCommands.Clear();
        _editorPlaytestDebuggerView?.SetDebuggerVisible(false);
        if (_editorPlaytestDebuggerView is not null)
        {
            _editorPlaytestDebuggerView.Visible = false;
        }

        _match = null;
        _content = null;
        _lastObservation = null;
        _activeCampaignMission = null;
        _campaignState = null;
        _activeRecorder = null;
        _replayPlayer = null;
        _replayDocument = null;
        _replayVerification = null;
        _replayEvents = Array.Empty<ReplayEvent>();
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
        _buttons.Clear();
        _minimapPings.Clear();
        _triggerBannerStartTick = -1;
        _lastTriggerMessageCount = 0;
        _lastTriggerPingCount = 0;
        _paused = false;
        _editorPreviewActive = false;
        _editorPreviewStatic = false;
        _editorPreviewShotId = null;
        _editorAtmospherePreview = null;
        _screen = ScreenMode.MapEditor;
        _editorCellSize = _editorPlaytestReturnCellSize;
        _editorCameraCenter = _editorPlaytestReturnCameraCenter;
        ClampEditorCamera();
        _world?.SetAccessibilitySettings(_accessibilitySettings);
        _world?.CameraDirector.Reset(_world);
        _world?.SetWorldVisible(true);
        if (_library is not null)
        {
            _world?.BuildForEditor(_library.Catalog, _editorSession.Document);
            _world?.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        }

        _audio?.PlayMusic("menu");
        UpdateScreenViews();
        RefreshEditorUi();
        ShowEditorStatus("Returned to Map Editor — session, camera and undo history intact.");
        GetWindow().Title = $"Vibecraft - Map Editor - {_editorSession.Document.Name}";
        UpdateEditorMinimapBounds();
        _worldOverlayCanvas?.QueueRedraw();
        RequestRedraw();
    }

    private void ProcessTriggerFeedback()
    {
        if (_match is null)
        {
            return;
        }

        var messages = _match.TriggerMessages;
        for (var i = _lastTriggerMessageCount; i < messages.Count; i++)
        {
            var message = messages[i];
            _triggerBannerSpeaker = message.Speaker;
            _triggerBannerText = message.Text;
            _triggerBannerStartTick = message.Tick;
            _triggerBannerDuration = message.DurationTicks > 0 ? message.DurationTicks : 240;
            _audio?.PlaySfx("dialog");
        }

        _lastTriggerMessageCount = messages.Count;
        var pings = _match.TriggerPings;
        for (var i = _lastTriggerPingCount; i < pings.Count; i++)
        {
            var ping = pings[i];
            var kind = string.Equals(ping.PingKind, "upgrade", StringComparison.OrdinalIgnoreCase)
                ? MinimapPingKind.Upgrade
                : MinimapPingKind.Attack;
            _minimapPings.Add(new MinimapPing(ping.Position, kind, _match.Tick + 140, 140));
            _world?.SpawnPulse(
                ping.Position,
                kind == MinimapPingKind.Upgrade ? new Color("7fe0ff") : new Color("ff6b5e"),
                3.2f,
                1.4f);
            _audio?.PlaySfx("ui_open");
        }

        _lastTriggerPingCount = pings.Count;
    }

    private void DrawTriggerBanner()
    {
        if (_match is null || _triggerBannerStartTick < 0 || string.IsNullOrWhiteSpace(_triggerBannerText))
        {
            return;
        }

        var duration = Math.Max(1, _triggerBannerDuration);
        var age = _match.Tick - _triggerBannerStartTick;
        if (age < 0 || age > duration)
        {
            return;
        }

        var alpha = age > duration - 30 ? Math.Clamp((duration - age) / 30f, 0f, 1f) : 1f;
        var rect = new Rect2(
            MapViewRect.Position.X + MapViewSize.X / 2f - 370f,
            BottomConsoleRect.Position.Y - 118f,
            740f,
            78f);
        DrawRect(rect, new Color(0.03f, 0.04f, 0.06f, 0.88f * alpha));
        DrawRect(rect, new Color(FriendlyAccent, alpha), false, 1.4f);
        DrawString(
            ThemeDB.FallbackFont,
            new Vector2(rect.Position.X + 16f, rect.Position.Y + 22f),
            _triggerBannerSpeaker,
            HorizontalAlignment.Left,
            -1,
            13,
            new Color(FriendlyAccent, alpha));
        DrawWrappedText(
            _triggerBannerText,
            new Vector2(rect.Position.X + 16f, rect.Position.Y + 44f),
            rect.Size.X - 32f,
            14,
            new Color(TextColor, alpha),
            18f,
            2);
    }

    // ---------------------------------------------------------------------
    // Editor world overlays
    // ---------------------------------------------------------------------

    private void DrawEditorOverlays()
    {
        if (_editorSession is null || _world is null || _mapEditorView is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        var font = ThemeDB.FallbackFont;
        if (_mapEditorView.ShowGrid)
        {
            var step = Math.Max(1, (int)MathF.Round(MathF.Sqrt(Math.Max(1, doc.Width * doc.Height) / 2200f)));
            var gridColor = new Color(0.72f, 0.82f, 0.92f, 0.22f);
            for (var y = 0; y <= doc.Height; y += step)
            {
                for (var x = 0; x < doc.Width; x += step)
                {
                    var a = WorldToScreen(new Vec2(x, y), 0.02f);
                    var b = WorldToScreen(new Vec2(Math.Min(doc.Width, x + step), y), 0.02f);
                    DrawLine(a, b, gridColor, 1f);
                }
            }

            for (var x = 0; x <= doc.Width; x += step)
            {
                for (var y = 0; y < doc.Height; y += step)
                {
                    var a = WorldToScreen(new Vec2(x, y), 0.02f);
                    var b = WorldToScreen(new Vec2(x, Math.Min(doc.Height, y + step)), 0.02f);
                    DrawLine(a, b, gridColor, 1f);
                }
            }
        }

        if (_mapEditorView.ShowElevation)
        {
            for (var y = 0; y < doc.Height; y++)
            {
                for (var x = 0; x < doc.Width; x++)
                {
                    var index = y * doc.Width + x;
                    var elevation = doc.Elevation[index];
                    var ramp = doc.Ramps[index];
                    if (elevation == 0 && !ramp)
                    {
                        continue;
                    }

                    var center = WorldToScreen(new Vec2(x + 0.5f, y + 0.5f), 0.04f);
                    var label = ramp ? "R" : elevation.ToString();
                    var color = ramp ? new Color("f5c45b") : new Color(0.88f, 0.92f, 0.98f, 0.92f);
                    var size = font.GetStringSize(label, HorizontalAlignment.Left, -1, 10);
                    DrawRect(new Rect2(center - size * 0.5f - new Vector2(3f, 2f), size + new Vector2(6f, 4f)), new Color(0.03f, 0.05f, 0.07f, 0.62f));
                    DrawString(font, center - new Vector2(size.X * 0.5f, -size.Y * 0.30f), label, HorizontalAlignment.Left, -1, 10, color);
                }
            }
        }

        if (_mapEditorView.ShowAreas || _selectionIsArea())
        {
            foreach (var area in doc.Areas)
            {
                var color = ParseHexColor(area.Color);
                if (area.Shape == MapAreaShape.Rect)
                {
                    var a = WorldToScreen(area.Min, 0.03f);
                    var b = WorldToScreen(new Vec2(area.Max.X, area.Min.Y), 0.03f);
                    var c = WorldToScreen(area.Max, 0.03f);
                    var d = WorldToScreen(new Vec2(area.Min.X, area.Max.Y), 0.03f);
                    DrawColoredPolygon(new[] { a, b, c, d }, new Color(color, 0.16f));
                    DrawPolyline(new[] { a, b, c, d, a }, new Color(color, 0.95f), 2f);
                    DrawAreaLabel(area.Name, (a + c) * 0.5f, color);
                    if (_editorSelection.Kind == EditorSelectionKind.Area && _editorSelection.Key == area.Id)
                    {
                        foreach (var handle in new[] { area.Min, area.Max })
                        {
                            var point = WorldToScreen(handle, 0.04f);
                            DrawRect(new Rect2(point - new Vector2(5f, 5f), new Vector2(10f, 10f)), new Color(color, 0.95f));
                            DrawRect(new Rect2(point - new Vector2(5f, 5f), new Vector2(10f, 10f)), Colors.White, false, 1.2f);
                        }
                    }
                }
                else
                {
                    const int segments = 28;
                    var points = new Vector2[segments];
                    for (var i = 0; i < segments; i++)
                    {
                        var angle = MathF.Tau * i / segments;
                        points[i] = WorldToScreen(
                            area.Center + new Vec2(MathF.Cos(angle) * area.Radius, MathF.Sin(angle) * area.Radius),
                            0.03f);
                    }

                    DrawColoredPolygon(points, new Color(color, 0.16f));
                    var closed = new Vector2[segments + 1];
                    Array.Copy(points, closed, segments);
                    closed[segments] = points[0];
                    DrawPolyline(closed, new Color(color, 0.95f), 2f);
                    var centerScreen = WorldToScreen(area.Center, 0.03f);
                    DrawAreaLabel(area.Name, centerScreen, color);
                    if (_editorSelection.Kind == EditorSelectionKind.Area && _editorSelection.Key == area.Id)
                    {
                        var edge = WorldToScreen(area.Center + new Vec2(area.Radius, 0f), 0.04f);
                        DrawRect(new Rect2(edge - new Vector2(5f, 5f), new Vector2(10f, 10f)), new Color(color, 0.95f));
                        DrawRect(new Rect2(edge - new Vector2(5f, 5f), new Vector2(10f, 10f)), Colors.White, false, 1.2f);
                    }
                }
            }
        }

        if (_mapEditorView.ShowTriggers)
        {
            DrawTriggerFlowOverlay(doc);
        }

        // Start slot banners and base-site pad rings.
        foreach (var start in doc.Starts)
        {
            var color = ColorForPlayer(start.Slot);
            DrawEditorGroundRing(start.Center, 1.05f, color, 2.2f);
            var point = WorldToScreen(start.Center, 1.8f);
            DrawPill($"P{start.Slot}", point, color);
        }

        foreach (var site in doc.BaseSites)
        {
            var isMain = doc.Starts.Any(start => Vec2.Distance(start.Center, site) <= 0.75f);
            var ringColor = isMain ? new Color(0.70f, 0.80f, 0.90f, 0.52f) : new Color(0.55f, 0.76f, 0.72f, 0.48f);
            DrawEditorGroundRing(site, isMain ? 5.4f : 2.7f, ringColor, 1.4f);
        }

        // Brush / symmetry / area-draw ghost cursor.
        if (_editorHoverValid && !_mapEditorView.IsModalOpen)
        {
            var cell = _editorHoverCell;
            var radius = _mapEditorView.ActiveLeftTab == EditorToolTab.Elevation
                ? _mapEditorView.ElevationRadius
                : _mapEditorView.TerrainRadius;
            if (_mapEditorView.ActiveLeftTab is EditorToolTab.Terrain or EditorToolTab.Elevation)
            {
                var centers = _mapEditorView.ActiveLeftTab == EditorToolTab.Terrain &&
                              _mapEditorView.TerrainMode != TerrainBrushMode.Brush
                    ? ExpandCellPoints(cell, doc)
                    : ExpandCellPoints(cell, doc);
                for (var i = 0; i < centers.Length; i++)
                {
                    var centerWorld = centers[i];
                    var color = i == 0 ? new Color("ffd166") : new Color("5ad2e6");
                    if (_mapEditorView.ActiveLeftTab == EditorToolTab.Elevation)
                    {
                        DrawEditorGroundRing(centerWorld, radius + 0.5f, color, 2f);
                    }
                    else if (_mapEditorView.TerrainMode == TerrainBrushMode.Rect ||
                             _mapEditorView.TerrainMode == TerrainBrushMode.Line)
                    {
                        if (_editorPainting)
                        {
                            DrawTileRectOverlay(_editorStrokeStart, cell, color);
                        }
                        else
                        {
                            DrawTileRectOverlay(cell, cell, color);
                        }
                    }
                    else
                    {
                        DrawEditorGroundRing(centerWorld, radius + 0.5f, color, 2f);
                    }
                }
            }
            else if (_mapEditorView.ActiveLeftTab == EditorToolTab.Objects)
            {
                switch (_mapEditorView.ObjectTool)
                {
                    case EditorObjectTool.StampMainBase:
                        DrawEditorGroundRing(_editorHoverWorld, 5.4f, new Color("ffd166"), 2.2f);
                        break;
                    case EditorObjectTool.StampExpansion:
                        DrawEditorGroundRing(_editorHoverWorld, 2.7f, new Color("5ad2e6"), 2.2f);
                        break;
                    case EditorObjectTool.LoamNode:
                    case EditorObjectTool.LumenNode:
                    case EditorObjectTool.StartSlot:
                    case EditorObjectTool.Watchtower:
                    case EditorObjectTool.Destructible:
                        DrawEditorGroundRing(_editorHoverWorld, 0.75f, new Color("ffd166"), 2f);
                        break;
                }
            }
            else if (_mapEditorView.ActiveLeftTab == EditorToolTab.Entities && _mapEditorView.SelectedEntityType is not null)
            {
                DrawEditorGroundRing(_editorHoverWorld, _mapEditorView.EntityKind == EditorEntityKind.Building ? 1.6f : 0.6f, new Color("7fe0a5"), 2f);
            }
            else if (_mapEditorView.ActiveLeftTab == EditorToolTab.Areas)
            {
                var start = _editorAreaDrawing ? _editorAreaStartWorld : _editorHoverWorld;
                var end = _editorHoverWorld;
                if (_mapEditorView.AreaDrawShape == MapAreaShape.Rect)
                {
                    var a = WorldToScreen(new Vec2(MathF.Min(start.X, end.X), MathF.Min(start.Y, end.Y)), 0.03f);
                    var b = WorldToScreen(new Vec2(MathF.Max(start.X, end.X), MathF.Min(start.Y, end.Y)), 0.03f);
                    var c = WorldToScreen(new Vec2(MathF.Max(start.X, end.X), MathF.Max(start.Y, end.Y)), 0.03f);
                    var d = WorldToScreen(new Vec2(MathF.Min(start.X, end.X), MathF.Max(start.Y, end.Y)), 0.03f);
                    DrawColoredPolygon(new[] { a, b, c, d }, new Color("55d6ff", 0.14f));
                    DrawPolyline(new[] { a, b, c, d, a }, new Color("55d6ff"), 2f);
                }
                else
                {
                    var center = new Vec2((start.X + end.X) * 0.5f, (start.Y + end.Y) * 0.5f);
                    var areaRadius = MathF.Max(0.75f, Vec2.Distance(start, end) * 0.5f);
                    DrawEditorGroundRing(center, areaRadius, new Color("55d6ff"), 2f);
                }
            }
        }

        if (_mapEditorView.ShowTriggers)
        {
            DrawStoryTriggerFlowLinks(doc, font);
        }

        DrawStoryStudioGizmos(doc, font);

        if (_editorValidation is not null)
        {
            foreach (var issue in _editorValidation.Issues)
            {
                if (issue.FocusPoint is not Vec2 focus)
                {
                    continue;
                }

                var screen = WorldToScreen(focus, 0.5f);
                var color = issue.Severity == MapValidationSeverity.Error ? new Color("ff7568") : new Color("f5c45b");
                DrawCircle(screen, 9f, new Color(0.03f, 0.04f, 0.06f, 0.88f));
                DrawArc(screen, 9f, 0f, MathF.Tau, 20, color, 2f);
                DrawString(font, screen + new Vector2(-3f, 4f), "!", HorizontalAlignment.Left, -1, 12, color);
            }
        }
    }

    private bool _selectionIsArea()
    {
        return _editorSelection.Kind == EditorSelectionKind.Area;
    }

    private Vec2[] ExpandCellPoints(GridPos cell, MapDocument doc)
    {
        var points = new List<Vec2>();
        foreach (var expanded in MapSymmetry.ExpandCell(cell, doc.Width, doc.Height, _editorSession!.Symmetry))
        {
            points.Add(new Vec2(expanded.X + 0.5f, expanded.Y + 0.5f));
        }

        return points.ToArray();
    }

    private void DrawEditorGroundRing(Vec2 worldPosition, float worldRadius, Color color, float width = 2f)
    {
        if (worldRadius <= 0.01f)
        {
            return;
        }

        const int segments = 32;
        var outline = new Vector2[segments + 1];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            var offset = new Vec2(MathF.Cos(angle) * worldRadius, MathF.Sin(angle) * worldRadius);
            outline[i] = WorldToScreen(worldPosition + offset, 0.02f);
        }

        outline[segments] = outline[0];
        DrawPolyline(outline, color, width);
    }

    private void DrawTileRectOverlay(GridPos from, GridPos to, Color color)
    {
        if (_editorSession is null)
        {
            return;
        }

        var doc = _editorSession.Document;
        var minX = Math.Clamp(Math.Min(from.X, to.X), 0, doc.Width);
        var maxX = Math.Clamp(Math.Max(from.X, to.X) + 1, 0, doc.Width);
        var minY = Math.Clamp(Math.Min(from.Y, to.Y), 0, doc.Height);
        var maxY = Math.Clamp(Math.Max(from.Y, to.Y) + 1, 0, doc.Height);
        var a = WorldToScreen(new Vec2(minX, minY), 0.04f);
        var b = WorldToScreen(new Vec2(maxX, minY), 0.04f);
        var c = WorldToScreen(new Vec2(maxX, maxY), 0.04f);
        var d = WorldToScreen(new Vec2(minX, maxY), 0.04f);
        DrawColoredPolygon(new[] { a, b, c, d }, new Color(color, 0.15f));
        DrawPolyline(new[] { a, b, c, d, a }, color, 2f);
    }

    private void DrawTriggerFlowOverlay(MapDocument doc)
    {
        if (_editorSession is null)
        {
            return;
        }

        IReadOnlyList<MapTriggerDefinition> triggers = _mapEditorView!.SelectedTriggerId is string selected
            ? doc.Triggers.Where(trigger => trigger.Id == selected).ToArray()
            : doc.Triggers.ToArray();
        foreach (var trigger in triggers)
        {
            foreach (var condition in trigger.ConditionList)
            {
                if (condition.AreaId is null)
                {
                    continue;
                }

                var area = doc.Areas.FirstOrDefault(candidate => candidate.Id == condition.AreaId);
                if (area is null)
                {
                    continue;
                }

                DrawEditorGroundRing(area.TargetPoint, 0.85f, new Color("55d6ff"), 2.4f);
                DrawPill("COND", WorldToScreen(area.TargetPoint, 1.1f), new Color("55d6ff"));
            }

            foreach (var task in trigger.TaskList)
            {
                if (!string.IsNullOrWhiteSpace(task.SourceAreaId) &&
                    doc.Areas.FirstOrDefault(area => area.Id == task.SourceAreaId) is { } source)
                {
                    DrawEditorGroundRing(source.TargetPoint, 0.85f, new Color("f5c45b"), 2.4f);
                    DrawPill("SRC", WorldToScreen(source.TargetPoint, 1.1f), new Color("f5c45b"));
                }

                if (string.IsNullOrWhiteSpace(task.TargetAreaId))
                {
                    continue;
                }

                var target = doc.Areas.FirstOrDefault(area => area.Id == task.TargetAreaId);
                if (target is null)
                {
                    continue;
                }

                var color = task.Kind switch
                {
                    TriggerTaskKind.OrderUnitsAttackMove => new Color("ff7568"),
                    TriggerTaskKind.OrderUnitsMove => new Color("55d6ff"),
                    TriggerTaskKind.OrderUnitsPatrol => new Color("7fe0a5"),
                    _ => new Color("f5c45b")
                };
                DrawEditorGroundRing(target.TargetPoint, 0.85f, color, 2.4f);
                var sourceArea = task.SourceAreaId is null
                    ? null
                    : doc.Areas.FirstOrDefault(area => area.Id == task.SourceAreaId);
                if (sourceArea is null)
                {
                    DrawPill("TGT", WorldToScreen(target.TargetPoint, 1.1f), color);
                    continue;
                }

                var from = WorldToScreen(sourceArea.TargetPoint, 0.5f);
                var to = WorldToScreen(target.TargetPoint, 0.5f);
                DrawEditorArrow(from, to, color);
            }
        }
    }

    private void DrawEditorArrow(Vector2 from, Vector2 to, Color color)
    {
        var direction = to - from;
        if (direction.LengthSquared() < 16f)
        {
            return;
        }

        direction = direction.Normalized();
        DrawLine(from, to - direction * 12f, color, 3f);
        var perpendicular = new Vector2(-direction.Y, direction.X);
        var arrow = new[]
        {
            to,
            to - direction * 16f + perpendicular * 7f,
            to - direction * 16f - perpendicular * 7f
        };
        DrawColoredPolygon(arrow, color);
    }

    private void DrawAreaLabel(string text, Vector2 center, Color color)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var font = ThemeDB.FallbackFont;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 11);
        var rect = new Rect2(center - new Vector2(size.X * 0.5f + 6f, 10f), new Vector2(size.X + 12f, 20f));
        DrawRect(rect, new Color(0.03f, 0.05f, 0.07f, 0.78f));
        DrawRect(rect, new Color(color, 0.95f), false, 1.2f);
        DrawString(font, new Vector2(rect.Position.X + 6f, rect.Position.Y + 14f), text, HorizontalAlignment.Left, -1, 11, color.Lightened(0.18f));
    }

    private void DrawPill(string text, Vector2 center, Color color)
    {
        var font = ThemeDB.FallbackFont;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 10);
        var rect = new Rect2(center - new Vector2(size.X * 0.5f + 5f, 9f), new Vector2(size.X + 10f, 18f));
        DrawRect(rect, new Color(0.03f, 0.05f, 0.07f, 0.82f));
        DrawRect(rect, new Color(color, 0.95f), false, 1f);
        DrawString(font, new Vector2(rect.Position.X + 5f, rect.Position.Y + 13f), text, HorizontalAlignment.Left, -1, 10, color);
    }

    private static Color ParseHexColor(string value)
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

    // ---------------------------------------------------------------------
    // --verify-editor self-test
    // ---------------------------------------------------------------------

    private void RunEditorSelfTest()
    {
        var checks = new List<string>();
        try
        {
            if (_library is null || _table is null || _settings is null)
            {
                GD.Print("Vibecraft editor selftest: FAILED data unavailable");
                return;
            }

            var catalog = _library.Catalog;
            var table = _table;
            OpenMapEditor(null, blank: true);
            if (_editorSession is null)
            {
                GD.Print("Vibecraft editor selftest: FAILED session unavailable");
                return;
            }

            var skirmishPath = Path.Combine(_dataRoot, "match", "scenarios", "hearthline_crossing.json");
            var skirmishOk = LoadEditorMapPath(skirmishPath, fixCamera: true, activateScreen: true) &&
                             _editorSession.Document.Id == "hearthline_crossing" &&
                             _editorSession.Validate(catalog, table).ErrorCount == 0;
            checks.Add($"skirmish={skirmishOk}");

            var campaignPath = Path.Combine(_dataRoot, "match", "scenarios", "campaign_earthans_01.json");
            var campaignOk = LoadEditorMapPath(campaignPath, fixCamera: true, activateScreen: true) &&
                             _editorSession.Document.Id == "campaign_earthans_01" &&
                             _editorSession.Validate(catalog, table).ErrorCount == 0;
            checks.Add($"campaign={campaignOk}");

            _editorSession.NewMap("editor_selftest", "Editor Self Test", 40, 20, "hearthline_meadow");
            _editorSelection = EditorSelection.None;
            _editorSession.StampBase(new Vec2(6f, 10f), true, 0f, 8, 2, addStartSlot: true, applySymmetry: false);
            _editorSession.StampBase(new Vec2(33f, 10f), true, 180f, 8, 2, addStartSlot: true, applySymmetry: false);
            _editorSession.PaintTerrainRect(new GridPos(18, 8), new GridPos(22, 12), TerrainKind.ShallowWater, applySymmetry: false);
            _editorSession.PaintTerrainLine(new GridPos(18, 10), new GridPos(22, 10), 0, TerrainKind.Bridge, applySymmetry: false);
            _editorSession.PaintElevation(new[] { new GridPos(16, 4) }, ElevationEditOp.SetTier, 1, applySymmetry: false);
            _editorSession.PaintElevation(new[] { new GridPos(16, 16) }, ElevationEditOp.SetTier, 2, applySymmetry: false);
            _editorSession.UpsertArea(new MapAreaDefinition(
                "area_x",
                "Area X — Bridge Approach",
                MapAreaShape.Circle,
                Vec2.Zero,
                Vec2.Zero,
                new Vec2(3f, 10f),
                1.5f,
                "#55d6ff"));
            _editorSession.UpsertArea(new MapAreaDefinition(
                "area_y",
                "Area Y — Ridge Staging",
                MapAreaShape.Circle,
                Vec2.Zero,
                Vec2.Zero,
                new Vec2(16f, 4f),
                2.5f,
                "#f5c45b"));
            _editorSession.UpsertArea(new MapAreaDefinition(
                "area_z",
                "Area Z — Bridge Strike Target",
                MapAreaShape.Circle,
                Vec2.Zero,
                Vec2.Zero,
                new Vec2(16f, 16f),
                2.5f,
                "#ff7568"));
            _editorSession.ConfigurePlayerSlot(new ScenarioPlayerSlotDefinition(
                0, "earthans", 0, ScenarioSlotController.Human, null, null, false));
            _editorSession.ConfigurePlayerSlot(new ScenarioPlayerSlotDefinition(
                1, "earthans", 1, ScenarioSlotController.Scripted, null, null, false));
            _editorSession.UpsertPreplacedUnit("scout", 0, "earthans.artisan", new Vec2(3f, 10f), "scout", "idle");
            _editorSession.UpsertPreplacedUnit("ambush_1", 1, "earthans.banner_guard", new Vec2(16f, 4f), "ridge_ambush", "hold");
            _editorSession.UpsertPreplacedUnit("ambush_2", 1, "earthans.banner_guard", new Vec2(16.5f, 4.5f), "ridge_ambush", "hold");
            _editorSession.UpsertTrigger(new MapTriggerDefinition(
                "trig_selftest_ambush",
                "Selftest Ambush",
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
                        AreaId: "area_x",
                        Operator: ComparisonOperator.GreaterOrEqual,
                        Count: 1)
                },
                Tasks: new[]
                {
                    new TriggerTaskDefinition(
                        TriggerTaskKind.ShowMessage,
                        Owner: "any",
                        Speaker: "Scout Report",
                        Text: "Enemy flankers spotted on the northern ridge!"),
                    new TriggerTaskDefinition(
                        TriggerTaskKind.PingMinimap,
                        Owner: "any",
                        TargetAreaId: "area_y",
                        PingKind: "attack"),
                    new TriggerTaskDefinition(
                        TriggerTaskKind.OrderUnitsAttackMove,
                        Owner: "enemy",
                        SourceAreaId: "area_y",
                        TargetAreaId: "area_z",
                        LockTicks: 300)
                }));

            var terrainOk = _editorSession.Document.Cells[8 * 40 + 18] == TerrainKind.ShallowWater &&
                            _editorSession.Document.Cells[10 * 40 + 20] == TerrainKind.Bridge &&
                            _editorSession.Document.Elevation[4 * 40 + 16] == 1 &&
                            _editorSession.Document.Elevation[16 * 40 + 16] == 2;
            checks.Add($"terrain={terrainOk}");

            var depthBeforeUndo = _editorSession.UndoDepth;
            _editorSession.PaintTerrainCells(new[] { new GridPos(1, 1) }, TerrainKind.Cliff, applySymmetry: false);
            var cliffPainted = _editorSession.Document.Cells[1 * 40 + 1] == TerrainKind.Cliff;
            var undoneOk = _editorSession.Undo() && _editorSession.Document.Cells[1 * 40 + 1] != TerrainKind.Cliff;
            var redoneOk = _editorSession.Redo() && _editorSession.Document.Cells[1 * 40 + 1] == TerrainKind.Cliff;
            _editorSession.Undo();
            var undoOk = cliffPainted && undoneOk && redoneOk && _editorSession.UndoDepth == depthBeforeUndo;
            checks.Add($"undo={undoOk}");

            var validation = _editorSession.Validate(catalog, table);
            var validateOk = validation.ErrorCount == 0;
            checks.Add($"validate={validateOk}:{validation.ErrorCount}E/{validation.WarningCount}W");

            var tempPath = Path.Combine(
                Path.GetTempPath(),
                $"vibecraft-editor-selftest-{Guid.NewGuid():N}.vcmap.json");
            _editorSession.Save(tempPath);
            _editorSession.LoadFromFile(tempPath, _dataRoot);
            var reloadedDoc = _editorSession.Document;
            var reloadOk = reloadedDoc.Id == "editor_selftest" &&
                           reloadedDoc.Areas.Count == 3 &&
                           reloadedDoc.Triggers.Count == 1 &&
                           reloadedDoc.PreplacedUnits.Count == 3 &&
                           _editorSession.Validate(catalog, table).ErrorCount == 0;
            checks.Add($"reload={reloadOk}");

            // -----------------------------------------------------------------
            // Phase 3B — Viewport-first Story Studio, Director's Mode & gizmos
            // -----------------------------------------------------------------
            _mapEditorView?.SetStoryStudioMode(true);
            var viewportFraction = _mapEditorView?.StoryViewportFraction ?? 0.0;
            var storyModeOk = _mapEditorView is not null && _mapEditorView.StoryStudioMode && viewportFraction >= 0.6;
            _mapEditorView?.SetDirectorMode(true);
            var directorOn = _editorDirectorMode &&
                             _mapEditorView?.DirectorMode == true &&
                             _world?.IsPerspectiveCameraCurrent == true;
            _mapEditorView?.SetDirectorMode(false);
            var directorOff = !_editorDirectorMode &&
                              _mapEditorView?.DirectorMode != true &&
                              _world?.IsPerspectiveCameraCurrent != true;
            var storyTabBefore = _mapEditorView?.StoryBottomCollapsed ?? true;
            if (_mapEditorView is not null)
            {
                _mapEditorView.HandleStoryStudioKey(new InputEventKey { Keycode = Key.Tab, Pressed = true });
            }

            var storyTabOpened = _mapEditorView is not null && _mapEditorView.StoryBottomCollapsed != storyTabBefore;
            if (_mapEditorView is not null)
            {
                _mapEditorView.HandleStoryStudioKey(new InputEventKey { Keycode = Key.Tab, Pressed = true });
            }

            var storyTabClosed = _mapEditorView is not null && _mapEditorView.StoryBottomCollapsed == storyTabBefore;
            var directorOk = directorOn && directorOff;
            checks.Add($"story_mode={storyModeOk}:viewport={viewportFraction:0.00},director={directorOk}:on={directorOn},off={directorOff},drawer={storyTabOpened && storyTabClosed}");

            var storyAuthorOk = AuthorStoryStudioSelftest(
                _editorSession,
                catalog,
                out var storyRosterOk,
                out var storySplinePovOk,
                out var storyChoreoOk,
                out var storyBarkOk,
                out var storyPropOk,
                out var storyQuietOk);
            checks.Add($"story_author={storyAuthorOk}:objectives={_editorSession.Document.Objectives.Count},roster={storyRosterOk},spline_pov={storySplinePovOk},choreo={storyChoreoOk},bark={storyBarkOk},prop={storyPropOk},quiet={storyQuietOk}");

            var storyDepthBeforeUndo = _editorSession.UndoDepth;
            _editorSession.UpsertStoryBark(new StoryBarkDefinition(
                "bark_undo_test",
                StoryBarkEventKind.IdleNudge,
                "Test",
                "Undo me"));
            var storyEditAdded = _editorSession.Document.StoryBarks.Any(bark => bark.Id == "bark_undo_test");
            var storyEditUndone = _editorSession.Undo() &&
                                  !_editorSession.Document.StoryBarks.Any(bark => bark.Id == "bark_undo_test");
            var storyEditRedone = _editorSession.Redo() &&
                                  _editorSession.Document.StoryBarks.Any(bark => bark.Id == "bark_undo_test");
            var storyEditRestored = _editorSession.Undo() &&
                                    !_editorSession.Document.StoryBarks.Any(bark => bark.Id == "bark_undo_test") &&
                                    _editorSession.UndoDepth == storyDepthBeforeUndo;
            var storyUndoOk = storyEditAdded && storyEditUndone && storyEditRedone && storyEditRestored;
            checks.Add($"story_undo={storyUndoOk}");

            var storyValidation = _editorSession.Validate(catalog, table);
            var storyValidateOk = storyValidation.ErrorCount == 0;
            checks.Add($"story_validate={storyValidateOk}:{storyValidation.ErrorCount}E/{storyValidation.WarningCount}W");

            var storyTempPath = Path.Combine(
                Path.GetTempPath(),
                $"vibecraft-editor-story-selftest-{Guid.NewGuid():N}.vcmap.json");
            _editorSession.Save(storyTempPath);
            _editorSession.LoadFromFile(storyTempPath, _dataRoot);
            var reloadedStoryDoc = _editorSession.Document;
            var storyReloadOk = reloadedStoryDoc.Story is not null &&
                                reloadedStoryDoc.Story.MissionId == "selftest_mission" &&
                                reloadedStoryDoc.Story.HingeEventId == "hinge_selftest" &&
                                reloadedStoryDoc.Story.ParTicks == 1800 &&
                                reloadedStoryDoc.Story.OutcomeList.Any(outcome =>
                                    outcome.Id == "victory" && outcome.GrantLedgerFlags?.ContainsKey("selftest_flag") == true) &&
                                reloadedStoryDoc.Story.CastList.Count == 2 &&
                                reloadedStoryDoc.Objectives.Count == 13 &&
                                reloadedStoryDoc.Objectives.Select(objective => objective.Kind).Distinct().Count() == 13 &&
                                reloadedStoryDoc.CameraShots.Any(shot =>
                                    shot.Id == "shot_spline" && shot.Mode == CameraShotMode.Spline && shot.Keyframes?.Count == 2) &&
                                reloadedStoryDoc.CameraShots.Any(shot =>
                                    shot.Id == "shot_pov" && shot.Mode == CameraShotMode.UnitPov && shot.Target?.UnitId == "scout") &&
                                reloadedStoryDoc.StorySequences.Any(sequence =>
                                    sequence.Id == "seq_intro" &&
                                    sequence.StepList.Any(step => step.Kind == StorySequenceStepKind.Choice && step.Options?.Count == 2) &&
                                    sequence.StepList.Any(step => step.Kind == StorySequenceStepKind.UnitMovePath && step.Path?.Count == 2) &&
                                    sequence.StepList.Any(step => step.Kind == StorySequenceStepKind.SetVariable && step.VariableName == "selftest_counter")) &&
                                reloadedStoryDoc.StoryBarks.Count == 1 &&
                                reloadedStoryDoc.Props.Count == 1 &&
                                reloadedStoryDoc.QuietZones.Count == 1 &&
                                _editorSession.GetPlayerRoster(0) is { Units.Count: > 0 } &&
                                _editorSession.Validate(catalog, table).ErrorCount == 0;
            checks.Add($"story_reload={storyReloadOk}:story={reloadedStoryDoc.Story is not null},objectives={reloadedStoryDoc.Objectives.Count},shots={reloadedStoryDoc.CameraShots.Count},sequences={reloadedStoryDoc.StorySequences.Count},barks={reloadedStoryDoc.StoryBarks.Count},props={reloadedStoryDoc.Props.Count},quiet={reloadedStoryDoc.QuietZones.Count},roster={_editorSession.GetPlayerRoster(0) is not null}");

            var storyUiOk = false;
            try
            {
                if (_mapEditorView is not null)
                {
                    foreach (var page in Enum.GetValues<EditorStoryPage>())
                    {
                        _mapEditorView.SetStoryStudioPage(page);
                    }

                    _mapEditorView.SelectStoryItem(StorySelectionKind.Objective, "obj_hq");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.Sequence, "seq_intro");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.SequenceStep, "seq_intro", 0);
                    _mapEditorView.SelectStoryItem(StorySelectionKind.CameraShot, "shot_spline");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.CameraKeyframe, "shot_spline", 0);
                    _mapEditorView.SelectStoryItem(StorySelectionKind.Prop, "prop_selftest");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.QuietZone, "quiet_selftest");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.Bark, "bark_selftest");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.PreplacedUnit, "scout");
                    _mapEditorView.SelectStoryItem(StorySelectionKind.None);
                    _mapEditorView.SetStoryStudioPage(EditorStoryPage.Mission);
                    _mapEditorView.SetStoryBottomTab(StoryBottomTab.NodeGraph);
                    _mapEditorView.SetStoryBottomTab(StoryBottomTab.Timeline);
                }

                storyUiOk = _mapEditorView is not null && _mapEditorView.StoryStudioMode;
            }
            catch
            {
                storyUiOk = false;
            }

            checks.Add($"story_ui={storyUiOk}");

            var triggerUiOk = false;
            try
            {
                _mapEditorView?.SetStoryStudioMode(false);
                _mapEditorView?.SetActiveToolTab(EditorToolTab.Triggers);
                triggerUiOk = _mapEditorView is not null &&
                              _mapEditorView.ActiveLeftTab == EditorToolTab.Triggers &&
                              !_mapEditorView.StoryStudioMode;
            }
            catch
            {
                triggerUiOk = false;
            }

            checks.Add($"trigger_ui={triggerUiOk}");

            _editorSession.PaintTerrainCells(new[] { new GridPos(1, 1) }, TerrainKind.Cliff, applySymmetry: false);
            var undoDepthBeforePlaytest = _editorSession.UndoDepth;
            var returnCellSize = _editorCellSize;
            var returnCameraCenter = _editorCameraCenter;
            ActivateEditorScreen(rebuildTerrain: true, refreshUi: true, recenterCamera: true);
            returnCellSize = _editorCellSize;
            returnCameraCenter = _editorCameraCenter;

            StartEditorPlaytest(new EditorPlaytestOptions(
                CampaignDifficulty.Veteran,
                "seq_intro",
                new Dictionary<string, int> { ["selftest_flag"] = 1 }));
            var playtestStarted = _screen == ScreenMode.Battle && _match is not null;
            var storyDirectorPresent = _match?.StoryDirector is not null;
            var objectiveTrackerPresent = _match?.ObjectiveTracker is not null;
            var dynamicWorldPresent = _match?.DynamicWorld is not null;
            var storyRosterApplied = _match?.GetRosterRestriction(_localPlayerId) is not null;
            var storySequenceStarted = _match?.StoryDirector.ActiveSequenceIds.Contains("seq_intro") == true;
            var storyLedgerApplied = _match?.LedgerFlags.ContainsKey("selftest_flag") == true;
            var storyDifficultyOk = _match?.Difficulty == CampaignDifficulty.Veteran;
            var storyPlaytestOk = playtestStarted &&
                                  storyDirectorPresent &&
                                  objectiveTrackerPresent &&
                                  dynamicWorldPresent &&
                                  storyRosterApplied &&
                                  storySequenceStarted &&
                                  storyLedgerApplied &&
                                  storyDifficultyOk;
            if (playtestStarted)
            {
                for (var i = 0; i < 80 && _screen == ScreenMode.Battle; i++)
                {
                    AdvanceOneTick();
                }
            }

            var triggerRuntime = _match?.TriggerRuntime;
            var triggerFired = triggerRuntime is not null &&
                               triggerRuntime.ExecutionLog.Any(record => record.TriggerId == "trig_selftest_ambush");
            var ambushMoved = _match is not null &&
                              _match.Units.Where(unit => unit.Tag == "ridge_ambush").Any(unit =>
                                  unit.Order == UnitOrderKind.AttackMove ||
                                  unit.ScriptedOrderLockUntilTick > _match.Tick);
            var noBotForScripted = !_aiPlayerIds.Contains(1);
            var playtestOk = playtestStarted && triggerFired && ambushMoved && noBotForScripted;
            checks.Add($"playtest={playtestOk}:started={playtestStarted},trigger={triggerFired},order={ambushMoved},scripted={noBotForScripted}");
            checks.Add($"story_playtest={storyPlaytestOk}:director={storyDirectorPresent},objectives={objectiveTrackerPresent},world={dynamicWorldPresent},roster={storyRosterApplied},sequence={storySequenceStarted},ledger={storyLedgerApplied},difficulty={storyDifficultyOk}");

            var sessionReference = _editorSession;
            ReturnToEditorFromPlaytest();
            var storyReturnOk = _screen == ScreenMode.MapEditor &&
                                !_editorPreviewActive &&
                                !_editorDirectorMode &&
                                _world?.IsPerspectiveCameraActive != true &&
                                MathF.Abs(_editorCellSize - returnCellSize) < 0.001f &&
                                Vec2.Distance(_editorCameraCenter, returnCameraCenter) < 0.001f;
            var returnOk = _screen == ScreenMode.MapEditor &&
                           ReferenceEquals(_editorSession, sessionReference) &&
                           _editorSession.UndoDepth == undoDepthBeforePlaytest &&
                           _match is null;
            checks.Add($"return={returnOk}");
            checks.Add($"story_return={storyReturnOk}");

            // Live MCP bridge loopback JSON-RPC test (ephemeral port + token rejection).
            var bridgeBeforeCell = _editorSession.Document.Cells[2 * 40 + 2];
            using var bridge = new EditorBridgeServer(_dataRoot, _customMapsDir, 0, _editorSession);
            bridge.ControlHandler = HandleEditorBridgeControl;
            bridge.Start();
            var discoveryOk = File.Exists(Path.Combine(_customMapsDir, "editor-bridge.json")) &&
                              File.Exists(Path.Combine(Path.GetTempPath(), "vibecraft-editor-bridge.json"));
            string? wrongTokenResponse = null;
            string? validToolResponse = null;
            string? controlResponse = null;
            string? previewResponse = null;
            string? stopPreviewResponse = null;
            string? captureResponse = null;
            var capturePngPath = Path.Combine(Path.GetTempPath(), $"vibecraft-capture-selftest-{Guid.NewGuid():N}.png");
            Exception? clientException = null;
            var port = bridge.Port;
            var token = bridge.Token;
            var clientTask = Task.Run(() =>
            {
                try
                {
                    using var tcp = new TcpClient();
                    tcp.Connect(IPAddress.Loopback, port);
                    using var stream = tcp.GetStream();
                    stream.ReadTimeout = 10000;
                    stream.WriteTimeout = 10000;
                    using var reader = new StreamReader(
                        stream,
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                        detectEncodingFromByteOrderMarks: false,
                        bufferSize: 4096,
                        leaveOpen: true);
                    using var writer = new StreamWriter(
                        stream,
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                        bufferSize: 4096,
                        leaveOpen: true)
                    {
                        AutoFlush = true,
                        NewLine = "\n"
                    };

                    string Send(JsonObject request)
                    {
                        writer.WriteLine(request.ToJsonString());
                        return reader.ReadLine() ?? string.Empty;
                    }

                    var wrongParams = new JsonObject
                    {
                        ["name"] = "paint_terrain",
                        ["token"] = "deadbeef",
                        ["arguments"] = new JsonObject
                        {
                            ["kind"] = "cliff",
                            ["shape"] = "cells",
                            ["cells"] = new JsonArray { new JsonArray(2, 2) },
                            ["symmetry"] = false
                        }
                    };
                    wrongTokenResponse = Send(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 1,
                        ["method"] = "tools/call",
                        ["params"] = wrongParams
                    });

                    var validParams = new JsonObject
                    {
                        ["name"] = "paint_terrain",
                        ["token"] = token,
                        ["arguments"] = new JsonObject
                        {
                            ["kind"] = "cliff",
                            ["shape"] = "cells",
                            ["cells"] = new JsonArray { new JsonArray(2, 2) },
                            ["symmetry"] = false
                        }
                    };
                    validToolResponse = Send(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 2,
                        ["method"] = "tools/call",
                        ["params"] = validParams
                    });

                    controlResponse = Send(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 3,
                        ["method"] = "editor/control",
                        ["params"] = new JsonObject
                        {
                            ["action"] = "focus_camera",
                            ["token"] = token,
                            ["x"] = 10.0,
                            ["y"] = 8.0
                        }
                    });
                    previewResponse = Send(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 4,
                        ["method"] = "editor/control",
                        ["params"] = new JsonObject
                        {
                            ["action"] = "preview_camera_shot",
                            ["token"] = token,
                            ["shotId"] = "shot_spline",
                            ["sampleT"] = 0.0
                        }
                    });
                    stopPreviewResponse = Send(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 5,
                        ["method"] = "editor/control",
                        ["params"] = new JsonObject
                        {
                            ["action"] = "stop_preview",
                            ["token"] = token
                        }
                    });
                    captureResponse = Send(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["id"] = 6,
                        ["method"] = "editor/control",
                        ["params"] = new JsonObject
                        {
                            ["action"] = "capture_shot_preview",
                            ["token"] = token,
                            ["shotId"] = "shot_spline",
                            ["sampleT"] = 0.35,
                            ["outputPath"] = capturePngPath
                        }
                    });
                }
                catch (Exception exception)
                {
                    clientException = exception;
                }
            });

            while (!clientTask.IsCompleted)
            {
                bridge.DrainQueue((toolName, isError) =>
                {
                    if (!isError)
                    {
                        ApplyEditorBridgeToolResult(toolName);
                    }
                });
                Thread.Sleep(10);
            }

            clientTask.GetAwaiter().GetResult();
            if (clientException is not null)
            {
                throw clientException;
            }

            var wrongTokenRejected = wrongTokenResponse is not null &&
                                     wrongTokenResponse.Contains("\"error\"", StringComparison.Ordinal) &&
                                     wrongTokenResponse.Contains("token", StringComparison.OrdinalIgnoreCase);
            var validToolOk = false;
            if (validToolResponse is not null)
            {
                try
                {
                    using var document = JsonDocument.Parse(validToolResponse);
                    var root = document.RootElement;
                    if (root.TryGetProperty("result", out var resultElement) &&
                        resultElement.TryGetProperty("isError", out var isErrorElement) &&
                        !isErrorElement.GetBoolean())
                    {
                        validToolOk = true;
                    }
                }
                catch
                {
                    validToolOk = false;
                }
            }

            var controlOk = controlResponse is not null &&
                            controlResponse.Contains("\"ok\":true", StringComparison.Ordinal);
            var bridgeMutated = _editorSession.Document.Cells[2 * 40 + 2] == TerrainKind.Cliff &&
                                bridgeBeforeCell != TerrainKind.Cliff;
            bridge.Stop();
            var bridgeCleaned = !File.Exists(Path.Combine(_customMapsDir, "editor-bridge.json")) &&
                                !File.Exists(Path.Combine(Path.GetTempPath(), "vibecraft-editor-bridge.json"));
            var bridgeOk = discoveryOk && wrongTokenRejected && validToolOk && controlOk && bridgeMutated;
            checks.Add($"bridge={bridgeOk}:discovery={discoveryOk},token={wrongTokenRejected},tool={validToolOk},control={controlOk},mutated={bridgeMutated},clean={bridgeCleaned}");

            var storyPreviewOk = previewResponse is not null &&
                                 previewResponse.Contains("\"ok\":true", StringComparison.Ordinal) &&
                                 stopPreviewResponse is not null &&
                                 stopPreviewResponse.Contains("\"ok\":true", StringComparison.Ordinal);
            var storyCaptureOk = false;
            var storyCapturePngOk = File.Exists(capturePngPath) && new FileInfo(capturePngPath).Length > 16;
            var storyCaptureDiagOk = false;
            if (captureResponse is not null)
            {
                try
                {
                    using var captureDocument = JsonDocument.Parse(captureResponse);
                    if (captureDocument.RootElement.TryGetProperty("result", out var captureResult) &&
                        captureResult.TryGetProperty("ok", out var captureOkElement) &&
                        captureOkElement.GetBoolean() &&
                        captureResult.TryGetProperty("shotId", out var captureShot) &&
                        captureShot.GetString() == "shot_spline" &&
                        captureResult.TryGetProperty("mode", out var captureMode) &&
                        captureMode.GetString() == "Spline" &&
                        captureResult.TryGetProperty("terrainClearance", out _) &&
                        captureResult.TryGetProperty("selfExcluded", out _) &&
                        captureResult.TryGetProperty("targetVisible", out _) &&
                        captureResult.TryGetProperty("path", out _))
                    {
                        storyCaptureOk = true;
                        storyCaptureDiagOk = true;
                    }
                }
                catch
                {
                    storyCaptureOk = false;
                    storyCaptureDiagOk = false;
                }
            }

            var storyBridgeOk = storyPreviewOk && storyCaptureOk && storyCaptureDiagOk && storyCapturePngOk;
            checks.Add($"story_bridge={storyBridgeOk}:preview={storyPreviewOk},capture={storyCaptureOk},png={storyCapturePngOk},diagnostics={storyCaptureDiagOk}");

            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                if (File.Exists(storyTempPath))
                {
                    File.Delete(storyTempPath);
                }

                if (File.Exists(capturePngPath))
                {
                    File.Delete(capturePngPath);
                }
            }
            catch
            {
                // Best-effort temp file cleanup.
            }

            var storyStudioOk = storyModeOk && directorOk && storyAuthorOk && storyUndoOk &&
                                storyValidateOk && storyReloadOk && storyUiOk && triggerUiOk &&
                                storyPlaytestOk && storyReturnOk && storyBridgeOk;
            checks.Add($"story_studio={storyStudioOk}");

            var allOk = skirmishOk && campaignOk && terrainOk && undoOk && validateOk &&
                        reloadOk && playtestOk && returnOk && bridgeOk && storyStudioOk;
            GD.Print($"Vibecraft editor selftest: {(allOk ? "ok" : "FAILED")} {string.Join(' ', checks)}");
        }
        catch (Exception exception)
        {
            GD.Print($"Vibecraft editor selftest: FAILED {exception.Message} {string.Join(' ', checks)}");
        }
    }

    private static void UnusedEditorHelper()
    {
        // Kept intentionally empty; reserved for future editor automation hooks.
    }
}
