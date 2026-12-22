using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Saves;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Saves;

public class SaveGameTests
{
    private sealed record SaveEnvironment(
        MatchLibrary Library,
        MovementTable Table,
        MovementSettings Settings);

    private static SaveEnvironment LoadEnvironment() => new(
        MatchLibrary.LoadFromDataRoot(TestData.DataRoot),
        TestData.LoadMovementTable(),
        TestData.LoadMovementSettings());

    [Fact]
    public void SaveGame_RoundTripsMidMatchAndContinuesDeterministically()
    {
        var environment = LoadEnvironment();
        var scenario = environment.Library.GetScenario("hearthline_crossing");
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(2).ToArray();
        var setups = new[]
        {
            new PlayerSetup(0, "earthans", starts[0].Slot, 0),
            new PlayerSetup(1, "choir", starts[1].Slot, 1)
        };
        var match = new MatchSimulation(
            environment.Library.Catalog,
            scenario,
            setups,
            environment.Table,
            environment.Settings);
        var recorder = new ReplayRecorder(
            new ReplayMetadata
            {
                Title = "Save round-trip test",
                Mode = "1v1",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name,
                Difficulty = "normal"
            },
            setups,
            new ReplayRecorderOptions(CheckpointIntervalTicks: 50, ObservationIntervalTicks: 20));
        recorder.AttachTo(match);
        var participants = new[]
        {
            new SaveParticipant(0, "earthans", starts[0].Slot, 0, IsHuman: true, Difficulty: "normal"),
            new SaveParticipant(1, "choir", starts[1].Slot, 1, IsHuman: false, Difficulty: "normal")
        };

        var worker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var node = match.Nodes
            .Where(candidate => candidate.Kind == ResourceKind.Loam && candidate.Remaining > 0)
            .OrderBy(candidate => Vec2.DistanceSquared(candidate.Position, worker.Body.Position))
            .ThenBy(candidate => candidate.Id)
            .First();
        match.Submit(new GatherCommand(0, new[] { worker.Id }, node.Id));

        while (match.Tick < 120 && match.Outcome == MatchOutcome.Ongoing)
        {
            if (match.Tick == 40)
            {
                var hq = match.Buildings.Single(building =>
                    building.OwnerId == 0 && building.Definition.Role == BuildingRole.Headquarters);
                match.Submit(new TrainUnitCommand(0, hq.Id, hq.Definition.Trains[0]));
            }

            match.Step();
        }

        Assert.Equal(120, match.Tick);
        // Queue a command at the save tick without stepping so the restore path
        // has to requeue the already-recorded pending command exactly once.
        var pendingWorker = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var pendingNode = match.Nodes
            .Where(candidate => candidate.Kind == ResourceKind.Loam && candidate.Remaining > 0)
            .OrderBy(candidate => candidate.Id)
            .First();
        match.Submit(new GatherCommand(0, new[] { pendingWorker.Id }, pendingNode.Id));
        var document = SaveGameService.Capture(
            recorder,
            match,
            participants,
            humanPlayerId: 0,
            savedAtUtc: "2026-12-18T00:00:00.0000000Z");
        Assert.Equal(120, document.Metadata.Tick);
        Assert.Equal(0, document.Metadata.HumanPlayerId);
        Assert.Equal("1v1", document.Metadata.Mode);
        Assert.Equal("hearthline_crossing", document.Metadata.ScenarioId);
        Assert.Contains(document.Replay.Commands, entry => entry.Tick == 120);
        Assert.Contains(document.Replay.Checkpoints, checkpoint => checkpoint.Tick == 120);
        Assert.Contains(document.Replay.Observations, observation => observation.Tick == 120);

        var json = SaveGameFile.Serialize(document);
        Assert.Contains("\"format\": \"vibecraft-save\"", json);
        var path = Path.Combine(
            Path.GetTempPath(),
            $"vibecraft_save_{Guid.NewGuid():N}{SaveFormat.FileExtension}");
        try
        {
            SaveGameFile.Save(path, document);
            var loaded = SaveGameFile.Load(path);
            Assert.Equal(document.Metadata.DeterminismHash, loaded.Metadata.DeterminismHash);
            Assert.Equal(document.Replay.Commands.Length, loaded.Replay.Commands.Length);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        var restored = SaveGameService.Restore(
            SaveGameFile.Deserialize(json),
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.Equal(match.Tick, restored.Simulation.Tick);
        Assert.Equal(match.DeterminismHash(), restored.Simulation.DeterminismHash());
        Assert.Equal(document.Replay.Commands.Length, restored.Recorder.CommandCount);
        Assert.Null(restored.CampaignState);

        for (var step = 0; step < 80 && match.Outcome == MatchOutcome.Ongoing; step++)
        {
            match.Step();
            restored.Simulation.Step();
            Assert.Equal(match.Tick, restored.Simulation.Tick);
            Assert.Equal(match.DeterminismHash(), restored.Simulation.DeterminismHash());
        }

        var originalReplay = recorder.Finish(match);
        var resumedReplay = restored.Recorder.Finish(restored.Simulation);
        Assert.Equal(originalReplay.Metadata.FinalTick, resumedReplay.Metadata.FinalTick);
        Assert.Equal(originalReplay.Metadata.FinalHash, resumedReplay.Metadata.FinalHash);
        Assert.Equal(originalReplay.Commands.Length, resumedReplay.Commands.Length);
        Assert.Equal(
            originalReplay.Commands.Select(entry => entry.Command.Kind),
            resumedReplay.Commands.Select(entry => entry.Command.Kind));
        var verification = ReplayVerifier.Verify(
            resumedReplay,
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.True(verification.Ok, verification.Message);
        Assert.Equal(0, verification.CheckpointMismatches);
        Assert.Equal(0, verification.ObservationMismatches);
    }

    [Fact]
    public void SaveGame_RestoresCampaignMissionStateAndTriggers()
    {
        var environment = LoadEnvironment();
        var campaign = CampaignCatalog.LoadFromDataRoot(
            TestData.DataRoot,
            environment.Library.Catalog,
            environment.Library);
        var mission = campaign.GetMission("earthans.01");
        var scenario = environment.Library.GetScenario(mission.ScenarioId);
        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(
            environment.Library.Catalog,
            scenario,
            setups,
            environment.Table,
            environment.Settings);
        var liveState = new CampaignMissionState(mission, match);
        var recorder = new ReplayRecorder(
            new ReplayMetadata
            {
                Title = mission.Name,
                Mode = "campaign",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name,
                Difficulty = mission.AiDifficulty,
                CampaignMissionId = mission.Id
            },
            setups,
            new ReplayRecorderOptions(CheckpointIntervalTicks: 50, ObservationIntervalTicks: 20));
        recorder.AttachTo(match);
        var participants = setups
            .Select(setup => SaveParticipant.FromPlayerSetup(
                setup,
                isHuman: setup.PlayerId == 0,
                difficulty: setup.PlayerId == 0 ? null : mission.AiDifficulty))
            .ToArray();
        while (match.Tick < 700 && match.Outcome == MatchOutcome.Ongoing && !liveState.IsDecided)
        {
            match.Step();
        }

        var savedTick = match.Tick;
        var document = SaveGameService.Capture(recorder, match, participants, humanPlayerId: 0);
        Assert.Equal(mission.Id, document.Metadata.CampaignMissionId);
        var restored = SaveGameService.Restore(
            SaveGameFile.Deserialize(SaveGameFile.Serialize(document)),
            environment.Library,
            environment.Table,
            environment.Settings,
            campaign);
        Assert.NotNull(restored.CampaignState);
        Assert.Equal(savedTick, restored.Simulation.Tick);
        Assert.Equal(match.DeterminismHash(), restored.Simulation.DeterminismHash());
        Assert.Equal(
            liveState.ProcessedTriggerIds.OrderBy(id => id, StringComparer.Ordinal),
            restored.CampaignState!.ProcessedTriggerIds.OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(
            liveState.Objectives.Select(objective => (objective.Completed, objective.Progress, objective.Status)),
            restored.CampaignState.Objectives.Select(objective => (objective.Completed, objective.Progress, objective.Status)));

        while (match.Tick < 1210 && match.Outcome == MatchOutcome.Ongoing && !liveState.IsDecided)
        {
            match.Step();
            restored.Simulation.Step();
            Assert.Equal(match.DeterminismHash(), restored.Simulation.DeterminismHash());
        }

        Assert.Equal(match.Tick, restored.Simulation.Tick);
        Assert.Equal(
            liveState.ProcessedTriggerIds.OrderBy(id => id, StringComparer.Ordinal),
            restored.CampaignState.ProcessedTriggerIds.OrderBy(id => id, StringComparer.Ordinal));
        Assert.Contains(restored.Simulation.TriggerRuntime!.ExecutionLog, record => record.TriggerId == "story_intro");
        Assert.Contains(restored.Simulation.TriggerRuntime.ExecutionLog, record => record.TriggerId == "story_escalation");
        Assert.NotEmpty(restored.Simulation.StoryDirector.DialogueHistory);
        Assert.NotNull(restored.Recorder);
        var resumedReplay = restored.Recorder.Finish(restored.Simulation);
        var verification = ReplayVerifier.Verify(
            resumedReplay,
            environment.Library,
            environment.Table,
            environment.Settings,
            campaign);
        Assert.True(verification.Ok, verification.Message);
    }

    [Fact]
    public void SaveGame_RestoresCoopCampaignWithBothAlliedCommanders()
    {
        var environment = LoadEnvironment();
        var coopCatalog = CoopCampaignCatalog.LoadFromDataRoot(
            TestData.DataRoot,
            environment.Library.Catalog,
            environment.Library);
        var library = environment.Library.WithAdditionalScenarios(coopCatalog.Scenarios.Values);
        var mission = coopCatalog.Catalog.GetMission("coop.08");
        var scenario = coopCatalog.GetScenario(mission.ScenarioId, environment.Library);
        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(
            environment.Library.Catalog,
            scenario,
            setups,
            environment.Table,
            environment.Settings);
        var liveState = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });
        var recorder = new ReplayRecorder(
            new ReplayMetadata
            {
                Title = mission.Name,
                Mode = "coop",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name,
                Difficulty = mission.AiDifficulty,
                CampaignMissionId = mission.Id
            },
            setups,
            new ReplayRecorderOptions(CheckpointIntervalTicks: 10, ObservationIntervalTicks: 5));
        recorder.AttachTo(match);
        while (match.Tick < 12 && match.Outcome == MatchOutcome.Ongoing && !liveState.IsDecided)
        {
            match.Step();
        }

        var participants = setups
            .Select(setup => SaveParticipant.FromPlayerSetup(
                setup,
                isHuman: setup.PlayerId < 2,
                difficulty: setup.PlayerId < 2 ? null : mission.AiDifficulty))
            .ToArray();
        var document = SaveGameService.Capture(recorder, match, participants, humanPlayerId: 0);
        var restored = SaveGameService.Restore(
            SaveGameFile.Deserialize(SaveGameFile.Serialize(document)),
            library,
            environment.Table,
            environment.Settings,
            coopCatalog.Catalog);
        Assert.NotNull(restored.CampaignState);
        Assert.Equal(new[] { 0, 1 }, restored.CampaignState!.AlliedPlayerIds.ToArray());
        Assert.Equal(match.Tick, restored.Simulation.Tick);
        var resumedReplay = restored.Recorder.Finish(restored.Simulation);
        var verification = ReplayVerifier.Verify(
            resumedReplay,
            library,
            environment.Table,
            environment.Settings,
            coopCatalog.Catalog);
        Assert.True(verification.Ok, verification.Message);

        Assert.NotNull(match.SpawnScriptedUnitWithTag(0, "earthans.banner_guard", new Vec2(24f, 16f), "probe"));
        Assert.NotNull(restored.Simulation.SpawnScriptedUnitWithTag(0, "earthans.banner_guard", new Vec2(24f, 16f), "probe"));
        for (var i = 0; i < 3; i++)
        {
            match.Step();
            restored.Simulation.Step();
        }

        var liveObjective = liveState.Objectives.Single(objective => objective.Definition.Id == "fifth_register_spire");
        var restoredObjective = restored.CampaignState.Objectives.Single(objective => objective.Definition.Id == "fifth_register_spire");
        Assert.Equal(liveObjective.Progress, restoredObjective.Progress);
        Assert.Equal(liveObjective.Status, restoredObjective.Status);
        Assert.Contains("Need both commanders", restoredObjective.Status);
    }

    [Fact]
    public void SaveGame_RejectsMalformedAndTamperedDocuments()
    {
        var environment = LoadEnvironment();
        var scenario = environment.Library.GetScenario("hearthline_crossing");
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(2).ToArray();
        var setups = new[]
        {
            new PlayerSetup(0, "earthans", starts[0].Slot, 0),
            new PlayerSetup(1, "choir", starts[1].Slot, 1)
        };
        var match = new MatchSimulation(
            environment.Library.Catalog,
            scenario,
            setups,
            environment.Table,
            environment.Settings);
        var recorder = new ReplayRecorder(
            new ReplayMetadata
            {
                Title = "Save tamper test",
                Mode = "1v1",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name,
                Difficulty = "normal"
            },
            setups);
        recorder.AttachTo(match);
        while (match.Tick < 25)
        {
            match.Step();
        }

        var document = SaveGameService.Capture(
            recorder,
            match,
            new[]
            {
                SaveParticipant.FromPlayerSetup(setups[0], isHuman: true, difficulty: "normal"),
                SaveParticipant.FromPlayerSetup(setups[1], isHuman: false, difficulty: "normal")
            },
            humanPlayerId: 0);
        var json = SaveGameFile.Serialize(document);

        Assert.Throws<FormatException>(() => SaveGameFile.Deserialize("{ not json"));
        Assert.Throws<FormatException>(() => SaveGameFile.Deserialize("{}"));
        Assert.Throws<FormatException>(() => SaveGameFile.Deserialize(
            json.Replace("\"formatVersion\": 1", "\"formatVersion\": 99")));
        Assert.Throws<FormatException>(() => SaveGameFile.Deserialize(
            json.Replace("\"format\": \"vibecraft-save\"", "\"format\": \"other\"")));
        Assert.Throws<FormatException>(() => SaveGameFile.Deserialize(
            json.Replace("\"tick\": 25,", "\"tick\": 26,")));

        var badHash = new SaveGameDocument
        {
            Metadata = document.Metadata with { DeterminismHash = "0000000000000000" },
            Participants = document.Participants,
            Replay = document.Replay
        };
        Assert.Throws<FormatException>(() => badHash.Validate());
        Assert.Throws<FormatException>(() => SaveGameService.Restore(
            badHash,
            environment.Library,
            environment.Table,
            environment.Settings));

        var badReplay = new SaveGameDocument
        {
            Metadata = document.Metadata,
            Participants = document.Participants,
            Replay = document.Replay with
            {
                Metadata = document.Replay.Metadata with { FinalHash = "0000000000000000" }
            }
        };
        Assert.Throws<FormatException>(() => badReplay.Validate());

        var badPlayer = new SaveGameDocument
        {
            Metadata = document.Metadata,
            Participants = document.Participants
                .Select((participant, index) => index == 0 ? participant with { RaceId = "rorgh" } : participant)
                .ToArray(),
            Replay = document.Replay
        };
        Assert.Throws<FormatException>(() => badPlayer.Validate());

        var badHuman = new SaveGameDocument
        {
            Metadata = document.Metadata with { HumanPlayerId = 9 },
            Participants = document.Participants,
            Replay = document.Replay
        };
        Assert.Throws<FormatException>(() => badHuman.Validate());
    }
}
