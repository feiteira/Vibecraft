using Godot;
using Vibecraft.Sim.Match;

namespace Vibecraft.Client.UI;

public sealed record CommandDeckCastMember(string Id, string DisplayName, string PortraitId, string Role);

/// <summary>
/// Between-mission Command Deck for all four races: atmospheric keyart stage,
/// cast lounge (choice-reactive intermissions), re-specpable campaign-only
/// Register Doctrines, live 3D CodexModelPreview showcase, Curator's Trials
/// toggle strip and 1-click launch CTA.
/// </summary>
public partial class CommandDeckView : Control
{
    private static readonly Dictionary<string, (string DeckTitle, string Epithet, string KeyartId, CommandDeckCastMember[] Cast)> RaceDecks =
        new(StringComparer.Ordinal)
        {
            ["earthans"] = (
                "THE CHANCERY DECK",
                "Earthans · Memory · Aboard the River of Stars",
                "keyart_bg_earthans",
                new[]
                {
                    new CommandDeckCastMember("chancellor_wen_sora", "Chancellor Wen Sora", "chancellor_wen_sora", "Chancellor of the Concord"),
                    new CommandDeckCastMember("general_han_rui", "General Han Rui", "general_han_rui", "General of the Landing"),
                    new CommandDeckCastMember("archivist_ye", "Archivist Ye", "archivist_ye", "Keeper of the Memory Vault")
                }),
            ["choir"] = (
                "THE HEARTGROVE CANOPY",
                "Choir · Succession · First Heartgrove",
                "keyart_bg_choir",
                new[]
                {
                    new CommandDeckCastMember("sable_of_nine_flights", "Sable-of-Nine-Flights", "sable_of_nine_flights", "Wing-Leader of Nine Flights"),
                    new CommandDeckCastMember("mother_thistle", "Mother Thistle", "mother_thistle", "Matriarch of the Grove"),
                    new CommandDeckCastMember("the_understory", "the Understory", "the_understory", "Voice of the Listening Roots")
                }),
            ["rorgh"] = (
                "THE CHORUS SANCTUM",
                "Rorgh · Communion · The Mercy of Tides",
                "keyart_bg_rorgh",
                new[]
                {
                    new CommandDeckCastMember("the_first_voice", "the First Voice", "the_first_voice", "Voice of the Communion"),
                    new CommandDeckCastMember("cantor_ilun", "Cantor Ilun", "cantor_ilun", "Cantor of Consent"),
                    new CommandDeckCastMember("the_overchorus", "the Overchorus", "the_overchorus", "Envoy of the Overchorus")
                }),
            ["unwritten"] = (
                "THE DRAFTING MARGIN",
                "Unwritten · Possibility · The Margin Between",
                "keyart_bg_unwritten",
                new[]
                {
                    new CommandDeckCastMember("quill", "Quill", "quill", "Skirmisher and First Drafter"),
                    new CommandDeckCastMember("the_draughtsman", "the Draughtsman", "the_draughtsman", "Framer of the Margin"),
                    new CommandDeckCastMember("the_redactor", "the Redactor", "the_redactor", "Voice of Erasure Drafts")
                })
        };

    private static readonly string[] RaceOrder = { "earthans", "choir", "rorgh", "unwritten" };

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private string _assetsRoot = string.Empty;
    private CampaignCatalog? _catalog;
    private MatchCatalog? _matchCatalog;
    private Func<CampaignProgress> _getProgress = () => new CampaignProgress();
    private Func<int> _getMissionIndex = () => 0;
    private Action<int> _startMission = _ => { };
    private Action _onBack = () => { };
    private Func<string, Texture2D?> _keyartLookup = _ => null;
    private Func<string, Texture2D?> _portraitLookup = _ => null;
    private Action<string> _markIntermissionSeen = _ => { };
    private Action<string, string> _selectDoctrineOption = (_, _) => { };
    private Func<string, bool> _isTrialActive = _ => false;
    private Action<string, bool> _setTrialActive = (_, _) => { };
    private Func<string> _getInvertedRace = () => string.Empty;
    private Action<string> _setInvertedRace = _ => { };
    private Func<string, string?>? _resolveSpeakerPortraitId;
    private Func<CampaignLocalization?>? _getLocalization;
    private Control? _dynamicRoot;
    private CodexModelPreview? _modelPreview;
    private string _selectedCastId = string.Empty;
    private string _selectedIntermissionId = string.Empty;
    private bool _built;

    public bool DebugUnlockTrials { get; set; }
    public int ButtonCount { get; private set; }
    public string CurrentRaceId { get; private set; } = "earthans";
    public string CurrentDeckTitle { get; private set; } = string.Empty;
    public int CastCardCount { get; private set; }
    public int AvailableIntermissionsCount { get; private set; }
    public int ConversationLineCount { get; private set; }
    public string LastOpenedConversationId { get; private set; } = string.Empty;
    public int DoctrineOptionsRendered { get; private set; }
    public int SelectedDoctrineCount { get; private set; }
    public int TrialToggleCount { get; private set; }
    public bool TrialsUnlocked { get; private set; }
    public bool HasKeyart { get; private set; }
    public bool ModelPreviewVisible => _modelPreview?.Visible == true;
    public string? PreviewedModelId => _modelPreview?.CurrentModelId;
    public string LaunchLabel { get; private set; } = string.Empty;
    public string InvertedRegisterRace { get; private set; } = string.Empty;
    public int ActiveTrialCount { get; private set; }

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        string assetsRoot,
        CampaignCatalog catalog,
        MatchCatalog matchCatalog,
        Func<CampaignProgress> getProgress,
        Func<int> getMissionIndex,
        Action<int> startMission,
        Action onBack,
        Func<string, Texture2D?> keyartLookup,
        Func<string, Texture2D?> portraitLookup,
        Action<string> markIntermissionSeen,
        Action<string, string> selectDoctrineOption,
        Func<string, bool> isTrialActive,
        Action<string, bool> setTrialActive,
        Func<string> getInvertedRace,
        Action<string> setInvertedRace,
        Func<string, string?>? resolveSpeakerPortraitId = null,
        Func<CampaignLocalization?>? getLocalization = null)
    {
        _palette = palette;
        _fonts = fonts;
        _assetsRoot = assetsRoot;
        _catalog = catalog;
        _matchCatalog = matchCatalog;
        _getProgress = getProgress;
        _getMissionIndex = getMissionIndex;
        _startMission = startMission;
        _onBack = onBack;
        _keyartLookup = keyartLookup;
        _portraitLookup = portraitLookup;
        _markIntermissionSeen = markIntermissionSeen;
        _selectDoctrineOption = selectDoctrineOption;
        _isTrialActive = isTrialActive;
        _setTrialActive = setTrialActive;
        _getInvertedRace = getInvertedRace;
        _setInvertedRace = setInvertedRace;
        _resolveSpeakerPortraitId = resolveSpeakerPortraitId;
        _getLocalization = getLocalization;
        _selectedCastId = string.Empty;
        _selectedIntermissionId = string.Empty;
        LastOpenedConversationId = string.Empty;
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        if (_dynamicRoot is null)
        {
            _dynamicRoot = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Stop };
            AddChild(_dynamicRoot);
        }

        if (_modelPreview is null)
        {
            _modelPreview = new CodexModelPreview
            {
                Position = new Vector2(946, 126),
                Size = new Vector2(292, 246)
            };
            AddChild(_modelPreview);
            _modelPreview.Configure(assetsRoot, palette);
            _modelPreview.Visible = false;
        }
        else
        {
            _modelPreview.ApplyPalette(palette);
        }
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        _modelPreview?.ApplyPalette(palette);
        if (_built)
        {
            Refresh();
        }
    }

    private Button TrackButton(string text, Action onPressed, bool primary = false, bool selected = false, int fontSize = 11, bool display = false)
    {
        ButtonCount++;
        return HearthlineUi.Button(_palette, _fonts, text, onPressed, primary, false, fontSize, display, selected);
    }

    public void Refresh()
    {
        if (!_built || _dynamicRoot is null || _catalog is null || _matchCatalog is null || _catalog.Missions.Count == 0)
        {
            return;
        }

        ButtonCount = 0;
        CastCardCount = 0;
        AvailableIntermissionsCount = 0;
        ConversationLineCount = 0;
        DoctrineOptionsRendered = 0;
        SelectedDoctrineCount = 0;
        TrialToggleCount = 0;
        HasKeyart = false;
        HearthlineUi.ClearChildren(_dynamicRoot);

        var progress = _getProgress() ?? new CampaignProgress();
        var missionIndex = Math.Clamp(_getMissionIndex(), 0, _catalog.Missions.Count - 1);
        var mission = _catalog.Missions[missionIndex];
        var raceId = RaceDecks.ContainsKey(mission.RaceId) ? mission.RaceId : "earthans";
        CurrentRaceId = raceId;
        var deck = RaceDecks[raceId];
        CurrentDeckTitle = deck.DeckTitle;
        var accent = RaceAccent(raceId);

        var keyart = _keyartLookup(deck.KeyartId) ?? _keyartLookup("keyart_bg_hearthline_default");
        HasKeyart = keyart is not null;
        var keyartRect = HearthlineUi.TextureRectFull(keyart, 1280, 720);
        _dynamicRoot.AddChild(keyartRect);
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.72f), 0, 0, 1280, 720));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.88f), 0, 0, 1280, 78));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(accent, 0.75f), 0, 76, 1280, 2));

        // Header.
        var back = TrackButton("← CAMPAIGN HUB", () => _onBack(), fontSize: 11, display: true);
        back.Position = new Vector2(28, 20);
        back.Size = new Vector2(162, 36);
        _dynamicRoot.AddChild(back);
        var title = HearthlineUi.Label(_palette, _fonts, deck.DeckTitle, 24, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(206, 16);
        _dynamicRoot.AddChild(title);
        var subtitle = HearthlineUi.Label(_palette, _fonts, deck.Epithet, 11, accent, mono: true);
        subtitle.Position = new Vector2(208, 46);
        _dynamicRoot.AddChild(subtitle);
        var trialBadge = HearthlineUi.Label(_palette, _fonts,
            progress.CompletedTrials.Count > 0
                ? $"Curator's Trials cleared: {progress.CompletedTrials.Count}/4"
                : "Curator's Trials — optional deterministic challenges",
            10, _palette.Muted, mono: true);
        trialBadge.Position = new Vector2(900, 28);
        _dynamicRoot.AddChild(trialBadge);

        // Left: Cast Lounge.
        var lounge = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.88f), new Color(accent, 0.55f), 1, 8);
        lounge.Position = new Vector2(28, 88);
        lounge.Size = new Vector2(356, 244);
        _dynamicRoot.AddChild(lounge);
        var loungeBox = new VBoxContainer();
        loungeBox.AddThemeConstantOverride("separation", 6);
        lounge.AddChild(loungeBox);
        loungeBox.AddChild(HearthlineUi.Label(_palette, _fonts, "CAST LOUNGE", 11, _palette.Gold, mono: true));
        var castRow = new HBoxContainer();
        castRow.AddThemeConstantOverride("separation", 8);
        loungeBox.AddChild(castRow);
        var availableIntermissions = BuildAvailableIntermissions(progress, raceId);
        AvailableIntermissionsCount = availableIntermissions.Count;
        if (string.IsNullOrEmpty(_selectedCastId))
        {
            _selectedCastId = deck.Cast[0].Id;
        }

        foreach (var cast in deck.Cast)
        {
            var selected = string.Equals(_selectedCastId, cast.Id, StringComparison.Ordinal);
            var card = new Button
            {
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                ClipContents = true,
                CustomMinimumSize = new Vector2(106, 126),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            ButtonCount++;
            card.AddThemeStyleboxOverride("normal", HearthlineUi.PanelStyle(_palette,
                selected ? new Color(accent.R * 0.24f, accent.G * 0.24f, accent.B * 0.24f, 0.96f) : new Color(0.06f, 0.09f, 0.125f, 0.95f),
                selected ? _palette.GoldBright : new Color(accent, 0.45f), selected ? 2 : 1, 6));
            card.AddThemeStyleboxOverride("hover", HearthlineUi.PanelStyle(_palette,
                new Color(accent.R * 0.30f, accent.G * 0.30f, accent.B * 0.30f, 0.98f), _palette.GoldBright, 2, 6));
            card.AddThemeStyleboxOverride("pressed", HearthlineUi.PanelStyle(_palette,
                new Color(accent.R * 0.36f, accent.G * 0.36f, accent.B * 0.36f, 1f), _palette.GoldBright, 2, 6));
            card.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            card.Pressed += () => SelectCast(cast.Id);
            castRow.AddChild(card);

            var portrait = _portraitLookup(cast.PortraitId);
            var portraitRect = new TextureRect
            {
                Texture = portrait,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Position = new Vector2(19, 8),
                Size = new Vector2(68, 68),
                MouseFilter = MouseFilterEnum.Ignore
            };
            card.AddChild(portraitRect);
            var name = HearthlineUi.Label(_palette, _fonts, cast.DisplayName, 9, selected ? _palette.GoldBright : _palette.Text, wrap: true);
            name.Position = new Vector2(4, 80);
            name.Size = new Vector2(98, 24);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            card.AddChild(name);
            var role = HearthlineUi.Label(_palette, _fonts, cast.Role, 8, _palette.Muted, mono: true, wrap: true);
            role.Position = new Vector2(4, 104);
            role.Size = new Vector2(98, 18);
            role.HorizontalAlignment = HorizontalAlignment.Center;
            card.AddChild(role);
            CastCardCount++;
        }

        if (availableIntermissions.Count == 0)
        {
            loungeBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                "No new deck conversations yet — complete missions or shape the Hearthline Ledger.",
                10, _palette.Muted, wrap: true));
        }
        else
        {
            var intermissionRow = new HBoxContainer();
            intermissionRow.AddThemeConstantOverride("separation", 5);
            loungeBox.AddChild(intermissionRow);
            foreach (var intermission in availableIntermissions.Take(2))
            {
                var seen = progress.SeenIntermissions.Contains(intermission.Id);
                var selected = string.Equals(_selectedIntermissionId, intermission.Id, StringComparison.Ordinal);
                var button = TrackButton(
                    $"{(seen ? "✓ " : "")}{ShortTitle(intermission.Title)}",
                    () => OpenIntermission(intermission.Id),
                    selected: selected,
                    fontSize: 9);
                button.CustomMinimumSize = new Vector2(0, 30);
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                button.TooltipText = intermission.Title;
                intermissionRow.AddChild(button);
            }
        }

        if (string.IsNullOrEmpty(_selectedIntermissionId) && availableIntermissions.Count > 0)
        {
            var first = availableIntermissions[0];
            _selectedIntermissionId = first.Id;
            LastOpenedConversationId = first.Id;
            _markIntermissionSeen(first.Id);
        }

        // Left below: conversation transcript.
        var convoPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.90f), new Color(_palette.Teal, 0.45f), 1, 8);
        convoPanel.Position = new Vector2(28, 340);
        convoPanel.Size = new Vector2(356, 232);
        _dynamicRoot.AddChild(convoPanel);
        var convoBox = new VBoxContainer();
        convoBox.AddThemeConstantOverride("separation", 5);
        convoPanel.AddChild(convoBox);
        convoBox.AddChild(HearthlineUi.Label(_palette, _fonts, "DECK CONVERSATION", 10, _palette.Gold, mono: true));
        var selectedIntermission = availableIntermissions.FirstOrDefault(item =>
            string.Equals(item.Id, _selectedIntermissionId, StringComparison.Ordinal));
        if (selectedIntermission is not null)
        {
            convoBox.AddChild(HearthlineUi.Label(_palette, _fonts, selectedIntermission.Title, 12, accent, wrap: true));
            var scroll = new ScrollContainer
            {
                SizeFlagsVertical = SizeFlags.ExpandFill,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            convoBox.AddChild(scroll);
            var linesBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            linesBox.AddThemeConstantOverride("separation", 4);
            scroll.AddChild(linesBox);
            var lines = BuildConversationLines(selectedIntermission);
            ConversationLineCount = lines.Count;
            if (lines.Count == 0)
            {
                linesBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                    "The deck is quiet. No transcript was authored for this intermission.",
                    10, _palette.Muted, wrap: true));
            }
            else
            {
                foreach (var (speaker, text) in lines)
                {
                    var lineLabel = HearthlineUi.Label(_palette, _fonts, $"{speaker}: {text}", 10, _palette.Text, wrap: true);
                    linesBox.AddChild(lineLabel);
                }
            }
        }
        else
        {
            var selectedCast = deck.Cast.FirstOrDefault(cast => cast.Id == _selectedCastId);
            convoBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                selectedCast is not null ? selectedCast.DisplayName : "Cast Lounge", 12, accent, wrap: true));
            convoBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                "Select a cast member to open an available conversation. Conversations react to completed missions and Hearthline Ledger choices.",
                10, _palette.Muted, wrap: true));
        }

        // Center: Register Doctrine Armory.
        var armory = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.90f), new Color(_palette.Gold, 0.55f), 1, 8);
        armory.Position = new Vector2(396, 88);
        armory.Size = new Vector2(524, 404);
        _dynamicRoot.AddChild(armory);
        var armoryBox = new VBoxContainer();
        armoryBox.AddThemeConstantOverride("separation", 5);
        armory.AddChild(armoryBox);
        var armoryHeader = new HBoxContainer();
        armoryHeader.AddThemeConstantOverride("separation", 8);
        armoryBox.AddChild(armoryHeader);
        armoryHeader.AddChild(HearthlineUi.Label(_palette, _fonts, "REGISTER DOCTRINE ARMORY", 11, _palette.Gold, mono: true));
        var campaignOnly = HearthlineUi.Label(_palette, _fonts, "CAMPAIGN ONLY — DISABLED IN SKIRMISH", 9, _palette.Jade, mono: true);
        armoryHeader.AddChild(campaignOnly);
        var bonusCount = progress.BonusObjectiveCount(_catalog, raceId);
        armoryBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            $"Earned bonus objectives: {bonusCount}/3 · Re-spec freely before launch · selections persist in CampaignProgress v2",
            9, _palette.Muted, mono: true, wrap: true));

        var doctrines = _catalog.Doctrines
            .Where(doctrine => string.Equals(doctrine.RaceId, raceId, StringComparison.Ordinal))
            .OrderBy(doctrine => doctrine.Tier)
            .ThenBy(doctrine => doctrine.Id, StringComparer.Ordinal)
            .ToArray();
        if (doctrines.Length == 0)
        {
            doctrines = CampaignDoctrineModifiers.GetBuiltInDoctrines(raceId).ToArray();
        }

        progress.SelectedDoctrines.TryGetValue(raceId, out var selectedOptions);
        selectedOptions ??= Array.Empty<string>();
        SelectedDoctrineCount = selectedOptions.Count(option => !string.IsNullOrWhiteSpace(option));

        foreach (var doctrine in doctrines)
        {
            var unlocked = CampaignDoctrineModifiers.IsDoctrineTierUnlocked(progress, _catalog, raceId, doctrine.Tier);
            var tierHeader = new HBoxContainer();
            tierHeader.AddThemeConstantOverride("separation", 8);
            armoryBox.AddChild(tierHeader);
            tierHeader.AddChild(HearthlineUi.Label(_palette, _fonts,
                $"TIER {doctrine.Tier} · {doctrine.Name}", 10,
                unlocked ? _palette.GoldBright : _palette.Muted, mono: true, wrap: true));
            if (!unlocked)
            {
                tierHeader.AddChild(HearthlineUi.Label(_palette, _fonts,
                    $"LOCKED — needs {doctrine.Tier} bonus objective(s)", 9, _palette.Muted, mono: true));
            }

            var optionRow = new HBoxContainer();
            optionRow.AddThemeConstantOverride("separation", 8);
            armoryBox.AddChild(optionRow);
            foreach (var option in doctrine.OptionList)
            {
                var selected = selectedOptions.Contains(option.Id, StringComparer.Ordinal);
                var button = TrackButton(
                    $"{option.Name}\n{option.Description}",
                    () =>
                    {
                        _selectDoctrineOption(raceId, option.Id);
                        Refresh();
                    },
                    selected: selected && unlocked,
                    fontSize: 10);
                button.Disabled = !unlocked;
                button.CustomMinimumSize = new Vector2(242, 58);
                button.Alignment = HorizontalAlignment.Left;
                button.TooltipText = option.Description;
                optionRow.AddChild(button);
                DoctrineOptionsRendered++;
            }
        }

        // Center below: Curator's Trials toggle strip.
        var trialsPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.90f), new Color(_palette.Plum, 0.55f), 1, 8);
        trialsPanel.Position = new Vector2(396, 502);
        trialsPanel.Size = new Vector2(524, 146);
        _dynamicRoot.AddChild(trialsPanel);
        var trialsBox = new VBoxContainer();
        trialsBox.AddThemeConstantOverride("separation", 5);
        trialsPanel.AddChild(trialsBox);
        TrialsUnlocked = DebugUnlockTrials || progress.IsAnyRaceArcCompleted();
        var trialsHeader = new HBoxContainer();
        trialsHeader.AddThemeConstantOverride("separation", 8);
        trialsBox.AddChild(trialsHeader);
        trialsHeader.AddChild(HearthlineUi.Label(_palette, _fonts, "CURATOR'S TRIALS", 10, _palette.Gold, mono: true));
        trialsHeader.AddChild(HearthlineUi.Label(_palette, _fonts,
            TrialsUnlocked ? "UNLOCKED — toggle 1+ mutators" : "LOCKED — complete any race arc (xx.06)",
            9, TrialsUnlocked ? _palette.Jade : _palette.Muted, mono: true));
        var trials = _catalog.Trials.Count > 0 ? _catalog.Trials : CuratorsTrialRuntime.BuiltInTrials;
        var trialRow = new HBoxContainer();
        trialRow.AddThemeConstantOverride("separation", 6);
        trialsBox.AddChild(trialRow);
        ActiveTrialCount = 0;
        foreach (var trial in trials)
        {
            var active = _isTrialActive(trial.Id);
            if (active)
            {
                ActiveTrialCount++;
            }

            var cleared = progress.CompletedTrials.Contains(trial.Id);
            var button = TrackButton(
                $"{(cleared ? "✓ " : "")}{trial.Name}",
                () =>
                {
                    if (!TrialsUnlocked)
                    {
                        return;
                    }

                    _setTrialActive(trial.Id, !_isTrialActive(trial.Id));
                    Refresh();
                },
                selected: active,
                fontSize: 9);
            button.Disabled = !TrialsUnlocked;
            button.CustomMinimumSize = new Vector2(122, 34);
            button.TooltipText = trial.Description;
            trialRow.AddChild(button);
            TrialToggleCount++;
        }

        var invertedRow = new HBoxContainer();
        invertedRow.AddThemeConstantOverride("separation", 5);
        trialsBox.AddChild(invertedRow);
        invertedRow.AddChild(HearthlineUi.Label(_palette, _fonts, "INVERTED REGISTER:", 9, _palette.Muted, mono: true));
        InvertedRegisterRace = _getInvertedRace();
        foreach (var race in RaceOrder)
        {
            var selected = string.Equals(InvertedRegisterRace, race, StringComparison.Ordinal);
            var button = TrackButton(
                RaceName(race).ToUpperInvariant(),
                () =>
                {
                    _setInvertedRace(race);
                    Refresh();
                },
                selected: selected,
                fontSize: 8);
            button.CustomMinimumSize = new Vector2(94, 26);
            button.Disabled = !TrialsUnlocked;
            invertedRow.AddChild(button);
        }

        // Right: live 3D model preview stage.
        var previewPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.88f), new Color(accent, 0.55f), 1, 8);
        previewPanel.Position = new Vector2(932, 88);
        previewPanel.Size = new Vector2(320, 310);
        _dynamicRoot.AddChild(previewPanel);
        var previewHeader = HearthlineUi.Label(_palette, _fonts, "LIVE 3D UNIT SHOWCASE", 10, _palette.Gold, mono: true);
        previewHeader.Position = new Vector2(946, 100);
        _dynamicRoot.AddChild(previewHeader);

        // Right below: keyart stage info and launch CTA.
        var stagePanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.90f), new Color(_palette.Teal, 0.45f), 1, 8);
        stagePanel.Position = new Vector2(932, 410);
        stagePanel.Size = new Vector2(320, 108);
        _dynamicRoot.AddChild(stagePanel);
        var stageBox = new VBoxContainer();
        stageBox.AddThemeConstantOverride("separation", 4);
        stagePanel.AddChild(stageBox);
        stageBox.AddChild(HearthlineUi.Label(_palette, _fonts, "NEXT DEPLOYMENT", 10, _palette.Gold, mono: true));
        stageBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            $"{mission.Name}\n{mission.ActLabel ?? "Campaign"} · {RaceName(raceId)}", 12, _palette.Text, wrap: true));
        stageBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            "1-click launch preserves Next Mission flow; adjust doctrines/trials here first.",
            9, _palette.Muted, wrap: true));

        // Launch + back footer across center/right.
        var launchIndex = ResolveLaunchIndex(progress, missionIndex, raceId);
        var launchMission = _catalog.Missions[Math.Clamp(launchIndex, 0, _catalog.Missions.Count - 1)];
        LaunchLabel = $"LAUNCH NEXT MISSION — {launchMission.Name}";
        var launch = TrackButton(
            LaunchLabel,
            () => _startMission(launchIndex),
            primary: true,
            fontSize: 14,
            display: true);
        launch.Position = new Vector2(396, 660);
        launch.Size = new Vector2(660, 44);
        _dynamicRoot.AddChild(launch);

        var backBottom = TrackButton("BACK TO CAMPAIGN HUB", () => _onBack(), fontSize: 11, display: true);
        backBottom.Position = new Vector2(1070, 660);
        backBottom.Size = new Vector2(182, 44);
        _dynamicRoot.AddChild(backBottom);

        // Show the race's representative live 3D model turntable.
        if (_modelPreview is not null)
        {
            var representative = _matchCatalog.Units.Values
                .Where(unit => string.Equals(unit.RaceId, raceId, StringComparison.Ordinal) && !unit.IsWorker)
                .OrderBy(unit => unit.Id, StringComparer.Ordinal)
                .FirstOrDefault();
            if (representative is not null)
            {
                _modelPreview.Position = new Vector2(946, 126);
                _modelPreview.Size = new Vector2(292, 246);
                _modelPreview.Visible = true;
                _modelPreview.ShowModel(representative.Id, building: false, accent);
            }
            else
            {
                _modelPreview.Visible = false;
            }
        }

    }

    public void SelectCastForTest(string castId) => SelectCast(castId);

    public void SelectIntermissionForTest(string intermissionId) => OpenIntermission(intermissionId);

    public void ToggleTrialForTest(string trialId)
    {
        if (!TrialsUnlocked)
        {
            return;
        }

        _setTrialActive(trialId, !_isTrialActive(trialId));
        Refresh();
    }

    public void SelectInvertedRaceForTest(string raceId)
    {
        _setInvertedRace(raceId);
        Refresh();
    }

    private void SelectCast(string castId)
    {
        _selectedCastId = castId;
        if (_catalog is null)
        {
            return;
        }

        var progress = _getProgress() ?? new CampaignProgress();
        var raceId = CurrentRaceId;
        var available = BuildAvailableIntermissions(progress, raceId);
        var deck = RaceDecks.TryGetValue(raceId, out var value) ? value.Cast : Array.Empty<CommandDeckCastMember>();
        var cast = deck.FirstOrDefault(member => member.Id == castId);
        var speaker = cast?.DisplayName ?? castId;
        var matching = available.FirstOrDefault(intermission =>
            ConversationSpeakers(intermission).Any(name =>
                name.Contains(speaker, StringComparison.OrdinalIgnoreCase) ||
                speaker.Contains(name, StringComparison.OrdinalIgnoreCase)));
        _selectedIntermissionId = matching?.Id ?? available.FirstOrDefault()?.Id ?? string.Empty;
        if (!string.IsNullOrEmpty(_selectedIntermissionId))
        {
            OpenIntermission(_selectedIntermissionId);
            return;
        }

        Refresh();
    }

    private void OpenIntermission(string intermissionId)
    {
        _selectedIntermissionId = intermissionId;
        LastOpenedConversationId = intermissionId;
        _markIntermissionSeen(intermissionId);
        Refresh();
    }

    private List<CampaignIntermissionDefinition> BuildAvailableIntermissions(CampaignProgress progress, string raceId)
    {
        if (_catalog is null)
        {
            return new List<CampaignIntermissionDefinition>();
        }

        return _catalog.Intermissions
            .Where(intermission => string.Equals(intermission.RaceId, raceId, StringComparison.Ordinal) ||
                                   string.Equals(intermission.RaceId, "finale", StringComparison.Ordinal))
            .Where(intermission => EvaluateCondition(intermission.Condition, progress))
            .OrderBy(intermission => intermission.Id, StringComparer.Ordinal)
            .ToList();
    }

    private static bool EvaluateCondition(StoryStepCondition? condition, CampaignProgress progress)
    {
        if (condition is null)
        {
            return true;
        }

        switch (condition.Kind)
        {
            case StoryStepConditionKind.IfVariable:
            {
                var variable = condition.VariableName ?? string.Empty;
                if (variable.StartsWith("campaign.completed.", StringComparison.Ordinal))
                {
                    var missionId = variable["campaign.completed.".Length..];
                    return (progress.IsCompleted(missionId) ? 1 : 0) == condition.Value;
                }

                return progress.GetLedgerFlag(variable) == condition.Value;
            }
            case StoryStepConditionKind.IfCampaignFlag:
            {
                var flag = condition.FlagName ?? condition.VariableName ?? string.Empty;
                return progress.GetLedgerFlag(flag) == condition.Value;
            }
            case StoryStepConditionKind.IfDifficulty:
                return true;
            default:
                return true;
        }
    }

    private IEnumerable<string> ConversationSpeakers(CampaignIntermissionDefinition intermission)
    {
        if (_catalog is null)
        {
            yield break;
        }

        foreach (var conversationId in intermission.ConversationIds ?? Array.Empty<string>())
        {
            var conversation = _catalog.FindConversation(conversationId);
            if (conversation is null)
            {
                continue;
            }

            foreach (var line in conversation.Lines)
            {
                yield return line.Speaker;
            }
        }
    }

    private List<(string Speaker, string Text)> BuildConversationLines(CampaignIntermissionDefinition intermission)
    {
        var lines = new List<(string Speaker, string Text)>();
        if (_catalog is null)
        {
            return lines;
        }

        var localization = _getLocalization?.Invoke();
        foreach (var conversationId in intermission.ConversationIds ?? Array.Empty<string>())
        {
            var conversation = _catalog.FindConversation(conversationId);
            if (conversation is null)
            {
                continue;
            }

            var index = 0;
            foreach (var line in conversation.Lines)
            {
                var text = localization?.ResolveConversationLine(conversationId, index, line.Text) ?? line.Text;
                lines.Add((line.Speaker, text));
                index++;
            }
        }

        return lines;
    }

    private int ResolveLaunchIndex(CampaignProgress progress, int selectedIndex, string raceId)
    {
        if (_catalog is null)
        {
            return selectedIndex;
        }

        foreach (var race in new[] { raceId, "finale" })
        {
            var groupMissions = _catalog.GetMissionsForGroup(race);
            foreach (var mission in groupMissions)
            {
                if (!progress.IsCompleted(mission.Id) && progress.IsUnlocked(_catalog, mission.Id))
                {
                    for (var i = 0; i < _catalog.Missions.Count; i++)
                    {
                        if (string.Equals(_catalog.Missions[i].Id, mission.Id, StringComparison.Ordinal))
                        {
                            return i;
                        }
                    }
                }
            }
        }

        return selectedIndex;
    }

    private static string ShortTitle(string title)
    {
        var index = title.LastIndexOf('—');
        var value = index >= 0 ? title[(index + 1)..].Trim() : title;
        return value.Length > 24 ? value[..24] + "…" : value;
    }

    private static string RaceName(string raceId) => raceId switch
    {
        "earthans" => "Earthans",
        "choir" => "Choir",
        "rorgh" => "Rorgh",
        "unwritten" => "Unwritten",
        _ => raceId
    };

    private static Color RaceAccent(string raceId) => raceId switch
    {
        "earthans" => new Color("E6B85C"),
        "choir" => new Color("7FE0A5"),
        "rorgh" => new Color("FFE29A"),
        "unwritten" => new Color("5AD2E6"),
        _ => new Color("D6DCE2")
    };
}
