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
    public void CampaignCatalog_UsesV3StoryTriggersAndAllAdvancedObjectiveKinds()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var scenarioObjectives = new List<(CampaignMissionDefinition Mission, StoryObjectiveDefinition Objective, int Index)>();

        foreach (var mission in catalog.Missions)
        {
            var scenario = library.GetScenario(mission.ScenarioId);
            Assert.Equal(3, scenario.FormatVersion);
            Assert.NotNull(scenario.Story);
            Assert.Equal(mission.Id, scenario.Story!.MissionId);
            Assert.Equal(mission.RaceId, scenario.Story.Race);
            Assert.Equal(mission.EnemyRace, scenario.Story.EnemyRace);
            Assert.NotEmpty(scenario.Objectives);
            Assert.NotEmpty(scenario.StorySequences);
            Assert.NotEmpty(scenario.CameraShots);
            Assert.NotEmpty(scenario.StoryBarks);
            Assert.NotEmpty(scenario.Triggers);
            Assert.Contains(scenario.Triggers, trigger =>
                trigger.TaskList.Any(task => task.Kind == TriggerTaskKind.PlayStorySequence));
            Assert.All(scenario.Objectives, objective =>
                Assert.False(string.IsNullOrWhiteSpace(objective.Description)));
            for (var index = 0; index < scenario.Objectives.Count; index++)
            {
                scenarioObjectives.Add((mission, scenario.Objectives[index], index));
            }
        }

        var kinds = scenarioObjectives.Select(entry => entry.Objective.Kind).Distinct().ToArray();
        Assert.Contains(StoryObjectiveKind.Capture, kinds);
        Assert.Contains(StoryObjectiveKind.Boss, kinds);
        Assert.Contains(StoryObjectiveKind.Escort, kinds);
        Assert.Contains(StoryObjectiveKind.SurviveTicks, kinds);
        Assert.Contains(StoryObjectiveKind.KillEnemyUnits, kinds);
        Assert.Contains(StoryObjectiveKind.DestroyEnemyHeadquarters, kinds);
        Assert.Contains(StoryObjectiveKind.DestroyAllEnemyBuildings, kinds);
        Assert.Contains(StoryObjectiveKind.DestroyTaggedBuildings, kinds);
        Assert.Contains(StoryObjectiveKind.ReachArea, kinds);
        Assert.Contains(StoryObjectiveKind.ProtectTaggedUnits, kinds);
        Assert.Contains(StoryObjectiveKind.ProduceEntity, kinds);
        Assert.Contains(StoryObjectiveKind.CustomCounter, kinds);

        var escortMissions = scenarioObjectives
            .Where(entry => entry.Objective.Kind == StoryObjectiveKind.Escort)
            .ToArray();
        Assert.Contains(escortMissions, entry => entry.Mission.Id == "earthans.02");
        Assert.Contains(escortMissions, entry => entry.Mission.Id == "rorgh.02");
        Assert.All(escortMissions, entry =>
        {
            var objective = entry.Objective;
            Assert.True(objective.Primary);
            Assert.NotNull(objective.UnitTypeId);
            Assert.Equal(entry.Mission.RaceId, library.Catalog.GetUnit(objective.UnitTypeId!).RaceId);
            Assert.True(objective.HasRegion || !string.IsNullOrWhiteSpace(objective.AreaId));
        });

        var captureObjectives = scenarioObjectives
            .Where(entry => entry.Objective.Kind == StoryObjectiveKind.Capture)
            .ToArray();
        Assert.Contains(captureObjectives, entry => entry.Objective.Primary);
        Assert.Contains(captureObjectives, entry => !entry.Objective.Primary);
        Assert.All(captureObjectives, entry =>
        {
            Assert.True(entry.Objective.TargetTicks > 0);
            Assert.True(entry.Objective.TargetCount >= 1);
            Assert.True(entry.Objective.HasRegion || !string.IsNullOrWhiteSpace(entry.Objective.AreaId));
        });

        var bossObjectives = scenarioObjectives
            .Where(entry => entry.Objective.Kind == StoryObjectiveKind.Boss)
            .ToArray();
        Assert.Contains(bossObjectives, entry => entry.Objective.Primary);
        Assert.Contains(bossObjectives, entry => !entry.Objective.Primary);
        Assert.All(bossObjectives, entry =>
        {
            Assert.True(entry.Objective.TargetCount >= 1);
            Assert.NotNull(entry.Objective.UnitTypeId);
            Assert.Contains(library.Catalog.Units.Values, unit => unit.Id == entry.Objective.UnitTypeId);
        });

        var actZeroMissions = catalog.Missions
            .Where(mission => mission.Id.EndsWith(".00", StringComparison.Ordinal) &&
                              !string.Equals(mission.EffectiveGroupId, "finale", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(4, actZeroMissions.Length);
        Assert.All(actZeroMissions, mission =>
        {
            var scenario = library.GetScenario(mission.ScenarioId);
            Assert.Empty(scenario.Starts);
            Assert.Empty(scenario.Nodes);
            Assert.Empty(scenario.BaseSites);
            Assert.All(scenario.PlayerSlots, slot => Assert.False(slot.SpawnDefaultHeadquarters));
            Assert.Contains(scenario.Objectives, objective =>
                objective.Kind is StoryObjectiveKind.CustomCounter or StoryObjectiveKind.ReachArea or
                    StoryObjectiveKind.ProtectTaggedUnits or StoryObjectiveKind.Escort);
            Assert.All(
                scenario.PreplacedUnits.Where(unit => unit.OwnerSlot == 1),
                unit => Assert.Equal(StoryUnitRole.QuietAnomaly, unit.StoryRole));
        });

        var stagedObjectives = scenarioObjectives
            .Where(entry => entry.Objective.RequirementIds.Count > 0)
            .ToArray();
        Assert.NotEmpty(stagedObjectives);
        Assert.All(stagedObjectives, entry =>
        {
            var scenario = library.GetScenario(entry.Mission.ScenarioId);
            var requiredIndices = entry.Objective.RequirementIds
                .Select(requiredId => scenario.Objectives
                    .Select((objective, index) => (objective, index))
                    .Where(candidate => string.Equals(candidate.objective.Id, requiredId, StringComparison.Ordinal))
                    .Select(candidate => candidate.index)
                    .DefaultIfEmpty(-1)
                    .Single())
                .ToArray();
            Assert.All(requiredIndices, index => Assert.InRange(index, 0, entry.Index - 1));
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
            Assert.NotEmpty(setups);
            var match = new MatchSimulation(library.Catalog, scenario, setups, table, settings);
            var state = new CampaignMissionState(mission, match);
            Assert.Equal(scenario.Objectives.Count, state.Objectives.Count);
            Assert.True(state.UsesSharedStoryTracker);
            Assert.NotNull(match.ObjectiveTracker);
            Assert.True(match.Units.Count(unit => unit.IsAlive && !unit.IsEcho && unit.OwnerId == 0) > 0);
            Assert.True(match.Units.Count(unit => unit.IsAlive && !unit.IsEcho && unit.OwnerId != 0) > 0);
            Assert.False(state.IsDecided);
            if (!mission.Id.EndsWith(".00", StringComparison.Ordinal))
            {
                Assert.Contains(match.Buildings, building =>
                    building.IsAlive && building.OwnerId == 0 && building.Definition.Role == BuildingRole.Headquarters);
            }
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
    public void EarthansMission01_V3StoryTriggersAndEscortObjectivesAreWired()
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
        Assert.True(state.UsesSharedStoryTracker);
        Assert.DoesNotContain(match.TriggerRuntime!.ExecutionLog, record => record.TriggerId == "story_intro");
        MatchTestSupport.RunUntil(match, () => match.Tick >= 5, 10);
        Assert.Contains(match.TriggerRuntime.ExecutionLog, record => record.TriggerId == "story_intro");
        Assert.Contains(match.StoryDirector.ActiveSequenceIds, id => id == "intro");

        MatchTestSupport.RunUntil(match, () => match.Tick >= 730, 760);
        Assert.Contains(match.TriggerRuntime.ExecutionLog, record => record.TriggerId == "story_escalation");

        var escortMission = catalog.GetMission("earthans.02");
        Assert.Contains(escortMission.Objectives, objective =>
            objective.Kind == CampaignObjectiveKind.Escort &&
            objective.Primary &&
            objective.UnitTypeId == "earthans.augur" &&
            objective.TargetTag == "archivist_ye");
    }

    [Fact]
    public void CampaignCatalog_ProgressiveRosterRevealAuditCoversEveryCatalogEntry()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var suffixes = new[] { "00", "01", "02", "03", "04", "05a", "05a2", "05b", "05b2", "06" };
        foreach (var race in RaceOrder(library))
        {
            var missions = catalog.GetMissionsForRace(race);
            var rosters = new Dictionary<string, ScenarioRosterRestriction>(StringComparer.Ordinal);
            foreach (var mission in missions)
            {
                var scenario = library.GetScenario(mission.ScenarioId);
                var roster = scenario.PlayerSlots.First(slot => slot.Slot == 0).Roster;
                Assert.NotNull(roster);
                var suffix = mission.Id.Split('.')[1];
                rosters[suffix] = roster!;
                Assert.DoesNotContain(roster!.Units ?? Array.Empty<string>(), id => library.Catalog.GetUnit(id).RaceId != race);
            }

            var opening = rosters["00"];
            Assert.Equal(2, opening.Units!.Distinct(StringComparer.Ordinal).Count());
            Assert.Empty(opening.Buildings ?? Array.Empty<string>());
            Assert.Empty(opening.Upgrades ?? Array.Empty<string>());
            Assert.Empty(opening.Addons ?? Array.Empty<string>());
            var mainLine = new[] { "00", "01", "02", "03", "04" };
            for (var index = 1; index < mainLine.Length; index++)
            {
                AssertSuperset(rosters[mainLine[index]], rosters[mainLine[index - 1]], $"main roster {race}.{mainLine[index]}");
            }

            AssertSuperset(rosters["05a"], rosters["04"], $"{race}.05a roster");
            AssertSuperset(rosters["05b"], rosters["04"], $"{race}.05b roster");
            AssertSuperset(rosters["05a2"], rosters["05a"], $"{race}.05a2 roster");
            AssertSuperset(rosters["05b2"], rosters["05b"], $"{race}.05b2 roster");
            Assert.True(
                (rosters["05a"].Units ?? Array.Empty<string>()).Except(rosters["05b"].Units ?? Array.Empty<string>(), StringComparer.Ordinal).Any(),
                $"{race}.05a needs a unique specialty unlock over 05b");
            Assert.True(
                (rosters["05b"].Units ?? Array.Empty<string>()).Except(rosters["05a"].Units ?? Array.Empty<string>(), StringComparer.Ordinal).Any(),
                $"{race}.05b needs a unique specialty unlock over 05a");

            var fullUnits = library.Catalog.GetRace(race).UnitIds.ToHashSet(StringComparer.Ordinal);
            var fullBuildings = library.Catalog.GetBuildingsForRace(race).Select(building => building.Id)
                .ToHashSet(StringComparer.Ordinal);
            var fullUpgrades = library.Catalog.Upgrades.Values.Where(upgrade => upgrade.RaceId == race)
                .Select(upgrade => upgrade.Id).ToHashSet(StringComparer.Ordinal);
            var fullAddons = library.Catalog.Addons.Values.Where(addon => addon.RaceId == race)
                .Select(addon => addon.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var suffix in new[] { "06", "finale" })
            {
                ScenarioRosterRestriction roster;
                if (suffix == "finale")
                {
                    var finale = catalog.GetMissionsForGroup("finale").Single(mission => mission.RaceId == race);
                    roster = library.GetScenario(finale.ScenarioId).PlayerSlots.First(slot => slot.Slot == 0).Roster!;
                }
                else
                {
                    roster = rosters[suffix];
                }

                Assert.Equal(fullUnits.OrderBy(id => id), (roster.Units ?? Array.Empty<string>()).OrderBy(id => id));
                Assert.Equal(fullBuildings.OrderBy(id => id), (roster.Buildings ?? Array.Empty<string>()).OrderBy(id => id));
                Assert.Equal(fullUpgrades.OrderBy(id => id), (roster.Upgrades ?? Array.Empty<string>()).OrderBy(id => id));
                Assert.Equal(fullAddons.OrderBy(id => id), (roster.Addons ?? Array.Empty<string>()).OrderBy(id => id));
            }
        }
    }

    private static IEnumerable<string> RaceOrder(MatchLibrary library) =>
        new[] { "earthans", "choir", "rorgh", "unwritten" };

    private static void AssertSuperset(
        ScenarioRosterRestriction later,
        ScenarioRosterRestriction earlier,
        string label)
    {
        Assert.True((earlier.Units ?? Array.Empty<string>()).All(id => (later.Units ?? Array.Empty<string>()).Contains(id)),
            $"{label} lost units");
        Assert.True((earlier.Buildings ?? Array.Empty<string>()).All(id => (later.Buildings ?? Array.Empty<string>()).Contains(id)),
            $"{label} lost buildings");
        Assert.True((earlier.Upgrades ?? Array.Empty<string>()).All(id => (later.Upgrades ?? Array.Empty<string>()).Contains(id)),
            $"{label} lost upgrades");
        Assert.True((earlier.Addons ?? Array.Empty<string>()).All(id => (later.Addons ?? Array.Empty<string>()).Contains(id)),
            $"{label} lost addons");
    }

    [Fact]
    public void CampaignCatalog_CanonContinuityAndHingeEventAuditPasses()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        Assert.Equal(4, catalog.HingeEvents.Count);
        Assert.Equal(
            new[] { "ashfall_landing", "unwriting_of_platform_theta", "understory_cull", "forced_welcomes" },
            catalog.HingeEvents.Select(hinge => hinge.Id).ToArray());

        foreach (var mission in catalog.Missions)
        {
            var scenario = library.GetScenario(mission.ScenarioId);
            var story = scenario.Story!;
            Assert.NotNull(story);
            Assert.NotEmpty(story.CastList);
            Assert.All(story.CastList, member =>
            {
                Assert.False(string.IsNullOrWhiteSpace(member.DisplayName));
                Assert.False(string.IsNullOrWhiteSpace(member.PortraitId) && string.IsNullOrWhiteSpace(member.FlipbookId));
            });
            Assert.True(mission.MissionOutcomes.Any(outcome => outcome.GrantLedgerFlags is { Count: > 0 }),
                $"{mission.Id} needs at least one outcome granting Ledger flags");

            var sequenceDialogue = scenario.StorySequences
                .SelectMany(sequence => sequence.StepList)
                .Count(step => step.Kind == StorySequenceStepKind.Dialogue);
            var triggerDialogue = scenario.Triggers
                .SelectMany(trigger => trigger.TaskList)
                .Count(task => task.Kind == TriggerTaskKind.ShowDialogue);
            Assert.True(sequenceDialogue >= 8, $"{mission.Id} has only {sequenceDialogue} story dialogue beats");
            Assert.True(sequenceDialogue + triggerDialogue >= 8);
            Assert.True(scenario.StoryBarks.Count >= 2, $"{mission.Id} needs at least two reactive barks");
            Assert.True(scenario.CameraShots.Count >= 2, $"{mission.Id} needs at least two camera shots");
            Assert.Contains(scenario.CameraShots, shot =>
                shot.Mode is CameraShotMode.Spline or CameraShotMode.Establishing);
            Assert.Contains(scenario.CameraShots, shot =>
                (shot.Mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder) &&
                shot.Target is not null &&
                shot.FallbackShotId is not null);
            Assert.Contains(scenario.StorySequences.SelectMany(sequence => sequence.StepList),
                step => step.Kind == StorySequenceStepKind.UnitFace);
            Assert.Contains(scenario.StorySequences.SelectMany(sequence => sequence.StepList),
                step => step.Kind == StorySequenceStepKind.UnitAnimate);
        }

        foreach (var hinge in catalog.HingeEvents)
        {
            Assert.NotEmpty(hinge.Perspectives ?? Array.Empty<HingeEventPerspective>());
            foreach (var perspective in hinge.Perspectives!)
            {
                var mission = catalog.GetMission(perspective.MissionId);
                Assert.Equal(hinge.Id, mission.HingeEventId);
                var scenario = library.GetScenario(mission.ScenarioId);
                foreach (var anchor in hinge.SharedAnchors ?? Array.Empty<string>())
                {
                    Assert.True(
                        scenario.Props.Any(prop =>
                            prop.Id == anchor || prop.Tag == anchor || prop.Label == anchor) ||
                        scenario.Areas.Any(area => area.Id == anchor || area.Name == anchor),
                        $"Hinge {hinge.Id} anchor '{anchor}' missing from {mission.Id}");
                }
            }
        }
    }

}
