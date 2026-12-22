using System.IO.Compression;
using System.Text;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Editor;

public class MapValidatorStoryTests
{
    private static MapDocument BaseDocument(string id = "validator_v3", string layout = "campaign")
    {
        var document = MapDocument.CreateBlank(id, "Validator V3", 24, 16, "origin_land");
        document.FormatVersion = 3;
        document.Starts.Add(new StartLocation(0, new Vec2(3.5f, 8.5f)));
        document.Starts.Add(new StartLocation(1, new Vec2(20.5f, 8.5f)));
        document.Nodes.Add(new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900));
        document.Nodes.Add(new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 14.5f), 1200));
        document.Nodes.Add(new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900));
        document.Nodes.Add(new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(21.5f, 14.5f), 1200));
        document.PlayerSlots.Add(new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human));
        document.PlayerSlots.Add(new ScenarioPlayerSlotDefinition(1, "earthans", 1, ScenarioSlotController.Scripted));
        document.Metadata = new MapMetadata(Layout: layout, Symmetry: "none", Author: "Test");
        return document;
    }

    private static MapValidationReport Validate(MapDocument document) =>
        MapValidator.Validate(document, TestData.LoadMatchContent().Catalog, TestData.LoadMovementTable());

    [Fact]
    public void StoryMetadata_ObjectivesCameraChoreographyAndTriggerErrorsAreReported()
    {
        var document = BaseDocument();
        document.PlayerSlots[1] = document.PlayerSlots[1] with { DefaultRace = "choir" };
        document.Areas.Add(new MapAreaDefinition("gate", "Gate", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(12f, 7f), 2f));
        document.QuietZones.Add(new QuietZoneDefinition("zone", "Zone", MapAreaShape.Circle, new Vec2(12f, 10f), Vec2.Zero, Vec2.Zero, 2f));
        document.Props.Add(new MapPropDefinition("prop", "monolith", new Vec2(12f, 4f), 0f, 1f, true));
        document.PreplacedUnits.Add(new PreplacedUnitDefinition("hero", 0, "earthans.banner_guard", new Vec2(6f, 7f), "hero_tag"));
        document.CameraShots.Add(new CameraShotDefinition(
            "shot_ok", "Ok", CameraShotMode.Fixed,
            new StoryCameraTarget(StoryCameraTargetKind.Area, AreaId: "gate")));
        document.CameraShots.Add(new CameraShotDefinition(
            "shot_bad_spline", "Bad Spline", CameraShotMode.Spline,
            Keyframes: new[]
            {
                new CameraKeyframeDefinition(0f, new Vec3(0, 5, 5), new Vec3(10, 0, 7), 50f)
            }));
        document.CameraShots.Add(new CameraShotDefinition(
            "shot_bad_pov", "Bad POV", CameraShotMode.UnitPov));
        document.CameraShots.Add(new CameraShotDefinition(
            "shot_bad_target", "Bad Target", CameraShotMode.Fixed,
            new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: "missing_unit"),
            FallbackShotId: "missing_shot"));

        document.Story = new StoryMissionDefinition(
            "bad.mission",
            "earthans",
            "ACT I",
            1,
            "Bad Mission",
            "Briefing",
            "unknown_race",
            "choir",
            AiDifficulty: "impossible",
            EnemyAiCount: 0,
            Outcomes: new[]
            {
                new StoryOutcomeDefinition("only", "Only", "No fallback", new[] { "missing_obj" }),
                new StoryOutcomeDefinition("fail", "Fail", "No fallback", new[] { "missing_obj2" })
            },
            ParTicks: 100,
            Mastery: new StoryMasteryDefinition(200));

        document.Objectives.Add(new StoryObjectiveDefinition(
            "counter", "Counter", StoryObjectiveKind.CustomCounter, false, 0, 3, VariableName: "cores"));
        document.Objectives.Add(new StoryObjectiveDefinition(
            "needs_missing", "Missing", StoryObjectiveKind.ReachArea, false, 0, 1, AreaId: "missing_area"));
        document.Objectives.Add(new StoryObjectiveDefinition(
            "bad_unit", "Bad Unit", StoryObjectiveKind.ProduceEntity, false, 0, 1, UnitTypeId: "unknown.unit"));
        document.Objectives.Add(new StoryObjectiveDefinition(
            "cycle_a", "Cycle A", StoryObjectiveKind.KillEnemyUnits, false, 0, 1, Requires: new[] { "cycle_b" }));
        document.Objectives.Add(new StoryObjectiveDefinition(
            "cycle_b", "Cycle B", StoryObjectiveKind.KillEnemyUnits, false, 0, 1, Requires: new[] { "cycle_a" }));

        document.StorySequences.Add(new StorySequenceDefinition(
            "bad_sequence",
            "Bad Sequence",
            Skippable: false,
            LockInput: true,
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "Ye", Text: new string('x', 230)),
                new StorySequenceStepDefinition(StorySequenceStepKind.CameraShot, 0, ShotId: "missing_shot"),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitFace, 0, TargetTag: "missing_tag", LookAtPoint: new Vec2(1f, 1f)),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetCampaignFlag, 0, FlagName: ""),
                new StorySequenceStepDefinition(StorySequenceStepKind.ModifyTerrain, 0, AreaId: "missing_area", TerrainKind: TerrainKind.Land),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetQuietZone, 0, QuietZoneId: "missing_zone", Action: "enable"),
                new StorySequenceStepDefinition(StorySequenceStepKind.Wait, 200, DurationTicks: 10)
            }));
        document.StoryBarks.Add(new StoryBarkDefinition(
            "long_bark", StoryBarkEventKind.HeroLowHp, "Ye", new string('y', 230)));

        document.Triggers.Add(new MapTriggerDefinition(
            "bad_trigger",
            "Bad Trigger",
            Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.CampaignFlagCompare, VariableName: "never_set", Operator: ComparisonOperator.Equal, Value: 1),
                new TriggerConditionDefinition(TriggerConditionKind.QuietZoneState, TargetId: "missing_zone", StateToken: "active"),
                new TriggerConditionDefinition(TriggerConditionKind.DifficultyCompare, StateToken: "bogus")
            },
            Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.SetCampaignFlag, VariableOp: "set", Value: 2),
                new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "missing_sequence"),
                new TriggerTaskDefinition(TriggerTaskKind.CameraShot, TargetId: "missing_shot"),
                new TriggerTaskDefinition(TriggerTaskKind.PlayBark, TargetId: "missing_bark"),
                new TriggerTaskDefinition(TriggerTaskKind.UnlockRoster, StateToken: "units"),
                new TriggerTaskDefinition(TriggerTaskKind.ModifyTerrain, TargetAreaId: "missing_area", StateToken: "deep"),
                new TriggerTaskDefinition(TriggerTaskKind.ChoreographUnits, StateToken: "face", Tag: "missing_tag"),
                new TriggerTaskDefinition(TriggerTaskKind.SetQuietZone, TargetId: "missing_zone", StateToken: "enable"),
                new TriggerTaskDefinition(TriggerTaskKind.ShowDialogue, Text: new string('z', 230))
            }));

        document.PlayerSlots[0] = document.PlayerSlots[0] with
        {
            Roster = new ScenarioRosterRestriction(
                Units: new[] { "earthans.banner_guard" },
                Buildings: Array.Empty<string>(),
                Upgrades: Array.Empty<string>(),
                Addons: Array.Empty<string>())
        };
        document.PlayerSlots[1] = document.PlayerSlots[1] with
        {
            Roster = new ScenarioRosterRestriction(
                Buildings: new[] { "choir.cloud_roost" },
                Units: new[] { "choir.wolfpack" })
        };

        var report = Validate(document);
        var codes = report.Issues.Select(issue => issue.Code).ToHashSet();
        Assert.False(report.Ok);
        Assert.Contains("story-race", codes);
        Assert.Contains("story-enemy-ai-count", codes);
        Assert.Contains("story-ai-difficulty", codes);
        Assert.Contains("story-outcome-fallback", codes);
        Assert.Contains("story-outcome-objective", codes);
        Assert.Contains("story-par-ticks-mismatch", codes);
        Assert.Contains("objective-counter-writer", codes);
        Assert.Contains("objective-area-missing", codes);
        Assert.Contains("objective-unit-type", codes);
        Assert.Contains("objective-requires-cycle", codes);
        Assert.Contains("camera-keyframes", codes);
        Assert.Contains("camera-target-required", codes);
        Assert.Contains("camera-target-missing", codes);
        Assert.Contains("camera-fallback-missing", codes);
        Assert.Contains("subtitle-length", codes);
        Assert.Contains("sequence-lock-long", codes);
        Assert.Contains("sequence-shot-missing", codes);
        Assert.Contains("choreography-target-missing", codes);
        Assert.Contains("campaign-flag-missing", codes);
        Assert.Contains("sequence-area-missing", codes);
        Assert.Contains("sequence-quiet-zone-missing", codes);
        Assert.Contains("campaign-flag-unknown", codes);
        Assert.Contains("trigger-sequence-missing", codes);
        Assert.Contains("trigger-camera-shot-missing", codes);
        Assert.Contains("trigger-bark-missing", codes);
        Assert.Contains("trigger-roster-ids", codes);
        Assert.Contains("trigger-quiet-zone-missing", codes);
        Assert.Contains("trigger-difficulty-token", codes);
        Assert.Contains("roster-producer", codes);
        Assert.Contains("roster-canopy", codes);
        Assert.Contains(report.Warnings, issue => issue.Code == "subtitle-length");
        Assert.Contains(report.Warnings, issue => issue.Code == "sequence-lock-long");
        Assert.Contains(report.Warnings, issue => issue.Code == "story-par-ticks-mismatch");
    }

    [Fact]
    public void StoryValidation_AcceptsValidV3StoryDocument()
    {
        var document = BaseDocument();
        document.PlayerSlots[1] = document.PlayerSlots[1] with { DefaultRace = "choir" };
        document.Areas.Add(new MapAreaDefinition("gate", "Gate", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(12f, 7f), 2f));
        document.QuietZones.Add(new QuietZoneDefinition("zone", "Zone", MapAreaShape.Circle, new Vec2(12f, 10f), Vec2.Zero, Vec2.Zero, 2f));
        document.Props.Add(new MapPropDefinition("prop", "monolith", new Vec2(12f, 4f)));
        document.PreplacedUnits.Add(new PreplacedUnitDefinition("hero", 0, "earthans.banner_guard", new Vec2(6f, 7f), "hero_tag"));
        document.CameraShots.Add(new CameraShotDefinition(
            "intro_shot", "Intro", CameraShotMode.Spline,
            new StoryCameraTarget(StoryCameraTargetKind.Tag, Tag: "hero_tag"),
            Keyframes: new[]
            {
                new CameraKeyframeDefinition(0f, new Vec3(0, 5, 5), new Vec3(6, 0, 7), 50f),
                new CameraKeyframeDefinition(1f, new Vec3(3, 5, 5), new Vec3(6, 0, 7), 45f)
            }));
        document.Story = new StoryMissionDefinition(
            "good.mission",
            "earthans",
            "ACT I",
            1,
            "Good Mission",
            "Briefing",
            "earthans",
            "choir",
            Outcomes: new[]
            {
                new StoryOutcomeDefinition("ideal", "Ideal", "Ideal", new[] { "reach" }, GrantLedgerFlags: new Dictionary<string, int> { ["flag.done"] = 1 }),
                new StoryOutcomeDefinition("fallback", "Fallback", "Fallback", Array.Empty<string>())
            });
        document.Objectives.Add(new StoryObjectiveDefinition(
            "reach", "Reach the gate", StoryObjectiveKind.ReachArea, true, 0, 1, AreaId: "gate", TargetTag: "hero_tag"));
        document.Objectives.Add(new StoryObjectiveDefinition(
            "counter", "Cores", StoryObjectiveKind.CustomCounter, false, 0, 2, VariableName: "cores"));
        document.StorySequences.Add(new StorySequenceDefinition(
            "intro",
            "Intro",
            Skippable: true,
            LockInput: true,
            HoldSimulation: true,
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.CameraShot, 0, ShotId: "intro_shot"),
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "Ye", Text: "Welcome."),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetCampaignFlag, 5, FlagName: "flag.done", Value: 1),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitFace, 5, TargetTag: "hero_tag", LookAtPoint: new Vec2(12f, 7f)),
                new StorySequenceStepDefinition(StorySequenceStepKind.ObjectiveAdd, 5, ObjectiveId: "reach"),
                new StorySequenceStepDefinition(StorySequenceStepKind.ModifyTerrain, 5, AreaId: "gate", TerrainKind: TerrainKind.Land),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetQuietZone, 5, QuietZoneId: "zone", Action: "enable"),
                new StorySequenceStepDefinition(StorySequenceStepKind.EndCameraShot, 10)
            }));
        document.StoryBarks.Add(new StoryBarkDefinition("bark", StoryBarkEventKind.HeroLowHp, "Ye", "Hold!"));
        document.Triggers.Add(new MapTriggerDefinition(
            "story_trigger",
            "Story Trigger",
            Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ObjectiveState, TargetId: "reach", StateToken: "active"),
                new TriggerConditionDefinition(TriggerConditionKind.QuietZoneState, TargetId: "zone", StateToken: "active")
            },
            Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.PlayStorySequence, TargetId: "intro"),
                new TriggerTaskDefinition(TriggerTaskKind.CameraShot, TargetId: "intro_shot"),
                new TriggerTaskDefinition(TriggerTaskKind.PlayBark, TargetId: "bark"),
                new TriggerTaskDefinition(TriggerTaskKind.UpdateObjectiveCounter, TargetId: "counter", VariableOp: "add", Value: 1),
                new TriggerTaskDefinition(TriggerTaskKind.ChoreographUnits, StateToken: "face", Tag: "hero_tag", TargetPosition: new Vec2(12f, 7f)),
                new TriggerTaskDefinition(TriggerTaskKind.UnlockRoster, StateToken: "units", Ids: new[] { "earthans.banner_guard" }, Owner: "slot:0"),
                new TriggerTaskDefinition(TriggerTaskKind.SetCampaignFlag, VariableName: "flag.done", VariableOp: "set", Value: 1),
                new TriggerTaskDefinition(TriggerTaskKind.ModifyTerrain, TargetAreaId: "gate", StateToken: "land", KillMode: "rescue"),
                new TriggerTaskDefinition(TriggerTaskKind.SetQuietZone, TargetId: "zone", StateToken: "enable")
            }));
        document.PlayerSlots[0] = document.PlayerSlots[0] with
        {
            Roster = new ScenarioRosterRestriction(
                Units: new[] { "earthans.banner_guard" },
                Buildings: new[] { "earthans.drill_hall", "earthans.chancery" },
                Upgrades: new[] { "earthans.attack_1" },
                Addons: Array.Empty<string>())
        };
        document.PlayerSlots[1] = document.PlayerSlots[1] with
        {
            Roster = new ScenarioRosterRestriction(
                Units: new[] { "choir.wolfpack" },
                Buildings: new[] { "choir.hearthroot", "choir.brood_grove" })
        };

        var report = Validate(document);
        Assert.True(report.Ok, string.Join("; ", report.Errors.Select(error => $"{error.Code}: {error.Message}")));
        Assert.DoesNotContain(report.Issues, issue => issue.Code == "objective-counter-writer");
        Assert.DoesNotContain(report.Issues, issue => issue.Code == "campaign-flag-unknown");
    }

    [Fact]
    public void CompetitiveAndPve4PLayouts_RejectCampaignOnlyStoryContent()
    {
        foreach (var layout in new[] { "competitive", "pve_4p" })
        {
            var document = BaseDocument(layout: layout);
            document.Story = new StoryMissionDefinition(
                "campaign.mission",
                "earthans",
                "ACT I",
                1,
                "Campaign Mission",
                "Briefing",
                "earthans",
                "choir");
            var report = Validate(document);
            Assert.False(report.Ok);
            Assert.Contains(report.Errors, error => error.Code == "competitive-story-forbidden");

            var quietOnly = BaseDocument(layout: layout);
            quietOnly.QuietZones.Add(new QuietZoneDefinition(
                "zone",
                "Zone",
                MapAreaShape.Circle,
                new Vec2(12f, 7f),
                Vec2.Zero,
                Vec2.Zero,
                2f));
            Assert.Contains(Validate(quietOnly).Errors, error => error.Code == "competitive-story-forbidden");
        }
    }

    private static byte[] BuildZip(params (string Path, byte[] Data)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, data) in entries)
            {
                var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
                using var output = entry.Open();
                output.Write(data, 0, data.Length);
            }
        }

        return stream.ToArray();
    }

    private static byte[] PngHeader(uint width, uint height, int totalBytes = 32)
    {
        var bytes = new byte[Math.Max(32, totalBytes)];
        var signature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        Array.Copy(signature, bytes, signature.Length);
        bytes[12] = (byte)'I';
        bytes[13] = (byte)'H';
        bytes[14] = (byte)'D';
        bytes[15] = (byte)'R';
        bytes[16] = (byte)(width >> 24);
        bytes[17] = (byte)(width >> 16);
        bytes[18] = (byte)(width >> 8);
        bytes[19] = (byte)width;
        bytes[20] = (byte)(height >> 24);
        bytes[21] = (byte)(height >> 16);
        bytes[22] = (byte)(height >> 8);
        bytes[23] = (byte)height;
        return bytes;
    }

    [Fact]
    public void CampaignPackArchive_ValidatesSecurityBoundaries()
    {
        var manifest = Encoding.UTF8.GetBytes("{\"schemaVersion\":2,\"title\":\"Test Pack\"}");
        var map = Encoding.UTF8.GetBytes("{\"formatVersion\":3,\"id\":\"pack_map\"}");
        var valid = BuildZip(
            ("campaign.json", manifest),
            ("maps/test.vcmap.json", map),
            ("portraits/ok.png", PngHeader(128, 128)),
            ("strings/en.json", Encoding.UTF8.GetBytes("{\"locale\":\"en\",\"strings\":{\"k\":\"v\"}}")));
        var validReport = CampaignPackArchive.Validate(valid);
        Assert.True(validReport.Ok, string.Join("; ", validReport.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));

        var zipSlip = BuildZip(
            ("campaign.json", manifest),
            ("maps/test.vcmap.json", map),
            ("../escape.json", Encoding.UTF8.GetBytes("{}")));
        var zipSlipReport = CampaignPackArchive.Validate(zipSlip);
        Assert.False(zipSlipReport.Ok);
        Assert.Contains(zipSlipReport.Issues, issue => issue.Code == "path-traversal");

        var badMagic = BuildZip(
            ("campaign.json", manifest),
            ("maps/test.vcmap.json", map),
            ("portraits/bad.png", new byte[64]));
        var badMagicReport = CampaignPackArchive.Validate(badMagic);
        Assert.False(badMagicReport.Ok);
        Assert.Contains(badMagicReport.Issues, issue => issue.Code == "png-magic");

        var hugeDimensions = BuildZip(
            ("campaign.json", manifest),
            ("maps/test.vcmap.json", map),
            ("portraits/huge.png", PngHeader(1024, 1024)));
        var hugeReport = CampaignPackArchive.Validate(hugeDimensions);
        Assert.False(hugeReport.Ok);
        Assert.Contains(hugeReport.Issues, issue => issue.Code == "png-dimensions");

        var oversizedPng = BuildZip(
            ("campaign.json", manifest),
            ("maps/test.vcmap.json", map),
            ("portraits/oversized.png", PngHeader(64, 64, CampaignPackArchive.MaxPortraitBytes + 16)));
        var oversizedReport = CampaignPackArchive.Validate(oversizedPng);
        Assert.False(oversizedReport.Ok);
        Assert.Contains(oversizedReport.Issues, issue => issue.Code == "portrait-too-large");

        var executable = BuildZip(
            ("campaign.json", manifest),
            ("maps/test.vcmap.json", map),
            ("maps/evil.dll", Encoding.UTF8.GetBytes("MZ")));
        var executableReport = CampaignPackArchive.Validate(executable);
        Assert.False(executableReport.Ok);
        Assert.Contains(executableReport.Issues, issue => issue.Code == "extension-not-allowed");

        var missingMaps = BuildZip(("campaign.json", manifest));
        var missingMapsReport = CampaignPackArchive.Validate(missingMaps);
        Assert.False(missingMapsReport.Ok);
        Assert.Contains(missingMapsReport.Issues, issue => issue.Code == "maps-missing");
    }
}
