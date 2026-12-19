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
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Texture2D? _backdrop;
    private CoopCampaignCallbacks? _callbacks;
    private Control? _dynamicRoot;
    private bool _built;
    private string _fullDeviceId = string.Empty;
    private bool _lastIsReady;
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
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        AddChild(HearthlineUi.TextureRectFull(_backdrop, 1280, 720));
        AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.90f), 0, 0, 1280, 720, MouseFilterEnum.Stop));
        AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 0.95f), 0, 0, 1280, 70));
        AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.45f), 0, 70, 1280, 2));

        var back = Track(HearthlineUi.Button(_palette, _fonts, "← MULTIPLAYER", () => _callbacks?.OnBack(), fontSize: 12, displayFont: true));
        back.Position = new Vector2(24, 16);
        back.Size = new Vector2(168, 36);
        AddChild(back);

        var title = HearthlineUi.Label(_palette, _fonts, "THE TWO-VOICE REGISTER — 2P CO-OP CAMPAIGN", 19, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(204, 14);
        AddChild(title);

        _dynamicRoot = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Pass };
        AddChild(_dynamicRoot);
    }

    public void Refresh(CoopCampaignViewState state)
    {
        if (!_built || _dynamicRoot is null)
        {
            return;
        }

        _fullDeviceId = state.DeviceId;
        var signature = BuildStateSignature(state);
        if (signature == _lastStateSignature && _dynamicRoot.GetChildCount() > 0)
        {
            return;
        }

        _lastStateSignature = signature;
        ButtonCount = 0;
        HearthlineUi.ClearChildren(_dynamicRoot);
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.45f), 0, 72, 1280, 648));

        // Progress badge.
        var badge = HearthlineUi.Label(_palette, _fonts,
            $"{state.CompletedCount}/10 CHAPTERS  ·  BRANCH: {state.BranchLabel}  ·  DEVICE ID: {ShortId(state.DeviceId)}",
            12, _palette.Gold, mono: true);
        badge.Position = new Vector2(640, 26);
        _dynamicRoot.AddChild(badge);

        BuildMissionTree(state);
        BuildDossier(state);
        BuildConnectionPanel(state);
        BuildActionBar(state);
    }

    private static string BuildStateSignature(CoopCampaignViewState state)
    {
        var missions = string.Join('|', state.Missions.Select(m => $"{m.Id}:{m.State}:{m.OutcomeName}:{m.Selected}"));
        var chat = string.Join('\n', state.ChatLines.TakeLast(12));
        return $"{state.DeviceId}|{state.InRoom}|{state.IsHost}|{state.RoomId}|{state.RoomName}|{state.Status}|{state.IsReady}|{state.CanStart}|{state.ValidationError}|{state.InviteCode}|{state.AllowAiPartner}|{state.DifficultyOverride}|{state.BranchLabel}|{state.CompletedCount}|{state.SelectedMissionId}|{state.Commander1Name}|{state.Commander1Race}|{state.Commander2Name}|{state.Commander2Race}|{state.AllowRaceChoice}|{missions}|{chat}";
    }

    private void BuildMissionTree(CoopCampaignViewState state)
    {
        var panel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.90f));
        panel.Position = new Vector2(24, 82);
        panel.Size = new Vector2(400, 562);
        _dynamicRoot!.AddChild(panel);

        var host = new Control { CustomMinimumSize = new Vector2(376, 540), MouseFilter = MouseFilterEnum.Pass };
        panel.AddChild(host);

        var header = HearthlineUi.Label(_palette, _fonts, "STORY MAP — 3 ACTS · 10 CHAPTERS", 11, _palette.Gold, mono: true);
        header.Position = new Vector2(12, 10);
        host.AddChild(header);

        var y = 36f;
        var act = string.Empty;
        foreach (var mission in state.Missions)
        {
            if (!string.Equals(act, mission.Act, StringComparison.Ordinal))
            {
                act = mission.Act;
                var actLabel = HearthlineUi.Label(_palette, _fonts, act, 11, _palette.Teal, mono: true);
                actLabel.Position = new Vector2(12, y);
                host.AddChild(actLabel);
                y += 20f;
            }

            var selected = string.Equals(mission.Id, state.SelectedMissionId, StringComparison.Ordinal);
            var unlocked = mission.State is "AVAILABLE" or "COMPLETED";
            var label = $"{mission.Id}  {mission.Name}";
            var button = Track(HearthlineUi.Button(_palette, _fonts, label,
                () => _callbacks?.OnSelectMission(mission.Id),
                primary: selected, fontSize: 11, displayFont: false, selected: selected));
            button.Disabled = !unlocked && !state.IsHost;
            button.Position = new Vector2(12, y);
            button.Size = new Vector2(352, 30);
            host.AddChild(button);
            y += 32f;

            var stateText = mission.OutcomeName.Length > 0
                ? $"✓ {mission.OutcomeName}"
                : mission.State == "LOCKED"
                    ? "locked"
                    : mission.State == "COMPLETED"
                        ? "completed"
                        : "available";
            var stateColor = mission.State == "LOCKED" ? new Color(_palette.Muted, 0.7f)
                : mission.State == "COMPLETED" ? _palette.Jade : _palette.Gold;
            var stateLabel = HearthlineUi.Label(_palette, _fonts, "   " + stateText, 9, stateColor, mono: true);
            stateLabel.Position = new Vector2(12, y - 4f);
            host.AddChild(stateLabel);
            y += 8f;
        }
    }

    private void BuildDossier(CoopCampaignViewState state)
    {
        var panel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.94f));
        panel.Position = new Vector2(436, 82);
        panel.Size = new Vector2(432, 562);
        _dynamicRoot!.AddChild(panel);

        var host = new Control { CustomMinimumSize = new Vector2(408, 540), MouseFilter = MouseFilterEnum.Pass };
        panel.AddChild(host);

        var y = 10f;
        var t = HearthlineUi.Label(_palette, _fonts, state.DossierTitle, 17, _palette.Gold, display: true, wrap: true);
        t.Position = new Vector2(12, y);
        t.Size = new Vector2(384, 46);
        host.AddChild(t);
        y += 50f;

        var meta = HearthlineUi.Label(_palette, _fonts, $"{state.DossierAct}  ·  {state.DossierBiome}", 10, _palette.Muted, mono: true, wrap: true);
        meta.Position = new Vector2(12, y);
        meta.Size = new Vector2(384, 18);
        host.AddChild(meta);
        y += 22f;

        var recap = HearthlineUi.Label(_palette, _fonts, state.DossierRecap, 11, _palette.Text, wrap: true);
        recap.Position = new Vector2(12, y);
        recap.Size = new Vector2(384, 84);
        host.AddChild(recap);
        y += 88f;

        var briefing = HearthlineUi.Label(_palette, _fonts, state.DossierBriefing, 11, new Color(_palette.Text, 0.9f), wrap: true);
        briefing.Position = new Vector2(12, y);
        briefing.Size = new Vector2(384, 76);
        host.AddChild(briefing);
        y += 82f;

        host.AddChild(Divider(new Vector2(12, y), "TWIN COMMANDERS"));
        y += 22f;

        y = BuildCommander(host, state, 0, y);
        y = BuildCommander(host, state, 1, y);
    }

    private float BuildCommander(Control host, CoopCampaignViewState state, int index, float y)
    {
        var isHost = index == 0;
        var name = isHost ? state.Commander1Name : state.Commander2Name;
        var role = isHost ? state.Commander1Role : state.Commander2Role;
        var race = isHost ? state.Commander1Race : state.Commander2Race;
        var portrait = isHost ? state.Commander1Portrait : state.Commander2Portrait;
        var accent = RaceAccent(race);

        var border = HearthlineUi.Panel(_palette, new Color("070C13"), new Color(accent, 0.85f), 2, 6);
        border.Position = new Vector2(12, y);
        border.Size = new Vector2(384, 78);
        host.AddChild(border);

        if (portrait is not null)
        {
            var tex = new TextureRect
            {
                Texture = portrait,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                Position = new Vector2(6, 6),
                Size = new Vector2(64, 64),
                MouseFilter = MouseFilterEnum.Ignore
            };
            border.AddChild(tex);
        }

        var roleLabel = HearthlineUi.Label(_palette, _fonts, $"{name}\n{race.ToUpperInvariant()}  ·  {role}", 10, _palette.Text, wrap: true);
        roleLabel.Position = new Vector2(78, 8);
        roleLabel.Size = new Vector2(298, 60);
        border.AddChild(roleLabel);

        if (state.AllowRaceChoice)
        {
            var pick = Track(HearthlineUi.Button(_palette, _fonts, $"PICK {race.ToUpperInvariant()}", () => _callbacks?.OnCycleCommanderRace(index), fontSize: 10));
            pick.Position = new Vector2(284, 44);
            pick.Size = new Vector2(96, 26);
            border.AddChild(pick);
        }

        return y + 86f;
    }

    private void BuildConnectionPanel(CoopCampaignViewState state)
    {
        var panel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.90f));
        panel.Position = new Vector2(880, 82);
        panel.Size = new Vector2(376, 562);
        _dynamicRoot!.AddChild(panel);

        var host = new Control { CustomMinimumSize = new Vector2(352, 540), MouseFilter = MouseFilterEnum.Pass };
        panel.AddChild(host);

        var header = HearthlineUi.Label(_palette, _fonts, "CONNECTION & CO-OP CHAT", 11, _palette.Gold, mono: true);
        header.Position = new Vector2(12, 10);
        host.AddChild(header);

        if (state.InRoom)
        {
            var role = state.IsHost ? "HOST" : "PARTNER";
            var info = HearthlineUi.Label(_palette, _fonts,
                $"{role}  ·  ROOM {state.RoomId}\n{state.RoomName}\nTRANSPORT: LAN / DIRECT / RELAY", 10, _palette.Text, wrap: true);
            info.Position = new Vector2(12, 34);
            info.Size = new Vector2(328, 60);
            host.AddChild(info);

            var copy = Track(HearthlineUi.Button(_palette, _fonts, "COPY INVITE CODE", () => _callbacks?.OnCopyInvite(), primary: true, fontSize: 12));
            copy.Position = new Vector2(12, 98);
            copy.Size = new Vector2(328, 34);
            host.AddChild(copy);

            var invite = HearthlineUi.Label(_palette, _fonts,
                state.InviteCode.Length > 40 ? state.InviteCode[..40] + "…" : state.InviteCode, 9, _palette.Muted, mono: true, wrap: true);
            invite.Position = new Vector2(12, 134);
            invite.Size = new Vector2(328, 30);
            host.AddChild(invite);

            var leave = Track(HearthlineUi.Button(_palette, _fonts, "LEAVE CO-OP ROOM", () => _callbacks?.OnLeave(), danger: true, fontSize: 11));
            leave.Position = new Vector2(12, 168);
            leave.Size = new Vector2(328, 30);
            host.AddChild(leave);
        }
        else
        {
            var info = HearthlineUi.Label(_palette, _fonts, "Host a co-op room or join a partner to begin the register.", 10, _palette.Muted, wrap: true);
            info.Position = new Vector2(12, 34);
            info.Size = new Vector2(328, 40);
            host.AddChild(info);

            var hostButton = Track(HearthlineUi.Button(_palette, _fonts, "HOST CO-OP CAMPAIGN",
                () => _callbacks?.OnHost("Co-op Campaign", "CoopCampaign", string.Empty), primary: true, fontSize: 13, displayFont: true));
            hostButton.Position = new Vector2(12, 78);
            hostButton.Size = new Vector2(328, 38);
            host.AddChild(hostButton);

            var joinInput = new LineEdit { PlaceholderText = "Invite code / host:port / friend id", Text = _joinDraft, Position = new Vector2(12, 128), Size = new Vector2(328, 30) };
            joinInput.TextChanged += value => _joinDraft = value;
            if (_fonts.Body is not null) joinInput.AddThemeFontOverride("font", _fonts.Body);
            joinInput.AddThemeFontSizeOverride("font_size", 11);
            host.AddChild(joinInput);

            var join = Track(HearthlineUi.Button(_palette, _fonts, "JOIN CO-OP CAMPAIGN",
                () => _callbacks?.OnJoin(joinInput.Text, string.Empty), fontSize: 12));
            join.Position = new Vector2(12, 164);
            join.Size = new Vector2(328, 32);
            host.AddChild(join);
        }

        var chatHeader = HearthlineUi.Label(_palette, _fonts, "CO-OP CHAT", 10, _palette.Teal, mono: true);
        chatHeader.Position = new Vector2(12, 214);
        host.AddChild(chatHeader);

        var chatLog = HearthlineUi.Label(_palette, _fonts, string.Join("\n", state.ChatLines.TakeLast(12)), 10, _palette.Muted, wrap: true);
        chatLog.Position = new Vector2(12, 234);
        chatLog.Size = new Vector2(328, 240);
        host.AddChild(chatLog);

        var chatInput = new LineEdit { PlaceholderText = "Message…", Text = _chatDraft, Position = new Vector2(12, 486), Size = new Vector2(240, 30) };
        chatInput.TextChanged += value => _chatDraft = value;
        if (_fonts.Body is not null) chatInput.AddThemeFontOverride("font", _fonts.Body);
        chatInput.AddThemeFontSizeOverride("font_size", 11);
        host.AddChild(chatInput);
        var send = Track(HearthlineUi.Button(_palette, _fonts, "SEND", () =>
        {
            var text = chatInput.Text;
            if (!string.IsNullOrWhiteSpace(text))
            {
                _callbacks?.OnChat(text.Trim());
                _chatDraft = string.Empty;
                chatInput.Text = string.Empty;
            }
        }, primary: true, fontSize: 11));
        send.Position = new Vector2(258, 486);
        send.Size = new Vector2(82, 30);
        host.AddChild(send);
    }

    private void BuildActionBar(CoopCampaignViewState state)
    {
        var validation = HearthlineUi.Label(_palette, _fonts,
            state.CanStart ? "Ready to launch the chapter." : state.ValidationError, 12, state.CanStart ? _palette.Jade : _palette.Danger);
        validation.Position = new Vector2(28, 688);
        validation.Size = new Vector2(700, 24);
        _dynamicRoot!.AddChild(validation);

        var difficultyLabel = HearthlineUi.Label(_palette, _fonts, $"DIFFICULTY: {state.DifficultyOverride}", 11, _palette.Muted, mono: true);
        difficultyLabel.Position = new Vector2(28, 660);
        _dynamicRoot.AddChild(difficultyLabel);
        var diffButton = Track(HearthlineUi.Button(_palette, _fonts, "CYCLE DIFFICULTY",
            () => _callbacks?.OnDifficulty(CycleDifficulty(state.DifficultyOverride)), fontSize: 10));
        diffButton.Position = new Vector2(230, 656);
        diffButton.Size = new Vector2(150, 28);
        _dynamicRoot.AddChild(diffButton);

        if (state.IsHost)
        {
            var aiPartner = Track(HearthlineUi.Button(_palette, _fonts,
                state.AllowAiPartner ? "AI PARTNER: ON" : "AI PARTNER: OFF",
                () => _callbacks?.OnAllowAiPartner(!state.AllowAiPartner), fontSize: 10, selected: state.AllowAiPartner));
            aiPartner.Position = new Vector2(392, 656);
            aiPartner.Size = new Vector2(170, 28);
            _dynamicRoot.AddChild(aiPartner);

            var launch = Track(HearthlineUi.Button(_palette, _fonts, "LAUNCH CHAPTER",
                () => _callbacks?.OnStart(), primary: true, fontSize: 15, displayFont: true));
            launch.Position = new Vector2(1004, 656);
            launch.Size = new Vector2(252, 44);
            launch.Disabled = !state.CanStart;
            _dynamicRoot.AddChild(launch);
        }
        else if (state.InRoom)
        {
            _lastIsReady = state.IsReady;
            var ready = Track(HearthlineUi.Button(_palette, _fonts, state.IsReady ? "UNREADY" : "READY",
                () => _callbacks?.OnReady(!_lastIsReady), primary: true, fontSize: 15, displayFont: true));
            ready.Position = new Vector2(1004, 656);
            ready.Size = new Vector2(252, 44);
            _dynamicRoot.AddChild(ready);
        }
    }

    private Label Divider(Vector2 position, string text)
    {
        var label = HearthlineUi.Label(_palette, _fonts, "— " + text + " —", 10, _palette.Teal, mono: true);
        label.Position = position;
        return label;
    }

    private static string CycleDifficulty(string current) => current switch
    {
        "Mission Default" => "Easy",
        "Easy" => "Normal",
        "Normal" => "Hard",
        _ => "Mission Default"
    };

    private static string ShortId(string deviceId)
    {
        var clean = new string(deviceId.Where(ch => ch != '-' && !char.IsWhiteSpace(ch)).ToArray());
        return clean.Length <= 7 ? clean : clean[..7];
    }

    private static Color RaceAccent(string raceId) => raceId switch
    {
        "earthans" => new Color("E6B85C"),
        "choir" => new Color("7FE0A5"),
        "rorgh" => new Color("FFE29A"),
        "unwritten" => new Color("5AD2E6"),
        _ => new Color("D6DCE2")
    };
}
