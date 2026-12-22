using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class CampaignTests
{
    [Fact]
    public void CampaignCatalog_DefinesFullReleaseAArcsAndFinaleOnValidV3Scenarios()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);

        Assert.Equal(44, catalog.Missions.Count);
        Assert.Equal(44, catalog.Missions.Select(mission => mission.Id).Distinct().Count());
        Assert.Equal(44, catalog.Missions.Select(mission => mission.ScenarioId).Distinct().Count());
        Assert.Equal(5, catalog.GroupIds.Count);
        Assert.Equal(4, catalog.GetMissionsForGroup("finale").Count);
        foreach (var race in library.Catalog.Races.Keys)
        {
            var missions = catalog.GetMissionsForRace(race);
            Assert.Equal(10, missions.Count);
            Assert.Equal(
                new[] { "00", "01", "02", "03", "04", "05a", "05a2", "05b", "05b2", "06" },
                missions.Select(mission => mission.Id.Split('.')[1]).ToArray());
            Assert.All(missions, mission => Assert.Contains(mission.Objectives, objective => objective.Primary));
            Assert.All(missions, mission => Assert.True(library.GetScenario(mission.ScenarioId).MaxPlayers >= 2));
            Assert.All(missions, mission => Assert.StartsWith("campaign_", mission.ScenarioId));
            Assert.All(missions, mission => Assert.NotEmpty(mission.PlayerStartingUnits ?? Array.Empty<string>()));
            Assert.All(missions, mission => Assert.NotEmpty(mission.EnemyStartingUnits ?? Array.Empty<string>()));
            Assert.All(missions, mission =>
            {
                var scenario = library.GetScenario(mission.ScenarioId);
                Assert.Equal(3, scenario.FormatVersion);
                Assert.NotNull(scenario.Story);
                Assert.NotEmpty(scenario.Objectives);
                Assert.NotEmpty(scenario.Triggers);
                Assert.NotEmpty(scenario.StorySequences);
                Assert.NotEmpty(scenario.CameraShots);
                Assert.NotEmpty(scenario.StoryBarks);
                Assert.NotNull(scenario.PlayerSlots.First(slot => slot.Slot == 0).Roster);
            });
        }

        var finaleMissions = catalog.GetMissionsForGroup("finale");
        Assert.Equal(
            new[] { "finale.00", "finale.01", "finale.02", "finale.03" },
            finaleMissions.Select(mission => mission.Id).ToArray());
        Assert.Equal(
            new[] { "earthans.06", "choir.06", "rorgh.06", "unwritten.06" },
            finaleMissions[0].RequiredMissionIds.ToArray());
        Assert.Equal(new[] { "finale.00" }, finaleMissions[1].RequiredMissionIds.ToArray());
        Assert.Equal(new[] { "finale.01" }, finaleMissions[2].RequiredMissionIds.ToArray());
        Assert.Equal(new[] { "finale.02" }, finaleMissions[3].RequiredMissionIds.ToArray());
        Assert.Equal("rorgh", finaleMissions[0].RaceId);
        Assert.Equal("earthans", finaleMissions[1].RaceId);
        Assert.Equal("choir", finaleMissions[2].RaceId);
        Assert.Equal("unwritten", finaleMissions[3].RaceId);
        Assert.All(finaleMissions, mission => Assert.NotEmpty(mission.AlliedAi ?? Array.Empty<string>()));
        Assert.All(finaleMissions, mission => Assert.StartsWith("campaign_finale_", mission.ScenarioId));
        Assert.All(finaleMissions, mission => Assert.NotEmpty(mission.MissionOutcomes));
    }

    [Fact]
    public void CampaignCatalog_UsesBespokeUniqueV3ScenarioMaps()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var layouts = new HashSet<string>(StringComparer.Ordinal);
        var sizes = new HashSet<(int Width, int Height)>();
        foreach (var mission in catalog.Missions)
        {
            var scenario = library.GetScenario(mission.ScenarioId);
            Assert.True(scenario.Grid.Width >= 28 && scenario.Grid.Height >= 18);
            sizes.Add((scenario.Grid.Width, scenario.Grid.Height));
            var builder = new System.Text.StringBuilder(scenario.Grid.Width * scenario.Grid.Height * 2);
            builder.Append(scenario.Grid.Width).Append('x').Append(scenario.Grid.Height).Append(':');
            for (var y = 0; y < scenario.Grid.Height; y++)
            {
                for (var x = 0; x < scenario.Grid.Width; x++)
                {
                    builder.Append((int)scenario.Grid[x, y]);
                    builder.Append((int)MathF.Round(scenario.Grid.GetElevation(x, y)));
                    builder.Append(scenario.Grid.IsRamp(x, y) ? 'r' : '.');
                }
            }

            Assert.True(layouts.Add(builder.ToString()), $"Duplicate campaign terrain layout for {mission.Id}.");
        }

        Assert.Equal(44, layouts.Count);
        Assert.True(sizes.Count >= 20, $"Expected bespoke campaign map sizes, found {sizes.Count} distinct sizes.");
        Assert.DoesNotContain((34, 18), sizes);
    }

    [Fact]
    public void CampaignCatalog_DefinesBranchingOutcomeGraphAndFinaleChain()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        foreach (var race in library.Catalog.Races.Keys)
        {
            var missions = catalog.GetMissionsForRace(race);
            var branchPoint = missions.Single(mission => mission.Id == $"{race}.04");
            Assert.Equal(2, branchPoint.MissionOutcomes.Count);
            Assert.Equal($"{race}.05a", branchPoint.MissionOutcomes[0].NextMissionId);
            Assert.Equal($"{race}.05b", branchPoint.MissionOutcomes[1].NextMissionId);
            Assert.NotEmpty(branchPoint.MissionOutcomes[0].RequiresObjectiveIds);
            Assert.Empty(branchPoint.MissionOutcomes[1].RequiresObjectiveIds);

            foreach (var (branchSuffix, deepSuffix) in new[] { ("05a", "05a2"), ("05b", "05b2") })
            {
                var branchMission = catalog.GetMission($"{race}.{branchSuffix}");
                var deepMission = catalog.GetMission($"{race}.{deepSuffix}");
                Assert.True(branchMission.MissionOutcomes.Count >= 1);
                Assert.All(branchMission.MissionOutcomes, outcome =>
                    Assert.Equal($"{race}.{deepSuffix}", outcome.NextMissionId));
                Assert.NotEmpty(branchMission.MissionOutcomes[0].RequiresObjectiveIds);
                Assert.Empty(branchMission.MissionOutcomes[^1].RequiresObjectiveIds);
                Assert.True(deepMission.MissionOutcomes.Count >= 1);
                Assert.All(deepMission.MissionOutcomes, outcome =>
                    Assert.Equal($"{race}.06", outcome.NextMissionId));
                Assert.NotEmpty(deepMission.MissionOutcomes[0].RequiresObjectiveIds);
                Assert.Empty(deepMission.MissionOutcomes[^1].RequiresObjectiveIds);
            }

            var ending = catalog.GetMission($"{race}.06");
            Assert.Equal(2, ending.MissionOutcomes.Count);
            Assert.All(ending.MissionOutcomes, outcome => Assert.Null(outcome.NextMissionId));
            Assert.NotEmpty(ending.MissionOutcomes[0].RequiresObjectiveIds);
            Assert.Empty(ending.MissionOutcomes[1].RequiresObjectiveIds);
        }

        var finale = catalog.GetMissionsForGroup("finale");
        Assert.Equal(2, finale[0].MissionOutcomes.Count);
        Assert.All(finale[0].MissionOutcomes, outcome => Assert.Equal("finale.01", outcome.NextMissionId));
        Assert.Equal(2, finale[1].MissionOutcomes.Count);
        Assert.All(finale[1].MissionOutcomes, outcome => Assert.Equal("finale.02", outcome.NextMissionId));
        Assert.Equal(2, finale[2].MissionOutcomes.Count);
        Assert.All(finale[2].MissionOutcomes, outcome => Assert.Equal("finale.03", outcome.NextMissionId));
        Assert.Equal(3, finale[3].MissionOutcomes.Count);
        Assert.Equal(
            new[] { "fifth_register", "unfinished_accord", "costly_dawn" },
            finale[3].MissionOutcomes.Select(outcome => outcome.Id).ToArray());
        Assert.All(finale[3].MissionOutcomes, outcome => Assert.Null(outcome.NextMissionId));
        Assert.NotEmpty(finale[3].MissionOutcomes[0].RequiresObjectiveIds);
        Assert.NotEmpty(finale[3].MissionOutcomes[1].RequiresObjectiveIds);
        Assert.Empty(finale[3].MissionOutcomes[2].RequiresObjectiveIds);
        Assert.All(catalog.Missions.SelectMany(mission => mission.MissionOutcomes), outcome =>
            Assert.NotNull(outcome.GrantLedgerFlags));
    }

    [Fact]
    public void CampaignMissionState_SurviveObjectiveAndDialogueAdvance()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = new CampaignMissionDefinition(
            "test.survive",
            "earthans",
            "Survive Test",
            "custom",
            "choir",
            1,
            "easy",
            "Survive.",
            new[]
            {
                new CampaignObjectiveDefinition("primary", "Survive 40 ticks", CampaignObjectiveKind.SurviveTicks, 40, true)
            },
            new[]
            {
                new CampaignDialogueLine(0, "Speaker A", "Opening line."),
                new CampaignDialogueLine(30, "Speaker B", "Late line.")
            });
        var state = new CampaignMissionState(mission, match);

        Assert.False(state.IsVictory);
        Assert.Equal("Opening line.", state.CurrentDialogue?.Text);
        for (var i = 0; i < 39; i++)
        {
            match.Step();
            state.Update();
        }

        Assert.False(state.IsVictory);
        match.Step();
        state.Update();
        Assert.True(state.IsVictory);
        Assert.True(state.IsDecided);
        Assert.Equal("Late line.", state.CurrentDialogue?.Text);
        Assert.True(state.Objectives.Single().Completed);
    }

    [Fact]
    public void CampaignMissionState_DestroyHeadquartersObjectiveCompletesWithMatchVictory()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = new CampaignMissionDefinition(
            "test.destroy",
            "earthans",
            "Destroy Test",
            "custom",
            "choir",
            1,
            "easy",
            "Destroy the enemy headquarters.",
            new[]
            {
                new CampaignObjectiveDefinition("primary", "Destroy enemy HQ", CampaignObjectiveKind.DestroyEnemyHeadquarters, 0, true)
            },
            Array.Empty<CampaignDialogueLine>());
        var state = new CampaignMissionState(mission, match);
        var enemyHq = MatchTestSupport.Hq(match, 1);
        var attackers = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();
        match.Submit(new AttackCommand(0, attackers, enemyHq.Id));
        match.Step();

        for (var i = 0; i < 3000 && !state.IsDecided; i++)
        {
            match.Step();
            state.Update();
        }

        Assert.True(state.IsVictory);
        Assert.Equal(MatchOutcome.Winner, match.Outcome);
        Assert.Equal(0, match.WinnerId);
        Assert.Equal(0, match.RejectedCommands);
    }

    [Fact]
    public void CampaignMission_StartingForcesAndStoryTriggersApply()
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
        Assert.Equal(mission.PlayerStartingLoam, match.Players[0].Loam);
        Assert.Equal(mission.PlayerStartingLumen, match.Players[0].Lumen);
        Assert.Equal(
            6 + mission.PlayerStartingUnits!.Count + scenario.PreplacedUnits.Count(unit => unit.OwnerSlot == 0),
            match.Units.Count(unit => unit.OwnerId == 0 && !unit.IsEcho));
        Assert.Equal(
            6 + mission.EnemyStartingUnits!.Count + scenario.PreplacedUnits.Count(unit => unit.OwnerSlot == 1),
            match.Units.Count(unit => unit.OwnerId == 1 && !unit.IsEcho));
        Assert.Contains(match.Units, unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard");
        Assert.Contains(match.Units, unit => unit.OwnerId == 1 && unit.TypeId == "choir.wolfpack");

        var state = new CampaignMissionState(mission, match);
        Assert.True(state.UsesSharedStoryTracker);
        Assert.NotNull(match.StoryDirector);
        Assert.NotNull(match.ObjectiveTracker);
        Assert.Equal(scenario.Objectives.Count, state.Objectives.Count);

        MatchTestSupport.RunUntil(match, () => match.Tick >= 130, 150);
        Assert.NotEmpty(match.StoryDirector.DialogueHistory);
        Assert.Contains(match.TriggerRuntime!.ExecutionLog, record => record.TriggerId == "story_intro");
        Assert.Contains(state.Objectives, progress => progress.Definition.Kind == CampaignObjectiveKind.ProduceEntity);

        MatchTestSupport.RunUntil(match, () => match.Tick >= 730, 760);
        Assert.Contains(match.TriggerRuntime.ExecutionLog, record => record.TriggerId == "story_escalation");
    }

    [Fact]
    public void CampaignProgress_SavesLoadsAndUnlocksSequentially()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_campaign_progress_{Guid.NewGuid():N}.json");
        try
        {
            var progress = new CampaignProgress();
            Assert.True(progress.IsUnlocked(catalog, "earthans.00"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.01"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.02"));
            Assert.True(progress.IsUnlocked(catalog, "choir.00"));
            Assert.Equal("earthans.01", progress.GetNextMissionId(catalog, "earthans.00"));

            progress.MarkCompleted("earthans.00");
            Assert.True(progress.IsUnlocked(catalog, "earthans.01"));
            progress.MarkCompleted("earthans.01");
            progress.LastSelectedMissionId = "earthans.02";
            Assert.True(progress.IsUnlocked(catalog, "earthans.02"));
            CampaignProgressStore.Save(path, progress);

            var loaded = CampaignProgressStore.Load(path);
            Assert.True(loaded.IsCompleted("earthans.01"));
            Assert.False(loaded.IsCompleted("earthans.02"));
            Assert.Equal("earthans.02", loaded.LastSelectedMissionId);
            Assert.True(loaded.IsUnlocked(catalog, "earthans.02"));
            Assert.False(loaded.IsUnlocked(catalog, "choir.02"));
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
    public void CampaignProgress_ResolvesBranchOutcomesPersistsAndUnlocksFinale()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_campaign_branches_{Guid.NewGuid():N}.json");
        try
        {
            var progress = new CampaignProgress();
            Assert.True(progress.IsUnlocked(catalog, "earthans.00"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.04"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.05a"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.05b"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.06"));
            Assert.False(progress.IsUnlocked(catalog, "finale.00"));

            foreach (var missionId in new[] { "earthans.00", "earthans.01", "earthans.02", "earthans.03" })
            {
                progress.MarkCompleted(missionId);
            }

            Assert.True(progress.IsUnlocked(catalog, "earthans.04"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.05a"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.05b"));

            progress.MarkCompleted("earthans.04");
            progress.RecordOutcome("earthans.04", "open_sanctuary");
            Assert.Equal("earthans.05a", progress.GetNextMissionId(catalog, "earthans.04"));
            Assert.True(progress.IsUnlocked(catalog, "earthans.05a"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.05b"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.06"));

            progress.MarkCompleted("earthans.05a");
            progress.RecordOutcome("earthans.05a", "open_gate_complete");
            Assert.Equal("earthans.05a2", progress.GetNextMissionId(catalog, "earthans.05a"));
            Assert.True(progress.IsUnlocked(catalog, "earthans.05a2"));
            Assert.False(progress.IsUnlocked(catalog, "earthans.06"));
            progress.MarkCompleted("earthans.05a2");
            progress.RecordOutcome("earthans.05a2", "long_table_kept");
            Assert.Equal("earthans.06", progress.GetNextMissionId(catalog, "earthans.05a2"));
            Assert.True(progress.IsUnlocked(catalog, "earthans.06"));

            progress.MarkCompleted("earthans.06");
            progress.RecordOutcome("earthans.06", "sanctuary_restored");
            Assert.Null(progress.GetNextMissionId(catalog, "earthans.06"));

            CampaignProgressStore.Save(path, progress);
            var loaded = CampaignProgressStore.Load(path);
            Assert.Equal("open_sanctuary", loaded.GetOutcome("earthans.04"));
            Assert.Equal("open_gate_complete", loaded.GetOutcome("earthans.05a"));
            Assert.Equal("sanctuary_restored", loaded.GetOutcome("earthans.06"));
            Assert.True(loaded.IsUnlocked(catalog, "earthans.06"));
            Assert.False(loaded.IsUnlocked(catalog, "choir.02"));

            foreach (var race in library.Catalog.Races.Keys)
            {
                foreach (var suffix in new[] { "00", "01", "02", "03", "04", "05a", "05a2", "06" })
                {
                    loaded.MarkCompleted($"{race}.{suffix}");
                }
            }

            Assert.True(loaded.IsUnlocked(catalog, "finale.00"));
            Assert.False(loaded.IsUnlocked(catalog, "finale.01"));
            Assert.False(loaded.IsUnlocked(catalog, "finale.02"));
            loaded.MarkCompleted("finale.00");
            loaded.RecordOutcome("finale.00", "refusal_honored");
            Assert.True(loaded.IsUnlocked(catalog, "finale.01"));
            Assert.Equal("finale.01", loaded.GetNextMissionId(catalog, "finale.00"));
            loaded.MarkCompleted("finale.01");
            loaded.RecordOutcome("finale.01", "registers_aligned");
            Assert.True(loaded.IsUnlocked(catalog, "finale.02"));
            Assert.Equal("finale.02", loaded.GetNextMissionId(catalog, "finale.01"));
            loaded.MarkCompleted("finale.02");
            loaded.RecordOutcome("finale.02", "page_aligned");
            Assert.True(loaded.IsUnlocked(catalog, "finale.03"));
            loaded.MarkCompleted("finale.03");
            loaded.RecordOutcome("finale.03", "fifth_register");
            Assert.Null(loaded.GetNextMissionId(catalog, "finale.03"));

            var alternate = new CampaignProgress();
            foreach (var missionId in new[] { "earthans.00", "earthans.01", "earthans.02", "earthans.03" })
            {
                alternate.MarkCompleted(missionId);
            }

            alternate.MarkCompleted("earthans.04");
            alternate.RecordOutcome("earthans.04", "protectorate_line");
            Assert.Equal("earthans.05b", alternate.GetNextMissionId(catalog, "earthans.04"));
            Assert.True(alternate.IsUnlocked(catalog, "earthans.05b"));
            Assert.False(alternate.IsUnlocked(catalog, "earthans.05a"));
            alternate.MarkCompleted("earthans.05b");
            alternate.RecordOutcome("earthans.05b", "protectorate_complete");
            Assert.Equal("earthans.05b2", alternate.GetNextMissionId(catalog, "earthans.05b"));
            Assert.True(alternate.IsUnlocked(catalog, "earthans.05b2"));
            Assert.False(alternate.IsUnlocked(catalog, "earthans.06"));
            alternate.MarkCompleted("earthans.05b2");
            alternate.RecordOutcome("earthans.05b2", "walled_road_complete");
            Assert.True(alternate.IsUnlocked(catalog, "earthans.06"));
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
    public void CampaignMissionState_KillEnemyUnitsObjectiveCompletes()
    {
        var match = MatchTestSupport.CreateSmallMatch();
        var mission = new CampaignMissionDefinition(
            "test.kill",
            "earthans",
            "Kill Test",
            "custom",
            "choir",
            1,
            "easy",
            "Kill one enemy unit.",
            new[]
            {
                new CampaignObjectiveDefinition(
                    "primary",
                    "Kill 1 enemy unit",
                    CampaignObjectiveKind.KillEnemyUnits,
                    0,
                    true,
                    1)
            },
            Array.Empty<CampaignDialogueLine>());
        var state = new CampaignMissionState(mission, match);
        var enemyWorker = match.Units.First(unit => unit.OwnerId == 1);
        var attackers = match.Units.Where(unit => unit.OwnerId == 0).Select(unit => unit.Id).ToArray();
        match.Submit(new AttackCommand(0, attackers, enemyWorker.Id));
        match.Step();
        for (var i = 0; i < 600 && !state.IsDecided; i++)
        {
            match.Step();
            state.Update();
        }

        Assert.True(state.IsVictory);
        Assert.True(state.Objectives.Single().Completed);
    }
}
