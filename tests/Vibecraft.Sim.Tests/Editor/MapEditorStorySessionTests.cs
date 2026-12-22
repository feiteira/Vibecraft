using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Editor;

public class MapEditorStorySessionTests
{
    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "vibecraft-editor-story-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static MapEditorSession CreateStorySession()
    {
        var session = new MapEditorSession();
        session.NewMap("story_session", "Story Session", 32, 20, "origin_land");
        session.Document.Starts.Add(new StartLocation(0, new Vec2(4f, 10f)));
        session.Document.Starts.Add(new StartLocation(1, new Vec2(27f, 10f)));
        session.Document.Nodes.Add(new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(2f, 2f), 900));
        session.Document.Nodes.Add(new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2f, 17f), 1200));
        session.Document.PlayerSlots.Add(new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human));
        session.Document.PlayerSlots.Add(new ScenarioPlayerSlotDefinition(1, "choir", 1, ScenarioSlotController.Scripted));
        return session;
    }

    [Fact]
    public void MissionStory_SetClearAndUndoRedo_RestoresExactDocument()
    {
        var session = CreateStorySession();
        var before = session.Document.ToJson();

        var story = new StoryMissionDefinition(
            "earthans.test",
            "earthans",
            "ACT I",
            1,
            "The Test Mission",
            "Hold the line and remember.",
            "earthans",
            "choir",
            Subtitle: "A Story Studio Session",
            StoryRecap: "Previously...",
            LevelKind: "defense",
            HingeEventId: "hinge.ashfall",
            ParTicks: 1200,
            AllyRace: "rorgh",
            EnemyRace2: "unwritten",
            AlliedAi: new[] { "slot:2" },
            AiDifficulty: "normal",
            EnemyAiCount: 2,
            AllowRaceChoice: true,
            DifficultyScaling: new CampaignDifficultyScaling(
                Story: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 0.8f),
                Standard: new CampaignDifficultyTierScaling(),
                Veteran: new CampaignDifficultyTierScaling(EnemyDamageMultiplier: 1.25f),
                Master: new CampaignDifficultyTierScaling(EnemyHpMultiplier: 1.5f, HeroDurabilityMultiplier: 0.9f)),
            StartingResources: new StoryStartingResources(500, 100, 300, 50),
            StartingForces: new StoryStartingForces(
                new[] { "earthans.artisan" },
                new[] { "choir.wolfpack" },
                new[] { "rorgh.pilgrim" },
                new[] { "unwritten.skirmisher" }),
            FailOnHeadquartersLoss: true,
            Outcomes: new[]
            {
                new StoryOutcomeDefinition(
                    "ideal",
                    "Ideal",
                    "Ideal ending",
                    new[] { "obj_primary" },
                    "earthans.test.2",
                    new Dictionary<string, int> { ["memory_kept"] = 1 }),
                new StoryOutcomeDefinition("fallback", "Fallback", "Fallback ending", Array.Empty<string>())
            },
            RequiresMissions: new[] { "earthans.01" },
            Cast: new[]
            {
                new CampaignStoryCastMember("ye", "Archivist Ye", "archivist_ye", "units/earthans_artisan", "advisor", "#f0c674")
            },
            Mastery: new StoryMasteryDefinition(1200, "obj_primary", true));

        session.SetMissionStory(story);
        Assert.True(session.IsDirty);
        Assert.Equal(story, session.Document.Story);
        Assert.Equal(3, session.Document.EffectiveFormatVersion);
        Assert.True(session.Document.HasV3Content);

        var withStory = session.Document.ToJson();
        Assert.True(session.Undo());
        Assert.Equal(before, session.Document.ToJson());
        Assert.Null(session.Document.Story);
        Assert.True(session.Redo());
        Assert.Equal(withStory, session.Document.ToJson());
        Assert.Equal("earthans.test", session.Document.Story!.MissionId);

        session.ClearMissionStory();
        Assert.Null(session.Document.Story);
        Assert.True(session.Undo());
        Assert.Equal("earthans.test", session.Document.Story!.MissionId);

        // Full JSON round-trip preserves every story field.
        var tempDir = CreateTempDirectory();
        try
        {
            var path = Path.Combine(tempDir, "story.vcmap.json");
            session.Save(path);
            var reopened = new MapEditorSession();
            reopened.LoadFromFile(path, TestData.DataRoot);
            Assert.Equal(session.Document.ToJson(), reopened.Document.ToJson());
            Assert.Equal(story.MissionId, reopened.Document.Story!.MissionId);
            Assert.Equal("hinge.ashfall", reopened.Document.Story.HingeEventId);
            Assert.Equal(2, reopened.Document.Story.OutcomeList.Count);
            Assert.Equal("archivist_ye", reopened.Document.Story.CastList[0].PortraitId);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void PlayerRoster_SetClearAndUndoRedo()
    {
        var session = CreateStorySession();
        var before = session.Document.ToJson();
        var roster = new ScenarioRosterRestriction(
            new[] { "earthans.artisan", "earthans.banner_guard" },
            new[] { "earthans.chancery" },
            new[] { "earthans.attack_1" },
            new[] { "earthans.drill_yard" });

        session.SetPlayerRoster(0, roster);
        Assert.Equal(roster.Units, session.GetPlayerRoster(0)!.Units);
        Assert.Equal(roster.Buildings, session.GetPlayerRoster(0)!.Buildings);
        Assert.True(session.IsDirty);
        Assert.True(session.UndoDepth > 0);
        session.SetPlayerRoster(0, null);
        Assert.Null(session.GetPlayerRoster(0));
        Assert.True(session.Undo());
        Assert.Equal(roster.Units, session.GetPlayerRoster(0)!.Units);
        Assert.True(session.Undo());
        Assert.Equal(before, session.Document.ToJson());
        Assert.True(session.Redo());
        Assert.Equal(roster.Units, session.GetPlayerRoster(0)!.Units);

        // Setting a roster for a slot that does not yet exist creates the slot.
        session.SetPlayerRoster(3, new ScenarioRosterRestriction(Units: new[] { "choir.forager" }));
        Assert.NotNull(session.GetPlayerRoster(3));
        Assert.Contains(session.Document.PlayerSlots, slot => slot.Slot == 3);
    }

    [Fact]
    public void Objectives_AllThirteenKinds_UpsertRemoveUndoRedoAndRoundTrip()
    {
        var session = CreateStorySession();
        var kinds = Enum.GetValues<StoryObjectiveKind>();
        Assert.Equal(13, kinds.Length);
        foreach (var kind in kinds)
        {
            var objective = new StoryObjectiveDefinition(
                $"obj_{kind.ToString().ToLowerInvariant()}",
                $"Description for {kind}",
                kind,
                Primary: kind != StoryObjectiveKind.CustomCounter,
                TargetTicks: kind == StoryObjectiveKind.SurviveTicks ? 300 : 0,
                TargetCount: kind is StoryObjectiveKind.KillEnemyUnits or StoryObjectiveKind.CustomCounter ? 3 : 0,
                UnitTypeId: kind == StoryObjectiveKind.ProduceEntity ? "earthans.banner_guard" : null,
                BuildingTypeId: null,
                UpgradeId: kind == StoryObjectiveKind.ProduceEntity ? "earthans.attack_1" : null,
                TargetTag: $"tag_{kind}",
                AreaId: kind is StoryObjectiveKind.ReachArea or StoryObjectiveKind.Capture or StoryObjectiveKind.Escort ? "gate" : null,
                RegionCenter: new Vec2(10f, 8f),
                RegionRadius: 2.5f,
                VariableName: kind == StoryObjectiveKind.CustomCounter ? "cores_saved" : null,
                CounterLabel: kind == StoryObjectiveKind.CustomCounter ? "Cores" : null,
                Requires: kind == StoryObjectiveKind.CustomCounter ? new[] { "obj_killenemyunits" } : null,
                FailOnLoss: true,
                RequireBothPlayers: kind == StoryObjectiveKind.ProtectTaggedUnits,
                AssignedPlayerSlot: 0,
                Hidden: false,
                ShowProgressBar: true);
            session.UpsertObjective(objective);
            Assert.Equal(objective, session.Document.Objectives.Single(item => item.Id == objective.Id));
        }

        Assert.Equal(13, session.Document.Objectives.Count);
        var beforeRemove = session.Document.ToJson();
        session.RemoveObjective("obj_customcounter");
        Assert.Equal(12, session.Document.Objectives.Count);
        Assert.True(session.Undo());
        Assert.Equal(beforeRemove, session.Document.ToJson());
        Assert.True(session.Redo());
        Assert.Equal(12, session.Document.Objectives.Count);

        var tempDir = CreateTempDirectory();
        try
        {
            var path = Path.Combine(tempDir, "objectives.vcmap.json");
            session.Save(path);
            var reopened = new MapEditorSession();
            reopened.LoadFromFile(path, TestData.DataRoot);
            Assert.Equal(session.Document.ToJson(), reopened.Document.ToJson());
            Assert.Equal(12, reopened.Document.Objectives.Count);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void CameraShots_AllEightModes_SplinePoVRatiosUndoRedoAndRoundTrip()
    {
        var session = CreateStorySession();
        session.Document.PreplacedUnits.Add(new PreplacedUnitDefinition(
            "hero", 0, "earthans.banner_guard", new Vec2(6f, 9f), "hero", "idle", "Han Rui",
            StoryUnitRole.Hero, false, StoryRevivePolicy.RetreatAndRecover, 1f, 1f, 90f));
        session.Document.Areas.Add(new MapAreaDefinition("gate", "Gate", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(12f, 9f), 2f));

        var modes = Enum.GetValues<CameraShotMode>();
        Assert.Equal(8, modes.Length);
        foreach (var mode in modes)
        {
            var keyframes = mode is CameraShotMode.Spline or CameraShotMode.Dolly
                ? new[]
                {
                    new CameraKeyframeDefinition(0f, new Vec3(0, 10, 10), new Vec3(12, 0, 9), 50f),
                    new CameraKeyframeDefinition(0.5f, new Vec3(6, 12, 12), new Vec3(12, 0, 9), 48f, 2f),
                    new CameraKeyframeDefinition(1f, new Vec3(14, 9, 8), new Vec3(12, 0, 9), 45f)
                }
                : null;
            var shot = new CameraShotDefinition(
                $"shot_{mode.ToString().ToLowerInvariant()}",
                $"{mode} Shot",
                mode,
                Target: mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder
                    ? new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: "hero")
                    : new StoryCameraTarget(StoryCameraTargetKind.Area, AreaId: "gate"),
                LookAt: new StoryCameraTarget(StoryCameraTargetKind.Prop, PropId: "landmark"),
                Keyframes: keyframes,
                Yaw: 45f,
                Pitch: -30f,
                Roll: 1f,
                Offset: new Vec3(0, 2, 4),
                Distance: 7f,
                EyeHeightRatio: 0.82f,
                EyeHeightOverride: mode == CameraShotMode.UnitPov ? 1.5f : null,
                ForwardOffset: 0.25f,
                Fov: 55f,
                DurationTicks: 90,
                BlendTicks: 12,
                Ease: CameraEase.Cubic,
                Follow: true,
                Shake: true,
                IgnoreFog: true,
                Letterbox: true,
                SuppressHud: true,
                PipInset: true,
                DialogueAnchor: "bottom",
                FallbackShotId: "shot_fixed");
            session.UpsertCameraShot(shot);
            Assert.Equal(shot, session.Document.CameraShots.Single(item => item.Id == shot.Id));
        }

        Assert.Equal(8, session.Document.CameraShots.Count);
        Assert.Equal(0.82f, session.Document.CameraShots[0].EyeHeightRatio);
        var beforeRemove = session.Document.ToJson();
        session.RemoveCameraShot("shot_orbit");
        Assert.Equal(7, session.Document.CameraShots.Count);
        Assert.True(session.Undo());
        Assert.Equal(beforeRemove, session.Document.ToJson());
        Assert.True(session.Redo());
        Assert.Equal(7, session.Document.CameraShots.Count);

        var tempDir = CreateTempDirectory();
        try
        {
            var path = Path.Combine(tempDir, "shots.vcmap.json");
            session.Save(path);
            var reopened = new MapEditorSession();
            reopened.LoadFromFile(path, TestData.DataRoot);
            Assert.Equal(session.Document.ToJson(), reopened.Document.ToJson());
            var spline = reopened.Document.CameraShots.Single(shot => shot.Mode == CameraShotMode.Spline);
            Assert.Equal(3, spline.Keyframes!.Count);
            Assert.Equal(55f, spline.Fov);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void StorySequences_AllTwentySixStepKinds_ConditionsChoicesChoreographyUndoRedo()
    {
        var session = CreateStorySession();
        var stepKinds = Enum.GetValues<StorySequenceStepKind>();
        Assert.Equal(26, stepKinds.Length);
        var steps = new List<StorySequenceStepDefinition>();
        var index = 0;
        foreach (var kind in stepKinds)
        {
            steps.Add(new StorySequenceStepDefinition(
                kind,
                index,
                Condition: index % 2 == 0
                    ? new StoryStepCondition(
                        index % 4 == 0 ? StoryStepConditionKind.IfCampaignFlag : StoryStepConditionKind.IfDifficulty,
                        VariableName: "flag_a",
                        FlagName: "hinge_choice",
                        Value: 1,
                        Difficulty: CampaignDifficulty.Veteran)
                    : null,
                Speaker: kind == StorySequenceStepKind.Dialogue ? "Ye" : null,
                Text: kind switch
                {
                    StorySequenceStepKind.Dialogue => "Hold the gate.",
                    StorySequenceStepKind.Choice => "Which path?",
                    _ => null
                },
                PortraitOrFlipbookId: kind == StorySequenceStepKind.Dialogue ? "archivist_ye" : null,
                DurationTicks: kind is StorySequenceStepKind.Dialogue or StorySequenceStepKind.Wait ? 30 : 0,
                ShotId: kind == StorySequenceStepKind.CameraShot ? "shot_fixed" : null,
                Enabled: true,
                Color: kind == StorySequenceStepKind.Fade ? "#000000" : null,
                SfxId: kind == StorySequenceStepKind.Sfx ? "dialog" : null,
                Mood: kind == StorySequenceStepKind.MusicMood ? StoryMusicMood.Cinematic : null,
                Biome: kind == StorySequenceStepKind.Atmosphere ? "origin_land" : null,
                QuietIntensity: kind == StorySequenceStepKind.Atmosphere ? 0.4f : 0f,
                VfxKind: kind == StorySequenceStepKind.VfxCue ? StoryVfxKind.Beam : null,
                TargetId: "hero",
                TargetTag: "hero_tag",
                UnitId: "hero",
                LookAtAreaId: "gate",
                LookAtPoint: new Vec2(12f, 9f),
                Clip: kind == StorySequenceStepKind.UnitAnimate ? StoryAnimationClip.Cast : null,
                Path: kind == StorySequenceStepKind.UnitMovePath ? new[] { new Vec2(7f, 9f), new Vec2(12f, 9f) } : null,
                Invulnerable: kind == StorySequenceStepKind.SetUnitInvulnerable,
                Owner: kind is StorySequenceStepKind.TransferOwnership or StorySequenceStepKind.SetAiPaused ? "slot:1" : null,
                Paused: kind == StorySequenceStepKind.SetAiPaused,
                ObjectiveId: "obj_primary",
                VariableName: "chosen_path",
                Op: "set",
                Value: 2,
                FlagName: "hinge_choice",
                AreaId: "gate",
                TerrainKind: kind == StorySequenceStepKind.ModifyTerrain ? TerrainKind.Bridge : null,
                StrandedPolicy: StrandedUnitPolicy.Rescue,
                QuietZoneId: "quiet_zone",
                Action: kind == StorySequenceStepKind.SetQuietZone ? "expand" : kind == StorySequenceStepKind.UnlockRoster ? "units" : null,
                OptionsIds: kind == StorySequenceStepKind.Choice ? new[] { "a", "b" } : null,
                RosterIds: kind == StorySequenceStepKind.UnlockRoster ? new[] { "earthans.artisan" } : null,
                RosterKind: kind == StorySequenceStepKind.UnlockRoster ? "units" : null,
                Options: kind == StorySequenceStepKind.Choice
                    ? new[]
                    {
                        new StoryChoiceOption(
                            "a",
                            "Open the gate",
                            "Mercy route",
                            new StoryVariableAssignment("chosen_path", 1),
                            new StoryFlagAssignment("hinge_choice", 1),
                            "follow_up"),
                        new StoryChoiceOption("b", "Close it", "Fallback route")
                    }
                    : null));
            index++;
        }

        var sequence = new StorySequenceDefinition(
            "all_steps",
            "All 26 Steps",
            Skippable: true,
            LockInput: true,
            HoldSimulation: true,
            PauseAi: false,
            Steps: steps);
        session.UpsertStorySequence(sequence);
        Assert.Equal(26, session.Document.StorySequences.Single().StepList.Count);
        Assert.Equal(2, session.Document.StorySequences.Single().StepList
            .Single(step => step.Kind == StorySequenceStepKind.Choice).Options!.Count);

        var beforeRemove = session.Document.ToJson();
        session.RemoveStorySequence("all_steps");
        Assert.Empty(session.Document.StorySequences);
        Assert.True(session.Undo());
        Assert.Equal(beforeRemove, session.Document.ToJson());
        Assert.True(session.Redo());
        Assert.Empty(session.Document.StorySequences);

        var shortSequence = new StorySequenceDefinition("intro", "Intro", Steps: new[]
        {
            new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "Ye", Text: "Welcome.")
        });
        session.UpsertStorySequence(shortSequence);
        Assert.Single(session.Document.StorySequences);
        var tempDir = CreateTempDirectory();
        try
        {
            var path = Path.Combine(tempDir, "sequences.vcmap.json");
            session.Save(path);
            var reopened = new MapEditorSession();
            reopened.LoadFromFile(path, TestData.DataRoot);
            Assert.Equal(session.Document.ToJson(), reopened.Document.ToJson());
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void BarksPropsQuietZones_AndStoryUnits_UndoRedoDirtyAndRoundTrip()
    {
        var session = CreateStorySession();
        var before = session.Document.ToJson();

        var bark = new StoryBarkDefinition(
            "bark_hero",
            StoryBarkEventKind.HeroLowHp,
            "Ye",
            "Han Rui is falling back!",
            "hero_tag",
            "archivist_ye",
            160,
            450,
            2,
            new StoryStepCondition(StoryStepConditionKind.IfDifficulty, Difficulty: CampaignDifficulty.Veteran));
        session.UpsertStoryBark(bark);
        Assert.Equal(bark, session.Document.StoryBarks.Single());
        Assert.True(session.IsDirty);
        var afterBark = session.Document.ToJson();
        session.RemoveStoryBark("bark_hero");
        Assert.Empty(session.Document.StoryBarks);
        Assert.True(session.Undo());
        Assert.Equal(afterBark, session.Document.ToJson());

        var prop = new MapPropDefinition(
            "platform_theta",
            "monolith",
            new Vec2(12f, 9f),
            45f,
            1.5f,
            true,
            "hinge_anchor",
            "Platform Theta",
            "#55d6ff");
        session.UpsertNarrativeProp(prop);
        Assert.Equal(prop, session.Document.Props.Single());
        var afterProp = session.Document.ToJson();
        session.RemoveNarrativeProp("platform_theta");
        Assert.Empty(session.Document.Props);
        Assert.True(session.Undo());
        Assert.Equal(afterProp, session.Document.ToJson());

        var quietZone = new QuietZoneDefinition(
            "quiet_breach",
            "Quiet Breach",
            MapAreaShape.Circle,
            new Vec2(18f, 10f),
            Vec2.Zero,
            Vec2.Zero,
            3.5f,
            true,
            QuietZoneEffect.UnhappeningDot,
            0.75f,
            0.05f,
            6f,
            "hinge_anchor");
        session.UpsertQuietZone(quietZone);
        Assert.Equal(quietZone, session.Document.QuietZones.Single());
        var afterQuiet = session.Document.ToJson();
        session.RemoveQuietZone("quiet_breach");
        Assert.Empty(session.Document.QuietZones);
        Assert.True(session.Undo());
        Assert.Equal(afterQuiet, session.Document.ToJson());

        // Extend Place/UpsertPreplacedUnit for story metadata.
        session.UpsertPreplacedUnit(
            "hero_ye",
            0,
            "earthans.banner_guard",
            new Vec2(5f, 9f),
            "hero_tag",
            "hold",
            displayName: "Archivist Ye",
            storyRole: StoryUnitRole.Hero,
            invulnerable: true,
            revivePolicy: StoryRevivePolicy.BleedoutRescue,
            hpMultiplier: 1.5f,
            damageMultiplier: 1.25f,
            facingDeg: 135f,
            bossPhases: new[] { new BossPhaseDefinition("Phase 2", 0.5f) });
        var unit = session.Document.PreplacedUnits.Single(unit => unit.Id == "hero_ye");
        Assert.Equal("Archivist Ye", unit.DisplayName);
        Assert.Equal(StoryUnitRole.Hero, unit.StoryRole);
        Assert.True(unit.Invulnerable);
        Assert.Equal(StoryRevivePolicy.BleedoutRescue, unit.RevivePolicy);
        Assert.Equal(1.5f, unit.HpMultiplier);
        Assert.Equal(1.25f, unit.DamageMultiplier);
        Assert.Equal(135f, unit.FacingDeg);
        Assert.Single(unit.BossPhases!);

        var afterAll = session.Document.ToJson();
        while (session.CanUndo)
        {
            session.Undo();
        }

        Assert.Equal(before, session.Document.ToJson());
        Assert.True(session.Redo());
        Assert.True(session.Redo());
        Assert.True(session.Redo());
        Assert.True(session.Redo());
        Assert.Equal(afterAll, session.Document.ToJson());

        var tempDir = CreateTempDirectory();
        try
        {
            var path = Path.Combine(tempDir, "world.vcmap.json");
            session.Save(path);
            var reopened = new MapEditorSession();
            reopened.LoadFromFile(path, TestData.DataRoot);
            Assert.Equal(session.Document.ToJson(), reopened.Document.ToJson());
            var reopenedUnit = reopened.Document.PreplacedUnits.Single(unit => unit.Id == "hero_ye");
            Assert.Equal(StoryUnitRole.Hero, reopenedUnit.StoryRole);
            Assert.Equal(StoryRevivePolicy.BleedoutRescue, reopenedUnit.RevivePolicy);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void CampaignManifestIntermissionDoctrine_UndoRedoAndPackExportImport()
    {
        var session = CreateStorySession();
        var story = new StoryMissionDefinition(
            "custom.01",
            "custom",
            "ACT I",
            1,
            "Custom Beginning",
            "Briefing.",
            "earthans",
            "choir",
            Outcomes: new[]
            {
                new StoryOutcomeDefinition("win", "Win", "Won", Array.Empty<string>())
            });
        session.SetMissionStory(story);
        var manifest = new CampaignManifestDefinition(
            SchemaVersion: 2,
            Title: "Test Pack",
            Author: "Unit Tests",
            Version: "1.0.0",
            Description: "A campaign pack",
            Missions: new[]
            {
                new CampaignManifestMission("custom.01", "story_session", "custom", "ACT I", 1, "earthans")
            },
            HingeEvents: new[]
            {
                new HingeEventDefinition(
                    "hinge.theta",
                    "Platform Theta",
                    "A shared landmark",
                    new[] { new HingeEventPerspective("custom.01", "earthans") },
                    new[] { "hinge_anchor" })
            });
        session.SetCampaignManifest(manifest);
        Assert.Equal("Test Pack", session.CampaignManifest!.Title);
        var afterManifest = session.Document.ToJson();
        var manifestJson = System.Text.Json.JsonSerializer.Serialize(session.CampaignManifest);

        var intermission = new CampaignIntermissionDefinition(
            "custom.deck",
            "earthans",
            "Between missions",
            new StoryStepCondition(StoryStepConditionKind.IfCampaignFlag, FlagName: "memory_kept", Value: 1),
            new[] { "conversation_a" });
        session.UpsertCampaignIntermission(intermission);
        Assert.Single(session.CampaignManifest!.Intermissions!);
        Assert.True(session.Undo());
        Assert.Empty(session.CampaignManifest!.Intermissions ?? Array.Empty<CampaignIntermissionDefinition>());
        Assert.True(session.Redo());
        Assert.Single(session.CampaignManifest!.Intermissions!);

        var doctrine = new CampaignDoctrineDefinition(
            "earthans.custom",
            "earthans",
            1,
            "Custom Doctrine",
            "Choose a path.",
            new[]
            {
                new CampaignDoctrineOption(
                    "earthans.custom.a",
                    "Option A",
                    "Bonus A",
                    new Dictionary<string, float> { ["attack_damage_multiplier"] = 1.1f }),
                new CampaignDoctrineOption("earthans.custom.b", "Option B", "Bonus B", new Dictionary<string, float>())
            },
            "Complete mission 01");
        session.UpsertCampaignDoctrine(doctrine);
        Assert.Single(session.CampaignManifest!.Doctrines!);
        Assert.True(session.Undo());
        Assert.Empty(session.CampaignManifest!.Doctrines ?? Array.Empty<CampaignDoctrineDefinition>());
        Assert.True(session.Redo());
        Assert.Single(session.CampaignManifest!.Doctrines!);

        var staleDocJson = session.Document.ToJson();
        Assert.Equal(afterManifest, staleDocJson);
        Assert.Equal(manifestJson, System.Text.Json.JsonSerializer.Serialize(session.CampaignManifest with
        {
            Intermissions = null,
            Doctrines = null
        }));

        var tempDir = CreateTempDirectory();
        try
        {
            var packPath = Path.Combine(tempDir, "test_campaign.vccamp");
            session.ExportCampaignPack(packPath);
            Assert.True(File.Exists(packPath));
            var bytes = File.ReadAllBytes(packPath);
            var validation = CampaignPackArchive.Validate(bytes);
            Assert.True(validation.Ok, string.Join("; ", validation.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));

            var reopened = new MapEditorSession();
            var pack = reopened.ImportCampaignPack(packPath, dataRoot: TestData.DataRoot);
            Assert.Equal("Test Pack", reopened.CampaignManifest!.Title);
            Assert.Equal("story_session", reopened.Document.Id);
            Assert.Equal("custom.01", reopened.Document.Story!.MissionId);
            Assert.False(reopened.IsDirty);
            Assert.False(reopened.CanUndo);
            Assert.Single(pack.Maps);

            // Direct byte export helper also carries the current map.
            var exportedBytes = session.ExportCampaignPack();
            Assert.True(CampaignPackArchive.Validate(exportedBytes).Ok);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void InvalidRosterSlot_ThrowsArgumentOutOfRange()
    {
        var session = CreateStorySession();
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SetPlayerRoster(-1, null));
    }
}
