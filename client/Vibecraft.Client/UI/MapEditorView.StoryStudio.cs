using System.Globalization;
using System.Text;
using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client.UI;

public enum EditorStoryPage
{
    Mission,
    Objectives,
    Roster,
    Beats,
    Camera,
    World,
    ChapterFlow
}

public enum StorySelectionKind
{
    None,
    Objective,
    Sequence,
    SequenceStep,
    CameraShot,
    CameraKeyframe,
    Prop,
    QuietZone,
    Bark,
    CastMember,
    PreplacedUnit,
    Doctrine,
    ManifestMission,
    ManifestIntermission,
    ManifestDifficulty,
    ManifestTrial,
    HingeEvent,
    ValidationIssue
}

public sealed record StorySelection(StorySelectionKind Kind, string Key = "", int Index = -1)
{
    public static StorySelection None { get; } = new(StorySelectionKind.None);
}

public enum StoryBottomTab
{
    Timeline,
    NodeGraph
}

public enum StoryWorldTool
{
    None,
    PlaceProp,
    PlaceQuietZone
}

public partial class MapEditorView
{
    private static readonly CampaignDifficulty[] DifficultyTiers =
    {
        CampaignDifficulty.Story,
        CampaignDifficulty.Standard,
        CampaignDifficulty.Veteran,
        CampaignDifficulty.Master
    };

    private static readonly string[] DifficultyNames = { "Story", "Standard", "Veteran", "Master" };
    private static readonly string[] DifficultyTokens = { "story", "standard", "veteran", "master" };

    private static readonly string[] ObjectiveKindNames =
    {
        "Destroy Enemy HQ",
        "Destroy All Enemy Buildings",
        "Survive Ticks",
        "Kill Enemy Units",
        "Escort",
        "Capture",
        "Boss",
        "Destroy Tagged Buildings",
        "Defend Tagged Buildings",
        "Reach Area",
        "Protect Tagged Units",
        "Produce Entity",
        "Custom Counter"
    };

    private static readonly string[] CameraModeNames =
    {
        "Tactical Focus",
        "Establishing",
        "Orbit",
        "Dolly",
        "Spline",
        "Over-Shoulder",
        "Unit PoV",
        "Fixed"
    };

    private static readonly string[] TargetKindNames = { "Unit", "Tag", "Area", "Prop", "Point" };
    private static readonly string[] EaseNames = { "Linear", "Ease In-Out", "Cubic" };
    private static readonly string[] StepKindNames =
    {
        "Dialogue", "End Camera Shot", "Camera Shot", "Choice", "Letterbox", "Fade", "HUD",
        "SFX", "Music Mood", "Atmosphere", "VFX Cue", "Unit Face", "Unit Animate", "Unit Move Path",
        "Set Unit Invulnerable", "Transfer Ownership", "Set AI Paused", "Objective Add",
        "Objective Complete", "Objective Fail", "Set Variable", "Set Campaign Flag", "Unlock Roster",
        "Modify Terrain", "Set Quiet Zone", "Wait"
    };

    private static readonly StorySequenceStepKind[] StepKinds =
    {
        StorySequenceStepKind.Dialogue,
        StorySequenceStepKind.EndCameraShot,
        StorySequenceStepKind.CameraShot,
        StorySequenceStepKind.Choice,
        StorySequenceStepKind.Letterbox,
        StorySequenceStepKind.Fade,
        StorySequenceStepKind.Hud,
        StorySequenceStepKind.Sfx,
        StorySequenceStepKind.MusicMood,
        StorySequenceStepKind.Atmosphere,
        StorySequenceStepKind.VfxCue,
        StorySequenceStepKind.UnitFace,
        StorySequenceStepKind.UnitAnimate,
        StorySequenceStepKind.UnitMovePath,
        StorySequenceStepKind.SetUnitInvulnerable,
        StorySequenceStepKind.TransferOwnership,
        StorySequenceStepKind.SetAiPaused,
        StorySequenceStepKind.ObjectiveAdd,
        StorySequenceStepKind.ObjectiveComplete,
        StorySequenceStepKind.ObjectiveFail,
        StorySequenceStepKind.SetVariable,
        StorySequenceStepKind.SetCampaignFlag,
        StorySequenceStepKind.UnlockRoster,
        StorySequenceStepKind.ModifyTerrain,
        StorySequenceStepKind.SetQuietZone,
        StorySequenceStepKind.Wait
    };

    private static readonly string[] StepConditionKindNames = { "If Variable", "If Campaign Flag", "If Objective State", "If Difficulty" };
    private static readonly string[] ObjectiveStateNames = { "Locked", "Active", "Completed", "Failed" };
    private static readonly string[] BarkEventNames =
    {
        "First Unit Trained", "First Building Built", "Hero Low HP", "Objective Halfway",
        "Boss Spotted", "Quiet Surge", "Ally Under Attack", "Idle Nudge"
    };

    private static readonly StoryBarkEventKind[] BarkEventKinds =
    {
        StoryBarkEventKind.FirstUnitTrained,
        StoryBarkEventKind.FirstBuildingBuilt,
        StoryBarkEventKind.HeroLowHp,
        StoryBarkEventKind.ObjectiveHalfway,
        StoryBarkEventKind.BossSpotted,
        StoryBarkEventKind.QuietSurge,
        StoryBarkEventKind.AllyUnderAttack,
        StoryBarkEventKind.IdleNudge
    };

    private static readonly string[] QuietEffectNames = { "Slow and Mute", "Unhappening DoT", "Vision Blind", "Anchor Drain" };
    private static readonly string[] StoryRoleNames = { "(none)", "Hero", "Guest", "Boss", "Escort", "Quiet Anomaly" };
    private static readonly string[] RevivePolicyNames = { "(none)", "Fail Mission", "Retreat & Recover", "Bleedout Rescue" };
    private static readonly string[] MusicMoodNames = { "Calm", "Tension", "Battle", "Cinematic", "Quiet", "Victory" };
    private static readonly string[] VfxNames = { "Burst", "Beam", "Warp", "Rift Pulse" };
    private static readonly string[] AnimationClipNames = { "Idle", "Move", "Attack", "Cast", "Death" };
    private static readonly string[] TerrainNamesForStep = { "Land", "Shallow", "Deep", "Bridge", "Cliff" };
    private static readonly string[] StrandedPolicyNames = { "Rescue", "Kill" };
    private static readonly string[] PropKindOptions =
    {
        "memory_monolith", "ark_bulkhead", "shrine", "beacon", "wreck", "quiet_scar", "rift", "memory_pillar", "ruined_ark"
    };

    private static readonly string[] CanonicalPortraitIds =
    {
        "archivist_ye",
        "cantor_ilun",
        "chancellor_wen_sora",
        "general_han_rui",
        "mother_thistle",
        "quill",
        "sable_of_nine_flights",
        "the_curator",
        "the_draughtsman",
        "the_first_voice",
        "the_overchorus",
        "the_redactor",
        "the_understory"
    };

    private static readonly string[] RaceFallbackPortraits = { "earthans", "choir", "rorgh", "unwritten", "curator" };

    // Shell references (assigned in BuildShell).
    private Button? _storyButton;
    private HBoxContainer? _topRow;
    private PanelContainer? _leftPanel;
    private PanelContainer? _rightPanel;
    private PanelContainer? _bottomPanel;
    private ScrollContainer? _rightScroll;
    private ScrollContainer? _bottomScroll;
    private VBoxContainer? _bottomContent;
    private HBoxContainer? _bottomHeader;
    private Control? _bottomHost;
    private StoryTimelineControl? _storyTimelineControl;
    private StoryNodeGraphControl? _storyNodeGraphControl;

    // Story Studio workspace state.
    private bool _storyStudioMode;
    private EditorStoryPage _storyPage = EditorStoryPage.Mission;
    private bool _storyLeftCollapsed;
    private bool _storyRightCollapsed = false;
    private bool _storyBottomCollapsed = true;
    private bool _storyBottomExpanded;
    private StoryBottomTab _storyBottomTab = StoryBottomTab.Timeline;
    private StorySelection _storySelection = StorySelection.None;
    private StoryWorldTool _storyWorldTool = StoryWorldTool.None;
    private bool _storyDirectorMode;
    private bool _storyPreviewReduceMotion;
    private bool _storyBeatsBarksTab;
    private int _storyPlayheadTick;
    private int _storyRosterSlot;
    private int _storyRosterRaceFilter;
    private string? _storySelectedSequenceForAddKind;
    private string _storyCampaignValidationText = "Campaign not validated yet.";

    public bool StoryStudioMode => _storyStudioMode;
    public EditorStoryPage ActiveStoryPage => _storyPage;
    public bool StoryLeftCollapsed => _storyLeftCollapsed;
    public bool StoryRightCollapsed => _storyRightCollapsed;
    public bool StoryBottomCollapsed => _storyBottomCollapsed;
    public bool StoryBottomExpanded => _storyBottomExpanded;
    public StoryBottomTab ActiveStoryBottomTab => _storyBottomTab;
    public StorySelection SelectedStoryItem => _storySelection;
    public StoryWorldTool WorldTool => _storyWorldTool;
    public bool DirectorMode => _storyDirectorMode;
    public bool PreviewReduceMotion => _storyPreviewReduceMotion;
    public int StoryPlayheadTick => _storyPlayheadTick;
    public string CampaignValidationText => _storyCampaignValidationText;

    public float ActiveLeftWidth => _storyStudioMode && !_storyLeftCollapsed ? 220f : _storyStudioMode ? 0f : 268f;
    public float ActiveRightWidth => _storyStudioMode ? (_storyRightCollapsed ? 0f : 240f) : 220f;
    public float ActiveBottomHeight => _storyStudioMode && !_storyBottomCollapsed
        ? (_storyBottomExpanded ? 540f : 180f)
        : 0f;

    // Callbacks into Main.MapEditor.cs.
    public Action<bool>? OnStoryStudioModeChanged { get; set; }
    public Action<bool>? OnDirectorModeChanged { get; set; }
    public Action<string, float>? OnPreviewShotRequested { get; set; }
    public Action<string, float>? OnScrubSplineRequested { get; set; }
    public Action<string>? OnPlaySequenceRequested { get; set; }
    public Action<string, int>? OnScrubSequenceRequested { get; set; }
    public Action? OnStopPreviewRequested { get; set; }
    public Action? OnDropKeyframeRequested { get; set; }
    public Action? OnSnapToUnitHeadRequested { get; set; }
    public Action? OnSnapToShoulderRequested { get; set; }
    public Action? OnTestDeathFallbackRequested { get; set; }
    public Action<string, float>? OnPreviewAtmosphereRequested { get; set; }
    public Action<bool>? OnPreviewReduceMotionChanged { get; set; }
    public Action<string>? OnPlayStoryRequested { get; set; }
    public Action<string>? OnPlayFromBeatRequested { get; set; }
    public Action<string>? OnPlayAsDifficultyRequested { get; set; }
    public Action? OnExportBugReplayRequested { get; set; }
    public Action? OnTogglePlaytestDebuggerRequested { get; set; }
    public Action<string>? OnCampaignPackExported { get; set; }

    private void ResetStoryStudioShellReferences()
    {
        _storyButton = null;
        _topRow = null;
        _leftPanel = null;
        _rightPanel = null;
        _bottomPanel = null;
        _leftScroll = null;
        _rightScroll = null;
        _bottomScroll = null;
        _bottomContent = null;
        _bottomHeader = null;
        _bottomHost = null;
        _storyTimelineControl = null;
        _storyNodeGraphControl = null;
    }

    public void SetStoryStudioMode(bool enabled)
    {
        if (_storyStudioMode == enabled)
        {
            return;
        }

        _storyStudioMode = enabled;
        if (!enabled && _storyDirectorMode)
        {
            SetDirectorMode(false);
        }

        ApplyWorkspaceLayout();
        RefreshToolbar();
        RefreshLeftDock();
        RefreshRightDock();
        RefreshStoryBottomDrawer();
        OnStoryStudioModeChanged?.Invoke(enabled);
        OnStateChanged?.Invoke();
    }

    public void SetDirectorMode(bool enabled)
    {
        if (_storyDirectorMode == enabled)
        {
            return;
        }

        _storyDirectorMode = enabled;
        OnDirectorModeChanged?.Invoke(enabled);
        RefreshLeftDock();
        RefreshToolbar();
        OnStateChanged?.Invoke();
    }

    public void SetStoryStudioPage(EditorStoryPage page)
    {
        _storyPage = page;
        RefreshLeftDock();
        OnStateChanged?.Invoke();
    }

    public void SetStoryBottomTab(StoryBottomTab tab)
    {
        _storyBottomTab = tab;
        _storyBottomCollapsed = false;
        ApplyWorkspaceLayout();
        RefreshStoryBottomDrawer();
        OnStateChanged?.Invoke();
    }

    public void SetStoryPlayheadTick(int tick)
    {
        _storyPlayheadTick = Math.Max(0, tick);
        RefreshStoryBottomDrawer();
    }

    public void SetWorldTool(StoryWorldTool tool)
    {
        _storyWorldTool = tool;
        RefreshLeftDock();
        OnStateChanged?.Invoke();
    }

    public void SelectStoryItem(StorySelectionKind kind, string key = "", int index = -1)
    {
        _storySelection = new StorySelection(kind, key, index);
        RefreshLeftDock();
        RefreshRightDock();
        RefreshStoryBottomDrawer();
        OnStateChanged?.Invoke();
    }

    public bool HandleStoryStudioKey(InputEventKey key)
    {
        if (_session is null)
        {
            return false;
        }

        if (key.Keycode == Key.Bracketleft)
        {
            _storyLeftCollapsed = !_storyLeftCollapsed;
            ApplyWorkspaceLayout();
            RefreshLeftDock();
            OnStateChanged?.Invoke();
            return true;
        }

        if (key.Keycode == Key.Bracketright)
        {
            _storyRightCollapsed = !_storyRightCollapsed;
            ApplyWorkspaceLayout();
            RefreshRightDock();
            OnStateChanged?.Invoke();
            return true;
        }

        if (key.Keycode == Key.Tab && _storyStudioMode)
        {
            if (key.ShiftPressed)
            {
                _storyBottomExpanded = !_storyBottomExpanded;
                _storyBottomCollapsed = false;
            }
            else
            {
                _storyBottomCollapsed = !_storyBottomCollapsed;
            }

            ApplyWorkspaceLayout();
            RefreshStoryBottomDrawer();
            OnStateChanged?.Invoke();
            return true;
        }

        if (key.Keycode == Key.F6)
        {
            SetDirectorMode(!_storyDirectorMode);
            OnStatusMessage?.Invoke(_storyDirectorMode
                ? "Director's Mode ON — WASD fly, RMB look, wheel FOV, DROP KEYFRAME (F6 exits)."
                : "Director's Mode OFF.");
            return true;
        }

        return false;
    }

    private void ApplyWorkspaceLayout()
    {
        if (_leftPanel is null || _rightPanel is null || _bottomPanel is null ||
            _leftScroll is null || _rightScroll is null || _rightBox is null || _statusLabel is null)
        {
            return;
        }

        if (_storyStudioMode)
        {
            var leftWidth = _storyLeftCollapsed ? 0f : 220f;
            var rightWidth = _storyRightCollapsed ? 0f : 240f;
            _leftPanel.Visible = !_storyLeftCollapsed;
            _leftPanel.Position = new Vector2(0f, 48f);
            _leftPanel.Size = new Vector2(leftWidth, 672f);
            _leftScroll.Position = Vector2.Zero;
            _leftScroll.Size = new Vector2(leftWidth, 672f);
            if (_leftContent is not null)
            {
                _leftContent.CustomMinimumSize = new Vector2(MathF.Max(0f, leftWidth - 14f), 0f);
            }

            _rightPanel.Visible = !_storyRightCollapsed;
            _rightPanel.Position = new Vector2(1280f - rightWidth, 48f);
            _rightPanel.Size = new Vector2(rightWidth, 672f);
            _rightScroll.Position = Vector2.Zero;
            _rightScroll.Size = new Vector2(rightWidth, 672f);
            _rightBox.CustomMinimumSize = new Vector2(MathF.Max(0f, rightWidth - 14f), 0f);

            var bottomHeight = _storyBottomCollapsed ? 0f : (_storyBottomExpanded ? 540f : 180f);
            _bottomPanel.Visible = !_storyBottomCollapsed;
            _bottomPanel.Position = new Vector2(leftWidth, 720f - bottomHeight);
            _bottomPanel.Size = new Vector2(MathF.Max(200f, 1280f - leftWidth - rightWidth), bottomHeight);
            _statusLabel.Position = new Vector2(leftWidth + 8f, 54f);
            _statusLabel.Size = new Vector2(MathF.Max(120f, 1280f - leftWidth - rightWidth - 16f), 20f);
            if (_minimap is not null)
            {
                _minimap.Visible = false;
            }
        }
        else
        {
            _leftPanel.Visible = true;
            _leftPanel.Position = new Vector2(0f, 48f);
            _leftPanel.Size = new Vector2(268f, 672f);
            _leftScroll.Position = Vector2.Zero;
            _leftScroll.Size = new Vector2(268f, 672f);
            if (_leftContent is not null)
            {
                _leftContent.CustomMinimumSize = new Vector2(254f, 0f);
            }

            _rightPanel.Visible = true;
            _rightPanel.Position = new Vector2(1060f, 48f);
            _rightPanel.Size = new Vector2(220f, 672f);
            _rightScroll.Position = Vector2.Zero;
            _rightScroll.Size = new Vector2(220f, 672f);
            _rightBox.CustomMinimumSize = new Vector2(206f, 0f);
            _bottomPanel.Visible = false;
            _statusLabel.Position = new Vector2(282f, 54f);
            _statusLabel.Size = new Vector2(760f, 20f);
            if (_minimap is not null)
            {
                _minimap.Visible = true;
            }
        }
    }

    // ---------------------------------------------------------------------
    // Left Story Rail — 7 pages
    // ---------------------------------------------------------------------

    private void RefreshStoryLeftDock()
    {
        if (_leftContent is null || _session is null)
        {
            return;
        }

        var root = _leftContent;
        root.AddChild(Section($"STORY STUDIO  ({StoryViewportFraction:P0} viewport)"));
        var pages = ButtonGrid(2);
        foreach (var (page, label) in new[]
                 {
                     (EditorStoryPage.Mission, "1 Mission"),
                     (EditorStoryPage.Objectives, "2 Objectives"),
                     (EditorStoryPage.Roster, "3 Roster"),
                     (EditorStoryPage.Beats, "4 Beats"),
                     (EditorStoryPage.Camera, "5 Camera"),
                     (EditorStoryPage.World, "6 World"),
                     (EditorStoryPage.ChapterFlow, "7 Chapter")
                 })
        {
            var captured = page;
            pages.AddChild(GridButton(label, () =>
            {
                _storyPage = captured;
                RefreshLeftDock();
                OnStateChanged?.Invoke();
            }, _storyPage == captured, 24));
        }

        root.AddChild(pages);

        // Quick playtest strip (PLAY STORY / PLAY FROM BEAT / PLAY AS DIFFICULTY / Ledger / Doctrines).
        var playRow = new HBoxContainer();
        playRow.AddThemeConstantOverride("separation", 3);
        var playStory = GridButton("PLAY STORY", () => OnPlayStoryRequested?.Invoke("standard"), height: 24);
        playRow.AddChild(playStory);
        var diffIndex = 1;
        var diffOption = MakeOption(DifficultyNames, 1, selected => diffIndex = Math.Clamp(selected, 0, 3));
        diffOption.TooltipText = "Play as difficulty";
        playRow.AddChild(diffOption);
        var playDiff = GridButton("PLAY AS", () => OnPlayAsDifficultyRequested?.Invoke(DifficultyTokens[Math.Clamp(diffIndex, 0, 3)]), height: 24);
        playRow.AddChild(playDiff);
        root.AddChild(playRow);

        var beatRow = new HBoxContainer();
        beatRow.AddThemeConstantOverride("separation", 3);
        beatRow.AddChild(GridButton("PLAY FROM BEAT", () =>
        {
            var sequenceId = _storySelection.Kind == StorySelectionKind.SequenceStep || _storySelection.Kind == StorySelectionKind.Sequence
                ? _storySelection.Key
                : _session.Document.StorySequences.FirstOrDefault()?.Id;
            if (string.IsNullOrWhiteSpace(sequenceId))
            {
                OnStatusMessage?.Invoke("No sequence selected for PLAY FROM BEAT.");
                return;
            }

            OnPlayFromBeatRequested?.Invoke(sequenceId!);
        }, height: 24));
        beatRow.AddChild(GridButton("LEDGER FLAGS", ShowLedgerFlagsModal, height: 24));
        root.AddChild(beatRow);

        var hintRow = new HBoxContainer();
        hintRow.AddThemeConstantOverride("separation", 3);
        hintRow.AddChild(GridButton("F3 DEBUG", () => OnTogglePlaytestDebuggerRequested?.Invoke(), height: 22));
        hintRow.AddChild(GridButton("EXPORT BUG", () => OnExportBugReplayRequested?.Invoke(), height: 22));
        root.AddChild(hintRow);
        root.AddChild(Hint("[ / ] toggle rails · Tab timeline/graph · F6 Director's Mode"));

        root.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.75f), 0, 0, 200, 1f));

        switch (_storyPage)
        {
            case EditorStoryPage.Mission:
                BuildStoryMissionPage(root);
                break;
            case EditorStoryPage.Objectives:
                BuildStoryObjectivesPage(root);
                break;
            case EditorStoryPage.Roster:
                BuildStoryRosterPage(root);
                break;
            case EditorStoryPage.Beats:
                BuildStoryBeatsPage(root);
                break;
            case EditorStoryPage.Camera:
                BuildStoryCameraPage(root);
                break;
            case EditorStoryPage.World:
                BuildStoryWorldPage(root);
                break;
            case EditorStoryPage.ChapterFlow:
                BuildStoryChapterFlowPage(root);
                break;
        }
    }

    public double StoryViewportFraction
    {
        get
        {
            if (!_storyStudioMode)
            {
                return 1.0;
            }

            var width = MathF.Max(0f, 1280f - ActiveLeftWidth - ActiveRightWidth);
            var height = MathF.Max(0f, 672f - ActiveBottomHeight);
            // Editor viewport workspace excludes the 48px top toolbar.
            return (width * height) / (1280f * 672f);
        }
    }

    private void ShowLedgerFlagsModal()
    {
        if (!_built || _session is null)
        {
            return;
        }

        _modalKind = "ledger";
        BuildModalShell("SIMULATE LEDGER FLAGS & TEST DOCTRINES", 620, 300);
        var box = (VBoxContainer)_modalPanel!.GetChild(0);
        box.AddChild(Section("LEDGER FLAGS (flag=value, comma separated)"));
        var flagsEdit = MakeLineEdit(FormatLedgerFlags(_playtestLedgerFlagsInput), _ => { }, "e.g. saved_vault=1,spared_choir=1");
        box.AddChild(flagsEdit);
        box.AddChild(Section("TEST DOCTRINES (doctrineId=optionId, ...)"));
        var doctrineEdit = MakeLineEdit(_playtestDoctrineInput, _ => { }, "e.g. earthans_t1=earthans_t1_a");
        box.AddChild(doctrineEdit);
        box.AddChild(Hint("These override simulated Ledger flags and Register Doctrines for the next editor playtest only."));
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        var apply = HearthlineUi.Button(_palette, _fonts, "APPLY FOR PLAYTEST", () =>
        {
            _playtestLedgerFlagsInput = ParseIntMap(flagsEdit.Text);
            _playtestDoctrineInput = doctrineEdit.Text.Trim();
            CloseModal();
            OnStatusMessage?.Invoke(_playtestLedgerFlagsInput.Count == 0 && _playtestDoctrineInput.Length == 0
                ? "Playtest Ledger flags cleared."
                : $"Playtest simulation overrides set ({_playtestLedgerFlagsInput.Count} flags).");
        }, primary: true, fontSize: 12, displayFont: true);
        apply.CustomMinimumSize = new Vector2(180, 32);
        buttons.AddChild(apply);
        var clear = HearthlineUi.Button(_palette, _fonts, "CLEAR", () =>
        {
            _playtestLedgerFlagsInput.Clear();
            _playtestDoctrineInput = string.Empty;
            CloseModal();
            OnStatusMessage?.Invoke("Playtest simulation overrides cleared.");
        }, fontSize: 12);
        clear.CustomMinimumSize = new Vector2(120, 32);
        buttons.AddChild(clear);
        var cancel = HearthlineUi.Button(_palette, _fonts, "CANCEL", CloseModal, fontSize: 12);
        cancel.CustomMinimumSize = new Vector2(120, 32);
        buttons.AddChild(cancel);
        box.AddChild(buttons);
    }

    private Dictionary<string, int> _playtestLedgerFlagsInput = new(StringComparer.Ordinal);
    private string _playtestDoctrineInput = string.Empty;

    public IReadOnlyDictionary<string, int> PlaytestLedgerFlags => _playtestLedgerFlagsInput;

    public string PlaytestDoctrineSelections => _playtestDoctrineInput;

    private static string FormatLedgerFlags(IReadOnlyDictionary<string, int> flags) =>
        string.Join(",", flags.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}"));

    private static Dictionary<string, int> ParseIntMap(string text)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        foreach (var pair in SplitTokens(text))
        {
            var split = pair.IndexOf('=');
            if (split <= 0)
            {
                continue;
            }

            var key = pair[..split].Trim();
            var valueText = pair[(split + 1)..].Trim();
            if (key.Length == 0)
            {
                continue;
            }

            result[key] = int.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : valueText is "true" or "yes" ? 1 : 0;
        }

        return result;
    }

    private static string[] SplitTokens(string text) =>
        text.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // ---------------------------------------------------------------------
    // Story Studio bottom drawer: Timeline + Node Graph
    // ---------------------------------------------------------------------

    private void RefreshStoryBottomDrawer()
    {
        if (_bottomPanel is null || _bottomHeader is null || _bottomHost is null || _session is null)
        {
            return;
        }

        if (!_storyStudioMode)
        {
            _bottomPanel.Visible = false;
            return;
        }

        ApplyWorkspaceLayout();
        HearthlineUi.ClearChildren(_bottomHeader);
        _bottomHeader.AddChild(HearthlineUi.Label(
            _palette,
            _fonts,
            _storyBottomExpanded ? "DRAWER (75% overlay)" : "DRAWER",
            10,
            _palette.Gold,
            mono: true));
        _bottomHeader.AddChild(GridButton("TIMELINE", () =>
        {
            _storyBottomTab = StoryBottomTab.Timeline;
            RefreshStoryBottomDrawer();
        }, _storyBottomTab == StoryBottomTab.Timeline, 22));
        _bottomHeader.AddChild(GridButton("NODE GRAPH", () =>
        {
            _storyBottomTab = StoryBottomTab.NodeGraph;
            RefreshStoryBottomDrawer();
        }, _storyBottomTab == StoryBottomTab.NodeGraph, 22));
        _bottomHeader.AddChild(GridButton(_storyBottomExpanded ? "NORMAL" : "EXPAND", () =>
        {
            _storyBottomExpanded = !_storyBottomExpanded;
            _storyBottomCollapsed = false;
            ApplyWorkspaceLayout();
            RefreshStoryBottomDrawer();
        }, _storyBottomExpanded, 22));
        _bottomHeader.AddChild(GridButton("CLOSE (Tab)", () =>
        {
            _storyBottomCollapsed = true;
            ApplyWorkspaceLayout();
            RefreshStoryBottomDrawer();
        }, height: 22));

        if (_storyTimelineControl is null || !GodotObject.IsInstanceValid(_storyTimelineControl))
        {
            _storyTimelineControl = new StoryTimelineControl
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Stop,
                OnScrubTick = tick =>
                {
                    _storyPlayheadTick = Math.Max(0, tick);
                    var sequenceId = ResolveTimelineSequenceId();
                    if (!string.IsNullOrWhiteSpace(sequenceId))
                    {
                        OnScrubSequenceRequested?.Invoke(sequenceId!, _storyPlayheadTick);
                    }

                    RefreshStoryBottomDrawer();
                }
            };
            _bottomHost.AddChild(_storyTimelineControl);
            _storyTimelineControl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        if (_storyNodeGraphControl is null || !GodotObject.IsInstanceValid(_storyNodeGraphControl))
        {
            _storyNodeGraphControl = new StoryNodeGraphControl
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Stop,
                OnNodeSelected = id => OnStatusMessage?.Invoke($"Graph node: {id}")
            };
            _bottomHost.AddChild(_storyNodeGraphControl);
            _storyNodeGraphControl.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        _storyTimelineControl.Visible = _storyBottomTab == StoryBottomTab.Timeline;
        _storyNodeGraphControl.Visible = _storyBottomTab == StoryBottomTab.NodeGraph;
        _storyTimelineControl.UpdateSnapshot(BuildTimelineSnapshot());
        _storyNodeGraphControl.UpdateSnapshot(BuildNodeGraphSnapshot());
    }

    private string? ResolveTimelineSequenceId()
    {
        if (_session is null)
        {
            return null;
        }

        if ((_storySelection.Kind == StorySelectionKind.Sequence || _storySelection.Kind == StorySelectionKind.SequenceStep) &&
            _session.Document.StorySequences.Any(sequence => sequence.Id == _storySelection.Key))
        {
            return _storySelection.Key;
        }

        return _session.Document.StorySequences.FirstOrDefault()?.Id;
    }

    private StoryTimelineSnapshot BuildTimelineSnapshot()
    {
        var doc = _session!.Document;
        var sequenceId = ResolveTimelineSequenceId();
        var sequence = doc.StorySequences.FirstOrDefault(candidate => candidate.Id == sequenceId) ??
                       doc.StorySequences.FirstOrDefault();
        if (sequence is null)
        {
            return new StoryTimelineSnapshot(
                Math.Max(200, doc.Story?.ParTicks ?? 200),
                _storyPlayheadTick,
                "(no sequence)",
                Array.Empty<StoryTimelineEntry>());
        }

        var entries = new List<StoryTimelineEntry>();
        var maxTick = Math.Max(200, doc.Story?.ParTicks ?? 200);
        var stepIndex = 0;
        foreach (var step in sequence.StepList)
        {
            var track = step.Kind switch
            {
                StorySequenceStepKind.Dialogue => 0,
                StorySequenceStepKind.Choice => 1,
                StorySequenceStepKind.CameraShot or StorySequenceStepKind.EndCameraShot => 2,
                StorySequenceStepKind.UnitFace or StorySequenceStepKind.UnitAnimate or StorySequenceStepKind.UnitMovePath or
                    StorySequenceStepKind.SetUnitInvulnerable or StorySequenceStepKind.TransferOwnership => 3,
                StorySequenceStepKind.Sfx or StorySequenceStepKind.MusicMood or StorySequenceStepKind.Atmosphere or
                    StorySequenceStepKind.VfxCue or StorySequenceStepKind.Fade or StorySequenceStepKind.Letterbox or
                    StorySequenceStepKind.Hud => 4,
                _ => 5
            };
            var color = track switch
            {
                0 => new Color("6fc3ff"),
                1 => new Color("ffd166"),
                2 => new Color("7fe0a5"),
                3 => new Color("ff86c8"),
                4 => new Color("c79bff"),
                _ => new Color("f5a25d")
            };
            var label = step.Kind switch
            {
                StorySequenceStepKind.Dialogue => string.IsNullOrWhiteSpace(step.Speaker) ? "line" : step.Speaker!,
                StorySequenceStepKind.Choice => "choice",
                StorySequenceStepKind.CameraShot => step.ShotId ?? "shot",
                _ => step.Kind.ToString()
            };
            var duration = Math.Max(step.DurationTicks, step.Kind is StorySequenceStepKind.Dialogue ? 60 : 24);
            entries.Add(new StoryTimelineEntry(
                track,
                Math.Max(0, step.AtTick),
                duration,
                label,
                color,
                _storySelection.Kind == StorySelectionKind.SequenceStep &&
                _storySelection.Key == sequence.Id &&
                _storySelection.Index == stepIndex));
            maxTick = Math.Max(maxTick, Math.Max(0, step.AtTick) + duration);
            stepIndex++;
        }

        return new StoryTimelineSnapshot(maxTick, _storyPlayheadTick, $"{sequence.Name} [{sequence.Id}]", entries);
    }

    private StoryGraphSnapshot BuildNodeGraphSnapshot()
    {
        var doc = _session!.Document;
        var nodes = new List<StoryGraphNode>();
        var edges = new List<StoryGraphEdge>();
        var sequenceIds = doc.StorySequences.Select(sequence => sequence.Id).ToHashSet(StringComparer.Ordinal);
        var objectiveIds = doc.Objectives.Select(objective => objective.Id).ToHashSet(StringComparer.Ordinal);
        var sequencesByTrigger = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var trigger in doc.Triggers)
        {
            var triggerId = $"trigger:{trigger.Id}";
            var linked = trigger.TaskList
                .Where(task => task.Kind == TriggerTaskKind.PlayStorySequence && !string.IsNullOrWhiteSpace(task.TargetId))
                .Select(task => task.TargetId!)
                .ToArray();
            sequencesByTrigger[trigger.Id] = linked.ToList();
            var brokenLinks = linked.Any(id => !sequenceIds.Contains(id));
            nodes.Add(new StoryGraphNode(
                triggerId,
                "Triggers",
                trigger.Name,
                $"{trigger.Id} · {trigger.TaskList.Count} tasks",
                new Color("6fc3ff"),
                brokenLinks,
                _selectedTriggerId == trigger.Id));
            foreach (var target in linked)
            {
                edges.Add(new StoryGraphEdge(triggerId, $"sequence:{target}", new Color("6fc3ff"), !sequenceIds.Contains(target)));
            }
        }

        foreach (var sequence in doc.StorySequences)
        {
            var seqId = $"sequence:{sequence.Id}";
            var broken = false;
            foreach (var step in sequence.StepList)
            {
                if (step.Kind == StorySequenceStepKind.CameraShot && !string.IsNullOrWhiteSpace(step.ShotId) &&
                    !doc.CameraShots.Any(shot => shot.Id == step.ShotId))
                {
                    broken = true;
                }

                if (step.Kind is StorySequenceStepKind.ObjectiveAdd or StorySequenceStepKind.ObjectiveComplete or StorySequenceStepKind.ObjectiveFail &&
                    !string.IsNullOrWhiteSpace(step.ObjectiveId) && !objectiveIds.Contains(step.ObjectiveId!))
                {
                    broken = true;
                }

                if (step.Kind == StorySequenceStepKind.Choice && step.Options is not null)
                {
                    foreach (var option in step.Options)
                    {
                        if (!string.IsNullOrWhiteSpace(option.JumpToSequenceId))
                        {
                            edges.Add(new StoryGraphEdge(seqId, $"sequence:{option.JumpToSequenceId}", new Color("ffd166"), !sequenceIds.Contains(option.JumpToSequenceId!)));
                        }
                    }
                }
            }

            nodes.Add(new StoryGraphNode(
                seqId,
                "Sequences",
                sequence.Name,
                $"{sequence.Id} · {sequence.StepList.Count} steps",
                new Color("7fe0a5"),
                broken,
                _storySelection.Kind is StorySelectionKind.Sequence or StorySelectionKind.SequenceStep && _storySelection.Key == sequence.Id));
        }

        // Unreachable sequence heuristic: any sequence not referenced by a trigger/choice/story entry.
        var referencedByTrigger = sequencesByTrigger.Values.SelectMany(list => list).ToHashSet(StringComparer.Ordinal);
        foreach (var sequence in doc.StorySequences)
        {
            var id = $"sequence:{sequence.Id}";
            if (sequencesByTrigger.Count > 0 && !referencedByTrigger.Contains(sequence.Id) &&
                !doc.StorySequences.Any(other => other.StepList.Any(step =>
                    step.Kind == StorySequenceStepKind.Choice &&
                    step.Options is not null &&
                    step.Options.Any(option => string.Equals(option.JumpToSequenceId, sequence.Id, StringComparison.Ordinal)))))
            {
                var index = nodes.FindIndex(node => node.Id == id);
                if (index >= 0)
                {
                    nodes[index] = nodes[index] with { Color = new Color("f5c45b") };
                }
            }
        }

        foreach (var outcome in doc.Story?.OutcomeList ?? Array.Empty<StoryOutcomeDefinition>())
        {
            var outcomeId = $"outcome:{outcome.Id}";
            var broken = outcome.RequirementIds.Any(id => !objectiveIds.Contains(id));
            nodes.Add(new StoryGraphNode(
                outcomeId,
                "Outcomes",
                string.IsNullOrWhiteSpace(outcome.Name) ? outcome.Id : outcome.Name,
                outcome.RequiresObjectiveIds.Count == 0 ? "fallback outcome" : $"{outcome.Id} · {outcome.RequiresObjectiveIds.Count} req",
                new Color("c79bff"),
                broken,
                false));
            foreach (var requirement in outcome.RequirementIds)
            {
                if (objectiveIds.Contains(requirement))
                {
                    edges.Add(new StoryGraphEdge(outcomeId, $"objective:{requirement}", new Color("c79bff")));
                }
            }

            if (!string.IsNullOrWhiteSpace(outcome.NextMissionId))
            {
                nodes.Add(new StoryGraphNode(
                    $"mission:{outcome.NextMissionId}",
                    "Next Missions",
                    outcome.NextMissionId!,
                    "next mission",
                    new Color("f5a25d"),
                    false,
                    false));
                edges.Add(new StoryGraphEdge(outcomeId, $"mission:{outcome.NextMissionId}", new Color("f5a25d")));
            }
        }

        foreach (var objective in doc.Objectives)
        {
            var id = $"objective:{objective.Id}";
            if (nodes.Any(node => node.Id == id))
            {
                continue;
            }

            var isPrimary = objective.Primary;
            nodes.Add(new StoryGraphNode(
                id,
                "Outcomes",
                $"{objective.Id}",
                objective.Kind.ToString(),
                isPrimary ? new Color("f5c45b") : new Color("93a8bb"),
                false,
                _storySelection.Kind == StorySelectionKind.Objective && _storySelection.Key == objective.Id));
        }

        return new StoryGraphSnapshot(nodes, edges);
    }
}
