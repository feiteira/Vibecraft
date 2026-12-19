using Godot;

namespace Vibecraft.Client.UI;

public partial class MainMenuView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Func<string, Texture2D?> _textureLookup = _ => null;
    private Action? _onCampaign;
    private Action? _onSkirmish;
    private Action? _onMultiplayer;
    private Action? _onLoadGame;
    private Action? _onReplays;
    private Action? _onTutorial;
    private Action? _onSettings;
    private Action? _onQuit;
    private Action<string>? _onFactionPreview;
    private TextureRect? _background;
    private Control? _overlay;
    private Label? _campaignButtonLabel;
    private Label? _campaignSubLabel;
    private readonly Dictionary<string, Button> _factionButtons = new(StringComparer.OrdinalIgnoreCase);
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
        Action<string> onFactionPreview)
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
        Build();
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built)
        {
            HearthlineUi.ClearChildren(this);
            _factionButtons.Clear();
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
                ? $"Continue: {completed}/{total} missions completed"
                : "Hearthline story arc";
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

        foreach (var (id, button) in _factionButtons)
        {
            var selected = string.Equals(id, displayed, StringComparison.OrdinalIgnoreCase);
            var committed = string.Equals(id, _selectedFaction, StringComparison.OrdinalIgnoreCase);
            var accent = FactionAccent(id);
            var style = HearthlineUi.PanelStyle(
                _palette,
                selected ? new Color(accent.R * 0.25f, accent.G * 0.25f, accent.B * 0.25f, 0.96f) : new Color(0.05f, 0.08f, 0.115f, 0.86f),
                new Color(accent, selected ? 1f : committed ? 0.80f : 0.55f),
                selected ? 2 : 1,
                6);
            style.ContentMarginLeft = 6f;
            style.ContentMarginRight = 6f;
            style.ContentMarginTop = 4f;
            style.ContentMarginBottom = 4f;
            button.AddThemeStyleboxOverride("normal", style);
            var hover = HearthlineUi.PanelStyle(_palette, new Color(accent.R * 0.32f, accent.G * 0.32f, accent.B * 0.32f, 0.98f), _palette.GoldBright, selected ? 2 : 1, 6);
            hover.ContentMarginLeft = 6f;
            hover.ContentMarginRight = 6f;
            hover.ContentMarginTop = 4f;
            hover.ContentMarginBottom = 4f;
            button.AddThemeStyleboxOverride("hover", hover);
        }
    }

    private void Build()
    {
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        _background = HearthlineUi.TextureRectFull(
            _textureLookup($"keyart_bg_{_selectedFaction}") ?? _textureLookup("keyart_bg_hearthline_default"),
            1280,
            720);
        AddChild(_background);

        // Soft gradient overlay + dark top/bottom bars ensure text legibility over the key art.
        AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.62f), 0, 0, 1280, 74));
        AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.72f), 0, 632, 1280, 88));
        _overlay = new MainMenuOverlay { Palette = _palette, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_overlay);

        // Wordmark.
        var kicker = HearthlineUi.Label(_palette, _fonts, "THE HEARTHLINE", 13, _palette.Gold, mono: true);
        kicker.Position = new Vector2(56, 76);
        AddChild(kicker);
        var title = HearthlineUi.Label(_palette, _fonts, "VIBECRAFT", 58, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(50, 92);
        title.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.65f));
        title.AddThemeConstantOverride("shadow_offset_x", 2);
        title.AddThemeConstantOverride("shadow_offset_y", 3);
        title.AddThemeConstantOverride("shadow_outline_size", 8);
        AddChild(title);
        var subtitle = HearthlineUi.Label(_palette, _fonts, "A mythic real-time strategy of soil, starlight, and the Long Garden", 13, _palette.Muted, wrap: true);
        subtitle.Position = new Vector2(56, 164);
        subtitle.Size = new Vector2(372, 42);
        AddChild(subtitle);
        AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.65f), 56, 214, 330, 1.5f));

        // Navigation rail.
        AddNavButton("CAMPAIGN", 220, 330, () => _onCampaign?.Invoke(), primary: true, height: 40);
        _campaignSubLabel = HearthlineUi.Label(_palette, _fonts, "Hearthline story arc", 11, _palette.Muted);
        _campaignSubLabel.Position = new Vector2(70, 262);
        AddChild(_campaignSubLabel);
        AddNavButton("SKIRMISH", 278, 330, () => _onSkirmish?.Invoke(), height: 40);
        var skirmishSub = HearthlineUi.Label(_palette, _fonts, "1v1 · 1vN · FFA up to 9 slots · AI vs AI · Experiment", 11, _palette.Muted);
        skirmishSub.Position = new Vector2(70, 320);
        AddChild(skirmishSub);
        AddNavButton("MULTIPLAYER", 336, 330, () => _onMultiplayer?.Invoke(), height: 40);
        var multiplayerSub = HearthlineUi.Label(_palette, _fonts, "Online PvP · Co-op PvE (up to 8p) · 2P Story Campaign", 10, _palette.Muted);
        multiplayerSub.Position = new Vector2(70, 378);
        multiplayerSub.Size = new Vector2(360, 30);
        AddChild(multiplayerSub);
        AddNavButton("LOAD GAME", 396, 330, () => _onLoadGame?.Invoke(), height: 38);
        var loadSub = HearthlineUi.Label(_palette, _fonts, "Resume a saved skirmish or campaign battle", 11, _palette.Muted);
        loadSub.Position = new Vector2(70, 436);
        AddChild(loadSub);
        AddNavButton("REPLAYS", 452, 330, () => _onReplays?.Invoke(), height: 36);
        AddNavButton("HELP & CODEX", 492, 330, () => _onTutorial?.Invoke(), height: 38);
        var codexSub = HearthlineUi.Label(_palette, _fonts, "Guided tech trees · 3D units · Buildings · Upgrades · Lore", 11, _palette.Muted);
        codexSub.Position = new Vector2(70, 532);
        AddChild(codexSub);
        AddNavButton("SETTINGS & HOTKEYS", 548, 330, () => _onSettings?.Invoke(), height: 36);
        AddNavButton("QUIT", 588, 220, () => _onQuit?.Invoke(), danger: true, height: 36);

        // Faction preview strip.
        var stripTitle = HearthlineUi.Label(_palette, _fonts, "PREVIEW FACTION VISTA", 11, _palette.Gold, mono: true);
        stripTitle.Position = new Vector2(806, 602);
        AddChild(stripTitle);
        var strip = new HBoxContainer
        {
            Position = new Vector2(806, 622),
            Size = new Vector2(452, 54)
        };
        strip.AddThemeConstantOverride("separation", 6);
        AddChild(strip);
        foreach (var (id, label, accent) in new[]
                 {
                     ("earthans", "EARTHANS\nMemory", _palette.Gold),
                     ("choir", "CHOIR\nSuccession", _palette.Jade),
                     ("rorgh", "RORGH\nCommunion", _palette.Lumen),
                     ("unwritten", "UNWRITTEN\nPossibility", _palette.Teal)
                 })
        {
            var button = HearthlineUi.Button(_palette, _fonts, label, () =>
            {
                ShowFaction(id);
                _onFactionPreview?.Invoke(id);
            }, fontSize: 10);
            button.CustomMinimumSize = new Vector2(108, 54);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.TooltipText = $"Preview {id} key art";
            var fid = id;
            button.MouseEntered += () => PreviewFaction(fid);
            button.MouseExited += () =>
            {
                if (_hoveredFaction == fid)
                {
                    ClearPreview();
                }
            };
            strip.AddChild(button);
            _factionButtons[id] = button;
        }

        var footer = HearthlineUi.Label(_palette, _fonts, "v0.1.1  ·  Local & Online PvP/PvE (up to 8 players)  ·  4 Races  ·  31 Missions", 11, _palette.Muted, mono: true);
        footer.Position = new Vector2(56, 686);
        AddChild(footer);
        var audio = HearthlineUi.Label(_palette, _fonts, "AUDIO ON", 11, _palette.Jade, mono: true);
        audio.Position = new Vector2(1168, 690);
        AddChild(audio);

        ShowFaction(_selectedFaction);
        SetCampaignProgress(_campaignCompleted, _campaignTotal);
    }

    private Button AddNavButton(string label, float y, float width, Action onPressed, bool primary = false, bool danger = false, float height = 44f)
    {
        var button = HearthlineUi.Button(_palette, _fonts, label, onPressed, primary, danger, 17, displayFont: true);
        button.Position = new Vector2(56, y);
        button.Size = new Vector2(width, height);
        button.Alignment = HorizontalAlignment.Left;
        AddChild(button);
        _navButtons.Add(button);
        return button;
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
            // Smooth left-to-right gradient shade over the key art.
            const int strips = 64;
            const float gradientWidth = 760f;
            for (var i = 0; i < strips; i++)
            {
                var t = i / (float)(strips - 1);
                var alpha = 0.86f * MathF.Pow(1f - t, 2.1f);
                DrawRect(new Rect2(i * gradientWidth / strips, 0, gradientWidth / strips + 1f, 720f), new Color(Palette.Canvas, alpha));
            }

            // Faint astrolabe arc motif behind the title/rail.
            var center = new Vector2(300, 640);
            DrawArc(center, 290, MathF.PI * 1.08f, MathF.PI * 1.82f, 48, new Color(Palette.Gold, 0.18f), 1.5f);
            DrawArc(center, 226, MathF.PI * 1.12f, MathF.PI * 1.78f, 44, new Color(Palette.Teal, 0.12f), 1.2f);
            DrawArc(center, 164, MathF.PI * 1.15f, MathF.PI * 1.74f, 38, new Color(Palette.Gold, 0.10f), 1f);
            DrawLine(new Vector2(0, 632), new Vector2(1280, 632), new Color(Palette.Gold, 0.28f), 1f);
            DrawLine(new Vector2(0, 0), new Vector2(1280, 0), new Color(Palette.Gold, 0.35f), 2f);
        }
    }
}
