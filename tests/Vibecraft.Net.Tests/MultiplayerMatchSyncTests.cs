using Vibecraft.Net.Identity;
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
}
