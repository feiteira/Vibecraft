using Godot;
using Vibecraft.Sim.Match;

namespace Vibecraft.Client.UI;

public partial class CampaignHubView : Control
{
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
    private Control? _dynamicRoot;
    private bool _built;
    public int ButtonCount { get; private set; }
    public int NodeOverlapCount { get; private set; }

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
        Func<CampaignMissionDefinition, Texture2D?> portraitLookup)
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
        var title = HearthlineUi.Label(_palette, _fonts, "CAMPAIGN — THE HEARTHLINE", 25, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(198, 20);
        _dynamicRoot.AddChild(title);
        var completion = HearthlineUi.Label(_palette, _fonts,
            $"{progress.CompletedMissionIds.Count}/{_catalog.Missions.Count} missions completed  ·  Branch outcomes & progression saved locally",
            12, _palette.Muted, mono: true);
        completion.Position = new Vector2(720, 28);
        _dynamicRoot.AddChild(completion);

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

        var nodeRects = new Dictionary<string, Rect2>(StringComparer.OrdinalIgnoreCase);
        var positions = new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase);
        const float nodeDiameter = 62f;
        foreach (var (mission, index) in groupMissionsList)
        {
            var suffix = mission.Id.Contains('.') ? mission.Id[(mission.Id.LastIndexOf('.') + 1)..] : mission.Id;
            var center = GraphNodeCenter(suffix, groupId);
            positions[mission.Id] = center;
            nodeRects[mission.Id] = new Rect2(
                center - new Vector2(nodeDiameter * 0.5f, nodeDiameter * 0.5f),
                new Vector2(nodeDiameter, nodeDiameter));
        }

        var links = new List<(Vector2 From, Vector2 To, bool Highlight)>();
        foreach (var (mission, index) in groupMissionsList)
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
                // Sequence link to the next higher mission when no explicit outcome branch exists.
                var ordered = groupMissionsList.OrderByDescending(pair => GraphOrder(pair.mission.Id, groupId)).ToArray();
                var found = false;
                foreach (var candidate in ordered)
                {
                    if (GraphOrder(candidate.mission.Id, groupId) > GraphOrder(mission.Id, groupId))
                    {
                        targetIds = new[] { candidate.mission.Id };
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    continue;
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
            var completed = progress.IsCompleted(mission.Id);
            var unlocked = progress.IsUnlocked(_catalog, mission.Id);
            var selected = index == selectedIndex;
            var suffix = mission.Id.Contains('.') ? mission.Id[(mission.Id.LastIndexOf('.') + 1)..] : mission.Id;
            var badge = suffix.ToUpperInvariant();
            var node = HearthlineUi.Button(_palette, _fonts, badge, () => _selectIndex(index), fontSize: 14, displayFont: true);
            ButtonCount++;
            node.Position = nodeRects[mission.Id].Position;
            node.Size = nodeRects[mission.Id].Size;
            node.ClipText = false;
            node.TooltipText = $"{mission.Name} — {(completed ? "Completed" : unlocked ? "Available" : "Locked")}";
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

            // Mission name neatly centered beneath the circular star-node.
            var center = positions[mission.Id];
            var nameLabel = HearthlineUi.Label(
                _palette,
                _fonts,
                mission.Name,
                9,
                unlocked ? _palette.Text : new Color(_palette.Muted, 0.62f),
                wrap: true);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.Position = new Vector2(center.X - 42f, center.Y + 34f);
            nameLabel.Size = new Vector2(84f, 30f);
            nameLabel.ClipText = true;
            graphHost.AddChild(nameLabel);
        }

        var graphHint = HearthlineUi.Label(_palette, _fonts, "Constellation nodes follow the branch graph: 01 → 02 → 03 → 04 → 05a / 05b → 06", 10, _palette.Muted, mono: true);
        graphHint.Position = new Vector2(14, 518);
        graphHost.AddChild(graphHint);

        // Right dossier panel.
        var selectedMission = _catalog.Missions[Math.Clamp(selectedIndex, 0, _catalog.Missions.Count - 1)];
        var missionAccent = CampaignRaceAccent(selectedMission.RaceId);
        var dossier = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.90f), new Color(missionAccent, 0.7f), 1, 8);
        dossier.Position = new Vector2(608, 126);
        dossier.Size = new Vector2(644, 566);
        _dynamicRoot.AddChild(dossier);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        dossier.AddChild(box);

        var raceName = _library.Catalog.GetRace(selectedMission.RaceId).Name;
        var enemyName = _library.Catalog.GetRace(selectedMission.EnemyRace).Name;
        var groupLabel = selectedMission.EffectiveGroupId == "finale" ? "Finale" : raceName;
        var missionCompleted = progress.IsCompleted(selectedMission.Id);
        var missionUnlocked = progress.IsUnlocked(_catalog, selectedMission.Id);
        var missionState = missionCompleted ? "COMPLETED" : missionUnlocked ? "AVAILABLE" : "LOCKED";

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 14);
        box.AddChild(topRow);
        var topText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topText.AddThemeConstantOverride("separation", 4);
        topRow.AddChild(topText);
        topText.AddChild(HearthlineUi.Label(_palette, _fonts, $"{groupLabel}  ·  {selectedMission.Name}", 22, missionCompleted ? _palette.Jade : missionUnlocked ? _palette.Gold : _palette.Muted, display: true, wrap: true));
        var stateLabel = HearthlineUi.Label(_palette, _fonts, $"{missionState}   ·   Play as {raceName}   ·   vs {enemyName} ×{selectedMission.EnemyAiCount}   ·   AI: {selectedMission.AiDifficulty}", 11, _palette.Muted, mono: true, wrap: true);
        topText.AddChild(stateLabel);
        var scenario = _library.GetScenario(selectedMission.ScenarioId);
        topText.AddChild(HearthlineUi.Label(_palette, _fonts, $"Map: {scenario.Name}  ·  Triggers: {selectedMission.Triggers?.Count ?? 0}", 11, _palette.Muted, mono: true));

        var portraitBorder = HearthlineUi.Panel(_palette, new Color("070C13"), new Color(missionAccent, 0.85f), 2, 6);
        portraitBorder.CustomMinimumSize = new Vector2(136, 136);
        topRow.AddChild(portraitBorder);
        var portraitTexture = _portraitLookup(selectedMission);
        if (portraitTexture is not null)
        {
            var portrait = new TextureRect
            {
                Texture = portraitTexture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(114, 114),
                MouseFilter = MouseFilterEnum.Ignore
            };
            portraitBorder.AddChild(portrait);
        }
        else
        {
            var noPortrait = HearthlineUi.Label(_palette, _fonts, raceName[..1].ToUpperInvariant(), 42, new Color(missionAccent, 0.8f), display: true);
            noPortrait.HorizontalAlignment = HorizontalAlignment.Center;
            noPortrait.VerticalAlignment = VerticalAlignment.Center;
            portraitBorder.AddChild(noPortrait);
        }

        box.AddChild(HearthlineUi.Rect(new Color(missionAccent, 0.45f), 0, 0, 610, 1f));
        var briefing = HearthlineUi.Label(_palette, _fonts, selectedMission.Briefing, 13, _palette.Text, wrap: true);
        briefing.CustomMinimumSize = new Vector2(0, 64);
        box.AddChild(briefing);

        box.AddChild(HearthlineUi.Label(_palette, _fonts, "OBJECTIVES", 11, _palette.Gold, mono: true));
        foreach (var objective in selectedMission.Objectives)
        {
            var marker = objective.Primary ? "★ PRIMARY" : "☆ BONUS";
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"{marker}  —  {objective.Description}", 12, _palette.Text, wrap: true));
        }

        var playerForce = selectedMission.PlayerStartingUnits is { Count: > 0 }
            ? string.Join(", ", selectedMission.PlayerStartingUnits.Select(id => _library.Catalog.GetUnit(id).Name))
            : "standard landing party";
        var enemyForce = selectedMission.EnemyStartingUnits is { Count: > 0 }
            ? string.Join(", ", selectedMission.EnemyStartingUnits.Select(id => _library.Catalog.GetUnit(id).Name))
            : "standard garrison";
        box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Your forces: {playerForce}\nEnemy: {enemyForce}", 11, _palette.Muted, wrap: true));

        if (selectedMission.MissionOutcomes.Count > 0)
        {
            var recordedOutcomeId = progress.GetOutcome(selectedMission.Id);
            var resolvedOutcome = recordedOutcomeId is null ? null : selectedMission.FindOutcome(recordedOutcomeId);
            var outcomeText = resolvedOutcome is not null
                ? $"Outcome: {resolvedOutcome.Name} — {resolvedOutcome.Description}"
                : $"Branch outcomes: {string.Join(" / ", selectedMission.MissionOutcomes.Select(outcome => outcome.Name))}";
            box.AddChild(HearthlineUi.Label(_palette, _fonts, outcomeText, 11, _palette.Gold, wrap: true));
        }

        if (selectedMission.RequiredMissionIds.Count > 0)
        {
            box.AddChild(HearthlineUi.Label(_palette, _fonts, $"Requires completed: {string.Join(", ", selectedMission.RequiredMissionIds)}", 11, _palette.Muted, mono: true, wrap: true));
        }

        var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        box.AddChild(spacer);
        var deploy = HearthlineUi.Button(_palette, _fonts,
            missionUnlocked ? "DEPLOY TO MISSION" : "MISSION LOCKED",
            () => _startMission(selectedIndex),
            primary: missionUnlocked,
            displayFont: true,
            fontSize: 17);
        deploy.Disabled = !missionUnlocked;
        deploy.CustomMinimumSize = new Vector2(0, 48);
        deploy.TooltipText = missionUnlocked ? "Start this mission (Enter)" : "Complete the required mission or branch path first.";
        box.AddChild(deploy);
        ButtonCount++;

        var hint = HearthlineUi.Label(_palette, _fonts, "Click a constellation node, then Deploy (or Enter). Esc returns to Main Menu.", 11, _palette.Muted, mono: true);
        hint.Position = new Vector2(28, 700);
        _dynamicRoot.AddChild(hint);
    }

    private static Vector2 GraphNodeCenter(string suffix, string groupId)
    {
        if (groupId == "finale")
        {
            return suffix switch
            {
                "01" => new Vector2(150f, 268f),
                "02" => new Vector2(278f, 242f),
                _ => new Vector2(402f, 264f)
            };
        }

        var (col, rowOffset) = suffix switch
        {
            "01" => (0, 0),
            "02" => (1, 0),
            "03" => (2, 0),
            "04" => (3, 0),
            "05a" => (4, -1),
            "05b" => (4, 1),
            "06" => (5, 0),
            _ => (0, 0)
        };
        var x = 54f + col * 83.5f;
        var y = rowOffset == 0
            ? 264f - MathF.Sin(col * 0.62f) * 17f
            : 264f + rowOffset * 128f;
        return new Vector2(x, y);
    }

    private static int GraphOrder(string missionId, string groupId)
    {
        var suffix = missionId.Contains('.') ? missionId[(missionId.LastIndexOf('.') + 1)..] : missionId;
        return suffix switch
        {
            "01" => 1,
            "02" => 2,
            "03" => 3,
            "04" => 4,
            "05a" => 5,
            "05b" => 6,
            "06" => 7,
            _ => 0
        };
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
