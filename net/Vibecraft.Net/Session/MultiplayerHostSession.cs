using System.Collections.Concurrent;
using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Ai.Matches;
using Vibecraft.Net.Discovery;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Relay;
using Vibecraft.Net.Transport;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Net.Session;

/// <summary>
/// Authoritative host session. Owns the lobby, runs all AI bots and the single
/// authoritative <see cref="MatchSimulation"/>, seals each tick into a command
/// stream, and shares peer addresses Syncthing-style.
/// </summary>
public sealed class MultiplayerHostSession : IAsyncDisposable
{
    private readonly DeviceIdentity _identity;
    private readonly MatchLibrary _library;
    private readonly MovementTable _table;
    private readonly MovementSettings _settings;
    private readonly PeerAddressBook _addressBook;
    private readonly IPeerTransport _transport;
    private readonly RelayClient? _relayClient;
    private readonly LanDiscoveryService? _lanDiscovery;

    private readonly object _peerGate = new();
    private readonly object _lobbyGate = new();
    private readonly object _historyGate = new();
    private readonly object _graceGate = new();
    private readonly List<PeerSession> _peers = new();
    private readonly ConcurrentQueue<SessionEvent> _events = new();
    private readonly ConcurrentQueue<QueuedCommand> _localCommands = new();
    private readonly List<SealedTickDto> _sealedHistory = new();
    private readonly Dictionary<int, AiController> _aiControllers = new();
    private readonly Dictionary<int, int> _graceTimers = new();
    private readonly HashSet<int> _takeoverPlayers = new();
    private readonly List<PeerEndpoint> _localEndpoints = new();
    private readonly CoopCampaignCatalog? _coopCatalog;
    private CampaignProgress? _coopProgress;

    private IPeerListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private Task? _heartbeatLoop;
    private long _localSequence;
    private double _accumulator;
    private bool _matchStarted;
    private bool _paused;
    private string? _pauseReason;
    private MatchStartMessage? _matchStart;
    private MatchSimulation? _simulation;
    private ReplayRecorder? _replayRecorder;
    private UpnpMappingResult? _upnpMapping;
    private string _lastKnownMatchHash = string.Empty;
    private CampaignMissionState? _campaignState;
    private bool _coopResultSent;

    public MultiplayerHostSession(
        DeviceIdentity identity,
        MatchLibrary library,
        MovementTable table,
        MovementSettings movementSettings,
        PeerAddressBook addressBook,
        IPeerTransport transport,
        RelayClient? relayClient = null,
        LanDiscoveryService? lanDiscovery = null,
        string hostDisplayName = "Host",
        RoomSettings? roomSettings = null,
        CoopCampaignCatalog? coopCatalog = null,
        CampaignProgress? coopProgress = null)
    {
        _identity = identity ?? throw new ArgumentNullException(nameof(identity));
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _table = table ?? throw new ArgumentNullException(nameof(table));
        _settings = movementSettings ?? throw new ArgumentNullException(nameof(movementSettings));
        _addressBook = addressBook ?? throw new ArgumentNullException(nameof(addressBook));
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _relayClient = relayClient;
        _lanDiscovery = lanDiscovery;
        _coopCatalog = coopCatalog;
        _coopProgress = coopProgress;
        HostName = string.IsNullOrWhiteSpace(hostDisplayName) ? "Host" : hostDisplayName.Trim();

        Lobby = RoomLobbyState.CreateEmpty();
        Lobby.Settings = roomSettings ?? RoomSettings.CreateDefault($"{HostName}'s Room");
        Lobby.HostDeviceId = _identity.DeviceId;
        Lobby.HostName = HostName;

        var host = Lobby.Slots[0];
        host.Kind = LobbySlotKind.Human;
        host.PeerDeviceId = _identity.DeviceId;
        host.DisplayName = HostName;
        host.IsHost = true;
        host.IsConnected = true;
        host.TransportLabel = "Local";
        LobbyPresets.ApplyPreset(Lobby, Lobby.Settings.Preset, _library);
    }

    public string HostName { get; }

    public DeviceIdentity Identity => _identity;

    public RoomLobbyState Lobby { get; }

    public int BoundPort => _listener?.BoundPort ?? 0;

    public bool IsHosting => _listener is not null;

    public bool IsMatchRunning => _matchStarted;

    public MatchSimulation? Simulation => _simulation;

    public RoomSettings Settings => Lobby.Settings;

    /// <summary>The live co-op campaign mission state, when a chapter is running.</summary>
    public CampaignMissionState? CampaignState => _campaignState;

    /// <summary>The most recent co-op progress snapshot broadcast to peers.</summary>
    public CoopProgressSyncMessage? LastCoopProgress { get; private set; }

    public int LocalPlayerId { get; private set; }

    public IReadOnlyList<SealedTickDto> SealedHistory
    {
        get
        {
            lock (_historyGate)
            {
                return _sealedHistory.ToArray();
            }
        }
    }

    public IReadOnlyList<PeerEndpoint> LocalEndpoints => _localEndpoints.ToArray();

    public int ConnectedPeerCount
    {
        get
        {
            lock (_peerGate)
            {
                return _peers.Count;
            }
        }
    }

    public async Task StartHostingAsync(
        int listenPort = NetConstants.DefaultListenPort,
        bool enableLanDiscovery = true,
        bool enableNatHelpers = true,
        CancellationToken ct = default)
    {
        if (_listener is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listener = await _transport.ListenAsync(_identity, listenPort, ct).ConfigureAwait(false);
        _localEndpoints.Clear();
        _localEndpoints.Add(new PeerEndpoint(PeerEndpointKind.Loopback, "127.0.0.1", _listener.BoundPort));
        foreach (var address in PeerEndpoint.DiscoverLocalLanAddresses())
        {
            _localEndpoints.Add(new PeerEndpoint(PeerEndpointKind.LanDirect, address, _listener.BoundPort));
        }

        if (_relayClient is not null)
        {
            try
            {
                var record = new RelayRegisterHost(
                    _identity.DeviceId,
                    Lobby.Settings.RoomId,
                    Lobby.Settings.RoomName,
                    HostName,
                    Lobby.Settings.ScenarioId,
                    Lobby.ConnectedHumanCount,
                    NetConstants.MaxOnlinePlayers,
                    _localEndpoints.ToArray());
                await _relayClient.RegisterHostAsync(_identity, record, ct).ConfigureAwait(false);
                _relayClient.OnIncomingTunnel = HandleRelayIncomingTunnelAsync;
            }
            catch
            {
                // Relay registration is optional; direct hosting continues.
            }
        }

        _acceptLoop = AcceptLoopAsync(_cts.Token);
        _heartbeatLoop = HeartbeatLoopAsync(_cts.Token);

        if (enableLanDiscovery && _lanDiscovery is not null)
        {
            _lanDiscovery.Start(_identity.DeviceId, BuildLanBeacon);
        }

        if (enableNatHelpers)
        {
            _ = DiscoverNatHelpersAsync(_cts.Token);
        }
    }

    // ---- Lobby mutations -------------------------------------------------

    public void ApplyPreset(LobbyPresetKind preset)
    {
        lock (_lobbyGate)
        {
            LobbyPresets.ApplyPreset(Lobby, preset, _library);
        }

        BroadcastLobbyState();
    }

    public void SetScenario(string scenarioId)
    {
        if (string.IsNullOrWhiteSpace(scenarioId) || _library.Scenarios.All(s => s.Id != scenarioId))
        {
            return;
        }

        lock (_lobbyGate)
        {
            Lobby.Settings.ScenarioId = scenarioId;
        }

        BroadcastLobbyState();
    }

    public bool SetSlotKind(int slotIndex, LobbySlotKind kind, out string error)
    {
        error = string.Empty;
        if (slotIndex is < 0 || slotIndex >= Lobby.Slots.Count)
        {
            error = "Invalid slot.";
            return false;
        }

        if (kind == LobbySlotKind.Human)
        {
            error = "Connect a peer to fill a human slot.";
            return false;
        }

        PeerSession? kick = null;
        lock (_lobbyGate)
        {
            var slot = Lobby.Slots[slotIndex];
            if (slot.IsHost)
            {
                error = "The host slot cannot be changed.";
                return false;
            }

            if (slot.Kind == LobbySlotKind.Human && kind != LobbySlotKind.Human)
            {
                lock (_peerGate)
                {
                    kick = _peers.FirstOrDefault(peer => peer.SlotIndex == slotIndex);
                }
            }

            slot.Kind = kind;
            slot.PeerDeviceId = null;
            slot.IsReady = false;
            slot.IsConnected = kind == LobbySlotKind.Ai;
            slot.AiDifficulty = kind == LobbySlotKind.Ai ? slot.AiDifficulty : "Normal";
            slot.TransportLabel = kind == LobbySlotKind.Ai ? "AI" : "—";
            LobbyPresets.NormalizeTeamLabels(Lobby);
        }

        if (kick is not null)
        {
            _ = KickPeerAsync(kick, "Slot closed by host.");
        }

        BroadcastLobbyState();
        return true;
    }

    public void SetSlotRace(int slotIndex, string raceId)
    {
        lock (_lobbyGate)
        {
            if (slotIndex < 0 || slotIndex >= Lobby.Slots.Count)
            {
                return;
            }

            if (!string.Equals(raceId, "random", StringComparison.OrdinalIgnoreCase) &&
                !_library.Catalog.Races.ContainsKey(raceId))
            {
                return;
            }

            Lobby.Slots[slotIndex].RaceId = raceId;
        }

        BroadcastLobbyState();
    }

    public void SetSlotTeam(int slotIndex, int teamId)
    {
        lock (_lobbyGate)
        {
            if (slotIndex < 0 || slotIndex >= Lobby.Slots.Count || teamId is < 0 or > 7)
            {
                return;
            }

            Lobby.Slots[slotIndex].TeamId = teamId;
        }

        BroadcastLobbyState();
    }

    public void SetSlotAiDifficulty(int slotIndex, BotDifficulty difficulty)
    {
        lock (_lobbyGate)
        {
            if (slotIndex < 0 || slotIndex >= Lobby.Slots.Count)
            {
                return;
            }

            Lobby.Slots[slotIndex].AiDifficulty = difficulty.ToString();
            LobbyPresets.NormalizeTeamLabels(Lobby);
        }

        BroadcastLobbyState();
    }

    public void SetRoomOptions(bool? sharePeerAddresses, bool? aiTakeoverOnDisconnect, string? roomName)
    {
        lock (_lobbyGate)
        {
            if (sharePeerAddresses is bool share)
            {
                Lobby.Settings.SharePeerAddresses = share;
            }

            if (aiTakeoverOnDisconnect is bool takeover)
            {
                Lobby.Settings.AiTakeoverOnDisconnect = takeover;
            }

            if (!string.IsNullOrWhiteSpace(roomName))
            {
                Lobby.Settings.RoomName = roomName.Trim();
            }
        }

        BroadcastLobbyState();
        if (Lobby.Settings.SharePeerAddresses)
        {
            BroadcastPeerDirectory();
        }
    }

    // ---- 2-Player Co-op Campaign -----------------------------------------

    /// <summary>The currently selected co-op chapter, when one is active.</summary>
    public CampaignMissionDefinition? CoopMission =>
        _coopCatalog is not null && !string.IsNullOrWhiteSpace(Lobby.Settings.CoopMissionId)
            ? _coopCatalog.Catalog.Missions.FirstOrDefault(mission => mission.Id == Lobby.Settings.CoopMissionId)
            : null;

    /// <summary>
    /// Selects a co-op chapter, locks the four co-op slots and synchronizes the
    /// chapter tree + progress to every peer.
    /// </summary>
    public bool SelectCoopMission(string missionId, out string error)
    {
        error = string.Empty;
        if (_coopCatalog is null)
        {
            error = "The co-op campaign is unavailable in this build.";
            return false;
        }

        if (_matchStarted)
        {
            error = "A match is already running.";
            return false;
        }

        var mission = _coopCatalog.Catalog.Missions.FirstOrDefault(candidate => candidate.Id == missionId);
        if (mission is null)
        {
            error = $"Unknown co-op chapter '{missionId}'.";
            return false;
        }

        if (_coopProgress is not null &&
            !_coopProgress.IsUnlocked(_coopCatalog.Catalog, missionId) &&
            !_coopProgress.IsCompleted(missionId))
        {
            error = "That chapter is still locked.";
            return false;
        }

        lock (_lobbyGate)
        {
            LobbyPresets.ApplyCoopCampaign(Lobby, mission);
        }

        if (_coopProgress is not null)
        {
            _coopProgress.LastSelectedMissionId = mission.Id;
        }

        BroadcastLobbyState();
        BroadcastCoopProgress();
        return true;
    }

    public void SetCoopOptions(bool? allowAiPartner, string? difficultyOverride)
    {
        lock (_lobbyGate)
        {
            if (allowAiPartner is bool allow)
            {
                Lobby.Settings.AllowAiPartner = allow;
            }

            if (difficultyOverride is not null)
            {
                Lobby.Settings.CoopDifficultyOverride = difficultyOverride;
            }

            if (CoopMission is { } mission)
            {
                LobbyPresets.ApplyCoopCampaign(Lobby, mission);
            }
        }

        BroadcastLobbyState();
        BroadcastCoopProgress();
    }

    /// <summary>Drops a tactical ping for the partner and relays it to every peer.</summary>
    public void SendTacticalPing(float x, float y, string kind = "alert")
    {
        var ping = new TacticalPingMessage(LocalPlayerId, HostName, x, y, kind);
        _events.Enqueue(new TacticalPingReceivedEvent(ping));
        Broadcast(NetMessageKinds.TacticalPing, ping);
    }

    /// <summary>
    /// Returns from a finished chapter to the still-connected co-op room and selects
    /// <paramref name="nextMissionId"/> so friends can brief and launch the next chapter.
    /// </summary>
    public bool ReturnToLobbyForNextMission(string? nextMissionId)
    {
        _matchStarted = false;
        _simulation = null;
        _matchStart = null;
        _replayRecorder = null;
        _campaignState = null;
        _coopResultSent = false;
        _paused = false;
        _accumulator = 0;

        _aiControllers.Clear();

        lock (_historyGate)
        {
            _sealedHistory.Clear();
        }

        lock (_graceGate)
        {
            _graceTimers.Clear();
            _takeoverPlayers.Clear();
        }

        if (!string.IsNullOrWhiteSpace(nextMissionId) &&
            SelectCoopMission(nextMissionId!, out _))
        {
            return true;
        }

        BroadcastLobbyState();
        return false;
    }

    private void BroadcastCoopProgress()
    {
        LastCoopProgress = BuildCoopProgressSnapshot();
        Broadcast(NetMessageKinds.CoopProgressSync, LastCoopProgress);
    }

    private CoopProgressSyncMessage BuildCoopProgressSnapshot()
    {
        var progress = _coopProgress ?? new CampaignProgress();
        var outcomes = progress.MissionOutcomes
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        return new CoopProgressSyncMessage(
            Lobby.Settings.CoopMissionId ?? progress.LastSelectedMissionId ?? string.Empty,
            progress.CompletedMissionIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            outcomes,
            Lobby.Settings.CoopDifficultyOverride,
            Lobby.Settings.AllowAiPartner);
    }

    public void KickSlot(int slotIndex, string reason)
    {
        PeerSession? peer;
        lock (_peerGate)
        {
            peer = _peers.FirstOrDefault(candidate => candidate.SlotIndex == slotIndex);
        }

        if (peer is not null)
        {
            _ = KickPeerAsync(peer, reason);
        }
    }

    public void SendChat(string text, string scope = "lobby")
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var message = new ChatMessage(            _identity.DeviceId,
            HostName,
            LocalPlayerId,
            scope,
            text.Trim(),
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _events.Enqueue(new ChatReceivedEvent(message));
        Broadcast(NetMessageKinds.Chat, message);
    }

    public InviteTicket BuildInviteTicket()
    {
        var endpoints = new List<PeerEndpoint>(_localEndpoints);
        if (_relayClient is not null)
        {
            endpoints.Add(new PeerEndpoint(
                PeerEndpointKind.Relay,
                _relayClient.RelayHost,
                _relayClient.RelayPort,
                _relayClient.RelayHost,
                _relayClient.RelayPort));
        }

        return new InviteTicket(
            _identity.DeviceId,
            HostName,
            Lobby.Settings.RoomId,
            Lobby.Settings.RoomSecret,
            Lobby.Settings.RoomName,
            PeerEndpoint.DeduplicateAndSort(endpoints).ToArray(),
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    // ---- Match execution -------------------------------------------------

    public bool TryStartMatch(out string error)
    {
        if (_matchStarted)
        {
            error = "Match already running.";
            return false;
        }

        List<LobbySlotState> activeSlots;
        RoomSettings settingsCopy;
        CampaignMissionDefinition? coopMission;
        MatchScenario? coopScenario;
        lock (_lobbyGate)
        {
            coopMission = CoopMission;
            coopScenario = coopMission is not null && _coopCatalog is not null
                ? _coopCatalog.GetScenario(coopMission.ScenarioId, _library)
                : null;
            if (!LobbyValidator.ValidateForStart(Lobby, _library, out error, coopMission, coopScenario))
            {
                return false;
            }

            activeSlots = Lobby.ActiveSlots.ToList();
            settingsCopy = Lobby.Settings;
        }

        if (coopMission is not null && _coopCatalog is not null)
        {
            return TryStartCoopMatch(coopMission, activeSlots, settingsCopy, out error);
        }

        var scenario = _library.GetScenario(settingsCopy.ScenarioId);
        var seed = Random.Shared.Next();
        var rng = new Random(seed);
        var picked = SkirmishPresets.PickStartSlots(
            scenario,
            activeSlots.Count,
            settingsCopy.RandomizeStartSlots ? rng : null);

        var participants = new List<MatchParticipantDto>(activeSlots.Count);
        for (var i = 0; i < activeSlots.Count; i++)
        {
            var slot = activeSlots[i];
            var race = string.Equals(slot.RaceId, "random", StringComparison.OrdinalIgnoreCase)
                ? RoomPolicy.RaceOrder[rng.Next(RoomPolicy.RaceOrder.Length)]
                : slot.RaceId;
            participants.Add(new MatchParticipantDto(
                slot.SlotIndex,
                race,
                picked[i],
                slot.TeamId,
                slot.DisplayName,
                slot.Kind == LobbySlotKind.Ai,
                slot.IsHost));
        }

        var setups = participants
            .Select(p => new PlayerSetup(p.PlayerId, p.RaceId, p.StartSlot, p.TeamId))
            .ToArray();

        _simulation = new MatchSimulation(_library.Catalog, scenario, setups, _table, _settings);
        var metadata = new ReplayMetadata
        {
            Title = settingsCopy.RoomName,
            Mode = "online",
            ScenarioId = scenario.Id,
            ScenarioName = scenario.Name
        };
        _replayRecorder = new ReplayRecorder(metadata, setups, new ReplayRecorderOptions(100, 20));
        _replayRecorder.AttachTo(_simulation);

        _matchStart = new MatchStartMessage(
            Guid.NewGuid().ToString("N"),
            scenario.Id,
            _library.Catalog.TickRate,
            seed,
            settingsCopy.InputDelayTicks,
            NetConstants.HashCheckpointIntervalTicks,
            settingsCopy.AiTakeoverOnDisconnect,
            participants.ToArray());
        _matchStarted = true;
        _paused = false;
        _accumulator = 0;
        LocalPlayerId = participants.First(p => p.IsHost).PlayerId;

        BuildAiControllers(participants, scenario);
        lock (_graceGate)
        {
            _graceTimers.Clear();
            _takeoverPlayers.Clear();
        }

        _events.Enqueue(new MatchStartedEvent(_matchStart, LocalPlayerId, false));
        Broadcast(NetMessageKinds.MatchStart, _matchStart);
        return true;
    }

    private bool TryStartCoopMatch(
        CampaignMissionDefinition mission,
        IReadOnlyList<LobbySlotState> activeSlots,
        RoomSettings settingsCopy,
        out string error)
    {
        error = string.Empty;
        var catalog = _coopCatalog!;
        var scenario = catalog.GetScenario(mission.ScenarioId, _library);

        var slots = activeSlots.OrderBy(slot => slot.SlotIndex).Take(4).ToArray();
        if (slots.Length < 4)
        {
            error = "The co-op campaign needs four slots.";
            return false;
        }

        var p1Race = string.IsNullOrWhiteSpace(slots[0].RaceId) || slots[0].RaceId == "random"
            ? mission.RaceId
            : slots[0].RaceId;
        var p2Race = string.IsNullOrWhiteSpace(slots[1].RaceId) || slots[1].RaceId == "random"
            ? mission.AllyRaceId!
            : slots[1].RaceId;

        var setups = mission.CreatePlayerSetups(scenario, p1Race, p2Race);
        var seed = Random.Shared.Next();
        var participants = new List<MatchParticipantDto>(setups.Length);
        foreach (var setup in setups)
        {
            var slot = slots[setup.PlayerId];
            participants.Add(new MatchParticipantDto(
                setup.PlayerId,
                setup.RaceId,
                setup.StartSlot,
                setup.TeamId,
                slot.DisplayName,
                slot.Kind == LobbySlotKind.Ai,
                slot.IsHost,
                setup.StartingUnits?.ToArray(),
                setup.StartingLoam,
                setup.StartingLumen));
        }

        _simulation = new MatchSimulation(_library.Catalog, scenario, setups, _table, _settings);
        _campaignState = new CampaignMissionState(mission, _simulation, 0, new[] { 0, 1 });
        _coopResultSent = false;

        var metadata = new ReplayMetadata
        {
            Title = $"{mission.Name} (co-op)",
            Mode = "coop",
            ScenarioId = scenario.Id,
            ScenarioName = scenario.Name
        };
        _replayRecorder = new ReplayRecorder(metadata, setups, new ReplayRecorderOptions(100, 20));
        _replayRecorder.AttachTo(_simulation);

        _matchStart = new MatchStartMessage(
            Guid.NewGuid().ToString("N"),
            scenario.Id,
            _library.Catalog.TickRate,
            seed,
            settingsCopy.InputDelayTicks,
            NetConstants.HashCheckpointIntervalTicks,
            settingsCopy.AiTakeoverOnDisconnect,
            participants.ToArray(),
            CoopMissionId: mission.Id);
        _matchStarted = true;
        _paused = false;
        _accumulator = 0;
        LocalPlayerId = 0;

        BuildAiControllers(participants, scenario);
        lock (_graceGate)
        {
            _graceTimers.Clear();
            _takeoverPlayers.Clear();
        }

        _events.Enqueue(new MatchStartedEvent(_matchStart, LocalPlayerId, false));
        Broadcast(NetMessageKinds.MatchStart, _matchStart);
        return true;
    }

    private void TryFinalizeCoopMatch()
    {
        if (_campaignState is null || _coopResultSent || _simulation is null)
        {
            return;
        }

        if (!_campaignState.IsDecided && _simulation.Outcome == MatchOutcome.Ongoing)
        {
            return;
        }

        _coopResultSent = true;
        var mission = _campaignState.Mission;
        var outcome = _campaignState.ResolvedOutcome;
        var victory = _campaignState.IsVictory;
        var result = new CoopMissionResultMessage(
            mission.Id,
            victory,
            outcome?.Id,
            outcome?.Name,
            outcome?.Description,
            outcome?.NextMissionId);

        if (victory && _coopProgress is not null)
        {
            _coopProgress.MarkCompleted(mission.Id);
            _coopProgress.RecordOutcome(mission.Id, outcome?.Id);
            _coopProgress.LastSelectedMissionId = mission.Id;
        }

        _events.Enqueue(new CoopMissionCompletedEvent(result));
        Broadcast(NetMessageKinds.CoopMissionResult, result);
        BroadcastCoopProgress();
    }

    public void SubmitLocalCommand(PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!_matchStarted)
        {
            return;
        }

        var dto = ReplayCommandCodec.Encode(command);
        _localCommands.Enqueue(new QueuedCommand(LocalPlayerId, Interlocked.Increment(ref _localSequence), command, dto));
    }

    /// <summary>Host-side pause toggle; broadcasts a state-only tick frame to all peers.</summary>
    public void TogglePause()
    {
        if (!_matchStarted)
        {
            return;
        }

        _paused = !_paused;
        _pauseReason = _paused ? "Paused by host." : null;
        BroadcastTickFrame(new TickFrameMessage(0, Array.Empty<ReplayCommandDto>(), _lastKnownMatchHash, _paused, _pauseReason));
    }

    public bool IsPaused => _paused;

    /// <summary>Steps a single authoritative tick. Used by Pump and deterministic tests.</summary>
    public int StepAuthoritativeTick()
    {
        var sim = _simulation;
        if (sim is null || !_matchStarted || _paused)
        {
            return 0;
        }

        if (sim.Outcome != MatchOutcome.Ongoing || _campaignState is { IsDecided: true })
        {
            TryFinalizeCoopMatch();
            return 0;
        }

        var batch = CollectTickCommands(sim);
        foreach (var entry in batch)
        {
            sim.Submit(entry.Command);
        }

        sim.Step();
        var dtos = batch.Select(entry => entry.Dto).ToArray();
        var tick = sim.Tick;
        lock (_historyGate)
        {
            _sealedHistory.Add(new SealedTickDto(tick, dtos));
        }

        string? hash = null;
        if (tick % NetConstants.HashCheckpointIntervalTicks == 0)
        {
            hash = sim.DeterminismHash();
            _lastKnownMatchHash = hash;
        }

        BroadcastTickFrame(new TickFrameMessage(tick, dtos, hash, false, null));
        UpdateGraceTimers();
        TryFinalizeCoopMatch();
        return 1;
    }

    public int Pump(double deltaSeconds)
    {
        if (_simulation is null || !_matchStarted)
        {
            return 0;
        }

        var fixedDt = 1.0 / _library.Catalog.TickRate;
        _accumulator += deltaSeconds;
        var steps = 0;
        while (_accumulator >= fixedDt && steps < NetConstants.MaxCatchupTicksPerFrame)
        {
            _accumulator -= fixedDt;
            if (StepAuthoritativeTick() == 0)
            {
                break;
            }

            steps++;
        }

        if (_accumulator > fixedDt * 4)
        {
            _accumulator = 0;
        }

        return steps;
    }

    public IReadOnlyList<SessionEvent> PollEvents()
    {
        var drained = new List<SessionEvent>();
        while (_events.TryDequeue(out var evt))
        {
            drained.Add(evt);
        }

        return drained;
    }

    /// <summary>Finalizes and returns the deterministic replay document for the running match.</summary>
    public ReplayDocument? BuildReplayDocument()
    {
        if (_replayRecorder is null || _simulation is null)
        {
            return null;
        }

        return _replayRecorder.Finish(_simulation);
    }

    // ---- Internals -------------------------------------------------------

    private void BuildAiControllers(IReadOnlyList<MatchParticipantDto> participants, MatchScenario scenario)
    {
        _aiControllers.Clear();
        var startsByPlayer = participants.ToDictionary(p => p.PlayerId, p => scenario.GetStart(p.StartSlot).Center);
        var teamCoordinators = new Dictionary<int, TeamCoordinator>();
        foreach (var teamId in participants.Select(p => p.TeamId).Distinct())
        {
            var teamParticipants = participants.Where(p => p.TeamId == teamId).ToArray();
            var teamStarts = teamParticipants.Select(p => startsByPlayer[p.PlayerId]).ToArray();
            var teamStartsByPlayer = teamParticipants.ToDictionary(p => p.PlayerId, p => startsByPlayer[p.PlayerId]);
            var hostileStarts = participants
                .Where(p => p.TeamId != teamId)
                .ToDictionary(p => p.PlayerId, p => startsByPlayer[p.PlayerId]);
            teamCoordinators[teamId] = new TeamCoordinator(teamStarts, hostileStarts, teamStartsByPlayer);
        }

        foreach (var participant in participants.Where(p => p.IsAi))
        {
            _aiControllers[participant.PlayerId] = CreateController(participant, participants, startsByPlayer, teamCoordinators);
        }
    }

    private AiController CreateController(
        MatchParticipantDto participant,
        IReadOnlyList<MatchParticipantDto> participants,
        IReadOnlyDictionary<int, Vec2> startsByPlayer,
        IReadOnlyDictionary<int, TeamCoordinator> teamCoordinators)
    {
        var ownStart = startsByPlayer[participant.PlayerId];
        var hostile = participants.Where(p => p.TeamId != participant.TeamId).ToArray();
        var target = hostile
            .OrderBy(p => Vec2.DistanceSquared(startsByPlayer[p.PlayerId], ownStart))
            .ThenBy(p => p.PlayerId)
            .FirstOrDefault();
        var hint = target is not null ? startsByPlayer[target.PlayerId] : ownStart;
        var hostileHints = hostile.Select(p => startsByPlayer[p.PlayerId]).ToArray();
        var difficulty = Enum.TryParse<BotDifficulty>(SlotDifficulty(participant.PlayerId), true, out var parsed)
            ? parsed
            : BotDifficulty.Normal;
        return new AiController
        {
            Bot = new EconomyBot(_library.Catalog, CurrentScenario().Grid, hint, difficulty, hostileHints),
            Team = teamCoordinators.GetValueOrDefault(participant.TeamId)
        };
    }

    private MatchScenario CurrentScenario()
    {
        if (_simulation is not null)
        {
            return _simulation.Scenario;
        }

        if (CoopMission is { } mission && _coopCatalog is not null)
        {
            return _coopCatalog.GetScenario(mission.ScenarioId, _library);
        }

        return _library.GetScenario(_matchStart?.ScenarioId ?? _library.DefaultScenario.Id);
    }

    private string SlotDifficulty(int slotIndex)
    {
        lock (_lobbyGate)
        {
            return slotIndex >= 0 && slotIndex < Lobby.Slots.Count
                ? Lobby.Slots[slotIndex].AiDifficulty
                : "Normal";
        }
    }

    private List<TickCommand> CollectTickCommands(MatchSimulation sim)
    {
        var list = new List<TickCommand>();
        while (_localCommands.TryDequeue(out var local))
        {
            list.Add(new TickCommand(local.PlayerId, local.Seq, local.Command, local.Dto));
        }

        PeerSession[] peers;
        lock (_peerGate)
        {
            peers = _peers.Where(p => p.IsConnected).ToArray();
        }

        foreach (var peer in peers)
        {
            while (peer.PendingCommands.TryDequeue(out var queued))
            {
                list.Add(new TickCommand(queued.PlayerId, queued.Seq, queued.Command, queued.Dto));
            }
        }

        foreach (var pair in _aiControllers.OrderBy(pair => pair.Key))
        {
            var playerId = pair.Key;
            var controller = pair.Value;
            var observation = sim.Observe(playerId);
            BotObservationAdapter.UpdateBelief(controller.Belief, observation);
            var context = BotObservationAdapter.CreateContext(observation, controller.Belief, controller.Team);
            long seq = 0;
            foreach (var command in controller.Bot.Decide(context))
            {
                list.Add(new TickCommand(playerId, seq++, command, ReplayCommandCodec.Encode(command)));
            }
        }

        return list
            .OrderBy(entry => entry.PlayerId)
            .ThenBy(entry => entry.Seq)
            .ToList();
    }

    private void UpdateGraceTimers()
    {
        List<int> expired;
        lock (_graceGate)
        {
            expired = new List<int>();
            foreach (var playerId in _graceTimers.Keys.ToArray())
            {
                var remaining = _graceTimers[playerId] - 1;
                if (remaining <= 0)
                {
                    _graceTimers.Remove(playerId);
                    expired.Add(playerId);
                }
                else
                {
                    _graceTimers[playerId] = remaining;
                }
            }
        }

        foreach (var playerId in expired)
        {
            if (!_matchStart!.AiTakeoverOnDisconnect || _aiControllers.ContainsKey(playerId))
            {
                continue;
            }

            AttachTakeoverBot(playerId);
        }
    }

    private void AttachTakeoverBot(int playerId)
    {
        var participants = _matchStart!.Participants;
        var participant = participants.FirstOrDefault(p => p.PlayerId == playerId);
        if (participant is null || _simulation is null)
        {
            return;
        }

        var scenario = CurrentScenario();
        var startsByPlayer = participants.ToDictionary(p => p.PlayerId, p => scenario.GetStart(p.StartSlot).Center);
        var teamCoordinators = new Dictionary<int, TeamCoordinator>();
        foreach (var teamId in participants.Select(p => p.TeamId).Distinct())
        {
            var teamParticipants = participants.Where(p => p.TeamId == teamId).ToArray();
            var teamStarts = teamParticipants.Select(p => startsByPlayer[p.PlayerId]).ToArray();
            var teamStartsByPlayer = teamParticipants.ToDictionary(p => p.PlayerId, p => startsByPlayer[p.PlayerId]);
            var hostileStarts = participants
                .Where(p => p.TeamId != teamId)
                .ToDictionary(p => p.PlayerId, p => startsByPlayer[p.PlayerId]);
            teamCoordinators[teamId] = new TeamCoordinator(teamStarts, hostileStarts, teamStartsByPlayer);
        }

        _aiControllers[playerId] = CreateController(participant, participants, startsByPlayer, teamCoordinators);
        lock (_graceGate)
        {
            _takeoverPlayers.Add(playerId);
        }

        var status = new PeerStatusMessage(
            string.Empty,
            participant.DisplayName,
            playerId,
            "ai_takeover",
            null);
        _events.Enqueue(new PeerStatusEvent(status));
        Broadcast(NetMessageKinds.PeerStatus, status);
    }

    private void DetachTakeoverBot(int playerId)
    {
        lock (_graceGate)
        {
            if (!_takeoverPlayers.Remove(playerId))
            {
                return;
            }
        }

        _aiControllers.Remove(playerId);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        var listener = _listener;
        if (listener is null)
        {
            return;
        }

        while (!ct.IsCancellationRequested)
        {
            IPeerConnection connection;
            try
            {
                connection = await listener.AcceptAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception)
            {
                break;
            }

            _ = HandleConnectionAsync(connection, ct);
        }
    }

    private async Task HeartbeatLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(NetConstants.HeartbeatIntervalMs, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            PeerSession[] peers;
            lock (_peerGate)
            {
                peers = _peers.ToArray();
            }

            foreach (var peer in peers)
            {
                if (now - peer.LastSeenUnixMs > NetConstants.PeerTimeoutMs)
                {
                    _ = peer.Connection.CloseAsync();
                    continue;
                }

                peer.LastPingSentUnixMs = now;
                try
                {
                    await peer.Connection.SendAsync(
                        NetEnvelope.Create(NetMessageKinds.Ping, new PingMessage(now)),
                        ct).ConfigureAwait(false);
                }
                catch
                {
                    _ = peer.Connection.CloseAsync();
                }
            }
        }
    }

    private async Task HandleRelayIncomingTunnelAsync(RelayIncomingTunnel tunnel, CancellationToken ct)
    {
        if (_relayClient is null || _cts is null)
        {
            return;
        }

        try
        {
            var connection = await _relayClient.AcceptTunnelAsync(_identity, tunnel.TunnelToken, ct).ConfigureAwait(false);
            _ = HandleConnectionAsync(connection, _cts.Token);
        }
        catch
        {
            // The tunnel failed; nothing else to do.
        }
    }

    private async Task HandleConnectionAsync(IPeerConnection connection, CancellationToken ct)
    {
        var deviceId = connection.RemoteDeviceId;
        try
        {
            NetEnvelope? first;
            while (true)
            {
                first = await connection.ReceiveAsync(ct).ConfigureAwait(false);
                if (first is null)
                {
                    await connection.CloseAsync(ct).ConfigureAwait(false);
                    return;
                }

                if (first.Kind != NetMessageKinds.Ping)
                {
                    break;
                }

                var ping = first.DeserializePayload<PingMessage>();
                await SendAsync(connection, NetEnvelope.Create(NetMessageKinds.Pong, new PongMessage(ping.SentUnixMs)), ct)
                    .ConfigureAwait(false);
            }

            if (first.Kind != NetMessageKinds.Hello)
            {
                await connection.CloseAsync(ct).ConfigureAwait(false);
                return;
            }

            var hello = first.DeserializePayload<HelloMessage>();
            if (hello.ProtocolVersion != NetConstants.ProtocolVersion ||
                !string.Equals(hello.RoomId, Lobby.Settings.RoomId, StringComparison.Ordinal) ||
                !string.Equals(hello.RoomSecret, Lobby.Settings.RoomSecret, StringComparison.Ordinal))
            {
                await SendAsync(connection, NetEnvelope.Create(NetMessageKinds.HelloAck,
                    new HelloAckMessage(false, "Room not found or wrong invite code.", _identity.DeviceId,
                        Lobby.Settings.RoomId, Lobby.Settings.RoomName, -1, false, Lobby.ToSnapshot(null))), ct)
                    .ConfigureAwait(false);
                await connection.CloseAsync(ct).ConfigureAwait(false);
                return;
            }

            if (!TryReserveSlot(connection, hello, out var slotIndex, out var isReconnect, out var error))
            {
                await SendAsync(connection, NetEnvelope.Create(NetMessageKinds.HelloAck,
                    new HelloAckMessage(false, error, _identity.DeviceId, Lobby.Settings.RoomId,
                        Lobby.Settings.RoomName, -1, false, Lobby.ToSnapshot(null))), ct).ConfigureAwait(false);
                await connection.CloseAsync(ct).ConfigureAwait(false);
                return;
            }

            var peer = new PeerSession
            {
                Connection = connection,
                DeviceId = deviceId,
                SlotIndex = slotIndex,
                DisplayName = string.IsNullOrWhiteSpace(hello.DisplayName) ? $"Peer {slotIndex}" : hello.DisplayName.Trim(),
                LastSeenUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                IsConnected = true
            };
            peer.Endpoints.AddRange(hello.SelfEndpoints ?? Array.Empty<PeerEndpoint>());
            AddObservedEndpoint(peer, connection);

            await SendAsync(connection, NetEnvelope.Create(NetMessageKinds.HelloAck,
                new HelloAckMessage(true, null, _identity.DeviceId, Lobby.Settings.RoomId, Lobby.Settings.RoomName,
                    slotIndex, isReconnect, Lobby.ToSnapshot(BuildInviteTicket().Encode()))), ct).ConfigureAwait(false);

            lock (_peerGate)
            {
                _peers.RemoveAll(existing => string.Equals(existing.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
                _peers.Add(peer);
            }

            _addressBook.UpsertPeer(deviceId, peer.DisplayName, peer.Endpoints, isTrusted: true);
            _addressBook.Save();

            DetachTakeoverBot(slotIndex);
            _events.Enqueue(new PeerJoinedEvent(deviceId, peer.DisplayName, slotIndex));

            if (isReconnect)
            {
                await SendCatchUpAsync(peer, ct).ConfigureAwait(false);
                var reclaimed = new PeerStatusMessage(deviceId, peer.DisplayName, slotIndex, "reclaimed", null);
                _events.Enqueue(new PeerStatusEvent(reclaimed));
                Broadcast(NetMessageKinds.PeerStatus, reclaimed);
            }

            BroadcastLobbyState();
            if (Lobby.Settings.SharePeerAddresses)
            {
                BroadcastPeerDirectory();
            }

            await ReceiveLoopAsync(peer, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Host shutting down.
        }
        catch (Exception)
        {
            // Fall through to cleanup.
        }

        HandleDisconnect(deviceId);
    }

    private bool TryReserveSlot(
        IPeerConnection connection,
        HelloMessage hello,
        out int slotIndex,
        out bool isReconnect,
        out string error)
    {
        slotIndex = -1;
        isReconnect = false;
        error = string.Empty;
        var deviceId = connection.RemoteDeviceId;
        lock (_lobbyGate)
        {
            var existing = Lobby.Slots.FirstOrDefault(slot =>
                slot.Kind == LobbySlotKind.Human &&
                !string.IsNullOrWhiteSpace(slot.PeerDeviceId) &&
                string.Equals(slot.PeerDeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                isReconnect = _matchStarted;
                slotIndex = existing.SlotIndex;
                existing.IsConnected = true;
                existing.DisplayName = string.IsNullOrWhiteSpace(hello.DisplayName) ? existing.DisplayName : hello.DisplayName.Trim();
                existing.TransportLabel = TransportLabelFor(connection.TransportKind);
                if (!isReconnect)
                {
                    // Duplicate connection before the match started: reuse the slot.
                    error = string.Empty;
                }

                return true;
            }

            if (_matchStarted)
            {
                error = "Match already in progress.";
                return false;
            }

            var open = Lobby.Slots.FirstOrDefault(slot => slot.Kind == LobbySlotKind.Open);
            if (open is null)
            {
                error = "Room is full.";
                return false;
            }

            open.Kind = LobbySlotKind.Human;
            open.PeerDeviceId = deviceId;
            open.DisplayName = string.IsNullOrWhiteSpace(hello.DisplayName) ? "Player" : hello.DisplayName.Trim();
            open.IsConnected = true;
            open.TransportLabel = TransportLabelFor(connection.TransportKind);
            slotIndex = open.SlotIndex;
            return true;
        }
    }

    private async Task SendCatchUpAsync(PeerSession peer, CancellationToken ct)
    {
        if (_simulation is null || _matchStart is null)
        {
            return;
        }

        SealedTickDto[] history;
        int currentTick;
        string hash;
        lock (_historyGate)
        {
            history = _sealedHistory.ToArray();
        }

        currentTick = _simulation.Tick;
        hash = _simulation.DeterminismHash();
        await SendAsync(peer.Connection, NetEnvelope.Create(NetMessageKinds.CatchUp,
            new CatchUpSnapshotMessage(_matchStart, currentTick, hash, history)), ct).ConfigureAwait(false);
    }

    private async Task ReceiveLoopAsync(PeerSession peer, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            NetEnvelope? envelope;
            try
            {
                envelope = await peer.Connection.ReceiveAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception)
            {
                break;
            }

            if (envelope is null)
            {
                break;
            }

            peer.LastSeenUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await DispatchAsync(peer, envelope, ct).ConfigureAwait(false);
        }
    }

    private async Task DispatchAsync(PeerSession peer, NetEnvelope envelope, CancellationToken ct)
    {
        switch (envelope.Kind)
        {
            case NetMessageKinds.Ping:
                var ping = envelope.DeserializePayload<PingMessage>();
                await SendAsync(peer.Connection, NetEnvelope.Create(NetMessageKinds.Pong, new PongMessage(ping.SentUnixMs)), ct)
                    .ConfigureAwait(false);
                break;
            case NetMessageKinds.Pong:
                var pong = envelope.DeserializePayload<PongMessage>();
                peer.Connection.LastRttMs = (int)Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - pong.EchoUnixMs);
                UpdateSlotPing(peer);
                break;
            case NetMessageKinds.PeerEndpoints:
                var announce = envelope.DeserializePayload<PeerEndpointsAnnounceMessage>();
                peer.Endpoints.AddRange(announce.Endpoints ?? Array.Empty<PeerEndpoint>());
                peer.Endpoints = PeerEndpoint.DeduplicateAndSort(peer.Endpoints).Take(8).ToList();
                _addressBook.UpsertPeer(peer.DeviceId, peer.DisplayName, peer.Endpoints, isTrusted: true);
                if (Lobby.Settings.SharePeerAddresses)
                {
                    BroadcastPeerDirectory();
                }

                break;
            case NetMessageKinds.LobbyUpdate:
                ApplyLobbyUpdate(peer, envelope.DeserializePayload<LobbyUpdateRequestMessage>());
                BroadcastLobbyState();
                break;
            case NetMessageKinds.Chat:
                HandleChat(peer, envelope.DeserializePayload<ChatMessage>());
                break;
            case NetMessageKinds.ClientCommand:
                HandleClientCommand(peer, envelope.DeserializePayload<ClientCommandMessage>());
                break;
            case NetMessageKinds.PauseToggle:
                HandlePauseRequest(envelope.DeserializePayload<PauseToggleMessage>());
                break;
            case NetMessageKinds.Resign:
                HandleResign(peer);
                break;
            case NetMessageKinds.DesyncReport:
                var report = envelope.DeserializePayload<DesyncReportMessage>();
                _events.Enqueue(new DesyncDetectedEvent(report.Tick, report.LocalHash, report.HostHash));
                break;
            case NetMessageKinds.TacticalPing:
                var tacticalPing = envelope.DeserializePayload<TacticalPingMessage>();
                var normalized = tacticalPing with { SenderPlayerId = peer.SlotIndex, SenderName = peer.DisplayName };
                _events.Enqueue(new TacticalPingReceivedEvent(normalized));
                BroadcastExcept(peer, NetMessageKinds.TacticalPing, normalized);
                break;
        }
    }

    private void UpdateSlotPing(PeerSession peer)
    {
        lock (_lobbyGate)
        {
            if (peer.SlotIndex >= 0 && peer.SlotIndex < Lobby.Slots.Count)
            {
                Lobby.Slots[peer.SlotIndex].PingMs = peer.Connection.LastRttMs;
            }
        }
    }

    private void ApplyLobbyUpdate(PeerSession peer, LobbyUpdateRequestMessage update)
    {
        lock (_lobbyGate)
        {
            var slotIndex = update.SlotIndex ?? peer.SlotIndex;
            if (slotIndex != peer.SlotIndex || slotIndex < 0 || slotIndex >= Lobby.Slots.Count)
            {
                // Clients may only mutate their own slot.
                return;
            }

            var slot = Lobby.Slots[slotIndex];
            if (slot.Kind != LobbySlotKind.Human || !string.Equals(slot.PeerDeviceId, peer.DeviceId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            switch (update.Action)
            {
                case "race" when update.RaceId is not null &&
                                 (string.Equals(update.RaceId, "random", StringComparison.OrdinalIgnoreCase) ||
                                  _library.Catalog.Races.ContainsKey(update.RaceId)):
                    slot.RaceId = update.RaceId;
                    break;
                case "team" when update.TeamId is int team && team is >= 0 and <= 7:
                    slot.TeamId = team;
                    break;
                case "ready" when update.IsReady is bool ready:
                    slot.IsReady = ready;
                    break;
            }
        }
    }

    private void HandleChat(PeerSession peer, ChatMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.Text))
        {
            return;
        }

        var sender = new ChatMessage(
            peer.DeviceId,
            peer.DisplayName,
            peer.SlotIndex,
            message.Scope is "team" ? "team" : "lobby",
            message.Text.Trim(),
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _events.Enqueue(new ChatReceivedEvent(sender));
        if (sender.Scope == "team")
        {
            var team = TeamOf(peer.SlotIndex);
            foreach (var other in PeersInTeam(team))
            {
                _ = SendAsync(other.Connection, NetEnvelope.Create(NetMessageKinds.Chat, sender), CancellationToken.None);
            }
        }
        else
        {
            Broadcast(NetMessageKinds.Chat, sender);
        }
    }

    private int TeamOf(int slotIndex)
    {
        lock (_lobbyGate)
        {
            return slotIndex >= 0 && slotIndex < Lobby.Slots.Count ? Lobby.Slots[slotIndex].TeamId : -1;
        }
    }

    private PeerSession[] PeersInTeam(int teamId)
    {
        lock (_peerGate)
        {
            return _peers.Where(peer => TeamOf(peer.SlotIndex) == teamId).ToArray();
        }
    }

    private void HandleClientCommand(PeerSession peer, ClientCommandMessage message)
    {
        if (!_matchStarted || _simulation is null || message.Command is null)
        {
            return;
        }

        PlayerCommand command;
        try
        {
            command = ReplayCommandCodec.Decode(message.Command);
        }
        catch (FormatException)
        {
            return;
        }

        if (command.PlayerId != peer.SlotIndex)
        {
            return;
        }

        if (command is SandboxGrantCommand && !_simulation.IsSandbox)
        {
            return;
        }

        peer.PendingCommands.Enqueue(new QueuedCommand(peer.SlotIndex, message.ClientSeq, command, message.Command));
    }

    private void HandlePauseRequest(PauseToggleMessage message)
    {
        _paused = message.RequestPause;
        _pauseReason = _paused ? "Paused by a player." : null;
        BroadcastTickFrame(new TickFrameMessage(0, Array.Empty<ReplayCommandDto>(), _lastKnownMatchHash, _paused, _pauseReason));
    }

    private void HandleResign(PeerSession peer)
    {
        if (!_matchStarted)
        {
            return;
        }

        if (_matchStart!.AiTakeoverOnDisconnect && !_aiControllers.ContainsKey(peer.SlotIndex))
        {
            AttachTakeoverBot(peer.SlotIndex);
        }

        _ = KickPeerAsync(peer, "Player resigned.");
    }

    private async Task KickPeerAsync(PeerSession peer, string reason)
    {
        try
        {
            await SendAsync(peer.Connection, NetEnvelope.Create(NetMessageKinds.Kick, new KickPeerMessage(reason)), CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch
        {
            // Ignore.
        }

        await peer.Connection.CloseAsync().ConfigureAwait(false);
    }

    private void HandleDisconnect(string deviceId)
    {
        PeerSession? peer;
        lock (_peerGate)
        {
            peer = _peers.FirstOrDefault(candidate => string.Equals(candidate.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (peer is not null)
            {
                _peers.Remove(peer);
            }
        }

        if (peer is null)
        {
            return;
        }

        peer.IsConnected = false;
        int graceSeconds = 0;
        lock (_lobbyGate)
        {
            if (peer.SlotIndex >= 0 && peer.SlotIndex < Lobby.Slots.Count)
            {
                var slot = Lobby.Slots[peer.SlotIndex];
                slot.IsConnected = false;
                slot.IsReady = false;
                if (!_matchStarted)
                {
                    slot.Kind = LobbySlotKind.Open;
                    slot.PeerDeviceId = null;
                    LobbyPresets.NormalizeTeamLabels(Lobby);
                }
            }
        }

        if (_matchStarted)
        {
            lock (_graceGate)
            {
                _graceTimers[peer.SlotIndex] = NetConstants.DisconnectGraceTicks;
            }

            graceSeconds = NetConstants.DisconnectGraceTicks / _library.Catalog.TickRate;
        }

        var status = new PeerStatusMessage(deviceId, peer.DisplayName, peer.SlotIndex, "disconnected", graceSeconds);
        _events.Enqueue(new PeerStatusEvent(status));
        _events.Enqueue(new PeerLeftEvent(deviceId, peer.SlotIndex));
        Broadcast(NetMessageKinds.PeerStatus, status);
        BroadcastLobbyState();
    }

    private void BroadcastLobbyState()
    {
        LobbyStateSnapshot snapshot;
        lock (_lobbyGate)
        {
            snapshot = Lobby.ToSnapshot(BuildInviteTicket().Encode());
        }

        _events.Enqueue(new LobbyUpdatedEvent(RoomLobbyState.FromSnapshot(snapshot)));
        Broadcast(NetMessageKinds.LobbyState, new LobbyStateMessage(snapshot));
    }

    private void BroadcastPeerDirectory()
    {
        SharedPeerRecord[] records;
        lock (_peerGate)
        {
            records = _peers
                .Select(peer => new SharedPeerRecord(
                    peer.DeviceId,
                    peer.DisplayName,
                    PeerEndpoint.DeduplicateAndSort(peer.Endpoints).Take(8).ToArray(),
                    IsTrusted: true,
                    IsIntroducer: false))
                .ToArray();
        }

        foreach (var peer in _peers.ToArray())
        {
            var others = records
                .Where(record => !string.Equals(record.DeviceId, peer.DeviceId, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            _ = SendAsync(peer.Connection,
                NetEnvelope.Create(NetMessageKinds.PeerDirectory, new PeerDirectoryMessage(_identity.DeviceId, others)),
                CancellationToken.None);
        }

        _events.Enqueue(new PeerDirectoryUpdatedEvent(records.Length));
    }

    private void BroadcastTickFrame(TickFrameMessage frame)
    {
        Broadcast(NetMessageKinds.TickFrame, frame);
    }

    private void BroadcastExcept<T>(PeerSession exclude, string kind, T payload)
    {
        var envelope = NetEnvelope.Create(kind, payload);
        PeerSession[] peers;
        lock (_peerGate)
        {
            peers = _peers.Where(peer => !ReferenceEquals(peer, exclude)).ToArray();
        }

        foreach (var peer in peers)
        {
            _ = SendAsync(peer.Connection, envelope, CancellationToken.None);
        }
    }

    private void Broadcast<T>(string kind, T payload)
    {
        var envelope = NetEnvelope.Create(kind, payload);
        PeerSession[] peers;
        lock (_peerGate)
        {
            peers = _peers.ToArray();
        }

        foreach (var peer in peers)
        {
            _ = SendAsync(peer.Connection, envelope, CancellationToken.None);
        }
    }

    private static async Task SendAsync(IPeerConnection connection, NetEnvelope envelope, CancellationToken ct)
    {
        try
        {
            await connection.SendAsync(envelope, ct).ConfigureAwait(false);
        }
        catch
        {
            // A failed send is handled by the receive loop / heartbeat timeout.
        }
    }

    private void AddObservedEndpoint(PeerSession peer, IPeerConnection connection)
    {
        var description = connection.RemoteEndpointDescription;
        var colon = description.LastIndexOf(':');
        if (colon > 0 && int.TryParse(description[(colon + 1)..], out var port) && port is > 0 and <= 65535)
        {
            peer.Endpoints.Add(new PeerEndpoint(PeerEndpointKind.Observed, description[..colon], port));
        }
    }

    private LanBeacon BuildLanBeacon()
    {
        lock (_lobbyGate)
        {
            return new LanBeacon
            {
                DeviceId = _identity.DeviceId,
                DisplayName = HostName,
                RoomId = Lobby.Settings.RoomId,
                RoomName = Lobby.Settings.RoomName,
                ScenarioId = Lobby.Settings.ScenarioId,
                ModeSummary = Lobby.Settings.Preset.ToString(),
                HumanCount = Lobby.ConnectedHumanCount,
                MaxHumans = NetConstants.MaxOnlinePlayers,
                TotalSlots = Lobby.ActiveSlotCount,
                ListenPort = BoundPort,
                TimestampUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
    }

    private async Task DiscoverNatHelpersAsync(CancellationToken ct)
    {
        try
        {
            var stunTask = StunClient.DiscoverPublicEndpointAsync(ct: ct);
            var upnpTask = UpnpPortMapper.TryMapPortAsync(BoundPort, BoundPort, "Vibecraft", 2000, ct);
            await Task.WhenAll(stunTask, upnpTask).ConfigureAwait(false);

            if (stunTask.Result is { } external)
            {
                _localEndpoints.Add(new PeerEndpoint(
                    PeerEndpointKind.WanDirect,
                    external.Address.ToString(),
                    BoundPort,
                    ObservedAtUnixMs: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            }

            if (upnpTask.Result is { } mapping && !string.IsNullOrWhiteSpace(mapping.ExternalIp))
            {
                _upnpMapping = mapping;
                _localEndpoints.Add(new PeerEndpoint(
                    PeerEndpointKind.WanDirect,
                    mapping.ExternalIp,
                    mapping.ExternalPort,
                    ObservedAtUnixMs: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            }

            if (_localEndpoints.Count > 1 && Lobby.Settings.SharePeerAddresses)
            {
                BroadcastPeerDirectory();
            }
        }
        catch
        {
            // NAT helpers are best-effort.
        }
    }

    private static string TransportLabelFor(PeerEndpointKind kind) => kind switch
    {
        PeerEndpointKind.Loopback => "Local",
        PeerEndpointKind.LanDirect => "LAN",
        PeerEndpointKind.WanDirect => "Direct",
        PeerEndpointKind.Observed => "Direct",
        PeerEndpointKind.Relay => "Relay",
        _ => "Direct"
    };

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        try
        {
            if (_listener is not null)
            {
                await _listener.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            // Ignore.
        }

        _lanDiscovery?.Stop();

        if (_relayClient is not null)
        {
            try
            {
                await _relayClient.StopAsync().ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }
        }

        if (_upnpMapping is not null)
        {
            await UpnpPortMapper.TryUnmapPortAsync(_upnpMapping).ConfigureAwait(false);
        }

        PeerSession[] peers;
        lock (_peerGate)
        {
            peers = _peers.ToArray();
            _peers.Clear();
        }

        foreach (var peer in peers)
        {
            try
            {
                await peer.Connection.CloseAsync().ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }
        }

        _listener = null;
        _events.Enqueue(new HostStoppedEvent());
    }

    private readonly record struct QueuedCommand(int PlayerId, long Seq, PlayerCommand Command, ReplayCommandDto Dto);

    private readonly record struct TickCommand(int PlayerId, long Seq, PlayerCommand Command, ReplayCommandDto Dto);

    private sealed class AiController
    {
        public required EconomyBot Bot { get; init; }

        public BeliefState Belief { get; } = new();

        public TeamCoordinator? Team { get; init; }
    }

    private sealed class PeerSession
    {
        public required IPeerConnection Connection { get; init; }

        public required string DeviceId { get; init; }

        public required int SlotIndex { get; init; }

        public required string DisplayName { get; init; }

        public long LastSeenUnixMs { get; set; }

        public long LastPingSentUnixMs { get; set; }

        public bool IsConnected { get; set; }

        public List<PeerEndpoint> Endpoints { get; set; } = new();

        public ConcurrentQueue<QueuedCommand> PendingCommands { get; } = new();
    }
}
