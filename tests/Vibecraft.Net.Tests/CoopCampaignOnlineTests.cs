using Vibecraft.Net.Session;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Net.Tests;

public class CoopCampaignOnlineTests
{
    private static async Task<List<SessionEvent>> CollectAsync(
        Func<List<SessionEvent>, bool> predicate,
        int timeoutMs,
        params Func<IReadOnlyList<SessionEvent>>[] sources)
    {
        var buffer = new List<SessionEvent>();
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            foreach (var source in sources)
            {
                buffer.AddRange(source());
            }

            if (predicate(buffer))
            {
                return buffer;
            }

            await Task.Delay(5);
        }

        throw new TimeoutException("Expected session events were not observed before the timeout.");
    }

    private static async Task<MultiplayerTestHarness> CreateCoopHarnessAsync(
        CampaignProgress? progress = null,
        int clientCount = 1,
        bool useTcp = false)
    {
        var harness = await MultiplayerTestHarness.CreateAsync(
            LobbyPresetKind.CoopCampaign,
            clientCount,
            useTcp: useTcp,
            coopCampaign: true,
            coopProgress: progress);
        return harness;
    }

    [Fact]
    public async Task CoopCampaign_SelectsChapterLocksSlotsAndRunsDeterministically()
    {
        await using var harness = await CreateCoopHarnessAsync(new CampaignProgress());
        Assert.True(harness.Host.SelectCoopMission("coop.01", out var error), error);

        Assert.Equal("earthans", harness.Host.Lobby.Slots[0].RaceId);
        Assert.Equal("choir", harness.Host.Lobby.Slots[1].RaceId);
        Assert.Equal("rorgh", harness.Host.Lobby.Slots[2].RaceId);
        Assert.Equal("rorgh", harness.Host.Lobby.Slots[3].RaceId);
        Assert.Equal(0, harness.Host.Lobby.Slots[0].TeamId);
        Assert.Equal(0, harness.Host.Lobby.Slots[1].TeamId);
        Assert.Equal(1, harness.Host.Lobby.Slots[2].TeamId);
        Assert.Equal(1, harness.Host.Lobby.Slots[3].TeamId);

        await harness.StartMatchAsync();
        var hostSim = harness.Host.Simulation!;
        Assert.Equal(4, hostSim.Players.Count);
        Assert.NotNull(harness.Host.CampaignState);

        await harness.RunTicksAsync(140);

        var client = harness.Clients[0];
        Assert.NotNull(client.CampaignState);
        Assert.Equal(hostSim.Tick, client.Simulation!.Tick);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());
        Assert.Equal(
            harness.Host.CampaignState!.Objectives.Select(objective => objective.Status).ToArray(),
            client.CampaignState!.Objectives.Select(objective => objective.Status).ToArray());
        Assert.Equal(
            harness.Host.CampaignState.DialogueHistory.Select(line => line.Text).ToArray(),
            client.CampaignState.DialogueHistory.Select(line => line.Text).ToArray());
        Assert.NotEmpty(client.CampaignState.DialogueHistory);
    }

    [Fact]
    public async Task CoopCampaign_TacticalPingsReachBothCommanders()
    {
        await using var harness = await CreateCoopHarnessAsync(new CampaignProgress());
        Assert.True(harness.Host.SelectCoopMission("coop.01", out _));
        await harness.StartMatchAsync();
        var client = harness.Clients[0];

        harness.Host.SendTacticalPing(4.5f, 6.5f, "attack");
        await CollectAsync(
            events => events.OfType<TacticalPingReceivedEvent>().Any(ping => ping.Ping.SenderPlayerId == 0),
            4000,
            client.PollEvents);

        client.SendTacticalPing(9.5f, 3.5f, "defend");
        var hostEvents = await CollectAsync(
            events => events.OfType<TacticalPingReceivedEvent>().Any(ping => ping.Ping.SenderPlayerId == 1),
            4000,
            harness.Host.PollEvents);
        var received = hostEvents.OfType<TacticalPingReceivedEvent>()
            .First(ping => ping.Ping.SenderPlayerId == 1).Ping;
        Assert.Equal("defend", received.Kind);
        Assert.Equal(9.5f, received.X);
    }

    [Fact]
    public async Task CoopCampaign_ReconnectCatchUpReproducesCampaignState()
    {
        await using var harness = await CreateCoopHarnessAsync(new CampaignProgress());
        Assert.True(harness.Host.SelectCoopMission("coop.01", out _));
        await harness.StartMatchAsync();
        await harness.RunTicksAsync(40);

        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];
        await client.DisconnectAsync();
        await NetTestData.WaitUntilAsync(() => harness.Host.ConnectedPeerCount == 0);

        for (var tick = 0; tick < 80; tick++)
        {
            harness.Host.StepAuthoritativeTick();
        }

        var reconnected = await harness.ReconnectClientAsync(0);
        await NetTestData.WaitUntilAsync(() =>
        {
            reconnected.AdvanceAvailableTicks(256);
            return reconnected.CampaignState is not null && reconnected.Simulation!.Tick >= hostSim.Tick;
        });

        Assert.Equal(hostSim.DeterminismHash(), reconnected.Simulation!.DeterminismHash());
        Assert.Equal(
            harness.Host.CampaignState!.DialogueHistory.Select(line => line.Text).ToArray(),
            reconnected.CampaignState!.DialogueHistory.Select(line => line.Text).ToArray());
        Assert.Equal(
            harness.Host.CampaignState.Objectives.Select(objective => objective.Status).ToArray(),
            reconnected.CampaignState.Objectives.Select(objective => objective.Status).ToArray());
    }

    [Fact]
    public async Task CoopCampaign_ProgressSyncAndBranchUnlocksPropagate()
    {
        var progress = new CampaignProgress();
        await using var harness = await CreateCoopHarnessAsync(progress);
        var client = harness.Clients[0];

        Assert.False(harness.Host.SelectCoopMission("coop.03", out var lockedError));
        Assert.Contains("locked", lockedError);

        progress.MarkCompleted("coop.01");
        progress.MarkCompleted("coop.02");
        Assert.True(harness.Host.SelectCoopMission("coop.03", out var error), error);

        await CollectAsync(
            events => events.OfType<CoopProgressSyncedEvent>()
                .Any(sync => sync.Progress.CompletedMissionIds.Contains("coop.02")),
            4000,
            client.PollEvents);
        Assert.Equal("coop.03", client.LastCoopProgress!.SelectedMissionId);
        Assert.Contains("coop.01", client.LastCoopProgress.CompletedMissionIds);

        // Completing coop.03 with the Accord outcome unlocks the 04a branch and syncs it.
        progress.MarkCompleted("coop.03");
        progress.RecordOutcome("coop.03", "accord_salt_soil");
        Assert.True(harness.Host.SelectCoopMission("coop.04a", out var branchError), branchError);
        await CollectAsync(
            events => events.OfType<CoopProgressSyncedEvent>()
                .Any(sync => sync.Progress.SelectedMissionId == "coop.04a"),
            4000,
            client.PollEvents);
    }

    [Fact]
    public async Task CoopCampaign_AiPartnerRunsTheChapterWithoutAPeer()
    {
        await using var harness = await CreateCoopHarnessAsync(new CampaignProgress(), clientCount: 0);
        harness.Host.SetCoopOptions(allowAiPartner: true, difficultyOverride: null);
        Assert.True(harness.Host.SelectCoopMission("coop.01", out var error), error);
        Assert.Equal(LobbySlotKind.Ai, harness.Host.Lobby.Slots[1].Kind);

        await harness.StartMatchAsync();
        Assert.Equal(4, harness.Host.Simulation!.Players.Count);
        await harness.RunTicksAsync(60);
        Assert.NotNull(harness.Host.CampaignState);
    }

    [Fact]
    public async Task CoopCampaign_ReturnToLobbyKeepsPeersAndSelectsNextChapter()
    {
        var progress = new CampaignProgress();
        await using var harness = await CreateCoopHarnessAsync(progress);
        Assert.True(harness.Host.SelectCoopMission("coop.01", out _));
        await harness.StartMatchAsync();
        await harness.RunTicksAsync(20);

        progress.MarkCompleted("coop.01");
        progress.RecordOutcome("coop.01", null);
        Assert.True(harness.Host.ReturnToLobbyForNextMission("coop.02"));
        Assert.False(harness.Host.IsMatchRunning);
        Assert.Equal("coop.02", harness.Host.Lobby.Settings.CoopMissionId);
        Assert.Equal(1, harness.Host.ConnectedPeerCount);

        await harness.StartMatchAsync();
        Assert.NotNull(harness.Host.CampaignState);
        Assert.Equal("coop.02", harness.Host.CampaignState!.Mission.Id);
    }

    [Fact]
    public async Task CoopCampaign_FinaleAllowsRaceChoiceAndRequiresBothCommanders()
    {
        var progress = new CampaignProgress();
        foreach (var id in new[] { "coop.01", "coop.02", "coop.03" })
        {
            progress.MarkCompleted(id);
        }

        progress.RecordOutcome("coop.03", "accord_salt_soil");
        progress.MarkCompleted("coop.04a");
        progress.RecordOutcome("coop.04a", "questioning_root_held");
        progress.MarkCompleted("coop.05");
        progress.MarkCompleted("coop.06");
        progress.RecordOutcome("coop.06", "both_anchors");
        progress.MarkCompleted("coop.07a");
        progress.RecordOutcome("coop.07a", "names_carried");

        await using var harness = await CreateCoopHarnessAsync(progress);
        Assert.True(harness.Host.SelectCoopMission("coop.08", out var error), error);

        harness.Host.SetSlotRace(0, "choir");
        harness.Host.SetSlotRace(1, "rorgh");
        await harness.StartMatchAsync();

        var hostSim = harness.Host.Simulation!;
        Assert.Equal("choir", hostSim.Players.Single(player => player.Id == 0).RaceId);
        Assert.Equal("rorgh", hostSim.Players.Single(player => player.Id == 1).RaceId);

        var spire = harness.Host.CampaignState!.Objectives
            .Single(objective => objective.Definition.Id == "fifth_register_spire");
        Assert.True(spire.Definition.RequireBothPlayers);
        Assert.Contains("Need both commanders", spire.Status);

        await harness.RunTicksAsync(40);
        var client = harness.Clients[0];
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation!.DeterminismHash());
    }

    [Fact]
    public async Task CoopCampaign_StoryChoiceAndSkipSyncAcrossOnlinePeers()
    {
        await using var harness = await CreateCoopHarnessAsync(new CampaignProgress());
        Assert.True(harness.Host.SelectCoopMission("coop.01", out var error), error);
        await harness.StartMatchAsync();
        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];

        for (var i = 0; i < 120 && hostSim.StoryDirector.ActiveChoice is null; i++)
        {
            await harness.RunTicksAsync(1);
        }

        Assert.NotNull(hostSim.StoryDirector.ActiveChoice);
        await harness.RunTicksAsync(2);
        Assert.NotNull(client.Simulation!.StoryDirector.ActiveChoice);
        Assert.Equal(
            hostSim.StoryDirector.DialogueHistory.Select(line => line.Text).ToArray(),
            client.Simulation.StoryDirector.DialogueHistory.Select(line => line.Text).ToArray());

        harness.Host.SubmitLocalCommand(new ChooseStoryOptionCommand(0, "hold_circle"));
        await harness.RunTicksAsync(4);
        Assert.Null(hostSim.StoryDirector.ActiveChoice);
        Assert.Null(client.Simulation!.StoryDirector.ActiveChoice);
        Assert.Equal(1, hostSim.StoryDirector.GetVariable("coop01_stance"));
        Assert.Equal(1, client.Simulation.StoryDirector.GetVariable("coop01_stance"));
        Assert.Equal("hold_circle", hostSim.StoryDirector.LastSelectedOptionId);
        Assert.Equal("hold_circle", client.Simulation.StoryDirector.LastSelectedOptionId);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());

        for (var i = 0; i < 120 && !hostSim.StoryDirector.ActiveSequenceIds.Contains("escalation"); i++)
        {
            await harness.RunTicksAsync(1);
        }

        Assert.Contains("escalation", hostSim.StoryDirector.ActiveSequenceIds);
        await harness.RunTicksAsync(2);
        Assert.Contains("escalation", client.Simulation!.StoryDirector.ActiveSequenceIds);

        client.SubmitLocalCommand(new SkipStorySequenceCommand(1, "escalation"));
        await harness.RunTicksAsync(6);
        Assert.DoesNotContain("escalation", hostSim.StoryDirector.ActiveSequenceIds);
        Assert.DoesNotContain("escalation", client.Simulation!.StoryDirector.ActiveSequenceIds);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());
        Assert.Equal(
            hostSim.StoryDirector.DialogueHistory.Select(line => line.Text).ToArray(),
            client.Simulation.StoryDirector.DialogueHistory.Select(line => line.Text).ToArray());
        Assert.Equal(
            harness.Host.CampaignState!.Objectives.Select(objective => objective.Status).ToArray(),
            client.CampaignState!.Objectives.Select(objective => objective.Status).ToArray());
    }

    [Fact]
    public async Task CoopCampaign_RealTcpMutualTlsStaysInSync()
    {
        await using var harness = await CreateCoopHarnessAsync(new CampaignProgress(), useTcp: true);
        Assert.True(harness.Host.SelectCoopMission("coop.01", out _));
        await harness.StartMatchAsync();
        await harness.RunTicksAsync(60);

        var hostSim = harness.Host.Simulation!;
        var client = harness.Clients[0];
        Assert.Equal(hostSim.Tick, client.Simulation!.Tick);
        Assert.Equal(hostSim.DeterminismHash(), client.Simulation.DeterminismHash());
        Assert.NotNull(client.CampaignState);
    }
}
