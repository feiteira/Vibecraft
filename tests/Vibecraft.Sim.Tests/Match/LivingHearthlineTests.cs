using System.Text;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class LivingHearthlineTests
{
    private static MatchScenario BuildScenario(
        string id,
        string layout = "campaign",
        string race = "earthans",
        string enemyRace = "earthans",
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null,
        IEnumerable<QuietZoneDefinition>? quietZones = null,
        IEnumerable<MapTriggerDefinition>? triggers = null,
        StoryMissionDefinition? story = null)
    {
        const int width = 24;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        return new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(3.5f, height * 0.5f)),
                new StartLocation(1, new Vec2(width - 3.5f, height * 0.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(1.5f, height - 1.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(width - 1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(width - 1.5f, height - 1.5f), 1200)
            },
            id,
            "Living Hearthline Test",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: new[]
            {
                new ScenarioPlayerSlotDefinition(0, race, 0, ScenarioSlotController.Human),
                new ScenarioPlayerSlotDefinition(1, enemyRace, 1, ScenarioSlotController.Scripted)
            },
            preplacedUnits: preplacedUnits,
            quietZones: quietZones,
            triggers: triggers,
            metadata: new MapMetadata(Layout: layout, Symmetry: "none"),
            story: story);
    }

    private static MatchSimulation CreateMatch(
        MatchScenario scenario,
        CuratorsTrialSet? trials = null,
        IReadOnlyDictionary<string, int>? ledgerFlags = null,
        string? launchMode = "campaign",
        IReadOnlyList<PlayerSetup>? setups = null)
    {
        var content = TestData.LoadMatchContent();
        setups ??= new[]
        {
            new PlayerSetup(0, scenario.PlayerSlots[0].DefaultRace ?? "earthans", 0, 0, StartingLoam: 6000, StartingLumen: 3000),
            new PlayerSetup(1, scenario.PlayerSlots[1].DefaultRace ?? "earthans", 1, 1)
        };
        return new MatchSimulation(
            content.Catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            campaignDifficulty: CampaignDifficulty.Standard,
            doctrines: null,
            initialLedgerFlags: ledgerFlags,
            launchMode: launchMode,
            activeTrials: trials);
    }

    [Fact]
    public void AcceleratingQuiet_SpawnsAndAcceleratesDeterministicRifts()
    {
        var zone = new QuietZoneDefinition(
            "zone_1",
            "Baseline Zone",
            MapAreaShape.Circle,
            new Vec2(12f, 7f),
            Vec2.Zero,
            Vec2.Zero,
            1.2f,
            true,
            QuietZoneEffect.SlowAndMute,
            0.2f,
            0.01f,
            8f);
        var scenario = BuildScenario("trial_quiet", quietZones: new[] { zone });
        var trials = CuratorsTrialRuntime.FromIds(new[] { CuratorsTrialRuntime.AcceleratingQuietId });
        Assert.True(trials.IsAcceleratingQuiet);

        var baseline = CreateMatch(scenario);
        var first = CreateMatch(scenario, trials);
        var second = CreateMatch(scenario, trials);
        Assert.Single(baseline.DynamicWorld.QuietZones);
        Assert.Equal(3, first.DynamicWorld.QuietZones.Count);
        Assert.Contains(first.DynamicWorld.QuietZones, quiet => quiet.ZoneId == "trial_quiet_rift_west");
        Assert.Contains(first.DynamicWorld.QuietZones, quiet => quiet.ZoneId == "trial_quiet_rift_east");

        for (var i = 0; i < 25; i++)
        {
            baseline.Step();
            first.Step();
            second.Step();
        }

        var baselineZone = baseline.DynamicWorld.GetQuietZone("zone_1")!;
        var firstZone = first.DynamicWorld.GetQuietZone("zone_1")!;
        Assert.True(firstZone.CurrentRadius > baselineZone.CurrentRadius + 0.1f,
            $"Expected accelerated expansion: baseline={baselineZone.CurrentRadius} trial={firstZone.CurrentRadius}");
        Assert.True(firstZone.Severity > baselineZone.Severity);
        Assert.Equal(1.75f, first.DynamicWorld.TrialExpandMultiplier);
        Assert.Equal(1.25f, first.DynamicWorld.TrialSeverityMultiplier);
        Assert.Equal(first.DeterminismHash(), second.DeterminismHash());
        Assert.NotEqual(baseline.DeterminismHash(), first.DeterminismHash());
    }

    [Fact]
    public void OneDraft_HalvesStartingResourcesAndForcesHeroFailMission()
    {
        var scenario = BuildScenario(
            "trial_one_draft",
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition(
                    "hero", 0, "earthans.banner_guard", new Vec2(7f, 7f), "hero_tag", "idle",
                    "Test Hero", StoryUnitRole.Hero, false, StoryRevivePolicy.RetreatAndRecover)
            });
        var trials = CuratorsTrialRuntime.FromIds(new[] { CuratorsTrialRuntime.OneDraftId });
        var baseline = CreateMatch(scenario);
        var trial = CreateMatch(scenario, trials);
        baseline.Step();
        trial.Step();

        Assert.Equal(6000, baseline.Players[0].Loam);
        Assert.Equal(3000, baseline.Players[0].Lumen);
        Assert.Equal(3000, trial.Players[0].Loam);
        Assert.Equal(1500, trial.Players[0].Lumen);
        Assert.Contains(baseline.StoryDirector.HeroStates, hero => hero.Policy == StoryRevivePolicy.RetreatAndRecover);
        Assert.Contains(trial.StoryDirector.HeroStates, hero => hero.Policy == StoryRevivePolicy.FailMission);
        Assert.True(trial.StoryDirector.ForceHeroFailMission);

        var trialHero = trial.Units.Single(unit => unit.Tag == "hero_tag");
        var baselineHero = baseline.Units.Single(unit => unit.Tag == "hero_tag");
        MatchTestSupport.SetUnitAlive(trialHero, false);
        MatchTestSupport.SetUnitAlive(baselineHero, false);
        trial.Step();
        baseline.Step();
        Assert.True(trial.StoryDirector.IsDefeat);
        Assert.False(baseline.StoryDirector.IsDefeat);
    }

    [Fact]
    public void InvertedRegister_OverridesHumanRaceArmyAndPreservesObjectives()
    {
        var story = new StoryMissionDefinition(
            "invert.mission",
            "earthans",
            "ACT I",
            1,
            "Inverted Mission",
            "Briefing",
            "earthans",
            "choir",
            Outcomes: OutcomeList());
        var scenario = new MatchScenario(
            new TerrainGrid(24, 14, Enumerable.Repeat(TerrainKind.Land, 24 * 14).ToArray()),
            new[]
            {
                new StartLocation(0, new Vec2(3.5f, 7f)),
                new StartLocation(1, new Vec2(20.5f, 7f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(1.5f, 12.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(22.5f, 12.5f), 1200)
            },
            "trial_inverted",
            "Inverted",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: new[]
            {
                new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human),
                new ScenarioPlayerSlotDefinition(1, "choir", 1, ScenarioSlotController.Scripted)
            },
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            story: story,
            objectives: new[]
            {
                new StoryObjectiveDefinition("hold", "Hold the line", StoryObjectiveKind.SurviveTicks, true, TargetTicks: 40)
            });

        var trials = CuratorsTrialRuntime.FromIds(
            new[] { CuratorsTrialRuntime.InvertedRegisterId },
            invertedRaceId: "choir");
        var setups = new[]
        {
            new PlayerSetup(0, "earthans", 0, 0, new[] { "earthans.banner_guard" }, 6000, 3000),
            new PlayerSetup(1, "choir", 1, 1)
        };
        var match = CreateMatch(scenario, trials, setups: setups);
        var twin = CreateMatch(scenario, trials, setups: setups);
        var baseline = CreateMatch(scenario, null, setups: setups);

        Assert.Equal("earthans", baseline.Players[0].RaceId);
        Assert.Equal("choir", match.Players[0].RaceId);
        var choirHq = TestData.LoadMatchContent().Catalog.GetBuildingsForRace("choir")
            .Single(building => building.Role == BuildingRole.Headquarters);
        Assert.Contains(match.Buildings, building => building.OwnerId == 0 && building.Definition.Id == choirHq.Id);
        Assert.All(
            match.Units.Where(unit => unit.OwnerId == 0),
            unit => Assert.Equal("choir", unit.Definition.RaceId));
        Assert.Equal("hold", match.ObjectiveTracker!.Objectives.Single().Definition.Id);
        Assert.Equal(40, match.ObjectiveTracker.Objectives.Single().Definition.TargetTicks);
        match.Step();
        twin.Step();
        Assert.Equal(match.DeterminismHash(), twin.DeterminismHash());

        // Default alternate faction cycles to the next canonical race.
        var defaultAlternate = CuratorsTrialRuntime.FromIds(new[] { CuratorsTrialRuntime.InvertedRegisterId });
        var defaultMatch = CreateMatch(scenario, defaultAlternate, setups: setups);
        Assert.Equal("choir", defaultMatch.Players[0].RaceId);
        Assert.Equal("earthans", CuratorsTrialRuntime.ResolveInvertedRace("unwritten", null));
        Assert.Equal("earthans", CuratorsTrialRuntime.ResolveInvertedRace("unwritten", "earthans"));
    }

    private static IReadOnlyList<StoryOutcomeDefinition> OutcomeList() => new[]
    {
        new StoryOutcomeDefinition("done", "Done", "Done", Array.Empty<string>())
    };

    [Fact]
    public void SpeedOfTheHearth_AcceleratesEnemyWaveTriggersAndProductionDeterministically()
    {
        var triggers = new[]
        {
            new MapTriggerDefinition(
                "enemy_wave_probe",
                "Enemy wave probe",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(
                        TriggerConditionKind.ElapsedTicks,
                        Operator: ComparisonOperator.GreaterOrEqual,
                        Ticks: 100)
                },
                Tasks: new[]
                {
                    new TriggerTaskDefinition(
                        TriggerTaskKind.SpawnUnits,
                        Owner: "enemy",
                        UnitTypeId: "earthans.banner_guard",
                        Count: 1,
                        TargetPosition: new Vec2(12f, 5f))
                })
        };
        var scenario = BuildScenario("trial_speed", triggers: triggers);
        var trials = CuratorsTrialRuntime.FromIds(new[] { CuratorsTrialRuntime.SpeedOfTheHearthId });
        var baseline = CreateMatch(scenario);
        var first = CreateMatch(scenario, trials);
        var second = CreateMatch(scenario, trials);

        Assert.Equal(0, baseline.GetProductionSpeedBonusPercent(0));
        Assert.Equal(10, first.GetProductionSpeedBonusPercent(0));
        Assert.Equal(10, first.GetTrialModifier("production_speed_multiplier", 1f) * 100 - 100);

        for (var i = 0; i < 79; i++)
        {
            baseline.Step();
            first.Step();
            second.Step();
        }

        Assert.DoesNotContain(baseline.TriggerRuntime!.ExecutionLog, entry => entry.TriggerId == "enemy_wave_probe");
        Assert.DoesNotContain(first.TriggerRuntime!.ExecutionLog, entry => entry.TriggerId == "enemy_wave_probe");
        baseline.Step();
        first.Step();
        second.Step();
        Assert.DoesNotContain(baseline.TriggerRuntime.ExecutionLog, entry => entry.TriggerId == "enemy_wave_probe");
        var execution = Assert.Single(first.TriggerRuntime.ExecutionLog, entry => entry.TriggerId == "enemy_wave_probe");
        Assert.Equal(80, execution.Tick);
        Assert.Equal(first.DeterminismHash(), second.DeterminismHash());
        Assert.NotEqual(baseline.DeterminismHash(), first.DeterminismHash());
    }

    [Fact]
    public void CuratorsTrials_RejectCompetitiveSkirmishAndNonCampaignLaunches()
    {
        var trials = CuratorsTrialRuntime.FromIds(new[] { CuratorsTrialRuntime.AcceleratingQuietId });
        foreach (var layout in new[] { "competitive", "pve_4p", "skirmish", "ladder", "multiplayer" })
        {
            var scenario = BuildScenario($"trial_{layout}", layout: layout);
            Assert.Throws<InvalidOperationException>(() => CreateMatch(scenario, trials, launchMode: null));
        }

        var campaignScenario = BuildScenario("trial_launch_mode");
        Assert.Throws<InvalidOperationException>(() => CreateMatch(campaignScenario, trials, launchMode: "skirmish"));
        Assert.Throws<InvalidOperationException>(() => CreateMatch(campaignScenario, trials, launchMode: "multiplayer"));
        var allowed = CreateMatch(campaignScenario, trials, launchMode: "campaign");
        Assert.True(allowed.HasActiveTrials);
        Assert.True(CuratorsTrialRuntime.FromIds(new[] { "unknown_trial" }).IsEmpty);
        Assert.False(CuratorsTrialRuntime.CanInject(trials, "campaign", "competitive"));
        Assert.True(CuratorsTrialRuntime.CanInject(trials, "campaign", "campaign"));
    }

    [Fact]
    public void PerspectiveEchoFlags_InjectCompletedMissionsAlongsideLedgerFlags()
    {
        var progress = new CampaignProgress();
        progress.MarkCompleted("earthans.01");
        progress.MarkCompleted("choir.01");
        progress.SetLedgerFlag("earthans.cores_saved", 2);
        var flags = progress.BuildCampaignLedgerFlags();
        Assert.Equal(2, flags["earthans.cores_saved"]);
        Assert.Equal(1, flags["campaign.completed.earthans.01"]);
        Assert.Equal(1, flags["campaign.completed.choir.01"]);
        Assert.False(flags.ContainsKey("campaign.completed.rorgh.01"));

        var scenario = BuildScenario(
            "perspective_echo",
            story: new StoryMissionDefinition(
                "choir.01",
                "choir",
                "ACT I",
                1,
                "A Song for the Dying",
                "Briefing",
                "earthans",
                "choir",
                Outcomes: OutcomeList()),
            triggers: new[]
            {
                new MapTriggerDefinition(
                    "perspective_echo_trigger",
                    "Perspective Echo",
                    Conditions: new[]
                    {
                        new TriggerConditionDefinition(
                            TriggerConditionKind.CampaignFlagCompare,
                            VariableName: "campaign.completed.earthans.01",
                            Operator: ComparisonOperator.GreaterOrEqual,
                            Value: 1)
                    },
                    Tasks: new[]
                    {
                        new TriggerTaskDefinition(TriggerTaskKind.ShowDialogue, Speaker: "Ye", Text: "We have stood on this beach before.")
                    })
            });
        var match = CreateMatch(scenario, ledgerFlags: flags);
        Assert.Equal(1, match.InitialLedgerFlags["campaign.completed.earthans.01"]);
        Assert.Equal(1, match.LedgerFlags["campaign.completed.earthans.01"]);
        match.Step();
        Assert.Contains(match.TriggerRuntime!.ExecutionLog, entry => entry.TriggerId == "perspective_echo_trigger");

        // ifVariable conditions can also observe injected campaign.completed flags.
        var directorScenario = BuildScenario(
            "perspective_echo_sequence",
            story: new StoryMissionDefinition(
                "choir.01",
                "choir",
                "ACT I",
                1,
                "A Song for the Dying",
                "Briefing",
                "earthans",
                "choir",
                Outcomes: OutcomeList()),
            triggers: new[]
            {
                new MapTriggerDefinition(
                    "check_flag",
                    "Check flag",
                    Conditions: new[]
                    {
                        new TriggerConditionDefinition(
                            TriggerConditionKind.ElapsedTicks,
                            Operator: ComparisonOperator.GreaterOrEqual,
                            Ticks: 0)
                    },
                    Tasks: new[]
                    {
                        new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "echo")
                    })
            });
        directorScenario = new MatchScenario(
            directorScenario.Grid,
            directorScenario.Starts,
            directorScenario.Nodes,
            "perspective_echo_sequence",
            "Echo Sequence",
            formatVersion: 3,
            biome: "hearthline_meadow",
            playerSlots: directorScenario.PlayerSlots,
            triggers: directorScenario.Triggers,
            metadata: directorScenario.Metadata,
            story: directorScenario.Story,
            storySequences: new[]
            {
                new StorySequenceDefinition(
                    "echo",
                    "Perspective Echo",
                    Steps: new[]
                    {
                        new StorySequenceStepDefinition(
                            StorySequenceStepKind.Dialogue,
                            0,
                            Condition: new StoryStepCondition(
                                StoryStepConditionKind.IfVariable,
                                VariableName: "campaign.completed.earthy.00",
                                Value: 1),
                            Speaker: "Ye",
                            Text: "Wrong flag should not appear."),
                        new StorySequenceStepDefinition(
                            StorySequenceStepKind.Dialogue,
                            0,
                            Condition: new StoryStepCondition(
                                StoryStepConditionKind.IfVariable,
                                VariableName: "campaign.completed.earthans.01",
                                Value: 1),
                            Speaker: "Ye",
                            Text: "The other side of the same minute."),
                        new StorySequenceStepDefinition(
                            StorySequenceStepKind.Dialogue,
                            20,
                            Speaker: "Ye",
                            Text: "End of echo.")
                    })
            });
        var echoMatch = CreateMatch(directorScenario, ledgerFlags: flags);
        for (var i = 0; i < 40; i++)
        {
            echoMatch.Step();
        }

        Assert.Contains(echoMatch.StoryDirector.DialogueHistory, line => line.Text == "The other side of the same minute.");
        Assert.DoesNotContain(echoMatch.StoryDirector.DialogueHistory, line => line.Text == "Wrong flag should not appear.");
    }

    [Fact]
    public void CampaignLocalization_ResolvesOverlayKeysWithEnglishFallback()
    {
        var temp = Path.Combine(Path.GetTempPath(), "vibecraft_localization_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(temp, "strings"));
        try
        {
            File.WriteAllText(
                Path.Combine(temp, "strings", "en.json"),
                """
                {"locale":"en","strings":{
                  "mission.demo.01.title":"Canonical English Title",
                  "mission.demo.01.briefing":"Canonical English Briefing",
                  "mission.demo.01.objective.hold":"Hold the line",
                  "mission.demo.01.dialogue.00":"Canonical English line",
                  "mission.demo.01.choice.step_a.option_a":"Canonical Choice",
                  "intermission.demo.after_01.title":"Canonical Intermission"
                }}
                """);
            File.WriteAllText(
                Path.Combine(temp, "strings", "es.json"),
                """
                {"locale":"es","strings":{
                  "mission.demo.01.title":"Título Canónico",
                  "mission.demo.01.objective.hold":"Mantén la línea",
                  "mission.demo.01.choice.step_a.option_a":"Elección Canónica",
                  "intermission.demo.after_01.title":"Intermedio Canónico"
                }}
                """);

            var localization = CampaignLocalization.LoadFromDirectory(temp, "es");
            Assert.Equal("es", localization.Locale);
            Assert.Equal("Título Canónico", localization.Resolve(CampaignLocalization.MissionTitleKey("demo.01"), "Fallback"));
            Assert.Equal("Canonical English Briefing", localization.Resolve(CampaignLocalization.MissionBriefingKey("demo.01"), "Fallback"));
            Assert.Equal("Canonical English line", localization.ResolveDialogue("demo.01", 0, "Fallback"));
            Assert.Equal("Mantén la línea", localization.ResolveObjective("demo.01", "hold", "Fallback"));
            Assert.Equal("Elección Canónica", localization.ResolveChoiceLabel("demo.01", "step_a", "option_a", "Fallback"));
            Assert.Equal("Intermedio Canónico", localization.Resolve(CampaignLocalization.IntermissionTitleKey("demo.after_01"), "Fallback"));
            Assert.Equal("Fallback", localization.Resolve("missing.key", "Fallback"));
            Assert.Equal("Canonical Choice", CampaignLocalization.FromOverlay(
                CampaignPackArchive.LoadLocalizationOverlay(
                    """{"locale":"en","strings":{"mission.demo.01.choice.step_a.option_a":"Canonical Choice"}}"""),
                "en").ResolveChoiceLabel("demo.01", "step_a", "option_a", "Fallback"));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void ShowcaseWorkshopPack_ImportsValidatesLocalizesAndPlaysToVictory()
    {
        var packPath = TestData.DataPath("campaigns", "samples", "hearthline_margin_tale.vccamp");
        Assert.True(File.Exists(packPath), $"Showcase pack missing: {packPath}");
        var validation = CampaignPackArchive.Validate(packPath);
        Assert.True(validation.Ok, string.Join("; ", validation.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));
        var pack = CampaignPackArchive.Read(packPath, "es");
        Assert.Equal("hearthline_margin_tale", pack.Manifest.Id);
        Assert.Equal(2, pack.Maps.Count);
        Assert.Equal(3, pack.LocalizationOverlays.Count);
        Assert.Single(pack.Portraits);
        Assert.Equal("Un Borrador de Amanecer", pack.ResolveStrings("es")["mission.hearthline_margin.01.title"]);

        var content = TestData.LoadMatchContent();
        var table = TestData.LoadMovementTable();
        var installRoot = Path.Combine(Path.GetTempPath(), "vibecraft_workshop_" + Guid.NewGuid().ToString("N"));
        try
        {
            var outcome = CampaignWorkshop.TryImport(packPath, installRoot, TestData.DataRoot, content.Catalog, table, "es");
            Assert.True(outcome.Ok, outcome.Error ?? string.Join("; ", outcome.MapIssues.Select(issue => issue.Message)));
            Assert.NotNull(outcome.Campaign);
            Assert.Empty(outcome.MapIssues);
            Assert.Equal("hearthline_margin_tale", outcome.Campaign!.Id);
            Assert.Equal(2, outcome.Campaign.MapCount);

            var discovered = CampaignWorkshop.Discover(installRoot);
            var info = Assert.Single(discovered);
            Assert.Equal("A Hearthline Margin Tale", info.Title);
            Assert.Contains("es", info.Locales);
            Assert.Contains("pt", info.Locales);

            var spanish = CampaignWorkshop.Load(info.Directory, content.Catalog, "es", TestData.DataRoot);
            Assert.Equal(2, spanish.Catalog.Missions.Count);
            Assert.Equal("margin", spanish.Catalog.GroupIds.Single());
            Assert.Equal("Un Borrador de Amanecer", spanish.Catalog.GetMission("hearthline_margin.01").Name);
            Assert.Equal("A Draft of Morning", spanish.BaseCatalog.GetMission("hearthline_margin.01").Name);
            Assert.Contains("sostiene", spanish.Catalog.GetMission("hearthline_margin.01").Briefing, StringComparison.Ordinal);
            Assert.Equal("Mantén el Hogar Fijado hasta que despierte el margen",
                spanish.Catalog.GetMission("hearthline_margin.01").Objectives.Single(o => o.Id == "hold_the_margin").Description);
            // Missing Spanish key falls back to English overlay, then canonical English.
            Assert.Contains("village has a name",
                spanish.Catalog.GetMission("hearthline_margin.02").Briefing,
                StringComparison.Ordinal);
            Assert.Equal("Los Curadores del Margen",
                spanish.Localization.Resolve(CampaignLocalization.CodexTitleKey("margin.menders"), "Fallback"));
            Assert.Contains("half-sketched villages",
                spanish.Localization.Resolve(CampaignLocalization.CodexBodyKey("margin.menders"), "Fallback"),
                StringComparison.Ordinal);
            Assert.Equal("Los Curadores del Margen",
                CampaignLocalization.FromPack(pack, "es").Resolve(CampaignLocalization.CodexTitleKey("margin.menders"), "Fallback"));

            var portuguese = CampaignWorkshop.Load(info.Directory, content.Catalog, "pt", TestData.DataRoot);
            Assert.Equal("Um Rascunho de Manhã", portuguese.Catalog.GetMission("hearthline_margin.01").Name);
            Assert.Equal("Os Mantenedores da Margem",
                portuguese.Localization.Resolve(CampaignLocalization.CodexTitleKey("margin.menders"), "Fallback"));

            Assert.Equal(2, spanish.CodexEntries.Count);
            Assert.Contains(spanish.CodexEntries, entry => entry.Id == "margin.menders" && entry.PortraitId == "margin_ilse");
            Assert.True(spanish.Portraits.TryGetValue("margin_ilse", out var portrait));
            Assert.True(portrait!.Length > 24);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, portrait[..4]);
            Assert.Equal(128, (portrait[16] << 24) | (portrait[17] << 16) | (portrait[18] << 8) | portrait[19]);
            Assert.Equal(128, (portrait[20] << 24) | (portrait[21] << 16) | (portrait[22] << 8) | portrait[23]);

            Assert.True(CampaignWorkshop.ProgressFileName(spanish.Id).Contains("hearthline_margin_tale", StringComparison.Ordinal));
            Assert.NotEqual(
                CampaignWorkshop.ProgressFileName(spanish.Id),
                Path.GetFileName("campaign_progress.json"));

            var mission = spanish.Catalog.GetMission("hearthline_margin.01");
            var scenario = spanish.GetScenarioForMission(mission);
            Assert.Equal(2, scenario.CameraShots.Count);
            Assert.Contains(scenario.CameraShots, shot => shot.Mode == CameraShotMode.Spline && shot.Keyframes!.Count >= 2);
            Assert.Contains(scenario.CameraShots, shot => shot.Mode == CameraShotMode.UnitPov &&
                                                         shot.Target?.Kind == StoryCameraTargetKind.Tag &&
                                                         shot.Target.Tag == "margin_scout");
            Assert.NotEmpty(scenario.StoryBarks);
            Assert.Contains(scenario.StoryBarks, bark => bark.PortraitOrFlipbookId == "units_unwritten_skirmisher");
            Assert.Contains(scenario.StorySequences, sequence => sequence.Id == "intro");
            Assert.Equal("margin_ilse", scenario.Story!.CastList.Single(cast => cast.DisplayName == "Mender Ilse").PortraitId);

            var setups = mission.CreatePlayerSetups(scenario);
            Assert.Equal(2, setups.Length);
            var flagProgress = new CampaignProgress();
            flagProgress.MarkCompleted("earthans.01");
            var match = new MatchSimulation(
                content.Catalog,
                scenario,
                setups,
                table,
                TestData.LoadMovementSettings(),
                campaignDifficulty: CampaignDifficulty.Standard,
                initialLedgerFlags: flagProgress.BuildCampaignLedgerFlags(),
                launchMode: "campaign");
            var state = new CampaignMissionState(mission, match);
            var ticks = 0;
            while (!state.IsVictory && !state.IsDefeat && ticks < 300)
            {
                match.Step();
                ticks++;
            }

            Assert.True(state.IsVictory, $"Showcase mission did not reach victory (defeat={state.IsDefeat}, ticks={ticks}).");
            Assert.False(state.IsDefeat);
            Assert.NotNull(state.ResolvedOutcome);
            Assert.Equal("hearthline_margin.02", state.ResolvedOutcome!.NextMissionId);
            Assert.NotEqual(MatchOutcome.Ongoing, match.Outcome);
        }
        finally
        {
            if (Directory.Exists(installRoot))
            {
                Directory.Delete(installRoot, recursive: true);
            }
        }
    }
}
