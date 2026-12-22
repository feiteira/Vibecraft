using System.Reflection;
using System.Text.Json;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Replay;

public class ReplayTests
{
    private sealed record ReplayEnvironment(
        MatchLibrary Library,
        MovementTable Table,
        MovementSettings Settings);

    private static ReplayEnvironment LoadEnvironment() => new(
        MatchLibrary.LoadFromDataRoot(TestData.DataRoot),
        TestData.LoadMovementTable(),
        TestData.LoadMovementSettings());

    private static List<PlayerCommand> BuildEveryCommandSample()
    {
        var target = new Vec2(4.5f, 6.25f);
        return new List<PlayerCommand>
        {
            new AdvanceCommand(0, 11),
            new AdvanceStoryCommand(0),
            new AttackCommand(0, new[] { 1, 2 }, 42),
            new AttackMoveCommand(0, new[] { 3, 4 }, target),
            new BuildAddonCommand(0, 5, "earthans.conscription_post"),
            new BuildCommand(0, new[] { 6 }, "earthans.supply_depot", target),
            new CallBannersCommand(0),
            new CancelBuildCommand(0, 15),
            new CancelResearchCommand(0, 7),
            new CancelTrainingCommand(0, 8),
            new CastAbilityCommand(0, 9, "earthans.rallying_cry", 13),
            new CensusCommand(0),
            new ChooseStoryOptionCommand(0, "option_a"),
            new ConsolidateEchoCommand(0, 10),
            new DecampBuildingCommand(0, 12, target),
            new EncampBuildingCommand(0, 14),
            new GatherCommand(0, new[] { 15, 16 }, 21),
            new HatchBroodCommand(0, "choir.wolfpack"),
            new HoldUnitsCommand(0, new[] { 17, 18 }),
            new IntegrateUnitCommand(0, 19, 43),
            new LoadTransportCommand(0, 20, new[] { 22, 23 }),
            new MorphUnitCommand(0, 24, "rorgh.sanctum"),
            new MoveUnitsCommand(0, new[] { 25 }, target),
            new PatrolUnitsCommand(0, new[] { 26 }, target),
            new PlantStandardCommand(0, 27),
            new RallyPointCommand(0, 28, target),
            new ResearchUpgradeCommand(0, 29, "earthans.banner_doctrine"),
            new ResumeBuildCommand(0, new[] { 36 }, 37),
            new RevisionCommand(0, 34),
            new SandboxGrantCommand(0, 1000, 500),
            new SetEdictCommand(0, "hearth"),
            new SetSuccessionCommand(0, "bloom"),
            new SkipStorySequenceCommand(0, "seq_intro"),
            new StopUnitsCommand(0, new[] { 30 }),
            new SurveyCommand(0, target),
            new SwapReadingCommand(0, 35),
            new TrainUnitCommand(0, 31, "earthans.banner_guard"),
            new TransposeEchoCommand(0, 32),
            new UnloadTransportCommand(0, 33),
            new WarpInCommand(0, "rorgh.willbearer", target)
        };
    }

    [Fact]
    public void ReplayCommandCodec_RoundTripsEveryPlayerCommandType()
    {
        var samples = BuildEveryCommandSample();
        var commandTypes = typeof(PlayerCommand).Assembly
            .GetTypes()
            .Where(type => typeof(PlayerCommand).IsAssignableFrom(type) && !type.IsAbstract)
            .OrderBy(type => type.Name)
            .ToArray();
        Assert.Equal(
            commandTypes,
            samples.Select(sample => sample.GetType()).Distinct().OrderBy(type => type.Name).ToArray());

        foreach (var command in samples)
        {
            var dto = ReplayCommandCodec.Encode(command);
            var json = JsonSerializer.Serialize(dto, ReplayFile.JsonOptions);
            var decodedDto = JsonSerializer.Deserialize<ReplayCommandDto>(json, ReplayFile.JsonOptions);
            Assert.NotNull(decodedDto);
            var decoded = ReplayCommandCodec.Decode(decodedDto!);
            Assert.Equal(command.GetType(), decoded.GetType());
            Assert.Equal(command.PlayerId, decoded.PlayerId);
            var reencoded = ReplayCommandCodec.Encode(decoded);
            Assert.Equal(json, JsonSerializer.Serialize(reencoded, ReplayFile.JsonOptions));
        }
    }

    [Fact]
    public void ReplayCommandCodec_RejectsUnknownAndMalformedCommands()
    {
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "teleport",
            PlayerId = 0
        }));
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "build",
            PlayerId = 0,
            UnitIds = new[] { 1 },
            BuildingTypeId = "earthans.supply_depot"
        }));
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "attack",
            PlayerId = -1,
            UnitIds = new[] { 1 },
            TargetId = 2
        }));
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "move_units",
            PlayerId = 0,
            UnitIds = new[] { 1 },
            X = float.NaN,
            Y = 1f
        }));
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "resume_build",
            PlayerId = 0,
            UnitIds = new[] { 1 }
        }));
        Assert.Throws<FormatException>(() => ReplayCommandCodec.Decode(new ReplayCommandDto
        {
            Kind = "resume_build",
            PlayerId = 0,
            BuildingId = 2
        }));
    }

    [Fact]
    public void ReplayRecorder_SaveLoadAndVerify_RoundTripsScriptedMatch()
    {
        var environment = LoadEnvironment();
        var document = RecordScriptedMatch(environment, ticks: 400);
        Assert.True(document.Commands.Length > 0);
        Assert.True(document.Observations.Length >= 2 * 10);
        Assert.True(document.Checkpoints.Length >= 5);
        Assert.Contains(document.Checkpoints, checkpoint => checkpoint.Tick == 0);
        Assert.Contains(document.Checkpoints, checkpoint => checkpoint.Tick == document.Metadata.FinalTick);
        Assert.Equal(400, document.Metadata.FinalTick);
        Assert.True(document.Metadata.AcceptedCommands > 0);
        Assert.False(string.IsNullOrWhiteSpace(document.Metadata.FinalHash));
        Assert.Equal("timeout", document.Metadata.Outcome);

        var json = ReplayFile.Serialize(document);
        Assert.Contains("\"format\": \"vibecraft-replay\"", json);
        var roundTripped = ReplayFile.Deserialize(json);
        Assert.Equal(document.Metadata.FinalHash, roundTripped.Metadata.FinalHash);
        Assert.Equal(document.Commands.Length, roundTripped.Commands.Length);
        Assert.Equal(document.Observations.Length, roundTripped.Observations.Length);

        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_replay_{Guid.NewGuid():N}{ReplayFormat.FileExtension}");
        try
        {
            ReplayFile.Save(path, roundTripped);
            var loaded = ReplayFile.Load(path);
            var verification = ReplayVerifier.Verify(
                loaded,
                environment.Library,
                environment.Table,
                environment.Settings);
            Assert.True(verification.Ok, verification.Message);
            Assert.Equal(loaded.Metadata.FinalHash, verification.ActualHash);
            Assert.Equal(loaded.Metadata.FinalTick, verification.ExpectedTicks);
            Assert.Equal(loaded.Metadata.FinalTick, verification.Ticks);
            Assert.Equal(0, verification.CheckpointMismatches);
            Assert.Equal(0, verification.ObservationMismatches);
            Assert.Equal(loaded.Checkpoints.Length, verification.CheckpointsChecked);
            Assert.Equal(loaded.Observations.Length, verification.ObservationSamplesChecked);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void ReplayPlayer_SeekBackwardForwardAndSequentialPlaybackMatch()
    {
        var environment = LoadEnvironment();
        var document = RecordScriptedMatch(environment, ticks: 400);
        var player = new ReplayPlayer(
            document,
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.Equal(0, player.CurrentTick);
        Assert.Equal(0, player.CheckpointMismatches);

        player.Seek(100);
        Assert.Equal(100, player.CurrentTick);
        var hash100 = player.Simulation.DeterminismHash();
        Assert.Equal(0, player.CheckpointMismatches);

        player.Seek(350);
        Assert.Equal(350, player.CurrentTick);
        Assert.Equal(0, player.CheckpointMismatches);
        Assert.Equal(0, player.ObservationMismatches);

        player.Seek(50);
        Assert.Equal(50, player.CurrentTick);
        Assert.Equal(0, player.CheckpointMismatches);
        Assert.Equal(0, player.ObservationMismatches);

        var independent = new ReplayPlayer(
            document,
            environment.Library,
            environment.Table,
            environment.Settings);
        independent.Seek(100);
        Assert.Equal(hash100, independent.Simulation.DeterminismHash());

        player.Seek(document.Metadata.FinalTick);
        Assert.Equal(document.Metadata.FinalHash, player.Simulation.DeterminismHash());
        Assert.Equal(0, player.CheckpointMismatches);

        var sequential = new ReplayPlayer(
            document,
            environment.Library,
            environment.Table,
            environment.Settings);
        var steps = 0;
        while (sequential.AdvanceOneTick() && steps < 1000)
        {
            steps++;
        }

        Assert.Equal(document.Metadata.FinalTick, sequential.CurrentTick);
        Assert.Equal(document.Metadata.FinalHash, sequential.Simulation.DeterminismHash());
        Assert.False(sequential.AdvanceOneTick());
        Assert.Equal(0, sequential.CheckpointMismatches);
        Assert.Equal(0, sequential.ObservationMismatches);
    }

    [Fact]
    public void ReplayVerifier_DetectsTamperedHashCommandAndObservationLog()
    {
        var environment = LoadEnvironment();
        var document = RecordScriptedMatch(environment, ticks: 220);

        var badHash = document with
        {
            Metadata = document.Metadata with { FinalHash = "0000000000000000" }
        };
        var hashResult = ReplayVerifier.Verify(
            badHash,
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.False(hashResult.Ok);
        Assert.Contains("final hash", hashResult.Message, StringComparison.OrdinalIgnoreCase);

        var clone = ReplayFile.Deserialize(ReplayFile.Serialize(document));
        var gatherIndex = Array.FindIndex(clone.Commands, entry => entry.Command.Kind == "gather");
        Assert.True(gatherIndex >= 0);
        var gatherCommand = clone.Commands[gatherIndex];
        gatherCommand.Command.NodeId = 999_999;
        var badCommand = clone;
        var commandResult = ReplayVerifier.Verify(
            badCommand,
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.False(commandResult.Ok);
        Assert.True(commandResult.CheckpointMismatches > 0 || commandResult.ObservationMismatches > 0);

        var badObservation = document with
        {
            Observations = document.Observations
                .Select((observation, index) => index == 0
                    ? observation with { Loam = observation.Loam + 7 }
                    : observation)
                .ToArray()
        };
        var observationResult = ReplayVerifier.Verify(
            badObservation,
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.False(observationResult.Ok);
        Assert.True(observationResult.ObservationMismatches > 0);
    }

    [Fact]
    public void ReplayFile_RejectsMalformedAndIncompatibleDocuments()
    {
        var environment = LoadEnvironment();
        var document = RecordScriptedMatch(environment, ticks: 60);
        var json = ReplayFile.Serialize(document);

        Assert.Throws<FormatException>(() => ReplayFile.Deserialize("{ not json"));
        Assert.Throws<FormatException>(() => ReplayFile.Deserialize("{}"));
        Assert.Throws<FormatException>(() =>
            ReplayFile.Deserialize(json.Replace("\"formatVersion\": 1", "\"formatVersion\": 99")));
        Assert.Throws<FormatException>(() =>
            ReplayFile.Deserialize(json.Replace("\"kind\": \"gather\"", "\"kind\": \"teleport\"")));
        Assert.Throws<FormatException>(() =>
            ReplayFile.Deserialize(json.Replace("\"scenarioId\": \"hearthline_crossing\"", "\"scenarioId\": \"\"")));
        Assert.Throws<FormatException>(() =>
            ReplayFile.Deserialize(json.Replace("\"format\": \"vibecraft-replay\"", "\"format\": \"other\"")));

        var missingScenario = document with
        {
            Metadata = document.Metadata with { ScenarioId = "no_such_map" }
        };
        var result = ReplayVerifier.Verify(
            missingScenario,
            environment.Library,
            environment.Table,
            environment.Settings);
        Assert.False(result.Ok);
        Assert.Contains("unknown scenario", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ReplayRecorder_CapturesCampaignTriggersAndReplaysThem()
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
        while (match.Tick < 1210 && match.Outcome == MatchOutcome.Ongoing)
        {
            match.Step();
        }

        var enemyCount = match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1);
        var document = recorder.Finish(match);
        Assert.Contains(match.TriggerRuntime!.ExecutionLog, record => record.TriggerId == "story_intro");
        Assert.Equal(1210, document.Metadata.FinalTick);
        Assert.NotNull(document.Metadata.CampaignMissionId);

        var loaded = ReplayFile.Deserialize(ReplayFile.Serialize(document));
        var verification = ReplayVerifier.Verify(
            loaded,
            environment.Library,
            environment.Table,
            environment.Settings,
            campaign);
        Assert.True(verification.Ok, verification.Message);

        var player = new ReplayPlayer(
            loaded,
            environment.Library,
            environment.Table,
            environment.Settings,
            campaign);
        player.Seek(1210);
        Assert.NotNull(player.CampaignState);
        Assert.NotNull(player.Simulation.TriggerRuntime);
        Assert.Contains(player.Simulation.TriggerRuntime!.ExecutionLog, record => record.TriggerId == "story_intro");
        Assert.NotEmpty(player.Simulation.StoryDirector.DialogueHistory);
        Assert.Equal(enemyCount, player.Simulation.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1));
    }

    [Fact]
    public void ReplayAnalyzer_BuildsTimelineEventsForScriptedMatch()
    {
        var environment = LoadEnvironment();
        var document = RecordScriptedMatch(environment, ticks: 150);
        var events = ReplayAnalyzer.BuildEvents(document, environment.Library);
        Assert.Equal("match_start", events[0].Kind);
        Assert.Equal(0, events[0].Tick);
        Assert.Equal("match_end", events[^1].Kind);
        Assert.Equal(document.Metadata.FinalTick, events[^1].Tick);
        Assert.Contains("Earthans vs Choir", events[0].Message);

        var synthetic = document with
        {
            Observations = new[]
            {
                new ReplayObservationSnapshot(0, 0, 200, 0, 6, 10, 6, 1, 0, 0, 0, 0, 0, 0, 0, 0),
                new ReplayObservationSnapshot(20, 0, 180, 0, 4, 10, 3, 1, 0, 0, 0, 0, 0, 0, 0, 0),
                new ReplayObservationSnapshot(40, 0, 150, 0, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
            },
            Metadata = document.Metadata with
            {
                Outcome = "winner",
                WinnerPlayerId = 1,
                WinnerTeamId = 1
            }
        };
        var syntheticEvents = ReplayAnalyzer.BuildEvents(synthetic, environment.Library);
        Assert.Contains(syntheticEvents, item => item.Kind == "building_lost" && item.Tick == 40);
        Assert.Contains(syntheticEvents, item => item.Kind == "player_eliminated" && item.Tick == 40);
    }

    [Fact]
    public void ReplayAnalyzer_IncludesAbilityResearchAndSpecialCommandEvents()
    {
        var environment = LoadEnvironment();
        var document = RecordScriptedMatch(environment, ticks: 150);
        var extraCommands = document.Commands
            .Concat(new[]
            {
                new ReplayCommandEntry(5, 10_001, ReplayCommandCodec.Encode(new CastAbilityCommand(0, 1, "earthans.rallying_cry"))),
                new ReplayCommandEntry(6, 10_002, ReplayCommandCodec.Encode(new ResearchUpgradeCommand(0, 1, "earthans.attack_1"))),
                new ReplayCommandEntry(7, 10_003, ReplayCommandCodec.Encode(new WarpInCommand(0, "rorgh.willbearer", new Vec2(2f, 2f)))),
                new ReplayCommandEntry(8, 10_004, ReplayCommandCodec.Encode(new RevisionCommand(0, 1))),
                new ReplayCommandEntry(9, 10_005, ReplayCommandCodec.Encode(new SwapReadingCommand(0, 1))),
                new ReplayCommandEntry(10, 10_006, ReplayCommandCodec.Encode(new MorphUnitCommand(0, 1, "choir.wolfpack_to_scythe_mantis"))),
                new ReplayCommandEntry(11, 10_007, ReplayCommandCodec.Encode(new SetSuccessionCommand(0, "bloom"))),
                new ReplayCommandEntry(12, 10_008, ReplayCommandCodec.Encode(new PlantStandardCommand(0, 1))),
                new ReplayCommandEntry(13, 10_009, ReplayCommandCodec.Encode(new RallyPointCommand(0, 1, new Vec2(3f, 3f))))
            })
            .OrderBy(entry => entry.Tick)
            .ThenBy(entry => entry.Sequence)
            .Select((entry, index) => entry with { Sequence = index })
            .ToArray();
        var enriched = document with { Commands = extraCommands };
        var events = ReplayAnalyzer.BuildEvents(enriched, environment.Library);
        Assert.Contains(events, item => item.Kind == "ability_cast" && item.Detail == "earthans.rallying_cry" && item.Tick == 5);
        Assert.Contains(events, item => item.Kind == "research_started" && item.Detail == "earthans.attack_1");
        Assert.Contains(events, item => item.Kind == "warp_in" && item.Detail == "rorgh.willbearer");
        Assert.Contains(events, item => item.Kind == "revision" && item.Tick == 8);
        Assert.Contains(events, item => item.Kind == "reading_swap");
        Assert.Contains(events, item => item.Kind == "morph_started" && item.Detail == "choir.wolfpack_to_scythe_mantis");
        Assert.Contains(events, item => item.Kind == "succession_changed" && item.Detail == "bloom");
        Assert.Contains(events, item => item.Kind == "standard_planted");
        Assert.Contains(events, item => item.Kind == "edict_changed" && item.Detail == "hearth");
        Assert.Contains(events, item => item.Kind == "rally_point" && item.Tick == 13);
        Assert.True(events.Zip(events.Skip(1), (left, right) => left.Tick <= right.Tick).All(ordered => ordered));
    }

    [Fact]
    public void ObserveSpectator_ReportsEveryAliveUnitAndBuilding()
    {
        var environment = LoadEnvironment();
        var content = MatchContent.LoadFromDataRoot(TestData.DataRoot);
        var starts = content.Scenario.Starts.OrderBy(start => start.Slot).Take(2).ToArray();
        var setups = new[]
        {
            new PlayerSetup(0, "earthans", starts[0].Slot, 0),
            new PlayerSetup(1, "choir", starts[1].Slot, 1)
        };
        var match = new MatchSimulation(
            environment.Library.Catalog,
            content.Scenario,
            setups,
            environment.Table,
            environment.Settings);
        var spectator = match.ObserveSpectator();
        Assert.Equal(-1, spectator.PlayerId);
        Assert.Equal(match.Tick, spectator.Tick);
        Assert.Equal(match.Units.Count(unit => unit.IsAlive), spectator.VisibleEnemies.Count(entity => !entity.IsBuilding));
        Assert.Equal(match.Buildings.Count(building => building.IsAlive), spectator.VisibleEnemies.Count(entity => entity.IsBuilding));
        Assert.Equal(match.Units.Count(unit => unit.IsAlive) + match.Buildings.Count(building => building.IsAlive), spectator.VisibleEnemies.Count);
    }

    private static ReplayDocument RecordScriptedMatch(ReplayEnvironment environment, int ticks)
    {
        var content = MatchContent.LoadFromDataRoot(TestData.DataRoot);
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
                Title = "Scripted replay test",
                Mode = "ai",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name,
                Difficulty = "normal"
            },
            setups,
            new ReplayRecorderOptions(CheckpointIntervalTicks: 50, ObservationIntervalTicks: 25));
        recorder.AttachTo(match);
        var catalog = environment.Library.Catalog;
        var workerByPlayer = setups.ToDictionary(
            setup => setup.PlayerId,
            setup => catalog.GetRace(setup.RaceId).WorkerUnitId);
        var loamNodes = match.Nodes
            .Where(node => node.Kind == ResourceKind.Loam && node.Remaining > 0)
            .OrderBy(node => node.Id)
            .ToArray();
        var firstWorkerOrders = new Dictionary<int, int>();
        var recalledWorkerId = -1;

        while (match.Tick < ticks && match.Outcome == MatchOutcome.Ongoing)
        {
            var tick = match.Tick;
            if (tick == 0)
            {
                foreach (var player in match.Players)
                {
                    var hq = match.Buildings.Single(building =>
                        building.OwnerId == player.Id && building.Definition.Role == BuildingRole.Headquarters);
                    var workers = match.Units
                        .Where(unit => unit.OwnerId == player.Id && unit.TypeId == workerByPlayer[player.Id])
                        .OrderBy(unit => unit.Id)
                        .ToArray();
                    foreach (var worker in workers)
                    {
                        var node = loamNodes
                            .OrderBy(candidate => Vec2.DistanceSquared(candidate.Position, worker.Body.Position))
                            .ThenBy(candidate => candidate.Id)
                            .First();
                        match.Submit(new GatherCommand(player.Id, new[] { worker.Id }, node.Id));
                        firstWorkerOrders[worker.Id] = node.Id;
                        recalledWorkerId = worker.Id;
                    }

                    if (hq.Definition.Trains.Count > 0)
                    {
                        match.Submit(new TrainUnitCommand(player.Id, hq.Id, hq.Definition.Trains[0]));
                    }
                }

                match.Submit(new SetEdictCommand(0, "hearth"));
                match.Submit(new SurveyCommand(0, starts[1].Center));
                match.Submit(new CensusCommand(0));
            }
            else if (tick == 40 && recalledWorkerId >= 0)
            {
                match.Submit(new StopUnitsCommand(0, new[] { recalledWorkerId }));
                match.Submit(new HoldUnitsCommand(0, new[] { recalledWorkerId }));
            }
            else if (tick == 42 && recalledWorkerId >= 0 &&
                     match.Units.Any(unit => unit.Id == recalledWorkerId && unit.IsAlive))
            {
                match.Submit(new GatherCommand(0, new[] { recalledWorkerId }, firstWorkerOrders[recalledWorkerId]));
            }
            else if (tick == 120)
            {
                foreach (var player in match.Players)
                {
                    var army = match.Units
                        .Where(unit => unit.IsAlive &&
                                       unit.OwnerId == player.Id &&
                                       unit.TypeId != workerByPlayer[player.Id])
                        .OrderBy(unit => unit.Id)
                        .Select(unit => unit.Id)
                        .ToArray();
                    if (army.Length > 0)
                    {
                        var enemyStart = starts[1 - player.Id].Center;
                        match.Submit(new AttackMoveCommand(player.Id, army, enemyStart));
                    }
                }
            }

            match.Step();
        }

        return recorder.Finish(match);
    }
}
