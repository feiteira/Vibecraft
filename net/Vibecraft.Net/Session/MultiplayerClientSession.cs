using System.Collections.Concurrent;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Relay;
using Vibecraft.Net.Transport;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Net.Session;

/// <summary>
/// Online client session. Dials the host with mutual TLS, participates in the
/// lobby, forwards local commands and steps a local <see cref="MatchSimulation"/>
/// from the host's sealed tick stream.
/// </summary>
public sealed class MultiplayerClientSession : IAsyncDisposable
{
    private readonly DeviceIdentity _identity;
    private readonly MatchLibrary _library;
    private readonly MovementTable _table;
    private readonly MovementSettings _settings;
    private readonly PeerAddressBook _addressBook;
    private readonly IPeerTransport _transport;
    private readonly RelayClient? _relayClient;
    private readonly string _displayName;
    private readonly CoopCampaignCatalog? _coopCatalog;
    private readonly CampaignProgress? _coopProgress;

    private readonly object _tickGate = new();
    private readonly Dictionary<int, TickFrameMessage> _incomingTicks = new();
    private readonly ConcurrentQueue<SessionEvent> _events = new();

    private IPeerConnection? _connection;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;
    private Task? _heartbeatLoop;
    private MatchSimulation? _simulation;
    private ReplayRecorder? _replayRecorder;
    private MatchStartMessage? _matchStart;
    private CampaignMissionState? _campaignState;
    private int _nextExpectedTick = 1;
    private long _nextClientSeq;
    private double _accumulator;
    private long _lastTickReceivedMs;
    private bool _hostPaused;

    public MultiplayerClientSession(
        DeviceIdentity identity,
        MatchLibrary library,
        MovementTable table,
        MovementSettings movementSettings,
        PeerAddressBook addressBook,
        IPeerTransport transport,
        RelayClient? relayClient = null,
        string displayName = "Player",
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
        _coopCatalog = coopCatalog;
        _coopProgress = coopProgress;
        _displayName = string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName.Trim();
    }

    public bool IsConnected => _connection is { IsConnected: true };

    public bool IsMatchRunning => _simulation is not null;

    public string HostDeviceId { get; private set; } = string.Empty;

    public string HostName { get; private set; } = string.Empty;

    public int LocalSlotIndex { get; private set; } = -1;

    public int LocalPlayerId { get; private set; } = -1;

    public RoomLobbyState? Lobby { get; private set; }

    public MatchSimulation? Simulation => _simulation;

    public ReplayRecorder? ReplayRecorder => _replayRecorder;

    /// <summary>The live co-op campaign mission state, when a chapter is running.</summary>
    public CampaignMissionState? CampaignState => _campaignState;

    /// <summary>The most recent co-op progress snapshot received from the host.</summary>
    public CoopProgressSyncMessage? LastCoopProgress { get; private set; }

    public bool IsWaitingForHost
    {
        get
        {
            if (_simulation is null || _hostPaused || _simulation.Outcome != MatchOutcome.Ongoing)
            {
                return false;
            }

            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - _lastTickReceivedMs > 1500;
        }
    }

    public int LastRttMs => _connection?.LastRttMs ?? 0;

    public async Task ConnectAsync(ParsedJoinTarget target, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var connection = await MultiPathDialer.DialAsync(
            _identity,
            _transport,
            _relayClient,
            target.ExpectedDeviceId,
            target.DirectEndpoints,
            ct).ConfigureAwait(false);

        _connection = connection;
        HostDeviceId = connection.RemoteDeviceId;
        _cts = new CancellationTokenSource();

        await connection.SendAsync(NetEnvelope.Create(NetMessageKinds.Hello, new HelloMessage(
            NetConstants.ProtocolVersion,
            "0.2.2",
            _displayName,
            target.RoomId ?? string.Empty,
            target.RoomSecret ?? string.Empty,
            PeerEndpoint.DeduplicateAndSort(_addressBook.GetAll().SelectMany(entry => entry.Endpoints)).ToArray())), ct)
            .ConfigureAwait(false);

        NetEnvelope ackEnvelope;
        while (true)
        {
            ackEnvelope = await connection.ReceiveAsync(ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Host closed the connection during handshake.");
            if (ackEnvelope.Kind == NetMessageKinds.Ping)
            {
                var ping = ackEnvelope.DeserializePayload<PingMessage>();
                await connection.SendAsync(
                    NetEnvelope.Create(NetMessageKinds.Pong, new PongMessage(ping.SentUnixMs)), ct).ConfigureAwait(false);
                continue;
            }

            break;
        }

        if (ackEnvelope.Kind != NetMessageKinds.HelloAck)
        {
            throw new InvalidOperationException($"Unexpected handshake response '{ackEnvelope.Kind}'.");
        }

        var ack = ackEnvelope.DeserializePayload<HelloAckMessage>();
        if (!ack.Accepted)
        {
            await connection.CloseAsync(ct).ConfigureAwait(false);
            throw new InvalidOperationException(ack.Error ?? "Join rejected.");
        }

        LocalSlotIndex = ack.AssignedSlotIndex;
        LocalPlayerId = ack.AssignedSlotIndex;
        HostName = ack.RoomName;
        Lobby = RoomLobbyState.FromSnapshot(ack.Lobby);
        _addressBook.UpsertPeer(connection.RemoteDeviceId, ack.RoomName, Array.Empty<PeerEndpoint>(), isTrusted: true);
        _addressBook.Save();

        _lastTickReceivedMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _receiveLoop = ReceiveLoopAsync(_cts.Token);
        _heartbeatLoop = HeartbeatLoopAsync(_cts.Token);
        _events.Enqueue(new LobbyUpdatedEvent(Lobby));
    }

    public void SetMyRace(string raceId)
    {
        SendLobbyUpdate(new LobbyUpdateRequestMessage("race", LocalSlotIndex, raceId, null, null));
    }

    public void SetMyTeam(int teamId)
    {
        SendLobbyUpdate(new LobbyUpdateRequestMessage("team", LocalSlotIndex, null, teamId, null));
    }

    public bool IsHostPaused => _hostPaused;

    public void SetReady(bool ready)
    {
        SendLobbyUpdate(new LobbyUpdateRequestMessage("ready", LocalSlotIndex, null, null, ready));
    }

    public void SendChat(string text, string scope = "lobby")
    {
        if (string.IsNullOrWhiteSpace(text) || _connection is null)
        {
            return;
        }

        var message = new ChatMessage(
            _identity.DeviceId,
            _displayName,
            LocalPlayerId,
            scope,
            text.Trim(),
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _ = SafeSendAsync(NetEnvelope.Create(NetMessageKinds.Chat, message));
    }

    public void SubmitLocalCommand(PlayerCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_connection is null || !IsMatchRunning)
        {
            return;
        }

        var dto = ReplayCommandCodec.Encode(command);
        var message = new ClientCommandMessage(Interlocked.Increment(ref _nextClientSeq), _simulation!.Tick + 1, dto);
        _ = SafeSendAsync(NetEnvelope.Create(NetMessageKinds.ClientCommand, message));
    }

    /// <summary>Sends a tactical ping to the host, which relays it to all peers.</summary>
    public void SendTacticalPing(float x, float y, string kind = "alert")
    {
        if (_connection is null)
        {
            return;
        }

        var ping = new TacticalPingMessage(LocalPlayerId, _displayName, x, y, kind);
        _events.Enqueue(new TacticalPingReceivedEvent(ping));
        _ = SafeSendAsync(NetEnvelope.Create(NetMessageKinds.TacticalPing, ping));
    }

    public Task RequestPauseToggleAsync(bool pause) =>
        SafeSendAsync(NetEnvelope.Create(NetMessageKinds.PauseToggle, new PauseToggleMessage(pause)));

    public Task ResignAsync() =>
        SafeSendAsync(NetEnvelope.Create(NetMessageKinds.Resign, new ResignMessage()));

    public int Pump(double deltaSeconds)
    {
        if (_simulation is null)
        {
            return 0;
        }

        var fixedDt = 1.0 / _library.Catalog.TickRate;
        _accumulator += deltaSeconds;
        var applied = 0;
        if (!_hostPaused)
        {
            applied = AdvanceAvailableTicks(NetConstants.MaxCatchupTicksPerFrame);
        }

        _accumulator = 0;
        _ = fixedDt;
        return applied;
    }

    /// <summary>Deterministically applies every buffered frame up to <paramref name="maxTicks"/>.</summary>
    public int AdvanceAvailableTicks(int maxTicks)
    {
        var sim = _simulation;
        if (sim is null)
        {
            return 0;
        }

        var applied = 0;
        while (applied < maxTicks)
        {
            TickFrameMessage frame;
            lock (_tickGate)
            {
                if (!_incomingTicks.TryGetValue(_nextExpectedTick, out frame!))
                {
                    break;
                }

                _incomingTicks.Remove(_nextExpectedTick);
            }

            foreach (var dto in frame.Commands ?? Array.Empty<ReplayCommandDto>())
            {
                PlayerCommand command;
                try
                {
                    command = ReplayCommandCodec.Decode(dto);
                }
                catch (FormatException)
                {
                    continue;
                }

                sim.Submit(command);
            }

            sim.Step();
            if (frame.StateHash is not null)
            {
                var localHash = sim.DeterminismHash();
                if (!string.Equals(localHash, frame.StateHash, StringComparison.OrdinalIgnoreCase))
                {
                    _events.Enqueue(new DesyncDetectedEvent(frame.Tick, localHash, frame.StateHash));
                    _ = SafeSendAsync(NetEnvelope.Create(NetMessageKinds.DesyncReport,
                        new DesyncReportMessage(frame.Tick, localHash, frame.StateHash)));
                }
            }

            _nextExpectedTick++;
            applied++;
        }

        return applied;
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

    public async Task DisconnectAsync()
    {
        _cts?.Cancel();
        if (_receiveLoop is not null)
        {
            try
            {
                await _receiveLoop.ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }
        }

        if (_heartbeatLoop is not null)
        {
            try
            {
                await _heartbeatLoop.ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync().ConfigureAwait(false);
        }

        _connection = null;
    }

    private void SendLobbyUpdate(LobbyUpdateRequestMessage update)
    {
        if (_connection is null)
        {
            return;
        }

        _ = SafeSendAsync(NetEnvelope.Create(NetMessageKinds.LobbyUpdate, update));
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        var connection = _connection;
        if (connection is null)
        {
            return;
        }

        while (!ct.IsCancellationRequested)
        {
            NetEnvelope? envelope;
            try
            {
                envelope = await connection.ReceiveAsync(ct).ConfigureAwait(false);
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
                _events.Enqueue(new ErrorEvent("Disconnected from host."));
                break;
            }

            await DispatchAsync(connection, envelope, ct).ConfigureAwait(false);
        }
    }

    private async Task DispatchAsync(IPeerConnection connection, NetEnvelope envelope, CancellationToken ct)
    {
        switch (envelope.Kind)
        {
            case NetMessageKinds.Ping:
                var ping = envelope.DeserializePayload<PingMessage>();
                await SafeSendAsync(NetEnvelope.Create(NetMessageKinds.Pong, new PongMessage(ping.SentUnixMs)), ct).ConfigureAwait(false);
                break;
            case NetMessageKinds.Pong:
                var pong = envelope.DeserializePayload<PongMessage>();
                connection.LastRttMs = (int)Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - pong.EchoUnixMs);
                break;
            case NetMessageKinds.LobbyState:
                var snapshot = envelope.DeserializePayload<LobbyStateMessage>().Lobby;
                Lobby = RoomLobbyState.FromSnapshot(snapshot);
                _events.Enqueue(new LobbyUpdatedEvent(Lobby));
                break;
            case NetMessageKinds.PeerDirectory:
                var directory = envelope.DeserializePayload<PeerDirectoryMessage>();
                var merged = _addressBook.MergeDirectory(directory.IntroducerDeviceId, directory.Peers, _identity.DeviceId);
                if (merged > 0)
                {
                    _addressBook.Save();
                }

                _events.Enqueue(new PeerDirectoryUpdatedEvent(directory.Peers.Length));
                break;
            case NetMessageKinds.Chat:
                _events.Enqueue(new ChatReceivedEvent(envelope.DeserializePayload<ChatMessage>()));
                break;
            case NetMessageKinds.Kick:
                _events.Enqueue(new KickedEvent(envelope.DeserializePayload<KickPeerMessage>().Reason));
                break;
            case NetMessageKinds.MatchStart:
                BuildLocalSimulation(envelope.DeserializePayload<MatchStartMessage>(), isReconnect: false);
                break;
            case NetMessageKinds.CatchUp:
                ApplyCatchUp(envelope.DeserializePayload<CatchUpSnapshotMessage>());
                break;
            case NetMessageKinds.TickFrame:
                HandleTickFrame(envelope.DeserializePayload<TickFrameMessage>());
                break;
            case NetMessageKinds.PeerStatus:
                _events.Enqueue(new PeerStatusEvent(envelope.DeserializePayload<PeerStatusMessage>()));
                break;
            case NetMessageKinds.CoopProgressSync:
                LastCoopProgress = envelope.DeserializePayload<CoopProgressSyncMessage>();
                ApplyCoopProgress(LastCoopProgress);
                _events.Enqueue(new CoopProgressSyncedEvent(LastCoopProgress));
                break;
            case NetMessageKinds.CoopMissionResult:
                _events.Enqueue(new CoopMissionCompletedEvent(envelope.DeserializePayload<CoopMissionResultMessage>()));
                break;
            case NetMessageKinds.TacticalPing:
                _events.Enqueue(new TacticalPingReceivedEvent(envelope.DeserializePayload<TacticalPingMessage>()));
                break;
        }
    }

    private void ApplyCoopProgress(CoopProgressSyncMessage progress)
    {
        if (_coopProgress is null)
        {
            return;
        }

        foreach (var missionId in progress.CompletedMissionIds)
        {
            _coopProgress.MarkCompleted(missionId);
        }

        foreach (var pair in progress.MissionOutcomes)
        {
            _coopProgress.RecordOutcome(pair.Key, pair.Value);
        }

        if (!string.IsNullOrWhiteSpace(progress.SelectedMissionId))
        {
            _coopProgress.LastSelectedMissionId = progress.SelectedMissionId;
        }
    }

    private void BuildLocalSimulation(MatchStartMessage message, bool isReconnect)
    {
        _matchStart = message;
        CampaignMissionDefinition? coopMission = null;
        MatchScenario scenario;
        if (message.CoopMissionId is not null && _coopCatalog is not null)
        {
            coopMission = _coopCatalog.Catalog.Missions.FirstOrDefault(mission => mission.Id == message.CoopMissionId);
            scenario = coopMission is not null
                ? _coopCatalog.GetScenario(coopMission.ScenarioId, _library)
                : _library.GetScenario(message.ScenarioId);
        }
        else
        {
            scenario = _library.GetScenario(message.ScenarioId);
        }

        var setups = message.Participants
            .OrderBy(p => p.PlayerId)
            .Select(p => new PlayerSetup(p.PlayerId, p.RaceId, p.StartSlot, p.TeamId, p.StartingUnits, p.StartingLoam, p.StartingLumen))
            .ToArray();
        _simulation = new MatchSimulation(_library.Catalog, scenario, setups, _table, _settings);
        _campaignState = coopMission is not null
            ? new CampaignMissionState(coopMission, _simulation, 0, new[] { 0, 1 })
            : null;
        var metadata = new ReplayMetadata
        {
            Title = $"{scenario.Name} (online)",
            Mode = "online",
            ScenarioId = scenario.Id,
            ScenarioName = scenario.Name
        };
        _replayRecorder = new ReplayRecorder(metadata, setups, new ReplayRecorderOptions(100, 20));
        _replayRecorder.AttachTo(_simulation);
        lock (_tickGate)
        {
            _nextExpectedTick = 1;
        }

        _lastTickReceivedMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _events.Enqueue(new MatchStartedEvent(message, LocalPlayerId, isReconnect));
    }

    private void ApplyCatchUp(CatchUpSnapshotMessage snapshot)
    {
        BuildLocalSimulation(snapshot.MatchStart, isReconnect: true);
        var sim = _simulation!;
        foreach (var sealedTick in snapshot.History.OrderBy(entry => entry.Tick))
        {
            foreach (var dto in sealedTick.Commands ?? Array.Empty<ReplayCommandDto>())
            {
                try
                {
                    sim.Submit(ReplayCommandCodec.Decode(dto));
                }
                catch (FormatException)
                {
                    // Ignore malformed historical commands.
                }
            }

            sim.Step();
        }

        if (snapshot.CurrentTick > 0)
        {
            var localHash = sim.DeterminismHash();
            if (sim.Tick != snapshot.CurrentTick ||
                !string.Equals(localHash, snapshot.CurrentHash, StringComparison.OrdinalIgnoreCase))
            {
                _events.Enqueue(new DesyncDetectedEvent(snapshot.CurrentTick, localHash, snapshot.CurrentHash));
            }
        }

        lock (_tickGate)
        {
            _nextExpectedTick = snapshot.CurrentTick + 1;
        }
    }

    private void HandleTickFrame(TickFrameMessage frame)
    {
        _hostPaused = frame.Paused;
        if (frame.Tick <= 0)
        {
            // State-only update (pause/unpause).
            return;
        }

        lock (_tickGate)
        {
            if (frame.Tick > _nextExpectedTick || _incomingTicks.ContainsKey(frame.Tick))
            {
                _incomingTicks[frame.Tick] = frame;
            }
            else if (frame.Tick == _nextExpectedTick)
            {
                _incomingTicks[frame.Tick] = frame;
            }
        }

        _lastTickReceivedMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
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

            if (_connection is null)
            {
                break;
            }

            await SafeSendAsync(NetEnvelope.Create(NetMessageKinds.Ping,
                new PingMessage(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())), ct).ConfigureAwait(false);
        }
    }

    private async Task SafeSendAsync(NetEnvelope envelope, CancellationToken ct = default)
    {
        var connection = _connection;
        if (connection is null)
        {
            return;
        }

        try
        {
            await connection.SendAsync(envelope, ct).ConfigureAwait(false);
        }
        catch
        {
            // Ignore transient send failures.
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
    }
}
