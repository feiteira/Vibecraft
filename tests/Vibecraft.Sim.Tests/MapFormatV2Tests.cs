using Vibecraft.Sim;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class MapFormatV2Tests
{
    private static MatchScenario BuildCustomScenario()
    {
        const int width = 20;
        const int height = 12;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var starts = new[]
        {
            new StartLocation(0, new Vec2(2.5f, 6f)),
            new StartLocation(1, new Vec2(17.5f, 6f))
        };
        var nodes = new[]
        {
            new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
            new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 10.5f), 1200),
            new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(18.5f, 1.5f), 900),
            new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(17.5f, 10.5f), 1200)
        };
        var areas = new[]
        {
            new MapAreaDefinition("area_x", "Area X", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(5.5f, 6f), 2f),
            new MapAreaDefinition("area_y", "Area Y", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(14f, 3f), 2f),
            new MapAreaDefinition("area_z", "Area Z", MapAreaShape.Rect, new Vec2(9f, 8f), new Vec2(12f, 10f), Vec2.Zero, 0f)
        };
        var triggers = new[]
        {
            new MapTriggerDefinition(
                "trig_ambush",
                "Bridge Ambush",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(
                        TriggerConditionKind.UnitInArea,
                        Owner: "player",
                        AreaId: "area_x",
                        Operator: ComparisonOperator.GreaterOrEqual,
                        Count: 1)
                },
                Tasks: new[]
                {
                    new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "Scout", Text: "Ambush!"),
                    new TriggerTaskDefinition(
                        TriggerTaskKind.OrderUnitsAttackMove,
                        Owner: "enemy",
                        SourceAreaId: "area_y",
                        TargetAreaId: "area_z",
                        LockTicks: 300)
                })
        };
        var playerSlots = new[]
        {
            new ScenarioPlayerSlotDefinition(0, "earthans", 0, ScenarioSlotController.Human),
            new ScenarioPlayerSlotDefinition(1, "earthans", 1, ScenarioSlotController.Scripted, SpawnDefaultHeadquarters: false)
        };
        var preplacedUnits = new[]
        {
            new PreplacedUnitDefinition("guard_1", 1, "earthans.banner_guard", new Vec2(14f, 3f), "ridge_ambush", "hold"),
            new PreplacedUnitDefinition("guard_2", 1, "earthans.banner_guard", new Vec2(14.5f, 3.5f), "ridge_ambush", "hold")
        };

        return new MatchScenario(
            grid,
            starts,
            nodes,
            "custom_ambush",
            "Custom Ambush",
            formatVersion: 2,
            biome: "hearthline_meadow",
            baseSites: new[] { new Vec2(2.5f, 6f), new Vec2(17.5f, 6f) },
            playerSlots: playerSlots,
            preplacedUnits: preplacedUnits,
            areas: areas,
            triggers: triggers,
            metadata: new MapMetadata(Layout: "custom", Symmetry: "none", Author: "Test"));
    }

    [Fact]
    public void AllBuiltInMaps_LoadAsV2WithExplicitBiome()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        Assert.Equal(52, library.Scenarios.Count);
        Assert.All(library.Scenarios, scenario =>
        {
            var expectedVersion = scenario.Id.StartsWith("campaign_", StringComparison.Ordinal) ? 3 : 2;
            Assert.Equal(expectedVersion, scenario.FormatVersion);
            Assert.False(string.IsNullOrWhiteSpace(scenario.Biome));
        });
        Assert.Equal(44, library.Scenarios.Count(scenario => scenario.FormatVersion == 3));

        var coop = CoopCampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        Assert.Equal(10, coop.Scenarios.Count);
        Assert.All(coop.Scenarios.Values, scenario =>
        {
            Assert.Equal(3, scenario.FormatVersion);
            Assert.False(string.IsNullOrWhiteSpace(scenario.Biome));
            Assert.True(scenario.CameraShots.Count >= 2);
            Assert.True(scenario.StorySequences.Count >= 2);
            Assert.True(scenario.StoryBarks.Count >= 2);
            Assert.NotEmpty(scenario.Props);
            Assert.NotEmpty(scenario.QuietZones);
        });
    }

    [Fact]
    public void BuiltInMaps_InlineTerrainMatchesParsedGrid()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var scenario = library.GetScenario("hearthline_crossing");
        Assert.Equal("origin_land", scenario.Biome);
        Assert.Equal(80, scenario.Grid.Width);
        Assert.Equal(52, scenario.Grid.Height);
        Assert.True(scenario.Grid.HasElevation);
        Assert.True(scenario.BaseSites.Count > 0);
    }

    [Fact]
    public void V2Scenario_RoundTripsThroughJson()
    {
        var original = BuildCustomScenario();
        var json = original.ToJson();
        var tempPath = Path.Combine(Path.GetTempPath(), $"vibecraft_v2_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, json);
        try
        {
            var reloaded = MatchScenario.LoadFromFile(tempPath, Path.GetTempPath());
            Assert.Equal(original.Id, reloaded.Id);
            Assert.Equal(original.Name, reloaded.Name);
            Assert.Equal(2, reloaded.FormatVersion);
            Assert.Equal(original.Biome, reloaded.Biome);
            Assert.Equal(original.Grid.Width, reloaded.Grid.Width);
            Assert.Equal(original.Grid.Height, reloaded.Grid.Height);
            Assert.Equal(original.Starts.Count, reloaded.Starts.Count);
            Assert.Equal(original.Nodes.Count, reloaded.Nodes.Count);
            Assert.Equal(original.BaseSites.Count, reloaded.BaseSites.Count);
            Assert.Equal(original.PlayerSlots.Count, reloaded.PlayerSlots.Count);
            Assert.Equal(original.PreplacedUnits.Count, reloaded.PreplacedUnits.Count);
            Assert.Equal(original.Areas.Count, reloaded.Areas.Count);
            Assert.Equal(original.Triggers.Count, reloaded.Triggers.Count);
            Assert.Equal("custom", reloaded.Metadata?.Layout);

            for (var y = 0; y < original.Grid.Height; y++)
            {
                for (var x = 0; x < original.Grid.Width; x++)
                {
                    Assert.Equal(original.Grid[x, y], reloaded.Grid[x, y]);
                    Assert.Equal(original.Grid.GetElevation(x, y), reloaded.Grid.GetElevation(x, y));
                    Assert.Equal(original.Grid.IsRamp(x, y), reloaded.Grid.IsRamp(x, y));
                }
            }

            var trigger = reloaded.Triggers.Single();
            Assert.Equal(TriggerConditionKind.UnitInArea, trigger.ConditionList.Single().Kind);
            Assert.Equal("area_x", trigger.ConditionList.Single().AreaId);
            Assert.Equal(2, trigger.TaskList.Count);
            Assert.Equal(TriggerTaskKind.OrderUnitsAttackMove, trigger.TaskList[1].Kind);
            Assert.Equal("area_y", trigger.TaskList[1].SourceAreaId);
            Assert.Equal("area_z", trigger.TaskList[1].TargetAreaId);
            Assert.Equal(300, trigger.TaskList[1].LockTicks);

            var guard = reloaded.PreplacedUnits.Single(unit => unit.Id == "guard_1");
            Assert.Equal("ridge_ambush", guard.Tag);
            Assert.Equal("hold", guard.InitialOrder);
            Assert.False(reloaded.PlayerSlots.Single(slot => slot.Slot == 1).SpawnDefaultHeadquarters);
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void V2Scenario_SerializesEveryConditionAndTaskKind()
    {
        var conditionKinds = Enum.GetValues<TriggerConditionKind>();
        var taskKinds = Enum.GetValues<TriggerTaskKind>();
        var conditions = conditionKinds
            .Select(kind => new TriggerConditionDefinition(kind, Owner: "any", Count: 1))
            .ToArray();
        var tasks = taskKinds
            .Select(kind => new TriggerTaskDefinition(kind, Owner: "any"))
            .ToArray();
        var trigger = new MapTriggerDefinition("trig_all", "All kinds", Conditions: conditions, Tasks: tasks);
        var original = BuildCustomScenario();

        var scenario = new MatchScenario(
            original.Grid,
            original.Starts,
            original.Nodes,
            "all_kinds",
            "All Kinds",
            formatVersion: 2,
            biome: "glass_flats",
            areas: original.Areas,
            triggers: new[] { trigger });

        var json = scenario.ToJson();
        var tempPath = Path.Combine(Path.GetTempPath(), $"vibecraft_v2_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, json);
        try
        {
            var reloaded = MatchScenario.LoadFromFile(tempPath, Path.GetTempPath());
            var reloadedTrigger = reloaded.Triggers.Single();
            Assert.Equal(conditionKinds.Length, reloadedTrigger.ConditionList.Count);
            Assert.Equal(taskKinds.Length, reloadedTrigger.TaskList.Count);
            Assert.Equal(conditionKinds, reloadedTrigger.ConditionList.Select(condition => condition.Kind).ToArray());
            Assert.Equal(taskKinds, reloadedTrigger.TaskList.Select(task => task.Kind).ToArray());
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    [Fact]
    public void LegacyV1Scenario_WithMapFileStillLoads()
    {
        var scenarioPath = Path.Combine(Path.GetTempPath(), $"vibecraft_v1_{Guid.NewGuid():N}.json");
        File.WriteAllText(scenarioPath, """
        {
          "id": "legacy_test",
          "name": "Legacy Test",
          "mapFile": "maps/test_water_crossing.txt",
          "starts": [
            { "slot": 0, "center": [1.5, 4.5] },
            { "slot": 1, "center": [14.5, 4.5] }
          ],
          "nodes": [
            { "kind": "loam", "position": [1.5, 1.5], "amount": 900 },
            { "kind": "lumen", "position": [14.5, 7.5], "amount": 1200 }
          ]
        }
        """);
        try
        {
            var scenario = MatchScenario.LoadFromFile(scenarioPath, TestData.DataRoot);
            Assert.Equal(1, scenario.FormatVersion);
            Assert.Equal(16, scenario.Grid.Width);
            Assert.Equal(9, scenario.Grid.Height);
            Assert.Equal(2, scenario.Starts.Count);
            Assert.Null(scenario.Biome);
            Assert.Empty(scenario.Triggers);
        }
        finally
        {
            File.Delete(scenarioPath);
        }
    }

    [Fact]
    public void MatchLibrary_LoadsCustomMapsFromDirectory()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var directory = Path.Combine(Path.GetTempPath(), $"vibecraft_custom_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "custom_ambush.vcmap.json"),
                BuildCustomScenario().ToJson());
            var merged = library.LoadCustomMapsFromDirectory(directory, table);
            Assert.Equal(library.Scenarios.Count + 1, merged.Scenarios.Count);
            var custom = merged.GetScenario("custom_ambush");
            Assert.Equal(2, custom.FormatVersion);
            Assert.Single(custom.Triggers);
            Assert.Equal(2, custom.PreplacedUnits.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
