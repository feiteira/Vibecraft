using System.Text.Json;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class RosterWaterTests
{
    [Fact]
    public void PocRosters_ObeyWaterAccessRules()
    {
        var table = TestData.LoadMovementTable();
        var json = File.ReadAllText(TestData.DataPath("races", "poc_rosters.json"));
        using var document = JsonDocument.Parse(json);

        var races = document.RootElement.GetProperty("races").EnumerateArray().ToArray();
        Assert.Equal(4, races.Length);

        var allUnitIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var race in races)
        {
            var raceId = race.GetProperty("id").GetString() ?? throw new FormatException("Race id missing.");
            var units = race.GetProperty("units").EnumerateArray().ToArray();
            Assert.True(units.Length >= 6, $"POC race '{raceId}' should have at least 6 units.");

            var classes = new List<(string Id, string Role, MovementClass MovementClass)>();
            foreach (var unit in units)
            {
                var id = unit.GetProperty("id").GetString() ?? throw new FormatException("Unit id missing.");
                var role = unit.GetProperty("role").GetString() ?? throw new FormatException("Unit role missing.");
                var classToken = unit.GetProperty("movementClass").GetString() ??
                                 throw new FormatException("Unit movementClass missing.");
                var movementClass = ParseMovementClass(classToken);
                var supply = unit.GetProperty("supply").GetInt32();
                var radius = unit.GetProperty("radius").GetDouble();
                var mass = unit.GetProperty("mass").GetDouble();

                Assert.True(allUnitIds.Add(id), $"Duplicate unit id '{id}'.");
                Assert.StartsWith(raceId + ".", id, StringComparison.Ordinal);
                Assert.True(supply >= 0, $"Unit '{id}' has negative supply.");
                Assert.True(radius > 0.0 && radius <= 1.5, $"Unit '{id}' has an invalid body radius {radius}.");
                Assert.True(mass > 0.0 && mass <= 50.0, $"Unit '{id}' has an invalid mass {mass}.");
                Assert.True(
                    table.CanEnter(movementClass, TerrainKind.Land) ||
                    table.CanEnter(movementClass, TerrainKind.ShallowWater) ||
                    table.CanEnter(movementClass, TerrainKind.DeepWater),
                    $"Unit '{id}' has a movement class that cannot enter any traversable terrain.");
                classes.Add((id, role, movementClass));
            }

            var worker = Assert.Single(classes.Where(unit => unit.Role == "Worker"));
            Assert.Equal(MovementClass.Terrestrial, worker.MovementClass);

            Assert.True(
                classes.Any(unit => table.CanEnter(unit.MovementClass, TerrainKind.ShallowWater)),
                $"Race '{raceId}' needs at least one unit with shallow-water access.");
            Assert.True(
                classes.Any(unit => table.CanEnter(unit.MovementClass, TerrainKind.DeepWater)),
                $"Race '{raceId}' needs at least one unit with deep-water access.");
        }

        Assert.Equal(46, allUnitIds.Count);
    }

    private static MovementClass ParseMovementClass(string token) => token switch
    {
        "terrestrial" => MovementClass.Terrestrial,
        "wading" => MovementClass.Wading,
        "aquatic" => MovementClass.Aquatic,
        "hover" => MovementClass.Hover,
        "air" => MovementClass.Air,
        _ => throw new FormatException($"Unknown movementClass '{token}'.")
    };
}
