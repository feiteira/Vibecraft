using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

internal static class MatchTestSupport
{
    public static MatchContent Content => TestData.LoadMatchContent();

    public static MatchSimulation CreateSmallMatch(
        string race0 = "earthans",
        string race1 = "earthans",
        int width = 12,
        int height = 8,
        (double X, double Y)[]? nodes = null,
        int? startingLoam = null)
    {
        nodes ??= new[]
        {
            (1.5, 1.5),
            (2.5, 6.5),
            (9.5, 1.5),
            (10.5, 6.5)
        };
        var grid = new TerrainGrid(
            width,
            height,
            Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenarioNodes = new List<ResourceNodeDefinition>();
        for (var i = 0; i < nodes.Length; i++)
        {
            var kind = i % 2 == 1 ? ResourceKind.Lumen : ResourceKind.Loam;
            scenarioNodes.Add(new ResourceNodeDefinition(
                kind,
                new Vec2((float)nodes[i].X, (float)nodes[i].Y),
                kind == ResourceKind.Loam ? 900 : 1200));
        }

        var starts = new[]
        {
            new StartLocation(0, new Vec2(2.5f, height / 2f)),
            new StartLocation(1, new Vec2(width - 2.5f, height / 2f))
        };
        var scenario = new MatchScenario(grid, starts, scenarioNodes);
        if (startingLoam is null)
        {
            return CreateMatch(Content.Catalog, scenario, race0, race1);
        }

        return CreateMatch(
            Content.Catalog,
            scenario,
            race0,
            race1,
            new[]
            {
                new PlayerSetup(0, race0, 0, StartingLoam: startingLoam),
                new PlayerSetup(1, race1, 1)
            });
    }

    public static MatchSimulation CreateWideMatch()
    {
        const int width = 30;
        const int height = 8;
        var grid = new TerrainGrid(
            width,
            height,
            Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 4f)),
                new StartLocation(1, new Vec2(27.5f, 4f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 6.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(28.5f, 6.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(27.5f, 1.5f), 1200)
            });
        return CreateMatch(Content.Catalog, scenario, "earthans", "earthans");
    }

    public static MatchSimulation CreatePocMatch(string race0 = "earthans", string race1 = "earthans")
    {
        var content = Content;
        var starts = content.Scenario.Starts.OrderBy(start => start.Slot).Take(2).ToArray();
        return CreateMatch(
            content.Catalog,
            content.Scenario,
            race0,
            race1,
            new[]
            {
                new PlayerSetup(0, race0, starts[0].Slot),
                new PlayerSetup(1, race1, starts[1].Slot)
            });
    }

    public static MatchSimulation CreateMatch(
        MatchCatalog catalog,
        MatchScenario scenario,
        string race0,
        string race1,
        IReadOnlyList<PlayerSetup>? setups = null)
    {
        setups ??= new[]
        {
            new PlayerSetup(0, race0, 0),
            new PlayerSetup(1, race1, 1)
        };
        return new MatchSimulation(
            catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
    }

    public static void RunUntil(MatchSimulation match, Func<bool> condition, int maxTicks)
    {
        for (var i = 0; i < maxTicks && match.Outcome == MatchOutcome.Ongoing && !condition(); i++)
        {
            match.Step();
        }
    }

    public static MatchBuilding Hq(MatchSimulation match, int playerId) =>
        match.Buildings.Single(building =>
            building.OwnerId == playerId &&
            building.Definition.Role == BuildingRole.Headquarters);

    public static void SetUnitHp(MatchUnit unit, int hp)
    {
        typeof(MatchUnit).GetProperty(nameof(MatchUnit.Hp))!.SetValue(unit, hp);
    }

    public static void SetUnitAlive(MatchUnit unit, bool alive)
    {
        typeof(MatchUnit).GetProperty(nameof(MatchUnit.IsAlive))!.SetValue(unit, alive);
    }
}
