using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MapTriggerStoryTests
{
    private static MatchScenario BuildScenario(
        IEnumerable<MapTriggerDefinition> triggers,
        IEnumerable<StoryObjectiveDefinition>? objectives = null,
        IEnumerable<StorySequenceDefinition>? sequences = null,
        IEnumerable<QuietZoneDefinition>? quietZones = null,
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null)
    {
        const int width = 24;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        return new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 7f)),
                new StartLocation(1, new Vec2(21.5f, 7f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 12.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(21.5f, 12.5f), 1200)
            },
            "trigger_story",
            "Trigger Story",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: new[]
            {
                new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human,
                    Roster: new ScenarioRosterRestriction(Units: new[] { "earthans.banner_guard" })),
                new ScenarioPlayerSlotDefinition(1, "earthans", 1, ScenarioSlotController.Scripted)
            },
            preplacedUnits: preplacedUnits ?? new[]
            {
                new PreplacedUnitDefinition("actor", 0, "earthans.banner_guard", new Vec2(8f, 7f), "actor"),
                new PreplacedUnitDefinition("victim", 1, "earthans.banner_guard", new Vec2(18f, 7f), "victim")
            },
            areas: new[]
            {
                new MapAreaDefinition("look", "Look", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(12f, 7f), 2f),
                new MapAreaDefinition("bridge", "Bridge", MapAreaShape.Rect, new Vec2(14f, 5f), new Vec2(16f, 9f), Vec2.Zero, 0f)
            },
            triggers: triggers,
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            quietZones: quietZones ?? new[]
            {
                new QuietZoneDefinition("zone", "Zone", MapAreaShape.Circle, new Vec2(12f, 10f), Vec2.Zero, Vec2.Zero, 2f)
            },
            objectives: objectives,
            cameraShots: new[]
            {
                new CameraShotDefinition("shot_1", "Shot", CameraShotMode.Fixed)
            },
            storySequences: sequences);
    }

    private static MatchSimulation CreateMatch(
        MatchScenario scenario,
        CampaignDifficulty difficulty = CampaignDifficulty.Veteran)
    {
        var content = TestData.LoadMatchContent();
        return new MatchSimulation(
            content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            campaignDifficulty: difficulty);
    }

    [Fact]
    public void TriggerStoryTasks_AllNewKindsExecuteAgainstStoryObjectiveAndWorldRuntimes()
    {
        var objectives = new[]
        {
            new StoryObjectiveDefinition("base", "Base", StoryObjectiveKind.SurviveTicks, true, 999),
            new StoryObjectiveDefinition("obj_add", "Added", StoryObjectiveKind.KillEnemyUnits, false, 0, 1, Requires: new[] { "base" }),
            new StoryObjectiveDefinition("obj_done", "Done", StoryObjectiveKind.KillEnemyUnits, false, 0, 1),
            new StoryObjectiveDefinition("obj_fail", "Failed", StoryObjectiveKind.KillEnemyUnits, false, 0, 1),
            new StoryObjectiveDefinition("obj_counter", "Counter", StoryObjectiveKind.CustomCounter, false, 0, 5, VariableName: "counter_var")
        };
        var tasks = new[]
        {
            new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "extra_seq"),
            new TriggerTaskDefinition(TriggerTaskKind.PlayBark, Speaker: "Scout", Text: "Bark from the ridge!", PortraitOrFlipbookId: "portrait_scout"),
            new TriggerTaskDefinition(TriggerTaskKind.ShowDialogue, Speaker: "Ye", Text: "Dialogue line", PortraitOrFlipbookId: "portrait_ye", DurationTicks: 100),
            new TriggerTaskDefinition(TriggerTaskKind.ShowStoryChoice, Text: "Choose",
                Options: new[]
                {
                    new StoryChoiceOption("a", "A"),
                    new StoryChoiceOption("b", "B")
                }),
            new TriggerTaskDefinition(TriggerTaskKind.CameraShot, TargetId: "shot_1"),
            new TriggerTaskDefinition(TriggerTaskKind.EndCameraShot, TargetId: "shot_1"),
            new TriggerTaskDefinition(TriggerTaskKind.Letterbox, EnabledValue: true),
            new TriggerTaskDefinition(TriggerTaskKind.FadeScreen, Text: "#000000", DurationTicks: 30, EnabledValue: true),
            new TriggerTaskDefinition(TriggerTaskKind.SetHudVisible, EnabledValue: false),
            new TriggerTaskDefinition(TriggerTaskKind.PlayAudio, Text: "sfx.alert", StateToken: "sfx"),
            new TriggerTaskDefinition(TriggerTaskKind.SetMusicMood, StateToken: "battle"),
            new TriggerTaskDefinition(TriggerTaskKind.SetAtmosphere, StateToken: "heartgrove", Intensity: 0.5f, DurationTicks: 20),
            new TriggerTaskDefinition(TriggerTaskKind.SpawnVfxCue, StateToken: "burst", TargetId: "actor"),
            new TriggerTaskDefinition(TriggerTaskKind.LockInput),
            new TriggerTaskDefinition(TriggerTaskKind.UnlockInput),
            new TriggerTaskDefinition(TriggerTaskKind.AddObjective, TargetId: "obj_add"),
            new TriggerTaskDefinition(TriggerTaskKind.CompleteObjective, TargetId: "obj_done"),
            new TriggerTaskDefinition(TriggerTaskKind.FailObjective, TargetId: "obj_fail"),
            new TriggerTaskDefinition(TriggerTaskKind.UpdateObjectiveCounter, TargetId: "obj_counter", VariableOp: "add", Value: 2),
            new TriggerTaskDefinition(TriggerTaskKind.ChoreographUnits, Owner: "player", StateToken: "face", Tag: "actor", TargetPosition: new Vec2(8f, 10f)),
            new TriggerTaskDefinition(TriggerTaskKind.SetAiPaused, Owner: "enemy", EnabledValue: true),
            new TriggerTaskDefinition(TriggerTaskKind.UnlockRoster, StateToken: "units", Ids: new[] { "earthans.artisan" }, Owner: "slot:0"),
            new TriggerTaskDefinition(TriggerTaskKind.SetCampaignFlag, VariableName: "flag.trigger", VariableOp: "set", Value: 5),
            new TriggerTaskDefinition(TriggerTaskKind.ModifyTerrain, TargetAreaId: "bridge", StateToken: "deep", KillMode: "rescue"),
            new TriggerTaskDefinition(TriggerTaskKind.SetQuietZone, TargetId: "zone", StateToken: "disable"),
            new TriggerTaskDefinition(TriggerTaskKind.SpawnUnits, Owner: "player", UnitTypeId: "earthans.artisan",
                TargetPosition: new Vec2(6f, 7f), Tag: "spawned", DisplayName: "Newcomer",
                StoryRole: StoryUnitRole.Guest, FacingDeg: 90f, RevivePolicy: StoryRevivePolicy.RetreatAndRecover)
        };
        var trigger = new MapTriggerDefinition("all_tasks", "All Tasks", Tasks: tasks);
        var sequence = new StorySequenceDefinition(
            "extra_seq",
            "Extra",
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0, VariableName: "extra", Op: "set", Value: 1)
            });
        var scenario = BuildScenario(
            triggers: new[] { trigger },
            objectives: objectives,
            sequences: new[] { sequence });
        var match = CreateMatch(scenario);
        match.Step();

        var record = match.TriggerRuntime!.ExecutionLog.Single(entry => entry.TriggerId == "all_tasks");
        Assert.Equal(tasks.Length, record.TasksExecuted.Count);
        foreach (var kind in new[]
                 {
                     TriggerTaskKind.PlayStorySequence, TriggerTaskKind.ShowDialogue, TriggerTaskKind.ShowStoryChoice,
                     TriggerTaskKind.PlayBark, TriggerTaskKind.CameraShot, TriggerTaskKind.EndCameraShot,
                     TriggerTaskKind.Letterbox, TriggerTaskKind.FadeScreen, TriggerTaskKind.SetHudVisible,
                     TriggerTaskKind.PlayAudio, TriggerTaskKind.SetMusicMood, TriggerTaskKind.SetAtmosphere,
                     TriggerTaskKind.SpawnVfxCue, TriggerTaskKind.LockInput, TriggerTaskKind.UnlockInput,
                     TriggerTaskKind.AddObjective, TriggerTaskKind.CompleteObjective, TriggerTaskKind.FailObjective,
                     TriggerTaskKind.UpdateObjectiveCounter, TriggerTaskKind.ChoreographUnits,
                     TriggerTaskKind.SetAiPaused, TriggerTaskKind.UnlockRoster, TriggerTaskKind.SetCampaignFlag,
                     TriggerTaskKind.ModifyTerrain, TriggerTaskKind.SetQuietZone, TriggerTaskKind.SpawnUnits
                 })
        {
            Assert.Contains(kind.ToString(), record.TasksExecuted);
        }

        Assert.Contains("extra_seq", match.StoryDirector.ActiveSequenceIds);
        Assert.Equal("Dialogue line", match.StoryDirector.CurrentDialogue!.Text);
        Assert.NotNull(match.StoryDirector.ActiveChoice);
        Assert.False(match.StoryDirector.IsInputLocked);
        Assert.True(match.StoryDirector.LetterboxEnabled);
        Assert.False(match.StoryDirector.HudVisible);
        Assert.Equal(StoryMusicMood.Battle, match.StoryDirector.MusicMood);
        Assert.Equal("heartgrove", match.StoryDirector.AtmosphereBiome);
        Assert.Equal(0.5f, match.StoryDirector.QuietIntensity);
        Assert.True(match.StoryDirector.IsAiPaused("enemy"));
        Assert.True(match.Observe(1).AiPaused);
        Assert.True(match.StoryDirector.GetLedgerFlag("flag.trigger", out var flagValue) && flagValue == 5);
        Assert.Equal(StoryObjectiveState.Active, match.ObjectiveTracker!.GetObjectiveState("obj_add"));
        Assert.Equal(StoryObjectiveState.Completed, match.ObjectiveTracker.GetObjectiveState("obj_done"));
        Assert.Equal(StoryObjectiveState.Failed, match.ObjectiveTracker.GetObjectiveState("obj_fail"));
        Assert.Equal(2, match.ObjectiveTracker.GetProgress("obj_counter")!.Progress);
        Assert.Contains("earthans.artisan", match.GetAllowedUnits(0)!);
        Assert.Equal(TerrainKind.DeepWater, match.Grid[GridGeometry.CellOf(new Vec2(15f, 7f))]);
        Assert.False(match.DynamicWorld.GetQuietZone("zone")!.Enabled);
        var actor = match.Units.Single(unit => unit.Tag == "actor");
        Assert.Equal(90f, actor.FacingDeg, 3);
        var spawned = match.Units.Single(unit => unit.Tag == "spawned");
        Assert.Equal("Newcomer", spawned.DisplayName);
        Assert.Equal(StoryUnitRole.Guest, spawned.StoryRole);
        Assert.Equal(90f, spawned.FacingDeg);
        Assert.Equal(StoryRevivePolicy.RetreatAndRecover, spawned.RevivePolicy);
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "CameraShotStarted");
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "CameraShotEnded");
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "Fade");
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "Audio");
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "VfxCue");
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "InputLocked");
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "InputUnlocked");

        match.Step();
        Assert.Equal(1, match.StoryDirector.GetVariable("extra"));
        Assert.True(match.StoryDirector.GetSequenceFinishedCount("extra_seq") >= 1);
    }

    [Fact]
    public void TriggerStoryConditions_EvaluateAllEightNewKinds()
    {
        var objectives = new[]
        {
            new StoryObjectiveDefinition("target", "Target", StoryObjectiveKind.KillEnemyUnits, false, 0, 1),
            new StoryObjectiveDefinition("alive_obj", "Alive", StoryObjectiveKind.SurviveTicks, true, 999)
        };
        var sequence = new StorySequenceDefinition(
            "quick_seq",
            "Quick",
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0, VariableName: "seq_ran", Op: "set", Value: 1)
            });
        var triggers = new List<MapTriggerDefinition>
        {
            new("complete_objective", "Complete objective",
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.CompleteObjective, TargetId: "target") }),
            new("flag_setter", "Flag setter",
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetCampaignFlag, VariableName: "flag.cmp", VariableOp: "set", Value: 7) }),
            new("start_quick", "Start quick",
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "quick_seq") }),
            new("show_choice", "Show choice",
                Tasks: new[]
                {
                    new TriggerTaskDefinition(TriggerTaskKind.ShowStoryChoice, Text: "Choose",
                        Options: new[]
                        {
                            new StoryChoiceOption("opt", "Opt", SetVariable: new StoryVariableAssignment("choice_var", 1))
                        })
                }),
            new("open_condition_objective", "ObjectiveState",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.ObjectiveState, TargetId: "target",
                        StateToken: "completed")
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_objective", Value: 1) }),
            new("open_condition_sequence", "SequenceFinished",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.StorySequenceFinished, TargetId: "quick_seq", Count: 1)
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_sequence", Value: 1) }),
            new("open_condition_flag", "CampaignFlag",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.CampaignFlagCompare, VariableName: "flag.cmp",
                        Operator: ComparisonOperator.Equal, Value: 7)
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_flag", Value: 1) }),
            new("open_condition_difficulty", "Difficulty",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.DifficultyCompare, StateToken: "veteran",
                        Operator: ComparisonOperator.Equal)
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_difficulty", Value: 1) }),
            new("open_condition_quiet", "QuietZone",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.QuietZoneState, TargetId: "zone", StateToken: "active")
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_quiet", Value: 1) }),
            new("open_condition_health", "Health",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.UnitHealthPercentBelow, Owner: "player",
                        Amount: 20)
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_health", Value: 1) }),
            new("open_condition_dead", "Dead",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.UnitDead, Owner: "enemy", TargetId: "victim", Count: 1)
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_dead", Value: 1) }),
            new("open_condition_choice", "Choice",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.StoryChoiceSelected, VariableName: "choice_var", Value: 1)
                },
                Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "cond_choice", Value: 1) })
        };
        var scenario = BuildScenario(
            triggers: triggers,
            objectives: objectives,
            sequences: new[] { sequence });
        var match = CreateMatch(scenario, CampaignDifficulty.Veteran);
        var actor = match.Units.Single(unit => unit.Tag == "actor");
        var victim = match.Units.Single(unit => unit.Tag == "victim");
        MatchTestSupport.SetUnitHp(actor, Math.Max(1, actor.MaxHp / 10));
        match.Step();
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_objective"));
        Assert.Equal(0, match.StoryDirector.GetVariable("cond_sequence"));
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_flag"));
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_difficulty"));
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_quiet"));
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_health"));
        Assert.Equal(0, match.StoryDirector.GetVariable("cond_dead"));
        Assert.Equal(0, match.StoryDirector.GetVariable("cond_choice"));

        MatchTestSupport.SetUnitHp(victim, 0);
        MatchTestSupport.SetUnitAlive(victim, false);
        match.Submit(new ChooseStoryOptionCommand(0, "opt"));
        match.Step();
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_sequence"));
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_dead"));
        Assert.Equal(1, match.StoryDirector.GetVariable("cond_choice"));
    }

    [Fact]
    public void TriggerStoryFields_RoundTripThroughJson()
    {
        var conditions = new[]
        {
            new TriggerConditionDefinition(TriggerConditionKind.ObjectiveState, TargetId: "obj", StateToken: "completed"),
            new TriggerConditionDefinition(TriggerConditionKind.StorySequenceFinished, TargetId: "seq", Count: 2),
            new TriggerConditionDefinition(TriggerConditionKind.UnitHealthPercentBelow, Owner: "player", Amount: 40, UnitTypeId: "earthans.banner_guard"),
            new TriggerConditionDefinition(TriggerConditionKind.UnitDead, Owner: "enemy", TargetId: "boss", Count: 1),
            new TriggerConditionDefinition(TriggerConditionKind.StoryChoiceSelected, VariableName: "choice_var", Value: 1),
            new TriggerConditionDefinition(TriggerConditionKind.CampaignFlagCompare, VariableName: "flag", Operator: ComparisonOperator.Equal, Value: 3),
            new TriggerConditionDefinition(TriggerConditionKind.DifficultyCompare, StateToken: "veteran", Operator: ComparisonOperator.GreaterOrEqual),
            new TriggerConditionDefinition(TriggerConditionKind.QuietZoneState, TargetId: "zone", StateToken: "anchored")
        };
        var tasks = new[]
        {
            new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "seq"),
            new TriggerTaskDefinition(TriggerTaskKind.ShowDialogue, Speaker: "Ye", Text: "Hi", PortraitOrFlipbookId: "portrait_ye", DurationTicks: 20),
            new TriggerTaskDefinition(TriggerTaskKind.ShowStoryChoice, Text: "Choice",
                Options: new[]
                {
                    new StoryChoiceOption("a", "A", SetCampaignFlag: new StoryFlagAssignment("flag.a", 1))
                }),
            new TriggerTaskDefinition(TriggerTaskKind.PlayBark, Speaker: "Scout", Text: "Bark"),
            new TriggerTaskDefinition(TriggerTaskKind.CameraShot, TargetId: "shot"),
            new TriggerTaskDefinition(TriggerTaskKind.EndCameraShot, TargetId: "shot"),
            new TriggerTaskDefinition(TriggerTaskKind.Letterbox, EnabledValue: true),
            new TriggerTaskDefinition(TriggerTaskKind.FadeScreen, Text: "#000000", DurationTicks: 12, EnabledValue: true),
            new TriggerTaskDefinition(TriggerTaskKind.SetHudVisible, EnabledValue: false),
            new TriggerTaskDefinition(TriggerTaskKind.PlayAudio, Text: "sfx", StateToken: "sfx"),
            new TriggerTaskDefinition(TriggerTaskKind.SetMusicMood, StateToken: "battle"),
            new TriggerTaskDefinition(TriggerTaskKind.SetAtmosphere, StateToken: "heartgrove", Intensity: 0.4f, DurationTicks: 10),
            new TriggerTaskDefinition(TriggerTaskKind.SpawnVfxCue, StateToken: "beam", TargetId: "unit"),
            new TriggerTaskDefinition(TriggerTaskKind.LockInput),
            new TriggerTaskDefinition(TriggerTaskKind.UnlockInput),
            new TriggerTaskDefinition(TriggerTaskKind.AddObjective, TargetId: "obj"),
            new TriggerTaskDefinition(TriggerTaskKind.CompleteObjective, TargetId: "obj"),
            new TriggerTaskDefinition(TriggerTaskKind.FailObjective, TargetId: "obj"),
            new TriggerTaskDefinition(TriggerTaskKind.UpdateObjectiveCounter, TargetId: "obj", VariableOp: "add", Value: 2),
            new TriggerTaskDefinition(TriggerTaskKind.ChoreographUnits, StateToken: "move_path", Tag: "actor", TargetPosition: new Vec2(9f, 7f)),
            new TriggerTaskDefinition(TriggerTaskKind.SetAiPaused, Owner: "enemy", EnabledValue: true),
            new TriggerTaskDefinition(TriggerTaskKind.UnlockRoster, StateToken: "units", Ids: new[] { "earthans.artisan" }, Owner: "slot:0"),
            new TriggerTaskDefinition(TriggerTaskKind.SetCampaignFlag, VariableName: "flag", VariableOp: "add", Value: 1),
            new TriggerTaskDefinition(TriggerTaskKind.ModifyTerrain, TargetAreaId: "bridge", StateToken: "deep", KillMode: "kill"),
            new TriggerTaskDefinition(TriggerTaskKind.SetQuietZone, TargetId: "zone", StateToken: "anchor", Intensity: 0.25f),
            new TriggerTaskDefinition(TriggerTaskKind.SpawnUnits, UnitTypeId: "earthans.artisan", DisplayName: "Guest",
                StoryRole: StoryUnitRole.Guest, FacingDeg: 45f, RevivePolicy: StoryRevivePolicy.FailMission)
        };
        var scenario = BuildScenario(
            triggers: new[] { new MapTriggerDefinition("round_trip", "Round Trip", Conditions: conditions, Tasks: tasks) });
        var json = scenario.ToJson();
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_triggers_v3_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        try
        {
            var reloaded = MatchScenario.LoadFromFile(path, Path.GetTempPath());
            var trigger = reloaded.Triggers.Single();
            Assert.Equal(conditions.Length, trigger.ConditionList.Count);
            Assert.Equal("completed", trigger.ConditionList[0].StateToken);
            Assert.Equal(TriggerConditionKind.DifficultyCompare, trigger.ConditionList[6].Kind);
            Assert.Equal("veteran", trigger.ConditionList[6].StateToken);
            Assert.Equal(tasks.Length, trigger.TaskList.Count);
            Assert.Equal("seq", trigger.TaskList[0].TargetId);
            Assert.Single(trigger.TaskList[2].Options!);
            Assert.Equal("battle", trigger.TaskList[10].StateToken);
            Assert.Equal(0.4f, trigger.TaskList[11].Intensity);
            Assert.Equal(new[] { "earthans.artisan" }, trigger.TaskList[21].Ids!);
            var spawn = trigger.TaskList[^1];
            Assert.Equal("Guest", spawn.DisplayName);
            Assert.Equal(StoryUnitRole.Guest, spawn.StoryRole);
            Assert.Equal(45f, spawn.FacingDeg);
            Assert.Equal(StoryRevivePolicy.FailMission, spawn.RevivePolicy);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
