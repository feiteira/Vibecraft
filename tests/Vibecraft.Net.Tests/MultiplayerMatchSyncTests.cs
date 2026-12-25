using System.Collections.Concurrent;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Session;
using Vibecraft.Net.Transport;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Net.Tests;

public class MultiplayerMatchSyncTests
{
    private static int[] WorkersOf(MatchSimulation sim, int playerId) =>
        sim.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == playerId && unit.Definition.IsWorker)
            .Select(unit => unit.Id)
            .ToArray();

    [Fact]
    public async Task TwoPlayerOnlinePvp_ConvergesAndRecordsVerifiableReplay()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpOneVsOne, clientCount: 1);
        await harness.StartMatchAsync();

        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];
        var hostWorkers = WorkersOf(hostSim, 0);
        var clientWorkers = WorkersOf(hostSim, 1);
        var node = hostSim.Nodes.First().Id;

        await harness.RunTicksAsync(100, tick =>
        {
            if (tick == 5 && hostWorkers.Length > 0)
            {
                harness.Host.SubmitLocalCommand(new MoveUnitsCommand(0, hostWorkers, new Vec2(4, 4)));
            }

            if (tick == 6 && clientWorkers.Length > 0)
            {
                client.SubmitLocalCommand(new GatherCommand(1, clientWorkers, node));
            }

            if (tick == 20 && clientWorkers.Length > 0)
            {
                client.SubmitLocalCommand(new MoveUnitsCommand(1, clientWorkers, new Vec2(6, 6)));
            }
        });

        Assert.Equal(100, hostSim.Tick);
        Assert.Equal(hostSim.Tick, client.Simulation!.Tick);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());

        var document = harness.Host.BuildReplayDocument();
        Assert.NotNull(document);
        var verification = ReplayVerifier.Verify(document!, harness.Library, harness.Table, harness.Settings);
        Assert.True(verification.Ok, verification.Message);
        Assert.True(document!.Commands.Length > 0);
    }

    [Fact]
    public async Task FourPlayerPveCoop_ConvergesWithSharedAlliedVision()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PveCoop, clientCount: 1);
        await harness.StartMatchAsync();

        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];
        await harness.RunTicksAsync(120);

        Assert.Equal(2, hostSim.Players.Count(player => player.TeamId == 0));
        Assert.Equal(2, hostSim.Players.Count(player => player.TeamId == 1));
        Assert.False(hostSim.ArePlayersHostile(0, 1));

        // A teammate's units are always visible to the allied local player.
        var ally = hostSim.Units.FirstOrDefault(unit => unit.OwnerId == 1);
        Assert.NotNull(ally);
        Assert.True(hostSim.IsUnitVisibleTo(0, ally!));

        Assert.Equal(hostSim.Tick, client.Simulation!.Tick);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());
    }

    [Fact]
    public async Task EightPlayerFfa_AllPeersConverge()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpFfa, clientCount: 7);
        await harness.StartMatchAsync();

        var hostSim = harness.Host.Simulation!;
        Assert.Equal(8, hostSim.Players.Count);
        Assert.Equal(8, hostSim.Players.Select(player => player.TeamId).Distinct().Count());

        var workers = Enumerable.Range(0, 8).ToDictionary(playerId => playerId, playerId => WorkersOf(hostSim, playerId));

        await harness.RunTicksAsync(60, tick =>
        {
            for (var playerId = 0; playerId < 8; playerId++)
            {
                if (workers[playerId].Length == 0 || tick % 15 != playerId % 15)
                {
                    continue;
                }

                var command = new MoveUnitsCommand(playerId, workers[playerId], new Vec2(2 + playerId, 2));
                if (playerId == 0)
                {
                    harness.Host.SubmitLocalCommand(command);
                }
                else
                {
                    harness.Clients[playerId - 1].SubmitLocalCommand(command);
                }
            }
        });

        var hostHash = hostSim.DeterminismHash();
        foreach (var client in harness.Clients)
        {
            Assert.Equal(hostSim.Tick, client.Simulation!.Tick);
            Assert.Equal(hostHash, client.Simulation.DeterminismHash());
        }
    }

    [Fact]
    public async Task RealTcpMutualTls_PlayersConverge()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(
            LobbyPresetKind.PveCoop,
            clientCount: 1,
            useTcp: true);
        await harness.StartMatchAsync();

        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];
        await harness.RunTicksAsync(60);

        Assert.Equal(hostSim.Tick, client.Simulation!.Tick);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());
    }

    [Fact]
    public async Task AntiSpoof_RejectsForeignAndSandboxCommands()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpOneVsOne, clientCount: 1);
        await harness.StartMatchAsync();

        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];
        var hostWorkers = WorkersOf(hostSim, 0);
        var acceptedBefore = hostSim.AcceptedCommands;

        // The client (slot 1) tries to command player 0's units and to grant sandbox resources.
        client.SubmitLocalCommand(new MoveUnitsCommand(0, hostWorkers, new Vec2(1, 1)));
        client.SubmitLocalCommand(new SandboxGrantCommand(1, 1000, 1000));

        await harness.RunTicksAsync(5);

        Assert.Equal(acceptedBefore, harness.Host.Simulation!.AcceptedCommands);
        Assert.Equal(0, harness.Host.Simulation!.RejectedCommands);
    }

    [Fact]
    public async Task DisconnectAndReconnect_ReplaysCatchUpInSync()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpOneVsOne, clientCount: 1);
        await harness.StartMatchAsync();
        await harness.RunTicksAsync(30);

        var client = harness.Clients[0];
        await client.DisconnectAsync();
        await NetTestData.WaitUntilAsync(() => harness.Host.ConnectedPeerCount == 0);

        // The trusted slot is reserved and the match keeps running.
        for (var tick = 0; tick < 50; tick++)
        {
            harness.Host.StepAuthoritativeTick();
        }

        var hostSim = harness.Host.Simulation!;
        var reconnected = await harness.ReconnectClientAsync(0);
        await NetTestData.WaitUntilAsync(() => reconnected.IsMatchRunning);
        await NetTestData.WaitUntilAsync(() =>
        {
            reconnected.AdvanceAvailableTicks(128);
            return reconnected.Simulation!.Tick >= hostSim.Tick;
        });

        Assert.Equal(hostSim.Tick, reconnected.Simulation!.Tick);
        Assert.Equal(hostSim.DeterminismHash(), reconnected.Simulation.DeterminismHash());
        Assert.True(reconnected.Simulation.Tick >= 80);

        // Continue streaming and confirm the reclaimed peer stays in sync.
        for (var tick = 0; tick < 20; tick++)
        {
            harness.Host.StepAuthoritativeTick();
            await Task.Delay(1);
        }

        await NetTestData.WaitUntilAsync(() =>
        {
            reconnected.AdvanceAvailableTicks(128);
            return reconnected.Simulation!.Tick >= hostSim.Tick;
        });
        Assert.Equal(hostSim.DeterminismHash(), reconnected.Simulation!.DeterminismHash());
    }

    [Fact]
    public async Task AiTakeover_ActivatesAfterDisconnectGrace()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpOneVsOne, clientCount: 1);
        await harness.StartMatchAsync();
        await harness.RunTicksAsync(10);

        var client = harness.Clients[0];
        await client.DisconnectAsync();
        await NetTestData.WaitUntilAsync(() => harness.Host.ConnectedPeerCount == 0);

        for (var tick = 0; tick < 320; tick++)
        {
            harness.Host.StepAuthoritativeTick();
        }

        Assert.Contains(
            harness.Host.PollEvents().OfType<PeerStatusEvent>(),
            status => status.Status.Status == "ai_takeover");
    }

    [Fact]
    public async Task ClientHandshake_AnswersPingBeforeHelloAck()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(
            LobbyPresetKind.PvpOneVsOne,
            clientCount: 0,
            startHosting: true);
        using var identity = DeviceIdentity.CreateEphemeral();
        var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vcnb-client-{Guid.NewGuid():N}.json"));
        const long pingSentUnixMs = 123456789L;
        var transport = new PingInjectingPeerTransport(new InMemoryPeerTransport(harness.Hub), pingSentUnixMs);
        await using var client = new MultiplayerClientSession(
            identity,
            harness.Library,
            harness.Table,
            harness.Settings,
            book,
            transport,
            relayClient: null,
            displayName: "Pinged Client");

        var target = new ParsedJoinTarget(
            harness.HostIdentity.DeviceId,
            harness.RoomSettings.RoomId,
            harness.RoomSettings.RoomSecret,
            new[] { new PeerEndpoint(PeerEndpointKind.Loopback, "mem", harness.Host.BoundPort) },
            false);
        await client.ConnectAsync(target);

        Assert.True(client.IsConnected);
        Assert.NotNull(client.Lobby);
        Assert.InRange(client.LocalSlotIndex, 0, client.Lobby.Slots.Count - 1);
        Assert.Contains(
            transport.SentEnvelopes,
            envelope => envelope.Kind == NetMessageKinds.Pong &&
                        envelope.DeserializePayload<PongMessage>().EchoUnixMs == pingSentUnixMs);
        await NetTestData.WaitUntilAsync(() => harness.Host.ConnectedPeerCount >= 1);
    }

    [Fact]
    public async Task HostHandshake_AnswersPingBeforeHello()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(
            LobbyPresetKind.PvpOneVsOne,
            clientCount: 0,
            startHosting: true);
        using var identity = DeviceIdentity.CreateEphemeral();
        var transport = new InMemoryPeerTransport(harness.Hub);
        await using var connection = await transport.ConnectAsync(
            identity,
            new PeerEndpoint(PeerEndpointKind.Loopback, "mem", harness.Host.BoundPort),
            harness.HostIdentity.DeviceId);

        const long pingSentUnixMs = 987654321L;
        await connection.SendAsync(NetEnvelope.Create(
            NetMessageKinds.Ping,
            new PingMessage(pingSentUnixMs)));

        var pongEnvelope = await connection.ReceiveAsync();
        Assert.NotNull(pongEnvelope);
        Assert.Equal(NetMessageKinds.Pong, pongEnvelope!.Kind);
        Assert.Equal(pingSentUnixMs, pongEnvelope.DeserializePayload<PongMessage>().EchoUnixMs);

        await connection.SendAsync(NetEnvelope.Create(
            NetMessageKinds.Hello,
            new HelloMessage(
                NetConstants.ProtocolVersion,
                "0.2.2",
                "Direct Client",
                harness.RoomSettings.RoomId,
                harness.RoomSettings.RoomSecret,
                Array.Empty<PeerEndpoint>())));

        var ackEnvelope = await connection.ReceiveAsync();
        Assert.NotNull(ackEnvelope);
        Assert.Equal(NetMessageKinds.HelloAck, ackEnvelope!.Kind);
        var ack = ackEnvelope.DeserializePayload<HelloAckMessage>();
        Assert.True(ack.Accepted, ack.Error);
        Assert.InRange(ack.AssignedSlotIndex, 0, ack.Lobby.Slots.Length - 1);
    }

    [Fact]
    public async Task DesyncDetection_FiresOnHashMismatch()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpOneVsOne, clientCount: 1);
        await harness.StartMatchAsync();
        await harness.RunTicksAsync(20);

        var client = harness.Clients[0];

        // Deliberately diverge the client's local simulation by one extra tick.
        client.Simulation!.Submit(new StopUnitsCommand(1, WorkersOf(client.Simulation, 1)));
        client.Simulation!.Step();

        await harness.RunTicksAsync(30);

        Assert.Contains(
            client.PollEvents().OfType<DesyncDetectedEvent>(),
            desync => desync.Tick > 0);
    }

    private sealed class PingInjectingPeerTransport : IPeerTransport
    {
        private readonly IPeerTransport _inner;
        private readonly long _pingSentUnixMs;

        public PingInjectingPeerTransport(IPeerTransport inner, long pingSentUnixMs)
        {
            _inner = inner;
            _pingSentUnixMs = pingSentUnixMs;
        }

        public ConcurrentQueue<NetEnvelope> SentEnvelopes { get; } = new();

        public Task<IPeerListener> ListenAsync(DeviceIdentity identity, int port, CancellationToken ct = default) =>
            _inner.ListenAsync(identity, port, ct);

        public async Task<IPeerConnection> ConnectAsync(
            DeviceIdentity identity,
            PeerEndpoint endpoint,
            string? expectedDeviceId,
            CancellationToken ct = default)
        {
            var connection = await _inner.ConnectAsync(identity, endpoint, expectedDeviceId, ct).ConfigureAwait(false);
            return new PingInjectingPeerConnection(connection, _pingSentUnixMs, SentEnvelopes);
        }
    }

    private sealed class PingInjectingPeerConnection : IPeerConnection
    {
        private readonly IPeerConnection _inner;
        private readonly long _pingSentUnixMs;
        private readonly ConcurrentQueue<NetEnvelope> _sentEnvelopes;
        private int _pingInjected;

        public PingInjectingPeerConnection(
            IPeerConnection inner,
            long pingSentUnixMs,
            ConcurrentQueue<NetEnvelope> sentEnvelopes)
        {
            _inner = inner;
            _pingSentUnixMs = pingSentUnixMs;
            _sentEnvelopes = sentEnvelopes;
        }

        public string RemoteDeviceId => _inner.RemoteDeviceId;

        public PeerEndpointKind TransportKind => _inner.TransportKind;

        public string RemoteEndpointDescription => _inner.RemoteEndpointDescription;

        public bool IsConnected => _inner.IsConnected;

        public int LastRttMs
        {
            get => _inner.LastRttMs;
            set => _inner.LastRttMs = value;
        }

        public Task SendAsync(NetEnvelope envelope, CancellationToken ct = default)
        {
            _sentEnvelopes.Enqueue(envelope);
            return _inner.SendAsync(envelope, ct);
        }

        public Task<NetEnvelope?> ReceiveAsync(CancellationToken ct = default)
        {
            if (Interlocked.Exchange(ref _pingInjected, 1) == 0)
            {
                return Task.FromResult<NetEnvelope?>(
                    NetEnvelope.Create(NetMessageKinds.Ping, new PingMessage(_pingSentUnixMs)));
            }

            return _inner.ReceiveAsync(ct);
        }

        public Task CloseAsync(CancellationToken ct = default) => _inner.CloseAsync(ct);

        public ValueTask DisposeAsync() => _inner.DisposeAsync();
    }
}
