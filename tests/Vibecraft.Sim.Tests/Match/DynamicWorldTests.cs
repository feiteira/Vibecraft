using Vibecraft.Sim;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class DynamicWorldTests
{
    private static MatchScenario BuildScenario(
        IEnumerable<QuietZoneDefinition>? quietZones = null,
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null,
        IEnumerable<MapAreaDefinition>? areas = null,
        TerrainKind[]? cells = null,
        int width = 30,
        int height = 16)
    {
        var grid = new TerrainGrid(
            width,
            height,
            cells ?? Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        return new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, height * 0.5f)),
                new StartLocation(1, new Vec2(width - 2.5f, height * 0.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, height - 1.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(width - 1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(width - 2.5f, height - 1.5f), 1200)
            },
            "dynamic_test",
            "Dynamic Test",
            formatVersion: 3,
            biome: "hearthline_meadow",
            areas: areas,
            playerSlots: new[]
            {
                new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human),
                new ScenarioPlayerSlotDefinition(1, "earthans", 1, ScenarioSlotController.Scripted)
            },
            preplacedUnits: preplacedUnits,
            metadata: new MapMetadata(Layout: "campaign", Symmetry: "none"),
            quietZones: quietZones);
    }

    private static MatchSimulation CreateMatch(MatchScenario scenario)
    {
        var content = TestData.LoadMatchContent();
        return new MatchSimulation(
            content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
    }

    [Fact]
    public void ModifyTerrain_BridgeCollapse_RescuesOrKillsStrandedUnitsAndRebuildsPathing()
    {
        const int width = 20;
        const int height = 10;
        var cells = Enumerable.Repeat(TerrainKind.Land, width * height).ToArray();
        for (var y = 4; y <= 6; y++)
        {
            for (var x = 8; x <= 11; x++)
            {
                cells[y * width + x] = TerrainKind.Bridge;
            }
        }

        MatchScenario Scenario() => BuildScenario(
            cells: (TerrainKind[])cells.Clone(),
            width: width,
            height: height,
            areas: new[]
            {
                new MapAreaDefinition("bridge", "Bridge", MapAreaShape.Rect, new Vec2(8f, 4f), new Vec2(12f, 7f), Vec2.Zero, 0f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("stranded", 0, "earthans.banner_guard", new Vec2(9.5f, 5.5f), "stranded")
            });

        var rescueMatch = CreateMatch(Scenario());
        var stranded = rescueMatch.Units.Single(unit => unit.Tag == "stranded");
        var initialPosition = stranded.Body.Position;
        var revisionBefore = rescueMatch.DynamicWorld.PathingRevision;
        rescueMatch.DynamicWorld.ApplyTerrainMutation(
            "bridge",
            TerrainKind.DeepWater,
            StrandedUnitPolicy.Rescue,
            rescueMatch.StoryTick,
            rescueMatch);

        Assert.True(rescueMatch.DynamicWorld.PathingRevision > revisionBefore);
        Assert.Equal("bridge", rescueMatch.DynamicWorld.LastRebuiltAreaId);
        Assert.Contains(stranded.Id, rescueMatch.DynamicWorld.LastStrandedUnitIds);
        Assert.Contains(stranded.Id, rescueMatch.DynamicWorld.LastRescuedUnitIds);
        Assert.True(stranded.IsAlive);
        Assert.NotEqual(initialPosition, stranded.Body.Position);
        Assert.NotEqual(TerrainKind.DeepWater, rescueMatch.Grid[GridGeometry.CellOf(stranded.Body.Position)]);
        Assert.Equal(TerrainKind.DeepWater, rescueMatch.Grid[GridGeometry.CellOf(new Vec2(9.5f, 5.5f))]);
        Assert.Single(rescueMatch.DynamicWorld.TerrainMutations);

        var killMatch = CreateMatch(Scenario());
        var doomed = killMatch.Units.Single(unit => unit.Tag == "stranded");
        killMatch.DynamicWorld.ApplyTerrainMutation(
            "bridge",
            TerrainKind.DeepWater,
            StrandedUnitPolicy.Kill,
            killMatch.StoryTick,
            killMatch);
        Assert.Contains(doomed.Id, killMatch.DynamicWorld.LastKilledUnitIds);
        Assert.Contains(doomed.Id, killMatch.DynamicWorld.LastStrandedUnitIds);
        Assert.False(doomed.IsAlive);
    }

    [Fact]
    public void QuietZone_ExpandsToMaxRadiusAndAnchoringPausesOrShrinks()
    {
        var scenario = BuildScenario(
            quietZones: new[]
            {
                new QuietZoneDefinition(
                    "zone",
                    "Growing Quiet",
                    MapAreaShape.Circle,
                    new Vec2(15f, 8f),
                    Vec2.Zero,
                    Vec2.Zero,
                    2f,
                    EnabledInitially: true,
                    Effect: QuietZoneEffect.SlowAndMute,
                    Severity: 0.5f,
                    ExpandPerTick: 0.5f,
                    MaxRadius: 4f)
            });
        var match = CreateMatch(scenario);
        for (var i = 0; i < 2; i++)
        {
            match.Step();
        }

        var expanded = match.DynamicWorld.GetQuietZone("zone")!;
        Assert.True(expanded.CurrentRadius > 2f);
        Assert.True(expanded.CurrentRadius <= 4f);
        Assert.True(expanded.IsExpanding);
        Assert.False(expanded.Anchored);

        Assert.True(match.DynamicWorld.SetQuietZone("zone", "anchor"));
        match.Step();
        var anchored = match.DynamicWorld.GetQuietZone("zone")!;
        Assert.True(anchored.Anchored);
        Assert.False(anchored.IsExpanding);
        var anchoredRadius = anchored.CurrentRadius;
        match.Step();
        var afterAnchor = match.DynamicWorld.GetQuietZone("zone")!;
        Assert.True(afterAnchor.CurrentRadius <= anchoredRadius);

        Assert.True(match.DynamicWorld.SetQuietZone("zone", "unanchor"));
        match.Step();
        Assert.True(match.DynamicWorld.GetQuietZone("zone")!.CurrentRadius > afterAnchor.CurrentRadius);
    }

    [Fact]
    public void QuietZone_AnchorUnitPausesExpansionAndShrinks()
    {
        var scenario = BuildScenario(
            quietZones: new[]
            {
                new QuietZoneDefinition(
                    "zone",
                    "Anchored Quiet",
                    MapAreaShape.Circle,
                    new Vec2(15f, 8f),
                    Vec2.Zero,
                    Vec2.Zero,
                    3f,
                    Effect: QuietZoneEffect.AnchorDrain,
                    Severity: 0.6f,
                    ExpandPerTick: 0.5f,
                    MaxRadius: 5f,
                    AnchorTag: "anchor")
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("anchor_unit", 0, "earthans.banner_guard", new Vec2(15.5f, 8.5f), "anchor")
            });
        var match = CreateMatch(scenario);
        match.Step();
        var state = match.DynamicWorld.GetQuietZone("zone")!;
        Assert.True(state.Anchored);
        Assert.False(state.IsExpanding);
        Assert.True(state.CurrentRadius <= 3f);
        Assert.Equal(0f, match.DynamicWorld.GetAnchorDrainRate(new Vec2(15.5f, 8.5f)));
    }

    [Fact]
    public void QuietZoneEffects_SlowSilenceDotVisionAndAnchorDrain()
    {
        var slowScenario = BuildScenario(
            quietZones: new[]
            {
                new QuietZoneDefinition("slow", "Slow", MapAreaShape.Circle, new Vec2(12f, 8f), Vec2.Zero, Vec2.Zero, 4f,
                    Effect: QuietZoneEffect.SlowAndMute, Severity: 0.8f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("victim", 0, "earthans.banner_guard", new Vec2(12.5f, 8.5f), "victim")
            });
        var slowMatch = CreateMatch(slowScenario);
        var victim = slowMatch.Units.Single(unit => unit.Tag == "victim");
        slowMatch.Step();
        Assert.True(slowMatch.IsUnitSilenced(victim));
        Assert.True(slowMatch.ComputeUnitSpeedMultiplier(victim) < 1f);
        Assert.True(slowMatch.DynamicWorld.GetMovementSpeedMultiplier(victim.Body.Position) < 1f);
        Assert.True(slowMatch.DynamicWorld.GetAttackSpeedMultiplier(victim.Body.Position) < 1f);

        var dotScenario = BuildScenario(
            quietZones: new[]
            {
                new QuietZoneDefinition("dot", "Dot", MapAreaShape.Circle, new Vec2(12f, 8f), Vec2.Zero, Vec2.Zero, 4f,
                    Effect: QuietZoneEffect.UnhappeningDot, Severity: 1f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("victim", 0, "earthans.banner_guard", new Vec2(12.5f, 8.5f), "victim")
            });
        var dotMatch = CreateMatch(dotScenario);
        var dotVictim = dotMatch.Units.Single(unit => unit.Tag == "victim");
        var startHp = dotVictim.Hp;
        for (var i = 0; i < 30; i++)
        {
            dotMatch.Step();
        }

        Assert.True(dotVictim.Hp < startHp);
        Assert.True(dotMatch.DynamicWorld.GetErosionDamagePerPulse(dotVictim.Body.Position) > 0f);

        var visionScenario = BuildScenario(
            quietZones: new[]
            {
                new QuietZoneDefinition("blind", "Blind", MapAreaShape.Circle, new Vec2(12f, 8f), Vec2.Zero, Vec2.Zero, 4f,
                    Effect: QuietZoneEffect.VisionBlind, Severity: 1f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("inside", 0, "earthans.banner_guard", new Vec2(12.5f, 8.5f), "inside"),
                new PreplacedUnitDefinition("outside", 0, "earthans.banner_guard", new Vec2(24.5f, 8.5f), "outside")
            });
        var visionMatch = CreateMatch(visionScenario);
        var inside = visionMatch.Units.Single(unit => unit.Tag == "inside");
        var outside = visionMatch.Units.Single(unit => unit.Tag == "outside");
        Assert.True(visionMatch.DynamicWorld.GetVisionMultiplier(inside.Body.Position) < 1f);
        Assert.True(visionMatch.GetUnitVision(inside) < visionMatch.GetUnitVision(outside));

        var drainScenario = BuildScenario(
            quietZones: new[]
            {
                new QuietZoneDefinition("drain", "Drain", MapAreaShape.Circle, new Vec2(12f, 8f), Vec2.Zero, Vec2.Zero, 4f,
                    Effect: QuietZoneEffect.AnchorDrain, Severity: 0.5f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("victim", 0, "earthans.banner_guard", new Vec2(12.5f, 8.5f), "victim")
            });
        var drainMatch = CreateMatch(drainScenario);
        Assert.True(drainMatch.DynamicWorld.GetAnchorDrainRate(new Vec2(12.5f, 8.5f)) > 0f);
    }
}
