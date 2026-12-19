using Godot;

namespace Vibecraft.Client.UI;

public sealed record MultiplayerLobbyCallbacks(
    Action OnBack,
    Action<string, string, string> OnHost,
    Action<string, string> OnJoin,
    Action OnLeave,
    Action OnStart,
    Action<bool> OnReady,
    Action<string> OnPreset,
    Action<int> OnCycleMap,
    Action<bool> OnShareAddresses,
    Action<bool> OnAiTakeover,
    Action<int> OnKick,
    Action<string> OnChat,
    Action OnCopyInvite,
    Action<string> OnJoinTrusted,
    Action<int>? OnCycleSlotKind = null,
    Action<int>? OnCycleSlotRace = null,
    Action<int>? OnCycleSlotTeam = null,
    Action<int>? OnCycleSlotAiDifficulty = null,
    Action? OnCoopCampaign = null);

public sealed record MultiplayerSlotRow(
    int SlotIndex,
    string Kind,
    string DisplayName,
    string Race,
    int TeamId,
    bool IsHost,
    bool IsReady,
    int PingMs,
    string Transport,
    bool IsConnected,
    string AiDifficulty);

public sealed record MultiplayerRoomRow(
    string RoomName,
    string Host,
    string ScenarioId,
    string Mode,
    int Humans,
    int MaxHumans,
    string JoinTarget,
    bool IsRelay);

public sealed record MultiplayerPeerRow(string DeviceId, string DisplayName, string Endpoint);

public sealed record MultiplayerLobbyViewState(
    string DeviceId,
    bool InRoom,
    bool IsHost,
    string RoomName,
    string RoomId,
    string ScenarioId,
    string ScenarioName,
    string Preset,
    bool SharePeerAddresses,
    bool AiTakeoverOnDisconnect,
    bool CanStart,
    string ValidationError,
    string Status,
    bool IsReady,
    string InviteCode,
    IReadOnlyList<MultiplayerSlotRow> Slots,
    IReadOnlyList<MultiplayerRoomRow> DiscoveredRooms,
    IReadOnlyList<MultiplayerPeerRow> TrustedPeers,
    int LocalSlotIndex = -1);

/// <summary>
/// Hearthline-styled online multiplayer browser and 8-slot staging room. It is a
/// thin view: all networking lives in <c>Main.Multiplayer.cs</c>.
/// </summary>
public partial class MultiplayerLobbyView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private MultiplayerLobbyCallbacks? _callbacks;
    private bool _built;

    private Label? _title;
    private Label? _idPill;
    private Button? _backButton;
    private Label? _status;

    private Control? _browseRoot;
    private Control? _roomRoot;

    private LineEdit? _roomNameInput;
    private LineEdit? _relayInput;
    private LineEdit? _joinInput;
    private Label? _trustedLabel;
    private VBoxContainer? _trustedList;
    private VBoxContainer? _roomList;

    private Label? _roomTitle;
    private Label? _roomMapLabel;
    private Label? _inviteLabel;
    private VBoxContainer? _slotList;
    private Label? _chatLog;
    private LineEdit? _chatInput;
    private Label? _validationLabel;
    private Button? _readyButton;
    private Button? _startButton;
    private readonly List<string> _chatLines = new();
    private string _fullDeviceId = string.Empty;
    private bool _lastIsReady;

    public bool IsBuilt => _built;

    public void Configure(UiPalette palette, GameFonts fonts, MultiplayerLobbyCallbacks callbacks)
    {
        _palette = palette;
        _fonts = fonts;
        _callbacks = callbacks;
        Build();
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built)
        {
            HearthlineUi.ClearChildren(this);
            _built = false;
            Build();
        }
    }

    public string RoomNameInput => _roomNameInput?.Text ?? string.Empty;

    public string JoinInput => _joinInput?.Text ?? string.Empty;

    public string RelayInput => _relayInput?.Text ?? string.Empty;

    public void SetJoinInput(string text)
    {
        if (_joinInput is not null)
        {
            _joinInput.Text = text;
        }
    }

    public void AppendChat(string line)
    {
        _chatLines.Add(line);
        if (_chatLines.Count > 10)
        {
            _chatLines.RemoveAt(0);
        }

        if (_chatLog is not null)
        {
            _chatLog.Text = string.Join("\n", _chatLines);
        }
    }

    public void Refresh(MultiplayerLobbyViewState state)
    {
        if (!_built)
        {
            return;
        }

        if (_title is not null)
        {
            _title.Text = state.InRoom ? state.RoomName.ToUpperInvariant() : "ONLINE MULTIPLAYER";
        }

        if (_idPill is not null)
        {
            _idPill.Text = $"ID: {ShortId(state.DeviceId)}";
        }

        _fullDeviceId = state.DeviceId;

        if (_backButton is not null)
        {
            _backButton.Text = state.InRoom ? "← LEAVE ROOM" : "← MAIN MENU";
        }

        if (_status is not null)
        {
            _status.Text = state.Status;
        }

        if (_browseRoot is not null)
        {
            _browseRoot.Visible = !state.InRoom;
        }

        if (_roomRoot is not null)
        {
            _roomRoot.Visible = state.InRoom;
        }

        BuildTrustedList(state);
        BuildRoomList(state);
        BuildSlots(state);

        if (_roomTitle is not null)
        {
            _roomTitle.Text = state.InRoom ? $"ROOM {state.RoomId} · {state.RoomName}" : string.Empty;
        }

        if (_roomMapLabel is not null)
        {
            _roomMapLabel.Text = $"MAP: {state.ScenarioName} ({state.ScenarioId})";
        }

        if (_inviteLabel is not null)
        {
            _inviteLabel.Text = state.InviteCode.Length > 48
                ? state.InviteCode[..48] + "…"
                : state.InviteCode;
        }

        if (_validationLabel is not null)
        {
            _validationLabel.Text = state.CanStart ? "Ready to start." : state.ValidationError;
        }

        _lastIsReady = state.IsReady;
        if (_readyButton is not null)
        {
            _readyButton.Text = state.IsReady ? "UNREADY" : "READY";
            _readyButton.Visible = state.InRoom && !state.IsHost;
        }

        if (_startButton is not null)
        {
            _startButton.Visible = state.InRoom && state.IsHost;
            _startButton.Disabled = !state.CanStart;
        }
    }

    private void Build()
    {
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        AddChild(HearthlineUi.Rect(new Color(0.02f, 0.03f, 0.05f, 1f), 0, 0, 1280, 720, MouseFilterEnum.Stop));
        AddChild(HearthlineUi.Rect(new Color(0.03f, 0.045f, 0.07f, 1f), 0, 0, 1280, 76));
        AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.5f), 0, 76, 1280, 1.5f));

        _backButton = HearthlineUi.Button(_palette, _fonts, "← MAIN MENU", () => _callbacks?.OnBack(), fontSize: 13);
        _backButton.Position = new Vector2(20, 20);
        _backButton.Size = new Vector2(150, 36);
        AddChild(_backButton);

        _title = HearthlineUi.Label(_palette, _fonts, "ONLINE MULTIPLAYER", 26, new Color("F4EBDD"), display: true);
        _title.Position = new Vector2(190, 20);
        AddChild(_title);

        _idPill = HearthlineUi.Label(_palette, _fonts, "ID: --------", 13, _palette.Gold, mono: true);
        _idPill.Position = new Vector2(1004, 26);
        AddChild(_idPill);

        var copyId = HearthlineUi.Button(_palette, _fonts, "COPY MY ID", () =>
        {
            DisplayServer.ClipboardSet(_fullDeviceId);
        }, fontSize: 12);
        copyId.Position = new Vector2(1140, 20);
        copyId.Size = new Vector2(120, 36);
        AddChild(copyId);

        var coop = HearthlineUi.Button(_palette, _fonts, "2P CO-OP CAMPAIGN", () => _callbacks?.OnCoopCampaign?.Invoke(),
            primary: true, fontSize: 13, displayFont: true);
        coop.Position = new Vector2(620, 20);
        coop.Size = new Vector2(230, 36);
        AddChild(coop);

        _status = HearthlineUi.Label(_palette, _fonts, "Ready.", 12, _palette.Muted);
        _status.Position = new Vector2(20, 690);
        AddChild(_status);

        BuildBrowseView();
        BuildRoomView();
    }

    private void BuildBrowseView()
    {
        _browseRoot = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_browseRoot);

        // Left column: identity + sharing.
        _browseRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 28, 88, 380, 600));
        _browseRoot.AddChild(HeaderLabel("IDENTITY & CONNECTION SHARING", 40, 96));
        _browseRoot.AddChild(BodyLabel("Display name and cryptographic device id are used by peers to verify your session.", 40, 120, 356));

        _relayInput = AddLineEdit(_browseRoot, "relay/discovery server host:port", 40, 566, 356);
        _browseRoot.AddChild(BodyLabel("RELAY / DISCOVERY SERVER", 40, 546, 356));

        var readiness = HeaderLabel("CONNECTION READINESS", 40, 168);
        _browseRoot.AddChild(readiness);
        _browseRoot.AddChild(BodyLabel("LAN Discovery · STUN External IP · UPnP · Relay", 40, 190, 356));

        _trustedLabel = HeaderLabel("TRUSTED PEERS / SHARED ADDRESS BOOK", 40, 224);
        _browseRoot.AddChild(_trustedLabel);
        _trustedList = new VBoxContainer
        {
            Position = new Vector2(40, 250),
            Size = new Vector2(356, 280),
            MouseFilter = MouseFilterEnum.Pass
        };
        _trustedList.AddThemeConstantOverride("separation", 6);
        _browseRoot.AddChild(_trustedList);

        // Middle column: host / join.
        _browseRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 422, 88, 424, 260));
        _browseRoot.AddChild(HeaderLabel("HOST ONLINE MATCH", 436, 100));
        _roomNameInput = AddLineEdit(_browseRoot, "Room name", 436, 128, 396);
        var presets = new HBoxContainer { Position = new Vector2(436, 168), Size = new Vector2(396, 34) };
        presets.AddThemeConstantOverride("separation", 4);
        foreach (var (label, id) in new[]
                 {
                     ("PvP 1v1", "PvpOneVsOne"),
                     ("PvP Teams", "PvpTeams"),
                     ("PvP FFA", "PvpFfa"),
                     ("PvE Co-op", "PveCoop"),
                     ("Custom", "CustomMix")
                 })
        {
            var presetId = id;
            var button = HearthlineUi.Button(_palette, _fonts, label, () => _callbacks?.OnPreset(presetId), fontSize: 11);
            button.CustomMinimumSize = new Vector2(75, 34);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            presets.AddChild(button);
        }

        _browseRoot.AddChild(presets);
        var hostButton = HearthlineUi.Button(_palette, _fonts, "HOST ONLINE ROOM", () =>
            _callbacks?.OnHost(RoomNameInput, "PvpOneVsOne", RelayInput), primary: true, fontSize: 15, displayFont: true);
        hostButton.Position = new Vector2(436, 214);
        hostButton.Size = new Vector2(396, 40);
        _browseRoot.AddChild(hostButton);

        _browseRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 422, 360, 424, 200));
        _browseRoot.AddChild(HeaderLabel("JOIN ROOM", 436, 372));
        _joinInput = AddLineEdit(_browseRoot, "Invite code, host:port, deviceId@host:port, or friend id", 436, 400, 396);
        var joinButtons = new HBoxContainer { Position = new Vector2(436, 446), Size = new Vector2(396, 36) };
        joinButtons.AddThemeConstantOverride("separation", 6);
        var paste = HearthlineUi.Button(_palette, _fonts, "PASTE", () =>
        {
            var clip = DisplayServer.ClipboardGet();
            if (!string.IsNullOrWhiteSpace(clip))
            {
                SetJoinInput(clip.Trim());
            }
        }, fontSize: 12);
        paste.CustomMinimumSize = new Vector2(120, 36);
        joinButtons.AddChild(paste);
        var join = HearthlineUi.Button(_palette, _fonts, "JOIN ROOM", () => _callbacks?.OnJoin(JoinInput, RelayInput), primary: true, fontSize: 14);
        join.CustomMinimumSize = new Vector2(240, 36);
        join.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        joinButtons.AddChild(join);
        _browseRoot.AddChild(joinButtons);

        // Right column: discovered LAN & relay rooms.
        _browseRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 860, 88, 392, 600));
        _browseRoot.AddChild(HeaderLabel("DISCOVERED LAN & RELAY ROOMS", 872, 96));
        _roomList = new VBoxContainer { Position = new Vector2(872, 124), Size = new Vector2(368, 550) };
        _roomList.AddThemeConstantOverride("separation", 6);
        _browseRoot.AddChild(_roomList);
    }

    private void BuildRoomView()
    {
        _roomRoot = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_roomRoot);

        _roomRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 28, 88, 380, 530));
        _roomRoot.AddChild(HeaderLabel("ROOM CONTROLS & MAP", 40, 96));
        _roomTitle = BodyLabel(string.Empty, 40, 118, 356);
        _roomRoot.AddChild(_roomTitle);
        EditableLabel(_roomRoot, "PRESET", 40, 148);
        var presetRow = new HBoxContainer { Position = new Vector2(40, 168), Size = new Vector2(356, 34) };
        presetRow.AddThemeConstantOverride("separation", 4);
        foreach (var (label, id) in new[]
                 {
                     ("1v1", "PvpOneVsOne"),
                     ("Teams", "PvpTeams"),
                     ("FFA", "PvpFfa"),
                     ("Co-op", "PveCoop"),
                     ("Custom", "CustomMix")
                 })
        {
            var presetId = id;
            var button = HearthlineUi.Button(_palette, _fonts, label, () => _callbacks?.OnPreset(presetId), fontSize: 11);
            button.CustomMinimumSize = new Vector2(66, 34);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            presetRow.AddChild(button);
        }

        _roomRoot.AddChild(presetRow);
        _roomMapLabel = BodyLabel("MAP: —", 40, 214, 356);
        _roomRoot.AddChild(_roomMapLabel);
        var mapRow = new HBoxContainer { Position = new Vector2(40, 238), Size = new Vector2(356, 34) };
        mapRow.AddThemeConstantOverride("separation", 6);
        var prev = HearthlineUi.Button(_palette, _fonts, "←", () => _callbacks?.OnCycleMap(-1), fontSize: 14);
        prev.CustomMinimumSize = new Vector2(50, 34);
        mapRow.AddChild(prev);
        var next = HearthlineUi.Button(_palette, _fonts, "→", () => _callbacks?.OnCycleMap(1), fontSize: 14);
        next.CustomMinimumSize = new Vector2(50, 34);
        mapRow.AddChild(next);
        _roomRoot.AddChild(mapRow);

        var shareToggle = HearthlineUi.Button(_palette, _fonts, "Share Peer Addresses (Syncthing Introducer)", () => _callbacks?.OnShareAddresses(true), fontSize: 11);
        shareToggle.Position = new Vector2(40, 286);
        shareToggle.Size = new Vector2(356, 30);
        _roomRoot.AddChild(shareToggle);
        var takeoverToggle = HearthlineUi.Button(_palette, _fonts, "AI Takeover on Disconnect", () => _callbacks?.OnAiTakeover(true), fontSize: 11);
        takeoverToggle.Position = new Vector2(40, 322);
        takeoverToggle.Size = new Vector2(356, 30);
        _roomRoot.AddChild(takeoverToggle);

        var inviteHeader = HeaderLabel("INVITE & CONNECTION SHARING", 40, 366);
        _roomRoot.AddChild(inviteHeader);
        _inviteLabel = BodyLabel(string.Empty, 40, 388, 356);
        _roomRoot.AddChild(_inviteLabel);
        var copyInvite = HearthlineUi.Button(_palette, _fonts, "COPY INVITE CODE", () => _callbacks?.OnCopyInvite(), primary: true, fontSize: 13);
        copyInvite.Position = new Vector2(40, 448);
        copyInvite.Size = new Vector2(356, 38);
        _roomRoot.AddChild(copyInvite);

        // Middle column: slot roster.
        _roomRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 422, 88, 474, 530));
        _roomRoot.AddChild(HeaderLabel("8-PLAYER PVP / PVE SLOT ROSTER", 436, 96));
        _slotList = new VBoxContainer { Position = new Vector2(436, 124), Size = new Vector2(446, 486) };
        _slotList.AddThemeConstantOverride("separation", 5);
        _roomRoot.AddChild(_slotList);

        // Right column: chat + shared peers.
        _roomRoot.AddChild(HearthlineUi.Rect(new Color(0.05f, 0.075f, 0.11f, 0.92f), 910, 88, 342, 530));
        _roomRoot.AddChild(HeaderLabel("LOBBY CHAT & SHARED PEERS", 922, 96));
        _chatLog = BodyLabel(string.Empty, 922, 124, 320);
        _roomRoot.AddChild(_chatLog);
        _chatInput = AddLineEdit(_roomRoot, "Message…", 922, 546, 250);
        var send = HearthlineUi.Button(_palette, _fonts, "SEND", () =>
        {
            var text = _chatInput?.Text ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(text))
            {
                _callbacks?.OnChat(text);
                if (_chatInput is not null)
                {
                    _chatInput.Text = string.Empty;
                }
            }
        }, primary: true, fontSize: 12);
        send.Position = new Vector2(1180, 546);
        send.Size = new Vector2(72, 32);
        _roomRoot.AddChild(send);

        // Bottom action bar.
        _validationLabel = HearthlineUi.Label(_palette, _fonts, string.Empty, 12, _palette.Danger);
        _validationLabel.Position = new Vector2(28, 656);
        _validationLabel.Size = new Vector2(600, 24);
        _roomRoot.AddChild(_validationLabel);

        _readyButton = HearthlineUi.Button(_palette, _fonts, "READY", () => _callbacks?.OnReady(!_lastIsReady), primary: true, fontSize: 15, displayFont: true);
        _readyButton.Position = new Vector2(1020, 648);
        _readyButton.Size = new Vector2(232, 44);
        _roomRoot.AddChild(_readyButton);

        _startButton = HearthlineUi.Button(_palette, _fonts, "START ONLINE MATCH", () => _callbacks?.OnStart(), primary: true, fontSize: 15, displayFont: true);
        _startButton.Position = new Vector2(1000, 648);
        _startButton.Size = new Vector2(252, 44);
        _roomRoot.AddChild(_startButton);
    }

    private void BuildTrustedList(MultiplayerLobbyViewState state)
    {
        if (_trustedList is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_trustedList);
        if (state.TrustedPeers.Count == 0)
        {
            _trustedList.AddChild(BodyLabel("No trusted peers yet. Join a room to build your roster.", 0, 0, 356));
            return;
        }

        foreach (var peer in state.TrustedPeers.Take(6))
        {
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(356, 30) };
            row.AddThemeConstantOverride("separation", 4);
            var label = HearthlineUi.Label(_palette, _fonts, $"{peer.DisplayName} · {ShortId(peer.DeviceId)} · {peer.Endpoint}", 10, _palette.Text);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(label);
            var join = HearthlineUi.Button(_palette, _fonts, "JOIN", () => _callbacks?.OnJoinTrusted(peer.DeviceId), fontSize: 10);
            join.CustomMinimumSize = new Vector2(56, 26);
            row.AddChild(join);
            _trustedList.AddChild(row);
        }
    }

    private void BuildRoomList(MultiplayerLobbyViewState state)
    {
        if (_roomList is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_roomList);
        if (state.DiscoveredRooms.Count == 0)
        {
            _roomList.AddChild(BodyLabel("No LAN or relay rooms discovered yet.", 0, 0, 368));
            return;
        }

        foreach (var room in state.DiscoveredRooms.Take(9))
        {
            var card = new VBoxContainer { CustomMinimumSize = new Vector2(368, 56) };
            card.AddThemeConstantOverride("separation", 2);
            var header = new HBoxContainer();
            var name = HearthlineUi.Label(_palette, _fonts, room.RoomName, 13, _palette.Gold, mono: true);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            header.AddChild(name);
            var join = HearthlineUi.Button(_palette, _fonts, "JOIN", () => _callbacks?.OnJoin(room.JoinTarget, RelayInput), primary: true, fontSize: 11);
            join.CustomMinimumSize = new Vector2(64, 26);
            header.AddChild(join);
            card.AddChild(header);
            card.AddChild(HearthlineUi.Label(_palette, _fonts,
                $"{room.Host} · {room.Mode} · {room.ScenarioId} · {room.Humans}/{room.MaxHumans}", 10, _palette.Muted));
            _roomList.AddChild(card);
        }
    }

    private void BuildSlots(MultiplayerLobbyViewState state)
    {
        if (_slotList is null)
        {
            return;
        }

        HearthlineUi.ClearChildren(_slotList);
        foreach (var slot in state.Slots.OrderBy(s => s.SlotIndex).Take(8))
        {
            var slotIndex = slot.SlotIndex;
            var row = new HBoxContainer { CustomMinimumSize = new Vector2(446, 52) };
            row.AddThemeConstantOverride("separation", 4);

            var swatch = new ColorRect
            {
                Color = PlayerColor(slotIndex),
                CustomMinimumSize = new Vector2(8, 40),
                MouseFilter = MouseFilterEnum.Ignore
            };
            row.AddChild(swatch);

            var detail = slot.Kind == "Human"
                ? $"{slot.Transport}{(slot.PingMs > 0 ? $" · {slot.PingMs}ms" : string.Empty)}"
                : slot.Kind;
            var info = HearthlineUi.Label(_palette, _fonts,
                $"P{slotIndex + 1} · {slot.DisplayName}\n{detail}",
                10, slot.IsConnected || slot.Kind == "Ai" ? _palette.Text : _palette.Muted);
            info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(info);

            if (state.IsHost && !slot.IsHost && slot.Kind != "Human")
            {
                var kindBtn = HearthlineUi.Button(_palette, _fonts, slot.Kind.ToUpperInvariant(),
                    () => _callbacks?.OnCycleSlotKind?.Invoke(slotIndex), fontSize: 10);
                kindBtn.CustomMinimumSize = new Vector2(58, 28);
                row.AddChild(kindBtn);
            }

            if (slot.Kind is "Human" or "Ai")
            {
                var canEditSlot = (state.IsHost && (slot.IsHost || slot.Kind == "Ai")) ||
                                  (!state.IsHost && slotIndex == state.LocalSlotIndex);
                if (canEditSlot)
                {
                    var raceBtn = HearthlineUi.Button(_palette, _fonts, RaceName(slot.Race),
                        () => _callbacks?.OnCycleSlotRace?.Invoke(slotIndex), fontSize: 10);
                    raceBtn.CustomMinimumSize = new Vector2(74, 28);
                    row.AddChild(raceBtn);
                }
                else
                {
                    row.AddChild(HearthlineUi.Label(_palette, _fonts, RaceName(slot.Race), 10, _palette.Muted));
                }

                var canEditTeam = state.IsHost || (!state.IsHost && slotIndex == state.LocalSlotIndex);
                if (canEditTeam)
                {
                    var teamBtn = HearthlineUi.Button(_palette, _fonts, $"T{slot.TeamId + 1}",
                        () => _callbacks?.OnCycleSlotTeam?.Invoke(slotIndex), fontSize: 10);
                    teamBtn.CustomMinimumSize = new Vector2(36, 28);
                    row.AddChild(teamBtn);
                }
                else
                {
                    row.AddChild(HearthlineUi.Label(_palette, _fonts, $"T{slot.TeamId + 1}", 10, _palette.Muted, mono: true));
                }
            }

            if (state.IsHost && slot.Kind == "Ai")
            {
                var diffBtn = HearthlineUi.Button(_palette, _fonts, slot.AiDifficulty.ToUpperInvariant(),
                    () => _callbacks?.OnCycleSlotAiDifficulty?.Invoke(slotIndex), fontSize: 10);
                diffBtn.CustomMinimumSize = new Vector2(58, 28);
                row.AddChild(diffBtn);
            }
            else if (slot.Kind == "Human")
            {
                var status = slot.IsHost ? "HOST" : slot.IsReady ? "READY" : "WAIT";
                row.AddChild(HearthlineUi.Label(_palette, _fonts, status, 10, slot.IsReady || slot.IsHost ? _palette.Jade : _palette.Muted, mono: true));
            }

            if (state.IsHost && !slot.IsHost && slot.Kind == "Human")
            {
                var kick = HearthlineUi.Button(_palette, _fonts, "✕", () => _callbacks?.OnKick(slotIndex), danger: true, fontSize: 11);
                kick.CustomMinimumSize = new Vector2(26, 28);
                row.AddChild(kick);
            }

            _slotList.AddChild(row);
        }
    }

    private Label HeaderLabel(string text, float x, float y)
    {
        var label = HearthlineUi.Label(_palette, _fonts, text, 12, _palette.Gold, mono: true);
        label.Position = new Vector2(x, y);
        return label;
    }

    private Label BodyLabel(string text, float x, float y, float width)
    {
        var label = HearthlineUi.Label(_palette, _fonts, text, 11, _palette.Muted, wrap: true);
        label.Position = new Vector2(x, y);
        label.Size = new Vector2(width, 40);
        return label;
    }

    private void EditableLabel(Control parent, string text, float x, float y)
    {
        var label = HearthlineUi.Label(_palette, _fonts, text, 10, _palette.Muted, mono: true);
        label.Position = new Vector2(x, y);
        parent.AddChild(label);
    }

    private LineEdit AddLineEdit(Control parent, string placeholder, float x, float y, float width)
    {
        var edit = new LineEdit
        {
            PlaceholderText = placeholder,
            Position = new Vector2(x, y),
            Size = new Vector2(width, 32)
        };
        var font = _fonts.Body;
        if (font is not null)
        {
            edit.AddThemeFontOverride("font", font);
        }

        edit.AddThemeFontSizeOverride("font_size", 12);
        parent.AddChild(edit);
        return edit;
    }

    private static string ShortId(string deviceId)
    {
        var clean = new string(deviceId.Where(ch => ch != '-' && !char.IsWhiteSpace(ch)).ToArray());
        return clean.Length <= 7 ? clean : clean[..7];
    }

    private static string RaceName(string raceId) => raceId switch
    {
        "earthans" => "Earthans",
        "choir" => "Choir",
        "rorgh" => "Rorgh",
        "unwritten" => "Unwritten",
        "random" => "Random",
        _ => raceId
    };

    private static Color PlayerColor(int slot) => slot switch
    {
        0 => new Color("e6b85c"),
        1 => new Color("7fe0a5"),
        2 => new Color("5ad2e6"),
        3 => new Color("ff9f6e"),
        4 => new Color("b89cff"),
        5 => new Color("ffd06e"),
        6 => new Color("8fd4ff"),
        _ => new Color("ff8d7e")
    };
}
