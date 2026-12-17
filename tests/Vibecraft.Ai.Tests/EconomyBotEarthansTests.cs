using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotEarthansTests
{
    private static BotContext CreateEarthansContext(
        bool hasPlantedStandard = false,
        int standardCooldownTicks = 0,
        bool withVisibleEnemy = true)
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var belief = new BeliefState();
        belief.Update(
            10,
            withVisibleEnemy
                ? new[] { new VisibleEnemy(99, "choir.forager", start + new Vec2(1.5f, 0f)) }
                : Array.Empty<VisibleEnemy>());
        var guard = new OwnUnit(
            2,
            "earthans.banner_guard",
            start + new Vec2(0f, 1.5f),
            MovementClass.Terrestrial,
            0.24f,
            false,
            null,
            standardCooldownTicks,
            hasPlantedStandard);
        return new BotContext(
            0,
            10,
            new[]
            {
                new OwnUnit(1, "earthans.artisan", start, MovementClass.Terrestrial, 0.22f, false),
                guard
            },
            belief,
            new BotEconomy(200, 0, 3, 15, "hearth", 0, 0, 0, 0),
            new[]
            {
                new OwnBuilding(
                    10,
                    "earthans.chancery",
                    BuildingRole.Headquarters,
                    start,
                    1.25f,
                    true,
                    0,
                    true)
            },
            Array.Empty<BotResourceNode>());
    }

    [Fact]
    public void EarthansBot_UsesCensusSurveyAndPlantsStandardWhenThreatened()
    {
        var content = AiTestData.LoadMatchContent();
        var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(1f, 1f));
        var commands = bot.Decide(CreateEarthansContext());

        Assert.Contains(commands, command => command is CensusCommand);
        Assert.Contains(commands, command => command is SurveyCommand);
        var plant = Assert.Single(commands.OfType<PlantStandardCommand>());
        Assert.Equal(2, plant.UnitId);
        Assert.DoesNotContain(commands, command => command is SetEdictCommand);
        Assert.DoesNotContain(commands, command => command is CallBannersCommand);
    }

    [Fact]
    public void EarthansBot_DoesNotReplantActiveOrCoolingStandard()
    {
        var content = AiTestData.LoadMatchContent();
        var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(1f, 1f));

        var active = bot.Decide(CreateEarthansContext(hasPlantedStandard: true));
        Assert.DoesNotContain(active, command => command is PlantStandardCommand);

        var cooling = bot.Decide(CreateEarthansContext(standardCooldownTicks: 250));
        Assert.DoesNotContain(cooling, command => command is PlantStandardCommand);
    }
}
