using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotChoirTests
{
    [Fact]
    public void ChoirBot_UsesHatchAndSuccessionWithCompleteHearttree()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var context = new BotContext(
            0,
            10,
            Enumerable.Range(1, 6)
                .Select(id => new OwnUnit(
                    id,
                    "choir.forager",
                    start + new Vec2((id % 3) - 1f, (id / 3) - 0.5f),
                    MovementClass.Terrestrial,
                    0.22f,
                    false))
                .ToArray(),
            new BeliefState(),
            new BotEconomy(
                300,
                100,
                3,
                15,
                Biomass: 30,
                SeedCharges: 3,
                SeedChargeCap: 3),
            new[]
            {
                new OwnBuilding(10, "choir.hearthroot", BuildingRole.Headquarters, start, 1.35f, true, 0, true),
                new OwnBuilding(11, "choir.hearttree", BuildingRole.Tech, start + new Vec2(4f, 0f), 1.0f, true, 0, true)
            },
            Array.Empty<BotResourceNode>());
        var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(20f, 4f));
        var commands = bot.Decide(context);

        var succession = Assert.Single(commands.OfType<SetSuccessionCommand>());
        Assert.Equal("bloom", succession.BiomeId);
        var hatch = Assert.Single(commands.OfType<HatchBroodCommand>());
        Assert.Equal("choir.wolfpack", hatch.UnitTypeId);
    }
}
