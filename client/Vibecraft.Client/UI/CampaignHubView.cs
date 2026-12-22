using Godot;
using Vibecraft.Sim.Match;

namespace Vibecraft.Client.UI;

public sealed record WorkshopMissionItem(string Id, string Name, bool Unlocked, bool Completed);

public sealed record CampaignHubExtras(
    Action<int>? OpenCommandDeck = null,
    Func<IReadOnlyList<CustomCampaignInfo>>? GetCustomCampaigns = null,
    Action? ImportCampaignPack = null,
    Func<string?>? GetSelectedCustomCampaignId = null,
    Action<string>? SelectCustomCampaign = null,
    Func<CustomCampaignInfo, string>? GetCustomLocale = null,
    Action<string, string>? SetCustomLocale = null,
    Func<CustomCampaignInfo, IReadOnlyList<WorkshopMissionItem>>? GetCustomMissions = null,
    Action<string, string>? LaunchCustomMission = null,
    Func<CustomCampaignInfo, IReadOnlyList<string>>? GetCustomCodexTitles = null);

public partial class CampaignHubView : Control
{
    private enum HubViewMode
    {
        Campaign,
        HingeChronicle,
        MarginWorkshop
    }

    private static readonly CampaignDifficulty[] DifficultyOrder =
    {
        CampaignDifficulty.Story,
        CampaignDifficulty.Standard,
        CampaignDifficulty.Veteran,
        CampaignDifficulty.Master
    };

    private static readonly string[] HingeRaceOrder = { "earthans", "choir", "rorgh", "unwritten" };

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Texture2D? _backdrop;
    private CampaignCatalog? _catalog;
    private MatchLibrary? _library;
    private Func<CampaignProgress> _getProgress = () => new CampaignProgress();
    private Func<int> _getSelectedIndex = () => 0;
    private Action<int> _selectIndex = _ => { };
    private Func<string> _getGroupId = () => string.Empty;
    private Action<string> _selectGroup = _ => { };
    private Action<int> _startMission = _ => { };
    private Action _onBack = () => { };
    private Func<CampaignMissionDefinition, Texture2D?> _portraitLookup = _ => null;
    private Func<string, CampaignDifficulty>? _getDifficulty;
    private Action<string, CampaignDifficulty>? _setDifficulty;
    private Control? _dynamicRoot;
    private bool _built;
    private CampaignHubExtras _extras = new();
    private HubViewMode _viewMode = HubViewMode.Campaign;
    public int ButtonCount { get; private set; }
    public int DifficultyButtonCount { get; private set; }
    public int NodeOverlapCount { get; private set; }
    public string SelectedDifficultyName { get; private set; } = string.Empty;
    public string MasterySummary { get; private set; } = string.Empty;
    public string RosterPreviewSummary { get; private set; } = string.Empty;
    public string NewUnlocksSummary { get; private set; } = string.Empty;
    public string ActiveTabName => _viewMode switch
    {
        HubViewMode.HingeChronicle => "hinge",
        HubViewMode.MarginWorkshop => "workshop",
        _ => "campaign"
    };
    public int HingeEventsRendered { get; private set; }
    public string HingeColumnHeaders { get; private set; } = string.Empty;
    public int HingePerspectiveButtonCount { get; private set; }
    public IReadOnlyList<string> HingeEventTitles { get; private set; } = Array.Empty<string>();
    public int HingeEchoFlagCount { get; private set; }
    public int WorkshopCampaignCount { get; private set; }
    public string SelectedWorkshopCampaignId { get; private set; } = string.Empty;
    public int WorkshopLocaleCount { get; private set; }
    public int WorkshopMissionCount { get; private set; }
    public string WorkshopStatus { get; private set; } = string.Empty;
    public int CommandDeckButtonCount { get; private set; }

    public void ConfigureExtras(CampaignHubExtras extras)
    {
        _extras = extras ?? new CampaignHubExtras();
        _viewMode = HubViewMode.Campaign;
        if (_built)
        {
            Refresh();
        }
    }

    public void SetActiveTab(string tab)
    {
        _viewMode = tab switch
        {
            "hinge" or "hinge_chronicle" or "chronicle" => HubViewMode.HingeChronicle,
            "workshop" or "margin_workshop" or "custom" => HubViewMode.MarginWorkshop,
            _ => HubViewMode.Campaign
        };
        Refresh();
    }

    public void SetWorkshopStatus(string message)
    {
        WorkshopStatus = message ?? string.Empty;
        if (_built && _viewMode == HubViewMode.MarginWorkshop)
        {
            Refresh();
        }
    }

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        Texture2D? backdrop,
        CampaignCatalog catalog,
        MatchLibrary library,
        Func<CampaignProgress> getProgress,
        Func<int> getSelectedIndex,
        Action<int> selectIndex,
        Func<string> getGroupId,
        Action<string> selectGroup,
        Action<int> startMission,
        Action onBack,
        Func<CampaignMissionDefinition, Texture2D?> portraitLookup,
        Func<string, CampaignDifficulty>? getDifficulty = null,
        Action<string, CampaignDifficulty>? setDifficulty = null)
    {
        _palette = palette;
        _fonts = fonts;
        _backdrop = backdrop;
        _catalog = catalog;
        _library = library;
        _getProgress = getProgress;
        _getSelectedIndex = getSelectedIndex;
        _selectIndex = selectIndex;
        _getGroupId = getGroupId;
        _selectGroup = selectGroup;
        _startMission = startMission;
        _onBack = onBack;
        _portraitLookup = portraitLookup;
        _getDifficulty = getDifficulty;
        _setDifficulty = setDifficulty;
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        AddChild(HearthlineUi.TextureRectFull(_backdrop, 1280, 720));
        _dynamicRoot = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Stop };
        AddChild(_dynamicRoot);
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        Refresh();
    }

    private Button TrackButton(string text, Action onPressed, bool primary = false, bool selected = false, int fontSize = 12, bool display = false)
    {
        ButtonCount++;
        var button = HearthlineUi.Button(_palette, _fonts, text, onPressed, primary, false, fontSize, display);
        if (selected)
        {
            button.AddThemeColorOverride("font_color", new Color("F7D68A"));
        }

        return button;
    }

    public void Refresh()
    {
        if (!_built || _dynamicRoot is null || _catalog is null || _library is null || _catalog.Missions.Count == 0)
        {
            return;
        }

        ButtonCount = 0;
        DifficultyButtonCount = 0;
        NodeOverlapCount = 0;
        SelectedDifficultyName = string.Empty;
        MasterySummary = string.Empty;
        RosterPreviewSummary = string.Empty;
        NewUnlocksSummary = string.Empty;
        HingeEventsRendered = 0;
        HingeColumnHeaders = string.Empty;
        HingePerspectiveButtonCount = 0;
        HingeEventTitles = Array.Empty<string>();
        HingeEchoFlagCount = 0;
        WorkshopCampaignCount = 0;
        SelectedWorkshopCampaignId = string.Empty;
        WorkshopLocaleCount = 0;
        WorkshopMissionCount = 0;
        CommandDeckButtonCount = 0;
        HearthlineUi.ClearChildren(_dynamicRoot);
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.80f), 0, 0, 1280, 720));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.86f), 0, 0, 1280, 70));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.42f), 0, 0, 1280, 2));

        var progress = _getProgress() ?? new CampaignProgress();
        var groups = _catalog.GroupIds;
        var selectedIndex = Math.Clamp(_getSelectedIndex(), 0, _catalog.Missions.Count - 1);
        var groupId = _getGroupId();
        if (!groups.Contains(groupId, StringComparer.Ordinal))
        {
            groupId = _catalog.Missions[selectedIndex].EffectiveGroupId;
        }

        // Header.
        var back = TrackButton("← MAIN MENU", () => _onBack(), fontSize: 12, display: true);
        back.Position = new Vector2(28, 18);
        back.Size = new Vector2(150, 36);
        _dynamicRoot.AddChild(back);
        var title = HearthlineUi.Label(_palette, _fonts,
            _viewMode switch
            {
                HubViewMode.HingeChronicle => "HINGE CHRONICLE — FOUR SIDES OF THE SAME MINUTE",
                HubViewMode.MarginWorkshop => "THE MARGIN WORKSHOP — CUSTOM CAMPAIGNS",
                _ => "CAMPAIGN — THE HEARTHLINE"
            },
            20, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(198, 16);
        _dynamicRoot.AddChild(title);
        var completion = HearthlineUi.Label(_palette, _fonts,
            $"{progress.CompletedMissionIds.Count}/{_catalog.Missions.Count} missions completed  ·  {progress.LedgerFlags.Count} ledger flags  ·  local save",
            10, _palette.Muted, mono: true);
        completion.Position = new Vector2(200, 44);
        _dynamicRoot.AddChild(completion);

        var modeBar = new HBoxContainer
        {
            Position = new Vector2(654, 16),
            Size = new Vector2(600, 34)
        };
        modeBar.AddThemeConstantOverride("separation", 6);
        _dynamicRoot.AddChild(modeBar);
        var campaignModeButton = TrackButton("CAMPAIGN", () => SetActiveTab("campaign"),
            selected: _viewMode == HubViewMode.Campaign, fontSize: 10, display: true);
        campaignModeButton.CustomMinimumSize = new Vector2(132, 34);
        modeBar.AddChild(campaignModeButton);
        var commandDeckButton = TrackButton("COMMAND DECK", () =>
            {
                _extras.OpenCommandDeck?.Invoke(selectedIndex);
            },
            fontSize: 10, display: true);
        commandDeckButton.CustomMinimumSize = new Vector2(148, 34);
        modeBar.AddChild(commandDeckButton);
        CommandDeckButtonCount = 1;
        var hingeButton = TrackButton("HINGE CHRONICLE", () => SetActiveTab("hinge"),
            selected: _viewMode == HubViewMode.HingeChronicle, fontSize: 10, display: true);
        hingeButton.CustomMinimumSize = new Vector2(158, 34);
        modeBar.AddChild(hingeButton);
        var workshopButton = TrackButton("MARGIN WORKSHOP", () => SetActiveTab("workshop"),
            selected: _viewMode == HubViewMode.MarginWorkshop, fontSize: 10, display: true);
        workshopButton.CustomMinimumSize = new Vector2(156, 34);
        modeBar.AddChild(workshopButton);

        if (_viewMode == HubViewMode.HingeChronicle)
        {
            BuildHingeChronicle(progress);
            return;
        }

        if (_viewMode == HubViewMode.MarginWorkshop)
        {
            BuildMarginWorkshop();
            return;
        }

        // Group tabs.
        var tabBar = new HBoxContainer { Position = new Vector2(28, 78), Size = new Vector2(1224, 38) };
        tabBar.AddThemeConstantOverride("separation", 8);
        _dynamicRoot.AddChild(tabBar);
        foreach (var tabGroup in groups)
        {
            var groupMissions = _catalog.GetMissionsForGroup(tabGroup);
            var done = groupMissions.Count(mission => progress.IsCompleted(mission.Id));
            var label = tabGroup == "finale" ? "FINALE" : _library.Catalog.GetRace(tabGroup).Name.ToUpperInvariant();
            var current = string.Equals(groupId, tabGroup, StringComparison.Ordinal);
            var tab = TrackButton($"{label}  {done}/{groupMissions.Count}", () => _selectGroup(tabGroup), selected: current, fontSize: 13, display: true);
            tab.CustomMinimumSize = new Vector2(224, 36);
            if (current)
            {
                tab.AddThemeStyleboxOverride("normal", HearthlineUi.PanelStyle(_palette, new Color(_palette.Gold, 0.22f), _palette.Gold, 2, 6));
            }

            tabBar.AddChild(tab);
        }

        // Left graph panel.
        var graphPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f));
        graphPanel.Position = new Vector2(28, 126);
        graphPanel.Size = new Vector2(566, 566);
        _dynamicRoot.AddChild(graphPanel);
        var graphHost = new Control { CustomMinimumSize = new Vector2(530, 532), MouseFilter = MouseFilterEnum.Pass };
        graphPanel.AddChild(graphHost);
        var graphCanvas = new CampaignGraphCanvas { Palette = _palette, MouseFilter = MouseFilterEnum.Ignore };
        graphCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        graphHost.AddChild(graphCanvas);

        var groupMissionsList = _catalog.Missions
            .Select((mission, index) => (mission, index))
            .Where(pair => string.Equals(pair.mission.EffectiveGroupId, groupId, StringComparison.Ordinal))
            .ToArray();
        if (groupMissionsList.Length > 0 && !groupMissionsList.Any(pair => pair.index == selectedIndex))
        {
            selectedIndex = groupMissionsList[0].index;
        }

        var missionList = groupMissionsList.Select(pair => pair.mission).ToArray();
        var layout = BuildGraphLayout(missionList, groupId);
        var nodeRects = new Dictionary<string, Rect2>(StringComparer.OrdinalIgnoreCase);
        var positions = new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase);
        foreach (var mission in missionList)
        {
            if (!layout.TryGetValue(mission.Id, out var placement))
            {
                continue;
            }

            positions[mission.Id] = placement.Center;
            nodeRects[mission.Id] = new Rect2(
                placement.Center - new Vector2(placement.Diameter * 0.5f, placement.Diameter * 0.5f),
                new Vector2(placement.Diameter, placement.Diameter));
        }

        var links = new List<(Vector2 From, Vector2 To, bool Highlight)>();
        foreach (var mission in missionList)
        {
            if (!positions.TryGetValue(mission.Id, out var from))
            {
                continue;
            }

            var targetIds = mission.MissionOutcomes
                .Where(outcome => !string.IsNullOrWhiteSpace(outcome.NextMissionId))
                .Select(outcome => outcome.NextMissionId!)
                .Where(next => positions.ContainsKey(next))
                .Distinct()
                .ToArray();
            if (targetIds.Length == 0)
            {
                var ordered = missionList
                    .OrderBy(candidate => GraphOrder(candidate))
                    .ThenBy(candidate => candidate.Id, StringComparer.Ordinal)
                    .ToArray();
                foreach (var candidate in ordered)
                {
                    if (GraphOrder(candidate) > GraphOrder(mission))
                    {
                        targetIds = new[] { candidate.Id };
                        break;
                    }
                }
            }

            foreach (var targetId in targetIds)
            {
                if (positions.TryGetValue(targetId, out var to))
                {
                    links.Add((from, to, progress.IsCompleted(mission.Id)));
                }
            }
        }

        var nodeRectList = nodeRects.Values.ToArray();
        var overlapCount = 0;
        for (var i = 0; i < nodeRectList.Length; i++)
        {
            for (var j = i + 1; j < nodeRectList.Length; j++)
            {
                if (nodeRectList[i].Intersects(nodeRectList[j]))
                {
                    overlapCount++;
                }
            }
        }

        NodeOverlapCount = overlapCount;
        graphCanvas.Configure(nodeRects, links);

        foreach (var (mission, index) in groupMissionsList)
        {
            if (!nodeRects.TryGetValue(mission.Id, out var rect) || !positions.TryGetValue(mission.Id, out var center))
            {
                continue;
            }

            var completed = progress.IsCompleted(mission.Id);
            var unlocked = progress.IsUnlocked(_catalog, mission.Id);
            var selected = index == selectedIndex;
            var suffix = MissionSuffix(mission.Id);
            var badge = suffix.ToUpperInvariant();
            var node = HearthlineUi.Button(_palette, _fonts, badge, () => _selectIndex(index), fontSize: rect.Size.X < 58f ? 11 : 14, displayFont: true);
            ButtonCount++;
            node.Position = rect.Position;
            node.Size = rect.Size;
            node.ClipText = false;
            node.TooltipText = $"{mission.ActLabel ?? "Campaign"} — {mission.Name} — {(completed ? "Completed" : unlocked ? "Available" : "Locked")}";
            var accent = completed ? _palette.Jade : unlocked ? _palette.Gold : new Color(_palette.Muted, 0.55f);
            var fill = selected
                ? new Color(accent.R, accent.G, accent.B, 0.30f)
                : completed
                    ? new Color(0.09f, 0.19f, 0.12f, 0.96f)
                    : unlocked
                        ? new Color(0.10f, 0.13f, 0.17f, 0.96f)
                        : new Color(0.05f, 0.065f, 0.08f, 0.92f);
            var style = HearthlineUi.PanelStyle(_palette, fill, selected ? _palette.GoldBright : accent, selected ? 2 : 1, 31);
            style.ContentMarginLeft = 0f;
            style.ContentMarginRight = 0f;
            style.ContentMarginTop = 0f;
            style.ContentMarginBottom = 0f;
            node.AddThemeStyleboxOverride("normal", style);
            var hover = HearthlineUi.PanelStyle(_palette, new Color(accent.R * 0.32f, accent.G * 0.32f, accent.B * 0.32f, 0.98f), _palette.GoldBright, selected ? 2 : 1, 31);
            hover.ContentMarginLeft = 0f;
            hover.ContentMarginRight = 0f;
            hover.ContentMarginTop = 0f;
            hover.ContentMarginBottom = 0f;
            node.AddThemeStyleboxOverride("hover", hover);
            node.AddThemeStyleboxOverride("pressed", hover);
            node.AddThemeColorOverride("font_color", unlocked ? _palette.Text : new Color(_palette.Muted, 0.65f));
            node.AddThemeColorOverride("font_hover_color", _palette.GoldBright);
            graphHost.AddChild(node);

            var labelWidth = MathF.Max(46f, MathF.Min(84f, layout[mission.Id].SpacingX - 4f));
            var nameLabel = HearthlineUi.Label(
                _palette,
                _fonts,
                mission.Name,
                8,
                unlocked ? _palette.Text : new Color(_palette.Muted, 0.62f),
                wrap: true);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.Position = new Vector2(center.X - labelWidth * 0.5f, center.Y + rect.Size.Y * 0.5f + 2f);
            nameLabel.Size = new Vector2(labelWidth, 30f);
            nameLabel.ClipText = true;
            graphHost.AddChild(nameLabel);
        }

        var graphHint = HearthlineUi.Label(
            _palette,
            _fonts,
            "Constellation graph follows Mission Act, Order & branch lanes (05a / 05b / 05a2 / 05b2 → 06)",
            9,
            _palette.Muted,
            mono: true,
            wrap: true);
        graphHint.Position = new Vector2(14, 496);
        graphHint.Size = new Vector2(502, 30);
        graphHost.AddChild(graphHint);

        // Right dossier panel.
        var selectedMission = _catalog.Missions[Math.Clamp(selectedIndex, 0, _catalog.Missions.Count - 1)];
        var missionAccent = CampaignRaceAccent(selectedMission.RaceId);
        var dossier = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.90f), new Color(missionAccent, 0.7f), 1, 8);
        dossier.Position = new Vector2(608, 126);
        dossier.Size = new Vector2(644, 566);
        _dynamicRoot.AddChild(dossier);
        var dossierScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(612, 540),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        dossier.AddChild(dossierScroll);
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);
        dossierScroll.AddChild(box);

        var raceName = _library.Catalog.GetRace(selectedMission.RaceId).Name;
        var enemyName = _library.Catalog.GetRace(selectedMission.EnemyRace).Name;
        var groupLabel = selectedMission.EffectiveGroupId == "finale" ? "Finale" : raceName;
        var missionCompleted = progress.IsCompleted(selectedMission.Id);
        var missionUnlocked = progress.IsUnlocked(_catalog, selectedMission.Id);
        var missionState = missionCompleted ? "COMPLETED" : missionUnlocked ? "AVAILABLE" : "LOCKED";

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 12);
        box.AddChild(topRow);
        var topText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topText.AddThemeConstantOverride("separation", 3);
        topRow.AddChild(topText);
        topText.AddChild(HearthlineUi.Label(_palette, _fonts, $"{groupLabel}  ·  {selectedMission.ActLabel ?? "Campaign"}  ·  {selectedMission.Name}", 18, missionCompleted ? _palette.Jade : missionUnlocked ? _palette.Gold : _palette.Muted, display: true, wrap: true));
        var stateLabel = HearthlineUi.Label(_palette, _fonts, $"{missionState}   ·   Play as {raceName}   ·   vs {enemyName} ×{selectedMission.EnemyAiCount}   ·   AI: {selectedMission.AiDifficulty}", 10, _palette.Muted, mono: true, wrap: true);
        topText.AddChild(stateLabel);
        var scenario = _library.GetScenario(selectedMission.ScenarioId);
        topText.AddChild(HearthlineUi.Label(_palette, _fonts, $"Map: {scenario.Name} ({scenario.Grid.Width}×{scenario.Grid.Height})  ·  {scenario.Biome ?? "hearthline"}", 10, _palette.Muted, mono: true, wrap: true));

        var portraitBorder = HearthlineUi.Panel(_palette, new Color("070C13"), new Color(missionAccent, 0.85f), 2, 6);
        portraitBorder.CustomMinimumSize = new Vector2(116, 116);
        topRow.AddChild(portraitBorder);
        var portraitTexture = _portraitLookup(selectedMission);
        if (portraitTexture is not null)
        {
            var portrait = new TextureRect
            {
                Texture = portraitTexture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(94, 94),
                MouseFilter = MouseFilterEnum.Ignore
            };
            portraitBorder.AddChild(portrait);
        }
        else
        {
            var noPortrait = HearthlineUi.Label(_palette, _fonts, raceName[..1].ToUpperInvariant(), 38, new Color(missionAccent, 0.8f), display: true);
            noPortrait.HorizontalAlignment = HorizontalAlignment.Center;
            noPortrait.VerticalAlignment = VerticalAlignment.Center;
            portraitBorder.AddChild(noPortrait);
        }

        box.AddChild(HearthlineUi.Rect(new Color(missionAccent, 0.45f), 0, 0, 610, 1f));
        var briefing = HearthlineUi.Label(_palette, _fonts, selectedMission.Briefing, 12, _palette.Text, wrap: true);
        briefing.CustomMinimumSize = new Vector2(0, 54);
        box.AddChild(briefing);

        // Difficulty selector (remembered per mission in progress schema v2).
        var selectedDifficulty = GetMissionDifficulty(progress, selectedMission.Id);
        SelectedDifficultyName = DifficultyName(selectedDifficulty);
        var difficultyHeader = new HBoxContainer();
        difficultyHeader.AddThemeConstantOverride("separation", 8);
        box.AddChild(difficultyHeader);
        difficultyHeader.AddChild(HearthlineUi.Label(_palette, _fonts, "DIFFICULTY", 10, _palette.Gold, mono: true));
        if (missionCompleted && progress.MissionDifficulties.TryGetValue(selectedMission.Id, out var clearedDifficulty))
        {
            difficultyHeader.AddChild(HearthlineUi.Label(_palette, _fonts, $"· cleared on {DifficultyName(clearedDifficulty)}", 10, _palette.Jade, mono: true));
        }
        else
        {
            difficultyHeader.AddChild(HearthlineUi.Label(_palette, _fonts, "· not yet cleared", 10, _palette.Muted, mono: true));
        }

        var difficultyRow = new HBoxContainer();
        difficultyRow.AddThemeConstantOverride("separation", 6);
        box.AddChild(difficultyRow);
        foreach (var difficulty in DifficultyOrder)
        {
            var current = difficulty == selectedDifficulty;
            var difficultyButton = TrackButton(
                DifficultyName(difficulty),
                () =>
                {
                    if (_setDifficulty is not null)
                    {
                        _setDifficulty(selectedMission.Id, difficulty);
                    }
                    else if (_getProgress() is { } currentProgress)
                    {
                        currentProgress.RecordDifficulty(selectedMission.Id, difficulty);
                    }

                    Refresh();
                },
                selected: current,
                fontSize: 10);
            difficultyButton.CustomMinimumSize = new Vector2(136, 28);
            difficultyButton.TooltipText = $"Launch this mission on {DifficultyName(difficulty)} difficulty.";
            difficultyRow.AddChild(difficultyButton);
            DifficultyButtonCount++;
        }

        // Mastery commendation badges.
        progress.MissionMastery.TryGetValue(selectedMission.Id, out var mastery);
        var masteryText =
            $"MASTERY  Register Ideal {(mastery?.Ideal == true ? "★" : "☆")}  ·  " +
            $"Unbroken {(mastery?.Unbroken == true ? "★" : "☆")}  ·  " +
            $"Swift Draft {(mastery?.SwiftDraft == true ? "★" : "☆")}";
        if (mastery?.BestTicks is int bestTicks)
        {
            masteryText += $"  ·  Best {FormatTicks(bestTicks)}";
        }

        if (selectedMission.ParTicks is int parTicks)
        {
            masteryText += $"  ·  Par {FormatTicks(parTicks)}";
        }

        MasterySummary = masteryText;
        box.AddChild(HearthlineUi.Label(_palette, _fonts, masteryText, 10, _palette.Gold, mono: true, wrap: true));

        box.AddChild(HearthlineUi.Label(_palette, _fonts, "OBJECTIVES", 10, _palette.Gold, mono: true));
        foreach (var objective in selectedMission.Objectives)
        {
            var marker = objective.Primary ? "★ PRIMARY" : "☆ BONUS";
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"{marker}  —  {objective.Description}", 11, _palette.Text, wrap: true));
        }

        // Roster preview read directly from the v3 map's slot-0 allowlist.
        var rosterPreview = BuildRosterPreview(selectedMission, missionList);
        RosterPreviewSummary = rosterPreview.Summary;
        NewUnlocksSummary = rosterPreview.NewUnlocks;
        box.AddChild(HearthlineUi.Label(_palette, _fonts, "ROSTER PREVIEW", 10, _palette.Gold, mono: true));
        box.AddChild(HearthlineUi.Label(_palette, _fonts, rosterPreview.Summary, 10, _palette.Text, wrap: true));
        if (!string.IsNullOrWhiteSpace(rosterPreview.Units))
        {
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Units: {rosterPreview.Units}", 10, _palette.Muted, wrap: true));
        }

        if (!string.IsNullOrWhiteSpace(rosterPreview.Buildings))
        {
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Structures: {rosterPreview.Buildings}", 10, _palette.Muted, wrap: true));
        }

        box.AddChild(HearthlineUi.Label(
            _palette,
            _fonts,
            $"NEW THIS MISSION: {(string.IsNullOrWhiteSpace(rosterPreview.NewUnlocks) ? "Cumulative roster — no new unlocks" : rosterPreview.NewUnlocks)}",
            10,
            rosterPreview.NewUnlocks.Length > 0 ? _palette.Jade : _palette.Muted,
            wrap: true));

        var playerForce = selectedMission.PlayerStartingUnits is { Count: > 0 }
            ? string.Join(", ", selectedMission.PlayerStartingUnits.Select(id => _library.Catalog.GetUnit(id).Name))
            : "standard landing party";
        var enemyForce = selectedMission.EnemyStartingUnits is { Count: > 0 }
            ? string.Join(", ", selectedMission.EnemyStartingUnits.Select(id => _library.Catalog.GetUnit(id).Name))
            : "standard garrison";
        box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Your starting force: {playerForce}\nEnemy: {enemyForce}", 10, _palette.Muted, wrap: true));

        if (selectedMission.MissionOutcomes.Count > 0)
        {
            var recordedOutcomeId = progress.GetOutcome(selectedMission.Id);
            var resolvedOutcome = recordedOutcomeId is null ? null : selectedMission.FindOutcome(recordedOutcomeId);
            var outcomeText = resolvedOutcome is not null
                ? $"Outcome: {resolvedOutcome.Name} — {resolvedOutcome.Description}"
                : $"Branch outcomes: {string.Join(" / ", selectedMission.MissionOutcomes.Select(outcome => outcome.Name))}";
            box.AddChild(HearthlineUi.Label(_palette, _fonts, outcomeText, 10, _palette.Gold, wrap: true));
        }

        if (selectedMission.RequiredMissionIds.Count > 0)
        {
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Requires completed: {string.Join(", ", selectedMission.RequiredMissionIds)}", 10, _palette.Muted, mono: true, wrap: true));
        }

        var deploy = HearthlineUi.Button(_palette, _fonts,
            missionUnlocked ? "DEPLOY TO MISSION" : "MISSION LOCKED",
            () => _startMission(selectedIndex),
            primary: missionUnlocked,
            displayFont: true,
            fontSize: 16);
        deploy.Disabled = !missionUnlocked;
        deploy.CustomMinimumSize = new Vector2(0, 44);
        deploy.TooltipText = missionUnlocked ? "Start this mission (Enter)" : "Complete the required mission or branch path first.";
        box.AddChild(deploy);
        ButtonCount++;

        var hint = HearthlineUi.Label(_palette, _fonts, "Click a constellation node, choose a difficulty, then Deploy (or Enter). Esc returns to Main Menu.", 11, _palette.Muted, mono: true);
        hint.Position = new Vector2(28, 700);
        _dynamicRoot.AddChild(hint);
    }

    private void BuildHingeChronicle(CampaignProgress progress)
    {
        if (_dynamicRoot is null || _catalog is null || _library is null)
        {
            return;
        }

        var echoFlags = progress.BuildCampaignLedgerFlags();
        HingeEchoFlagCount = echoFlags.Keys.Count(key =>
            key.StartsWith("campaign.completed.", StringComparison.Ordinal));
        HingeColumnHeaders = string.Join(" | ", HingeRaceOrder.Select(HingeRaceLabel));

        var panel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.88f));
        panel.Position = new Vector2(28, 82);
        panel.Size = new Vector2(1224, 618);
        _dynamicRoot.AddChild(panel);
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);
        var rootBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rootBox.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(rootBox);
        rootBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            $"FOUR SIDES OF THE SAME MINUTE  ·  {HingeEventsRendered} hinge events / {_catalog.HingeEvents.Count} canonical  ·  " +
            $"Perspective Echo flags ready: {HingeEchoFlagCount}",
            11, _palette.Gold, mono: true, wrap: true));
        rootBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            "Every shared landmark is witnessed from conflicting registers. Completed accounts inject campaign.completed.<missionId> = 1 for Perspective Echo dialogue when another race replays the same minute.",
            10, _palette.Muted, mono: true, wrap: true));

        var eventTitles = new List<string>();
        foreach (var hinge in _catalog.HingeEvents)
        {
            eventTitles.Add(hinge.Name);
            var card = HearthlineUi.Panel(_palette,
                new Color(_palette.PanelSolid, 0.92f),
                new Color(_palette.Gold, 0.35f), 1, 8);
            card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            rootBox.AddChild(card);
            var cardBox = new VBoxContainer();
            cardBox.AddThemeConstantOverride("separation", 5);
            card.AddChild(cardBox);
            var heading = new HBoxContainer();
            heading.AddThemeConstantOverride("separation", 10);
            cardBox.AddChild(heading);
            heading.AddChild(HearthlineUi.Label(_palette, _fonts, hinge.Name, 15, _palette.GoldBright, display: true));
            var anchors = hinge.SharedAnchors is { Count: > 0 }
                ? string.Join(" · ", hinge.SharedAnchors)
                : "shared landmark unrecorded";
            heading.AddChild(HearthlineUi.Label(_palette, _fonts, $"ANCHORS: {anchors}", 9, _palette.Teal, mono: true));
            if (!string.IsNullOrWhiteSpace(hinge.Description))
            {
                cardBox.AddChild(HearthlineUi.Label(_palette, _fonts, hinge.Description!, 10, _palette.Muted, wrap: true));
            }

            var columns = new HBoxContainer();
            columns.AddThemeConstantOverride("separation", 8);
            columns.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            cardBox.AddChild(columns);
            var perspectives = hinge.Perspectives ?? Array.Empty<HingeEventPerspective>();
            foreach (var race in HingeRaceOrder)
            {
                var column = new VBoxContainer
                {
                    CustomMinimumSize = new Vector2(276, 0),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill
                };
                column.AddThemeConstantOverride("separation", 4);
                columns.AddChild(column);
                column.AddChild(HearthlineUi.Label(_palette, _fonts,
                    HingeRaceLabel(race).ToUpperInvariant(), 10, CampaignRaceAccent(race), mono: true));
                var racePerspectives = perspectives
                    .Where(perspective => string.Equals(perspective.Race, race, StringComparison.Ordinal))
                    .ToArray();
                if (racePerspectives.Length == 0)
                {
                    column.AddChild(HearthlineUi.Label(_palette, _fonts,
                        "No recorded perspective in this chronicle.", 9, new Color(_palette.Muted, 0.75f), wrap: true));
                    continue;
                }

                foreach (var perspective in racePerspectives)
                {
                    var missionIndex = FindMissionIndexById(perspective.MissionId);
                    var mission = missionIndex >= 0 ? _catalog.Missions[missionIndex] : null;
                    var unlocked = mission is not null && progress.IsUnlocked(_catalog, perspective.MissionId);
                    var completed = progress.IsCompleted(perspective.MissionId);
                    var title = mission?.Name ?? perspective.MissionId;
                    var note = completed
                        ? $"Ledger: {OutcomeNote(progress, mission, perspective.MissionId)} · Echo flag campaign.completed.{perspective.MissionId}=1"
                        : unlocked
                            ? "Ledger: awaiting witness — Perspective Echo will arm on victory."
                            : $"Locked by progression · {perspective.MissionId}";
                    column.AddChild(HearthlineUi.Label(_palette, _fonts, $"{title} · {perspective.MissionId}", 10,
                        completed ? _palette.Jade : unlocked ? _palette.Gold : _palette.Muted, wrap: true));
                    if (!string.IsNullOrWhiteSpace(perspective.Label))
                    {
                        column.AddChild(HearthlineUi.Label(_palette, _fonts, perspective.Label!, 9, _palette.Text, wrap: true));
                    }

                    column.AddChild(HearthlineUi.Label(_palette, _fonts, note, 8, _palette.Muted, mono: true, wrap: true));
                    var launch = TrackButton(
                        unlocked ? "LAUNCH PERSPECTIVE" : "PERSPECTIVE LOCKED",
                        () =>
                        {
                            if (missionIndex >= 0)
                            {
                                _startMission(missionIndex);
                            }
                        },
                        primary: unlocked && completed,
                        fontSize: 9);
                    launch.Disabled = !unlocked || missionIndex < 0;
                    launch.CustomMinimumSize = new Vector2(0, 30);
                    column.AddChild(launch);
                    HingePerspectiveButtonCount++;
                }
            }

            HingeEventsRendered++;
        }

        HingeEventTitles = eventTitles.ToArray();
        if (HingeEventsRendered == 0)
        {
            rootBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                "No Hinge Events are declared in this campaign manifest.", 11, _palette.Muted, wrap: true));
        }
    }

    private void BuildMarginWorkshop()
    {
        if (_dynamicRoot is null)
        {
            return;
        }

        var panel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.90f));
        panel.Position = new Vector2(28, 82);
        panel.Size = new Vector2(1224, 618);
        _dynamicRoot.AddChild(panel);
        var rootBox = new VBoxContainer();
        rootBox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(rootBox);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        rootBox.AddChild(topRow);
        topRow.AddChild(HearthlineUi.Label(_palette, _fonts,
            "MARGIN WORKSHOP  ·  community .vccamp packs in user://campaigns/<campaign-id>/",
            11, _palette.Gold, mono: true));
        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topRow.AddChild(spacer);
        var import = TrackButton("IMPORT .VCCAMP", () =>
            {
                _extras.ImportCampaignPack?.Invoke();
            },
            primary: true, fontSize: 10, display: true);
        import.CustomMinimumSize = new Vector2(168, 32);
        topRow.AddChild(import);
        var refresh = TrackButton("REFRESH", () => Refresh(), fontSize: 10, display: true);
        refresh.CustomMinimumSize = new Vector2(96, 32);
        topRow.AddChild(refresh);
        rootBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            "Every import runs full CampaignPackArchive sandbox validation (zip-slip, extensions, PNG caps, 25 MiB cap) and MapValidator before installation. Custom progress is isolated per campaign ID.",
            9, _palette.Muted, mono: true, wrap: true));
        if (!string.IsNullOrWhiteSpace(WorkshopStatus))
        {
            rootBox.AddChild(HearthlineUi.Label(_palette, _fonts, WorkshopStatus, 10, _palette.Jade, mono: true, wrap: true));
        }

        var campaigns = _extras.GetCustomCampaigns?.Invoke() ?? Array.Empty<CustomCampaignInfo>();
        WorkshopCampaignCount = campaigns.Count;
        if (campaigns.Count == 0)
        {
            rootBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                "No custom campaigns installed yet. Import a .vccamp pack (for example data/campaigns/samples/hearthline_margin_tale.vccamp) to open the Margin Workshop.",
                12, _palette.Text, wrap: true));
            return;
        }

        var selectedId = _extras.GetSelectedCustomCampaignId?.Invoke();
        var selected = campaigns.FirstOrDefault(campaign => string.Equals(campaign.Id, selectedId, StringComparison.Ordinal))
                       ?? campaigns[0];
        SelectedWorkshopCampaignId = selected.Id;

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        rootBox.AddChild(body);
        var listPanel = HearthlineUi.Panel(_palette, new Color(0.06f, 0.09f, 0.13f, 0.92f), new Color(_palette.Teal, 0.4f), 1, 6);
        listPanel.CustomMinimumSize = new Vector2(330, 420);
        body.AddChild(listPanel);
        var listBox = new VBoxContainer();
        listBox.AddThemeConstantOverride("separation", 6);
        listPanel.AddChild(listBox);
        listBox.AddChild(HearthlineUi.Label(_palette, _fonts, $"INSTALLED PACKS ({campaigns.Count})", 9, _palette.Gold, mono: true));
        foreach (var campaign in campaigns)
        {
            string id = campaign.Id;
            var isSelected = string.Equals(campaign.Id, selected.Id, StringComparison.Ordinal);
            var button = TrackButton(
                $"{campaign.Title}  ·  {campaign.MissionCount} missions",
                () =>
                {
                    _extras.SelectCustomCampaign?.Invoke(id);
                    Refresh();
                },
                selected: isSelected,
                fontSize: 10);
            button.CustomMinimumSize = new Vector2(0, 42);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            listBox.AddChild(button);
            listBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                $"{campaign.Author} · v{campaign.Version} · {campaign.MapCount} map(s) · progress: campaign_progress_{campaign.Id}.json",
                8, _palette.Muted, mono: true, wrap: true));
        }

        var detailPanel = HearthlineUi.Panel(_palette, new Color(0.06f, 0.09f, 0.13f, 0.92f), new Color(_palette.Gold, 0.35f), 1, 6);
        detailPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(detailPanel);
        var detailBox = new VBoxContainer();
        detailBox.AddThemeConstantOverride("separation", 5);
        detailPanel.AddChild(detailBox);
        detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, selected.Title, 20, _palette.GoldBright, display: true, wrap: true));
        detailBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            $"{selected.Author} · v{selected.Version} · id: {selected.Id}", 10, _palette.Muted, mono: true));
        if (!string.IsNullOrWhiteSpace(selected.Description))
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, selected.Description!, 11, _palette.Text, wrap: true));
        }

        var locales = selected.Locales.Count > 0 ? selected.Locales : new[] { "en" };
        WorkshopLocaleCount = locales.Count;
        var currentLocale = _extras.GetCustomLocale?.Invoke(selected) ?? "en";
        var localeRow = new HBoxContainer();
        localeRow.AddThemeConstantOverride("separation", 6);
        detailBox.AddChild(localeRow);
        localeRow.AddChild(HearthlineUi.Label(_palette, _fonts, "LOCALE OVERLAY:", 9, _palette.Gold, mono: true));
        foreach (var locale in locales)
        {
            string chosen = locale;
            var isCurrent = string.Equals(currentLocale, chosen, StringComparison.OrdinalIgnoreCase);
            var localeButton = TrackButton(
                chosen.ToUpperInvariant(),
                () =>
                {
                    _extras.SetCustomLocale?.Invoke(selected.Id, chosen);
                    Refresh();
                },
                selected: isCurrent,
                fontSize: 9);
            localeButton.CustomMinimumSize = new Vector2(64, 28);
            localeRow.AddChild(localeButton);
        }

        localeRow.AddChild(HearthlineUi.Label(_palette, _fonts,
            $"strings/{currentLocale}.json  →  fallback strings/en.json  →  canonical English",
            9, _palette.Muted, mono: true));

        var codexTitles = _extras.GetCustomCodexTitles?.Invoke(selected) ?? Array.Empty<string>();
        if (codexTitles.Count > 0)
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                $"CUSTOM CODEX: {string.Join(" · ", codexTitles)}",
                9, _palette.Teal, mono: true, wrap: true));
        }

        detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "MISSIONS", 9, _palette.Gold, mono: true));
        var missions = _extras.GetCustomMissions?.Invoke(selected) ??
                       selected.MissionIds.Select(id => new WorkshopMissionItem(id, id, true, false)).ToArray();
        WorkshopMissionCount = missions.Count;
        foreach (var item in missions)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            detailBox.AddChild(row);
            var status = item.Completed ? "★ COMPLETED" : item.Unlocked ? "AVAILABLE" : "LOCKED";
            var color = item.Completed ? _palette.Jade : item.Unlocked ? _palette.Gold : _palette.Muted;
            var label = HearthlineUi.Label(_palette, _fonts, $"{item.Name}  ·  {item.Id}  ·  {status}", 11, color, wrap: true);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(label);
            string missionId = item.Id;
            string campaignId = selected.Id;
            var launch = TrackButton(
                "LAUNCH",
                () =>
                {
                    _extras.LaunchCustomMission?.Invoke(campaignId, missionId);
                },
                primary: item.Unlocked,
                fontSize: 10,
                display: true);
            launch.Disabled = !item.Unlocked;
            launch.CustomMinimumSize = new Vector2(120, 30);
            row.AddChild(launch);
        }

        detailBox.AddChild(HearthlineUi.Label(_palette, _fonts,
            $"Isolated progress file: campaign_progress_{selected.Id}.json  ·  built-in campaign progress is never modified.",
            9, _palette.Muted, mono: true, wrap: true));
    }

    private int FindMissionIndexById(string missionId)
    {
        if (_catalog is null)
        {
            return -1;
        }

        for (var i = 0; i < _catalog.Missions.Count; i++)
        {
            if (string.Equals(_catalog.Missions[i].Id, missionId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static string OutcomeNote(
        CampaignProgress progress,
        CampaignMissionDefinition? mission,
        string missionId)
    {
        var outcomeId = progress.GetOutcome(missionId);
        if (outcomeId is null)
        {
            return "witnessed, no outcome recorded";
        }

        var outcome = mission?.FindOutcome(outcomeId);
        return outcome is not null ? $"{outcome.Name} ({outcomeId})" : outcomeId;
    }

    private static string HingeRaceLabel(string raceId) => raceId switch
    {
        "earthans" => "Earthans",
        "choir" => "Choir",
        "rorgh" => "Rorgh",
        "unwritten" => "Unwritten",
        _ => raceId
    };

    private CampaignDifficulty GetMissionDifficulty(CampaignProgress progress, string missionId)
    {
        if (_getDifficulty is not null)
        {
            return _getDifficulty(missionId);
        }

        return progress.MissionDifficulties.TryGetValue(missionId, out var difficulty)
            ? difficulty
            : CampaignDifficulty.Standard;
    }

    private (string Summary, string Units, string Buildings, string NewUnlocks) BuildRosterPreview(
        CampaignMissionDefinition mission,
        IReadOnlyList<CampaignMissionDefinition> groupMissions)
    {
        if (_library is null)
        {
            return ("Unavailable", string.Empty, string.Empty, string.Empty);
        }

        MatchScenario scenario;
        try
        {
            scenario = _library.GetScenario(mission.ScenarioId);
        }
        catch (KeyNotFoundException)
        {
            return ("Unavailable", string.Empty, string.Empty, string.Empty);
        }

        var slot = scenario.PlayerSlots.OrderBy(candidate => candidate.Slot).FirstOrDefault(candidate => candidate.Slot == 0)
                   ?? scenario.PlayerSlots.OrderBy(candidate => candidate.Slot).FirstOrDefault();
        var roster = slot?.Roster;
        var units = roster?.Units ?? Array.Empty<string>();
        var buildings = roster?.Buildings ?? Array.Empty<string>();
        var upgrades = roster?.Upgrades ?? Array.Empty<string>();
        var addons = roster?.Addons ?? Array.Empty<string>();

        var previousIds = FindPredecessorMissionIds(mission, groupMissions);
        var previousUnits = new HashSet<string>(StringComparer.Ordinal);
        var previousBuildings = new HashSet<string>(StringComparer.Ordinal);
        var previousUpgrades = new HashSet<string>(StringComparer.Ordinal);
        var previousAddons = new HashSet<string>(StringComparer.Ordinal);
        foreach (var predecessorId in previousIds)
        {
            var predecessor = _catalog?.Missions.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, predecessorId, StringComparison.Ordinal));
            if (predecessor is null)
            {
                continue;
            }

            try
            {
                var previousScenario = _library.GetScenario(predecessor.ScenarioId);
                var previousRoster = previousScenario.PlayerSlots
                    .OrderBy(candidate => candidate.Slot)
                    .FirstOrDefault(candidate => candidate.Slot == 0)?.Roster;
                if (previousRoster is null)
                {
                    continue;
                }

                previousUnits.UnionWith(previousRoster.Units ?? Array.Empty<string>());
                previousBuildings.UnionWith(previousRoster.Buildings ?? Array.Empty<string>());
                previousUpgrades.UnionWith(previousRoster.Upgrades ?? Array.Empty<string>());
                previousAddons.UnionWith(previousRoster.Addons ?? Array.Empty<string>());
            }
            catch (KeyNotFoundException)
            {
            }
        }

        var newIds = new List<string>();
        bool IsNew(string kind, string id, HashSet<string> previous) =>
            previous.Count == 0 && previousIds.Count == 0 || !previous.Contains(id);
        foreach (var unit in units)
        {
            if (IsNew("units", unit, previousUnits))
            {
                newIds.Add(NameForRosterId("units", unit));
            }
        }

        foreach (var building in buildings)
        {
            if (IsNew("buildings", building, previousBuildings))
            {
                newIds.Add(NameForRosterId("buildings", building));
            }
        }

        foreach (var upgrade in upgrades)
        {
            if (IsNew("upgrades", upgrade, previousUpgrades))
            {
                newIds.Add(NameForRosterId("upgrades", upgrade));
            }
        }

        foreach (var addon in addons)
        {
            if (IsNew("addons", addon, previousAddons))
            {
                newIds.Add(NameForRosterId("addons", addon));
            }
        }

        var summary =
            $"{units.Count} units  ·  {buildings.Count} structures  ·  {upgrades.Count} tech  ·  {addons.Count} add-ons allowed";
        var unitNames = string.Join(", ", units.Select(unit => NameForRosterId("units", unit)));
        var buildingNames = string.Join(", ", buildings.Select(building => NameForRosterId("buildings", building)));
        return (summary, unitNames, buildingNames, string.Join(", ", newIds));
    }

    private IReadOnlyList<string> FindPredecessorMissionIds(
        CampaignMissionDefinition mission,
        IReadOnlyList<CampaignMissionDefinition> groupMissions)
    {
        if (_catalog is null)
        {
            return Array.Empty<string>();
        }

        if (string.Equals(mission.EffectiveGroupId, "finale", StringComparison.Ordinal))
        {
            var raceEnding = $"{mission.RaceId}.06";
            return _catalog.Missions.Any(candidate =>
                string.Equals(candidate.Id, raceEnding, StringComparison.Ordinal))
                ? new[] { raceEnding }
                : Array.Empty<string>();
        }

        var incoming = _catalog.GetUnlockingOutcomes(mission.Id)
            .Select(unlock => unlock.Mission.Id)
            .Where(id => !string.Equals(id, mission.Id, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (incoming.Length > 0)
        {
            return incoming;
        }

        var ordered = groupMissions
            .OrderBy(candidate => GraphOrder(candidate))
            .ThenBy(candidate => candidate.Id, StringComparer.Ordinal)
            .ToArray();
        var index = Array.FindIndex(ordered, candidate =>
            string.Equals(candidate.Id, mission.Id, StringComparison.Ordinal));
        return index > 0 ? new[] { ordered[index - 1].Id } : Array.Empty<string>();
    }

    private string NameForRosterId(string kind, string id)
    {
        if (_library is null)
        {
            return id;
        }

        try
        {
            return kind switch
            {
                "units" => _library.Catalog.GetUnit(id).Name,
                "buildings" => _library.Catalog.GetBuilding(id).Name,
                "upgrades" => _library.Catalog.GetUpgrade(id).Name,
                "addons" => _library.Catalog.GetAddon(id).Name,
                _ => id
            };
        }
        catch (KeyNotFoundException)
        {
            return id;
        }
    }

    private static string DifficultyName(CampaignDifficulty difficulty) => difficulty switch
    {
        CampaignDifficulty.Story => "Story",
        CampaignDifficulty.Standard => "Standard",
        CampaignDifficulty.Veteran => "Veteran",
        CampaignDifficulty.Master => "Hearthline Master",
        _ => difficulty.ToString()
    };

    private static string FormatTicks(int ticks)
    {
        var seconds = ticks / 20;
        return $"{seconds / 60}:{seconds % 60:00} ({ticks}t)";
    }

    private static string MissionSuffix(string missionId) =>
        missionId.Contains('.') ? missionId[(missionId.LastIndexOf('.') + 1)..] : missionId;

    private static (int Stage, int Lane, int BranchDepth) ParseMissionSuffix(string missionId)
    {
        var suffix = MissionSuffix(missionId);
        var digitEnd = 0;
        while (digitEnd < suffix.Length && char.IsDigit(suffix[digitEnd]))
        {
            digitEnd++;
        }

        var stage = digitEnd > 0 && int.TryParse(suffix[..digitEnd], out var parsed) ? parsed : 0;
        var lane = 0;
        var depth = 0;
        if (digitEnd < suffix.Length)
        {
            var tail = suffix[digitEnd..].ToLowerInvariant();
            if (tail.StartsWith('a'))
            {
                lane = -1;
                depth = 1;
            }
            else if (tail.StartsWith('b'))
            {
                lane = 1;
                depth = 1;
            }

            if (depth > 0 && tail.Length > 1 && int.TryParse(tail[1..], out var parsedDepth) && parsedDepth > 1)
            {
                depth = parsedDepth;
            }
        }

        return (stage, lane, depth);
    }

    private static int GraphOrder(CampaignMissionDefinition mission)
    {
        var parsed = ParseMissionSuffix(mission.Id);
        var order = mission.Order ?? parsed.Stage;
        return order * 100 + parsed.Stage * 10 + (parsed.Lane == -1 ? 1 : parsed.Lane == 1 ? 2 : 0) + parsed.BranchDepth;
    }

    private static int GraphColumn(CampaignMissionDefinition mission, int maxBranchDepth, bool finale)
    {
        var parsed = ParseMissionSuffix(mission.Id);
        if (finale)
        {
            return mission.Order ?? parsed.Stage;
        }

        if (parsed.BranchDepth > 0 && parsed.Stage == 5)
        {
            return 5 + Math.Max(0, parsed.BranchDepth - 1);
        }

        if (parsed.Stage <= 5)
        {
            return parsed.Stage;
        }

        return 5 + Math.Max(1, maxBranchDepth) + (parsed.Stage - 6);
    }

    private sealed record NodePlacement(Vector2 Center, float Diameter, float SpacingX);

    private static Dictionary<string, NodePlacement> BuildGraphLayout(
        IReadOnlyList<CampaignMissionDefinition> missions,
        string groupId)
    {
        var finale = string.Equals(groupId, "finale", StringComparison.Ordinal);
        var maxDepth = missions
            .Select(mission => ParseMissionSuffix(mission.Id).BranchDepth)
            .DefaultIfEmpty(0)
            .Max();
        var columns = missions.ToDictionary(
            mission => mission.Id,
            mission => GraphColumn(mission, maxDepth, finale),
            StringComparer.OrdinalIgnoreCase);
        var maxColumn = columns.Values.DefaultIfEmpty(0).Max();
        var columnCount = maxColumn + 1;
        var lanes = missions
            .Select(mission => finale ? 0 : ParseMissionSuffix(mission.Id).Lane)
            .Distinct()
            .OrderBy(lane => lane)
            .ToArray();
        var hasBranches = lanes.Length > 1;
        var diameter = columnCount <= 5 ? 64f : columnCount <= 7 ? 58f : columnCount <= 8 ? 52f : 46f;
        const float hostWidth = 530f;
        const float horizontalMargin = 44f;
        var usableWidth = hostWidth - horizontalMargin * 2f;
        var spacingX = columnCount > 1 ? usableWidth / (columnCount - 1) : 0f;
        if (columnCount > 1 && spacingX < diameter + 6f)
        {
            diameter = MathF.Max(34f, spacingX - 6f);
        }

        var centerY = hasBranches ? 248f : 252f;
        var laneSpacing = hasBranches ? 114f : 0f;
        var result = new Dictionary<string, NodePlacement>(StringComparer.OrdinalIgnoreCase);
        foreach (var mission in missions)
        {
            var column = columns[mission.Id];
            var parsed = ParseMissionSuffix(mission.Id);
            var lane = finale ? 0 : parsed.Lane;
            var x = columnCount > 1
                ? horizontalMargin + column * spacingX
                : hostWidth * 0.5f;
            var y = centerY + lane * laneSpacing;
            result[mission.Id] = new NodePlacement(
                new Vector2(x, y),
                diameter,
                columnCount > 1 ? spacingX : hostWidth);
        }

        return result;
    }

    private static Color CampaignRaceAccent(string raceId) => raceId switch
    {
        "earthans" => new Color("E6B85C"),
        "choir" => new Color("7FE0A5"),
        "rorgh" => new Color("FFE29A"),
        "unwritten" => new Color("5AD2E6"),
        _ => new Color("D6DCE2")
    };

    private partial class CampaignGraphCanvas : Control
    {
        public UiPalette Palette { get; set; } = UiPalette.Create(false);
        private Dictionary<string, Rect2> _nodes = new();
        private List<(Vector2 From, Vector2 To, bool Highlight)> _links = new();

        public void Configure(Dictionary<string, Rect2> nodes, List<(Vector2 From, Vector2 To, bool Highlight)> links)
        {
            _nodes = nodes;
            _links = links;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var size = Size == Vector2.Zero ? new Vector2(540, 532) : Size;
            // Subtle star chart grid.
            for (var i = 1; i < 9; i++)
            {
                var x = size.X * i / 9f;
                DrawLine(new Vector2(x, 0), new Vector2(x, size.Y), new Color(Palette.PanelBorder, 0.25f), 1f);
            }

            for (var i = 1; i < 9; i++)
            {
                var y = size.Y * i / 9f;
                DrawLine(new Vector2(0, y), new Vector2(size.X, y), new Color(Palette.PanelBorder, 0.25f), 1f);
            }

            DrawArc(size * new Vector2(0.5f, 0.45f), 170f, 0f, MathF.Tau, 64, new Color(Palette.Gold, 0.12f), 1.2f);
            DrawArc(size * new Vector2(0.5f, 0.45f), 118f, 0f, MathF.Tau, 48, new Color(Palette.Teal, 0.10f), 1f);
            foreach (var link in _links)
            {
                var color = link.Highlight ? new Color(Palette.Jade, 0.85f) : new Color(Palette.Gold, 0.45f);
                DrawLine(link.From, link.To, color, link.Highlight ? 2.2f : 1.6f, true);
            }

            foreach (var rect in _nodes.Values)
            {
                var center = rect.GetCenter();
                DrawArc(center, 37f, 0f, MathF.Tau, 28, new Color(Palette.Gold, 0.18f), 1.2f);
                DrawArc(center, 42f, 0f, MathF.Tau, 24, new Color(Palette.Teal, 0.10f), 1f);
                DrawCircle(center, 2.5f, new Color(Palette.Gold, 0.45f));
            }
        }
    }
}
