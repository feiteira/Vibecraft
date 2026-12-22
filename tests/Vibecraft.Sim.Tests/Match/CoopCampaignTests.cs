using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class CoopCampaignTests
{
    private static CoopCampaignCatalog LoadCatalog(out MatchLibrary library)
    {
        library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        return CoopCampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
    }

    [Fact]
    public void CoopCatalog_DefinesTenChaptersAcrossThreeActs()
    {
        var catalog = LoadCatalog(out var library);

        Assert.Equal(10, catalog.Missions.Count);
        Assert.Equal(10, catalog.Missions.Select(mission => mission.Id).Distinct().Count());
        Assert.Equal(10, catalog.Missions.Select(mission => mission.ScenarioId).Distinct().Count());
        Assert.Equal(new[] { "coop" }, catalog.Catalog.GroupIds.ToArray());
        Assert.Equal(
            new[] { "coop.01", "coop.02", "coop.03", "coop.04a", "coop.04b", "coop.05", "coop.06", "coop.07a", "coop.07b", "coop.08" },
            catalog.Missions.Select(mission => mission.Id).ToArray());

        Assert.All(catalog.Missions, mission => Assert.True(mission.IsCoop));
        Assert.All(catalog.Missions, mission => Assert.NotNull(mission.ActLabel));
        Assert.All(catalog.Missions, mission => Assert.False(string.IsNullOrWhiteSpace(mission.StoryRecap)));
        Assert.All(catalog.Missions, mission => Assert.False(string.IsNullOrWhiteSpace(mission.Commander1Role)));
        Assert.All(catalog.Missions, mission => Assert.False(string.IsNullOrWhiteSpace(mission.Commander2Role)));
        Assert.All(catalog.Missions, mission => Assert.InRange(mission.Dialogue.Count, 5, 12));
        Assert.All(catalog.Missions, mission => Assert.False(string.IsNullOrWhiteSpace(mission.LevelKind)));
        Assert.Equal(
            catalog.Missions.Count,
            catalog.Missions.Select(mission => mission.LevelKind).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(catalog.Missions, mission => mission.LevelKind == "Escort Convoy");
        Assert.Contains(catalog.Missions, mission => mission.LevelKind == "Fortress Defense");
        Assert.Contains(catalog.Missions, mission => mission.LevelKind == "Split Heist");
        Assert.Contains(catalog.Missions, mission => mission.LevelKind == "Boss Finale");
        Assert.All(catalog.Missions, mission => Assert.Contains(mission.Objectives, objective => objective.Primary));
        Assert.All(catalog.Missions, mission => Assert.Equal(2, mission.EnemyAiCount));
        Assert.All(catalog.Missions, mission => Assert.NotNull(mission.Triggers));
        Assert.All(catalog.Missions, mission => Assert.NotEmpty(mission.Triggers!));
        Assert.All(catalog.Missions, mission => Assert.Equal("coop", mission.EffectiveGroupId));

        // The partner race and enemy races must exist in the match catalog.
        foreach (var mission in catalog.Missions)
        {
            Assert.True(library.Catalog.Races.ContainsKey(mission.RaceId));
            Assert.True(library.Catalog.Races.ContainsKey(mission.AllyRaceId!));
            Assert.True(library.Catalog.Races.ContainsKey(mission.EnemyRace));
            Assert.True(library.Catalog.Races.ContainsKey(mission.EnemyRace2!));
        }

        // Only the finale allows free race choice.
        Assert.True(catalog.Missions.Single(mission => mission.Id == "coop.08").AllowRaceChoice);
        Assert.All(catalog.Missions.Where(mission => mission.Id != "coop.08"),
            mission => Assert.False(mission.AllowRaceChoice));
    }

    [Fact]
    public void CoopScenarios_AreValidBespokeBattlefields()
    {
        var catalog = LoadCatalog(out var library);
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();
        var matchCatalog = library.Catalog;

        var layouts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mission in catalog.Missions)
        {
            var scenario = catalog.GetScenario(mission.ScenarioId, library);
            Assert.Equal(3, scenario.FormatVersion);
            Assert.True(scenario.CameraShots.Count >= 2, $"{mission.Id} needs v3 camera shots");
            Assert.Contains(scenario.CameraShots, shot => shot.Mode is CameraShotMode.Spline or CameraShotMode.Establishing);
            Assert.Contains(scenario.CameraShots, shot =>
                shot.Mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder && shot.Target is not null);
            Assert.True(scenario.StorySequences.Count >= 2, $"{mission.Id} needs v3 story sequences");
            var steps = scenario.StorySequences.SelectMany(sequence => sequence.StepList).ToArray();
            Assert.Contains(steps, step => step.Kind == StorySequenceStepKind.CameraShot);
            Assert.Contains(steps, step => step.Kind == StorySequenceStepKind.UnitFace);
            Assert.Contains(steps, step => step.Kind == StorySequenceStepKind.UnitAnimate);
            Assert.Contains(steps, step => step.Kind == StorySequenceStepKind.Dialogue);
            Assert.True(scenario.StoryBarks.Count >= 2, $"{mission.Id} needs v3 flipbook barks");
            Assert.All(scenario.StoryBarks, bark => Assert.False(string.IsNullOrWhiteSpace(bark.PortraitOrFlipbookId)));
            Assert.NotEmpty(scenario.Props);
            Assert.NotEmpty(scenario.QuietZones);
            Assert.InRange(scenario.Grid.Width, 44, 48);
            Assert.InRange(scenario.Grid.Height, 28, 32);
            Assert.Equal(4, scenario.Starts.Count);
            Assert.True(scenario.Nodes.Count >= 12);
            Assert.NotEmpty(scenario.Triggers);
            Assert.NotEmpty(scenario.Areas);
            Assert.True(scenario.PreplacedUnits.Count + scenario.PreplacedBuildings.Count > 0);
            Assert.Equal(4, scenario.PlayerSlots.Count);
            Assert.True(scenario.Grid.HasElevation);
            Assert.Contains(
                Enumerable.Range(0, scenario.Grid.Height)
                    .SelectMany(y => Enumerable.Range(0, scenario.Grid.Width).Select(x => scenario.Grid.GetElevation(x, y))),
                level => level > 0);

            // Every start, node, watchtower and destructible sits on land.
            foreach (var start in scenario.Starts)
            {
                var cell = GridGeometry.CellOf(start.Center);
                Assert.Equal(TerrainKind.Land, scenario.Grid[cell]);
            }

            foreach (var node in scenario.Nodes)
            {
                var cell = GridGeometry.CellOf(node.Position);
                Assert.Equal(TerrainKind.Land, scenario.Grid[cell]);
            }

            foreach (var tower in scenario.Watchtowers)
            {
                Assert.Equal(TerrainKind.Land, scenario.Grid[GridGeometry.CellOf(tower.Position)]);
            }

            foreach (var destructible in scenario.Destructibles)
            {
                Assert.Equal(TerrainKind.Land, scenario.Grid[GridGeometry.CellOf(destructible.Position)]);
            }

            scenario.ValidateTerrestrialConnectivity(table);

            // A headquarters for every race can be placed on every start, and every
            // objective/trigger region lies on passable terrain.
            foreach (var race in matchCatalog.Races.Keys)
            {
                var setups = scenario.Starts
                    .Select(start => new PlayerSetup(start.Slot, race, start.Slot, start.Slot))
                    .ToArray();
                _ = new MatchSimulation(matchCatalog, scenario, setups, table, settings);
            }

            foreach (var objective in mission.Objectives.Where(objective => objective.HasRegion))
            {
                var center = objective.Region!.Center;
                Assert.True(scenario.Grid.InBounds(GridGeometry.CellOf(center)));
                Assert.True(scenario.Grid.IsPassable(GridGeometry.CellOf(center), MovementClass.Terrestrial, table));
            }

            foreach (var trigger in mission.Triggers!)
            {
                if (trigger.Region is not null)
                {
                    var center = trigger.Region.Center;
                    Assert.True(scenario.Grid.InBounds(GridGeometry.CellOf(center)));
                    Assert.True(scenario.Grid.IsPassable(GridGeometry.CellOf(center), MovementClass.Terrestrial, table));
                }
            }

            var builder = new System.Text.StringBuilder(scenario.Grid.Width * scenario.Grid.Height);
            for (var y = 0; y < scenario.Grid.Height; y++)
            {
                for (var x = 0; x < scenario.Grid.Width; x++)
                {
                    builder.Append((int)scenario.Grid[x, y]);
                }
            }

            Assert.True(layouts.Add(builder.ToString()), $"Duplicate co-op terrain layout for {mission.Id}.");
        }

        Assert.Equal(10, layouts.Count);
    }

    [Fact]
    public void CoopMission_CreatesFourPlayerSetupsWithTwinCommandersAndTwoEnemies()
    {
        var catalog = LoadCatalog(out var library);
        var mission = catalog.Catalog.GetMission("coop.01");
        var scenario = catalog.GetScenario(mission.ScenarioId, library);
        var setups = mission.CreatePlayerSetups(scenario);

        Assert.Equal(4, setups.Length);
        Assert.Equal(new[] { 0, 1, 2, 3 }, setups.Select(setup => setup.PlayerId).ToArray());
        Assert.Equal(mission.RaceId, setups[0].RaceId);
        Assert.Equal(mission.AllyRaceId, setups[1].RaceId);
        Assert.Equal(mission.EnemyRace, setups[2].RaceId);
        Assert.Equal(mission.EnemyRace2, setups[3].RaceId);
        Assert.Equal(0, setups[0].TeamId);
        Assert.Equal(0, setups[1].TeamId);
        Assert.Equal(1, setups[2].TeamId);
        Assert.Equal(1, setups[3].TeamId);

        // The escort unit is present in the primary commander's starting force.
        Assert.Contains("earthans.augur", setups[0].StartingUnits!);

        var match = new MatchSimulation(
            library.Catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        Assert.Equal(4, match.Players.Count);
        Assert.Equal(2, match.Players.Count(player => player.TeamId == 0));
        Assert.Equal(2, match.Players.Count(player => player.TeamId == 1));
        Assert.False(match.ArePlayersHostile(0, 1));
        Assert.True(match.ArePlayersHostile(0, 2));
        Assert.True(match.ArePlayersHostile(0, 3));

        var state = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });
        Assert.Equal(new[] { 0, 1 }, state.AlliedPlayerIds.ToArray());
        Assert.NotNull(state.CurrentDialogue);
        Assert.NotEmpty(state.DialogueHistory);
    }

    [Fact]
    public void CoopMissionState_RequiresBothCommandersToCaptureTogether()
    {
        var content = TestData.LoadMatchContent();
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();

        var grid = new TerrainGrid(
            20,
            12,
            Enumerable.Repeat(TerrainKind.Land, 20 * 12).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(3.5f, 3.5f)),
                new StartLocation(1, new Vec2(3.5f, 8.5f)),
                new StartLocation(2, new Vec2(16.5f, 3.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(18.5f, 10.5f), 1200)
            });

        var mission = new CampaignMissionDefinition(
            "coop.test.capture",
            "earthans",
            "Twin Capture Test",
            "custom",
            "choir",
            1,
            "normal",
            "Hold the shrine together.",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "hold",
                    "Hold the shrine together",
                    CampaignObjectiveKind.Capture,
                    20,
                    true,
                    RegionCenter: new Vec2(10f, 6f),
                    RegionRadius: 4f,
                    RequireBothPlayers: true)
            },
            Array.Empty<CampaignDialogueLine>(),
            AllyRaceId: "earthans");

        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(content.Catalog, scenario, setups, table, settings);
        var state = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });

        // Only the host is present: capture must not advance.
        match.SpawnScriptedUnits(0, "earthans.banner_guard", 2, new Vec2(10f, 6f));
        state.Update();
        Assert.Contains("Need both commanders", state.Objectives.Single().Status);
        Assert.Equal(0, state.Objectives.Single().Progress);

        // The partner joins: progress begins.
        match.SpawnScriptedUnits(1, "earthans.banner_guard", 2, new Vec2(10f, 6f));
        for (var i = 0; i < 5; i++)
        {
            match.Step();
            state.Update();
        }

        Assert.True(state.Objectives.Single().Progress > 0);
        Assert.Contains("Both commanders holding", state.Objectives.Single().Status);

        // A hostile unit contests the point and halts progress.
        match.SpawnScriptedUnits(2, "choir.wolfpack", 2, new Vec2(10f, 6f));
        var before = state.Objectives.Single().Progress;
        match.Step();
        state.Update();
        Assert.Contains("Contested", state.Objectives.Single().Status);
        Assert.True(state.Objectives.Single().Progress <= before);
    }

    [Fact]
    public void CoopMissionState_EscortAssignedSlotTracksPartnerUnit()
    {
        var content = TestData.LoadMatchContent();
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();

        var grid = new TerrainGrid(20, 12, Enumerable.Repeat(TerrainKind.Land, 20 * 12).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(3.5f, 3.5f)),
                new StartLocation(1, new Vec2(3.5f, 8.5f)),
                new StartLocation(2, new Vec2(16.5f, 3.5f))
            },
            new[] { new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900) });

        var mission = new CampaignMissionDefinition(
            "coop.test.escort",
            "earthans",
            "Slot Escort Test",
            "custom",
            "choir",
            1,
            "normal",
            "Escort the partner.",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "escort",
                    "Escort the partner surveyor",
                    CampaignObjectiveKind.Escort,
                    0,
                    true,
                    UnitTypeId: "earthans.augur",
                    RegionCenter: new Vec2(10f, 6f),
                    RegionRadius: 3f,
                    AssignedPlayerSlot: 1)
            },
            Array.Empty<CampaignDialogueLine>(),
            AllyRaceId: "earthans");

        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(content.Catalog, scenario, setups, table, settings);
        var state = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });

        match.SpawnScriptedUnits(0, "earthans.augur", 1, new Vec2(5f, 4f));
        match.SpawnScriptedUnits(1, "earthans.augur", 1, new Vec2(5f, 9f));
        state.Update();

        var assigned = state.GetEscortUnitIds("escort");
        Assert.Single(assigned);
        var tracked = match.Units.Single(unit => unit.Id == assigned.Single());
        Assert.Equal(1, tracked.OwnerId);
    }

    [Fact]
    public void CoopMissions_InstantiateActualSetupsAndPreplacedV2Content()
    {
        var catalog = LoadCatalog(out var library);
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();
        foreach (var mission in catalog.Missions)
        {
            var scenario = catalog.GetScenario(mission.ScenarioId, library);
            var match = new MatchSimulation(
                library.Catalog,
                scenario,
                mission.CreatePlayerSetups(scenario),
                table,
                settings);
            Assert.NotNull(match.TriggerRuntime);
            Assert.Equal(scenario.Triggers.Count, match.TriggerRuntime!.States.Count);
            foreach (var building in scenario.PreplacedBuildings)
            {
                Assert.Contains(
                    match.Buildings,
                    spawned => spawned.IsAlive &&
                               spawned.OwnerId == building.OwnerSlot &&
                               spawned.Tag == building.Tag &&
                               spawned.TypeId == building.BuildingTypeId);
            }

            foreach (var unit in scenario.PreplacedUnits)
            {
                Assert.Contains(
                    match.Units,
                    spawned => spawned.IsAlive &&
                               spawned.OwnerId == unit.OwnerSlot &&
                               spawned.Tag == unit.Tag &&
                               spawned.TypeId == unit.UnitTypeId);
            }

            var state = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });
            for (var tick = 0; tick < 5 && !state.IsDecided; tick++)
            {
                match.Step();
            }

            Assert.False(state.IsDefeat, $"{mission.Id} was defeated immediately: {state.Objectives.FirstOrDefault(o => o.Status?.Contains("lost", StringComparison.OrdinalIgnoreCase) == true)?.Status}");
            Assert.Equal(scenario.Triggers.Count, match.TriggerRuntime.States.Count);
        }
    }

    [Fact]
    public void CoopMissionData_UsesVariedLevelKindsAndTaggedObjectives()
    {
        var catalog = LoadCatalog(out var library);

        var allKinds = catalog.Missions
            .SelectMany(mission => mission.Objectives)
            .Select(objective => objective.Kind)
            .Distinct()
            .ToArray();
        Assert.Contains(CampaignObjectiveKind.DestroyTaggedBuildings, allKinds);
        Assert.Contains(CampaignObjectiveKind.DefendTaggedBuildings, allKinds);
        Assert.Contains(CampaignObjectiveKind.Escort, allKinds);
        Assert.Contains(CampaignObjectiveKind.Capture, allKinds);
        Assert.Contains(CampaignObjectiveKind.Boss, allKinds);
        Assert.Contains(CampaignObjectiveKind.SurviveTicks, allKinds);

        var defend = catalog.Catalog.GetMission("coop.04a");
        var defendObjective = defend.Objectives.Single(objective => objective.Kind == CampaignObjectiveKind.DefendTaggedBuildings);
        Assert.Equal("caldera_hearttree", defendObjective.TargetTag);
        Assert.True(defendObjective.FailOnLoss);
        var defendScenario = catalog.GetScenario(defend.ScenarioId, library);
        Assert.Equal(2, defendScenario.PreplacedBuildings.Count(building => building.Tag == defendObjective.TargetTag));

        var sabotage = catalog.Catalog.GetMission("coop.06");
        var sabotageObjective = sabotage.Objectives.Single(objective => objective.Kind == CampaignObjectiveKind.DestroyTaggedBuildings);
        Assert.Equal("archive_node", sabotageObjective.TargetTag);
        var sabotageScenario = catalog.GetScenario(sabotage.ScenarioId, library);
        Assert.Equal(2, sabotageScenario.PreplacedBuildings.Count(building => building.Tag == sabotageObjective.TargetTag));

        var finale = catalog.Catalog.GetMission("coop.08");
        Assert.Equal(2, finale.Objectives.Count(objective => objective.Primary));
        Assert.Contains(finale.Objectives, objective => objective.Kind == CampaignObjectiveKind.DestroyTaggedBuildings);
        Assert.Contains(finale.Objectives, objective => objective.Kind == CampaignObjectiveKind.Capture && objective.RequireBothPlayers);
    }

    [Fact]
    public void CoopMapTriggers_FireFromTheLatestV2TriggerEngine()
    {
        var catalog = LoadCatalog(out var library);
        var mission = catalog.Catalog.GetMission("coop.01");
        var scenario = catalog.GetScenario(mission.ScenarioId, library);
        var match = new MatchSimulation(
            library.Catalog,
            scenario,
            mission.CreatePlayerSetups(scenario),
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        Assert.NotNull(match.TriggerRuntime);

        var scout = match.SpawnScriptedUnitWithTag(0, "earthans.artisan", new Vec2(23.5f, 17.5f), "selftest_scout");
        Assert.NotNull(scout);
        match.Step();

        Assert.Contains(
            match.TriggerRuntime!.ExecutionLog,
            entry => entry.TriggerId == "ambush_on_crossing" &&
                     entry.TasksExecuted.Contains("OrderUnitsAttackMove"));
        var ambushUnits = match.Units
            .Where(unit => unit.OwnerId >= 2 && (unit.Tag == "ambush_north" || unit.Tag == "ambush_south"))
            .ToArray();
        Assert.NotEmpty(ambushUnits);
        Assert.Contains(ambushUnits, unit =>
            unit.Order == UnitOrderKind.AttackMove && unit.ScriptedOrderLockUntilTick > match.Tick);
    }

    [Fact]
    public void CoopMissionState_DestroyAndDefendTaggedBuildingObjectivesWork()
    {
        var content = TestData.LoadMatchContent();
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();
        const int width = 20;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(3.5f, 4.5f)),
                new StartLocation(1, new Vec2(3.5f, 10.5f)),
                new StartLocation(2, new Vec2(16.5f, 7.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(18.5f, 12.5f), 1200)
            },
            "tagged_objective_test",
            "Tagged Objective Test",
            formatVersion: 2,
            biome: "hearthline_meadow",
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("attacker", 0, "earthans.banner_guard", new Vec2(9.0f, 11.0f), "attacker", "idle")
            },
            preplacedBuildings: new[]
            {
                new PreplacedBuildingDefinition("target", 2, "earthans.supply_depot", new Vec2(11.0f, 11.0f), IsComplete: false, Tag: "archive_node")
            });
        var mission = new CampaignMissionDefinition(
            "coop.test.tagged",
            "earthans",
            "Tagged Objective Test",
            "tagged_objective_test",
            "earthans",
            1,
            "normal",
            "Destroy the tagged archive node.",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "destroy_node",
                    "Destroy the pre-placed Archive Node",
                    CampaignObjectiveKind.DestroyTaggedBuildings,
                    0,
                    true,
                    TargetCount: 1,
                    TargetTag: "archive_node")
            },
            Array.Empty<CampaignDialogueLine>(),
            AllyRaceId: "earthans");
        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(content.Catalog, scenario, setups, table, settings);
        var state = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });
        var objective = state.Objectives.Single();
        Assert.Equal(0, objective.Progress);
        Assert.False(objective.Completed);

        var target = match.Buildings.Single(building => building.Tag == "archive_node");
        var attacker = match.Units.Single(unit => unit.Tag == "attacker");
        match.Submit(new AttackCommand(0, new[] { attacker.Id }, target.Id));
        for (var i = 0; i < 600 && !state.IsVictory && !state.IsDefeat && match.Outcome == MatchOutcome.Ongoing; i++)
        {
            match.Step();
        }

        Assert.True(state.Objectives.Single().Completed,
            $"objective={state.Objectives.Single().Status} hp={target.Hp} alive={target.IsAlive} " +
            $"attacker={attacker.IsAlive} order={attacker.Order} outcome={match.Outcome} " +
            $"rejected={match.LastRejectedCommandDetail} tick={match.Tick}");
        Assert.True(state.IsVictory);

        // Now verify defend objective semantics on a tiny synthetic match.
        var defendScenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(3.5f, 7.5f)),
                new StartLocation(1, new Vec2(16.5f, 7.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(18.5f, 12.5f), 1200)
            },
            "defend_objective_test",
            "Defend Objective Test",
            formatVersion: 2,
            biome: "hearthline_meadow",
            preplacedBuildings: new[]
            {
                new PreplacedBuildingDefinition("relic", 0, "earthans.supply_depot", new Vec2(10.5f, 7.5f), IsComplete: true, Tag: "relic")
            });
        var defendMission = new CampaignMissionDefinition(
            "coop.test.defend",
            "earthans",
            "Defend Objective Test",
            "defend_objective_test",
            "earthans",
            1,
            "normal",
            "Keep the relic alive.",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "defend_relic",
                    "Defend the relic",
                    CampaignObjectiveKind.DefendTaggedBuildings,
                    5,
                    true,
                    TargetCount: 1,
                    FailOnLoss: true,
                    TargetTag: "relic")
            },
            Array.Empty<CampaignDialogueLine>());
        var defendMatch = new MatchSimulation(
            content.Catalog,
            defendScenario,
            defendMission.CreatePlayerSetups(defendScenario),
            table,
            settings);
        var defendState = new CampaignMissionState(defendMission, defendMatch, 0);
        Assert.False(defendState.IsVictory);
        for (var i = 0; i < 5 && !defendState.IsDecided; i++)
        {
            defendMatch.Step();
        }

        Assert.True(defendState.Objectives.Single().Completed);
        Assert.True(defendState.IsVictory);
    }

    [Fact]
    public void CoopCampaign_DefinesBranchingForkGraphAndThreeEndings()
    {
        var catalog = LoadCatalog(out _);

        var fork1 = catalog.Catalog.GetMission("coop.03");
        Assert.Equal(2, fork1.MissionOutcomes.Count);
        Assert.Equal("coop.04a", fork1.FindOutcome("accord_salt_soil")!.NextMissionId);
        Assert.Equal("coop.04b", fork1.FindOutcome("iron_cordon")!.NextMissionId);
        Assert.NotEmpty(fork1.FindOutcome("accord_salt_soil")!.RequiresObjectiveIds);
        Assert.Empty(fork1.FindOutcome("iron_cordon")!.RequiresObjectiveIds);

        Assert.Equal("coop.05", catalog.Catalog.GetMission("coop.04a").MissionOutcomes.Single().NextMissionId);
        Assert.Equal("coop.05", catalog.Catalog.GetMission("coop.04b").MissionOutcomes.Single().NextMissionId);

        var fork2 = catalog.Catalog.GetMission("coop.06");
        Assert.Equal(4, fork2.MissionOutcomes.Count);
        Assert.Equal("coop.07a", fork2.FindOutcome("both_anchors")!.NextMissionId);
        Assert.Equal("coop.07a", fork2.FindOutcome("memory_kept")!.NextMissionId);
        Assert.Equal("coop.07b", fork2.FindOutcome("margin_opened")!.NextMissionId);
        Assert.Equal("coop.07a", fork2.FindOutcome("hasty_breach")!.NextMissionId);

        Assert.Equal("coop.08", catalog.Catalog.GetMission("coop.07a").MissionOutcomes.Single().NextMissionId);
        Assert.Equal("coop.08", catalog.Catalog.GetMission("coop.07b").MissionOutcomes.Single().NextMissionId);

        var finale = catalog.Catalog.GetMission("coop.08");
        Assert.Equal(3, finale.MissionOutcomes.Count);
        Assert.All(finale.MissionOutcomes, outcome => Assert.Null(outcome.NextMissionId));
        Assert.Equal(new[] { "fifth_register_true", "unfinished_accord", "costly_dawn" },
            finale.MissionOutcomes.Select(outcome => outcome.Id).ToArray());
        Assert.Equal(2, finale.FindOutcome("fifth_register_true")!.RequiresObjectiveIds.Count);
        Assert.Single(finale.FindOutcome("unfinished_accord")!.RequiresObjectiveIds);
        Assert.Empty(finale.FindOutcome("costly_dawn")!.RequiresObjectiveIds);
    }

    [Fact]
    public void CoopCampaignProgress_UnlocksBranchesAcrossBothForks()
    {
        var catalog = LoadCatalog(out _);
        var progress = new CampaignProgress();

        Assert.True(progress.IsUnlocked(catalog.Catalog, "coop.01"));
        Assert.False(progress.IsUnlocked(catalog.Catalog, "coop.02"));
        Assert.Equal("coop.02", progress.GetNextMissionId(catalog.Catalog, "coop.01"));

        foreach (var id in new[] { "coop.01", "coop.02", "coop.03" })
        {
            progress.MarkCompleted(id);
        }

        Assert.Equal("coop.04a", progress.GetNextMissionId(catalog.Catalog, "coop.03"));
        // Without a recorded outcome the branch missions are not yet unlocked.
        Assert.False(progress.IsUnlocked(catalog.Catalog, "coop.04a"));

        progress.RecordOutcome("coop.03", "accord_salt_soil");
        Assert.True(progress.IsUnlocked(catalog.Catalog, "coop.04a"));
        Assert.False(progress.IsUnlocked(catalog.Catalog, "coop.04b"));

        progress.MarkCompleted("coop.04a");
        progress.RecordOutcome("coop.04a", "questioning_root_held");
        Assert.True(progress.IsUnlocked(catalog.Catalog, "coop.05"));

        progress.MarkCompleted("coop.05");
        Assert.True(progress.IsUnlocked(catalog.Catalog, "coop.06"));
        progress.MarkCompleted("coop.06");
        progress.RecordOutcome("coop.06", "margin_opened");
        Assert.True(progress.IsUnlocked(catalog.Catalog, "coop.07b"));
        Assert.False(progress.IsUnlocked(catalog.Catalog, "coop.07a"));
        progress.MarkCompleted("coop.07b");
        progress.RecordOutcome("coop.07b", "unpruned_tide");
        Assert.True(progress.IsUnlocked(catalog.Catalog, "coop.08"));

        // The alternate fork also converges on coop.08.
        var alternate = new CampaignProgress();
        foreach (var id in new[] { "coop.01", "coop.02", "coop.03" })
        {
            alternate.MarkCompleted(id);
        }

        alternate.RecordOutcome("coop.03", "iron_cordon");
        Assert.True(alternate.IsUnlocked(catalog.Catalog, "coop.04b"));
        alternate.MarkCompleted("coop.04b");
        alternate.RecordOutcome("coop.04b", "margin_revised");
        Assert.True(alternate.IsUnlocked(catalog.Catalog, "coop.05"));
    }

    [Fact]
    public void CoopFinale_ResolvesRaceOverridesWithBalancedStarterArmies()
    {
        var catalog = LoadCatalog(out var library);
        var mission = catalog.Catalog.GetMission("coop.08");
        var scenario = catalog.GetScenario(mission.ScenarioId, library);
        var matchCatalog = library.Catalog;

        foreach (var p1 in matchCatalog.Races.Keys)
        {
            foreach (var p2 in matchCatalog.Races.Keys)
            {
                var setups = mission.CreatePlayerSetups(scenario, p1, p2);
                Assert.Equal(p1, setups[0].RaceId);
                Assert.Equal(p2, setups[1].RaceId);
                Assert.NotEmpty(setups[0].StartingUnits!);
                Assert.NotEmpty(setups[1].StartingUnits!);
                Assert.All(setups[0].StartingUnits!, unit =>
                    Assert.Equal(p1, matchCatalog.GetUnit(unit).RaceId));
                Assert.All(setups[1].StartingUnits!, unit =>
                    Assert.Equal(p2, matchCatalog.GetUnit(unit).RaceId));
            }
        }
    }

    [Fact]
    public void CoopMissionState_LosesOnlyWhenAllAlliedCommandersFall()
    {
        var content = TestData.LoadMatchContent();
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();

        const int width = 24;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        // Host HQ far to the east; partner HQ bottom-left; enemy HQ top-left. The
        // attacking enemy units are spawned adjacent to each target so no pathing
        // or auto-aggro can accidentally reach the other commander's base.
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(20.5f, 7.5f)),
                new StartLocation(1, new Vec2(3.5f, 11.5f)),
                new StartLocation(2, new Vec2(3.5f, 2.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(22.5f, 12.5f), 1200)
            });

        var mission = new CampaignMissionDefinition(
            "coop.test.defeat",
            "earthans",
            "Twin Defeat Test",
            "custom",
            "choir",
            1,
            "normal",
            "Survive.",
            new[]
            {
                new CampaignObjectiveDefinition("primary", "Survive", CampaignObjectiveKind.SurviveTicks, 100000, true)
            },
            Array.Empty<CampaignDialogueLine>(),
            AllyRaceId: "earthans");

        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(content.Catalog, scenario, setups, table, settings);
        var state = new CampaignMissionState(mission, match, 0, new[] { 0, 1 });

        Assert.False(state.IsDefeat);

        // Knock out the partner while the host fights on: the mission must continue.
        match.SpawnScriptedUnits(2, "choir.mammoth", 6, new Vec2(4.5f, 11.5f));
        var partnerHq = MatchTestSupport.Hq(match, 1);
        match.Submit(new AttackCommand(2, match.Units.Where(unit => unit.OwnerId == 2).Select(unit => unit.Id).ToArray(), partnerHq.Id));
        for (var i = 0; i < 4000 && !match.Players.Single(player => player.Id == 1).IsEliminated; i++)
        {
            match.Step();
            state.Update();
        }

        Assert.True(match.Players.Single(player => player.Id == 1).IsEliminated);
        Assert.False(match.Players.Single(player => player.Id == 0).IsEliminated);
        Assert.False(state.IsDefeat);

        // Knock out the host too: now the whole allied team is defeated.
        match.SpawnScriptedUnits(2, "choir.mammoth", 6, new Vec2(19.5f, 7.5f));
        var hostHq = MatchTestSupport.Hq(match, 0);
        match.Submit(new AttackCommand(2, match.Units.Where(unit => unit.OwnerId == 2 && unit.IsAlive).Select(unit => unit.Id).ToArray(), hostHq.Id));
        for (var i = 0; i < 4000 && !match.Players.Single(player => player.Id == 0).IsEliminated; i++)
        {
            match.Step();
            state.Update();
        }

        Assert.True(state.IsDefeat);
    }

    [Fact]
    public void CoopObjectives_ReferenceExistingStartingEscortsAndCorrectlyOwnedTargets()
    {
        var catalog = LoadCatalog(out var library);
        foreach (var mission in catalog.Missions)
        {
            var scenario = catalog.GetScenario(mission.ScenarioId, library);
            var setups = mission.CreatePlayerSetups(scenario);
            foreach (var objective in mission.Objectives)
            {
                switch (objective.Kind)
                {
                    case CampaignObjectiveKind.Escort:
                    {
                        var slot = objective.AssignedPlayerSlot ?? 0;
                        Assert.InRange(slot, 0, 1);
                        Assert.Contains(objective.UnitTypeId!, setups[slot].StartingUnits!);
                        break;
                    }
                    case CampaignObjectiveKind.DestroyTaggedBuildings:
                    {
                        var hostile = scenario.PreplacedBuildings.Count(building =>
                            building.Tag == objective.TargetTag &&
                            scenario.PlayerSlots.Any(slot => slot.Slot == building.OwnerSlot && slot.TeamId == 1));
                        Assert.True(
                            hostile >= objective.TargetCount,
                            $"{mission.Id}/{objective.Id}: expected {objective.TargetCount} hostile '{objective.TargetTag}', found {hostile}");
                        break;
                    }
                    case CampaignObjectiveKind.DefendTaggedBuildings:
                    {
                        var allied = scenario.PreplacedBuildings.Count(building =>
                            building.Tag == objective.TargetTag &&
                            scenario.PlayerSlots.Any(slot => slot.Slot == building.OwnerSlot && slot.TeamId == 0));
                        Assert.True(
                            allied >= objective.TargetCount,
                            $"{mission.Id}/{objective.Id}: expected {objective.TargetCount} allied '{objective.TargetTag}', found {allied}");
                        break;
                    }
                }
            }
        }
    }

    [Fact]
    public void CoopMapTriggers_EveryTaskExecutesWhenItsConditionsAreMet()
    {
        var catalog = LoadCatalog(out var library);
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();
        var failures = new List<string>();
        foreach (var mission in catalog.Missions)
        {
            var scenario = catalog.GetScenario(mission.ScenarioId, library);
            foreach (var trigger in scenario.Triggers)
            {
                var match = new MatchSimulation(
                    library.Catalog,
                    scenario,
                    mission.CreatePlayerSetups(scenario),
                    table,
                    settings);
                var satisfied = new HashSet<string>(StringComparer.Ordinal);

                void SatisfyTrigger(MapTriggerDefinition current)
                {
                    if (!satisfied.Add(current.Id))
                    {
                        return;
                    }

                    foreach (var condition in current.ConditionList)
                    {
                        SatisfyCondition(condition);
                    }
                }

                void SatisfyCondition(TriggerConditionDefinition condition)
                {
                    switch (condition.Kind)
                    {
                        case TriggerConditionKind.UnitInArea:
                        {
                            var area = scenario.Areas.Single(candidate => candidate.Id == condition.AreaId);
                            var slots = condition.Owner switch
                            {
                                "slot:0" => new[] { 0 },
                                "slot:1" => new[] { 1 },
                                "player" or "player0" or "any" or "ally" => new[] { 0 },
                                "enemy" => new[] { 2 },
                                _ => throw new NotSupportedException(condition.Owner)
                            };
                            foreach (var slot in slots)
                            {
                                var player = match.Players.Single(candidate => candidate.StartSlot == slot);
                                var unitType = library.Catalog.GetRace(player.RaceId).WorkerUnitId;
                                if (match.SpawnScriptedUnitWithTag(player.Id, unitType, area.TargetPoint, "probe") is null)
                                {
                                    throw new InvalidOperationException(
                                        $"probe spawn failed for {scenario.Id}/{trigger.Id}");
                                }
                            }
                            break;
                        }
                        case TriggerConditionKind.WatchtowerControlled:
                        {
                            var tower = scenario.Watchtowers.Single(candidate => candidate.Id == condition.TargetId);
                            foreach (var guard in match.Units.Where(unit =>
                                         unit.IsAlive &&
                                         match.ArePlayersHostile(0, unit.OwnerId) &&
                                         Vec2.DistanceSquared(unit.Body.Position, tower.Position) <=
                                         tower.CaptureRadius * tower.CaptureRadius).ToArray())
                            {
                                match.RemoveScriptedUnit(guard.Id, kill: true);
                            }
                            var player = match.Players.Single(candidate => candidate.StartSlot == 0);
                            var unitType = library.Catalog.GetRace(player.RaceId).WorkerUnitId;
                            if (match.SpawnScriptedUnitWithTag(player.Id, unitType, tower.Position, "probe_tower") is null)
                            {
                                throw new InvalidOperationException(
                                    $"tower probe spawn failed for {scenario.Id}/{trigger.Id}");
                            }
                            break;
                        }
                        case TriggerConditionKind.DestructibleDestroyed:
                        {
                            var target = match.Destructibles.Single(candidate => candidate.DefinitionId == condition.TargetId);
                            typeof(MatchDestructible).GetProperty("Hp")!.SetValue(target, 0);
                            typeof(MatchDestructible).GetProperty("IsAlive")!.SetValue(target, false);
                            break;
                        }
                        case TriggerConditionKind.ElapsedTicks:
                            while (match.Tick < condition.Ticks)
                            {
                                match.Step();
                            }
                            break;
                        case TriggerConditionKind.TriggerFired:
                        {
                            var other = scenario.Triggers.Single(candidate => candidate.Id == condition.TargetId);
                            SatisfyTrigger(other);
                            for (var i = 0; i < 3 && match.TriggerRuntime!.States[other.Id].ExecutionCount == 0; i++)
                            {
                                match.Step();
                            }
                            break;
                        }
                        default:
                            throw new NotSupportedException(condition.Kind.ToString());
                    }
                }

                SatisfyTrigger(trigger);
                var steps = 0;
                while (match.TriggerRuntime!.States[trigger.Id].ExecutionCount == 0 && steps++ < 8)
                {
                    match.Step();
                }

                if (match.TriggerRuntime.States[trigger.Id].ExecutionCount == 0)
                {
                    failures.Add($"{scenario.Id}/{trigger.Id}: did not fire");
                    continue;
                }

                var record = match.TriggerRuntime.ExecutionLog.Last(entry => entry.TriggerId == trigger.Id);
                if (record.TasksExecuted.Count != trigger.TaskList.Count)
                {
                    failures.Add(
                        $"{scenario.Id}/{trigger.Id}: executed {record.TasksExecuted.Count}/{trigger.TaskList.Count} tasks " +
                        $"({string.Join(",", record.TasksExecuted)}) expected ({string.Join(",", trigger.TaskList.Select(task => task.Kind))})");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
