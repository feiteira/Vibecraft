using Godot;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Client.UI;

public partial class MainMenuView : Control
{
    private const float CanvasWidth = 1280f;
    private const float CanvasHeight = 720f;
    private const float MenuLeft = 56f;
    private const float MenuWidth = 368f;
    private const float DockLeft = 712f;
    private const float DockWidth = 520f;
    private const float UpdateWidth = 320f;
    private const float RightMargin = 48f;

    private static readonly (string Id, string Name, string Virtue)[] FactionVistas =
    {
        ("earthans", "EARTHANS", "MEMORY"),
        ("choir", "CHOIR", "SUCCESSION"),
        ("rorgh", "RORGH", "COMMUNION"),
        ("unwritten", "UNWRITTEN", "POSSIBILITY")
    };

    private sealed class FactionChipParts
    {
        public ColorRect? AccentBar { get; init; }
        public Label? Title { get; init; }
        public Label? Subtitle { get; init; }
    }

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Func<string, Texture2D?> _textureLookup = _ => null;
    private Action? _onCampaign;
    private Action? _onSkirmish;
    private Action? _onMultiplayer;
    private Action? _onMapEditor;
    private Action? _onLoadGame;
    private Action? _onReplays;
    private Action? _onTutorial;
    private Action? _onSettings;
    private Action? _onQuit;
    private Action<string>? _onFactionPreview;
    private Action? _onCheckUpdates;
    private Action? _onInstallUpdate;
    private Action? _onOpenReleasePage;
    private TextureRect? _background;
    private Control? _overlay;
    private Label? _campaignSubLabel;
    private Label? _factionStatusLabel;
    private PanelContainer? _updateCard;
    private MenuStatusDot? _updateDot;
    private Label? _updateTitle;
    private Label? _updateDetail;
    private ProgressBar? _updateProgress;
    private HBoxContainer? _updateActions;
    private Button? _updatePrimaryButton;
    private Button? _updateSecondaryButton;
    private UpdatePromptState _updateState = UpdatePromptState.Initial(ReplayFormat.GameVersion);
    private readonly Dictionary<string, Button> _factionButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FactionChipParts> _factionChips = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Label> _titleLabels = new();
    private readonly List<Button> _navButtons = new();
    private string _selectedFaction = "hearthline_default";
    private string _hoveredFaction = string.Empty;
    private int _campaignCompleted;
    private int _campaignTotal = 31;
    private bool _built;
    public bool HasBackgroundArt => _background?.Texture is not null;
    public int FactionButtonCount => _factionButtons.Count;
    public string CurrentFaction => _selectedFaction;
    public string DisplayedFaction => string.IsNullOrEmpty(_hoveredFaction) ? _selectedFaction : _hoveredFaction;
    public int NavButtonCount => _navButtons.Count;
    public bool HasUpdateCard => _updateCard is not null;
    public string UpdateHeadline => _updateTitle?.Text ?? string.Empty;
    public string UpdatePrimaryLabel => _updatePrimaryButton?.Text ?? string.Empty;

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        Func<string, Texture2D?> textureLookup,
        Action onCampaign,
        Action onSkirmish,
        Action onMultiplayer,
        Action onLoadGame,
        Action onReplays,
        Action onTutorial,
        Action onSettings,
        Action onQuit,
        Action<string> onFactionPreview,
        Action? onCheckUpdates = null,
        Action? onInstallUpdate = null,
        Action? onOpenReleasePage = null,
        Action? onMapEditor = null)
    {
        _palette = palette;
        _fonts = fonts;
        _textureLookup = textureLookup;
        _onCampaign = onCampaign;
        _onSkirmish = onSkirmish;
        _onMultiplayer = onMultiplayer;
        _onLoadGame = onLoadGame;
        _onReplays = onReplays;
        _onTutorial = onTutorial;
        _onSettings = onSettings;
        _onQuit = onQuit;
        _onFactionPreview = onFactionPreview;
        _onCheckUpdates = onCheckUpdates;
        _onInstallUpdate = onInstallUpdate;
        _onOpenReleasePage = onOpenReleasePage;
        _onMapEditor = onMapEditor;
        Build();
    }

    public void SetUpdateState(UpdatePromptState state)
    {
        _updateState = state;
        if (_built)
        {
            RefreshUpdateCard();
        }
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built)
        {
            HearthlineUi.ClearChildren(this);
            _factionButtons.Clear();
            _factionChips.Clear();
            _titleLabels.Clear();
            _navButtons.Clear();
            Build();
        }
    }

    public void SetCampaignProgress(int completed, int total)
    {
        _campaignCompleted = completed;
        _campaignTotal = total;
        if (_campaignSubLabel is not null)
        {
            _campaignSubLabel.Text = total > 0
                ? completed > 0
                    ? $"CONTINUE  ·  {completed} / {total} MISSIONS COMPLETE"
                    : $"BEGIN  ·  {total} MISSIONS"
                : "THE HEARTHLINE STORY ARC";
        }
    }

    public void ShowFaction(string faction)
    {
        _selectedFaction = faction;
        _hoveredFaction = string.Empty;
        RefreshFactionVista();
    }

    public void PreviewFaction(string faction)
    {
        if (string.IsNullOrWhiteSpace(faction))
        {
            ClearPreview();
            return;
        }

        _hoveredFaction = faction;
        RefreshFactionVista();
    }

    public void ClearPreview()
    {
        if (string.IsNullOrEmpty(_hoveredFaction))
        {
            return;
        }

        _hoveredFaction = string.Empty;
        RefreshFactionVista();
    }

    private void RefreshFactionVista()
    {
        var displayed = DisplayedFaction;
        var key = displayed == "hearthline_default" ? "hearthline_default" : displayed;
        var texture = _textureLookup($"keyart_bg_{key}") ?? _textureLookup("keyart_bg_hearthline_default");
        if (_background is not null)
        {
            _background.Texture = texture;
        }

        foreach (var (id, name, virtue) in FactionVistas)
        {
            if (!_factionButtons.TryGetValue(id, out var button))
            {
                continue;
            }

            var selected = string.Equals(id, displayed, StringComparison.OrdinalIgnoreCase);
            var committed = string.Equals(id, _selectedFaction, StringComparison.OrdinalIgnoreCase);
            var accent = FactionAccent(id);
            ApplyFactionChipStyle(button, selected, committed, accent);

            if (_factionChips.TryGetValue(id, out var parts))
            {
                if (parts.AccentBar is not null)
                {
                    var alpha = selected ? 1f : committed ? 0.78f : 0.45f;
                    parts.AccentBar.Color = new Color(accent, alpha);
                }

                if (parts.Title is not null)
                {
                    parts.Title.AddThemeColorOverride(
                        "font_color",
                        selected ? _palette.Text : new Color(_palette.Text, committed ? 0.94f : 0.86f));
                }

                if (parts.Subtitle is not null)
                {
                    parts.Subtitle.AddThemeColorOverride(
                        "font_color",
                        selected
                            ? accent.Lerp(Colors.White, _palette.HighContrast ? 0.2f : 0.15f)
                            : new Color(_palette.Muted, committed ? 0.92f : 0.78f));
                }
            }
        }

        if (_factionStatusLabel is not null)
        {
            var displayedInfo = FactionVistas.FirstOrDefault(entry =>
                string.Equals(entry.Id, displayed, StringComparison.OrdinalIgnoreCase));
            var previewing = !string.IsNullOrEmpty(_hoveredFaction);
            if (displayedInfo.Id is not null)
            {
                _factionStatusLabel.Text = previewing
                    ? $"PREVIEWING  ·  {displayedInfo.Name}  ·  {displayedInfo.Virtue}"
                    : $"{displayedInfo.Name}  ·  {displayedInfo.Virtue}";
                _factionStatusLabel.AddThemeColorOverride(
                    "font_color",
                    previewing ? FactionAccent(displayedInfo.Id) : new Color(_palette.Muted, 0.9f));
            }
            else
            {
                _factionStatusLabel.Text = "HOVER TO PREVIEW";
                _factionStatusLabel.AddThemeColorOverride("font_color", new Color(_palette.Muted, 0.85f));
            }
        }
    }

    private void Build()
    {
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(CanvasWidth, CanvasHeight);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        _background = HearthlineUi.TextureRectFull(
            _textureLookup($"keyart_bg_{_selectedFaction}") ?? _textureLookup("keyart_bg_hearthline_default"),
            CanvasWidth,
            CanvasHeight);
        AddChild(_background);

        _overlay = new MainMenuOverlay { Palette = _palette, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_overlay);

        BuildWordmark();
        BuildNavigation();
        BuildUpdateCard();
        BuildFactionDock();
        BuildFooter();

        ShowFaction(_selectedFaction);
        SetCampaignProgress(_campaignCompleted, _campaignTotal);
        RefreshUpdateCard();
    }

    private void BuildWordmark()
    {
        var kicker = HearthlineUi.Label(
            _palette,
            _fonts,
            "THE HEARTHLINE",
            11,
            _palette.GoldBright,
            mono: true);
        kicker.Position = new Vector2(78, 36);
        kicker.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.50f));
        kicker.AddThemeConstantOverride("shadow_offset_x", 1);
        kicker.AddThemeConstantOverride("shadow_offset_y", 1);
        kicker.AddThemeConstantOverride("shadow_outline_size", 3);
        AddChild(kicker);

        var title = HearthlineUi.Label(_palette, _fonts, "VIBECRAFT", 64, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(51, 54);
        title.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.55f));
        title.AddThemeConstantOverride("shadow_offset_x", 0);
        title.AddThemeConstantOverride("shadow_offset_y", 3);
        title.AddThemeConstantOverride("shadow_outline_size", 10);
        AddChild(title);
        _titleLabels.Add(title);

        var subtitle = HearthlineUi.Label(
            _palette,
            _fonts,
            "A mythic real-time strategy of soil, starlight, and the Long Garden",
            13,
            new Color(_palette.Muted.Lerp(_palette.Text, 0.18f), 0.96f),
            wrap: true);
        subtitle.Position = new Vector2(56, 146);
        subtitle.Size = new Vector2(430, 42);
        subtitle.AddThemeConstantOverride("line_spacing", 3);
        subtitle.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.48f));
        subtitle.AddThemeConstantOverride("shadow_offset_x", 1);
        subtitle.AddThemeConstantOverride("shadow_offset_y", 1);
        subtitle.AddThemeConstantOverride("shadow_outline_size", 4);
        AddChild(subtitle);
    }

    private void BuildNavigation()
    {
        var campaign = AddMenuEntry(
            "CAMPAIGN",
            "Begin or continue the Hearthline story campaign",
            MenuLeft,
            210,
            MenuWidth,
            62,
            () => _onCampaign?.Invoke(),
            primary: true,
            danger: false,
            fontSize: 18);
        campaign.Text = string.Empty;

        var campaignTitle = HearthlineUi.Label(
            _palette,
            _fonts,
            "CAMPAIGN",
            18,
            _palette.HighContrast ? _palette.Text : _palette.GoldBright,
            display: true);
        campaignTitle.Position = new Vector2(20, 8);
        campaign.AddChild(campaignTitle);
        _titleLabels.Add(campaignTitle);

        _campaignSubLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            "THE HEARTHLINE STORY ARC",
            9,
            new Color(_palette.Gold, 0.92f),
            mono: true);
        _campaignSubLabel.Position = new Vector2(21, 38);
        campaign.AddChild(_campaignSubLabel);

        var chevron = new MenuChevron
        {
            Position = new Vector2(334, 24),
            Size = new Vector2(8, 14),
            Color = _palette.HighContrast ? _palette.Text : _palette.GoldBright,
            MouseFilter = MouseFilterEnum.Ignore
        };
        campaign.AddChild(chevron);

        AddMenuEntry(
            "SKIRMISH",
            "1v1 · 1vN · FFA up to 9 slots · AI vs AI · Experiment",
            MenuLeft,
            284,
            MenuWidth,
            40,
            () => _onSkirmish?.Invoke(),
            fontSize: 15);
        AddMenuEntry(
            "MULTIPLAYER",
            "Online PvP · Co-op PvE (up to 8p) · 2P Story Campaign",
            MenuLeft,
            332,
            MenuWidth,
            40,
            () => _onMultiplayer?.Invoke(),
            fontSize: 15);
        AddMenuEntry(
            "LOAD GAME",
            "Resume a saved skirmish or campaign battle",
            MenuLeft,
            398,
            MenuWidth,
            40,
            () => _onLoadGame?.Invoke(),
            fontSize: 15);
        AddMenuEntry(
            "REPLAYS",
            "Watch recorded skirmish, campaign, and multiplayer matches",
            MenuLeft,
            444,
            MenuWidth,
            40,
            () => _onReplays?.Invoke(),
            fontSize: 15);
        AddMenuEntry(
            "MAP EDITOR",
            "3D authoring · Triggers · Playtest · Live MCP bridge",
            MenuLeft,
            490,
            MenuWidth,
            40,
            () => _onMapEditor?.Invoke(),
            fontSize: 15);
        AddMenuEntry(
            "HELP & CODEX",
            "Guided tech trees · 3D units · Buildings · Upgrades · Lore",
            MenuLeft,
            536,
            MenuWidth,
            40,
            () => _onTutorial?.Invoke(),
            fontSize: 15);
        AddMenuEntry(
            "SETTINGS & HOTKEYS",
            "Display, audio, controls, and key bindings",
            MenuLeft,
            592,
            250,
            34,
            () => _onSettings?.Invoke(),
            fontSize: 13);
        AddMenuEntry(
            "QUIT",
            "Exit Vibecraft",
            MenuLeft + 260,
            592,
            108,
            34,
            () => _onQuit?.Invoke(),
            danger: true,
            fontSize: 13);
    }

    private void BuildUpdateCard()
    {
        var cardFill = _palette.HighContrast
            ? new Color(0f, 0f, 0f, 0.98f)
            : new Color(0.028f, 0.044f, 0.066f, 0.78f);
        _updateCard = HearthlineUi.Panel(
            _palette,
            cardFill,
            new Color(_palette.Gold, _palette.HighContrast ? 0.95f : 0.34f),
            1,
            9);
        var panelStyle = _updateCard.GetThemeStylebox("panel") as StyleBoxFlat;
        if (panelStyle is not null)
        {
            panelStyle.ContentMarginLeft = 14f;
            panelStyle.ContentMarginRight = 14f;
            panelStyle.ContentMarginTop = 10f;
            panelStyle.ContentMarginBottom = 10f;
            AddSoftShadow(panelStyle);
        }

        _updateCard.Position = new Vector2(CanvasWidth - RightMargin - UpdateWidth, 38);
        _updateCard.Size = new Vector2(UpdateWidth, 104);
        AddChild(_updateCard);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        _updateCard.AddChild(box);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 7);
        box.AddChild(header);

        _updateDot = new MenuStatusDot
        {
            CustomMinimumSize = new Vector2(8, 8),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Color = _palette.Gold,
            MouseFilter = MouseFilterEnum.Ignore
        };
        header.AddChild(_updateDot);

        _updateTitle = HearthlineUi.Label(_palette, _fonts, "GITHUB RELEASES", 10, _palette.Gold, mono: true);
        _updateTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _updateTitle.ClipText = true;
        _updateTitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _updateTitle.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_updateTitle);

        _updateDetail = HearthlineUi.Label(_palette, _fonts, string.Empty, 11, new Color(_palette.Muted.Lerp(_palette.Text, 0.22f), 0.96f), wrap: true);
        _updateDetail.CustomMinimumSize = new Vector2(0, 32);
        _updateDetail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _updateDetail.AddThemeConstantOverride("line_spacing", 2);
        box.AddChild(_updateDetail);

        _updateProgress = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Value = 0,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 5),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        var background = HearthlineUi.PanelStyle(_palette, new Color(0.04f, 0.06f, 0.08f, 0.95f), new Color(_palette.PanelBorder, 0.8f), 1, 3);
        background.ContentMarginLeft = 0;
        background.ContentMarginRight = 0;
        background.ContentMarginTop = 0;
        background.ContentMarginBottom = 0;
        var fill = HearthlineUi.PanelStyle(_palette, new Color(_palette.Gold, 0.95f), new Color(_palette.GoldBright, 0.95f), 0, 3);
        fill.ContentMarginLeft = 0;
        fill.ContentMarginRight = 0;
        fill.ContentMarginTop = 0;
        fill.ContentMarginBottom = 0;
        _updateProgress.AddThemeStyleboxOverride("background", background);
        _updateProgress.AddThemeStyleboxOverride("fill", fill);
        box.AddChild(_updateProgress);

        _updateActions = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.End
        };
        _updateActions.AddThemeConstantOverride("separation", 8);
        box.AddChild(_updateActions);

        _updatePrimaryButton = HearthlineUi.Button(_palette, _fonts, string.Empty, HandleUpdatePrimary, primary: true, fontSize: 11);
        _updatePrimaryButton.CustomMinimumSize = new Vector2(0, 26);
        _updatePrimaryButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _updatePrimaryButton.ClipText = false;
        _updatePrimaryButton.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        CompactButton(_updatePrimaryButton);
        _updateActions.AddChild(_updatePrimaryButton);

        _updateSecondaryButton = HearthlineUi.Button(_palette, _fonts, string.Empty, HandleUpdateSecondary, fontSize: 11);
        _updateSecondaryButton.CustomMinimumSize = new Vector2(0, 26);
        _updateSecondaryButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _updateSecondaryButton.ClipText = false;
        _updateSecondaryButton.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        CompactButton(_updateSecondaryButton);
        _updateActions.AddChild(_updateSecondaryButton);
    }

    private void CompactButton(Button button)
    {
        foreach (var stateName in new[] { "normal", "hover", "pressed", "disabled" })
        {
            if (button.GetThemeStylebox(stateName) is StyleBoxFlat style)
            {
                style.ContentMarginLeft = 11f;
                style.ContentMarginRight = 11f;
                style.ContentMarginTop = 3f;
                style.ContentMarginBottom = 3f;
            }
        }
    }

    private void BuildFactionDock()
    {
        var dock = HearthlineUi.Panel(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.024f, 0.038f, 0.058f, 0.78f),
            new Color(_palette.Gold, _palette.HighContrast ? 0.95f : 0.24f),
            1,
            10);
        if (dock.GetThemeStylebox("panel") is StyleBoxFlat dockStyle)
        {
            dockStyle.ContentMarginLeft = 14f;
            dockStyle.ContentMarginRight = 14f;
            dockStyle.ContentMarginTop = 10f;
            dockStyle.ContentMarginBottom = 11f;
            AddSoftShadow(dockStyle);
        }

        dock.Position = new Vector2(DockLeft, 562);
        dock.Size = new Vector2(DockWidth, 94);
        AddChild(dock);

        var dockBox = new VBoxContainer();
        dockBox.AddThemeConstantOverride("separation", 7);
        dock.AddChild(dockBox);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        dockBox.AddChild(header);

        var heading = HearthlineUi.Label(_palette, _fonts, "FACTION VISTAS", 10, _palette.Gold, mono: true);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(heading);

        _factionStatusLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            "HOVER TO PREVIEW",
            9,
            new Color(_palette.Muted, 0.85f),
            mono: true);
        _factionStatusLabel.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _factionStatusLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _factionStatusLabel.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_factionStatusLabel);

        var cards = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cards.AddThemeConstantOverride("separation", 8);
        dockBox.AddChild(cards);

        foreach (var (id, name, virtue) in FactionVistas)
        {
            var accent = FactionAccent(id);
            var button = HearthlineUi.Button(_palette, _fonts, string.Empty, () =>
            {
                ShowFaction(id);
                _onFactionPreview?.Invoke(id);
            }, fontSize: 11, displayFont: true);
            button.CustomMinimumSize = new Vector2(0, 50);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.ClipText = false;
            button.TooltipText = $"Preview the {name.ToLowerInvariant()} faction vista — {virtue.ToLowerInvariant()}";
            var fid = id;
            button.MouseEntered += () => PreviewFaction(fid);
            button.MouseExited += () =>
            {
                if (_hoveredFaction == fid)
                {
                    ClearPreview();
                }
            };
            ApplyFactionChipStyle(button, selected: false, committed: false, accent);

            var accentBar = new ColorRect
            {
                Color = new Color(accent, 0.45f),
                Position = new Vector2(10, 13),
                Size = new Vector2(2, 24),
                MouseFilter = MouseFilterEnum.Ignore
            };
            button.AddChild(accentBar);

            var title = HearthlineUi.Label(_palette, _fonts, name, 11, new Color(_palette.Text, 0.86f), display: true);
            title.Position = new Vector2(19, 8);
            button.AddChild(title);

            var subtitle = HearthlineUi.Label(_palette, _fonts, virtue, 8, new Color(_palette.Muted, 0.78f), mono: true);
            subtitle.Position = new Vector2(19, 25);
            button.AddChild(subtitle);

            cards.AddChild(button);
            _factionButtons[id] = button;
            _factionChips[id] = new FactionChipParts
            {
                AccentBar = accentBar,
                Title = title,
                Subtitle = subtitle
            };
        }
    }

    private static void AddSoftShadow(StyleBoxFlat style)
    {
        style.ShadowColor = new Color(0f, 0f, 0f, 0.30f);
        style.ShadowSize = 8;
        style.ShadowOffset = new Vector2(0, 3);
    }

    private void BuildFooter()
    {
        var footer = HearthlineUi.Label(
            _palette,
            _fonts,
            $"v{ReplayFormat.GameVersion}  ·  4 Races  ·  31 Missions  ·  Local & Online (up to 8 players)",
            10,
            new Color(_palette.Muted.Lerp(_palette.Text, 0.42f), 0.88f),
            mono: true);
        footer.Position = new Vector2(MenuLeft, 684);
        AddChild(footer);

        var audio = HearthlineUi.Label(_palette, _fonts, "AUDIO ON", 10, new Color(_palette.Jade.Lerp(_palette.Text, 0.15f), 0.95f), mono: true);
        audio.Position = new Vector2(CanvasWidth - RightMargin - 110f, 684);
        audio.Size = new Vector2(110f, 14f);
        audio.HorizontalAlignment = HorizontalAlignment.Right;
        AddChild(audio);
    }

    private void RefreshUpdateCard()
    {
        if (_updateCard is null || _updateTitle is null || _updateDetail is null || _updateProgress is null ||
            _updatePrimaryButton is null || _updateSecondaryButton is null)
        {
            return;
        }

        var state = _updateState;
        _updateTitle.Text = state.Headline;
        var accent = state.Phase switch
        {
            UpdatePromptPhase.UpToDate => _palette.Jade,
            UpdatePromptPhase.Error => _palette.Danger,
            UpdatePromptPhase.Available or UpdatePromptPhase.Downloading or UpdatePromptPhase.ReadyToRestart => _palette.GoldBright,
            _ => _palette.Gold
        };
        _updateTitle.AddThemeColorOverride("font_color", accent);
        if (_updateDot is not null)
        {
            _updateDot.Color = accent;
        }

        _updateDetail.Text = state.Detail;

        var showProgress = state.Phase is UpdatePromptPhase.Downloading or UpdatePromptPhase.ReadyToRestart;
        _updateProgress.Visible = showProgress;
        _updateProgress.Value = Math.Clamp(state.Progress, 0d, 1d);

        _updatePrimaryButton.Text = state.PrimaryLabel;
        var showPrimary = state.PrimaryAction != UpdatePromptAction.None;
        _updatePrimaryButton.Visible = showPrimary;
        _updateSecondaryButton.Text = state.SecondaryLabel;
        var showSecondary = state.SecondaryAction != UpdatePromptAction.None;
        _updateSecondaryButton.Visible = showSecondary;
        if (_updateActions is not null)
        {
            _updateActions.Visible = showPrimary || showSecondary;
        }

        var detailChars = Math.Max(1, state.Detail.Length);
        var detailLines = Math.Clamp((int)Math.Ceiling(detailChars / 52d), 2, 4);
        var detailHeight = detailLines * 15f + 2f;
        _updateDetail.CustomMinimumSize = new Vector2(0, detailHeight);

        var cardHeight = 20f + 14f + 6f + detailHeight;
        if (showProgress)
        {
            cardHeight += 11f;
        }

        if (showPrimary || showSecondary)
        {
            cardHeight += 32f;
        }

        _updateCard.Size = new Vector2(UpdateWidth, cardHeight);
        _updateCard.Position = new Vector2(CanvasWidth - RightMargin - UpdateWidth, 38);
    }

    private void HandleUpdatePrimary() => RunUpdateAction(_updateState.PrimaryAction);

    private void HandleUpdateSecondary() => RunUpdateAction(_updateState.SecondaryAction);

    private void RunUpdateAction(UpdatePromptAction action)
    {
        switch (action)
        {
            case UpdatePromptAction.Check:
                _onCheckUpdates?.Invoke();
                break;
            case UpdatePromptAction.Install:
                _onInstallUpdate?.Invoke();
                break;
            case UpdatePromptAction.OpenRelease:
                _onOpenReleasePage?.Invoke();
                break;
        }
    }

    private Button AddMenuEntry(
        string label,
        string tooltip,
        float x,
        float y,
        float width,
        float height,
        Action onPressed,
        bool primary = false,
        bool danger = false,
        int fontSize = 15)
    {
        var button = HearthlineUi.Button(_palette, _fonts, label, onPressed, primary, danger, fontSize, displayFont: true);
        button.Position = new Vector2(x, y);
        button.Size = new Vector2(width, height);
        button.Alignment = HorizontalAlignment.Left;
        button.ClipText = false;
        button.TooltipText = tooltip;
        StyleMenuEntry(button, primary, danger);
        AddChild(button);
        _navButtons.Add(button);
        return button;
    }

    private void StyleMenuEntry(Button button, bool primary, bool danger)
    {
        var p = _palette;
        var highContrast = p.HighContrast;
        var glass = highContrast
            ? new Color(0f, 0f, 0f, 0.98f)
            : new Color(0.032f, 0.050f, 0.076f, 0.78f);
        var normalFill = primary
            ? (highContrast ? new Color(0.12f, 0.10f, 0.02f, 0.98f) : new Color(0.135f, 0.102f, 0.048f, 0.92f))
            : glass;
        var normalBorder = primary
            ? new Color(p.Gold, highContrast ? 0.95f : 0.88f)
            : danger
                ? new Color(p.Danger, highContrast ? 0.9f : 0.38f)
                : new Color(0.82f, 0.88f, 0.95f, highContrast ? 0.85f : 0.14f);
        var normal = HearthlineUi.PanelStyle(p, normalFill, normalBorder, primary ? 2 : 1, 7);
        var hoverFill = primary
            ? (highContrast ? new Color(0.20f, 0.17f, 0.02f, 1f) : new Color(0.20f, 0.155f, 0.075f, 0.96f))
            : danger
                ? new Color(p.Danger.R * 0.24f, p.Danger.G * 0.24f, p.Danger.B * 0.24f, 0.94f)
                : (highContrast ? new Color(0.18f, 0.16f, 0.0f, 1f) : new Color(0.185f, 0.145f, 0.075f, 0.92f));
        var hover = HearthlineUi.PanelStyle(
            p,
            hoverFill,
            danger ? new Color(p.Danger.Lerp(Colors.White, 0.35f), 0.95f) : p.GoldBright,
            primary ? 2 : 1,
            7);
        var pressedFill = new Color(
            (primary ? p.Gold.R : danger ? p.Danger.R : p.Teal.R) * 0.30f + 0.05f,
            (primary ? p.Gold.G : danger ? p.Danger.G : p.Teal.G) * 0.30f + 0.05f,
            (primary ? p.Gold.B : danger ? p.Danger.B : p.Teal.B) * 0.30f + 0.05f,
            0.98f);
        var pressed = HearthlineUi.PanelStyle(p, pressedFill, p.GoldBright, primary ? 2 : 1, 7);
        var disabled = HearthlineUi.PanelStyle(p, new Color(0.06f, 0.075f, 0.095f, 0.85f), new Color(p.PanelBorder, 0.55f), 1, 7);

        var leftMargin = primary ? 20f : 20f;
        void Tune(StyleBoxFlat style)
        {
            style.ContentMarginLeft = leftMargin;
            style.ContentMarginRight = 16f;
            style.ContentMarginTop = 4f;
            style.ContentMarginBottom = 4f;
        }

        Tune(normal);
        Tune(hover);
        Tune(pressed);
        Tune(disabled);

        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("disabled", disabled);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.AddThemeColorOverride("font_color", danger ? new Color(p.Danger.Lerp(p.Text, 0.35f)) : p.Text);
        button.AddThemeColorOverride("font_hover_color", p.GoldBright);
        button.AddThemeColorOverride("font_pressed_color", p.GoldBright);
        button.AddThemeColorOverride("font_focus_color", p.Text);
    }

    private void ApplyFactionChipStyle(Button button, bool selected, bool committed, Color accent)
    {
        var p = _palette;
        var highContrast = p.HighContrast;
        var glass = highContrast
            ? new Color(0f, 0f, 0f, 0.98f)
            : new Color(0.032f, 0.050f, 0.076f, 0.80f);
        var selectedFill = new Color(
            accent.R * 0.20f + 0.035f,
            accent.G * 0.20f + 0.035f,
            accent.B * 0.20f + 0.045f,
            0.94f);
        var normal = HearthlineUi.PanelStyle(
            p,
            selected ? selectedFill : glass,
            new Color(accent, selected ? 0.95f : committed ? 0.72f : 0.30f),
            selected ? 2 : 1,
            7);
        var hover = HearthlineUi.PanelStyle(
            p,
            selected
                ? selectedFill.Lightened(0.06f)
                : new Color(accent.R * 0.24f + 0.035f, accent.G * 0.24f + 0.035f, accent.B * 0.24f + 0.045f, 0.92f),
            new Color(accent.Lerp(p.GoldBright, 0.35f), 0.95f),
            selected ? 2 : 1,
            7);
        var pressed = HearthlineUi.PanelStyle(p, selectedFill.Lightened(0.12f), p.GoldBright, selected ? 2 : 1, 7);
        var disabled = HearthlineUi.PanelStyle(p, new Color(0.06f, 0.075f, 0.095f, 0.85f), new Color(p.PanelBorder, 0.55f), 1, 7);
        void Zero(StyleBoxFlat style)
        {
            style.ContentMarginLeft = 0f;
            style.ContentMarginRight = 0f;
            style.ContentMarginTop = 0f;
            style.ContentMarginBottom = 0f;
        }

        Zero(normal);
        Zero(hover);
        Zero(pressed);
        Zero(disabled);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("disabled", disabled);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
    }

    private static Color FactionAccent(string id) => id switch
    {
        "earthans" => new Color("E6B85C"),
        "choir" => new Color("7FE0A5"),
        "rorgh" => new Color("FFE29A"),
        "unwritten" => new Color("5AD2E6"),
        _ => new Color("D6DCE2")
    };

    private partial class MainMenuOverlay : Control
    {
        public UiPalette Palette { get; set; } = UiPalette.Create(false);

        public override void _Draw()
        {
            var canvas = Palette.Canvas;
            var gold = Palette.Gold;

            // Cinematic left wash: keeps the wordmark and rail legible without
            // flattening the key art across the rest of the screen.
            const int leftStrips = 72;
            var washWidth = Palette.HighContrast ? 720f : 690f;
            var washPeak = Palette.HighContrast ? 0.94f : 0.88f;
            for (var i = 0; i < leftStrips; i++)
            {
                var t = (i + 0.5f) / leftStrips;
                var alpha = washPeak * MathF.Pow(1f - t, 2.05f);
                DrawRect(
                    new Rect2(i * washWidth / leftStrips, 0, washWidth / leftStrips + 1f, CanvasHeight),
                    new Color(canvas, alpha));
            }

            // Soft top and bottom gradients replace hard HUD bars.
            const int vStrips = 56;
            const float topHeight = 96f;
            for (var i = 0; i < vStrips; i++)
            {
                var t = (i + 0.5f) / vStrips;
                var alpha = 0.52f * MathF.Pow(1f - t, 1.9f);
                DrawRect(
                    new Rect2(0, i * topHeight / vStrips, CanvasWidth, topHeight / vStrips + 1f),
                    new Color(canvas, alpha));
            }

            // Wide ambient floor shade plus a deeper grounding band so the vista
            // dock and footer stay readable over bright key art.
            const float ambientTop = 500f;
            const float ambientHeight = 220f;
            for (var i = 0; i < vStrips; i++)
            {
                var t = (i + 0.5f) / vStrips;
                var alpha = 0.62f * MathF.Pow(t, 1.8f);
                var y = ambientTop + i * ambientHeight / vStrips;
                DrawRect(
                    new Rect2(0, y, CanvasWidth, ambientHeight / vStrips + 1f),
                    new Color(canvas, alpha));
            }

            const float groundHeight = 112f;
            for (var i = 0; i < vStrips; i++)
            {
                var t = (i + 0.5f) / vStrips;
                var alpha = 0.82f * MathF.Pow(t, 1.35f);
                var y = CanvasHeight - groundHeight + i * groundHeight / vStrips;
                DrawRect(
                    new Rect2(0, y, CanvasWidth, groundHeight / vStrips + 1f),
                    new Color(canvas, alpha));
            }

            // Fine frame and brand ornaments.
            DrawLine(new Vector2(0, 0.5f), new Vector2(CanvasWidth, 0.5f), new Color(gold, 0.24f), 1f);
            DrawColoredPolygon(
                new[]
                {
                    new Vector2(64, 42.5f),
                    new Vector2(68, 46.5f),
                    new Vector2(64, 50.5f),
                    new Vector2(60, 46.5f)
                },
                new Color(gold, 0.95f));

            // Rule beneath the wordmark.
            DrawLine(new Vector2(MenuLeft, 195), new Vector2(MenuLeft + MenuWidth, 195), new Color(gold, 0.20f), 1f);
            DrawLine(new Vector2(MenuLeft, 195), new Vector2(MenuLeft + 56f, 195), new Color(Palette.GoldBright, 0.9f), 1.6f);
            DrawColoredPolygon(
                new[]
                {
                    new Vector2(MenuLeft + 64f, 191.5f),
                    new Vector2(MenuLeft + 68f, 195f),
                    new Vector2(MenuLeft + 64f, 198.5f),
                    new Vector2(MenuLeft + 60f, 195f)
                },
                new Color(gold, 0.65f));

            // Hairline between the primary actions and the library group.
            DrawLine(new Vector2(MenuLeft, 386), new Vector2(MenuLeft + MenuWidth, 386), new Color(gold, 0.16f), 1f);

            // Footer rule.
            DrawLine(new Vector2(MenuLeft, 668), new Vector2(CanvasWidth - RightMargin, 668), new Color(Palette.Text, 0.10f), 1f);
        }
    }

    private partial class MenuChevron : Control
    {
        public Color Color { get; set; } = Colors.White;

        public override void _Draw()
        {
            DrawPolyline(
                new[] { new Vector2(1, 1), new Vector2(6, 7), new Vector2(1, 13) },
                Color,
                1.8f,
                antialiased: true);
        }
    }

    private partial class MenuStatusDot : Control
    {
        private Color _color = Colors.White;

        public Color Color
        {
            get => _color;
            set
            {
                _color = value;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            DrawCircle(new Vector2(Size.X * 0.5f, Size.Y * 0.5f), MathF.Min(Size.X, Size.Y) * 0.5f, Color);
        }
    }
}
