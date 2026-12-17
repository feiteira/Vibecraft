using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class CampaignAdvancedTests
{
    private static CampaignMissionDefinition Mission(
        string id,
        IReadOnlyList<CampaignObjectiveDefinition> objectives,
        IReadOnlyList<CampaignTriggerDefinition>? triggers = null) =>
        new(
            id,
            "earthans",
            "Advanced Test",
            "custom",
            "earthans",
            1,
            "easy",
            "Test mission.",
            objectives,
            Array.Empty<CampaignDialogueLine>(),
            Triggers: triggers ?? Array.Empty<CampaignTriggerDefinition>());

    private static CampaignObjectiveDefinition SurviveObjective() =>
        new("survive", "Survive forever", CampaignObjectiveKind.SurviveTicks, 100_000, true);

    [Fact]
    public void CampaignCatalog_UsesRegionTriggersAndAllAdvancedObjectiveKinds()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);

        foreach (var mission in catalog.Missions)
        {
            var regionTriggers = mission.Triggers!
                .Where(trigger => trigger.Kind == CampaignTriggerKind.RegionEnter)
                .ToArray();
            Assert.NotEmpty(regionTriggers);
            Assert.All(regionTriggers, trigger =>
            {
                Assert.NotNull(trigger.Region);
                Assert.NotNull(trigger.Action);
                Assert.Contains(trigger.Owner, new[] { "player", "enemy" });
                Assert.Contains(trigger.Action!.Kind, new[] { CampaignTriggerKind.SpawnWave, CampaignTriggerKind.Dialogue });
            });
        }

        var escortMissions = catalog.Missions
            .Where(mission => mission.Objectives.Any(objective => objective.Kind == CampaignObjectiveKind.Escort))
            .ToArray();
        Assert.Contains(escortMissions, mission => mission.Id == "earthans.02");
        Assert.Contains(escortMissions, mission => mission.Id == "unwritten.02");
        Assert.All(escortMissions, mission =>
        {
            var escort = mission.Objectives.Single(objective => objective.Kind == CampaignObjectiveKind.Escort);
            Assert.True(escort.Primary);
            Assert.True(escort.FailOnLoss);
            Assert.NotNull(escort.UnitTypeId);
            Assert.Equal(mission.RaceId, library.Catalog.GetUnit(escort.UnitTypeId!).RaceId);
            Assert.True(escort.HasRegion);
            Assert.Contains(escort.UnitTypeId!, mission.PlayerStartingUnits!);
        });

        var captureObjectives = catalog.Missions
            .SelectMany(mission => mission.Objectives)
            .Where(objective => objective.Kind == CampaignObjectiveKind.Capture)
            .ToArray();
        Assert.Contains(captureObjectives, objective => objective.Primary);
        Assert.Contains(captureObjectives, objective => !objective.Primary);
        Assert.All(captureObjectives, objective =>
        {
            Assert.True(objective.TargetTicks > 0);
            Assert.True(objective.TargetCount >= 1);
            Assert.True(objective.HasRegion);
        });

        var bossObjectives = catalog.Missions
            .SelectMany(mission => mission.Objectives)
            .Where(objective => objective.Kind == CampaignObjectiveKind.Boss)
            .ToArray();
        Assert.Contains(bossObjectives, objective => objective.Primary);
        Assert.Contains(bossObjectives, objective => !objective.Primary);
        Assert.All(bossObjectives, objective =>
        {
            Assert.True(objective.TargetCount >= 1);
            Assert.NotNull(objective.UnitTypeId);
            Assert.Contains(library.Catalog.Units.Values, unit => unit.Id == objective.UnitTypeId);
        });

        var rorghBossMission = catalog.GetMission("rorgh.02");
        Assert.Contains(
            rorghBossMission.Triggers!,
            trigger => trigger.Kind == CampaignTriggerKind.SpawnWave &&
                       trigger.UnitTypeId == "earthans.dragon_cannon");

        var stagedObjectives = catalog.Missions
            .SelectMany(mission => mission.Objectives.Select((objective, index) => (mission, objective, index)))
            .Where(entry => entry.objective.RequiresObjectiveId is not null)
            .ToArray();
        Assert.NotEmpty(stagedObjectives);
        Assert.All(stagedObjectives, entry =>
        {
            var requiredIndex = entry.mission.Objectives
                .Select((objective, index) => (objective, index))
                .Where(candidate => candidate.objective.Id == entry.objective.RequiresObjectiveId)
                .Select(candidate => candidate.index)
                .DefaultIfEmpty(-1)
                .Single();
            Assert.InRange(requiredIndex, 0, entry.index - 1);
        });
    }

    [Fact]
    public void CampaignCatalog_AllMissionsInstantiateWithStartingSetups()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();
        foreach (var mission in catalog.Missions)
        {
            var scenario = library.GetScenario(mission.ScenarioId);
            var setups = mission.CreatePlayerSetups(scenario);
            var match = new MatchSimulation(library.Catalog, scenario, setups, table, settings);
            var state = new CampaignMissionState(mission, match);
            Assert.Equal(
                6 + (mission.PlayerStartingUnits?.Count ?? 0),
                match.Units.Count(unit => unit.IsAlive && !unit.IsEcho && unit.OwnerId == 0));
            Assert.Equal(
                mission.EnemyAiCount * (6 + (mission.EnemyStartingUnits?.Count ?? 0)),
                match.Units.Count(unit => unit.IsAlive && !unit.IsEcho && unit.OwnerId != 0));
            Assert.Equal(mission.Objectives.Count, state.Objectives.Count);
            Assert.False(state.IsDecided);
        }
    }

    [Fact]
    public void CampaignMissionState_ResolvesBranchOutcomeFromBonusObjective()
    {
        CampaignMissionDefinition OutcomeMission(int primaryTicks, int bonusTicks) =>
            new(
                "test.outcome",
                "earthans",
                "Outcome Test",
                "custom",
                "earthans",
                1,
                "easy",
                "Test outcomes.",
                new[]
                {
                    new CampaignObjectiveDefinition(
                        "primary",
                        "Survive long enough",
                        CampaignObjectiveKind.SurviveTicks,
                        primaryTicks,
                        true),
                    new CampaignObjectiveDefinition(
                        "bonus",
                        "Hold the landing zone for the better ending",
                        CampaignObjectiveKind.Capture,
                        bonusTicks,
                        false,
                        1,
                        RegionCenter: new Vec2(2.5f, 4f),
                        RegionRadius: 4.5f)
                },
                Array.Empty<CampaignDialogueLine>(),
                Outcomes: new[]
                {
                    new CampaignOutcomeDefinition("best", "Best Path", "Bonus completed.", new[] { "bonus" }, "next_a"),
                    new CampaignOutcomeDefinition("fallback", "Fallback Path", "Bonus missed.", Array.Empty<string>(), "next_b")
                });

        var bestMatch = MatchTestSupport.CreateSmallMatch();
        var bestState = new CampaignMissionState(OutcomeMission(10, 5), bestMatch);
        Assert.Null(bestState.ResolvedOutcome);
        MatchTestSupport.RunUntil(bestMatch, () => bestState.IsDecided, 20);
        Assert.True(bestState.IsVictory);
        Assert.Equal("best", bestState.ResolvedOutcome?.Id);

        var fallbackMatch = MatchTestSupport.CreateSmallMatch();
        var fallbackState = new CampaignMissionState(OutcomeMission(5, 100), fallbackMatch);
        MatchTestSupport.RunUntil(fallbackMatch, () => fallbackState.IsDecided, 20);
        Assert.True(fallbackState.IsVictory);
        Assert.Equal("fallback", fallbackState.ResolvedOutcome?.Id);
    }

    [Fact]
    public void CampaignMissionState_StagedObjectiveUnlocksOnlyAfterPrerequisiteCompletes()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = Mission(
            "test.staged",
            new[]
            {
                SurviveObjective(),
                new CampaignObjectiveDefinition(
                    "stage1",
                    "Hold the landing zone for 5 ticks",
                    CampaignObjectiveKind.Capture,
                    5,
                    false,
                    1,
                    RegionCenter: new Vec2(2.5f, 4f),
                    RegionRadius: 4.5f),
                new CampaignObjectiveDefinition(
                    "stage2",
                    "Fortify after the landing zone is held",
                    CampaignObjectiveKind.Capture,
                    5,
                    false,
                    1,
                    RegionCenter: new Vec2(2.5f, 4f),
                    RegionRadius: 4.5f,
                    RequiresObjectiveId: "stage1")
            });
        var state = new CampaignMissionState(mission, match);

        Assert.False(state.Objectives[1].Completed);
        Assert.False(state.Objectives[2].Completed);
        Assert.Equal(0, state.Objectives[2].Progress);
        Assert.StartsWith("Locked", state.Objectives[2].Status);

        for (var i = 0; i < 3; i++)
        {
            match.Step();
        }

        Assert.False(state.Objectives[1].Completed);
        Assert.StartsWith("Locked", state.Objectives[2].Status);
        Assert.Equal(0, state.Objectives[2].Progress);
        match.Step();
        Assert.True(state.Objectives[1].Completed);
        Assert.Equal(1, state.Objectives[2].Progress);
        Assert.Contains("Holding", state.Objectives[2].Status);
        for (var i = 0; i < 4; i++)
        {
            match.Step();
        }

        Assert.True(state.Objectives[2].Completed);
        Assert.Equal(5, state.Objectives[2].Progress);
        Assert.False(state.IsDecided);
    }

    [Fact]
    public void CampaignMissionState_RegionTriggerFiresOnceWhenWatcherEntersAfterGateTick()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var region = new CampaignRegionDefinition(new Vec2(5.5f, 4f), 1.5f);
        var mission = Mission(
            "test.region",
            new[] { SurviveObjective() },
            new[]
            {
                new CampaignTriggerDefinition(
                    "enemy_watcher",
                    CampaignTriggerKind.RegionEnter,
                    0,
                    Owner: "enemy",
                    Action: new CampaignTriggerAction(
                        CampaignTriggerKind.Dialogue,
                        Speaker: "Enemy Scout",
                        Text: "Enemy watcher fired."),
                    Region: new CampaignRegionDefinition(new Vec2(9.5f, 4f), 2f)),
                new CampaignTriggerDefinition(
                    "player_ambush",
                    CampaignTriggerKind.RegionEnter,
                    20,
                    Owner: "player",
                    Action: new CampaignTriggerAction(
                        CampaignTriggerKind.SpawnWave,
                        Owner: "enemy",
                        UnitTypeId: "earthans.banner_guard",
                        Count: 2,
                        SpawnPoint: new Vec2(9f, 2f)),
                    Region: region),
                new CampaignTriggerDefinition(
                    "player_warning",
                    CampaignTriggerKind.RegionEnter,
                    20,
                    Owner: "player",
                    Action: new CampaignTriggerAction(
                        CampaignTriggerKind.Dialogue,
                        Speaker: "Captain",
                        Text: "Ambush at the crossing!"),
                    Region: region)
            });
        var state = new CampaignMissionState(mission, match);

        Assert.Contains("enemy_watcher", state.ProcessedTriggerIds);
        Assert.DoesNotContain("player_ambush", state.ProcessedTriggerIds);
        Assert.Equal("Enemy watcher fired.", state.CurrentDialogue?.Text);
        var enemyBefore = match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1);

        var mover = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "earthans.artisan")
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(0, new[] { mover.Id }, new Vec2(5.5f, 4f)));
        MatchTestSupport.RunUntil(match, () => state.ProcessedTriggerIds.Contains("player_ambush"), 400);

        Assert.Contains("player_ambush", state.ProcessedTriggerIds);
        Assert.Contains("player_warning", state.ProcessedTriggerIds);
        Assert.Equal("Ambush at the crossing!", state.CurrentDialogue?.Text);
        var enemyAfterAmbush = match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1);
        Assert.Equal(enemyBefore + 2, enemyAfterAmbush);
        Assert.False(state.IsDecided);

        MatchTestSupport.RunUntil(match, () => match.Tick >= 700, 60);
        Assert.Equal(enemyAfterAmbush, match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1));
    }

    [Fact]
    public void CampaignMissionState_CaptureObjectiveCompletesAfterUncontestedHold()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = Mission(
            "test.capture",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "hold",
                    "Hold the landing zone for 10 ticks",
                    CampaignObjectiveKind.Capture,
                    10,
                    true,
                    1,
                    RegionCenter: new Vec2(2.5f, 4f),
                    RegionRadius: 4.5f)
            });
        var state = new CampaignMissionState(mission, match);

        Assert.False(state.Objectives[0].Completed);
        Assert.Equal(1, state.Objectives[0].Progress);
        Assert.Contains("Holding", state.Objectives[0].Status);
        for (var i = 0; i < 8; i++)
        {
            match.Step();
        }

        Assert.False(state.Objectives[0].Completed);
        Assert.Equal(9, state.Objectives[0].Progress);
        Assert.Equal(10, state.Objectives[0].Goal);
        match.Step();
        Assert.True(state.Objectives[0].Completed);
        Assert.Equal(10, state.Objectives[0].Progress);
        Assert.Equal("Secured", state.Objectives[0].Status);
        Assert.True(state.IsVictory);
    }

    [Fact]
    public void CampaignMissionState_CaptureObjectiveDecaysWhileContested()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = Mission(
            "test.capture.contested",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "hold",
                    "Hold the crossing for 40 ticks",
                    CampaignObjectiveKind.Capture,
                    40,
                    true,
                    1,
                    RegionCenter: new Vec2(5.5f, 4f),
                    RegionRadius: 2f)
            });
        var state = new CampaignMissionState(mission, match);
        var mover = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "earthans.artisan")
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(0, new[] { mover.Id }, new Vec2(5.5f, 4f)));
        MatchTestSupport.RunUntil(match, () => state.Objectives[0].Progress >= 6, 400);
        var progressBefore = state.Objectives[0].Progress;
        Assert.True(progressBefore >= 6);
        Assert.Contains("Holding", state.Objectives[0].Status);

        var spawned = match.SpawnScriptedUnits(1, "earthans.banner_guard", 1, new Vec2(5.5f, 4f));
        Assert.Equal(1, spawned);
        match.Step();
        match.Step();
        Assert.True(state.Objectives[0].Progress < progressBefore);
        Assert.StartsWith("Contested", state.Objectives[0].Status);
        Assert.False(state.Objectives[0].Completed);
        Assert.False(state.IsVictory);
    }

    [Fact]
    public void CampaignMissionState_EscortObjectiveCompletesWhenUnitReachesZone()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var escort = match.SpawnScriptedUnits(0, "earthans.augur", 1, new Vec2(2.5f, 4f));
        Assert.Equal(1, escort);
        var mission = Mission(
            "test.escort",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "escort",
                    "Escort the Augur to the signal ridge",
                    CampaignObjectiveKind.Escort,
                    0,
                    true,
                    1,
                    UnitTypeId: "earthans.augur",
                    RegionCenter: new Vec2(6f, 4f),
                    RegionRadius: 1.4f,
                    FailOnLoss: true)
            });
        var state = new CampaignMissionState(mission, match);
        var augur = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.augur");
        Assert.False(state.Objectives[0].Completed);
        Assert.Equal(0, state.Objectives[0].Progress);
        Assert.Equal(1, state.Objectives[0].Goal);
        Assert.Contains("alive", state.Objectives[0].Status);

        match.Submit(new MoveUnitsCommand(0, new[] { augur.Id }, new Vec2(6f, 4f)));
        MatchTestSupport.RunUntil(match, () => state.Objectives[0].Completed, 500);

        Assert.True(state.Objectives[0].Completed, state.Objectives[0].Status);
        Assert.Equal(1, state.Objectives[0].Progress);
        Assert.True(state.IsVictory);
        Assert.False(state.IsDefeat);
    }

    [Fact]
    public void CampaignMissionState_EscortObjectiveFailsMissionWhenEscortDies()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        Assert.Equal(1, match.SpawnScriptedUnits(0, "earthans.augur", 1, new Vec2(2.5f, 4f)));
        var mission = Mission(
            "test.escort.fail",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "escort",
                    "Escort the Augur to the signal ridge",
                    CampaignObjectiveKind.Escort,
                    0,
                    true,
                    1,
                    UnitTypeId: "earthans.augur",
                    RegionCenter: new Vec2(6f, 4f),
                    RegionRadius: 1.4f,
                    FailOnLoss: true)
            });
        var state = new CampaignMissionState(mission, match);
        var augur = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.augur");
        Assert.Equal(2, match.SpawnScriptedUnits(1, "earthans.dragon_cannon", 2, new Vec2(4.5f, 4f)));
        var attackers = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 1 && unit.TypeId == "earthans.dragon_cannon")
            .Select(unit => unit.Id)
            .ToArray();
        match.Submit(new AttackCommand(1, attackers, augur.Id));
        MatchTestSupport.RunUntil(match, () => state.IsDecided, 800);

        Assert.True(state.IsDefeat, state.Objectives[0].Status);
        Assert.False(state.IsVictory);
        Assert.False(state.Objectives[0].Completed);
        Assert.Equal("Escort lost", state.Objectives[0].Status);
    }

    [Fact]
    public void CampaignMissionState_BossObjectiveTracksTriggerSpawnAndCompletesOnKill()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = Mission(
            "test.boss",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "boss",
                    "Defeat the enemy champion",
                    CampaignObjectiveKind.Boss,
                    0,
                    true,
                    1,
                    UnitTypeId: "earthans.banner_guard")
            },
            new[]
            {
                new CampaignTriggerDefinition(
                    "champion_spawn",
                    CampaignTriggerKind.SpawnWave,
                    5,
                    Owner: "enemy",
                    UnitTypeId: "earthans.banner_guard",
                    Count: 1,
                    SpawnPoint: new Vec2(8f, 4f))
            });
        var state = new CampaignMissionState(mission, match);
        Assert.False(state.Objectives[0].Completed);
        MatchTestSupport.RunUntil(match, () => match.Tick >= 6, 10);
        Assert.Contains("champion_spawn", state.ProcessedTriggerIds);
        var boss = match.Units.Single(unit => unit.IsAlive && unit.OwnerId == 1 && unit.TypeId == "earthans.banner_guard");
        Assert.Equal(0, state.Objectives[0].Progress);
        Assert.Equal(1, state.Objectives[0].Goal);

        Assert.Equal(3, match.SpawnScriptedUnits(0, "earthans.dragon_cannon", 3, new Vec2(7f, 4f)));
        var attackers = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "earthans.dragon_cannon")
            .Select(unit => unit.Id)
            .ToArray();
        match.Submit(new AttackCommand(0, attackers, boss.Id));
        MatchTestSupport.RunUntil(match, () => state.IsDecided, 800);

        Assert.True(state.IsVictory, state.Objectives[0].Status);
        Assert.True(state.Objectives[0].Completed);
        Assert.Equal(1, state.Objectives[0].Progress);
        Assert.Equal(1, state.Objectives[0].Goal);
        Assert.False(state.IsDefeat);
    }

    [Fact]
    public void EarthansMission01_RegionAmbushFiresWhenPlayerReachesCrossing()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var mission = catalog.GetMission("earthans.01");
        var scenario = library.GetScenario(mission.ScenarioId);
        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(
            library.Catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        var state = new CampaignMissionState(mission, match);
        Assert.DoesNotContain("relay_ambush", state.ProcessedTriggerIds);
        var enemyBefore = match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1);

        var vanguard = match.Units
            .Where(unit => unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard")
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(0, new[] { vanguard.Id }, new Vec2(12f, 9f)));
        MatchTestSupport.RunUntil(match, () => state.ProcessedTriggerIds.Contains("relay_ambush"), 900);

        Assert.Contains("relay_ambush", state.ProcessedTriggerIds);
        Assert.Contains("relay_warning", state.ProcessedTriggerIds);
        Assert.Contains("Sunken Relay", state.CurrentDialogue?.Text);
        Assert.Equal(enemyBefore + 2, match.Units.Count(unit => unit.IsAlive && unit.OwnerId == 1));

        var escortMission = catalog.GetMission("earthans.02");
        Assert.Contains(escortMission.Objectives, objective =>
            objective.Kind == CampaignObjectiveKind.Escort &&
            objective.Primary &&
            objective.FailOnLoss &&
            objective.UnitTypeId == "earthans.augur");
    }
}
