using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class EconomyBotLaunchTierTests
{
    private sealed record LaunchSpec(
        string Race,
        string Worker,
        string Hq,
        string FirstProduction,
        string SecondProduction,
        string LaunchBuilding,
        string LaunchUnit);

    private static readonly LaunchSpec[] Specs =
    {
        new("earthans", "earthans.artisan", "earthans.chancery", "earthans.drill_hall", "earthans.sky_dock", "earthans.censorate", "earthans.censor"),
        new("rorgh", "rorgh.pilgrim", "rorgh.reliquary", "rorgh.chorus_hall", "rorgh.procession_gate", "rorgh.radiance_spire", "rorgh.hymn"),
        new("unwritten", "unwritten.draughtsman", "unwritten.scriptorium", "unwritten.drafting_hall", "unwritten.cathedral", "unwritten.palimpsest_hall", "unwritten.treatise")
    };

    private static BotContext CreateContext(LaunchSpec spec, bool launchBuildingComplete)
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var units = new List<OwnUnit>();
        for (var i = 0; i < 12; i++)
        {
            units.Add(new OwnUnit(100 + i, spec.Worker, start + new Vec2(0.25f * i, 0f), MovementClass.Terrestrial, 0.22f, i < 2));
        }
        units.Add(new OwnUnit(200, spec.Race == "earthans" ? "earthans.banner_guard" : spec.Race == "rorgh" ? "rorgh.willbearer" : "unwritten.skirmisher",
            start + new Vec2(1f, 1f), MovementClass.Terrestrial, 0.24f, false));
        var buildings = new List<OwnBuilding>
        {
            new(10, spec.Hq, BuildingRole.Headquarters, start, 1.35f, true, 0, true),
            new(11, spec.FirstProduction, BuildingRole.Production, start + new Vec2(3.5f, 0f), 1.0f, true, 0, true),
            new(12, spec.SecondProduction, BuildingRole.Production, start + new Vec2(3.5f, 3f), 1.1f, true, 0, true)
        };
        if (launchBuildingComplete)
        {
            buildings.Add(new OwnBuilding(13, spec.LaunchBuilding, BuildingRole.Production, start + new Vec2(-3.5f, 0f), 1.05f, true, 0, true));
        }

        return new BotContext(
            0,
            10,
            units,
            new BeliefState(),
            new BotEconomy(2000, 1200, 13, 30, null, 0, 0, 0, 0),
            buildings,
            Array.Empty<BotResourceNode>());
    }

    [Fact]
    public void LaunchTierBot_BuildsThirdProductionHallWhenEconomyIsEstablished()
    {
        var content = AiTestData.LoadMatchContent();
        foreach (var spec in Specs)
        {
            var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(1f, 1f));
            var commands = bot.Decide(CreateContext(spec, launchBuildingComplete: false));
            Assert.Contains(
                commands.OfType<BuildCommand>(),
                command => command.BuildingTypeId == spec.LaunchBuilding);
        }
    }

    [Fact]
    public void LaunchTierBot_TrainsNewSpecialistsFromCompletedLaunchProduction()
    {
        var content = AiTestData.LoadMatchContent();
        foreach (var spec in Specs)
        {
            var bot = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(1f, 1f));
            var commands = bot.Decide(CreateContext(spec, launchBuildingComplete: true));
            var launchHall = CreateContext(spec, launchBuildingComplete: true).OwnBuildings!
                .Single(building => building.BuildingTypeId == spec.LaunchBuilding);
            Assert.Contains(
                commands.OfType<TrainUnitCommand>(),
                command => command.BuildingId == launchHall.BuildingId && command.UnitTypeId == spec.LaunchUnit);
        }
    }

    [Fact]
    public void Bots_BuildRaceAddonsAndResearchAddonGatedTierTwoUpgrades()
    {
        var content = AiTestData.LoadMatchContent();
        var start = content.Scenario.Starts[0].Center;
        var workers = Enumerable.Range(1, 12)
            .Select(id => new OwnUnit(id, "choir.forager", start + new Vec2(0.25f * id, 0f), MovementClass.Terrestrial, 0.22f, id < 2))
            .ToArray();
        var brood = new OwnBuilding(11, "choir.brood_grove", BuildingRole.Production, start + new Vec2(3.5f, 0f), 1.0f, true, 0, true);
        var hq = new OwnBuilding(10, "choir.hearthroot", BuildingRole.Headquarters, start, 1.35f, true, 0, true);
        var addonContext = new BotContext(
            0,
            10,
            workers,
            new BeliefState(),
            new BotEconomy(1000, 600, 12, 30),
            new[] { hq, brood },
            Array.Empty<BotResourceNode>());
        var addonCommands = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(20f, 12f)).Decide(addonContext);
        Assert.Contains(addonCommands.OfType<BuildAddonCommand>(),
            command => command.BuildingId == 11 && command.AddonId == "choir.molt_chamber");

        var withAddon = brood with { AddonId = "choir.molt_chamber", AddonComplete = true };
        var researchContext = new BotContext(
            0,
            10,
            workers,
            new BeliefState(),
            new BotEconomy(1000, 600, 12, 30, UpgradeIds: new[] { "choir.attack_1", "choir.armor_1" }),
            new[] { hq, withAddon },
            Array.Empty<BotResourceNode>());
        var researchCommands = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(20f, 12f)).Decide(researchContext);
        Assert.Contains(researchCommands.OfType<ResearchUpgradeCommand>(),
            command => command.BuildingId == 11 && command.UpgradeId == "choir.attack_2");

        var noAddonResearch = new EconomyBot(content.Catalog, content.Scenario.Grid, new Vec2(20f, 12f)).Decide(
            researchContext with
            {
                Economy = new BotEconomy(1000, 600, 12, 30, UpgradeIds: new[] { "choir.attack_1", "choir.armor_1" }),
                OwnBuildings = new[] { hq, brood }
            });
        Assert.DoesNotContain(noAddonResearch.OfType<ResearchUpgradeCommand>(),
            command => command.UpgradeId == "choir.attack_2");
    }

}
