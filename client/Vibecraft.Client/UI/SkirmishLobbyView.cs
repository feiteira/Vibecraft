using Godot;

namespace Vibecraft.Client.UI;

public enum LobbyMode
{
    OneVsOne,
    OneVsTwo,
    OneVsMany,
    FreeForAll,
    AiVsAi,
    Experiment
}

public sealed record LobbyParticipant(
    int PlayerId,
    string Role,
    string RaceId,
    string RaceName,
    int TeamId,
    Color Color,
    string TeamLabel,
    string Difficulty = "");

public sealed record LobbyState(
    LobbyMode Mode,
    int TeamAiCount,
    int FfaAiCount,
    bool UsesAiCount,
    int AiCount,
    int AiCountMin,
    int AiCountMax,
    int TotalSlots,
    string HumanRaceId,
    string HumanRaceName,
    string FirstAiRaceId,
    string FirstAiRaceName,
    string ScenarioId,
    string ScenarioName,
    int ScenarioWidth,
    int ScenarioHeight,
    int ScenarioMaxPlayers,
    int ScenarioLoamNodes,
    int ScenarioLumenNodes,
    string Difficulty,
    IReadOnlyList<LobbyParticipant> Participants,
    string ParticipantError,
    string Error,
    int UiScalePercent,
    bool HighContrast,
    int CampaignMissions,
    bool HasPreviewTexture);

public partial class SkirmishLobbyView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Func<string, Texture2D?> _previewLookup = _ => null;
    private Action? _onBack;
    private Action<LobbyMode>? _onSelectMode;
    private Action<int>? _onAiCountDelta;
    private Action<string>? _onSelectHumanRace;
    private Action? _onCycleAiRace;
    private Action<int>? _onCycleMap;
    private Action<string>? _onSetDifficulty;
    private Action<int, string>? _onSetAiDifficulty;
    private Action? _onStart;
    private Action? _onReplays;
    private Action? _onSettings;
    private Action? _onTutorial;
    private Action? _onCycleUiScale;
    private Action? _onToggleHighContrast;
    private Control? _dynamicRoot;
    private bool _built;
    public LobbyState? LastState { get; private set; }
    public int FactionArtCount { get; private set; }
    public int FactionEmblemStageCount { get; private set; }
    public bool FactionEmblemsUseMsaa { get; private set; } = true;
    public int ActionButtonCount => CountButtons(this);

    private static int CountButtons(Node node)
    {
        var count = node is Button ? 1 : 0;
        foreach (var child in node.GetChildren())
        {
            count += CountButtons(child);
        }

        return count;
    }

    private static readonly Dictionary<string, (string Name, string Register, string Signature, Color Accent)> Factions = new()
    {
        ["earthans"] = ("EARTHANS", "Memory", "Standards · Edicts · Mobile camps", new Color("E6B85C")),
        ["choir"] = ("CHOIR", "Succession", "Canopy · Biomass · Swarm hosts", new Color("7FE0A5")),
        ["rorgh"] = ("RORGH", "Communion", "Lattice · Procession · Reliquaries", new Color("FFE29A")),
        ["unwritten"] = ("UNWRITTEN", "Possibility", "Duality · Insight · Drafts", new Color("5AD2E6"))
    };

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        Func<string, Texture2D?> previewLookup,
        Action onBack,
        Action<LobbyMode> onSelectMode,
        Action<int> onAiCountDelta,
        Action<string> onSelectHumanRace,
        Action onCycleAiRace,
        Action<int> onCycleMap,
        Action<string> onSetDifficulty,
        Action<int, string> onSetAiDifficulty,
        Action onStart,
        Action onReplays,
        Action onSettings,
        Action onTutorial,
        Action onCycleUiScale,
        Action onToggleHighContrast)
    {
        _palette = palette;
        _fonts = fonts;
        _previewLookup = previewLookup;
        _onBack = onBack;
        _onSelectMode = onSelectMode;
        _onAiCountDelta = onAiCountDelta;
        _onSelectHumanRace = onSelectHumanRace;
        _onCycleAiRace = onCycleAiRace;
        _onCycleMap = onCycleMap;
        _onSetDifficulty = onSetDifficulty;
        _onSetAiDifficulty = onSetAiDifficulty;
        _onStart = onStart;
        _onReplays = onReplays;
        _onSettings = onSettings;
        _onTutorial = onTutorial;
        _onCycleUiScale = onCycleUiScale;
        _onToggleHighContrast = onToggleHighContrast;
        _built = true;
        BuildShell();
    }

    public void Refresh(LobbyState state)
    {
        if (!_built || _dynamicRoot is null)
        {
            return;
        }

        LastState = state;
        FactionArtCount = 0;
        FactionEmblemStageCount = 0;
        FactionEmblemsUseMsaa = true;
        _palette = UiPalette.Create(state.HighContrast);
        HearthlineUi.ClearChildren(_dynamicRoot);

        // Unified dark panel backdrop over the key art.
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.78f), 0, 0, 1280, 720));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.82f), 0, 0, 1280, 76));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.40f), 0, 0, 1280, 2));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.90f), 0, 634, 1280, 86));

        // Header.
        var back = HearthlineUi.Button(_palette, _fonts, "← MAIN MENU", () => _onBack?.Invoke(), fontSize: 12, displayFont: true);
        back.Position = new Vector2(28, 22);
        back.Size = new Vector2(150, 36);
        _dynamicRoot.AddChild(back);
        var title = HearthlineUi.Label(_palette, _fonts, "SKIRMISH LOBBY", 26, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(198, 24);
        _dynamicRoot.AddChild(title);

        var tabs = new HBoxContainer
        {
            Position = new Vector2(650, 22),
            Size = new Vector2(602, 38)
        };
        tabs.AddThemeConstantOverride("separation", 6);
        _dynamicRoot.AddChild(tabs);
        foreach (var (mode, label) in new[]
                 {
                     (LobbyMode.OneVsOne, "1v1"),
                     (LobbyMode.OneVsTwo, "1v2"),
                     (LobbyMode.OneVsMany, $"1v{Math.Clamp(state.TeamAiCount, 1, 8)}"),
                     (LobbyMode.FreeForAll, "FFA"),
                     (LobbyMode.AiVsAi, "AI vs AI"),
                     (LobbyMode.Experiment, "EXPERIMENT")
                 })
        {
            var modeButton = HearthlineUi.Button(_palette, _fonts, label, () => _onSelectMode?.Invoke(mode),
                selected: state.Mode == mode, fontSize: 12, displayFont: mode == LobbyMode.Experiment);
            var modeWidth = mode switch
            {
                LobbyMode.OneVsOne or LobbyMode.OneVsTwo or LobbyMode.FreeForAll => 72,
                LobbyMode.OneVsMany => 80,
                LobbyMode.AiVsAi => 112,
                _ => 134
            };
            modeButton.CustomMinimumSize = new Vector2(modeWidth, 36);
            modeButton.TooltipText = mode switch
            {
                LobbyMode.Experiment => "Solo sandbox (no opponent, full vision, grants)",
                LobbyMode.AiVsAi => "AI vs AI — watch 2-9 bots battle with full-map vision and per-AI difficulty",
                _ => $"Mode: {label}"
            };
            tabs.AddChild(modeButton);
        }

        // --- Left column: faction selection ---
        var leftPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f));
        leftPanel.Position = new Vector2(28, 92);
        leftPanel.Size = new Vector2(380, 528);
        _dynamicRoot.AddChild(leftPanel);
        var leftBox = new VBoxContainer();
        leftBox.AddThemeConstantOverride("separation", 8);
        leftPanel.AddChild(leftBox);
        var aiOnlyMode = state.Mode == LobbyMode.AiVsAi;
        leftBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            aiOnlyMode ? "1 · CHOOSE AI 1 FACTION" : "1 · CHOOSE YOUR FACTION",
            13, _palette.Gold, mono: true));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        leftBox.AddChild(grid);
        foreach (var raceId in new[] { "earthans", "choir", "rorgh", "unwritten" })
        {
            var factionInfo = Factions[raceId];
            var selected = string.Equals(raceId, state.HumanRaceId, StringComparison.OrdinalIgnoreCase);
            var card = BuildFactionCard(raceId, factionInfo, selected);
            grid.AddChild(card);
        }

        var selectedInfo = Factions.TryGetValue(state.HumanRaceId, out var sel) ? sel : Factions["earthans"];
        leftBox.AddChild(HearthlineUi.Rect(new Color(selectedInfo.Accent, 0.55f), 0, 0, 340, 1.5f));
        var lore = state.HumanRaceId switch
        {
            "choir" => "Choir — Living Canopy, Bloom/Mire/Ember Succession, Biomass, Pack Tactics, Seed charges and HatchBrood. Dignified multispecies hosts of the Understory.",
            "rorgh" => "Rorgh — Lattice links, Welcome/Testimony/Perspectives, Procession fields and warp-in, Integration, and choreographed Hymn artillery.",
            "unwritten" => "Unwritten — Duality Actual/Echo, Advance debt/Correction, Observation/Insight/Actualize, Palimpsest Frames, Readings A/B and Revision rewind.",
            _ => "Earthans — Silk-and-ceramic combined arms: relocatable Drill Halls and Sky Docks, Great Edicts, Banner Standards, Call the Banners, Census/Survey and Censor stealth."
        };
        var loreLabel = HearthlineUi.Label(_palette, _fonts, lore, 12, _palette.Text, wrap: true);
        loreLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        leftBox.AddChild(loreLabel);
        var signature = HearthlineUi.Label(_palette, _fonts,
            $"{(aiOnlyMode ? "AI 1" : "Selected")}: {selectedInfo.Name}  ·  {selectedInfo.Register}",
            12, selectedInfo.Accent, mono: true);
        leftBox.AddChild(signature);

        // --- Middle column: roster & slots ---
        var midPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f));
        midPanel.Position = new Vector2(422, 92);
        midPanel.Size = new Vector2(424, 528);
        _dynamicRoot.AddChild(midPanel);
        var midBox = new VBoxContainer();
        midBox.AddThemeConstantOverride("separation", 8);
        midPanel.AddChild(midBox);
        midBox.AddChild(HearthlineUi.Label(_palette, _fonts, "2 · ROSTER & SLOTS", 13, _palette.Gold, mono: true));
        var modeLine = state.Mode switch
        {
            LobbyMode.OneVsOne => "1v1 — You vs one AI",
            LobbyMode.OneVsTwo => "1v2 — You vs two allied AIs",
            LobbyMode.OneVsMany => $"1v{Math.Clamp(state.TeamAiCount, 1, 8)} — You vs {state.TeamAiCount} allied AI{(state.TeamAiCount == 1 ? "" : "s")}",
            LobbyMode.AiVsAi => state.TotalSlots <= 2
                ? "AI vs AI — watch two bots battle (full vision)"
                : $"AI vs AI — watch {state.TotalSlots} bots battle (free-for-all, full vision)",
            LobbyMode.Experiment => "Experiment — solo sandbox, full vision, no win/lose",
            _ => $"FFA — You + {state.FfaAiCount} independent AIs"
        };
        midBox.AddChild(HearthlineUi.Label(_palette, _fonts, modeLine, 14, _palette.Text));
        midBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            aiOnlyMode
                ? state.TotalSlots <= 2
                    ? $"{state.TotalSlots}/9 slots used  ·  AI 1: {state.HumanRaceName}  ·  AI 2: {state.FirstAiRaceName}"
                    : $"{state.TotalSlots}/9 slots used  ·  {state.AiCount} AI commanders"
                : $"{state.TotalSlots}/9 slots used  ·  Human: {state.HumanRaceName}  ·  First AI: {state.FirstAiRaceName}",
            11, _palette.Muted));

        if (aiOnlyMode)
        {
            midBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                "All commanders are AI-controlled. You observe with full map vision; Tab in battle can take manual control. Set each AI's difficulty below.",
                12, _palette.Muted, wrap: true));
        }

        var aiRow = new HBoxContainer();
        aiRow.AddThemeConstantOverride("separation", 8);
        midBox.AddChild(aiRow);
        aiRow.AddChild(HearthlineUi.Label(_palette, _fonts,
            state.Mode switch
            {
                LobbyMode.FreeForAll => "FFA AIs",
                LobbyMode.AiVsAi => "AI commanders",
                _ => "Allied AIs"
            }, 12, _palette.Muted));
        var minus = HearthlineUi.Button(_palette, _fonts, "−", () => _onAiCountDelta?.Invoke(-1), fontSize: 16);
        minus.CustomMinimumSize = new Vector2(44, 32);
        minus.Disabled = !state.UsesAiCount || state.AiCount <= state.AiCountMin;
        aiRow.AddChild(minus);
        var countLabel = HearthlineUi.Label(_palette, _fonts, state.UsesAiCount ? state.AiCount.ToString() : "–", 16, _palette.Text, mono: true);
        countLabel.CustomMinimumSize = new Vector2(34, 0);
        countLabel.HorizontalAlignment = HorizontalAlignment.Center;
        aiRow.AddChild(countLabel);
        var plus = HearthlineUi.Button(_palette, _fonts, "+", () => _onAiCountDelta?.Invoke(1), fontSize: 16);
        plus.CustomMinimumSize = new Vector2(44, 32);
        plus.Disabled = !state.UsesAiCount || state.AiCount >= state.AiCountMax;
        aiRow.AddChild(plus);

        var aiRaceButton = HearthlineUi.Button(_palette, _fonts,
            aiOnlyMode
                ? state.TotalSlots > 2
                    ? $"AI 2–{state.TotalSlots} race: {state.FirstAiRaceName}  (click to cycle)"
                    : $"AI 2 race: {state.FirstAiRaceName}  (click to cycle)"
                : $"First AI race: {state.FirstAiRaceName}  (click to cycle)",
            () => _onCycleAiRace?.Invoke(), fontSize: 12);
        aiRaceButton.CustomMinimumSize = new Vector2(0, 32);
        aiRaceButton.Alignment = HorizontalAlignment.Left;
        midBox.AddChild(aiRaceButton);

        if (!aiOnlyMode)
        {
            var diffRow = new HBoxContainer();
            diffRow.AddThemeConstantOverride("separation", 6);
            midBox.AddChild(diffRow);
            diffRow.AddChild(HearthlineUi.Label(_palette, _fonts, "AI difficulty", 12, _palette.Muted));
            foreach (var difficulty in new[] { "Easy", "Normal", "Hard" })
            {
                var diffButton = HearthlineUi.Button(_palette, _fonts, difficulty, () => _onSetDifficulty?.Invoke(difficulty),
                    selected: string.Equals(state.Difficulty, difficulty, StringComparison.OrdinalIgnoreCase), fontSize: 12);
                diffButton.CustomMinimumSize = new Vector2(84, 30);
                diffButton.TooltipText = "Difficulty changes bot cadence and budgets only — never resources or hidden info.";
                diffRow.AddChild(diffButton);
            }
        }

        midBox.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.8f), 0, 0, 392, 1f));
        midBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            aiOnlyMode ? "Match roster  ·  set difficulty per AI" : "Match roster",
            12, _palette.Gold, mono: true));
        var rosterBox = new VBoxContainer();
        rosterBox.AddThemeConstantOverride("separation", 3);
        midBox.AddChild(rosterBox);
        if (!string.IsNullOrWhiteSpace(state.ParticipantError))
        {
            rosterBox.AddChild(HearthlineUi.Label(_palette, _fonts, state.ParticipantError, 12, _palette.Danger, wrap: true));
        }
        else
        {
            foreach (var participant in state.Participants)
            {
                var row = new HBoxContainer();
                if (aiOnlyMode)
                {
                    row.AddThemeConstantOverride("separation", 4);
                    row.AddChild(HearthlineUi.Rect(participant.Color, 0, 0, 10, 10));
                    var rowLabel = HearthlineUi.Label(_palette, _fonts,
                        $"{participant.Role}  {participant.RaceName}", 11, _palette.Text, mono: true);
                    rowLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    rowLabel.VerticalAlignment = VerticalAlignment.Center;
                    row.AddChild(rowLabel);
                    foreach (var difficulty in new[] { "Easy", "Normal", "Hard" })
                    {
                        var aiIndex = participant.PlayerId;
                        var diffButton = CompactDifficultyButton(
                            difficulty,
                            string.Equals(participant.Difficulty, difficulty, StringComparison.OrdinalIgnoreCase),
                            () => _onSetAiDifficulty?.Invoke(aiIndex, difficulty));
                        row.AddChild(diffButton);
                    }

                    rosterBox.AddChild(row);
                    continue;
                }

                row.AddThemeConstantOverride("separation", 8);
                var swatch = HearthlineUi.Rect(participant.Color, 0, 0, 10, 10);
                row.AddChild(swatch);
                var label = HearthlineUi.Label(_palette, _fonts, $"{participant.Role,-5}  {participant.RaceName,-10}  {participant.TeamLabel}", 12, _palette.Text, mono: true);
                row.AddChild(label);
                rosterBox.AddChild(row);
            }
        }

        var errorLabel = HearthlineUi.Label(_palette, _fonts, state.Error ?? string.Empty, 12, _palette.Danger, wrap: true);
        errorLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        midBox.AddChild(errorLabel);

        // --- Right column: battlefield ---
        var rightPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f));
        rightPanel.Position = new Vector2(858, 92);
        rightPanel.Size = new Vector2(394, 528);
        _dynamicRoot.AddChild(rightPanel);
        var rightBox = new VBoxContainer();
        rightBox.AddThemeConstantOverride("separation", 8);
        rightPanel.AddChild(rightBox);
        rightBox.AddChild(HearthlineUi.Label(_palette, _fonts, "3 · BATTLEFIELD", 13, _palette.Gold, mono: true));
        var mapName = HearthlineUi.Label(_palette, _fonts, state.ScenarioName, 17, new Color("F4EBDD"), display: true, wrap: true);
        rightBox.AddChild(mapName);
        var mapMeta = HearthlineUi.Label(_palette, _fonts, $"{state.ScenarioWidth}×{state.ScenarioHeight}  ·  {state.ScenarioMaxPlayers} start slots  ·  Loam {state.ScenarioLoamNodes} / Lumen {state.ScenarioLumenNodes}", 11, _palette.Muted, mono: true);
        rightBox.AddChild(mapMeta);

        var previewBorder = HearthlineUi.Panel(_palette, new Color("070C13"), _palette.PanelBorder, 1, 6);
        previewBorder.CustomMinimumSize = new Vector2(328, 196);
        rightBox.AddChild(previewBorder);
        var previewTexture = _previewLookup(state.ScenarioId);
        if (previewTexture is not null)
        {
            var preview = new TextureRect
            {
                Texture = previewTexture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(300, 174),
                MouseFilter = MouseFilterEnum.Ignore
            };
            previewBorder.AddChild(preview);
        }
        else
        {
            var placeholder = HearthlineUi.Label(_palette, _fonts, "Tactical preview unavailable", 12, _palette.Muted);
            placeholder.HorizontalAlignment = HorizontalAlignment.Center;
            placeholder.VerticalAlignment = VerticalAlignment.Center;
            previewBorder.AddChild(placeholder);
        }

        var mapButtons = new HBoxContainer();
        mapButtons.AddThemeConstantOverride("separation", 8);
        rightBox.AddChild(mapButtons);
        var prevMap = HearthlineUi.Button(_palette, _fonts, "◀ PREV MAP", () => _onCycleMap?.Invoke(-1), fontSize: 11);
        prevMap.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        mapButtons.AddChild(prevMap);
        var nextMap = HearthlineUi.Button(_palette, _fonts, "NEXT MAP ▶", () => _onCycleMap?.Invoke(1), fontSize: 11);
        nextMap.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        mapButtons.AddChild(nextMap);

        var hint = HearthlineUi.Label(_palette, _fonts, "Local deterministic PvE — no accounts, network play, or official servers.", 11, _palette.Muted, wrap: true);
        hint.SizeFlagsVertical = SizeFlags.ExpandFill;
        rightBox.AddChild(hint);

        var startButton = HearthlineUi.Button(_palette, _fonts,
            state.Mode == LobbyMode.Experiment
                ? "START EXPERIMENT"
                : state.Mode == LobbyMode.AiVsAi
                    ? "WATCH AI MATCH"
                    : "LAUNCH MATCH",
            () => _onStart?.Invoke(), primary: true, fontSize: 17, displayFont: true);
        startButton.CustomMinimumSize = new Vector2(0, 52);
        rightBox.AddChild(startButton);

        // --- Footer utilities ---
        var footer = new HBoxContainer
        {
            Position = new Vector2(28, 644),
            Size = new Vector2(1224, 34)
        };
        footer.AddThemeConstantOverride("separation", 8);
        _dynamicRoot.AddChild(footer);
        footer.AddChild(FixedButton("REPLAYS", 120, () => _onReplays?.Invoke()));
        footer.AddChild(FixedButton("HOTKEYS / SETTINGS", 176, () => _onSettings?.Invoke()));
        footer.AddChild(FixedButton("CODEX / HELP", 160, () => _onTutorial?.Invoke()));
        footer.AddChild(FixedButton($"UI {state.UiScalePercent}%", 96, () => _onCycleUiScale?.Invoke()));
        footer.AddChild(FixedButton(state.HighContrast ? "CONTRAST: HIGH" : "CONTRAST: STD", 150, () => _onToggleHighContrast?.Invoke()));
        var info = HearthlineUi.Label(_palette, _fonts, $"Campaign: {state.CampaignMissions} missions  ·  LMB select · RMB order · A attack-move", 11, _palette.Muted, mono: true);
        info.Position = new Vector2(28, 688);
        _dynamicRoot.AddChild(info);
    }

    private Button BuildFactionCard(
        string raceId,
        (string Name, string Register, string Signature, Color Accent) info,
        bool selected)
    {
        var card = new Button
        {
            FocusMode = FocusModeEnum.None,
            ClipContents = true,
            CustomMinimumSize = new Vector2(168, 126),
            TooltipText = $"{info.Name} — {info.Register}",
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        card.Pressed += () => _onSelectHumanRace?.Invoke(raceId);
        HearthlineUi.StyleButton(card, _palette, _fonts, selected: selected, fontSize: 10);
        var normal = HearthlineUi.PanelStyle(
            _palette,
            selected ? new Color(info.Accent.R * 0.18f, info.Accent.G * 0.18f, info.Accent.B * 0.18f, 0.96f) : new Color(0.05f, 0.075f, 0.10f, 0.94f),
            new Color(info.Accent, selected ? 0.95f : 0.55f),
            selected ? 2 : 1,
            6);
        normal.ContentMarginLeft = 0;
        normal.ContentMarginRight = 0;
        normal.ContentMarginTop = 0;
        normal.ContentMarginBottom = 0;
        card.AddThemeStyleboxOverride("normal", normal);
        var hover = HearthlineUi.PanelStyle(
            _palette,
            new Color(info.Accent.R * 0.28f, info.Accent.G * 0.28f, info.Accent.B * 0.28f, 0.98f),
            _palette.GoldBright,
            selected ? 2 : 1,
            6);
        hover.ContentMarginLeft = 0;
        hover.ContentMarginRight = 0;
        hover.ContentMarginTop = 0;
        hover.ContentMarginBottom = 0;
        card.AddThemeStyleboxOverride("hover", hover);
        card.AddThemeStyleboxOverride("pressed", hover);

        card.AddChild(HearthlineUi.Rect(new Color(info.Accent, 0.12f), 2, 2, 164, 76));
        var emblem = new FactionEmblemView
        {
            Position = new Vector2(2, 2),
            Size = new Vector2(164, 76),
            MouseFilter = MouseFilterEnum.Ignore
        };
        card.AddChild(emblem);
        emblem.Configure(raceId, info.Accent);
        FactionArtCount++;
        if (emblem.HasEmblem)
        {
            FactionEmblemStageCount++;
        }

        if (emblem.RenderStageMsaa != Viewport.Msaa.Msaa4X)
        {
            FactionEmblemsUseMsaa = false;
        }

        card.AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.86f), 2, 70, 164, 54));
        card.AddChild(HearthlineUi.Rect(new Color(info.Accent, 0.55f), 8, 72, 24, 2));
        var nameLabel = HearthlineUi.Label(_palette, _fonts, info.Name, 11, info.Accent, mono: false);
        nameLabel.Position = new Vector2(8, 75);
        nameLabel.Size = new Vector2(152, 16);
        card.AddChild(nameLabel);
        var registerLabel = HearthlineUi.Label(_palette, _fonts, info.Register, 10, _palette.Muted, mono: true);
        registerLabel.Position = new Vector2(8, 92);
        registerLabel.Size = new Vector2(152, 16);
        card.AddChild(registerLabel);
        var signatureLabel = HearthlineUi.Label(_palette, _fonts, info.Signature, 8, new Color(_palette.Muted, 0.86f));
        signatureLabel.Position = new Vector2(8, 107);
        signatureLabel.Size = new Vector2(152, 14);
        signatureLabel.ClipText = true;
        signatureLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        card.AddChild(signatureLabel);
        card.TooltipText = $"{info.Name} — {info.Register}: {info.Signature}";
        return card;
    }

    private Button FixedButton(string text, float width, Action onPressed)
    {
        var button = HearthlineUi.Button(_palette, _fonts, text, onPressed, fontSize: 11);
        button.CustomMinimumSize = new Vector2(width, 32);
        return button;
    }

    private Button CompactDifficultyButton(string text, bool selected, Action onPressed)
    {
        var button = HearthlineUi.Button(_palette, _fonts, text, onPressed, selected: selected, fontSize: 10);
        foreach (var styleName in new[] { "normal", "hover", "pressed", "disabled" })
        {
            if (button.GetThemeStylebox(styleName) is StyleBoxFlat style)
            {
                style.ContentMarginLeft = 6f;
                style.ContentMarginRight = 6f;
                style.ContentMarginTop = 2f;
                style.ContentMarginBottom = 2f;
            }
        }

        button.CustomMinimumSize = new Vector2(50, 22);
        button.TooltipText = "Difficulty changes bot cadence and budgets only — never resources or hidden info.";
        return button;
    }

    private void BuildShell()
    {
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        AddChild(HearthlineUi.TextureRectFull(_previewLookup("__menu_background__") ?? _previewLookup("keyart_bg_hearthline_default"), 1280, 720));
        _dynamicRoot = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Stop
        };
        AddChild(_dynamicRoot);
    }
}
