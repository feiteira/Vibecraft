using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Saves;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class StoryDirectorTests
{
    private static MatchScenario BuildScenario(
        IReadOnlyList<StorySequenceDefinition>? sequences = null,
        IReadOnlyList<StoryBarkDefinition>? barks = null,
        IReadOnlyList<StoryObjectiveDefinition>? objectives = null,
        IReadOnlyList<QuietZoneDefinition>? quietZones = null,
        IReadOnlyList<PreplacedUnitDefinition>? preplacedUnits = null,
        IReadOnlyList<MapAreaDefinition>? areas = null,
        IReadOnlyList<MapTriggerDefinition>? triggers = null,
        IReadOnlyList<CameraShotDefinition>? cameraShots = null,
        ScenarioRosterRestriction? roster = null,
        StoryMissionDefinition? story = null,
        string id = "story_test")
    {
        const int width = 24;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var starts = new[]
        {
            new StartLocation(0, new Vec2(2.5f, 7f)),
            new StartLocation(1, new Vec2(21.5f, 7f))
        };
        var nodes = new[]
        {
            new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
            new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 12.5f), 1200),
            new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900),
            new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(21.5f, 12.5f), 1200)
        };
        var slots = new[]
        {
            new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human, Roster: roster),
            new ScenarioPlayerSlotDefinition(1, "earthans", 1, ScenarioSlotController.Scripted)
        };
        return new MatchScenario(
            grid,
            starts,
            nodes,
            id,
            "Story Test",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: slots,
            preplacedUnits: preplacedUnits,
            areas: areas,
            triggers: triggers,
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            story: story,
            quietZones: quietZones,
            objectives: objectives,
            cameraShots: cameraShots,
            storySequences: sequences,
            storyBarks: barks);
    }

    private static MatchSimulation CreateMatch(
        MatchScenario scenario,
        CampaignDifficulty difficulty = CampaignDifficulty.Standard,
        CampaignDoctrineModifierSet? doctrines = null)
    {
        var content = TestData.LoadMatchContent();
        return new MatchSimulation(
            content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            campaignDifficulty: difficulty,
            doctrines: doctrines);
    }

    [Fact]
    public void DualClock_HoldSimulationFreezesGameplayWhileStoryAndInputAdvance()
    {
        var sequence = new StorySequenceDefinition(
            "cutscene",
            "Cutscene",
            Skippable: true,
            LockInput: true,
            HoldSimulation: true,
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "Ye", Text: "Line one", DurationTicks: 4),
                new StorySequenceStepDefinition(StorySequenceStepKind.Wait, 3, DurationTicks: 1),
                new StorySequenceStepDefinition(StorySequenceStepKind.Hud, 3, Enabled: false)
            });
        var scenario = BuildScenario(
            sequences: new[] { sequence },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("hero", 0, "earthans.banner_guard", new Vec2(8f, 7f), "hero")
            });
        var match = CreateMatch(scenario);
        match.StoryDirector.StartSequence("cutscene");
        match.Step();

        Assert.True(match.StoryDirector.IsSimulationHeld);
        Assert.True(match.StoryDirector.IsInputLocked);
        Assert.Equal(0, match.Tick);
        Assert.Equal(1, match.StoryTick);
        Assert.NotNull(match.StoryDirector.CurrentDialogue);
        var hero = match.Units.Single(unit => unit.Tag == "hero");
        match.Submit(new MoveUnitsCommand(0, new[] { hero.Id }, new Vec2(18f, 7f)));
        match.Step();
        Assert.Equal(0, match.Tick);
        Assert.Equal(2, match.StoryTick);
        Assert.Equal(1, match.RejectedCommands);
        Assert.Equal("input locked", match.LastRejectedCommandDetail);
        Assert.Equal(new Vec2(8f, 7f), hero.Body.Position);

        match.Submit(new AdvanceStoryCommand(0));
        match.Step();
        Assert.Equal(0, match.Tick);
        Assert.Equal(3, match.StoryTick);
        Assert.Equal(1, match.RejectedCommands);
        Assert.Null(match.StoryDirector.CurrentDialogue);

        for (var i = 0; i < 6; i++)
        {
            match.Step();
        }

        Assert.False(match.StoryDirector.IsSimulationHeld);
        Assert.True(match.Tick > 0);
        Assert.True(match.StoryTick > match.Tick);
    }

    [Fact]
    public void ConditionalSteps_EvaluateVariablesAndDifficulty()
    {
        var sequence = new StorySequenceDefinition(
            "conditional",
            "Conditional",
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0,
                    VariableName: "a", Op: "set", Value: 1),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0,
                    VariableName: "b", Op: "set", Value: 5,
                    Condition: new StoryStepCondition(StoryStepConditionKind.IfVariable, VariableName: "a", Value: 1)),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0,
                    Condition: new StoryStepCondition(StoryStepConditionKind.IfVariable, VariableName: "a", Value: 2),
                    VariableName: "b", Op: "set", Value: 9),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0,
                    Condition: new StoryStepCondition(StoryStepConditionKind.IfDifficulty, Difficulty: CampaignDifficulty.Veteran),
                    VariableName: "difficulty_mark", Op: "set", Value: 7)
            });
        var match = CreateMatch(BuildScenario(sequences: new[] { sequence }), CampaignDifficulty.Veteran);
        match.StoryDirector.StartSequence("conditional");
        match.Step();
        Assert.Equal(1, match.StoryDirector.GetVariable("a"));
        Assert.Equal(5, match.StoryDirector.GetVariable("b"));
        Assert.Equal(7, match.StoryDirector.GetVariable("difficulty_mark"));
    }

    [Fact]
    public void StructuredChoices_CommitOptionAssignmentsAndJump()
    {
        var sequences = new[]
        {
            new StorySequenceDefinition(
                "choice_seq",
                "Choice",
                LockInput: true,
                Steps: new[]
                {
                    new StorySequenceStepDefinition(StorySequenceStepKind.Choice, 0, Text: "Pick a path",
                        Options: new[]
                        {
                            new StoryChoiceOption("a", "Path A",
                                SetVariable: new StoryVariableAssignment("path", 1),
                                SetCampaignFlag: new StoryFlagAssignment("chose.a", 1),
                                JumpToSequenceId: "after"),
                            new StoryChoiceOption("b", "Path B",
                                SetVariable: new StoryVariableAssignment("path", 2))
                        })
                }),
            new StorySequenceDefinition(
                "after",
                "After",
                Steps: new[]
                {
                    new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0,
                        VariableName: "jumped", Op: "set", Value: 1)
                })
        };
        var match = CreateMatch(BuildScenario(sequences: sequences));
        match.StoryDirector.StartSequence("choice_seq");
        match.Step();
        Assert.NotNull(match.StoryDirector.ActiveChoice);
        Assert.Equal(2, match.StoryDirector.ActiveChoice!.Options.Count);
        Assert.True(match.StoryDirector.IsInputLocked);

        match.Submit(new ChooseStoryOptionCommand(0, "a"));
        match.Step();
        Assert.Null(match.StoryDirector.ActiveChoice);
        Assert.Equal(1, match.StoryDirector.GetVariable("path"));
        Assert.True(match.StoryDirector.GetLedgerFlag("chose.a", out var flagValue) && flagValue == 1);
        Assert.Equal(0, match.RejectedCommands);
        Assert.Contains("after", match.StoryDirector.ActiveSequenceIds);
        match.Step();
        Assert.Equal(1, match.StoryDirector.GetVariable("jumped"));
    }

    [Fact]
    public void DialogueQueue_IsFifoAndBarksRespectSpacingAndYieldToPrimaryDialogue()
    {
        var sequence = new StorySequenceDefinition(
            "lines",
            "Lines",
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "A", Text: "First", DurationTicks: 3),
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "B", Text: "Second", DurationTicks: 3)
            });
        var barks = new[]
        {
            new StoryBarkDefinition("bark_a", StoryBarkEventKind.HeroLowHp, "Scout", "Bark one", DurationTicks: 20, CooldownTicks: 100, MaxPlays: 5),
            new StoryBarkDefinition("bark_b", StoryBarkEventKind.QuietSurge, "Scout", "Bark two", DurationTicks: 20, CooldownTicks: 100, MaxPlays: 5)
        };
        var match = CreateMatch(BuildScenario(sequences: new[] { sequence }, barks: barks));
        match.StoryDirector.StartSequence("lines");
        match.Step();
        Assert.Equal("First", match.StoryDirector.CurrentDialogue!.Text);
        Assert.Equal(1, match.StoryDirector.DialogueQueueCount);
        Assert.False(match.StoryDirector.PlayBark("bark_a"));
        match.Submit(new AdvanceStoryCommand(0));
        match.Step();
        Assert.Equal("Second", match.StoryDirector.CurrentDialogue!.Text);
        match.Submit(new AdvanceStoryCommand(0));
        match.Step();
        Assert.Null(match.StoryDirector.CurrentDialogue);
        Assert.True(match.StoryDirector.PlayBark("bark_a"));
        Assert.False(match.StoryDirector.PlayBark("bark_b"));
        for (var i = 0; i < 180; i++)
        {
            match.Step();
        }

        Assert.True(match.StoryDirector.PlayBark("bark_b"));
        Assert.Contains(match.StoryDirector.BarkLog, bark => bark.BarkId == "bark_a");
        Assert.Contains(match.StoryDirector.BarkLog, bark => bark.BarkId == "bark_b");
    }

    [Fact]
    public void ActorChoreography_AppliesOverridesAndReleasesAtSequenceEnd()
    {
        var sequence = new StorySequenceDefinition(
            "choreo",
            "Choreography",
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitFace, 0, TargetTag: "hero", LookAtPoint: new Vec2(18f, 7f)),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitAnimate, 0, TargetTag: "hero", Clip: StoryAnimationClip.Attack),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitMovePath, 0, TargetTag: "hero", Path: new[] { new Vec2(9f, 7f), new Vec2(10f, 7f) }),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetUnitInvulnerable, 0, TargetTag: "hero", Invulnerable: true),
                new StorySequenceStepDefinition(StorySequenceStepKind.TransferOwnership, 0, TargetTag: "hero", Owner: "slot:1"),
                new StorySequenceStepDefinition(StorySequenceStepKind.Wait, 50, DurationTicks: 1)
            });
        var scenario = BuildScenario(
            sequences: new[] { sequence },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("hero", 0, "earthans.banner_guard", new Vec2(8f, 7f), "hero")
            });
        var match = CreateMatch(scenario);
        var hero = match.Units.Single(unit => unit.Tag == "hero");
        match.StoryDirector.StartSequence("choreo");
        match.Step();

        Assert.Equal(0f, hero.FacingDeg, 3);
        Assert.Equal(StoryAnimationClip.Attack, hero.ForcedClip);
        Assert.NotNull(match.StoryDirector.GetActorOverride(hero.Id));
        Assert.Equal(2, match.StoryDirector.GetActorOverride(hero.Id)!.Waypoints!.Count);
        Assert.True(match.StoryDirector.IsUnitInvulnerable(hero.Id));
        Assert.True(match.IsUnitInvulnerable(hero));
        Assert.Equal(1, hero.OwnerId);

        for (var i = 0; i < 60; i++)
        {
            match.Step();
        }

        Assert.Empty(match.StoryDirector.ActorOverrides);
        Assert.False(match.StoryDirector.IsUnitInvulnerable(hero.Id));
        Assert.Equal(1, hero.OwnerId);
    }

    [Fact]
    public void SkipSequence_FastForwardsLogicCommitsChoreographyAndResetsPresentation()
    {
        var after = new StorySequenceDefinition(
            "after",
            "After",
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0, VariableName: "jumped", Op: "set", Value: 1)
            });
        var cut = new StorySequenceDefinition(
            "cut",
            "Cutscene",
            Skippable: true,
            LockInput: true,
            HoldSimulation: true,
            PauseAi: true,
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 5, Speaker: "Ye", Text: "Skippable line"),
                new StorySequenceStepDefinition(StorySequenceStepKind.CameraShot, 5, ShotId: "shot"),
                new StorySequenceStepDefinition(StorySequenceStepKind.Letterbox, 5, Enabled: true),
                new StorySequenceStepDefinition(StorySequenceStepKind.Hud, 5, Enabled: false),
                new StorySequenceStepDefinition(StorySequenceStepKind.Choice, 5, Text: "Default?",
                    Options: new[]
                    {
                        new StoryChoiceOption("default", "Default",
                            SetVariable: new StoryVariableAssignment("choice_value", 1),
                            SetCampaignFlag: new StoryFlagAssignment("flag.default", 1),
                            JumpToSequenceId: "after"),
                        new StoryChoiceOption("other", "Other",
                            SetVariable: new StoryVariableAssignment("choice_value", 2))
                    }),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitFace, 5, TargetTag: "hero", LookAtPoint: new Vec2(22f, 7f)),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitMovePath, 5, TargetTag: "hero", Path: new[] { new Vec2(10f, 7f) }),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetUnitInvulnerable, 5, TargetTag: "hero", Invulnerable: true),
                new StorySequenceStepDefinition(StorySequenceStepKind.TransferOwnership, 5, TargetTag: "hero", Owner: "slot:1"),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetAiPaused, 5, Owner: "all", Paused: true),
                new StorySequenceStepDefinition(StorySequenceStepKind.ObjectiveAdd, 5, ObjectiveId: "obj_add"),
                new StorySequenceStepDefinition(StorySequenceStepKind.ObjectiveComplete, 5, ObjectiveId: "obj_done"),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 5, VariableName: "story_var", Op: "set", Value: 4),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetCampaignFlag, 5, FlagName: "flag.story", Value: 3),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnlockRoster, 5, RosterKind: "units", RosterIds: new[] { "earthans.artisan" }, Owner: "slot:0"),
                new StorySequenceStepDefinition(StorySequenceStepKind.ModifyTerrain, 5, AreaId: "bridge", TerrainKind: TerrainKind.DeepWater),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetQuietZone, 5, QuietZoneId: "zone", Action: "disable"),
                new StorySequenceStepDefinition(StorySequenceStepKind.Wait, 200, DurationTicks: 1)
            });
        var scenario = BuildScenario(
            sequences: new[] { cut, after },
            objectives: new[]
            {
                new StoryObjectiveDefinition("obj_add", "Add", StoryObjectiveKind.SurviveTicks, true, 999),
                new StoryObjectiveDefinition("obj_done", "Done", StoryObjectiveKind.KillEnemyUnits, false, 0, 1)
            },
            quietZones: new[]
            {
                new QuietZoneDefinition("zone", "Zone", MapAreaShape.Circle, new Vec2(12f, 7f), Vec2.Zero, Vec2.Zero, 2f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("hero", 0, "earthans.banner_guard", new Vec2(8f, 7f), "hero"),
                new PreplacedUnitDefinition("enemy", 1, "earthans.banner_guard", new Vec2(20f, 7f), "enemy")
            },
            areas: new[]
            {
                new MapAreaDefinition("bridge", "Bridge", MapAreaShape.Rect, new Vec2(16f, 5f), new Vec2(18f, 9f), Vec2.Zero, 0f)
            },
            cameraShots: new[]
            {
                new CameraShotDefinition("shot", "Shot", CameraShotMode.Fixed)
            },
            roster: new ScenarioRosterRestriction(Units: new[] { "earthans.banner_guard" }),
            triggers: new[]
            {
                new MapTriggerDefinition(
                    "start_cut",
                    "Start cut",
                    Conditions: new[] { new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Operator: ComparisonOperator.GreaterOrEqual, Ticks: 1) },
                    Tasks: new[]
                    {
                        new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "cut"),
                        new TriggerTaskDefinition(TriggerTaskKind.ShowDialogue, Speaker: "Ye", Text: "Hold on")
                    })
            });
        var match = CreateMatch(scenario);
        match.Step();
        Assert.Contains("cut", match.StoryDirector.ActiveSequenceIds);
        Assert.True(match.StoryDirector.IsInputLocked);
        var hero = match.Units.Single(unit => unit.Tag == "hero");
        match.Submit(new SkipStorySequenceCommand(0, "cut"));
        match.Step();

        Assert.False(match.StoryDirector.IsInputLocked);
        Assert.False(match.StoryDirector.LetterboxEnabled);
        Assert.True(match.StoryDirector.HudVisible);
        Assert.False(match.StoryDirector.IsAiPaused("all"));
        Assert.Null(match.StoryDirector.CurrentCameraShot);
        Assert.Equal(1, match.StoryDirector.GetVariable("choice_value"));
        Assert.Equal(4, match.StoryDirector.GetVariable("story_var"));
        Assert.True(match.StoryDirector.GetLedgerFlag("flag.default", out var defaultFlag) && defaultFlag == 1);
        Assert.True(match.StoryDirector.GetLedgerFlag("flag.story", out var storyFlag) && storyFlag == 3);
        Assert.NotNull(match.ObjectiveTracker);
        Assert.True(match.ObjectiveTracker!.IsObjectiveCompleted("obj_done"));
        Assert.Equal(StoryObjectiveState.Active, match.ObjectiveTracker.GetObjectiveState("obj_add"));
        Assert.Contains("earthans.artisan", match.GetAllowedUnits(0)!);
        Assert.Equal(0f, hero.FacingDeg, 3);
        Assert.Equal(new Vec2(10f, 7f), hero.Body.Position);
        Assert.True(match.IsUnitInvulnerable(hero));
        Assert.Equal(1, hero.OwnerId);
        var cell = GridGeometry.CellOf(new Vec2(17f, 7f));
        Assert.Equal(TerrainKind.DeepWater, match.Grid[cell]);
        Assert.False(match.DynamicWorld.GetQuietZone("zone")!.Enabled);
        Assert.Contains("after", match.StoryDirector.ActiveSequenceIds);
        var events = match.StoryDirector.EventsSinceLastTick.Select(entry => entry.Kind).ToHashSet();
        Assert.Contains("CameraShotEnded", events);
        Assert.Contains("Letterbox", events);
        Assert.Contains("Hud", events);
        Assert.Contains("InputUnlocked", events);
        Assert.Contains("SequenceSkipped", events);
        Assert.Equal(1, match.ReplayRecorderDebugTick(scenario));
        match.Step();
        Assert.Equal(1, match.StoryDirector.GetVariable("jumped"));
    }

    [Fact]
    public void HeroRevivePolicy_RetreatAndRecoverRespawnsHero()
    {
        var scenario = BuildScenario(
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition(
                    "hero", 0, "earthans.banner_guard", new Vec2(8f, 7f), "hero_tag", "idle",
                    "Hero", StoryUnitRole.Hero, false, StoryRevivePolicy.RetreatAndRecover)
            });
        var match = CreateMatch(scenario);
        match.StoryDirector.HeroReviveDelayTicks = 5;
        match.Step();
        var hero = match.Units.Single(unit => unit.Tag == "hero_tag");
        MatchTestSupport.SetUnitHp(hero, 0);
        MatchTestSupport.SetUnitAlive(hero, false);
        match.Step();
        Assert.True(match.StoryDirector.HeroStates.Single().HasFallen);
        for (var i = 0; i < 10; i++)
        {
            match.Step();
        }

        var state = match.StoryDirector.HeroStates.Single();
        Assert.False(state.HasFallen);
        Assert.True(state.RevivedCount >= 1);
        Assert.True(hero.IsAlive);
        Assert.True(hero.Hp > 0);
        Assert.Contains(match.Units, unit => unit.Id == hero.Id && unit.IsAlive);
    }

    [Fact]
    public void BossPhases_TransitionAsHealthDrops()
    {
        var scenario = BuildScenario(
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition(
                    "boss", 1, "earthans.banner_guard", new Vec2(20f, 7f), "boss_tag", "idle",
                    "Warden", StoryUnitRole.Boss, false, null, 1f, 1f, 0f,
                    new[]
                    {
                        new BossPhaseDefinition("Opening", 0.75f),
                        new BossPhaseDefinition("Enraged", 0.25f)
                    })
            });
        var match = CreateMatch(scenario);
        match.Step();
        var initial = match.StoryDirector.BossStates.Single();
        Assert.True(initial.DisplayName == "Warden");
        Assert.Equal(0, initial.PhaseIndex);
        var boss = match.Units.Single(unit => unit.Tag == "boss_tag");
        MatchTestSupport.SetUnitHp(boss, (int)MathF.Ceiling(boss.MaxHp * 0.5f));
        match.Step();
        var phase2 = match.StoryDirector.BossStates.Single();
        Assert.Equal(1, phase2.PhaseIndex);
        Assert.Equal("Enraged", phase2.PhaseName);
        Assert.Contains(match.StoryDirector.EventsSinceLastTick, entry => entry.Kind == "BossPhaseChanged");
    }

    [Fact]
    public void ReplayAndSave_MidCutsceneCutsceneRemainDeterministic()
    {
        var sequence = new StorySequenceDefinition(
            "intro_cut",
            "Intro Cut",
            Skippable: true,
            LockInput: true,
            HoldSimulation: true,
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "Ye", Text: "Line one", DurationTicks: 3),
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 2, Speaker: "Sora", Text: "Line two", DurationTicks: 3),
                new StorySequenceStepDefinition(StorySequenceStepKind.Wait, 20, DurationTicks: 1)
            });
        var scenario = BuildScenario(
            id: "mid_cutscene",
            sequences: new[] { sequence },
            triggers: new[]
            {
                new MapTriggerDefinition(
                    "start",
                    "Start",
                    Conditions: new[] { new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Operator: ComparisonOperator.GreaterOrEqual, Ticks: 1) },
                    Tasks: new[] { new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "intro_cut") })
            });
        var content = TestData.LoadMatchContent();
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot).WithAdditionalScenarios(new[] { scenario });
        var table = TestData.LoadMovementTable();
        var settings = TestData.LoadMovementSettings();
        var setups = new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) };
        var match = new MatchSimulation(content.Catalog, scenario, setups, table, settings);
        var recorder = new ReplayRecorder(
            new ReplayMetadata
            {
                Title = "Mid Cutscene",
                Mode = "campaign",
                ScenarioId = scenario.Id,
                ScenarioName = scenario.Name
            },
            setups,
            new ReplayRecorderOptions(CheckpointIntervalTicks: 2, ObservationIntervalTicks: 2));
        recorder.AttachTo(match);

        match.Step();
        match.Step();
        Assert.True(match.StoryDirector.IsSimulationHeld);
        Assert.Equal(1, match.Tick);
        match.Submit(new AdvanceStoryCommand(0));
        match.Step();
        match.Step();
        match.Submit(new AdvanceStoryCommand(0));
        match.Step();
        match.Step();

        Assert.True(match.StoryDirector.IsSimulationHeld);
        var savedTick = match.StoryTick;
        var savedHash = match.DeterminismHash();
        var participants = setups
            .Select(setup => SaveParticipant.FromPlayerSetup(setup, isHuman: setup.PlayerId == 0))
            .ToArray();
        var saveDocument = SaveGameService.Capture(recorder, match, participants, humanPlayerId: 0);
        var restored = SaveGameService.Restore(
            SaveGameFile.Deserialize(SaveGameFile.Serialize(saveDocument)),
            library,
            table,
            settings);
        Assert.Equal(savedTick, restored.Simulation.StoryTick);
        Assert.Equal(savedHash, restored.Simulation.DeterminismHash());
        Assert.True(restored.Simulation.StoryDirector.IsSimulationHeld);

        for (var i = 0; i < 8; i++)
        {
            match.Step();
            restored.Simulation.Step();
            Assert.Equal(match.StoryTick, restored.Simulation.StoryTick);
            Assert.Equal(match.DeterminismHash(), restored.Simulation.DeterminismHash());
        }

        var replay = recorder.Finish(match);
        var verification = ReplayVerifier.Verify(replay, library, table, settings);
        Assert.True(verification.Ok, verification.Message);
        var resumed = restored.Recorder.Finish(restored.Simulation);
        Assert.Equal(replay.Metadata.FinalHash, resumed.Metadata.FinalHash);
    }
}

internal static class StoryDirectorTestExtensions
{
    public static int ReplayRecorderDebugTick(this MatchSimulation match, MatchScenario scenario) =>
        match.StoryDirector.GetSequenceFinishedCount("cut");
}
