using Godot;

namespace Vibecraft.Client.UI;

public sealed record BattleHudUnitChip(
    int UnitId,
    Texture2D? Icon,
    float HpRatio,
    string Tooltip,
    bool ActiveSubgroup);

public sealed record PortraitAnimation(
    Texture2D Atlas,
    int Columns,
    int Rows,
    int Frames,
    float Fps);

public sealed record BattleHudSnapshot(
    bool Visible,
    string RaceId,
    string Loam,
    string Lumen,
    string Supply,
    string RaceSignature,
    Color SignatureColor,
    bool ShowSelection,
    string SelectionTitle,
    string SelectionSubtitle,
    string SelectionDetails,
    string QueueText,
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
    PortraitAnimation? PortraitVideo = null,
    IReadOnlyList<string>? AllowedUnits = null,
    IReadOnlyList<string>? AllowedBuildings = null,
    IReadOnlyList<string>? AllowedUpgrades = null,
    IReadOnlyList<string>? AllowedAddons = null);

public partial class BattleHudView : Control
{
    public static readonly Rect2 TopBarRect = new(0, 0, 1280, 72);
    public static readonly Rect2 BottomConsoleRect = new(0, 536, 1280, 184);
    public static readonly Rect2 MinimapPanelRect = new(12, 544, 228, 168);
    public static readonly Rect2 InspectorPanelRect = new(248, 544, 620, 168);
    public static readonly Rect2 CommandPanelRect = new(876, 544, 392, 168);
    public const int CommandGridColumns = 4;
    public const int CommandGridRows = 3;
    public const float CommandCellWidth = 88f;
    public const float CommandCellHeight = 44f;
    public const float CommandCellGapX = 6f;
    public const float CommandCellGapY = 5f;
    public const float CommandGridOriginX = 888f;
    public const float CommandGridOriginY = 564f;

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Control? _resourcePill;
    private Control? _selectionCard;
    private Label? _loamLabel;
    private Label? _lumenLabel;
    private Label? _supplyLabel;
    private Label? _signatureLabel;
    private Label? _selectionTitle;
    private Label? _selectionSubtitle;
    private Label? _selectionDetails;
    private Label? _queueLabel;
    private HBoxContainer? _taskRow;
    private ProgressBar? _taskBar;
    private Label? _taskTextLabel;
    private StyleBoxFlat? _taskFillStyle;
    private Label? _hpTextLabel;
    private TextureRect? _portraitRect;
    private PanelContainer? _portraitFrame;
    private AtlasTexture? _portraitAtlas;
    private PortraitAnimation? _activePortraitVideo;
    private int _portraitVideoFrame = -1;
    private ulong _portraitVideoStartMs;
    private ProgressBar? _hpBar;
    private StyleBoxFlat? _hpFillStyle;
    private Color _lastFrameColor = Colors.Transparent;
    private string _skinRace = "earthans";
    private bool _built;
    private GridContainer? _unitGrid;
    private IReadOnlyList<string>? _allowedUnits;
    private IReadOnlyList<string>? _allowedBuildings;
    private IReadOnlyList<string>? _allowedUpgrades;
    private IReadOnlyList<string>? _allowedAddons;
    public int RosterLockedCommandCount { get; private set; }
    private readonly List<UnitChipCell> _unitChipCells = new();
    private int _lastChipSignatureHash;
    private bool _hasChipSignature;

    public event Action<int>? UnitChipClicked;

    private sealed class UnitChipCell
    {
        public required VBoxContainer Root { get; init; }
        public required Button Button { get; init; }
        public required TextureRect Icon { get; init; }
        public required ColorRect HpBack { get; init; }
        public required ColorRect HpFill { get; init; }
        public int UnitId { get; set; }
    }

    public bool IsBuilt => _built;
    public bool HasPortraitStage => _portraitRect is not null;
    public bool HasAnimatedPortrait => _activePortraitVideo is not null;
    public int CurrentPortraitVideoFrame => _portraitVideoFrame;
    public bool HasResourcePill => _resourcePill is not null;
    public bool HasResourceGlyphs { get; private set; }
    public int VisibleUnitChipCount { get; private set; }
    public string CurrentSignature => _signatureLabel?.Text ?? string.Empty;

    public bool UserRosterAllows(string kind, string id)
    {
        var allowed = kind switch
        {
            "units" => _allowedUnits,
            "buildings" => _allowedBuildings,
            "upgrades" => _allowedUpgrades,
            "addons" => _allowedAddons,
            _ => null
        };
        return allowed is null || allowed.Contains(id, StringComparer.Ordinal);
    }

    public void SetRosterAllowlists(
        IReadOnlyList<string>? units,
        IReadOnlyList<string>? buildings,
        IReadOnlyList<string>? upgrades,
        IReadOnlyList<string>? addons)
    {
        _allowedUnits = units;
        _allowedBuildings = buildings;
        _allowedUpgrades = upgrades;
        _allowedAddons = addons;
    }

    public static Rect2 CommandCellRect(int slot)
    {
        var col = slot % CommandGridColumns;
        var row = slot / CommandGridColumns;
        return new Rect2(
            CommandGridOriginX + col * (CommandCellWidth + CommandCellGapX),
            CommandGridOriginY + row * (CommandCellHeight + CommandCellGapY),
            CommandCellWidth,
            CommandCellHeight);
    }

    public void Configure(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        Build();
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built)
        {
            HearthlineUi.ClearChildren(this);
            Build();
        }
    }

    private Control ResourceGroup(string kind, Label label)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 4);
        row.AddChild(new ResourceGlyph { Kind = kind, CustomMinimumSize = new Vector2(16, 16), Size = new Vector2(16, 16), MouseFilter = MouseFilterEnum.Ignore });
        row.AddChild(label);
        return row;
    }

    private partial class ResourceGlyph : Control
    {
        public string Kind { get; set; } = "loam";

        public override void _Draw()
        {
            var center = new Vector2(8f, 8f);
            if (Kind == "loam")
            {
                DrawCircle(new Vector2(8f, 11.5f), 5.2f, new Color("4a3424"));
                DrawCircle(new Vector2(8f, 10.5f), 3.6f, new Color("6b5034"));
                DrawLine(new Vector2(8f, 10f), new Vector2(8f, 3.5f), new Color("9ad47a"), 1.8f);
                DrawLine(new Vector2(8f, 6f), new Vector2(4.2f, 3.6f), new Color("b7e88a"), 1.6f);
                DrawLine(new Vector2(8f, 5f), new Vector2(11.8f, 2.8f), new Color("b7e88a"), 1.6f);
            }
            else if (Kind == "lumen")
            {
                var points = new[]
                {
                    center + new Vector2(0f, -6.2f),
                    center + new Vector2(4.8f, 0f),
                    center + new Vector2(0f, 6.2f),
                    center + new Vector2(-4.8f, 0f)
                };
                DrawColoredPolygon(points, new Color("ffd166"));
                DrawArc(center, 6.6f, 0f, MathF.Tau, 18, new Color("ffe9a8"), 1.2f);
                DrawCircle(center, 2f, new Color("fff6cf"));
            }
            else
            {
                var crate = new Rect2(2.5f, 3f, 11f, 10f);
                DrawRect(crate, new Color("9fb6cc"));
                DrawRect(crate, new Color("d9e6f2"), false, 1.4f);
                DrawLine(new Vector2(2.5f, 6.5f), new Vector2(13.5f, 6.5f), new Color("53677a"), 1.2f);
                DrawLine(new Vector2(8f, 6.5f), new Vector2(8f, 13f), new Color("53677a"), 1.2f);
            }
        }
    }

    private StyleBoxFlat TransparentMargin(float left, float right, float top, float bottom)
    {
        var style = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = new Color(0, 0, 0, 0) };
        style.SetBorderWidthAll(0);
        style.SetCornerRadiusAll(0);
        style.ContentMarginLeft = left;
        style.ContentMarginRight = right;
        style.ContentMarginTop = top;
        style.ContentMarginBottom = bottom;
        return style;
    }

    private void Build()
    {
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        _lastFrameColor = Colors.Transparent;

        // --- Top-right resource + race signature pill content ---
        var pill = new PanelContainer
        {
            Position = new Vector2(900, 6),
            Size = new Vector2(368, 60),
            MouseFilter = MouseFilterEnum.Ignore
        };
        pill.AddThemeStyleboxOverride("panel", TransparentMargin(12f, 10f, 7f, 6f));
        AddChild(pill);
        _resourcePill = pill;
        var pillBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        pillBox.AddThemeConstantOverride("separation", 1);
        pill.AddChild(pillBox);
        var economyRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        economyRow.AddThemeConstantOverride("separation", 18);
        pillBox.AddChild(economyRow);
        _loamLabel = HearthlineUi.Label(_palette, _fonts, "Loam 0", 13, _palette.Jade, mono: true);
        _lumenLabel = HearthlineUi.Label(_palette, _fonts, "Lumen 0", 13, _palette.Lumen, mono: true);
        _supplyLabel = HearthlineUi.Label(_palette, _fonts, "Supply 0/0", 13, _palette.Text, mono: true);
        economyRow.AddChild(ResourceGroup("loam", _loamLabel));
        economyRow.AddChild(ResourceGroup("lumen", _lumenLabel));
        economyRow.AddChild(ResourceGroup("supply", _supplyLabel));
        HasResourceGlyphs = true;
        _signatureLabel = HearthlineUi.Label(_palette, _fonts, "", 9, _palette.Muted, mono: true);
        _signatureLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _signatureLabel.ClipText = true;
        pillBox.AddChild(_signatureLabel);

        // --- Bottom-center selection portrait stage (content only; chrome is drawn in _Draw) ---
        var selection = new PanelContainer
        {
            Position = new Vector2(254, 548),
            Size = new Vector2(608, 160),
            MouseFilter = MouseFilterEnum.Pass
        };
        selection.AddThemeStyleboxOverride("panel", TransparentMargin(10f, 8f, 8f, 8f));
        AddChild(selection);
        _selectionCard = selection;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        selection.AddChild(row);

        var portraitFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(112, 136),
            MouseFilter = MouseFilterEnum.Ignore
        };
        portraitFrame.AddThemeStyleboxOverride("panel", TransparentMargin(4f, 4f, 4f, 4f));
        row.AddChild(portraitFrame);
        _portraitFrame = portraitFrame;
        _portraitRect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            CustomMinimumSize = new Vector2(104, 108),
            MouseFilter = MouseFilterEnum.Ignore
        };
        portraitFrame.AddChild(_portraitRect);

        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        info.AddThemeConstantOverride("separation", 2);
        row.AddChild(info);
        _selectionTitle = HearthlineUi.Label(_palette, _fonts, "No selection", 17, new Color("F4EBDD"), display: true);
        _selectionTitle.ClipText = true;
        info.AddChild(_selectionTitle);
        _selectionSubtitle = HearthlineUi.Label(_palette, _fonts, "", 11, _palette.Muted, mono: true);
        _selectionSubtitle.ClipText = true;
        info.AddChild(_selectionSubtitle);
        var hpRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        hpRow.AddThemeConstantOverride("separation", 8);
        info.AddChild(hpRow);
        _hpBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Value = 1,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(260, 10),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _hpFillStyle = HearthlineUi.PanelStyle(_palette, _palette.Jade, new Color(0, 0, 0, 0), 0, 3);
        _hpFillStyle.ContentMarginLeft = 0;
        _hpFillStyle.ContentMarginRight = 0;
        _hpFillStyle.ContentMarginTop = 0;
        _hpFillStyle.ContentMarginBottom = 0;
        var hpBg = HearthlineUi.PanelStyle(_palette, new Color("0A1018"), new Color(_palette.PanelBorder, 0.8f), 1, 3);
        hpBg.ContentMarginLeft = 0;
        hpBg.ContentMarginRight = 0;
        hpBg.ContentMarginTop = 0;
        hpBg.ContentMarginBottom = 0;
        _hpBar.AddThemeStyleboxOverride("background", hpBg);
        _hpBar.AddThemeStyleboxOverride("fill", _hpFillStyle);
        hpRow.AddChild(_hpBar);
        _hpTextLabel = HearthlineUi.Label(_palette, _fonts, "", 10, _palette.Text, mono: true);
        hpRow.AddChild(_hpTextLabel);
        _unitGrid = new GridContainer
        {
            Columns = 8,
            MouseFilter = MouseFilterEnum.Pass,
            Visible = false
        };
        _unitGrid.AddThemeConstantOverride("h_separation", 3);
        _unitGrid.AddThemeConstantOverride("v_separation", 1);
        info.AddChild(_unitGrid);
        _unitChipCells.Clear();
        for (var slot = 0; slot < 16; slot++)
        {
            var cell = new VBoxContainer
            {
                CustomMinimumSize = new Vector2(40, 45),
                MouseFilter = MouseFilterEnum.Pass,
                Visible = false
            };
            cell.AddThemeConstantOverride("separation", 0);
            var iconRect = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(38, 38),
                Size = new Vector2(38, 38),
                Position = new Vector2(1, 1),
                MouseFilter = MouseFilterEnum.Ignore
            };
            var button = new Button
            {
                CustomMinimumSize = new Vector2(40, 40),
                FocusMode = FocusModeEnum.None,
                MouseFilter = MouseFilterEnum.Stop,
                Flat = false
            };
            button.AddThemeStyleboxOverride("normal", HearthlineUi.PanelStyle(_palette, new Color("0A1018"), new Color(_palette.PanelBorder, 0.8f), 1, 3));
            button.AddThemeStyleboxOverride("hover", HearthlineUi.PanelStyle(_palette, new Color("121B26"), _palette.GoldBright, 2, 3));
            button.AddThemeStyleboxOverride("pressed", HearthlineUi.PanelStyle(_palette, new Color("1A2533"), _palette.GoldBright, 2, 3));
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            button.AddChild(iconRect);
            var hpBack = new ColorRect
            {
                Color = new Color(0.03f, 0.05f, 0.07f, 0.95f),
                CustomMinimumSize = new Vector2(40, 4),
                MouseFilter = MouseFilterEnum.Ignore
            };
            var hpFill = new ColorRect
            {
                Color = _palette.Jade,
                Position = new Vector2(0, 0),
                Size = new Vector2(40, 4),
                MouseFilter = MouseFilterEnum.Ignore
            };
            hpBack.AddChild(hpFill);
            cell.AddChild(button);
            cell.AddChild(hpBack);
            var chipCell = new UnitChipCell
            {
                Root = cell,
                Button = button,
                Icon = iconRect,
                HpBack = hpBack,
                HpFill = hpFill
            };
            button.Pressed += () => UnitChipClicked?.Invoke(chipCell.UnitId);
            _unitGrid.AddChild(cell);
            _unitChipCells.Add(chipCell);
        }
        var taskRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        taskRow.AddThemeConstantOverride("separation", 8);
        info.AddChild(taskRow);
        _taskRow = taskRow;
        _taskBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Value = 0,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(170, 8),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _taskFillStyle = HearthlineUi.PanelStyle(_palette, new Color("8fe6ff"), new Color(0, 0, 0, 0), 0, 3);
        _taskFillStyle.ContentMarginLeft = 0;
        _taskFillStyle.ContentMarginRight = 0;
        _taskFillStyle.ContentMarginTop = 0;
        _taskFillStyle.ContentMarginBottom = 0;
        var taskBg = HearthlineUi.PanelStyle(_palette, new Color("0A1018"), new Color(_palette.PanelBorder, 0.8f), 1, 3);
        taskBg.ContentMarginLeft = 0;
        taskBg.ContentMarginRight = 0;
        taskBg.ContentMarginTop = 0;
        taskBg.ContentMarginBottom = 0;
        _taskBar.AddThemeStyleboxOverride("background", taskBg);
        _taskBar.AddThemeStyleboxOverride("fill", _taskFillStyle);
        taskRow.AddChild(_taskBar);
        _taskTextLabel = HearthlineUi.Label(_palette, _fonts, "", 9, new Color("8fe6ff"), mono: true);
        _taskTextLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _taskTextLabel.ClipText = true;
        taskRow.AddChild(_taskTextLabel);

        _selectionDetails = HearthlineUi.Label(_palette, _fonts, "", 11, _palette.Text, wrap: true);
        _selectionDetails.CustomMinimumSize = new Vector2(0, 30);
        _selectionDetails.ClipText = true;
        info.AddChild(_selectionDetails);
        _queueLabel = HearthlineUi.Label(_palette, _fonts, "", 10, _palette.Gold, mono: true);
        _queueLabel.ClipText = true;
        _queueLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _queueLabel.CustomMinimumSize = new Vector2(0, 24);
        info.AddChild(_queueLabel);
    }

    public void UpdateSnapshot(BattleHudSnapshot snapshot)
    {
        if (!_built)
        {
            return;
        }

        Visible = snapshot.Visible;
        long lockedGateCount = 0;
        if (snapshot.AllowedUnits is { } allowedUnits)
        {
            lockedGateCount += allowedUnits.Count;
        }

        RosterLockedCommandCount = (int)lockedGateCount;
        SetRosterAllowlists(snapshot.AllowedUnits, snapshot.AllowedBuildings, snapshot.AllowedUpgrades, snapshot.AllowedAddons);
        if (!snapshot.Visible)
        {
            VisibleUnitChipCount = 0;
            ClearActivePortraitVideo();
            return;
        }

        var skinChanged = !string.Equals(_skinRace, snapshot.RaceId, StringComparison.OrdinalIgnoreCase);
        _skinRace = string.IsNullOrWhiteSpace(snapshot.RaceId) ? "earthans" : snapshot.RaceId;
        if (skinChanged)
        {
            QueueRedraw();
        }

        if (_loamLabel is not null) _loamLabel.Text = snapshot.Loam;
        if (_lumenLabel is not null) _lumenLabel.Text = snapshot.Lumen;
        if (_supplyLabel is not null) _supplyLabel.Text = snapshot.Supply;
        if (_signatureLabel is not null)
        {
            _signatureLabel.Text = snapshot.RaceSignature;
            _signatureLabel.AddThemeColorOverride("font_color", snapshot.SignatureColor);
        }

        if (_selectionCard is not null)
        {
            _selectionCard.Visible = snapshot.ShowSelection;
        }

        if (!snapshot.ShowSelection)
        {
            VisibleUnitChipCount = 0;
            ClearActivePortraitVideo();
            return;
        }

        if (_selectionTitle is not null) _selectionTitle.Text = snapshot.SelectionTitle;
        if (_selectionSubtitle is not null) _selectionSubtitle.Text = snapshot.SelectionSubtitle;
        var chips = snapshot.UnitChips;
        var showChips = chips is { Count: > 1 };
        if (_unitGrid is not null)
        {
            _unitGrid.Visible = showChips;
        }

        if (_selectionDetails is not null)
        {
            _selectionDetails.Visible = !showChips;
            _selectionDetails.Text = snapshot.SelectionDetails;
        }

        if (_queueLabel is not null)
        {
            _queueLabel.Visible = !showChips;
            _queueLabel.Text = snapshot.QueueText;
        }

        if (_taskRow is not null)
        {
            _taskRow.Visible = !showChips && snapshot.ShowTaskProgress && !string.IsNullOrEmpty(snapshot.TaskProgressText);
        }

        if (_unitChipCells.Count > 0)
        {
            var chipCount = showChips ? Math.Min(chips!.Count, _unitChipCells.Count) : 0;
            VisibleUnitChipCount = chipCount;
            for (var i = 0; i < _unitChipCells.Count; i++)
            {
                var cell = _unitChipCells[i];
                var visible = i < chipCount;
                cell.Root.Visible = visible;
                if (!visible)
                {
                    continue;
                }

                var chip = chips![i];
                cell.UnitId = chip.UnitId;
                cell.Icon.Texture = chip.Icon;
                cell.Button.TooltipText = chip.Tooltip;
                var ratio = Math.Clamp(chip.HpRatio, 0f, 1f);
                cell.HpFill.Size = new Vector2(40f * ratio, 4f);
                cell.HpFill.Color = ratio <= 0.3f ? _palette.Danger : ratio <= 0.6f ? _palette.Gold : _palette.Jade;
                var border = chip.ActiveSubgroup ? _palette.GoldBright : new Color(_palette.PanelBorder, 0.85f);
                var fill = chip.ActiveSubgroup
                    ? new Color(0.16f, 0.12f, 0.06f, 0.95f)
                    : new Color("0A1018");
                cell.Button.AddThemeStyleboxOverride("normal", HearthlineUi.PanelStyle(_palette, fill, border, chip.ActiveSubgroup ? 2 : 1, 3));
            }
        }

        if (_taskBar is not null)
        {
            _taskBar.Value = Math.Clamp(snapshot.TaskProgressRatio, 0f, 1f);
        }

        if (_taskTextLabel is not null)
        {
            _taskTextLabel.Text = snapshot.TaskProgressText;
            var taskColor = snapshot.TaskProgressColor.A > 0.01f ? snapshot.TaskProgressColor : _palette.Gold;
            _taskTextLabel.AddThemeColorOverride("font_color", taskColor);
        }

        if (_taskFillStyle is not null)
        {
            _taskFillStyle.BgColor = snapshot.TaskProgressColor.A > 0.01f ? snapshot.TaskProgressColor : _palette.Gold;
        }

        if (_hpTextLabel is not null) _hpTextLabel.Text = snapshot.HpText;
        if (_hpBar is not null)
        {
            _hpBar.Value = Math.Clamp(snapshot.HpRatio, 0f, 1f);
        }

        if (_hpFillStyle is not null)
        {
            _hpFillStyle.BgColor = snapshot.HpRatio <= 0.3f ? _palette.Danger : snapshot.HpRatio <= 0.6f ? _palette.Gold : _palette.Jade;
        }

        if (_portraitRect is not null)
        {
            var portraitVideo = snapshot.PortraitVideo;
            if (portraitVideo is not null &&
                portraitVideo.Columns > 0 &&
                portraitVideo.Rows > 0 &&
                portraitVideo.Frames > 0)
            {
                var changed = !ReferenceEquals(_activePortraitVideo?.Atlas, portraitVideo.Atlas) ||
                              _activePortraitVideo!.Columns != portraitVideo.Columns ||
                              _activePortraitVideo.Rows != portraitVideo.Rows ||
                              _activePortraitVideo.Frames != portraitVideo.Frames ||
                              MathF.Abs(_activePortraitVideo.Fps - portraitVideo.Fps) > 0.01f ||
                              !ReferenceEquals(_portraitRect.Texture, _portraitAtlas);
                if (changed)
                {
                    _activePortraitVideo = portraitVideo;
                    _portraitVideoFrame = -1;
                    _portraitVideoStartMs = Time.GetTicksMsec();
                    _portraitAtlas ??= new AtlasTexture { FilterClip = true };
                    _portraitAtlas.Atlas = portraitVideo.Atlas;
                    _portraitRect.Texture = _portraitAtlas;
                }

                UpdatePortraitVideoFrame();
            }
            else
            {
                ClearActivePortraitVideo();
                _portraitRect.Texture = snapshot.Portrait;
            }
        }

        if (_portraitFrame is not null && snapshot.FrameColor != _lastFrameColor)
        {
            _lastFrameColor = snapshot.FrameColor;
            _portraitFrame.AddThemeStyleboxOverride("panel", _palette.HighContrast
                ? HearthlineUi.PanelStyle(_palette, new Color("070C13"), snapshot.FrameColor, 2, 4)
                : TransparentMargin(4f, 4f, 4f, 4f));
            if (!_palette.HighContrast)
            {
                QueueRedraw();
            }
        }
    }

    private void ClearActivePortraitVideo()
    {
        _activePortraitVideo = null;
        _portraitVideoFrame = -1;
        if (_portraitAtlas is not null)
        {
            _portraitAtlas.Atlas = null;
        }
    }

    public override void _Process(double delta)
    {
        if (Visible && _activePortraitVideo is not null)
        {
            UpdatePortraitVideoFrame();
        }
    }

    private void UpdatePortraitVideoFrame()
    {
        if (_activePortraitVideo is not { } animation ||
            _portraitAtlas is null ||
            _portraitAtlas.Atlas is null)
        {
            return;
        }

        var fps = MathF.Max(0.1f, animation.Fps);
        var frameCount = Math.Max(1, animation.Frames);
        var elapsedSeconds = (Time.GetTicksMsec() - _portraitVideoStartMs) / 1000.0;
        var frame = (int)(elapsedSeconds * fps) % frameCount;
        if (frame == _portraitVideoFrame)
        {
            return;
        }

        _portraitVideoFrame = frame;
        var columns = Math.Max(1, animation.Columns);
        var rows = Math.Max(1, animation.Rows);
        var frameWidth = MathF.Max(1f, animation.Atlas.GetWidth() / (float)columns);
        var frameHeight = MathF.Max(1f, animation.Atlas.GetHeight() / (float)rows);
        var column = frame % columns;
        var row = (frame / columns) % rows;
        _portraitAtlas.Region = new Rect2(
            column * frameWidth,
            row * frameHeight,
            frameWidth,
            frameHeight);
    }

    public override void _Draw()
    {
        var (baseColor, borderColor, accentColor, secondaryColor) = SkinColors(_skinRace, _palette);
        // Top bar backdrop.
        DrawRect(TopBarRect, new Color(baseColor, _palette.HighContrast ? 0.98f : 0.86f));
        DrawRect(new Rect2(0, TopBarRect.End.Y - 1.5f, 1280, 1.5f), new Color(accentColor, 0.65f));
        DrawRect(new Rect2(0, 0, 1280, 2), new Color(secondaryColor, 0.45f));

        // Bottom console backdrop.
        DrawRect(BottomConsoleRect, new Color(baseColor, _palette.HighContrast ? 0.99f : 0.94f));
        DrawRect(new Rect2(0, BottomConsoleRect.Position.Y, 1280, 2), new Color(accentColor, 0.75f));
        DrawRect(new Rect2(0, BottomConsoleRect.Position.Y + 2, 1280, 1), new Color(borderColor, 0.35f));
        // Subtle top shading band inside console.
        DrawRect(new Rect2(0, BottomConsoleRect.Position.Y + 3, 1280, 12), new Color(1f, 1f, 1f, _palette.HighContrast ? 0.0f : 0.025f));

        DrawSkinFrame(MinimapPanelRect, borderColor, accentColor, secondaryColor);
        DrawSkinFrame(InspectorPanelRect, borderColor, accentColor, secondaryColor);
        DrawSkinFrame(CommandPanelRect, borderColor, accentColor, secondaryColor);

        // Panel captions.
        var captionColor = new Color(accentColor, 0.9f);
        DrawString(_fonts.Mono ?? ThemeDB.FallbackFont, new Vector2(MinimapPanelRect.Position.X + 10, MinimapPanelRect.Position.Y + 15), "TACTICAL MAP", HorizontalAlignment.Left, -1, 9, captionColor);
        DrawString(_fonts.Mono ?? ThemeDB.FallbackFont, new Vector2(InspectorPanelRect.Position.X + 12, InspectorPanelRect.Position.Y + 15), "SELECTION", HorizontalAlignment.Left, -1, 9, captionColor);
        DrawString(_fonts.Mono ?? ThemeDB.FallbackFont, new Vector2(CommandPanelRect.Position.X + 12, CommandPanelRect.Position.Y + 15), "COMMAND CARD", HorizontalAlignment.Left, -1, 9, captionColor);

        // 3x4 command-card cell frames.
        for (var slot = 0; slot < CommandGridColumns * CommandGridRows; slot++)
        {
            var rect = CommandCellRect(slot);
            var cellFill = _palette.HighContrast ? new Color(0.05f, 0.05f, 0.05f, 0.96f) : new Color(0.055f, 0.078f, 0.108f, 0.82f);
            DrawRect(rect, cellFill);
            DrawRect(rect, new Color(borderColor, 0.36f), false, 1f);
            // Subtle inner corner notch.
            DrawLine(rect.Position + new Vector2(1, 7), rect.Position + new Vector2(1, 1), new Color(accentColor, 0.35f), 1f);
            DrawLine(rect.Position + new Vector2(1, 1), rect.Position + new Vector2(7, 1), new Color(accentColor, 0.35f), 1f);
        }

        // Faction skin accents.
        DrawFactionAccents(_skinRace, baseColor, borderColor, accentColor, secondaryColor);
    }

    private void DrawSkinFrame(Rect2 rect, Color borderColor, Color accentColor, Color secondaryColor)
    {
        var fill = _palette.HighContrast ? new Color("050505") : new Color(0.035f, 0.052f, 0.075f, 0.82f);
        var radius = _skinRace switch
        {
            "choir" => 16,
            "rorgh" => 10,
            _ => 7
        };
        var frame = HearthlineUi.PanelStyle(_palette, fill, new Color(borderColor, 0.72f), 1, radius);
        frame.ContentMarginLeft = 0;
        frame.ContentMarginRight = 0;
        frame.ContentMarginTop = 0;
        frame.ContentMarginBottom = 0;
        DrawStyleBox(frame, rect);
        if (_skinRace == "rorgh")
        {
            var inner = rect.Grow(-3f);
            DrawRect(inner, new Color(accentColor, 0.30f), false, 1f);
            DrawArc(new Vector2(rect.Position.X + 14, rect.End.Y - 14), 16f, MathF.PI, MathF.PI * 1.5f, 12, new Color(secondaryColor, 0.5f), 1.5f);
            DrawArc(new Vector2(rect.End.X - 14, rect.End.Y - 14), 16f, MathF.PI * 1.5f, MathF.Tau, 12, new Color(secondaryColor, 0.5f), 1.5f);
        }
        else if (_skinRace == "unwritten")
        {
            var inner = rect.Grow(-4f);
            var cyan = _palette.HighContrast ? _palette.Gold : new Color("4FE3FF");
            var red = _palette.HighContrast ? _palette.Gold : new Color("F04E37");
            // Cyan architectural grid hairlines + vermilion proofreader corner brackets.
            DrawRect(inner, new Color(cyan, 0.16f), false, 1f);
            DrawProofBracket(rect.Position + new Vector2(4, 4), new Vector2(1, 1), red);
            DrawProofBracket(new Vector2(rect.End.X - 4, rect.Position.Y + 4), new Vector2(-1, 1), red);
            DrawProofBracket(new Vector2(rect.Position.X + 4, rect.End.Y - 4), new Vector2(1, -1), red);
            DrawProofBracket(rect.End - new Vector2(4, 4), new Vector2(-1, -1), red);
        }
        else if (_skinRace == "choir")
        {
            // Organic mycelium corner buds.
            var glow = _palette.HighContrast ? _palette.Gold : new Color("5BE8A8");
            foreach (var corner in new[]
                     {
                         new Vector2(rect.Position.X + 9, rect.Position.Y + 9),
                         new Vector2(rect.End.X - 9, rect.Position.Y + 9),
                         new Vector2(rect.Position.X + 9, rect.End.Y - 9),
                         new Vector2(rect.End.X - 9, rect.End.Y - 9)
                     })
            {
                DrawCircle(corner, 3.2f, new Color(glow, 0.85f));
                DrawArc(corner, 7f, 0f, MathF.Tau, 14, new Color(glow, 0.28f), 1.2f);
            }
        }
        else
        {
            // Earthans: porcelain inner edge + vermilion seal tabs.
            var ivory = _palette.HighContrast ? Colors.White : new Color("EAE4D7");
            var vermilion = _palette.HighContrast ? _palette.Gold : new Color("B83227");
            var inner = rect.Grow(-3.5f);
            DrawRect(inner, new Color(ivory, 0.22f), false, 1f);
            var tab = new Rect2(rect.Position.X + 8, rect.Position.Y - 1, 22, 3);
            DrawRect(tab, new Color(vermilion, 0.9f));
            DrawRect(new Rect2(rect.End.X - 30, rect.End.Y - 2, 22, 3), new Color(vermilion, 0.9f));
        }

        DrawRect(rect, new Color(accentColor, 0.18f), false, 2.5f);
        DrawRect(rect.Grow(-1.5f), new Color(borderColor, 0.55f), false, 1f);
    }

    private void DrawProofBracket(Vector2 corner, Vector2 dir, Color color)
    {
        DrawLine(corner, corner + new Vector2(10 * dir.X, 0), color, 2f);
        DrawLine(corner, corner + new Vector2(0, 10 * dir.Y), color, 2f);
    }

    private void DrawFactionAccents(string race, Color baseColor, Color borderColor, Color accentColor, Color secondaryColor)
    {
        if (_palette.HighContrast)
        {
            return;
        }

        switch (race)
        {
            case "choir":
                // Vine-like header trim and mycelium buds along console top.
                for (var x = 16; x < 1280; x += 64)
                {
                    DrawCircle(new Vector2(x, 546), 2.2f, new Color("5BE8A8", 0.65f));
                    DrawArc(new Vector2(x + 18, 546), 9f, MathF.PI * 0.1f, MathF.PI * 0.9f, 10, new Color("3F7347", 0.55f), 1.2f);
                }
                break;
            case "rorgh":
                // Liturgical gold arches & censer glow points.
                for (var x = 40; x < 1280; x += 110)
                {
                    DrawArc(new Vector2(x, 538), 16f, 0f, MathF.PI, 14, new Color("E5B95C", 0.5f), 1.2f);
                    DrawCircle(new Vector2(x + 55, 542), 1.8f, new Color("FFE29A", 0.8f));
                }
                break;
            case "unwritten":
                // Drafting ruler ticks along the bottom of the console.
                for (var x = 12; x <= 1268; x += 16)
                {
                    var longTick = ((x - 12) / 16) % 5 == 0;
                    DrawLine(new Vector2(x, 716), new Vector2(x, 716 - (longTick ? 9 : 4)), new Color("4FE3FF", longTick ? 0.55f : 0.3f), 1f);
                }
                break;
            default:
                // Earthans corner lantern pins and gold filigree dashes.
                foreach (var x in new[] { 20f, 640f, 1260f })
                {
                    DrawCircle(new Vector2(x, 542), 2.6f, new Color("FFB84D", 0.85f));
                    DrawCircle(new Vector2(x, 542), 5f, new Color("FFB84D", 0.18f));
                }
                for (var x = 60; x < 1260; x += 40)
                {
                    DrawLine(new Vector2(x, 539), new Vector2(x + 18, 539), new Color("D9A74A", 0.25f), 1f);
                }
                break;
        }
    }

    private static (Color Base, Color Border, Color Accent, Color Secondary) SkinColors(string race, UiPalette p)
    {
        if (p.HighContrast)
        {
            return (Colors.Black, Colors.White, p.Gold, Colors.White);
        }

        return race switch
        {
            "choir" => (new Color("121C16"), new Color("7FB88A"), new Color("5BE8A8"), new Color("C96A4B")),
            "rorgh" => (new Color("10121B"), new Color("E9E3D4"), new Color("E5B95C"), new Color("A88CFF")),
            "unwritten" => (new Color("0E1520"), new Color("4FE3FF"), new Color("4FE3FF"), new Color("F04E37")),
            _ => (new Color("141A22"), new Color("EAE4D7"), new Color("E6B85C"), new Color("B83227"))
        };
    }
}
