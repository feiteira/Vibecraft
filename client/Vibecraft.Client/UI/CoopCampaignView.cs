using Godot;

namespace Vibecraft.Client.UI;

public sealed record CoopCampaignCallbacks(
    Action OnBack,
    Action<string, string, string> OnHost,
    Action<string, string> OnJoin,
    Action OnLeave,
    Action OnStart,
    Action<bool> OnReady,
    Action<string> OnSelectMission,
    Action<string> OnDifficulty,
    Action<bool> OnAllowAiPartner,
    Action<int> OnCycleCommanderRace,
    Action OnCopyInvite,
    Action<string> OnChat);

public sealed record CoopMissionRow(
    string Id,
    string Name,
    string Act,
    string State,
    string OutcomeName,
    bool Selected);

public sealed record CoopCampaignViewState(
    string DeviceId,
    bool InRoom,
    bool IsHost,
    string RoomName,
    string RoomId,
    string Status,
    bool IsReady,
    bool CanStart,
    string ValidationError,
    string InviteCode,
    bool AllowAiPartner,
    string DifficultyOverride,
    string BranchLabel,
    int CompletedCount,
    string SelectedMissionId,
    IReadOnlyList<CoopMissionRow> Missions,
    string DossierTitle,
    string DossierAct,
    string LevelKind,
    string DossierBiome,
    string DossierRecap,
    string DossierBriefing,
    string Commander1Name,
    string Commander1Role,
    string Commander1Race,
    Texture2D? Commander1Portrait,
    string Commander2Name,
    string Commander2Role,
    string Commander2Race,
    Texture2D? Commander2Portrait,
    bool AllowRaceChoice,
    IReadOnlyList<string> ChatLines);

/// <summary>
/// Hearthline-styled 2-player online co-op campaign hub and staging room for
/// <em>The Two-Voice Register</em>. It is a thin view: all networking lives in
/// <c>Main.Multiplayer.cs</c>.
/// </summary>
public partial class CoopCampaignView : Control
{
    private const float CanvasWidth = 1280f;
    private const float CanvasHeight = 720f;
    private const float LeftX = 24f;
    private const float LeftW = 370f;
    private const float MidX = 408f;
    private const float MidW = 448f;
    private const float RightX = 870f;
    private const float RightW = 386f;
    private const float PanelTop = 78f;
    private const float PanelHeight = 548f;
    private const float ActionY = 638f;
    private const float ActionH = 62f;

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Texture2D? _backdrop;
    private CoopCampaignCallbacks? _callbacks;
    private Control? _dynamicRoot;
    private bool _built;
    private string _joinDraft = string.Empty;
    private string _chatDraft = string.Empty;
    private string _lastStateSignature = string.Empty;

    public int ButtonCount { get; private set; }

    public bool IsBuilt => _built;

    public void Configure(UiPalette palette, GameFonts fonts, Texture2D? backdrop, CoopCampaignCallbacks callbacks)
    {
        _palette = palette;
        _fonts = fonts;
        _backdrop = backdrop;
        _callbacks = callbacks;
        Build();
        _built = true;
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built)
        {
            _lastStateSignature = string.Empty;
            HearthlineUi.ClearChildren(this);
            Build();
        }
    }

    private Button Track(Button button)
    {
        ButtonCount++;
        return button;
    }

    private void Build()
    {
        ButtonCount = 0;
        HearthlineUi.ClearChildren(this);
        Position = Vector2.Zero;
        Size = new Vector2(CanvasWidth, CanvasHeight);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        if (_backdrop is not null)
        {
            AddChild(HearthlineUi.TextureRectFull(_backdrop, CanvasWidth, CanvasHeight));
        }

        AddChild(new CoopBackdropOverlay { Palette = _palette, MouseFilter = MouseFilterEnum.Ignore });

        _dynamicRoot = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(CanvasWidth, CanvasHeight),
            MouseFilter = MouseFilterEnum.Pass
        };
        AddChild(_dynamicRoot);

        // Static header controls sit above the dynamic body so panel shadows never
        // bleed into the title bar.
        var back = Track(HearthlineUi.Button(_palette, _fonts, "← MULTIPLAYER", () => _callbacks?.OnBack(), fontSize: 12, displayFont: true));
        back.Position = new Vector2(24, 15);
        back.Size = new Vector2(160, 36);
        AddChild(back);

        var title = HearthlineUi.Label(_palette, _fonts, "THE TWO-VOICE REGISTER", 20, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(202, 9);
        AddChild(title);

        var subtitle = HearthlineUi.Label(
            _palette,
            _fonts,
            "2-PLAYER CO-OP CAMPAIGN  ·  3 ACTS  ·  10 CHAPTERS",
            9,
            _palette.Gold,
            mono: true);
        subtitle.Position = new Vector2(204, 37);
        AddChild(subtitle);
    }

    public void Refresh(CoopCampaignViewState state)
    {
        if (!_built || _dynamicRoot is null)
        {
            return;
        }

        var signature = BuildStateSignature(state);
        if (signature == _lastStateSignature && _dynamicRoot.GetChildCount() > 0)
        {
            return;
        }

        _lastStateSignature = signature;
        ButtonCount = 0;
        HearthlineUi.ClearChildren(_dynamicRoot);

        BuildHeaderMeta(state);
        BuildMissionTree(state);
        BuildDossier(state);
        BuildConnectionPanel(state);
        BuildActionBar(state);
    }

    private static string BuildStateSignature(CoopCampaignViewState state)
    {
        var missions = string.Join('|', state.Missions.Select(m => $"{m.Id}:{m.State}:{m.OutcomeName}:{m.Selected}"));
        var chat = string.Join('\n', state.ChatLines.TakeLast(12));
        return $"{state.DeviceId}|{state.InRoom}|{state.IsHost}|{state.RoomId}|{state.RoomName}|{state.Status}|{state.IsReady}|{state.CanStart}|{state.ValidationError}|{state.InviteCode}|{state.AllowAiPartner}|{state.DifficultyOverride}|{state.BranchLabel}|{state.CompletedCount}|{state.SelectedMissionId}|{state.DossierTitle}|{state.DossierAct}|{state.LevelKind}|{state.DossierBiome}|{state.DossierRecap}|{state.DossierBriefing}|{state.Commander1Name}|{state.Commander1Role}|{state.Commander1Race}|{state.Commander2Name}|{state.Commander2Role}|{state.Commander2Race}|{state.AllowRaceChoice}|{missions}|{chat}";
    }

    private void BuildHeaderMeta(CoopCampaignViewState state)
    {
        var rawBranch = string.IsNullOrWhiteSpace(state.BranchLabel)
            ? "UNSET"
            : state.BranchLabel.ToUpperInvariant();
        var branchParts = rawBranch.Split(" / ", StringSplitOptions.RemoveEmptyEntries);
        var shortBranch = branchParts.Length > 1
            ? $"{branchParts[0]} +{branchParts.Length - 1} MORE"
            : rawBranch;
        var lineOneText = $"{state.CompletedCount} / {state.Missions.Count} CHAPTERS CLEARED   ·   BRANCH  {shortBranch}";
        var lineOne = AddClippedLabel(
            _dynamicRoot!,
            lineOneText,
            10,
            _palette.Gold,
            display: false,
            mono: true,
            640,
            13,
            616,
            14,
            HorizontalAlignment.Right);
        lineOne.TooltipText = $"{state.CompletedCount} / {state.Missions.Count} chapters cleared · Branch: {rawBranch}";

        AddClippedLabel(
            _dynamicRoot!,
            $"DEVICE ID  {ShortId(state.DeviceId)}   ·   LAN / DIRECT / RELAY",
            9,
            new Color(_palette.Muted, 0.9f),
            display: false,
            mono: true,
            800,
            34,
            456,
            14,
            HorizontalAlignment.Right);
    }

    // ---- Left column: story map -------------------------------------------

    private void BuildMissionTree(CoopCampaignViewState state)
    {
        var panel = AddGlassPanel(_dynamicRoot!, LeftX, PanelTop, LeftW, PanelHeight);
        var innerWidth = LeftW - 28f;

        var header = HearthlineUi.Label(_palette, _fonts, "STORY MAP", 10, _palette.Gold, mono: true);
        header.Position = new Vector2(14, 12);
        panel.AddChild(header);

        var completedLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            $"{state.CompletedCount} / {state.Missions.Count} CLEARED",
            9,
            new Color(_palette.Muted, 0.92f),
            mono: true);
        completedLabel.Position = new Vector2(LeftW - 14 - 150, 12);
        completedLabel.Size = new Vector2(150, 13);
        completedLabel.HorizontalAlignment = HorizontalAlignment.Right;
        panel.AddChild(completedLabel);

        var track = HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.55f), 14, 32, innerWidth, 2);
        panel.AddChild(track);
        if (state.Missions.Count > 0 && state.CompletedCount > 0)
        {
            var fraction = Math.Clamp(state.CompletedCount / (float)state.Missions.Count, 0f, 1f);
            var fill = HearthlineUi.Rect(new Color(_palette.Jade, 0.95f), 14, 32, innerWidth * fraction, 2);
            panel.AddChild(fill);
        }

        var y = 44f;
        var currentAct = string.Empty;
        foreach (var mission in state.Missions)
        {
            if (!string.Equals(currentAct, mission.Act, StringComparison.Ordinal))
            {
                if (currentAct.Length > 0)
                {
                    y += 4f;
                }

                currentAct = mission.Act;
                var actLabel = HearthlineUi.Label(
                    _palette,
                    _fonts,
                    currentAct.ToUpperInvariant(),
                    9,
                    _palette.Teal,
                    mono: true);
                actLabel.Position = new Vector2(14, y);
                panel.AddChild(actLabel);
                var rule = HearthlineUi.Rect(new Color(_palette.Teal, 0.18f), 14, y + 18, innerWidth, 1);
                panel.AddChild(rule);
                y += 24f;
            }

            BuildMissionRow(panel, state, mission, y, innerWidth);
            y += 40f;
        }
    }

    private void BuildMissionRow(Panel panel, CoopCampaignViewState state, CoopMissionRow mission, float y, float width)
    {
        var selected = mission.Selected;
        var locked = mission.State == "LOCKED";
        var completed = mission.State == "COMPLETED";
        var accent = completed
            ? _palette.Jade
            : locked
                ? new Color(_palette.Muted, 0.7f)
                : _palette.Gold;

        var button = HearthlineUi.Button(
            _palette,
            _fonts,
            string.Empty,
            () => _callbacks?.OnSelectMission(mission.Id),
            selected: selected,
            fontSize: 11);
        Track(button);
        button.Position = new Vector2(14, y);
        button.Size = new Vector2(width, 36);
        button.ClipText = false;
        button.Disabled = locked;
        var stateText = completed
            ? mission.OutcomeName.Length > 0
                ? $"CLEARED · {mission.OutcomeName}"
                : "CLEARED"
            : locked
                ? "LOCKED"
                : "AVAILABLE";
        button.TooltipText = $"{mission.Id} · {mission.Name}\n{mission.Act}\n{stateText}";
        StyleMissionRow(button, selected, locked);
        panel.AddChild(button);

        var glyph = new CoopStatusGlyph
        {
            Position = new Vector2(10, 12),
            Size = new Vector2(12, 12),
            Completed = completed,
            Locked = locked,
            Accent = accent,
            MouseFilter = MouseFilterEnum.Ignore
        };
        button.AddChild(glyph);

        var nameColor = locked
            ? new Color(_palette.Muted, 0.62f)
            : selected
                ? (_palette.HighContrast ? _palette.Text : _palette.GoldBright)
                : _palette.Text;
        AddClippedLabel(
            button,
            mission.Name,
            12,
            nameColor,
            display: false,
            mono: false,
            30,
            5,
            width - 30 - 94,
            17);

        var id = HearthlineUi.Label(
            _palette,
            _fonts,
            mission.Id.ToUpperInvariant(),
            8,
            selected ? new Color(_palette.Gold, 0.92f) : new Color(_palette.Muted, locked ? 0.52f : 0.76f),
            mono: true);
        id.Position = new Vector2(30, 22);
        button.AddChild(id);

        var tagText = completed ? "CLEARED" : locked ? "LOCKED" : "AVAILABLE";
        var tag = HearthlineUi.Label(
            _palette,
            _fonts,
            tagText,
            9,
            locked ? new Color(_palette.Muted, 0.62f) : completed ? _palette.Jade : _palette.Gold,
            mono: true);
        tag.Position = new Vector2(width - 94, 11);
        tag.Size = new Vector2(84, 13);
        tag.HorizontalAlignment = HorizontalAlignment.Right;
        button.AddChild(tag);
    }

    private void StyleMissionRow(Button button, bool selected, bool locked)
    {
        var p = _palette;
        var highContrast = p.HighContrast;
        var normalFill = locked
            ? new Color(0.026f, 0.038f, 0.055f, highContrast ? 0.92f : 0.62f)
            : selected
                ? (highContrast ? new Color(0.15f, 0.12f, 0.02f, 0.98f) : new Color(0.16f, 0.12f, 0.055f, 0.94f))
                : new Color(0.040f, 0.060f, 0.088f, highContrast ? 0.98f : 0.86f);
        var normalBorder = selected
            ? new Color(p.Gold, highContrast ? 0.98f : 0.92f)
            : locked
                ? new Color(p.PanelBorder, 0.35f)
                : new Color(0.82f, 0.88f, 0.95f, highContrast ? 0.7f : 0.10f);
        var hoverFill = locked
            ? normalFill
            : selected
                ? new Color(0.22f, 0.165f, 0.075f, 0.96f)
                : new Color(0.17f, 0.13f, 0.065f, 0.92f);
        var pressedFill = new Color(0.24f, 0.18f, 0.085f, 0.98f);

        var normal = HearthlineUi.PanelStyle(p, normalFill, normalBorder, selected ? 2 : 1, 6);
        var hover = HearthlineUi.PanelStyle(p, hoverFill, selected ? p.GoldBright : new Color(p.Gold, 0.78f), selected ? 2 : 1, 6);
        var pressed = HearthlineUi.PanelStyle(p, pressedFill, p.GoldBright, selected ? 2 : 1, 6);
        var disabled = HearthlineUi.PanelStyle(p, normalFill, normalBorder, 1, 6);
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

    // ---- Center column: chapter dossier -----------------------------------

    private void BuildDossier(CoopCampaignViewState state)
    {
        var panel = AddGlassPanel(_dynamicRoot!, MidX, PanelTop, MidW, PanelHeight);
        var innerWidth = MidW - 28f;

        var header = HearthlineUi.Label(_palette, _fonts, "CHAPTER DOSSIER", 10, _palette.Gold, mono: true);
        header.Position = new Vector2(14, 12);
        panel.AddChild(header);

        var selectedRow = state.Missions.FirstOrDefault(mission =>
            string.Equals(mission.Id, state.SelectedMissionId, StringComparison.Ordinal));
        if (selectedRow is not null)
        {
            var completed = selectedRow.State == "COMPLETED";
            var locked = selectedRow.State == "LOCKED";
            var outcomeUpper = selectedRow.OutcomeName.ToUpperInvariant();
            if (outcomeUpper.Length > 30)
            {
                outcomeUpper = outcomeUpper[..29].TrimEnd() + "…";
            }

            var statusText = completed
                ? selectedRow.OutcomeName.Length > 0
                    ? $"CLEARED  ·  {outcomeUpper}"
                    : "CLEARED"
                : locked
                    ? "LOCKED"
                    : "AVAILABLE";
            var statusLabel = AddClippedLabel(
                panel,
                statusText,
                9,
                completed ? _palette.Jade : locked ? new Color(_palette.Muted, 0.8f) : _palette.Gold,
                display: false,
                mono: true,
                MidW - 14 - 250,
                12,
                250,
                14,
                HorizontalAlignment.Right);
            statusLabel.TooltipText = completed && selectedRow.OutcomeName.Length > 0
                ? $"Cleared · {selectedRow.OutcomeName}"
                : statusText;
        }

        AddClippedLabel(
            panel,
            state.DossierTitle,
            18,
            new Color("F4EBDD"),
            display: true,
            mono: false,
            14,
            31,
            innerWidth,
            26);

        var metaParts = new[]
        {
            state.DossierAct,
            state.LevelKind,
            state.DossierBiome
        }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.ToUpperInvariant()).ToArray();
        var metaText = string.Join("  ·  ", metaParts);
        AddClippedLabel(
            panel,
            metaText,
            9,
            new Color(_palette.Muted, 0.95f),
            display: false,
            mono: true,
            14,
            61,
            innerWidth,
            14);

        panel.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.14f), 14, 79, innerWidth, 1));

        var recapHeader = HearthlineUi.Label(_palette, _fonts, "STORY SO FAR", 9, _palette.Teal, mono: true);
        recapHeader.Position = new Vector2(14, 86);
        panel.AddChild(recapHeader);
        var recap = HearthlineUi.Label(
            _palette,
            _fonts,
            state.DossierRecap,
            11,
            new Color(_palette.Text, 0.9f),
            wrap: true);
        recap.Position = new Vector2(14, 101);
        recap.Size = new Vector2(innerWidth, 92);
        recap.ClipText = true;
        recap.AddThemeConstantOverride("line_spacing", 0);
        panel.AddChild(recap);

        var briefingHeader = HearthlineUi.Label(_palette, _fonts, "MISSION BRIEFING", 9, _palette.Teal, mono: true);
        briefingHeader.Position = new Vector2(14, 197);
        panel.AddChild(briefingHeader);
        var briefing = HearthlineUi.Label(
            _palette,
            _fonts,
            state.DossierBriefing,
            11,
            _palette.Text,
            wrap: true);
        briefing.Position = new Vector2(14, 212);
        briefing.Size = new Vector2(innerWidth, 92);
        briefing.ClipText = true;
        briefing.AddThemeConstantOverride("line_spacing", 0);
        panel.AddChild(briefing);

        var commandersHeader = HearthlineUi.Label(_palette, _fonts, "TWIN COMMANDERS", 9, _palette.Teal, mono: true);
        commandersHeader.Position = new Vector2(14, 309);
        panel.AddChild(commandersHeader);

        var accentRule = HearthlineUi.Rect(new Color(_palette.Teal, 0.18f), 134, 316, innerWidth - 120, 1);
        panel.AddChild(accentRule);

        var cardY = 328f;
        BuildCommanderCard(
            panel,
            state,
            0,
            state.Commander1Name,
            state.Commander1Role,
            state.Commander1Race,
            state.Commander1Portrait,
            cardY);
        BuildCommanderCard(
            panel,
            state,
            1,
            state.Commander2Name,
            state.Commander2Role,
            state.Commander2Race,
            state.Commander2Portrait,
            cardY + 100f);
    }

    private void BuildCommanderCard(
        Panel parent,
        CoopCampaignViewState state,
        int index,
        string name,
        string role,
        string race,
        Texture2D? portrait,
        float y)
    {
        const float cardWidth = MidW - 28f;
        const float cardHeight = 92f;
        var accent = RaceAccent(race);
        var card = new Panel
        {
            Position = new Vector2(14, y),
            Size = new Vector2(cardWidth, cardHeight),
            MouseFilter = MouseFilterEnum.Pass
        };
        var cardStyle = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.028f, 0.047f, 0.070f, 0.96f),
            new Color(accent, _palette.HighContrast ? 0.95f : 0.55f),
            1,
            8);
        cardStyle.ContentMarginLeft = 0f;
        cardStyle.ContentMarginRight = 0f;
        cardStyle.ContentMarginTop = 0f;
        cardStyle.ContentMarginBottom = 0f;
        card.AddThemeStyleboxOverride("panel", cardStyle);
        parent.AddChild(card);

        var frame = new Panel
        {
            Position = new Vector2(10, 10),
            Size = new Vector2(74, 72),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var frameStyle = HearthlineUi.PanelStyle(
            _palette,
            new Color("060A10"),
            new Color(accent, 0.8f),
            1,
            6);
        frameStyle.ContentMarginLeft = 0f;
        frameStyle.ContentMarginRight = 0f;
        frameStyle.ContentMarginTop = 0f;
        frameStyle.ContentMarginBottom = 0f;
        frame.AddThemeStyleboxOverride("panel", frameStyle);
        card.AddChild(frame);

        if (portrait is not null)
        {
            var texture = new TextureRect
            {
                Texture = portrait,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Position = new Vector2(1, 1),
                Size = new Vector2(72, 70),
                ClipContents = true,
                MouseFilter = MouseFilterEnum.Ignore
            };
            frame.AddChild(texture);
        }
        else
        {
            var placeholder = HearthlineUi.Label(
                _palette,
                _fonts,
                string.IsNullOrWhiteSpace(race) ? "?" : race[..1].ToUpperInvariant(),
                24,
                new Color(accent, 0.8f),
                display: true);
            placeholder.Position = new Vector2(25, 18);
            frame.AddChild(placeholder);
        }

        var nameParts = name.Split(" · ", 2, StringSplitOptions.None);
        var slotText = (nameParts.Length == 2 ? nameParts[0] : $"Commander {index + 1}").ToUpperInvariant();
        var playerText = (nameParts.Length == 2 ? nameParts[1] : name).ToUpperInvariant();

        var slotLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            slotText,
            8,
            new Color(accent.Lerp(_palette.Muted, 0.35f), 0.95f),
            mono: true);
        slotLabel.Position = new Vector2(94, 9);
        card.AddChild(slotLabel);

        AddClippedLabel(
            card,
            playerText,
            12,
            _palette.Text,
            display: true,
            mono: false,
            94,
            21,
            210,
            18);

        if (state.AllowRaceChoice)
        {
            var pick = Track(HearthlineUi.Button(
                _palette,
                _fonts,
                $"PICK {race.ToUpperInvariant()}",
                () => _callbacks?.OnCycleCommanderRace(index),
                fontSize: 10));
            pick.Position = new Vector2(cardWidth - 10 - 102, 7);
            pick.Size = new Vector2(102, 24);
            pick.ClipText = false;
            pick.Disabled = !state.InRoom;
            pick.TooltipText = state.InRoom
                ? "Cycle this commander's race"
                : "Host or join a room to choose commander races";
            CompactButton(pick);
            card.AddChild(pick);
        }
        else
        {
            var raceLabel = HearthlineUi.Label(
                _palette,
                _fonts,
                race.ToUpperInvariant(),
                9,
                accent,
                mono: true);
            raceLabel.Position = new Vector2(cardWidth - 10 - 112, 13);
            raceLabel.Size = new Vector2(112, 13);
            raceLabel.HorizontalAlignment = HorizontalAlignment.Right;
            card.AddChild(raceLabel);
        }

        var roleLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            role,
            11,
            new Color(_palette.Muted.Lerp(_palette.Text, 0.55f), 0.96f),
            wrap: true);
        roleLabel.Position = new Vector2(94, 43);
        roleLabel.Size = new Vector2(cardWidth - 94 - 12, 44);
        card.AddChild(roleLabel);
    }

    // ---- Right column: connection, invite, chat ---------------------------

    private void BuildConnectionPanel(CoopCampaignViewState state)
    {
        var panel = AddGlassPanel(_dynamicRoot!, RightX, PanelTop, RightW, PanelHeight);
        var innerWidth = RightW - 28f;

        var header = HearthlineUi.Label(_palette, _fonts, "CONNECTION & CO-OP CHAT", 10, _palette.Gold, mono: true);
        header.Position = new Vector2(14, 12);
        panel.AddChild(header);

        var roleText = state.InRoom ? state.IsHost ? "HOST" : "PARTNER" : "OFFLINE";
        var roleColor = state.InRoom ? state.IsHost ? _palette.Gold : _palette.Teal : new Color(_palette.Muted, 0.8f);
        var roleLabel = HearthlineUi.Label(_palette, _fonts, roleText, 9, roleColor, mono: true);
        roleLabel.Position = new Vector2(RightW - 14 - 110, 12);
        roleLabel.Size = new Vector2(110, 13);
        roleLabel.HorizontalAlignment = HorizontalAlignment.Right;
        panel.AddChild(roleLabel);

        panel.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.14f), 14, 31, innerWidth, 1));

        if (state.InRoom)
        {
            BuildRoomControls(panel, state);
            BuildChat(panel, state, 270f, 286f, 188f, withInput: true);
        }
        else
        {
            BuildLobbyControls(panel, state);
            BuildChat(panel, state, 368f, 384f, 140f, withInput: false);
        }
    }

    private void BuildRoomControls(Panel panel, CoopCampaignViewState state)
    {
        var innerWidth = RightW - 28f;
        var accent = state.IsHost ? _palette.Gold : _palette.Teal;

        var roomCard = new Panel
        {
            Position = new Vector2(14, 42),
            Size = new Vector2(innerWidth, 68),
            MouseFilter = MouseFilterEnum.Pass
        };
        var roomStyle = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.96f) : new Color(0.030f, 0.048f, 0.070f, 0.72f),
            new Color(accent, 0.38f),
            1,
            8);
        roomStyle.ContentMarginLeft = 0f;
        roomStyle.ContentMarginRight = 0f;
        roomStyle.ContentMarginTop = 0f;
        roomStyle.ContentMarginBottom = 0f;
        roomCard.AddThemeStyleboxOverride("panel", roomStyle);
        panel.AddChild(roomCard);

        var roomName = AddClippedLabel(
            roomCard,
            state.RoomName.ToUpperInvariant(),
            14,
            new Color("F4EBDD"),
            display: true,
            mono: false,
            12,
            10,
            190,
            20);
        roomName.TooltipText = state.RoomName;

        var roomId = HearthlineUi.Label(_palette, _fonts, $"ROOM {state.RoomId}", 9, new Color(_palette.Muted, 0.9f), mono: true);
        roomId.Position = new Vector2(204, 13);
        roomId.Size = new Vector2(innerWidth - 204 - 12, 13);
        roomId.HorizontalAlignment = HorizontalAlignment.Right;
        roomCard.AddChild(roomId);

        var transport = HearthlineUi.Label(
            _palette,
            _fonts,
            "LAN / DIRECT / RELAY  ·  TWO COMMANDERS",
            8,
            new Color(_palette.Muted, 0.8f),
            mono: true);
        transport.Position = new Vector2(12, 38);
        roomCard.AddChild(transport);

        if (state.IsHost)
        {
            var justCopied = state.Status.Contains("copied", StringComparison.OrdinalIgnoreCase);
            var copy = Track(HearthlineUi.Button(
                _palette,
                _fonts,
                justCopied ? "INVITE CODE COPIED" : "COPY INVITE CODE",
                () => _callbacks?.OnCopyInvite(),
                primary: true,
                fontSize: 12,
                displayFont: true));
            copy.Position = new Vector2(14, 122);
            copy.Size = new Vector2(innerWidth, 34);
            panel.AddChild(copy);

            var inviteCard = new Panel
            {
                Position = new Vector2(14, 166),
                Size = new Vector2(innerWidth, 52),
                MouseFilter = MouseFilterEnum.Pass
            };
            var inviteStyle = HearthlineUi.PanelStyle(
                _palette,
                _palette.HighContrast ? new Color(0f, 0f, 0f, 0.96f) : new Color(0.025f, 0.040f, 0.060f, 0.62f),
                new Color(_palette.PanelBorder, 0.45f),
                1,
                6);
            inviteStyle.ContentMarginLeft = 0f;
            inviteStyle.ContentMarginRight = 0f;
            inviteStyle.ContentMarginTop = 0f;
            inviteStyle.ContentMarginBottom = 0f;
            inviteCard.AddThemeStyleboxOverride("panel", inviteStyle);
            panel.AddChild(inviteCard);

            var inviteTitle = HearthlineUi.Label(_palette, _fonts, "INVITE CODE", 8, _palette.Gold, mono: true);
            inviteTitle.Position = new Vector2(10, 6);
            inviteCard.AddChild(inviteTitle);

            var codeText = state.InviteCode.Length > 96 ? state.InviteCode[..96] + "…" : state.InviteCode;
            var invite = HearthlineUi.Label(
                _palette,
                _fonts,
                codeText,
                8,
                new Color(_palette.Muted, 0.95f),
                mono: true,
                wrap: true);
            invite.Position = new Vector2(10, 19);
            invite.Size = new Vector2(innerWidth - 20, 28);
            invite.TooltipText = state.InviteCode;
            inviteCard.AddChild(invite);
        }
        else
        {
            var partnerNote = new Panel
            {
                Position = new Vector2(14, 122),
                Size = new Vector2(innerWidth, 96),
                MouseFilter = MouseFilterEnum.Pass
            };
            var noteStyle = HearthlineUi.PanelStyle(
                _palette,
                _palette.HighContrast ? new Color(0f, 0f, 0f, 0.96f) : new Color(0.025f, 0.040f, 0.060f, 0.55f),
                new Color(_palette.Teal, 0.32f),
                1,
                8);
            noteStyle.ContentMarginLeft = 0f;
            noteStyle.ContentMarginRight = 0f;
            noteStyle.ContentMarginTop = 0f;
            noteStyle.ContentMarginBottom = 0f;
            partnerNote.AddThemeStyleboxOverride("panel", noteStyle);
            panel.AddChild(partnerNote);

            var noteHeader = HearthlineUi.Label(_palette, _fonts, "CONNECTED AS PARTNER", 9, _palette.Teal, mono: true);
            noteHeader.Position = new Vector2(12, 10);
            partnerNote.AddChild(noteHeader);

            var noteBody = HearthlineUi.Label(
                _palette,
                _fonts,
                "The host selects the chapter and controls difficulty. Review the dossier, then mark yourself ready when prepared.",
                10,
                new Color(_palette.Muted.Lerp(_palette.Text, 0.45f), 0.95f),
                wrap: true);
            noteBody.Position = new Vector2(12, 28);
            noteBody.Size = new Vector2(innerWidth - 24, 60);
            partnerNote.AddChild(noteBody);
        }

        var leave = Track(HearthlineUi.Button(
            _palette,
            _fonts,
            "LEAVE CO-OP ROOM",
            () => _callbacks?.OnLeave(),
            danger: true,
            fontSize: 11));
        leave.Position = new Vector2(14, 228);
        leave.Size = new Vector2(innerWidth, 28);
        panel.AddChild(leave);
    }

    private void BuildLobbyControls(Panel panel, CoopCampaignViewState state)
    {
        var innerWidth = RightW - 28f;

        var intro = HearthlineUi.Label(
            _palette,
            _fonts,
            "Host a room for two, or join a partner with their invite code to begin The Two-Voice Register.",
            11,
            new Color(_palette.Muted.Lerp(_palette.Text, 0.25f), 0.96f),
            wrap: true);
        intro.Position = new Vector2(14, 42);
        intro.Size = new Vector2(innerWidth, 36);
        panel.AddChild(intro);

        var hostButton = Track(HearthlineUi.Button(
            _palette,
            _fonts,
            "HOST CO-OP CAMPAIGN",
            () => _callbacks?.OnHost("Co-op Campaign", "CoopCampaign", string.Empty),
            primary: true,
            fontSize: 13,
            displayFont: true));
        hostButton.Position = new Vector2(14, 86);
        hostButton.Size = new Vector2(innerWidth, 38);
        panel.AddChild(hostButton);

        var orLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            "—  OR JOIN A PARTNER ROOM  —",
            9,
            new Color(_palette.Muted, 0.8f),
            mono: true);
        orLabel.Position = new Vector2(14, 138);
        orLabel.Size = new Vector2(innerWidth, 13);
        orLabel.HorizontalAlignment = HorizontalAlignment.Center;
        panel.AddChild(orLabel);

        var joinInput = AddLineEdit(panel, "Invite code, host:port, or device ID", 14, 160, innerWidth, 34, _joinDraft, value => _joinDraft = value);

        var joinButton = Track(HearthlineUi.Button(
            _palette,
            _fonts,
            "JOIN CO-OP CAMPAIGN",
            () => _callbacks?.OnJoin(joinInput.Text, string.Empty),
            fontSize: 12,
            displayFont: true));
        joinButton.Position = new Vector2(14, 202);
        joinButton.Size = new Vector2(innerWidth, 34);
        panel.AddChild(joinButton);

        var guideCard = new Panel
        {
            Position = new Vector2(14, 252),
            Size = new Vector2(innerWidth, 100),
            MouseFilter = MouseFilterEnum.Pass
        };
        var guideStyle = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.96f) : new Color(0.030f, 0.048f, 0.070f, 0.55f),
            new Color(_palette.PanelBorder, 0.38f),
            1,
            8);
        guideStyle.ContentMarginLeft = 0f;
        guideStyle.ContentMarginRight = 0f;
        guideStyle.ContentMarginTop = 0f;
        guideStyle.ContentMarginBottom = 0f;
        guideCard.AddThemeStyleboxOverride("panel", guideStyle);
        panel.AddChild(guideCard);

        var guideHeader = HearthlineUi.Label(_palette, _fonts, "HOW CO-OP WORKS", 9, _palette.Teal, mono: true);
        guideHeader.Position = new Vector2(12, 9);
        guideCard.AddChild(guideHeader);

        var steps = new[]
        {
            "Host a room and pick any available chapter.",
            "Send the invite code to your partner.",
            "Partner joins and readies up, then the host launches."
        };
        for (var i = 0; i < steps.Length; i++)
        {
            var stepY = 28f + i * 21f;
            var number = HearthlineUi.Label(_palette, _fonts, (i + 1).ToString(), 9, _palette.Gold, mono: true);
            number.Position = new Vector2(12, stepY + 1);
            guideCard.AddChild(number);
            var text = HearthlineUi.Label(
                _palette,
                _fonts,
                steps[i],
                10,
                new Color(_palette.Text, 0.86f));
            text.Position = new Vector2(28, stepY);
            guideCard.AddChild(text);
        }
    }

    private void BuildChat(Panel panel, CoopCampaignViewState state, float headerY, float boxY, float boxHeight, bool withInput)
    {
        var innerWidth = RightW - 28f;

        var chatHeader = HearthlineUi.Label(_palette, _fonts, "CO-OP CHAT", 9, _palette.Teal, mono: true);
        chatHeader.Position = new Vector2(14, headerY);
        panel.AddChild(chatHeader);

        var chatBox = new Panel
        {
            Position = new Vector2(14, boxY),
            Size = new Vector2(innerWidth, boxHeight),
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Pass
        };
        var chatStyle = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.96f) : new Color(0.025f, 0.040f, 0.060f, 0.62f),
            new Color(_palette.PanelBorder, 0.42f),
            1,
            7);
        chatStyle.ContentMarginLeft = 0f;
        chatStyle.ContentMarginRight = 0f;
        chatStyle.ContentMarginTop = 0f;
        chatStyle.ContentMarginBottom = 0f;
        chatBox.AddThemeStyleboxOverride("panel", chatStyle);
        panel.AddChild(chatBox);

        var lines = state.ChatLines.TakeLast(10).ToArray();
        var hasLines = lines.Any(line => !string.IsNullOrWhiteSpace(line));
        var placeholder = withInput
            ? "No messages yet. Say hello to your partner."
            : "Chat unlocks when you enter a co-op room.";
        var chatLabel = HearthlineUi.Label(
            _palette,
            _fonts,
            hasLines ? string.Join("\n", lines) : placeholder,
            10,
            hasLines ? new Color(_palette.Text, 0.9f) : new Color(_palette.Muted, 0.72f),
            wrap: true);
        chatLabel.Position = new Vector2(10, 8);
        chatLabel.Size = new Vector2(innerWidth - 20, boxHeight - 16);
        chatBox.AddChild(chatLabel);

        if (!withInput)
        {
            return;
        }

        var inputWidth = innerWidth - 94f;
        var chatInput = AddLineEdit(panel, "Message your partner…", 14, 486, inputWidth, 34, _chatDraft, value => _chatDraft = value);
        var send = Track(HearthlineUi.Button(
            _palette,
            _fonts,
            "SEND",
            () =>
            {
                var text = chatInput.Text;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    _callbacks?.OnChat(text.Trim());
                    _chatDraft = string.Empty;
                    chatInput.Text = string.Empty;
                }
            },
            primary: true,
            fontSize: 11,
            displayFont: true));
        send.Position = new Vector2(14 + inputWidth + 10, 486);
        send.Size = new Vector2(84, 34);
        panel.AddChild(send);
    }

    // ---- Bottom action bar ------------------------------------------------

    private void BuildActionBar(CoopCampaignViewState state)
    {
        var bar = AddGlassPanel(_dynamicRoot!, LeftX, ActionY, CanvasWidth - LeftX * 2f, ActionH);
        var difficultyText = $"DIFFICULTY  ·  {DisplayDifficulty(state.DifficultyOverride).ToUpperInvariant()}";

        if (state.IsHost)
        {
            var diffButton = Track(HearthlineUi.Button(
                _palette,
                _fonts,
                difficultyText,
                () => _callbacks?.OnDifficulty(CycleDifficulty(state.DifficultyOverride)),
                fontSize: 11));
            diffButton.Position = new Vector2(14, 15);
            diffButton.Size = new Vector2(196, 32);
            diffButton.TooltipText = "Cycle chapter AI difficulty (Easy / Normal / Hard)";
            bar.AddChild(diffButton);

            var aiPartner = Track(HearthlineUi.Button(
                _palette,
                _fonts,
                state.AllowAiPartner ? "AI PARTNER  ·  ON" : "AI PARTNER  ·  OFF",
                () => _callbacks?.OnAllowAiPartner(!state.AllowAiPartner),
                selected: state.AllowAiPartner,
                fontSize: 11));
            aiPartner.Position = new Vector2(220, 15);
            aiPartner.Size = new Vector2(178, 32);
            aiPartner.TooltipText = "Allow an AI co-commander to fill the second slot when no partner connects";
            bar.AddChild(aiPartner);
        }
        else
        {
            var diffChip = AddReadOnlyChip(bar, difficultyText, 14, 15, 196, 32);
            diffChip.TooltipText = "The room host chooses chapter difficulty.";
            if (state.InRoom)
            {
                var partnerChip = AddReadOnlyChip(
                    bar,
                    state.AllowAiPartner ? "AI PARTNER  ·  ON" : "AI PARTNER  ·  OFF",
                    220,
                    15,
                    178,
                    32);
                partnerChip.TooltipText = "Set by the room host.";
            }
        }

        var hasActionButton = state.IsHost || state.InRoom;
        var statusX = 416f;
        var statusWidth = hasActionButton ? 592f : 780f;
        var statusText = string.Empty;
        var statusColor = new Color(_palette.Muted, 0.95f);
        if (state.CanStart)
        {
            statusText = "Ready to launch the chapter.";
            statusColor = _palette.Jade;
        }
        else if (!string.IsNullOrWhiteSpace(state.ValidationError))
        {
            statusText = state.ValidationError;
            statusColor = _palette.HighContrast ? _palette.GoldBright : new Color("F2BE74");
        }
        else if (!state.InRoom)
        {
            statusText = string.IsNullOrWhiteSpace(state.Status)
                ? "Select a chapter, then host or join a room to launch it."
                : state.Status;
            statusColor = new Color(_palette.Muted.Lerp(_palette.Text, 0.3f), 0.95f);
        }
        else if (!state.IsHost && state.IsReady)
        {
            statusText = "You are ready. Waiting for the host to launch the chapter.";
            statusColor = _palette.Jade;
        }
        else if (!string.IsNullOrWhiteSpace(state.Status))
        {
            statusText = state.Status;
            statusColor = new Color(_palette.Muted.Lerp(_palette.Text, 0.3f), 0.95f);
        }
        else if (!state.IsHost)
        {
            statusText = "Waiting in room — ready up when prepared.";
            statusColor = new Color(_palette.Muted, 0.95f);
        }

        if (!string.IsNullOrWhiteSpace(statusText))
        {
            var status = HearthlineUi.Label(_palette, _fonts, statusText, 11, statusColor, wrap: true);
            status.Position = new Vector2(statusX, 14);
            status.Size = new Vector2(statusWidth, 36);
            status.VerticalAlignment = VerticalAlignment.Center;
            bar.AddChild(status);
        }

        if (state.IsHost)
        {
            var launch = Track(HearthlineUi.Button(
                _palette,
                _fonts,
                "LAUNCH CHAPTER",
                () => _callbacks?.OnStart(),
                primary: true,
                fontSize: 14,
                displayFont: true));
            launch.Position = new Vector2(1022, 12);
            launch.Size = new Vector2(196, 38);
            launch.Disabled = !state.CanStart;
            launch.TooltipText = state.CanStart
                ? "Start this co-op chapter"
                : string.IsNullOrWhiteSpace(state.ValidationError) ? "Waiting for partner." : state.ValidationError;
            bar.AddChild(launch);
        }
        else if (state.InRoom)
        {
            var ready = Track(HearthlineUi.Button(
                _palette,
                _fonts,
                state.IsReady ? "UNREADY" : "READY",
                () => _callbacks?.OnReady(!state.IsReady),
                primary: true,
                fontSize: 14,
                displayFont: true));
            ready.Position = new Vector2(1022, 12);
            ready.Size = new Vector2(196, 38);
            bar.AddChild(ready);
        }
    }

    private Panel AddReadOnlyChip(Panel parent, string text, float x, float y, float width, float height)
    {
        var chip = new Panel
        {
            Position = new Vector2(x, y),
            Size = new Vector2(width, height),
            MouseFilter = MouseFilterEnum.Pass
        };
        var style = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.96f) : new Color(0.035f, 0.052f, 0.078f, 0.72f),
            new Color(_palette.PanelBorder, 0.55f),
            1,
            6);
        style.ContentMarginLeft = 0f;
        style.ContentMarginRight = 0f;
        style.ContentMarginTop = 0f;
        style.ContentMarginBottom = 0f;
        chip.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(chip);

        var label = HearthlineUi.Label(_palette, _fonts, text, 10, new Color(_palette.Muted, 0.92f));
        label.VerticalAlignment = VerticalAlignment.Center;
        chip.AddChild(label);
        label.Position = new Vector2(10, 7);
        label.Size = new Vector2(width - 20, 18);
        return chip;
    }

    // ---- Shared helpers ---------------------------------------------------

    private Panel AddGlassPanel(Control parent, float x, float y, float width, float height)
    {
        var panel = new Panel
        {
            Position = new Vector2(x, y),
            Size = new Vector2(width, height),
            MouseFilter = MouseFilterEnum.Pass
        };
        var style = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast
                ? new Color(_palette.PanelSolid, 0.98f)
                : new Color(0.040f, 0.060f, 0.090f, 0.92f),
            new Color(_palette.Gold, _palette.HighContrast ? 0.95f : 0.24f),
            1,
            10);
        style.ContentMarginLeft = 0f;
        style.ContentMarginRight = 0f;
        style.ContentMarginTop = 0f;
        style.ContentMarginBottom = 0f;
        if (!_palette.HighContrast)
        {
            style.ShadowColor = new Color(0f, 0f, 0f, 0.32f);
            style.ShadowSize = 8;
            style.ShadowOffset = new Vector2(0, 3);
        }

        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        return panel;
    }

    private Label AddClippedLabel(
        Control parent,
        string text,
        int fontSize,
        Color color,
        bool display,
        bool mono,
        float x,
        float y,
        float width,
        float height,
        HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var label = HearthlineUi.Label(_palette, _fonts, text, fontSize, color, display: display, mono: mono);
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.HorizontalAlignment = alignment;
        parent.AddChild(label);
        label.Position = new Vector2(x, y);
        label.Size = new Vector2(width, height);
        return label;
    }

    private LineEdit AddLineEdit(
        Control parent,
        string placeholder,
        float x,
        float y,
        float width,
        float height,
        string text,
        Action<string> onChanged)
    {
        var edit = new LineEdit
        {
            PlaceholderText = placeholder,
            Text = text,
            Position = new Vector2(x, y),
            Size = new Vector2(width, height),
            MouseFilter = MouseFilterEnum.Stop
        };
        var normal = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.030f, 0.047f, 0.070f, 0.92f),
            new Color(_palette.PanelBorder, 0.78f),
            1,
            6);
        var focus = HearthlineUi.PanelStyle(
            _palette,
            _palette.HighContrast ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.035f, 0.052f, 0.078f, 0.98f),
            new Color(_palette.Gold, 0.85f),
            1,
            6);
        void Tune(StyleBoxFlat style)
        {
            style.ContentMarginLeft = 10f;
            style.ContentMarginRight = 10f;
            style.ContentMarginTop = 4f;
            style.ContentMarginBottom = 4f;
        }

        Tune(normal);
        Tune(focus);
        edit.AddThemeStyleboxOverride("normal", normal);
        edit.AddThemeStyleboxOverride("focus", focus);
        edit.AddThemeStyleboxOverride("read_only", normal);
        if (_fonts.Body is not null)
        {
            edit.AddThemeFontOverride("font", _fonts.Body);
        }

        edit.AddThemeFontSizeOverride("font_size", 11);
        edit.AddThemeColorOverride("font_color", _palette.Text);
        edit.AddThemeColorOverride("font_placeholder_color", new Color(_palette.Muted, 0.66f));
        edit.AddThemeColorOverride("caret_color", _palette.GoldBright);
        edit.AddThemeColorOverride("selection_color", new Color(_palette.Gold, 0.32f));
        edit.TextChanged += value => onChanged(value);
        parent.AddChild(edit);
        return edit;
    }

    private static void CompactButton(Button button)
    {
        foreach (var stateName in new[] { "normal", "hover", "pressed", "disabled" })
        {
            if (button.GetThemeStylebox(stateName) is StyleBoxFlat style)
            {
                style.ContentMarginLeft = 6f;
                style.ContentMarginRight = 6f;
                style.ContentMarginTop = 2f;
                style.ContentMarginBottom = 2f;
            }
        }
    }

    private static string CycleDifficulty(string current) => current.Trim().ToLowerInvariant() switch
    {
        "easy" => "Normal",
        "normal" => "Hard",
        _ => "Easy"
    };

    private static string DisplayDifficulty(string current)
    {
        var value = current.Trim();
        if (value.Length == 0 || value.Equals("Mission Default", StringComparison.OrdinalIgnoreCase))
        {
            return "Easy";
        }

        return char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();
    }

    private static string ShortId(string deviceId)
    {
        var clean = new string(deviceId.Where(ch => ch != '-' && !char.IsWhiteSpace(ch)).ToArray());
        return clean.Length <= 7 ? clean : clean[..7];
    }

    private static Color RaceAccent(string raceId) => raceId?.Trim().ToLowerInvariant() switch
    {
        "earthans" => new Color("E6B85C"),
        "choir" => new Color("7FE0A5"),
        "rorgh" => new Color("FFE29A"),
        "unwritten" => new Color("5AD2E6"),
        _ => new Color("D6DCE2")
    };

    private partial class CoopBackdropOverlay : Control
    {
        public UiPalette Palette { get; set; } = UiPalette.Create(false);

        public override void _Draw()
        {
            var canvas = Palette.Canvas;
            // Dim the key art into a moody backdrop while keeping it faintly visible
            // in the gutters and behind the header/footer glass.
            DrawRect(new Rect2(0, 0, CanvasWidth, CanvasHeight), new Color(canvas, Palette.HighContrast ? 0.82f : 0.58f));

            var headerAlpha = Palette.HighContrast ? 0.95f : 0.86f;
            DrawRect(new Rect2(0, 0, CanvasWidth, 66f), new Color(Palette.PanelSolid, headerAlpha));

            const int strips = 32;
            for (var i = 0; i < strips; i++)
            {
                var t = (i + 0.5f) / strips;
                var alpha = 0.72f * MathF.Pow(t, 1.6f);
                var y = CanvasHeight - 120f + i * 120f / strips;
                DrawRect(new Rect2(0, y, CanvasWidth, 120f / strips + 1f), new Color(canvas, alpha));
            }

            DrawLine(new Vector2(0, 0.5f), new Vector2(CanvasWidth, 0.5f), new Color(Palette.Gold, 0.22f), 1f);
            DrawLine(new Vector2(0, 66f), new Vector2(CanvasWidth, 66f), new Color(Palette.Gold, 0.42f), 1.5f);
        }
    }

    private partial class CoopStatusGlyph : Control
    {
        public bool Completed { get; set; }
        public bool Locked { get; set; }
        public Color Accent { get; set; } = Colors.White;

        public override void _Draw()
        {
            var center = new Vector2(6f, 6f);
            if (Completed)
            {
                DrawCircle(center, 5f, new Color(Accent, 0.16f));
                DrawArc(center, 5f, 0f, MathF.Tau, 20, new Color(Accent, 0.95f), 1.2f, antialiased: true);
                DrawPolyline(
                    new[] { new Vector2(3.4f, 6.2f), new Vector2(5.3f, 8.0f), new Vector2(8.8f, 4.2f) },
                    Accent,
                    1.4f,
                    antialiased: true);
            }
            else if (Locked)
            {
                DrawArc(center, 4f, 0f, MathF.Tau, 16, new Color(Accent, 0.45f), 1.1f, antialiased: true);
                DrawLine(new Vector2(4f, 6f), new Vector2(8f, 6f), new Color(Accent, 0.6f), 1.2f, antialiased: true);
            }
            else
            {
                DrawArc(center, 4.2f, 0f, MathF.Tau, 18, new Color(Accent, 0.9f), 1.2f, antialiased: true);
                DrawCircle(center, 1.8f, new Color(Accent, 0.95f));
            }
        }
    }
}
