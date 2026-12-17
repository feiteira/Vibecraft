using System.Text.Json;

namespace Vibecraft.Sim.Tests;

public class RosterEconomyTests
{
    [Fact]
    public void ResourceCatalog_DefinesLoamLumenAndSupply()
    {
        var json = File.ReadAllText(TestData.DataPath("economy", "resources.json"));
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());

        var resources = root.GetProperty("resources").EnumerateArray().ToArray();
        Assert.Equal(2, resources.Length);
        Assert.Equal(new[] { "loam", "lumen" }, resources.Select(ResourceId).ToArray());

        var loam = resources[0];
        Assert.Equal("Loam", loam.GetProperty("name").GetString());
        Assert.Equal("common", loam.GetProperty("role").GetString());
        Assert.Equal("Loam Bed", loam.GetProperty("node").GetString());
        Assert.Equal(JsonValueKind.Null, loam.GetProperty("extractor").ValueKind);

        var lumen = resources[1];
        Assert.Equal("Lumen", lumen.GetProperty("name").GetString());
        Assert.Equal("rare", lumen.GetProperty("role").GetString());
        Assert.Equal("Hearthwell", lumen.GetProperty("node").GetString());
        Assert.Equal("Hearthtap", lumen.GetProperty("extractor").GetString());

        var supply = root.GetProperty("supply");
        Assert.Equal("supply", supply.GetProperty("id").GetString());
        Assert.Equal(200, supply.GetProperty("cap").GetInt32());
    }

    [Fact]
    public void PocRosterCosts_UseLoamAndLumen()
    {
        var catalogJson = File.ReadAllText(TestData.DataPath("economy", "resources.json"));
        using var catalogDoc = JsonDocument.Parse(catalogJson);
        var resourceIds = catalogDoc.RootElement
            .GetProperty("resources")
            .EnumerateArray()
            .Select(ResourceId)
            .ToArray();

        var rosterJson = File.ReadAllText(TestData.DataPath("races", "poc_rosters.json"));
        using var rosterDoc = JsonDocument.Parse(rosterJson);
        var root = rosterDoc.RootElement;

        Assert.Equal(2, root.GetProperty("schemaVersion").GetInt32());

        foreach (var race in root.GetProperty("races").EnumerateArray())
        {
            var raceId = race.GetProperty("id").GetString() ?? throw new FormatException("Race id missing.");
            var hasLumenFreeLineUnit = false;
            var hasLumenCostUnit = false;

            foreach (var unit in race.GetProperty("units").EnumerateArray())
            {
                var id = unit.GetProperty("id").GetString() ?? throw new FormatException("Unit id missing.");
                var role = unit.GetProperty("role").GetString() ?? throw new FormatException("Unit role missing.");

                Assert.False(unit.TryGetProperty("ore", out _), $"Unit '{id}' still uses legacy cost key 'ore'.");
                Assert.False(unit.TryGetProperty("gas", out _), $"Unit '{id}' still uses legacy cost key 'gas'.");

                foreach (var resourceId in resourceIds)
                {
                    Assert.True(
                        unit.TryGetProperty(resourceId, out _),
                        $"Unit '{id}' is missing cost key '{resourceId}'.");
                }

                var loam = unit.GetProperty("loam").GetInt32();
                var lumen = unit.GetProperty("lumen").GetInt32();
                Assert.True(loam >= 0, $"Unit '{id}' has negative Loam cost {loam}.");
                Assert.True(lumen >= 0, $"Unit '{id}' has negative Lumen cost {lumen}.");
                Assert.True(loam + lumen > 0, $"Unit '{id}' costs no resources.");

                if (role == "Worker")
                {
                    Assert.True(loam > 0, $"Worker '{id}' should cost Loam.");
                    Assert.Equal(0, lumen);
                }

                if (lumen > 0)
                {
                    hasLumenCostUnit = true;
                }
                else if (role != "Worker")
                {
                    hasLumenFreeLineUnit = true;
                }
            }

            Assert.True(hasLumenCostUnit, $"Race '{raceId}' must have at least one Lumen-cost advanced unit.");
            Assert.True(hasLumenFreeLineUnit, $"Race '{raceId}' must have at least one Lumen-free line unit.");
        }
    }

    private static string ResourceId(JsonElement resource) =>
        resource.GetProperty("id").GetString() ?? throw new FormatException("Resource id missing.");
}
