using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotRorghTests
{
    [Fact]
    public void RorghBot_BuildsSanctumAndProcessionGateAndTrainsNewUnits()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var workers = Enumerable.Range(1, 12)
            .Select(id => new OwnUnit(
                id,
                "rorgh.pilgrim",
                start + new Vec2((id % 4) - 1.5f, (id / 4) - 1f),
                MovementClass.Terrestrial,
                0.22f,
                id == 1))
            .ToArray();
        var buildings = new[]
        {
            new OwnBuilding(10, "rorgh.reliquary", BuildingRole.Headquarters, start, 1.35f, true, 0, true),
            new OwnBuilding(11, "rorgh.chorus_hall", BuildingRole.Production, start + new Vec2(3.5f, 0f), 1.0f, true, 0, true),
            new OwnBuilding(12, "rorgh.procession_gate", BuildingRole.Production, start + new Vec2(3.5f, 3f), 1.1f, true, 0, true)
        };
        var context = new BotContext(
            0,
            10,
            workers,
            new BeliefState(),
            new BotEconomy(600, 500, 12, 30),
            buildings,
            Array.Empty<BotResourceNode>());
        var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(20f, 12f));
        var commands = bot.Decide(context);

        Assert.Contains(commands.OfType<BuildCommand>(), command => command.BuildingTypeId == "rorgh.sanctum");
        var gateTrain = commands.OfType<TrainUnitCommand>().FirstOrDefault(command => command.BuildingId == 12);
        Assert.NotNull(gateTrain);
        Assert.Contains(gateTrain!.UnitTypeId,
            new[] { "rorgh.cantor", "rorgh.censer", "rorgh.herald", "rorgh.seraph" });
    }
}
