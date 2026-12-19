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
            Assert.InRange(scenario.Grid.Width, 44, 48);
            Assert.InRange(scenario.Grid.Height, 28, 32);
            Assert.Equal(4, scenario.Starts.Count);
            Assert.True(scenario.Nodes.Count >= 12);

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
}
