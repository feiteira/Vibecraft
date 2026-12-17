using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotUnwrittenTests
{
    [Fact]
    public void UnwrittenBot_BuildsObservatoryAndCathedralAndTrainsNewUnits()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var workers = Enumerable.Range(1, 12)
            .Select(id => new OwnUnit(
                id,
                "unwritten.draughtsman",
                start + new Vec2((id % 4) - 1.5f, (id / 4) - 1f),
                MovementClass.Terrestrial,
                0.22f,
                id is 1 or 2))
            .ToArray();
        var buildContext = new BotContext(
            0,
            10,
            workers,
            new BeliefState(),
            new BotEconomy(600, 300, 12, 30),
            new[]
            {
                new OwnBuilding(10, "unwritten.scriptorium", BuildingRole.Headquarters, start, 1.35f, true, 0, true),
                new OwnBuilding(11, "unwritten.drafting_hall", BuildingRole.Production, start + new Vec2(3.5f, 0f), 1.0f, true, 0, true)
            },
            Array.Empty<BotResourceNode>());
        var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(20f, 4f));
        var buildCommands = bot.Decide(buildContext);
        Assert.Contains(buildCommands.OfType<BuildCommand>(), command => command.BuildingTypeId == "unwritten.observatory");
        Assert.Contains(buildCommands.OfType<BuildCommand>(), command => command.BuildingTypeId == "unwritten.cathedral");

        var trainContext = buildContext with
        {
            OwnBuildings = new[]
            {
                new OwnBuilding(10, "unwritten.scriptorium", BuildingRole.Headquarters, start, 1.35f, true, 0, true),
                new OwnBuilding(11, "unwritten.drafting_hall", BuildingRole.Production, start + new Vec2(3.5f, 0f), 1.0f, true, 0, true),
                new OwnBuilding(12, "unwritten.cathedral", BuildingRole.Production, start + new Vec2(3.5f, 3f), 1.1f, true, 0, true)
            }
        };
        var trainCommands = bot.Decide(trainContext);
        var cathedralTrain = trainCommands.OfType<TrainUnitCommand>().FirstOrDefault(command => command.BuildingId == 12);
        Assert.NotNull(cathedralTrain);
        Assert.Contains(cathedralTrain!.UnitTypeId, new[]
        {
            "unwritten.surveyor",
            "unwritten.redactor",
            "unwritten.draft_golem",
            "unwritten.palewing"
        });
    }
}
