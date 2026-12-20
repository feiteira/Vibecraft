using System.Globalization;
using System.Threading.Tasks;
using Godot;
using Vibecraft.Ai.Matches;
using Vibecraft.Client.UI;
using Vibecraft.Net.Discovery;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Relay;
using Vibecraft.Net.Session;
using Vibecraft.Net.Transport;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Client;

/// <summary>
/// Online multiplayer orchestration for the main scene: device identity, LAN/relay
/// discovery, lobby wiring, host/client sessions, in-battle chat and the
/// <c>--multiplayer</c> / <c>--verify-multiplayer</c> entry points.
/// </summary>
public partial class Main
{
    private string _netDirectory = string.Empty;
    private DeviceIdentity? _deviceIdentity;
    private PeerAddressBook? _peerAddressBook;
    private LanDiscoveryService? _lanDiscovery;
    private RelayClient? _relayClient;
    private MultiplayerHostSession? _mpHost;
    private MultiplayerClientSession? _mpClient;
    private MultiplayerLobbyView? _multiplayerLobbyView;
    private CoopCampaignView? _coopCampaignView;
    private CoopCampaignCatalog? _coopCampaignCatalog;
    private CampaignProgress? _coopCampaignProgress;
    private string _coopCampaignProgressPath = string.Empty;
    private string _activeCoopMissionId = string.Empty;
    private CoopMissionResultMessage? _coopDebrief;

    private string _mpDisplayName = "Commander";
    private string _mpStatus = "Ready. Host a room or paste an invite code.";
    private string _mpBannerText = string.Empty;
    private float _mpBannerTimer;
    private string _mpDesyncWarning = string.Empty;
    private readonly List<string> _mpChatLines = new();
    private bool _chatInputOpen;
    private string _chatDraft = string.Empty;
    private bool _onlineReplaySaved;
    private double _mpLobbyRefreshTimer;
    private LobbyPresetKind _mpSelectedPreset = LobbyPresetKind.PvpOneVsOne;
    private string _mpLastRelayAddress = string.Empty;

    private void InitializeMultiplayer()
    {
        try
        {
            _netDirectory = ProjectSettings.GlobalizePath("user://net");
            Directory.CreateDirectory(_netDirectory);
            _deviceIdentity = DeviceIdentity.LoadOrCreate(_netDirectory);
            _peerAddressBook = PeerAddressBook.Load(Path.Combine(_netDirectory, "peers.json"));
            _lanDiscovery = new LanDiscoveryService();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Multiplayer init failed: {exception.Message}");
        }

        _multiplayerLobbyView = AddUiView<MultiplayerLobbyView>("res://UI/MultiplayerLobbyView.tscn");
        _multiplayerLobbyView.Configure(
            UiPalette.Create(_highContrast),
            _gameFonts,
            new MultiplayerLobbyCallbacks(
                OnBack: OpenTitleScreen,
                OnHost: HostOnlineRoom,
                OnJoin: JoinOnlineRoom,
                OnLeave: LeaveOnlineRoom,
                OnStart: StartOnlineMatchFromLobby,
                OnReady: ready => _mpClient?.SetReady(ready),
                OnPreset: ApplyOnlinePreset,
                OnCycleMap: CycleOnlineMap,
                OnShareAddresses: _ => ToggleOnlineShareAddresses(),
                OnAiTakeover: _ => ToggleOnlineAiTakeover(),
                OnKick: slot => _mpHost?.KickSlot(slot, "Kicked by host."),
                OnChat: text => SendOnlineChat(text),
                OnCopyInvite: CopyOnlineInvite,
                OnJoinTrusted: id => JoinOnlineRoom(id, _multiplayerLobbyView.RelayInput),
                OnCycleSlotKind: CycleOnlineSlotKind,
                OnCycleSlotRace: CycleOnlineSlotRace,
                OnCycleSlotTeam: CycleOnlineSlotTeam,
                OnCycleSlotAiDifficulty: CycleOnlineSlotAiDifficulty,
                OnCoopCampaign: OpenCoopCampaignHub));
        RefreshMultiplayerLobbyView();
    }

    private void ShutdownMultiplayer()
    {
        try
        {
            if (_mpHost is not null)
            {
                _mpHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        catch
        {
            // Ignore shutdown races.
        }

        try
        {
            if (_mpClient is not null)
            {
                _mpClient.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        catch
        {
            // Ignore shutdown races.
        }

        _mpHost = null;
        _mpClient = null;
        _lanDiscovery?.Dispose();
        _lanDiscovery = null;
        if (_relayClient is not null)
        {
            try
            {
                _relayClient.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch
            {
                // Ignore.
            }
        }

        _relayClient = null;
        _deviceIdentity?.Dispose();
        _deviceIdentity = null;
    }

    private void OpenMultiplayerLobby()
    {
        _screen = ScreenMode.Multiplayer;
        _world?.SetWorldVisible(false);
        _audio?.PlaySfx("ui_open");
        _audio?.PlayMusic("menu");
        _multiplayerLobbyView?.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
        RefreshMultiplayerLobbyView();
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = "Vibecraft - Online Multiplayer";
        RequestRedraw();
    }

    // ---- 2-Player Co-op Campaign (The Two-Voice Register) ----------------

    private void OpenCoopCampaignHub()
    {
        _screen = ScreenMode.CoopCampaign;
        _world?.SetWorldVisible(false);
        _audio?.PlaySfx("ui_open");
        _audio?.PlayMusic("campaign");
        _coopCampaignView?.ApplyPalette(UiPalette.Create(_highContrast), _gameFonts);
        RefreshCoopCampaignView();
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = "Vibecraft - The Two-Voice Register (2P Co-op Campaign)";
        RequestRedraw();
    }

    private void HostCoopCampaignRoom(string roomName, string presetName, string relayAddress)
    {
        HostOnlineRoom(string.IsNullOrWhiteSpace(roomName) ? "Two-Voice Register" : roomName, "CoopCampaign", relayAddress);
        // Auto-select the earliest available chapter so an invite immediately briefs the partner.
        if (_mpHost is not null && _coopCampaignCatalog is not null)
        {
            var mission = SelectDefaultCoopMission();
            if (mission is not null)
            {
                _mpHost.SelectCoopMission(mission.Id, out _);
                _activeCoopMissionId = mission.Id;
            }
        }

        RefreshCoopCampaignView();
    }

    private void JoinCoopCampaignRoom(string joinTarget, string relayAddress)
    {
        JoinOnlineRoom(joinTarget, relayAddress);
        RefreshCoopCampaignView();
    }

    private CampaignMissionDefinition? SelectDefaultCoopMission()
    {
        if (_coopCampaignCatalog is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(_activeCoopMissionId) &&
            _coopCampaignCatalog.Catalog.Missions.Any(mission => mission.Id == _activeCoopMissionId))
        {
            return _coopCampaignCatalog.Catalog.GetMission(_activeCoopMissionId);
        }

        var progress = _coopCampaignProgress ?? new CampaignProgress();
        return _coopCampaignCatalog.Catalog.Missions.FirstOrDefault(mission =>
            progress.IsUnlocked(_coopCampaignCatalog.Catalog, mission.Id));
    }

    private void SelectCoopCampaignMission(string missionId)
    {
        _activeCoopMissionId = missionId;
        if (_mpHost is not null)
        {
            if (_mpHost.SelectCoopMission(missionId, out var error))
            {
                _mpStatus = $"Chapter {missionId} selected.";
            }
            else if (!string.IsNullOrWhiteSpace(error))
            {
                _mpStatus = error;
            }
        }
        else
        {
            if (_coopCampaignProgress is not null)
            {
                _coopCampaignProgress.LastSelectedMissionId = missionId;
            }

            _mpStatus = $"Chapter {missionId} selected. Host or join a room to launch it.";
        }

        PersistCoopProgress();
        RefreshCoopCampaignView();
    }

    private void SetCoopCampaignDifficulty(string difficulty)
    {
        var overrideValue = difficulty == "Mission Default" ? null : difficulty;
        _mpHost?.SetCoopOptions(null, overrideValue ?? string.Empty);
        RefreshCoopCampaignView();
    }

    private void CycleCoopCommanderRace(int commanderIndex)
    {
        var lobby = _mpHost?.Lobby ?? _mpClient?.Lobby;
        if (lobby is null || commanderIndex is < 0 or > 1)
        {
            return;
        }

        string[] races = { "earthans", "choir", "rorgh", "unwritten" };
        var current = lobby.Slots[commanderIndex].RaceId;
        var nextIndex = (Array.IndexOf(races, current) + 1 + races.Length) % races.Length;
        if (_mpHost is not null)
        {
            _mpHost.SetSlotRace(commanderIndex, races[nextIndex]);
        }
        else if (_mpClient is not null && commanderIndex == _mpClient.LocalSlotIndex)
        {
            _mpClient.SetMyRace(races[nextIndex]);
        }

        RefreshCoopCampaignView();
    }

    private void RefreshCoopCampaignView()
    {
        if (_coopCampaignView is null || _coopCampaignCatalog is null)
        {
            return;
        }

        var lobby = _mpHost?.Lobby ?? _mpClient?.Lobby;
        var inRoom = _mpHost is not null || _mpClient is not null;
        var isHost = _mpHost is not null;
        var progress = _coopCampaignProgress ?? new CampaignProgress();
        var catalog = _coopCampaignCatalog.Catalog;
        var deviceId = _deviceIdentity?.DeviceId ?? string.Empty;

        var selectedId = _activeCoopMissionId;
        if (string.IsNullOrWhiteSpace(selectedId))
        {
            selectedId = progress.LastSelectedMissionId ?? string.Empty;
        }

        if (lobby?.Settings.CoopMissionId is { Length: > 0 } roomMission)
        {
            selectedId = roomMission;
        }

        if (string.IsNullOrWhiteSpace(selectedId) || !catalog.Missions.Any(m => m.Id == selectedId))
        {
            selectedId = catalog.Missions[0].Id;
        }

        _activeCoopMissionId = selectedId;
        var selected = catalog.GetMission(selectedId);

        var rows = new List<CoopMissionRow>();
        foreach (var mission in catalog.Missions)
        {
            var completed = progress.IsCompleted(mission.Id);
            var unlocked = progress.IsUnlocked(catalog, mission.Id) || completed;
            var state = completed ? "COMPLETED" : unlocked ? "AVAILABLE" : "LOCKED";
            var outcomeId = progress.GetOutcome(mission.Id);
            var outcomeName = outcomeId is null ? string.Empty : mission.FindOutcome(outcomeId)?.Name ?? string.Empty;
            rows.Add(new CoopMissionRow(mission.Id, mission.Name, mission.ActLabel ?? "ACT I", state, outcomeName,
                string.Equals(mission.Id, selectedId, StringComparison.Ordinal)));
        }

        var validationError = string.Empty;
        var canStart = false;
        var inviteCode = string.Empty;
        if (_mpHost is not null && lobby is not null && _library is not null)
        {
            inviteCode = _mpHost.BuildInviteTicket().Encode();
            canStart = LobbyValidator.ValidateForStart(lobby, _library, out validationError,
                _mpHost.CoopMission, _coopCampaignCatalog.GetScenario(selected.ScenarioId, _library));
        }

        var isReady = _mpClient?.LocalSlotIndex is int clientSlot && lobby is not null &&
                      clientSlot >= 0 && clientSlot < lobby.Slots.Count && lobby.Slots[clientSlot].IsReady;

        var branch = string.Join(" / ", progress.MissionOutcomes
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}={pair.Value}"));

        var hostName = lobby is not null && lobby.Slots.Count > 0 ? lobby.Slots[0].DisplayName : _mpDisplayName;
        var partnerSlot = lobby is not null && lobby.Slots.Count > 1 ? lobby.Slots[1] : null;
        var partnerName = partnerSlot?.DisplayName ?? "Waiting for Partner…";
        var selectedScenario = _library is null
            ? null
            : _coopCampaignCatalog.GetScenario(selected.ScenarioId, _library);
        var biome = WorldShaders.LookFor(selectedScenario?.Biome ?? selected.ScenarioId);
        var biomeName = FormatBiomeName(biome.Id);
        var difficultyOverride = lobby?.Settings.CoopDifficultyOverride;
        if (string.IsNullOrWhiteSpace(difficultyOverride))
        {
            var fallbackDifficulty = string.IsNullOrWhiteSpace(selected.AiDifficulty)
                ? "normal"
                : selected.AiDifficulty;
            difficultyOverride = char.ToUpperInvariant(fallbackDifficulty[0]) + fallbackDifficulty[1..].ToLowerInvariant();
        }

        _coopCampaignView.Refresh(new CoopCampaignViewState(
            deviceId,
            inRoom,
            isHost,
            lobby?.Settings.RoomName ?? "Two-Voice Register",
            lobby?.Settings.RoomId ?? "—",
            _mpStatus,
            isReady,
            canStart,
            validationError,
            inviteCode,
            lobby?.Settings.AllowAiPartner ?? _mpHost?.Settings.AllowAiPartner ?? false,
            difficultyOverride,
            branch.Length == 0 ? "unset" : branch,
            progress.CompletedMissionIds.Count,
            selectedId,
            rows,
            $"{selected.Id} · {selected.Name}",
            selected.ActLabel ?? "ACT I",
            string.IsNullOrWhiteSpace(selected.LevelKind) ? "Mission" : selected.LevelKind!,
            biomeName,
            selected.StoryRecap ?? string.Empty,
            selected.Briefing,
            $"Commander 1 · {hostName}",
            $"{selected.Commander1Role}",
            selected.RaceId,
            GetPortraitTexture(PortraitIdForRace(selected.RaceId)),
            $"Commander 2 · {partnerName}",
            $"{selected.Commander2Role}",
            selected.AllyRaceId ?? "—",
            GetPortraitTexture(PortraitIdForRace(selected.AllyRaceId ?? selected.RaceId)),
            selected.AllowRaceChoice,
            _mpChatLines.TakeLast(12).ToArray()));
    }

    private static string FormatBiomeName(string biomeId)
    {
        if (string.IsNullOrWhiteSpace(biomeId))
        {
            return "Unknown Terrain";
        }

        return string.Join(
            ' ',
            biomeId.Split('_', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
    }

    private void PersistCoopProgress()
    {
        if (_coopCampaignProgress is null || string.IsNullOrWhiteSpace(_coopCampaignProgressPath))
        {
            return;
        }

        try
        {
            CampaignProgressStore.Save(_coopCampaignProgressPath, _coopCampaignProgress);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Failed to save co-op campaign progress: {exception.Message}");
        }
    }

    private void HostOnlineRoom(string roomName, string presetName, string relayAddress)
    {
        if (_deviceIdentity is null || _library is null || _table is null || _settings is null || _peerAddressBook is null)
        {
            _mpStatus = "Multiplayer is not available.";
            RefreshMultiplayerLobbyView();
            return;
        }

        LeaveOnlineRoom();

        var preset = ParseLobbyPreset(presetName);
        _mpSelectedPreset = preset;
        var settings = RoomSettings.CreateDefault(string.IsNullOrWhiteSpace(roomName) ? $"{_mpDisplayName}'s Room" : roomName.Trim());
        settings.Preset = preset;
        var host = new MultiplayerHostSession(
            _deviceIdentity,
            _library,
            _table,
            _settings,
            _peerAddressBook,
            new TlsTcpPeerTransport(),
            EnsureRelayClient(relayAddress),
            _lanDiscovery,
            _mpDisplayName,
            settings,
            _coopCampaignCatalog,
            _coopCampaignProgress);
        _mpHost = host;
        _mpStatus = "Hosting…";
        RefreshMultiplayerLobbyView();
        _ = StartHostingAsync(host);
    }

    private async Task StartHostingAsync(MultiplayerHostSession host)
    {
        try
        {
            await host.StartHostingAsync(NetConstants.DefaultListenPort, enableLanDiscovery: true, enableNatHelpers: true);
            _mpStatus = $"Hosting on port {host.BoundPort}. Share your invite code or let peers discover you on the LAN.";
        }
        catch (Exception exception)
        {
            _mpStatus = "Failed to host: " + exception.Message;
            _mpHost = null;
        }

        RefreshMultiplayerLobbyView();
    }

    private void JoinOnlineRoom(string joinTarget, string relayAddress)
    {
        if (_deviceIdentity is null || _library is null || _table is null || _settings is null || _peerAddressBook is null)
        {
            _mpStatus = "Multiplayer is not available.";
            RefreshMultiplayerLobbyView();
            return;
        }

        if (string.IsNullOrWhiteSpace(joinTarget))
        {
            _mpStatus = "Enter an invite code, host:port or device id.";
            RefreshMultiplayerLobbyView();
            return;
        }

        LeaveOnlineRoom();
        ParsedJoinTarget target;
        try
        {
            target = JoinTargetParser.Parse(
                joinTarget,
                _peerAddressBook,
                _lanDiscovery?.GetDiscoveredRooms(),
                string.IsNullOrWhiteSpace(relayAddress) ? null : relayAddress);
        }
        catch (Exception exception)
        {
            _mpStatus = "Invalid join target: " + exception.Message;
            RefreshMultiplayerLobbyView();
            return;
        }

        var client = new MultiplayerClientSession(
            _deviceIdentity,
            _library,
            _table,
            _settings,
            _peerAddressBook,
            new TlsTcpPeerTransport(),
            EnsureRelayClient(relayAddress),
            _mpDisplayName,
            _coopCampaignCatalog,
            _coopCampaignProgress);
        _mpClient = client;
        _mpStatus = "Connecting…";
        RefreshMultiplayerLobbyView();
        _ = ConnectClientAsync(client, target);
    }

    private async Task ConnectClientAsync(MultiplayerClientSession client, ParsedJoinTarget target)
    {
        try
        {
            await client.ConnectAsync(target);
            _mpStatus = $"Connected to {client.HostName}. Waiting in the lobby.";
        }
        catch (Exception exception)
        {
            _mpStatus = "Join failed: " + exception.Message;
            _mpClient = null;
        }

        RefreshMultiplayerLobbyView();
    }

    private void LeaveOnlineRoom()
    {
        try
        {
            if (_mpHost is not null)
            {
                _mpHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        catch
        {
            // Ignore.
        }

        try
        {
            if (_mpClient is not null)
            {
                _mpClient.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        catch
        {
            // Ignore.
        }

        _mpHost = null;
        _mpClient = null;
        _onlineReplaySaved = false;
        _mpStatus = "Left the room.";
    }

    private void StartOnlineMatchFromLobby()
    {
        if (_mpHost is null)
        {
            return;
        }

        if (_mpHost.TryStartMatch(out var error))
        {
            _mpStatus = "Match starting…";
        }
        else
        {
            _mpStatus = error;
        }

        RefreshMultiplayerLobbyView();
    }

    private void ApplyOnlinePreset(string presetName)
    {
        _mpSelectedPreset = ParseLobbyPreset(presetName);
        _mpHost?.ApplyPreset(_mpSelectedPreset);
        RefreshMultiplayerLobbyView();
    }

    private void CycleOnlineMap(int direction)
    {
        if (_mpHost is null || _library is null)
        {
            return;
        }

        var scenarios = _library.Scenarios.OrderBy(scenario => scenario.Id, StringComparer.Ordinal).ToArray();
        if (scenarios.Length == 0)
        {
            return;
        }

        var index = Array.FindIndex(scenarios, scenario => scenario.Id == _mpHost.Lobby.Settings.ScenarioId);
        index = (index + direction + scenarios.Length) % scenarios.Length;
        _mpHost.SetScenario(scenarios[index].Id);
        RefreshMultiplayerLobbyView();
    }

    private void ToggleOnlineShareAddresses()
    {
        if (_mpHost is null)
        {
            return;
        }

        _mpHost.SetRoomOptions(!_mpHost.Lobby.Settings.SharePeerAddresses, null, null);
        RefreshMultiplayerLobbyView();
    }

    private void ToggleOnlineAiTakeover()
    {
        if (_mpHost is null)
        {
            return;
        }

        _mpHost.SetRoomOptions(null, !_mpHost.Lobby.Settings.AiTakeoverOnDisconnect, null);
        RefreshMultiplayerLobbyView();
    }

    private void CycleOnlineSlotKind(int slotIndex)
    {
        if (_mpHost is null || slotIndex < 0 || slotIndex >= _mpHost.Lobby.Slots.Count)
        {
            return;
        }

        var next = _mpHost.Lobby.Slots[slotIndex].Kind switch
        {
            LobbySlotKind.Open => LobbySlotKind.Ai,
            LobbySlotKind.Ai => LobbySlotKind.Closed,
            _ => LobbySlotKind.Open
        };
        if (!_mpHost.SetSlotKind(slotIndex, next, out var error) && !string.IsNullOrWhiteSpace(error))
        {
            _mpStatus = error;
        }
        RefreshMultiplayerLobbyView();
    }

    private void CycleOnlineSlotRace(int slotIndex)
    {
        var lobby = _mpHost?.Lobby ?? _mpClient?.Lobby;
        if (lobby is null || slotIndex < 0 || slotIndex >= lobby.Slots.Count)
        {
            return;
        }

        string[] races = { "earthans", "choir", "rorgh", "unwritten", "random" };
        var current = lobby.Slots[slotIndex].RaceId;
        var nextIndex = (Array.IndexOf(races, current) + 1 + races.Length) % races.Length;
        var nextRace = races[nextIndex];
        if (_mpHost is not null)
        {
            _mpHost.SetSlotRace(slotIndex, nextRace);
        }
        else if (_mpClient is not null && slotIndex == _mpClient.LocalSlotIndex)
        {
            _mpClient.SetMyRace(nextRace);
        }

        RefreshMultiplayerLobbyView();
    }

    private void CycleOnlineSlotTeam(int slotIndex)
    {
        var lobby = _mpHost?.Lobby ?? _mpClient?.Lobby;
        if (lobby is null || slotIndex < 0 || slotIndex >= lobby.Slots.Count)
        {
            return;
        }

        var maxTeams = Math.Max(2, lobby.Slots.Count);
        var nextTeam = (lobby.Slots[slotIndex].TeamId + 1) % maxTeams;
        if (_mpHost is not null)
        {
            _mpHost.SetSlotTeam(slotIndex, nextTeam);
        }
        else if (_mpClient is not null && slotIndex == _mpClient.LocalSlotIndex)
        {
            _mpClient.SetMyTeam(nextTeam);
        }

        RefreshMultiplayerLobbyView();
    }

    private void CycleOnlineSlotAiDifficulty(int slotIndex)
    {
        if (_mpHost is null || slotIndex < 0 || slotIndex >= _mpHost.Lobby.Slots.Count)
        {
            return;
        }

        var current = _mpHost.Lobby.Slots[slotIndex].AiDifficulty;
        var next = current.ToLowerInvariant() switch
        {
            "easy" => Vibecraft.Ai.Bot.BotDifficulty.Normal,
            "normal" => Vibecraft.Ai.Bot.BotDifficulty.Hard,
            _ => Vibecraft.Ai.Bot.BotDifficulty.Easy
        };
        _mpHost.SetSlotAiDifficulty(slotIndex, next);
        RefreshMultiplayerLobbyView();
    }

    private void SendOnlineChat(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _mpHost?.SendChat(text);
        _mpClient?.SendChat(text);
        AppendOnlineChat($"{_mpDisplayName}: {text}");
    }

    private void CopyOnlineInvite()
    {
        var code = _mpHost?.BuildInviteTicket().Encode() ?? string.Empty;
        if (!string.IsNullOrEmpty(code))
        {
            DisplayServer.ClipboardSet(code);
            _mpStatus = "Invite code copied to clipboard.";
        }

        RefreshMultiplayerLobbyView();
    }

    private void AppendOnlineChat(string line)
    {
        _mpChatLines.Add(line);
        if (_mpChatLines.Count > 10)
        {
            _mpChatLines.RemoveAt(0);
        }

        _multiplayerLobbyView?.AppendChat(line);
    }

    private void PollMultiplayer(double delta)
    {
        if (_deviceIdentity is null)
        {
            return;
        }

        ProcessMultiplayerEvents();

        _mpLobbyRefreshTimer += delta;
        if (_screen == ScreenMode.Multiplayer && _mpLobbyRefreshTimer >= 0.75)
        {
            _mpLobbyRefreshTimer = 0;
            RefreshMultiplayerLobbyView();
        }
        else if (_screen == ScreenMode.CoopCampaign && _mpLobbyRefreshTimer >= 0.75)
        {
            _mpLobbyRefreshTimer = 0;
            RefreshCoopCampaignView();
        }

        if (_mpBannerTimer > 0)
        {
            _mpBannerTimer = Math.Max(0, _mpBannerTimer - (float)delta);
            if (_mpBannerTimer <= 0)
            {
                _mpBannerText = string.Empty;
            }
        }
    }

    private void ProcessMultiplayerEvents()
    {
        if (_mpHost is not null)
        {
            foreach (var evt in _mpHost.PollEvents())
            {
                HandleSessionEvent(evt, isHost: true);
            }
        }

        if (_mpClient is not null)
        {
            foreach (var evt in _mpClient.PollEvents())
            {
                HandleSessionEvent(evt, isHost: false);
            }
        }
    }

    private void HandleSessionEvent(SessionEvent evt, bool isHost)
    {
        switch (evt)
        {
            case LobbyUpdatedEvent:
                RefreshMultiplayerLobbyView();
                break;
            case MatchStartedEvent started:
                StartOnlineBattle(started.MatchStart, started.LocalPlayerId, started.IsReconnect);
                break;
            case ChatReceivedEvent chat:
                AppendOnlineChat($"{chat.Message.SenderName}: {chat.Message.Text}");
                break;
            case PeerStatusEvent status:
                SetOnlineBanner(status.Status.Status switch
                {
                    "connected" => $"{status.Status.DisplayName} connected.",
                    "disconnected" => $"{status.Status.DisplayName} disconnected — grace {status.Status.GraceSecondsRemaining}s.",
                    "ai_takeover" => $"{status.Status.DisplayName} left — an AI has taken command.",
                    "reclaimed" => $"{status.Status.DisplayName} reconnected.",
                    _ => status.Status.Status
                });
                RefreshMultiplayerLobbyView();
                break;
            case PeerDirectoryUpdatedEvent:
                RefreshMultiplayerLobbyView();
                break;
            case DesyncDetectedEvent desync:
                _mpDesyncWarning = $"Desync detected at tick {desync.Tick}.";
                SetOnlineBanner(_mpDesyncWarning);
                break;
            case KickedEvent kicked:
                SetOnlineBanner($"Removed from room: {kicked.Reason}");
                LeaveOnlineRoom();
                OpenMultiplayerLobby();
                break;
            case ErrorEvent error:
                SetOnlineBanner(error.Message);
                break;
            case MatchEndedEvent ended:
                SaveOnlineReplay();
                SetOnlineBanner(ended.Outcome == MatchOutcome.Ongoing ? "Match ended." : "Match complete.");
                break;
            case HostStoppedEvent:
                SetOnlineBanner("Host stopped.");
                break;
            case CoopProgressSyncedEvent synced:
                _activeCoopMissionId = synced.Progress.SelectedMissionId;
                RefreshCoopCampaignView();
                break;
            case CoopMissionCompletedEvent completed:
                _coopDebrief = completed.Result;
                if (isHost)
                {
                    PersistCoopProgress();
                }

                SetOnlineBanner(completed.Result.IsVictory
                    ? $"Chapter complete — {completed.Result.OutcomeName ?? completed.Result.MissionId}"
                    : $"Chapter failed — {completed.Result.MissionId}");
                RequestRedraw();
                break;
            case TacticalPingReceivedEvent ping:
                HandleTacticalPing(ping.Ping);
                break;
        }
    }

    private void HandleTacticalPing(TacticalPingMessage ping)
    {
        var world = new Vec2(ping.X, ping.Y);
        AddOrRefreshMinimapPing(world, MinimapPingKind.ManualAttack, ManualAttackPingDurationTicks);
        _audio?.PlaySfx("ping");
        ShowStatus($"P{ping.SenderPlayerId + 1} {ping.SenderName} — {ping.Kind} ping!", 2.0);
        RequestRedraw();
    }

    private bool TrySendTacticalPing(Vector2 screen)
    {
        if (!IsOnlineMatch || _screen != ScreenMode.Battle)
        {
            return false;
        }

        Vec2 world;
        if (MinimapRect().HasPoint(screen))
        {
            if (!TryMinimapToWorld(screen, out world))
            {
                return false;
            }
        }
        else if (MapViewRect.HasPoint(screen) && TryScreenToWorld(screen, out world))
        {
        }
        else
        {
            return false;
        }

        _mpHost?.SendTacticalPing(world.X, world.Y, "alert");
        _mpClient?.SendTacticalPing(world.X, world.Y, "alert");
        AddOrRefreshMinimapPing(world, MinimapPingKind.ManualAttack, ManualAttackPingDurationTicks);
        _audio?.PlaySfx("ping");
        ShowStatus("Tactical ping sent to your partner.", 1.5);
        return true;
    }

    private void DrawCoopDebrief()
    {
        if (_coopDebrief is null || _screen != ScreenMode.Battle || _match is null)
        {
            return;
        }

        var result = _coopDebrief;
        var width = 620f;
        var height = 340f;
        var rect = new Rect2(MapViewCenter - new Vector2(width / 2f, height / 2f), new Vector2(width, height));
        DrawRect(new Rect2(0, 0, MapViewSize.X, MapViewSize.Y), new Color(0f, 0f, 0f, 0.55f));
        DrawRect(rect, new Color(0.04f, 0.05f, 0.08f, 0.97f));
        DrawRect(rect, new Color("E6B85C"), false, 2f);

        var font = ThemeDB.FallbackFont;
        DrawString(font, new Vector2(rect.Position.X + 24f, rect.Position.Y + 40f),
            result.IsVictory ? "CHAPTER COMPLETE" : "CHAPTER FAILED", HorizontalAlignment.Left, -1f, 22, new Color("F7D68A"));
        DrawString(font, new Vector2(rect.Position.X + 24f, rect.Position.Y + 68f),
            result.OutcomeName ?? result.MissionId, HorizontalAlignment.Left, -1f, 16, new Color("9ee493"));
        if (!string.IsNullOrWhiteSpace(result.OutcomeDescription))
        {
            DrawWrappedText(result.OutcomeDescription!, new Vector2(rect.Position.X + 24f, rect.Position.Y + 96f),
                width - 48f, 14, TextColor, 20f, 6);
        }

        var next = result.NextMissionId;
        var nextRect = new Rect2(rect.Position.X + 24f, rect.End.Y - 68f, 280f, 46f);
        var hubRect = new Rect2(rect.End.X - 304f, rect.End.Y - 68f, 280f, 46f);
        DrawRect(nextRect, new Color(next is null ? 0.16f : 0.32f, next is null ? 0.16f : 0.26f, next is null ? 0.16f : 0.16f, 0.95f));
        DrawRect(nextRect, new Color("E6B85C"), false, 1.5f);
        DrawString(font, nextRect.Position + new Vector2(20f, 30f),
            next is null ? "FINAL CHAPTER" : "NEXT CHAPTER →", HorizontalAlignment.Left, -1f, 15, new Color("F7D68A"));
        DrawRect(hubRect, new Color(0.16f, 0.18f, 0.22f, 0.95f));
        DrawRect(hubRect, new Color("8ea6ba"), false, 1.5f);
        DrawString(font, hubRect.Position + new Vector2(20f, 30f), "RETURN TO CO-OP HUB", HorizontalAlignment.Left, -1f, 15, TextColor);

        _coopDebriefNextRect = nextRect;
        _coopDebriefHubRect = hubRect;
    }

    private Rect2 _coopDebriefNextRect;
    private Rect2 _coopDebriefHubRect;

    private void HandleCoopDebriefClick(Vector2 position)
    {
        if (_coopDebrief is null)
        {
            return;
        }

        if (_coopDebriefNextRect.HasPoint(position))
        {
            var next = _coopDebrief.NextMissionId;
            _coopDebrief = null;
            if (_mpHost is not null)
            {
                _mpHost.ReturnToLobbyForNextMission(next);
                _activeCoopMissionId = _mpHost.Lobby.Settings.CoopMissionId ?? _activeCoopMissionId;
            }

            _screen = ScreenMode.CoopCampaign;
            _match = null;
            _world?.SetWorldVisible(false);
            OpenCoopCampaignHub();
        }
        else if (_coopDebriefHubRect.HasPoint(position))
        {
            _coopDebrief = null;
            _screen = ScreenMode.CoopCampaign;
            _match = null;
            _world?.SetWorldVisible(false);
            OpenCoopCampaignHub();
        }
    }

    private void SetOnlineBanner(string text)
    {
        _mpBannerText = text;
        _mpBannerTimer = 6f;
        _mpStatus = text;
    }

    private void StartOnlineBattle(MatchStartMessage startMessage, int localPlayerId, bool isReconnect)
    {
        if (_library is null)
        {
            return;
        }

        var simulation = _mpHost?.Simulation ?? _mpClient?.Simulation;
        if (simulation is null)
        {
            return;
        }

        FlushActiveReplay();
        _match = simulation;
        _content = new MatchContent(_library.Catalog, simulation.Scenario);
        _localPlayerId = localPlayerId;
        var participants = startMessage.Participants
            .Select(p => new SkirmishParticipant(p.PlayerId, p.RaceId, p.StartSlot, p.TeamId, !p.IsAi))
            .ToArray();
        _currentSetup = new MatchSetupConfig(simulation.Scenario, participants);
        _humanRaceId = startMessage.Participants.FirstOrDefault(p => p.PlayerId == localPlayerId)?.RaceId ?? "earthans";
        _campaignState = _mpHost?.CampaignState ?? _mpClient?.CampaignState;
        _activeCampaignMission = _campaignState?.Mission;
        _activeCoopMissionId = _activeCampaignMission?.Id ?? _activeCoopMissionId;
        _coopDebrief = null;
        _showStoryLog = false;
        _aiOnlyMatch = false;
        _paused = false;
        _accumulator = 0;
        _outcomeSoundPlayed = false;
        _onlineReplaySaved = false;
        _selectedUnitIds.Clear();
        _selectedBuildingId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _commandLog.Clear();

        var grid = simulation.Grid;
        _cellSize = grid.Width <= 44 ? 40f : 22f;
        var start = simulation.Players.FirstOrDefault(player => player.Id == localPlayerId);
        _cameraCenter = start is not null
            ? simulation.Scenario.GetStart(start.StartSlot).Center
            : new Vec2(grid.Width * 0.5f, grid.Height * 0.5f);
        ClampCamera();

        var workerId = _library.Catalog.GetRace(_humanRaceId).WorkerUnitId;
        foreach (var unit in simulation.Units.Where(unit => unit.OwnerId == localPlayerId && unit.TypeId == workerId))
        {
            _selectedUnitIds.Add(unit.Id);
        }

        _screen = ScreenMode.Battle;
        _audio?.PlayMusic("battle");
        _lastObservation = simulation.Observe(localPlayerId);
        _world?.SetWorldVisible(true);
        _world?.Build(_library.Catalog, simulation, simulation.Scenario.Grid, spectator: false, localPlayerId: localPlayerId);
        _world?.UpdateView(simulation, _lastObservation, _cellSize, _cameraCenter, 0);
        BuildHudButtons();
        UpdateScreenViews();
        UpdateBattleHudView();
        GetWindow().Title = $"Vibecraft - Online - {simulation.Scenario.Name}";
        SetOnlineBanner(isReconnect ? "Reconnected — catching up." : "Match started.");
        RequestRedraw();
    }

    private void StepOnlineBattle(double delta)
    {
        if (_match is null)
        {
            return;
        }

        if (_mpHost is not null)
        {
            _mpHost.Pump(delta);
        }
        else if (_mpClient is not null)
        {
            _mpClient.Pump(delta);
        }

        if (!_onlineReplaySaved && _match.Outcome != MatchOutcome.Ongoing)
        {
            SaveOnlineReplay();
        }
    }

    private void SaveOnlineReplay()
    {
        if (_onlineReplaySaved || _match is null)
        {
            return;
        }

        _onlineReplaySaved = true;
        try
        {
            var document = _mpHost?.BuildReplayDocument() ?? _mpClient?.BuildReplayDocument();
            if (document is null)
            {
                return;
            }

            Directory.CreateDirectory(_replaysDirectory);
            var path = Path.Combine(_replaysDirectory, $"online_{DateTime.UtcNow:yyyyMMdd_HHmmss}.vcreplay");
            ReplayFile.Save(path, document);
            ShowStatus($"Online replay saved: {Path.GetFileName(path)}", 3.0);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Failed to save online replay: {exception.Message}");
        }
    }

    private bool HandleOnlineKey(InputEventKey key)
    {
        if (_chatInputOpen)
        {
            switch (key.Keycode)
            {
                case Key.Enter or Key.KpEnter:
                    if (!string.IsNullOrWhiteSpace(_chatDraft))
                    {
                        SendOnlineChat(_chatDraft.Trim());
                    }

                    _chatDraft = string.Empty;
                    _chatInputOpen = false;
                    return true;
                case Key.Backspace:
                    if (_chatDraft.Length > 0)
                    {
                        _chatDraft = _chatDraft[..^1];
                    }

                    return true;
                case Key.Escape:
                    _chatInputOpen = false;
                    _chatDraft = string.Empty;
                    return true;
            }

            var character = (char)key.Unicode;
            if (!char.IsControl(character) && character != '\0')
            {
                _chatDraft += character;
            }

            return true;
        }

        switch (key.Keycode)
        {
            case Key.Space:
                if (_mpHost is not null)
                {
                    _mpHost.TogglePause();
                    ShowStatus(_mpHost.IsPaused ? "Paused." : "Resumed.", 1.5);
                }
                else if (_mpClient is not null)
                {
                    _ = _mpClient.RequestPauseToggleAsync(!_mpClient.IsHostPaused);
                    ShowStatus("Pause requested.", 1.5);
                }

                return true;
            case Key.Enter or Key.KpEnter:
                _chatInputOpen = true;
                _chatDraft = string.Empty;
                ShowStatus("Chat: type your message and press Enter.", 2.0);
                return true;
            case Key.M:
                LeaveOnlineRoom();
                OpenMultiplayerLobby();
                ShowStatus("Left the online match.", 2.0);
                return true;
            case Key.F7:
                _showStoryLog = !_showStoryLog;
                ShowStatus(_showStoryLog ? "Story log opened." : "Story log closed.", 1.5);
                RequestRedraw();
                return true;
            case Key.F9:
                ShowStatus("Quick-load is unavailable during an online match.", 2.0);
                return true;
            case Key.R:
                ShowStatus("Restart is unavailable during an online match.", 2.0);
                return true;
            case Key.Tab:
                ShowStatus("Auto-play takeover is unavailable online.", 2.0);
                return true;
        }

        return false;
    }

    private void DrawMultiplayerBattleOverlay()
    {
        if (!IsOnlineMatch || _screen != ScreenMode.Battle || _match is null)
        {
            return;
        }

        var role = _mpHost is not null ? "HOST" : "CLIENT";
        var player = _match.Players.FirstOrDefault(candidate => candidate.Id == _localPlayerId);
        var team = player is null ? 0 : player.TeamId + 1;
        var peerCount = (_mpHost?.ConnectedPeerCount ?? 0) + (_mpClient is not null ? 1 : 0);
        var rtt = _mpClient?.LastRttMs ?? 0;
        var waiting = _mpClient?.IsWaitingForHost == true ? " · waiting for host…" : string.Empty;
        var pill = $"{role} · P{_localPlayerId + 1} · Team {team} · peers {peerCount}" +
                   (rtt > 0 ? $" · {rtt}ms" : string.Empty) + waiting;

        var font = ThemeDB.FallbackFont;
        var pillWidth = font.GetStringSize(pill, fontSize: 11).X + 20f;
        DrawRect(new Rect2(MapViewRect.End.X - pillWidth - 12f, 8f, pillWidth, 22f), new Color(0f, 0f, 0f, 0.62f));
        DrawString(font, new Vector2(MapViewRect.End.X - pillWidth - 4f, 24f), pill, HorizontalAlignment.Left, -1f, 11, new Color("F7D68A"));

        if (!string.IsNullOrEmpty(_mpBannerText))
        {
            DrawString(font, new Vector2(MapViewRect.Position.X + 16f, 64f), _mpBannerText, HorizontalAlignment.Left, -1f, 12, new Color("FFE28A"));
        }

        var y = MapViewRect.End.Y - 40f;
        foreach (var line in _mpChatLines.AsEnumerable().Reverse().Take(4))
        {
            DrawString(font, new Vector2(MapViewRect.Position.X + 16f, y), line, HorizontalAlignment.Left, -1f, 11, new Color(1f, 1f, 1f, 0.7f));
            y -= 16f;
        }

        if (_chatInputOpen)
        {
            DrawRect(new Rect2(MapViewRect.Position.X + 12f, MapViewRect.End.Y - 30f, 420f, 24f), new Color(0f, 0f, 0f, 0.7f));
            DrawString(font, new Vector2(MapViewRect.Position.X + 18f, MapViewRect.End.Y - 12f), "> " + _chatDraft, HorizontalAlignment.Left, -1f, 12, Colors.White);
        }

        if (!string.IsNullOrEmpty(_mpDesyncWarning))
        {
            DrawString(font, new Vector2(MapViewRect.Position.X + 16f, MapViewRect.Position.Y + 92f), _mpDesyncWarning, HorizontalAlignment.Left, -1f, 12, new Color("ff8d7e"));
        }
    }

    private void RefreshMultiplayerLobbyView()
    {
        if (_multiplayerLobbyView is null)
        {
            return;
        }

        var deviceId = _deviceIdentity?.DeviceId ?? string.Empty;
        var lobby = _mpHost?.Lobby ?? _mpClient?.Lobby;
        var inRoom = _mpHost is not null || _mpClient is not null;
        var isHost = _mpHost is not null;

        var slots = new List<MultiplayerSlotRow>();
        var validationError = string.Empty;
        var canStart = false;
        var scenarioName = string.Empty;
        var scenarioId = string.Empty;
        var preset = _mpSelectedPreset.ToString();
        var share = true;
        var takeover = true;
        var roomName = string.Empty;
        var roomId = string.Empty;
        var inviteCode = string.Empty;
        var isReady = false;

        if (lobby is not null)
        {
            preset = lobby.Settings.Preset.ToString();
            share = lobby.Settings.SharePeerAddresses;
            takeover = lobby.Settings.AiTakeoverOnDisconnect;
            roomName = lobby.Settings.RoomName;
            roomId = lobby.Settings.RoomId;
            scenarioId = lobby.Settings.ScenarioId;
            scenarioName = _library?.Scenarios.FirstOrDefault(s => s.Id == scenarioId)?.Name ?? scenarioId;
            foreach (var slot in lobby.Slots.OrderBy(s => s.SlotIndex))
            {
                slots.Add(new MultiplayerSlotRow(
                    slot.SlotIndex, slot.Kind.ToString(), slot.DisplayName, slot.RaceId, slot.TeamId,
                    slot.IsHost, slot.IsReady, slot.PingMs, slot.TransportLabel, slot.IsConnected, slot.AiDifficulty));
            }

            isReady = _mpClient?.LocalSlotIndex is int clientSlot && clientSlot >= 0 && clientSlot < lobby.Slots.Count
                ? lobby.Slots[clientSlot].IsReady
                : false;

            if (_mpHost is not null)
            {
                inviteCode = _mpHost.BuildInviteTicket().Encode();
                if (_library is not null)
                {
                    canStart = LobbyValidator.ValidateForStart(lobby, _library, out validationError);
                }
            }
        }

        var rooms = new List<MultiplayerRoomRow>();
        foreach (var beacon in _lanDiscovery?.GetDiscoveredRooms() ?? (IReadOnlyList<LanBeacon>)Array.Empty<LanBeacon>())
        {
            rooms.Add(new MultiplayerRoomRow(
                beacon.RoomName,
                beacon.DisplayName,
                beacon.ScenarioId,
                beacon.ModeSummary,
                beacon.HumanCount,
                beacon.MaxHumans,
                string.IsNullOrWhiteSpace(beacon.SourceAddress) ? beacon.DeviceId : $"{beacon.SourceAddress}:{beacon.ListenPort}",
                IsRelay: false));
        }

        var peers = (_peerAddressBook?.GetAll() ?? (IReadOnlyList<PeerBookEntry>)Array.Empty<PeerBookEntry>())
            .Select(entry => new MultiplayerPeerRow(
                entry.DeviceId,
                entry.DisplayName,
                entry.Endpoints.FirstOrDefault()?.ToDisplayString() ?? "—"))
            .ToList();

        var localSlotIndex = _mpHost is not null ? 0 : (_mpClient?.LocalSlotIndex ?? -1);
        _multiplayerLobbyView.Refresh(new MultiplayerLobbyViewState(
            deviceId, inRoom, isHost, roomName, roomId, scenarioId, scenarioName, preset,
            share, takeover, canStart, validationError, _mpStatus, isReady, inviteCode,
            slots, rooms, peers, localSlotIndex));
    }

    private RelayClient? EnsureRelayClient(string relayAddress)
    {
        var trimmed = relayAddress?.Trim() ?? string.Empty;
        if (string.Equals(trimmed, _mpLastRelayAddress, StringComparison.OrdinalIgnoreCase))
        {
            return _relayClient;
        }

        _mpLastRelayAddress = trimmed;
        try
        {
            _relayClient?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch
        {
            // Ignore.
        }

        _relayClient = null;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return null;
        }

        var host = trimmed;
        var port = NetConstants.DefaultRelayPort;
        if (trimmed.StartsWith("relay://", StringComparison.OrdinalIgnoreCase))
        {
            host = trimmed["relay://".Length..];
        }

        var colon = host.LastIndexOf(':');
        if (colon > 0 && int.TryParse(host[(colon + 1)..], out var parsedPort))
        {
            host = host[..colon];
            port = parsedPort;
        }

        _relayClient = new RelayClient(host, port);
        return _relayClient;
    }

    private static LobbyPresetKind ParseLobbyPreset(string presetName) =>
        Enum.TryParse<LobbyPresetKind>(presetName, out var preset) ? preset : LobbyPresetKind.PvpOneVsOne;

    private void RunMultiplayerSelfTest()
    {
        MultiplayerSelfTestResult result;
        try
        {
            result = Task.Run(RunMultiplayerSelfTestPhaseAAsync).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            GD.Print($"Vibecraft multiplayer selftest: FAILED {exception.Message}");
            return;
        }

        var worldOk = LoadSelfTestWorld(result);
        var lobbyOk = _multiplayerLobbyView is { IsBuilt: true } &&
                      _deviceIdentity is not null &&
                      DeviceId.IsValid(_deviceIdentity.DeviceId);
        var ok = result.Ok && worldOk && lobbyOk;
        GD.Print(
            $"Vibecraft multiplayer selftest: {(ok ? "ok" : "FAILED")} device={_deviceIdentity?.ShortId} " +
            $"peers={result.Peers} tick={result.Tick} hash={result.Hash} shared_peers={result.SharedPeers} " +
            $"world_local=P{_localPlayerId}");
    }

    private async Task<MultiplayerSelfTestResult> RunMultiplayerSelfTestPhaseAAsync()
    {
        if (_library is null || _table is null || _settings is null)
        {
            return MultiplayerSelfTestResult.Failed;
        }

        var hub = new InMemoryNetworkHub();
        var library = _library;
        var table = _table;
        var movement = _settings;
        using var hostIdentity = DeviceIdentity.CreateEphemeral();
        var host = new MultiplayerHostSession(
            hostIdentity, library, table, movement,
            new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vibecraft-selftest-host-{Guid.NewGuid():N}.json")),
            new InMemoryPeerTransport(hub),
            relayClient: null, lanDiscovery: null, hostDisplayName: "SelfTestHost",
            roomSettings: new RoomSettings
            {
                RoomId = "SELFTEST",
                RoomSecret = "SELFTEST-SECRET",
                RoomName = "Self Test Room",
                Preset = LobbyPresetKind.PvpTeams
            });

        try
        {
            await host.StartHostingAsync(0, enableLanDiscovery: false, enableNatHelpers: false);
            host.ApplyPreset(LobbyPresetKind.PvpTeams);
            host.SetSlotKind(3, LobbySlotKind.Ai, out _);

            var clients = new List<MultiplayerClientSession>();
            var clientIdentities = new List<DeviceIdentity>();
            var clientBooks = new List<PeerAddressBook>();
            for (var i = 0; i < 2; i++)
            {
                var identity = DeviceIdentity.CreateEphemeral();
                var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vibecraft-selftest-client-{Guid.NewGuid():N}.json"));
                var client = new MultiplayerClientSession(
                    identity, library, table, movement, book, new InMemoryPeerTransport(hub),
                    relayClient: null, displayName: $"SelfTestClient{i + 1}");
                await client.ConnectAsync(new ParsedJoinTarget(
                    hostIdentity.DeviceId, "SELFTEST", "SELFTEST-SECRET",
                    new[] { new PeerEndpoint(PeerEndpointKind.Loopback, "mem", host.BoundPort) }, false));
                client.SetReady(true);
                clients.Add(client);
                clientIdentities.Add(identity);
                clientBooks.Add(book);
            }

            await WaitUntilAsync(() => host.ConnectedPeerCount >= clients.Count, 4000);

            // Syncthing-style connection sharing: each client should learn the other.
            var sharedPeers = 0;
            await WaitUntilAsync(() =>
            {
                sharedPeers = 0;
                if (clientBooks[0].TryGetPeer(clientIdentities[1].DeviceId, out _))
                {
                    sharedPeers++;
                }

                if (clientBooks[1].TryGetPeer(clientIdentities[0].DeviceId, out _))
                {
                    sharedPeers++;
                }

                return sharedPeers == 2;
            }, 4000);

            if (!host.TryStartMatch(out var startError))
            {
                GD.PrintErr($"Self-test match failed to start: {startError}");
                return MultiplayerSelfTestResult.Failed;
            }

            await WaitUntilAsync(() => clients.All(c => c.IsMatchRunning), 4000);

            var hostSim = host.Simulation!;
            var hostWorkers = WorkersOf(hostSim, 0);
            var clientWorkers = clients.Select((client, index) => WorkersOf(hostSim, index + 1)).ToArray();

            const int ticks = 40;
            for (var tick = 0; tick < ticks; tick++)
            {
                if (tick == 4 && hostWorkers.Length > 0)
                {
                    host.SubmitLocalCommand(new MoveUnitsCommand(0, hostWorkers, new Vec2(4, 4)));
                }

                if (tick == 6)
                {
                    for (var index = 0; index < clients.Count; index++)
                    {
                        if (clientWorkers[index].Length > 0)
                        {
                            clients[index].SubmitLocalCommand(new MoveUnitsCommand(index + 1, clientWorkers[index], new Vec2(6 + index, 6)));
                        }
                    }
                }

                host.StepAuthoritativeTick();
                await Task.Delay(1);
                foreach (var client in clients)
                {
                    client.AdvanceAvailableTicks(64);
                }
            }

            await WaitUntilAsync(() =>
            {
                foreach (var client in clients)
                {
                    client.AdvanceAvailableTicks(64);
                }

                return clients.All(c => c.Simulation is not null && c.Simulation.Tick >= hostSim.Tick);
            }, 4000);

            var hash = hostSim.DeterminismHash();
            var converged = clients.All(c => c.Simulation!.Tick == hostSim.Tick &&
                                             string.Equals(c.Simulation.DeterminismHash(), hash, StringComparison.OrdinalIgnoreCase));

            var result = new MultiplayerSelfTestResult(
                converged && hostSim.Tick == ticks,
                3,
                hostSim.Tick,
                hash,
                sharedPeers,
                hostSim,
                hostSim.Scenario);

            foreach (var client in clients)
            {
                await client.DisposeAsync();
            }

            await host.DisposeAsync();
            return result;
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Self-test networking error: {exception.Message}");
            return MultiplayerSelfTestResult.Failed;
        }
    }

    private bool LoadSelfTestWorld(MultiplayerSelfTestResult result)
    {
        if (result.HostSimulation is null || _library is null)
        {
            return false;
        }

        FlushActiveReplay();
        _match = result.HostSimulation;
        _content = new MatchContent(_library.Catalog, result.Scenario!);
        _localPlayerId = 1;
        _world?.SetWorldVisible(true);
        _world?.Build(_library.Catalog, _match, result.Scenario!.Grid, spectator: false, localPlayerId: 1);
        _lastObservation = _match.Observe(1);
        _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
        _screen = ScreenMode.Battle;
        UpdateScreenViews();
        RequestRedraw();
        return _world is { LocalPlayerId: 1 } && _lastObservation is { PlayerId: 1 };
    }

    private void RunCoopCampaignSelfTest()
    {
        if (_coopCampaignCatalog is null || _library is null || _table is null || _settings is null)
        {
            GD.Print("Vibecraft coop-campaign selftest: FAILED catalog unavailable");
            return;
        }

        var catalog = _coopCampaignCatalog;
        var missionCount = catalog.Missions.Count;
        var actCount = catalog.Missions.Select(mission => mission.ActLabel)
            .Where(act => !string.IsNullOrWhiteSpace(act))
            .Distinct(StringComparer.Ordinal)
            .Count();

        var forkOk = catalog.Catalog.GetMission("coop.03").MissionOutcomes.Count == 2 &&
                     catalog.Catalog.GetMission("coop.03").FindOutcome("accord_salt_soil")?.NextMissionId == "coop.04a" &&
                     catalog.Catalog.GetMission("coop.03").FindOutcome("iron_cordon")?.NextMissionId == "coop.04b" &&
                     catalog.Catalog.GetMission("coop.06").MissionOutcomes.Count == 4 &&
                     catalog.Catalog.GetMission("coop.08").MissionOutcomes.Count == 3;

        var levelKindCount = catalog.Missions
            .Select(mission => mission.LevelKind)
            .Where(levelKind => !string.IsNullOrWhiteSpace(levelKind))
            .Distinct(StringComparer.Ordinal)
            .Count();
        var featureOk = catalog.Missions.All(mission =>
        {
            if (!catalog.Scenarios.TryGetValue(mission.ScenarioId, out var scenario))
            {
                return false;
            }

            return scenario.FormatVersion == 2 &&
                   scenario.Triggers.Count > 0 &&
                   scenario.Areas.Count > 0 &&
                   scenario.PreplacedUnits.Count + scenario.PreplacedBuildings.Count > 0;
        });

        var branchProgress = new CampaignProgress();
        foreach (var id in new[] { "coop.01", "coop.02", "coop.03" })
        {
            branchProgress.MarkCompleted(id);
        }

        branchProgress.RecordOutcome("coop.03", "accord_salt_soil");
        var branchOk = branchProgress.IsUnlocked(catalog.Catalog, "coop.04a") &&
                       !branchProgress.IsUnlocked(catalog.Catalog, "coop.04b") &&
                       catalog.Catalog.GetMission("coop.08").MissionOutcomes.Count == 3;

        CoopSelfTestResult result;
        try
        {
            result = Task.Run(RunCoopCampaignSelfTestPhaseAsync).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            GD.Print($"Vibecraft coop-campaign selftest: FAILED {exception.Message}");
            return;
        }

        var worldOk = LoadCoopSelfTestWorld(result);
        var ok = result.Ok && missionCount == 10 && actCount == 3 && levelKindCount >= 8 && featureOk &&
                 forkOk && branchOk && worldOk;
        GD.Print(
            $"Vibecraft coop-campaign selftest: {(ok ? "ok" : "FAILED")} missions={missionCount} acts={actCount} " +
            $"level_kinds={levelKindCount} v2_triggers={featureOk} " +
            $"tick={result.Tick} hash={result.Hash} branch={result.Branch} world_local=P{_localPlayerId}");
    }

    private async Task<CoopSelfTestResult> RunCoopCampaignSelfTestPhaseAsync()
    {
        if (_library is null || _table is null || _settings is null || _coopCampaignCatalog is null)
        {
            return CoopSelfTestResult.Failed;
        }

        var catalog = _coopCampaignCatalog;
        var progress = new CampaignProgress();
        var hub = new InMemoryNetworkHub();
        using var hostIdentity = DeviceIdentity.CreateEphemeral();
        var host = new MultiplayerHostSession(
            hostIdentity, _library, _table, _settings,
            new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vibecraft-coop-host-{Guid.NewGuid():N}.json")),
            new InMemoryPeerTransport(hub),
            relayClient: null, lanDiscovery: null, hostDisplayName: "CoopHost",
            roomSettings: new RoomSettings
            {
                RoomId = "COOP",
                RoomSecret = "COOP-SECRET",
                RoomName = "Two-Voice Register",
                Preset = LobbyPresetKind.CoopCampaign
            },
            coopCatalog: catalog,
            coopProgress: progress);

        try
        {
            await host.StartHostingAsync(0, enableLanDiscovery: false, enableNatHelpers: false);
            host.SetCoopOptions(allowAiPartner: false, difficultyOverride: null);
            if (!host.SelectCoopMission("coop.01", out var selectError))
            {
                GD.PrintErr($"Co-op self-test could not select coop.01: {selectError}");
                return CoopSelfTestResult.Failed;
            }

            var identity = DeviceIdentity.CreateEphemeral();
            var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vibecraft-coop-client-{Guid.NewGuid():N}.json"));
            var client = new MultiplayerClientSession(
                identity, _library, _table, _settings, book, new InMemoryPeerTransport(hub),
                relayClient: null, displayName: "CoopPartner",
                coopCatalog: catalog, coopProgress: new CampaignProgress());
            await client.ConnectAsync(new ParsedJoinTarget(
                hostIdentity.DeviceId, "COOP", "COOP-SECRET",
                new[] { new PeerEndpoint(PeerEndpointKind.Loopback, "mem", host.BoundPort) }, false));
            client.SetReady(true);
            await WaitUntilAsync(() =>
                host.ConnectedPeerCount >= 1 &&
                host.Lobby.Slots.Count > 1 && host.Lobby.Slots[1].IsReady, 4000);

            string startError = "timed out";
            var started = false;
            var startDeadline = DateTime.UtcNow.AddMilliseconds(4000);
            while (DateTime.UtcNow < startDeadline)
            {
                if (host.TryStartMatch(out startError))
                {
                    started = true;
                    break;
                }

                await Task.Delay(20);
            }

            if (!started)
            {
                GD.PrintErr($"Co-op self-test match failed to start: {startError}");
                await client.DisposeAsync();
                await host.DisposeAsync();
                return CoopSelfTestResult.Failed;
            }

            await WaitUntilAsync(() => client.IsMatchRunning, 4000);

            var hostSim = host.Simulation!;
            var hostWorkers = WorkersOf(hostSim, 0);
            var pingReceived = false;
            const int ticks = 60;
            for (var tick = 0; tick < ticks; tick++)
            {
                if (tick == 5)
                {
                    host.SendTacticalPing(6f, 6f, "alert");
                    if (hostWorkers.Length > 0)
                    {
                        host.SubmitLocalCommand(new MoveUnitsCommand(0, hostWorkers, new Vec2(6, 6)));
                    }
                }

                host.StepAuthoritativeTick();
                await Task.Delay(1);
                client.AdvanceAvailableTicks(64);
                if (client.PollEvents().OfType<TacticalPingReceivedEvent>().Any())
                {
                    pingReceived = true;
                }

                host.PollEvents();
            }

            await WaitUntilAsync(() =>
            {
                client.AdvanceAvailableTicks(64);
                return client.Simulation is not null && client.Simulation.Tick >= hostSim.Tick;
            }, 4000);

            var hash = hostSim.DeterminismHash();
            var converged = client.Simulation!.Tick == hostSim.Tick &&
                            string.Equals(client.Simulation.DeterminismHash(), hash, StringComparison.OrdinalIgnoreCase);
            var campaignOk = host.CampaignState is not null && client.CampaignState is not null &&
                             host.CampaignState.DialogueHistory.Count == client.CampaignState.DialogueHistory.Count;

            var result = new CoopSelfTestResult(
                converged && campaignOk && pingReceived && hostSim.Tick == ticks,
                hostSim.Tick,
                hash,
                "accord/cordon",
                hostSim,
                hostSim.Scenario);

            await client.DisposeAsync();
            await host.DisposeAsync();
            return result;
        }
        catch (Exception exception)
        {
            GD.PrintErr($"Co-op self-test error: {exception.Message}");
            return CoopSelfTestResult.Failed;
        }
    }

    private bool LoadCoopSelfTestWorld(CoopSelfTestResult result)
    {
        if (result.HostSimulation is null || _library is null || result.Scenario is null)
        {
            return false;
        }

        FlushActiveReplay();
        _match = result.HostSimulation;
        _content = new MatchContent(_library.Catalog, result.Scenario);
        _localPlayerId = 0;
        _world?.SetWorldVisible(true);
        _world?.Build(_library.Catalog, _match, result.Scenario.Grid, spectator: false, localPlayerId: 0);
        _lastObservation = _match.Observe(0);
        _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
        _screen = ScreenMode.Battle;
        UpdateScreenViews();
        RequestRedraw();
        return _world is { LocalPlayerId: 0 } && _lastObservation is { PlayerId: 0 };
    }

    private sealed record CoopSelfTestResult(
        bool Ok,
        int Tick,
        string Hash,
        string Branch,
        MatchSimulation? HostSimulation,
        MatchScenario? Scenario)
    {
        public static CoopSelfTestResult Failed { get; } = new(false, 0, string.Empty, string.Empty, null, null);
    }

    private static int[] WorkersOf(MatchSimulation sim, int playerId) =>
        sim.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == playerId && unit.Definition.IsWorker)
            .Select(unit => unit.Id)
            .ToArray();

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(5);
        }
    }

    private sealed record MultiplayerSelfTestResult(
        bool Ok,
        int Peers,
        int Tick,
        string Hash,
        int SharedPeers,
        MatchSimulation? HostSimulation,
        MatchScenario? Scenario)
    {
        public static MultiplayerSelfTestResult Failed { get; } = new(false, 0, 0, string.Empty, 0, null, null);
    }
}
