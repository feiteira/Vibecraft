using System.Text.Json;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MapFormatV3StoryTests
{
    private static MatchScenario BuildV3Scenario()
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
        var areas = new[]
        {
            new MapAreaDefinition("gate", "Gate", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(12f, 7f), 2f),
            new MapAreaDefinition("bridge", "Bridge", MapAreaShape.Rect, new Vec2(10f, 5f), new Vec2(14f, 9f), Vec2.Zero, 0f)
        };
        var story = new StoryMissionDefinition(
            "test.v3",
            "earthans",
            "ACT I",
            1,
            "Test V3 Mission",
            "A v3 story briefing.",
            "earthans",
            "choir",
            Subtitle: "Subtitle",
            HingeEventId: "hinge.test",
            ParTicks: 1200,
            AiDifficulty: "easy",
            EnemyAiCount: 1,
            DifficultyScaling: new CampaignDifficultyScaling(
                Standard: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 1f),
                Veteran: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 1.5f)),
            StartingResources: new StoryStartingResources(500, 100, 400, 50),
            StartingForces: new StoryStartingForces(new[] { "earthans.banner_guard" }, new[] { "choir.wolfpack" }),
            Outcomes: new[]
            {
                new StoryOutcomeDefinition("ideal", "Ideal", "Ideal ending", new[] { "obj1" }, GrantLedgerFlags: new Dictionary<string, int> { ["flag.a"] = 1 }),
                new StoryOutcomeDefinition("fallback", "Fallback", "Fallback ending", Array.Empty<string>())
            },
            Cast: new[] { new CampaignStoryCastMember("ye", "Archivist Ye", "portrait_ye") },
            Mastery: new StoryMasteryDefinition(1200, "obj1"));
        var playerSlots = new[]
        {
            new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human,
                Roster: new ScenarioRosterRestriction(new[] { "earthans.banner_guard" }, new[] { "earthans.drill_hall" }, new[] { "earthans.attack_1" }, Array.Empty<string>())),
            new ScenarioPlayerSlotDefinition(1, "choir", 1, ScenarioSlotController.Scripted)
        };
        var preplacedUnits = new[]
        {
            new PreplacedUnitDefinition(
                "hero_1", 0, "earthans.banner_guard", new Vec2(4f, 7f), "hero_tag", "idle",
                "General Han Rui", StoryUnitRole.Hero, true, StoryRevivePolicy.RetreatAndRecover,
                1.5f, 1.2f, 45f),
            new PreplacedUnitDefinition(
                "boss_1", 1, "choir.wolfpack", new Vec2(18f, 7f), "boss_tag", "idle",
                "Alpha", StoryUnitRole.Boss, false, null, 1f, 1f, 180f,
                new[] { new BossPhaseDefinition("Phase 2", 0.5f) })
        };
        var props = new[]
        {
            new MapPropDefinition("prop_1", "monolith", new Vec2(12f, 3f), 15f, 1.25f, true, "landmark", "Monolith", "#55d6ff")
        };
        var quietZones = new[]
        {
            new QuietZoneDefinition("zone_1", "Quiet Zone", MapAreaShape.Circle, new Vec2(12f, 9f), Vec2.Zero, Vec2.Zero, 2f,
                true, QuietZoneEffect.SlowAndMute, 0.5f, 0.1f, 4f, "anchor")
        };
        var objectives = new[]
        {
            new StoryObjectiveDefinition("obj1", "Reach the gate", StoryObjectiveKind.ReachArea, true, 0, 1, TargetTag: "hero_tag", AreaId: "gate"),
            new StoryObjectiveDefinition("counter", "Collect", StoryObjectiveKind.CustomCounter, false, 0, 3, VariableName: "count", CounterLabel: "Count", Requires: new[] { "obj1" })
        };
        var cameraShots = new[]
        {
            new CameraShotDefinition(
                "shot_1", "Establishing", CameraShotMode.Spline,
                new StoryCameraTarget(StoryCameraTargetKind.Area, AreaId: "gate"),
                Keyframes: new[]
                {
                    new CameraKeyframeDefinition(0f, new Vec3(0, 10, 10), new Vec3(12, 0, 7), 50f),
                    new CameraKeyframeDefinition(1f, new Vec3(10, 12, 10), new Vec3(12, 0, 7), 45f, 5f)
                },
                DurationTicks: 60,
                Ease: CameraEase.EaseInOut,
                Letterbox: true)
        };
        var sequences = new[]
        {
            new StorySequenceDefinition(
                "intro", "Intro", Skippable: true, LockInput: true, HoldSimulation: true,
                Steps: new[]
                {
                    new StorySequenceStepDefinition(StorySequenceStepKind.CameraShot, 0, ShotId: "shot_1"),
                    new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "Ye", Text: "Welcome.",
                        PortraitOrFlipbookId: "portrait_ye", DurationTicks: 30),
                    new StorySequenceStepDefinition(StorySequenceStepKind.Choice, 5, Text: "Choose",
                        Options: new[]
                        {
                            new StoryChoiceOption("a", "A", SetVariable: new StoryVariableAssignment("picked", 1), JumpToSequenceId: "outro"),
                            new StoryChoiceOption("b", "B", SetVariable: new StoryVariableAssignment("picked", 2))
                        }),
                    new StorySequenceStepDefinition(StorySequenceStepKind.UnitFace, 10, TargetTag: "hero_tag", LookAtAreaId: "gate"),
                    new StorySequenceStepDefinition(StorySequenceStepKind.SetQuietZone, 15, QuietZoneId: "zone_1", Action: "expand", Value: 1)
                })
        };
        var barks = new[]
        {
            new StoryBarkDefinition("bark_1", StoryBarkEventKind.HeroLowHp, "Ye", "Hold the line!", "hero_tag", "portrait_ye")
        };
        var triggers = new[]
        {
            new MapTriggerDefinition(
                "trig_1", "Start Story",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Operator: ComparisonOperator.GreaterOrEqual, Ticks: 1),
                    new TriggerConditionDefinition(TriggerConditionKind.CampaignFlagCompare, VariableName: "flag.a", Operator: ComparisonOperator.GreaterOrEqual, Value: 1)
                },
                Tasks: new[]
                {
                    new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "intro"),
                    new TriggerTaskDefinition(TriggerTaskKind.ShowDialogue, Speaker: "Ye", Text: "Hello", PortraitOrFlipbookId: "portrait_ye"),
                    new TriggerTaskDefinition(TriggerTaskKind.ChoreographUnits, StateToken: "face", Tag: "hero_tag", TargetAreaId: "gate"),
                    new TriggerTaskDefinition(TriggerTaskKind.ModifyTerrain, TargetAreaId: "bridge", StateToken: "deep", KillMode: "rescue"),
                    new TriggerTaskDefinition(TriggerTaskKind.SetQuietZone, TargetId: "zone_1", StateToken: "expand", Intensity: 0.5f),
                    new TriggerTaskDefinition(TriggerTaskKind.SetCampaignFlag, VariableName: "flag.a", VariableOp: "set", Value: 1),
                    new TriggerTaskDefinition(TriggerTaskKind.UnlockRoster, StateToken: "units", Ids: new[] { "earthans.artisan" }, Owner: "slot:0")
                })
        };

        return new MatchScenario(
            grid,
            starts,
            nodes,
            "story_v3",
            "Story V3",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: playerSlots,
            preplacedUnits: preplacedUnits,
            areas: areas,
            triggers: triggers,
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            story: story,
            props: props,
            quietZones: quietZones,
            objectives: objectives,
            cameraShots: cameraShots,
            storySequences: sequences,
            storyBarks: barks);
    }

    [Fact]
    public void V3Scenario_RoundTripsEveryStoryBlockThroughJson()
    {
        var original = BuildV3Scenario();
        var json = original.ToJson();
        var tempPath = Path.Combine(Path.GetTempPath(), $"vibecraft_v3_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, json);
        try
        {
            var reloaded = MatchScenario.LoadFromFile(tempPath, Path.GetTempPath());
            Assert.Equal(3, reloaded.FormatVersion);
            Assert.Equal("story_v3", reloaded.Id);
            Assert.NotNull(reloaded.Story);
            Assert.Equal("Test V3 Mission", reloaded.Story!.Title);
            Assert.Equal("hinge.test", reloaded.Story.HingeEventId);
            Assert.Equal(1200, reloaded.Story.ParTicks);
            Assert.Equal(1.5f, reloaded.Story.DifficultyScaling!.Veteran!.EnemyHpMultiplier);
            Assert.Equal(2, reloaded.Story.OutcomeList.Count);
            Assert.Single(reloaded.Story.CastList);
            Assert.Single(reloaded.Props);
            Assert.Equal("#55d6ff", reloaded.Props[0].GlowColor);
            Assert.Single(reloaded.QuietZones);
            Assert.Equal(0.5f, reloaded.QuietZones[0].Severity);
            Assert.Equal(2, reloaded.Objectives.Count);
            Assert.Equal(StoryObjectiveKind.ReachArea, reloaded.Objectives[0].Kind);
            Assert.Equal("count", reloaded.Objectives[1].VariableName);
            Assert.Single(reloaded.CameraShots);
            Assert.Equal(CameraShotMode.Spline, reloaded.CameraShots[0].Mode);
            Assert.Equal(2, reloaded.CameraShots[0].Keyframes!.Count);
            Assert.Single(reloaded.StorySequences);
            var steps = reloaded.StorySequences[0].StepList;
            Assert.Equal(StorySequenceStepKind.Choice, steps[2].Kind);
            Assert.Equal(2, steps[2].Options!.Count);
            Assert.Equal("picked", steps[2].Options![0].SetVariable!.VariableName);
            Assert.Equal("outro", steps[2].Options![0].JumpToSequenceId);
            Assert.Single(reloaded.StoryBarks);
            var player = reloaded.PlayerSlots.Single(slot => slot.Slot == 0);
            Assert.NotNull(player.Roster);
            Assert.Equal(new[] { "earthans.banner_guard" }, player.Roster!.Units);
            Assert.Empty(player.Roster!.Addons!);
            var hero = reloaded.PreplacedUnits.Single(unit => unit.Id == "hero_1");
            Assert.Equal(StoryUnitRole.Hero, hero.StoryRole);
            Assert.Equal(StoryRevivePolicy.RetreatAndRecover, hero.RevivePolicy);
            Assert.Equal(1.5f, hero.HpMultiplier);
            Assert.Equal(1.2f, hero.DamageMultiplier);
            Assert.Equal(45f, hero.FacingDeg);
            Assert.True(hero.Invulnerable);
            var boss = reloaded.PreplacedUnits.Single(unit => unit.Id == "boss_1");
            Assert.Equal(StoryUnitRole.Boss, boss.StoryRole);
            Assert.Single(boss.BossPhases!);
            var trigger = reloaded.Triggers.Single();
            Assert.Equal(TriggerConditionKind.CampaignFlagCompare, trigger.ConditionList[1].Kind);
            Assert.Contains(trigger.TaskList, task => task.Kind == TriggerTaskKind.PlayStorySequence && task.TargetId == "intro");
            var terrainTask = trigger.TaskList.Single(task => task.Kind == TriggerTaskKind.ModifyTerrain);
            Assert.Equal("deep", terrainTask.StateToken);
            var choreograph = trigger.TaskList.Single(task => task.Kind == TriggerTaskKind.ChoreographUnits);
            Assert.Equal("face", choreograph.StateToken);
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void V2AndV1Maps_KeepBackwardCompatibleVersionsAndEmitStableJson()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var v2 = library.GetScenario("hearthline_crossing");
        Assert.Equal(2, v2.FormatVersion);
        Assert.False(v2.HasV3Content);
        Assert.Equal(2, v2.EffectiveFormatVersion);
        var json = v2.ToJson();
        var tempPath = Path.Combine(Path.GetTempPath(), $"vibecraft_v2_reload_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, json);
        try
        {
            var reloaded = MatchScenario.LoadFromFile(tempPath, TestData.DataRoot);
            Assert.Equal(2, reloaded.FormatVersion);
            Assert.Null(reloaded.Story);
            Assert.Empty(reloaded.Objectives);
            Assert.Empty(reloaded.QuietZones);
        }
        finally
        {
            File.Delete(tempPath);
        }

        Assert.Equal(3, MatchScenario.CurrentFormatVersion);
    }

    [Fact]
    public void V3Scenario_PreservesUnknownFieldsOnRoundTripThroughScenarioAndMapDocument()
    {
        var json = BuildV3Scenario().ToJson();
        json = json.Replace(
            "\"formatVersion\": 3,",
            "\"formatVersion\": 3,\n  \"customRoot\": { \"keep\": true },",
            StringComparison.Ordinal);
        json = json.Replace(
            "\"missionId\": \"test.v3\",",
            "\"missionId\": \"test.v3\",\n    \"customStoryFlag\": 42,",
            StringComparison.Ordinal);
        json = json.Replace(
            "\"slot\": 0,",
            "\"slot\": 0,\n      \"customPlayerFlag\": \"keep-player\",",
            StringComparison.Ordinal);
        json = json.Replace(
            "\"id\": \"hero_1\",",
            "\"id\": \"hero_1\",\n      \"customUnitFlag\": 7,",
            StringComparison.Ordinal);

        var tempPath = Path.Combine(Path.GetTempPath(), $"vibecraft_v3_unknown_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, json);
        try
        {
            var scenario = MatchScenario.LoadFromFile(tempPath, Path.GetTempPath());
            Assert.Equal(3, scenario.FormatVersion);
            Assert.True(scenario.UnknownProperties.ContainsKey("/customRoot"));
            Assert.True(scenario.UnknownProperties.ContainsKey("story/customStoryFlag"));
            Assert.True(scenario.UnknownProperties.ContainsKey("players/0/customPlayerFlag"));
            Assert.True(scenario.UnknownProperties.ContainsKey("preplacedUnits/hero_1/customUnitFlag"));

            var scenarioJson = scenario.ToJson();
            using (var parsed = JsonDocument.Parse(scenarioJson))
            {
                Assert.True(parsed.RootElement.TryGetProperty("customRoot", out var rootFlag));
                Assert.True(rootFlag.GetProperty("keep").GetBoolean());
                Assert.True(parsed.RootElement.GetProperty("story").TryGetProperty("customStoryFlag", out var storyFlag));
                Assert.Equal(42, storyFlag.GetInt32());
                Assert.True(parsed.RootElement.GetProperty("players")[0].TryGetProperty("customPlayerFlag", out _));
                var unit = parsed.RootElement.GetProperty("preplacedUnits").EnumerateArray()
                    .Single(element => element.GetProperty("id").GetString() == "hero_1");
                Assert.Equal(7, unit.GetProperty("customUnitFlag").GetInt32());
            }

            var document = MapDocument.LoadFromFile(tempPath, Path.GetTempPath());
            Assert.Equal(3, document.FormatVersion);
            var documentJson = document.ToJson();
            using var documentParsed = JsonDocument.Parse(documentJson);
            Assert.True(documentParsed.RootElement.TryGetProperty("customRoot", out _));
            Assert.True(documentParsed.RootElement.GetProperty("story").TryGetProperty("customStoryFlag", out _));
            Assert.True(documentParsed.RootElement.GetProperty("players")[0].TryGetProperty("customPlayerFlag", out _));
            var cloned = document.Clone();
            Assert.True(cloned.UnknownProperties.ContainsKey("/customRoot"));
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void V3NoEconomyStoryMap_AllowsZeroStartsAndNodesWhenConfiguredAndValidates()
    {
        const int width = 20;
        const int height = 16;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var playerSlots = new[]
        {
            new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human, SpawnDefaultHeadquarters: false),
            new ScenarioPlayerSlotDefinition(1, "choir", 1, ScenarioSlotController.Scripted, SpawnDefaultHeadquarters: false)
        };
        var preplaced = new[]
        {
            new PreplacedUnitDefinition("p_hero", 0, "earthans.banner_guard", new Vec2(4.5f, 8.5f), "hero"),
            new PreplacedUnitDefinition("p_enemy", 1, "choir.wolfpack", new Vec2(15.5f, 8.5f), "boss")
        };
        var objectives = new[]
        {
            new StoryObjectiveDefinition("reach", "Reach the marker", StoryObjectiveKind.ReachArea, true, 0, 1,
                AreaId: "marker")
        };
        var areas = new[]
        {
            new MapAreaDefinition("marker", "Marker", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(15.5f, 8.5f), 1.5f)
        };
        var story = new StoryMissionDefinition("prologue.00", "earthans", "ACT 0", 0, "Prologue", "No base.", "earthans", "choir");

        var scenario = new MatchScenario(
            grid,
            Array.Empty<StartLocation>(),
            Array.Empty<ResourceNodeDefinition>(),
            "v3_prologue",
            "V3 Prologue",
            formatVersion: 3,
            biome: "origin_land",
            playerSlots: playerSlots,
            preplacedUnits: preplaced,
            areas: areas,
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            story: story,
            objectives: objectives);

        Assert.Empty(scenario.Starts);
        Assert.Empty(scenario.Nodes);
        Assert.Equal(new Vec2(4.5f, 8.5f), scenario.FallbackFocusPoint);

        var document = MapDocument.FromScenario(scenario);
        var report = MapValidator.Validate(document, TestData.LoadMatchContent().Catalog, TestData.LoadMovementTable());
        Assert.True(report.Ok, string.Join("; ", report.Errors.Select(error => $"{error.Code}: {error.Message}")));
        Assert.DoesNotContain(report.Errors, error => error.Code == "start-missing");
        Assert.DoesNotContain(report.Errors, error => error.Code == "node-missing");
        Assert.DoesNotContain(report.Errors, error => error.Code.Contains("preplaced-unit-owner"));

        var relaunched = document.ToScenario();
        Assert.Empty(relaunched.Starts);
        Assert.Empty(relaunched.Nodes);

        Assert.Throws<ArgumentException>(() => new MatchScenario(
            grid,
            Array.Empty<StartLocation>(),
            Array.Empty<ResourceNodeDefinition>(),
            "v2_invalid",
            "V2 Invalid",
            formatVersion: 2,
            biome: "origin_land",
            playerSlots: playerSlots,
            preplacedUnits: preplaced,
            objectives: objectives));
    }

    [Fact]
    public void LegacySkirmishMap_DeterminismHashRemainsIdentical()
    {
        var content = TestData.LoadMatchContent();
        MatchSimulation Run()
        {
            var match = new MatchSimulation(
                content.Catalog,
                content.Scenario,
                new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
                TestData.LoadMovementTable(),
                TestData.LoadMovementSettings());
            for (var i = 0; i < 60; i++)
            {
                match.Step();
            }

            return match;
        }

        var first = Run();
        var second = Run();
        Assert.Equal(first.DeterminismHash(), second.DeterminismHash());
        Assert.Equal(first.Tick, second.Tick);
        Assert.False(first.HasV3StoryFeatures);
        Assert.Equal(first.Tick, first.StoryTick);
    }
}
